using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace PurplePen.MapModel
{
    using PurplePen.Graphics2D;
    using SkiaSharp;

    // The ink composition of a drawing on the canvas of a Skia graphics target, in the rendering mode Inks (specification,
    // section 04, "The rendering modes"). It keeps the ink separation of each visible ink as the lightness 1 − s of the
    // share s of the ink, in a color channel of an opaque raster of the size of the clip of the canvas, three inks to a
    // raster. So the blend modes of Skia act on each ink as the blending of a group acts in the blending color space of the
    // ink: Normal moves the lightness toward that of the share, Darken takes the smaller lightness, the larger share, and
    // Multiply the product of the lightnesses, the complement of the product of the complements of the shares.
    // The transparency group of a palette color is written as a coverage mask, the union of its palette color coverages,
    // and the mask is composited once into the ink separation of each ink of the group, with the opacity α and the blend
    // mode B of the group, so the overlaps of the palette color do not get α twice. A palette color with the knockout
    // erases the inks that it has no component for. What is drawn beside the palette stack is drawn offscreen, erases the
    // inks below it and is drawn on the canvas; when the drawing has only the process inks, it gives the shares of cyan,
    // magenta and yellow as the complements of its red, green and blue instead, and is not drawn on the canvas. When the
    // composition ends, the shares of the process inks in each pixel are converted together, as one CMYK color, with the
    // color converter of the target, so that a palette color of the process inks looks as in the rendering mode
    // PaletteColorOrder, and the ink separation of each spot ink is tinted with the CMYK appearance of the ink; the colors
    // are multiplied into the canvas. Only the visible inks have ink separations: the separation of one ink does not depend
    // on the others.
    internal sealed class SkiaInkComposition : IDisposable
    {
        // The channels of a raster that hold inks: red, green and blue.
        private const int ChannelsOfRaster = 3;

        // The margin around the bounds of what a group writes, in pixels, for the antialiasing.
        private const int MarginOfBounds = 2;

        private readonly Skia_GraphicsTarget target;
        private readonly SkiaEncoding encoding;
        private readonly InkComposition settings;
        private readonly SKRectI bounds;              // The bounds of the rasters on the device of the canvas.
        private readonly SKBitmap mask;               // The coverage mask of a group, alpha only, or null when the clip is empty.
        private readonly SKCanvas maskCanvas;
        private SKRectI maskWritten = SKRectI.Empty;  // The part of the mask that the last group wrote.
        private readonly List<InkRaster> rasters = new List<InkRaster>();
        private readonly Dictionary<Ink, InkSlot> slots = new Dictionary<Ink, InkSlot>();

        // Open the ink composition of a drawing on the canvas of a graphics target, over the clip of the canvas. When the
        // drawing has only the process inks, the visible process inks get their ink separations at once, so that what is
        // drawn beside the palette stack before the first palette color gives them its complements.
        // target: the graphics target.
        // encoding: the encoding of the target, which writes the content of the groups.
        // settings: the settings of the composition.
        public SkiaInkComposition(Skia_GraphicsTarget target, SkiaEncoding encoding, InkComposition settings)
        {
            this.target = target;
            this.encoding = encoding;
            this.settings = settings;

            bounds = target.Canvas.DeviceClipBounds;
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return;

            mask = new SKBitmap(new SKImageInfo(bounds.Width, bounds.Height, SKColorType.Alpha8, SKAlphaType.Premul));
            maskCanvas = new SKCanvas(mask);
            maskCanvas.Clear(SKColors.Transparent);

            if (settings.ProcessInksOnly) {
                foreach (Ink ink in Ink.ProcessInks) {
                    if (settings.IsVisible(ink))
                        GetSlot(ink);
                }
            }
        }

        // Whether the clip of the canvas is empty, so that the composition draws nothing.
        private bool IsEmpty
        {
            get { return mask == null; }
        }

        // Write the transparency group of a palette color into the ink separations: its share of each visible ink that is
        // its component, with its α and B, and the erasure of the other visible inks with its α, when the palette color has
        // the knockout. A group that changes no visible ink is not written.
        // group: the transparency group, in the rendering mode Inks.
        public void WriteGroup(TransparencyGroup group)
        {
            if (IsEmpty)
                return;

            float intensity = target.Intensity;
            Dictionary<InkSlot, float> shares = new Dictionary<InkSlot, float>();
            foreach (InkComponent component in group.InkComponents) {
                if (settings.IsVisible(component.Ink))
                    shares[GetSlot(component.Ink)] = component.Factor * intensity;
            }

            List<InkSlot> erasures = new List<InkSlot>();
            if (group.Color.Knockout) {
                foreach (KeyValuePair<Ink, InkSlot> slot in slots) {
                    if (!HasComponent(group, slot.Key))
                        erasures.Add(slot.Value);
                }
            }

            if (shares.Count == 0 && erasures.Count == 0)
                return;

            SKRectI written = WriteMask(group);
            if (written.IsEmpty)
                return;

            using (SKPixmap maskPixels = mask.PeekPixels())
            using (SKImage maskImage = SKImage.FromPixels(maskPixels)) {
                foreach (InkRaster raster in rasters)
                    CompositeMask(raster, maskImage, written, shares, erasures, group.BlendMode, group.Opacity);
            }
        }

        // Draw what the drawing draws beside the palette stack, offscreen, and give it to the ink separations in its place:
        // it erases the inks below it with its alpha, or with only the process inks, it gives cyan, magenta and yellow the
        // complements of its red, green and blue. Without only the process inks, it is then drawn on the canvas.
        // draw: the drawing, which draws on the graphics target.
        public void DrawBeside(Action draw)
        {
            if (IsEmpty) {
                draw();
                return;
            }

            using (SKBitmap capture = new SKBitmap(new SKImageInfo(bounds.Width, bounds.Height, SKColorType.Rgba8888, SKAlphaType.Premul)))
            using (SKCanvas captureCanvas = new SKCanvas(capture)) {
                captureCanvas.Clear(SKColors.Transparent);
                captureCanvas.SetMatrix(GetMatrixToRasters());
                target.DrawOnCanvas(captureCanvas, draw);

                SKRectI drawn = FindDrawnBounds(capture);
                if (drawn.IsEmpty)
                    return;

                using (SKPixmap pixels = capture.PeekPixels())
                using (SKImage image = SKImage.FromPixels(pixels)) {
                    foreach (InkRaster raster in rasters)
                        CoverInks(raster, image, drawn);

                    if (!settings.ProcessInksOnly)
                        DrawOnCanvas(image, drawn, null);
                }
            }
        }

        // Compose the inks into the canvas: the process inks of each pixel converted together, and each spot ink tinted
        // with its CMYK appearance, multiplied into the canvas.
        public void ComposeIntoCanvas()
        {
            if (IsEmpty)
                return;

            ComposeProcessInksIntoCanvas();

            SKRectI all = new SKRectI(0, 0, bounds.Width, bounds.Height);
            foreach (InkRaster raster in rasters) {
                using (SKPixmap pixels = raster.Bitmap.PeekPixels())
                using (SKImage image = SKImage.FromPixels(pixels)) {
                    for (int channel = 0; channel < ChannelsOfRaster; ++channel) {
                        Ink ink = raster.Inks[channel];
                        if (ink == null || ink.IsProcessInk)
                            continue;

                        using (SKColorFilter channelAsGray = SKColorFilter.CreateColorMatrix(GetMatrixOfChannelAsGray(channel)))
                        using (SKColorFilter tint = CreateTint(ink))
                        using (SKColorFilter filter = SKColorFilter.CreateCompose(tint, channelAsGray))
                            DrawOnCanvas(image, all, paint => {
                                paint.ColorFilter = filter;
                                paint.BlendMode = SKBlendMode.Multiply;
                            });
                    }
                }
            }
        }

        // Convert the shares of the visible process inks in each pixel together, as one CMYK color, with the color
        // converter of the target and without its intensity, which the shares already have, and multiply the colors into
        // the canvas. A pixel without process inks is white, and leaves the canvas as it is. The rows are converted in
        // parallel, and each worker keeps the colors that it converted, by the lightnesses of the four inks, as the
        // pixels of a map repeat few colors.
        private void ComposeProcessInksIntoCanvas()
        {
            InkSlot[] processSlots = new InkSlot[Ink.ProcessInks.Count];
            bool hasProcessInk = false;
            for (int i = 0; i < processSlots.Length; ++i)
                hasProcessInk |= slots.TryGetValue(Ink.ProcessInks[i], out processSlots[i]);
            if (!hasProcessInk)
                return;

            int width = bounds.Width, height = bounds.Height;
            using (SKBitmap colors = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul)))
            using (SKPixmap colorPixels = colors.PeekPixels()) {
                SKPixmap[] inkPixels = new SKPixmap[processSlots.Length];
                try {
                    for (int i = 0; i < processSlots.Length; ++i) {
                        if (processSlots[i].Raster != null)
                            inkPixels[i] = processSlots[i].Raster.Bitmap.PeekPixels();
                    }

                    Parallel.For(0, height, () => new Dictionary<uint, uint>(), (y, state, converted) => {
                        Span<uint> row = MemoryMarshal.Cast<byte, uint>(colorPixels.GetPixelSpan().Slice(y * colorPixels.RowBytes, width * 4));
                        Span<byte> lightnesses = stackalloc byte[4];
                        for (int x = 0; x < width; ++x) {
                            for (int i = 0; i < 4; ++i) {
                                lightnesses[i] = (inkPixels[i] != null)
                                    ? inkPixels[i].GetPixelSpan()[y * inkPixels[i].RowBytes + x * 4 + processSlots[i].Channel]
                                    : (byte)255;
                            }

                            uint key = MemoryMarshal.Read<uint>(lightnesses);
                            uint color;
                            if (key == uint.MaxValue) {
                                color = uint.MaxValue;
                            }
                            else if (!converted.TryGetValue(key, out color)) {
                                SKColor rgb = target.ConvertColorAtFullIntensity(CmykColor.FromCmyk(1 - lightnesses[0] / 255F, 1 - lightnesses[1] / 255F,
                                                                                                    1 - lightnesses[2] / 255F, 1 - lightnesses[3] / 255F));
                                color = (uint)rgb.Red | ((uint)rgb.Green << 8) | ((uint)rgb.Blue << 16) | 0xFF000000u;
                                converted.Add(key, color);
                            }
                            row[x] = color;
                        }
                        return converted;
                    }, converted => { });
                }
                finally {
                    foreach (SKPixmap pixmap in inkPixels) {
                        if (pixmap != null)
                            pixmap.Dispose();
                    }
                }

                using (SKImage image = SKImage.FromPixels(colorPixels))
                    DrawOnCanvas(image, new SKRectI(0, 0, width, height), paint => paint.BlendMode = SKBlendMode.Multiply);
            }
        }

        // The ink separation of an ink: its channel in a raster, which the ink gets the first time that it is written.
        // ink: the ink.
        private InkSlot GetSlot(Ink ink)
        {
            InkSlot slot;
            if (!slots.TryGetValue(ink, out slot)) {
                InkRaster raster = (rasters.Count > 0) ? rasters[rasters.Count - 1] : null;
                int channel = (raster != null) ? Array.IndexOf(raster.Inks, null) : -1;
                if (channel < 0) {
                    raster = new InkRaster(bounds.Width, bounds.Height);
                    rasters.Add(raster);
                    channel = 0;
                }

                raster.Inks[channel] = ink;
                slot = new InkSlot(raster, channel);
                slots.Add(ink, slot);
            }
            return slot;
        }

        // Whether an ink is a component of a transparency group.
        // group: the transparency group.
        // ink: the ink.
        private static bool HasComponent(TransparencyGroup group, Ink ink)
        {
            foreach (InkComponent component in group.InkComponents) {
                if (component.Ink == ink)
                    return true;
            }
            return false;
        }

        // Write the coverage mask of a transparency group: its palette color coverages in one opaque color, at the
        // transformation of the canvas, after clearing what the last group wrote. Return the part of the rasters that it
        // wrote: the bounds of the symbols and the area clusters of its coverages, with a margin.
        // group: the transparency group.
        private SKRectI WriteMask(TransparencyGroup group)
        {
            if (!maskWritten.IsEmpty) {
                maskCanvas.Save();
                maskCanvas.ClipRect(SKRect.Create(maskWritten.Left, maskWritten.Top, maskWritten.Width, maskWritten.Height));
                maskCanvas.Clear(SKColors.Transparent);
                maskCanvas.Restore();
                maskWritten = SKRectI.Empty;
            }

            SKMatrix toRasters = GetMatrixToRasters();
            SKRect written = SKRect.Empty;
            maskCanvas.SetMatrix(toRasters);
            encoding.WriteContent(maskCanvas, group, SKColors.White, SKBlendMode.SrcOver, rectangle => {
                SKRect mapped = toRasters.MapRect(Skia_GraphicsTarget.GetSKRect(rectangle));
                written = written.IsEmpty ? mapped : SKRect.Union(written, mapped);
            });
            maskCanvas.ResetMatrix();

            if (written.IsEmpty)
                return SKRectI.Empty;

            SKRectI margined = SKRectI.Inflate(SKRectI.Ceiling(written, true), MarginOfBounds, MarginOfBounds);
            maskWritten = SKRectI.Intersect(margined, new SKRectI(0, 0, bounds.Width, bounds.Height));
            return maskWritten;
        }

        // Composite the coverage mask of a group into the ink separations of a raster, within a part of the rasters. Normal
        // moves the lightness L of each ink of the group toward the lightness 1 − s of its share s by the alpha a of the
        // mask and α: a product with 0 takes L to (1 − a) L, and a sum adds a (1 − s). Darken and Multiply act on the inks
        // of the group in one pass. An erased ink gets the lightness 1, the share 0, by the alpha a with Normal, and in a
        // pass of its own with the other blend modes. The channels that a pass does not change get the value that leaves
        // them as they are.
        // raster: the raster.
        // maskImage: the coverage mask.
        // part: the part of the rasters that the group wrote.
        // shares: the share of each ink of the group, by its ink separation.
        // erasures: the ink separations that the group erases.
        // blendMode: the blend mode B of the group.
        // opacity: the opacity α of the group.
        private void CompositeMask(InkRaster raster, SKImage maskImage, SKRectI part, Dictionary<InkSlot, float> shares, List<InkSlot> erasures,
                                   ColorBlendMode blendMode, float opacity)
        {
            float?[] channelShares = new float?[ChannelsOfRaster];
            bool[] channelErasures = new bool[ChannelsOfRaster];
            bool hasShares = false, hasErasures = false;
            for (int channel = 0; channel < ChannelsOfRaster; ++channel) {
                InkSlot slot = new InkSlot(raster, channel);
                float share;
                if (shares.TryGetValue(slot, out share)) {
                    channelShares[channel] = share;
                    hasShares = true;
                }
                else if (erasures.Contains(slot)) {
                    channelErasures[channel] = true;
                    hasErasures = true;
                }
            }
            if (!hasShares && !hasErasures)
                return;

            if (blendMode == ColorBlendMode.Normal) {
                for (int channel = 0; channel < ChannelsOfRaster; ++channel) {
                    if (channelErasures[channel])
                        channelShares[channel] = 0;
                }
                DrawMask(raster, maskImage, part, opacity, SKBlendMode.Multiply, channel => channelShares[channel].HasValue ? 0 : 1);
                DrawMask(raster, maskImage, part, opacity, SKBlendMode.Plus, channel => channelShares[channel].HasValue ? 1 - channelShares[channel].Value : 0);
                return;
            }

            if (hasShares) {
                SKBlendMode skBlendMode = (blendMode == ColorBlendMode.Darken) ? SKBlendMode.Darken : SKBlendMode.Multiply;
                DrawMask(raster, maskImage, part, opacity, skBlendMode, channel => channelShares[channel].HasValue ? 1 - channelShares[channel].Value : 1);
            }
            if (hasErasures)
                DrawMask(raster, maskImage, part, opacity, SKBlendMode.Screen, channel => channelErasures[channel] ? 1 : 0);
        }

        // Draw the coverage mask of a group on a raster in one color, within a part of the rasters: the color of each
        // channel, with the alpha of the mask times an opacity, in a blend mode.
        // raster: the raster.
        // maskImage: the coverage mask.
        // part: the part of the rasters.
        // opacity: the opacity.
        // blendMode: the blend mode.
        // valueOfChannel: the value of the color of each channel, from 0 to 1.
        private static void DrawMask(InkRaster raster, SKImage maskImage, SKRectI part, float opacity, SKBlendMode blendMode, Func<int, float> valueOfChannel)
        {
            SKColor color = new SKColor(ToByte(valueOfChannel(0)), ToByte(valueOfChannel(1)), ToByte(valueOfChannel(2)), 255);
            using (SKColorFilter colorOfMask = SKColorFilter.CreateBlendMode(color, SKBlendMode.SrcIn))
            using (SKPaint paint = new SKPaint()) {
                paint.Color = new SKColor(255, 255, 255, ToByte(opacity));
                paint.ColorFilter = colorOfMask;
                paint.BlendMode = blendMode;
                SKRect rect = SKRect.Create(part.Left, part.Top, part.Width, part.Height);
                raster.Canvas.DrawImage(maskImage, rect, rect, SKSamplingOptions.Default, paint);
            }
        }

        // Give the ink separations of a raster what is drawn beside the palette stack, within a part of the rasters: by the
        // alpha a of the drawing, each ink of the raster moves toward the lightness 1, the share 0, and with only the
        // process inks, cyan, magenta and yellow move toward the red, green and blue of the drawing, the complements of
        // their shares. As with Normal in CompositeMask, a product with 0 takes the lightness L to (1 − a) L, and a sum adds
        // a times the new lightness.
        // raster: the raster.
        // image: the drawing.
        // part: the part of the rasters that the drawing covers.
        private void CoverInks(InkRaster raster, SKImage image, SKRectI part)
        {
            float[] product = new float[20];
            float[] sum = new float[20];
            product[18] = sum[18] = 1;   // The alpha of the drawing.
            for (int channel = 0; channel < ChannelsOfRaster; ++channel) {
                Ink ink = raster.Inks[channel];
                if (ink == null) {
                    product[channel * 5 + 4] = 1;
                    continue;
                }

                int channelOfComplement = settings.ProcessInksOnly ? Ink.ProcessInks.IndexOf(ink) : -1;
                if (channelOfComplement >= 0 && channelOfComplement < ChannelsOfRaster)
                    sum[channel * 5 + channelOfComplement] = 1;
                else
                    sum[channel * 5 + 4] = 1;
            }

            using (SKColorFilter productFilter = SKColorFilter.CreateColorMatrix(product))
            using (SKColorFilter sumFilter = SKColorFilter.CreateColorMatrix(sum)) {
                DrawOnRaster(raster, image, part, productFilter, SKBlendMode.Multiply);
                DrawOnRaster(raster, image, part, sumFilter, SKBlendMode.Plus);
            }
        }

        // Draw an image of the size of the rasters on a raster through a color filter, in a blend mode, within a part.
        // raster: the raster.
        // image: the image.
        // part: the part of the rasters.
        // filter: the color filter.
        // blendMode: the blend mode.
        private static void DrawOnRaster(InkRaster raster, SKImage image, SKRectI part, SKColorFilter filter, SKBlendMode blendMode)
        {
            using (SKPaint paint = new SKPaint()) {
                paint.ColorFilter = filter;
                paint.BlendMode = blendMode;
                SKRect rect = SKRect.Create(part.Left, part.Top, part.Width, part.Height);
                raster.Canvas.DrawImage(image, rect, rect, SKSamplingOptions.Default, paint);
            }
        }

        // Draw an image of the size of the rasters on the canvas of the target, at the place of the rasters on its device,
        // within a part of the rasters.
        // image: the image.
        // part: the part of the rasters.
        // preparePaint: sets the paint, or null for a plain drawing over what is on the canvas.
        private void DrawOnCanvas(SKImage image, SKRectI part, Action<SKPaint> preparePaint)
        {
            SKCanvas canvas = target.Canvas;
            using (SKPaint paint = new SKPaint()) {
                if (preparePaint != null)
                    preparePaint(paint);
                canvas.Save();
                canvas.ResetMatrix();
                SKRect source = SKRect.Create(part.Left, part.Top, part.Width, part.Height);
                SKRect destination = SKRect.Create(bounds.Left + part.Left, bounds.Top + part.Top, part.Width, part.Height);
                canvas.DrawImage(image, source, destination, SKSamplingOptions.Default, paint);
                canvas.Restore();
            }
        }

        // The transformation from the coordinates of the drawing to the pixels of the rasters: that of the canvas, moved by
        // the place of the rasters on its device.
        private SKMatrix GetMatrixToRasters()
        {
            return SKMatrix.Concat(SKMatrix.CreateTranslation(-bounds.Left, -bounds.Top), target.Canvas.TotalMatrix);
        }

        // The color matrix that gives a channel of an opaque raster as a gray, in red, green and blue.
        // channel: the channel: 0 for red, 1 for green, 2 for blue.
        private static float[] GetMatrixOfChannelAsGray(int channel)
        {
            float[] matrix = new float[20];
            for (int row = 0; row < ChannelsOfRaster; ++row)
                matrix[row * 5 + channel] = 1;
            matrix[18] = 1;
            return matrix;
        }

        // The color filter that tints the lightness 1 − s of the share s of an ink, which a gray gives in red, green and
        // blue: the CMYK appearance of the ink times s, with the color converter of the target and without its intensity,
        // which the shares already have.
        // ink: the ink.
        private SKColorFilter CreateTint(Ink ink)
        {
            byte[] alpha = new byte[256], red = new byte[256], green = new byte[256], blue = new byte[256];
            CmykColor appearance = ink.Appearance;
            for (int lightness = 0; lightness < 256; ++lightness) {
                float share = 1 - lightness / 255F;
                SKColor tint = target.ConvertColorAtFullIntensity(CmykColor.FromCmyk(appearance.Cyan * share, appearance.Magenta * share,
                                                                                     appearance.Yellow * share, appearance.Black * share));
                red[lightness] = tint.Red;
                green[lightness] = tint.Green;
                blue[lightness] = tint.Blue;
            }
            for (int value = 0; value < 256; ++value)
                alpha[value] = (byte)value;
            return SKColorFilter.CreateTable(alpha, red, green, blue);
        }

        // The bounds of the pixels that a drawing of the size of the rasters covers: those that are not transparent.
        // capture: the drawing.
        private static SKRectI FindDrawnBounds(SKBitmap capture)
        {
            ReadOnlySpan<byte> pixels = capture.GetPixelSpan();
            int rowBytes = capture.RowBytes, width = capture.Width;
            int left = width, top = -1, right = -1, bottom = -1;
            for (int y = 0; y < capture.Height; ++y) {
                ReadOnlySpan<uint> row = MemoryMarshal.Cast<byte, uint>(pixels.Slice(y * rowBytes, width * 4));
                int first = row.IndexOfAnyExcept(0u);
                if (first < 0)
                    continue;

                if (top < 0)
                    top = y;
                bottom = y;
                left = Math.Min(left, first);
                right = Math.Max(right, row.LastIndexOfAnyExcept(0u));
            }

            return (top < 0) ? SKRectI.Empty : new SKRectI(left, top, right + 1, bottom + 1);
        }

        // A value from 0 to 1 as a byte.
        // value: the value.
        private static byte ToByte(float value)
        {
            return (byte)Math.Round(255 * Math.Max(0, Math.Min(1, value)));
        }

        public void Dispose()
        {
            foreach (InkRaster raster in rasters)
                raster.Dispose();
            rasters.Clear();
            slots.Clear();
            if (maskCanvas != null)
                maskCanvas.Dispose();
            if (mask != null)
                mask.Dispose();
        }

        // An opaque raster of the size of the clip of the canvas, whose red, green and blue hold the ink separations of up
        // to three inks as lightnesses. A channel without an ink is white.
        private sealed class InkRaster : IDisposable
        {
            public readonly SKBitmap Bitmap;
            public readonly SKCanvas Canvas;
            public readonly Ink[] Inks = new Ink[ChannelsOfRaster];

            // Make a raster in which each ink has the share 0.
            // width, height: the size of the raster.
            public InkRaster(int width, int height)
            {
                Bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
                Canvas = new SKCanvas(Bitmap);
                Canvas.Clear(SKColors.White);
            }

            public void Dispose()
            {
                Canvas.Dispose();
                Bitmap.Dispose();
            }
        }

        // The ink separation of an ink: a channel of a raster.
        private struct InkSlot : IEquatable<InkSlot>
        {
            public readonly InkRaster Raster;
            public readonly int Channel;

            public InkSlot(InkRaster raster, int channel)
            {
                Raster = raster;
                Channel = channel;
            }

            public bool Equals(InkSlot other)
            {
                return Raster == other.Raster && Channel == other.Channel;
            }

            public override bool Equals(object obj)
            {
                return obj is InkSlot && Equals((InkSlot)obj);
            }

            public override int GetHashCode()
            {
                return Raster.GetHashCode() * 3 + Channel;
            }
        }
    }
}
