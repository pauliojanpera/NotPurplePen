using System;
using System.Buffers;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace PurplePen.MapModel
{
    using PurplePen.Graphics2D;
    using SkiaSharp;

    // The colorant composition of a drawing on the canvas of a Skia graphics target, in the rendering mode Colorants
    // (specification, section 04, "The rendering modes"). The colorant separation of each visible colorant is a plane
    // of the size of the clip of the canvas, whose byte at each pixel is the share s of the colorant, from 0 to 255.
    // The transparency group of a palette color is written as a coverage mask, the union of its palette color
    // coverages, and the mask is composited once into the colorant separation of each colorant of the group, with the
    // opacity α and the blend mode B of the group, so the overlaps of the palette color do not get α twice: by the
    // alpha of the mask times α, the share s moves toward the share that B gives with the share S of the group in the
    // blending color space of the colorant. Normal gives S, Darken the larger of s and S, and Multiply the complement
    // of the product of the complements, 1 − (1 − s)(1 − S). A palette color with the knockout erases the colorants
    // that it has no component for: it moves their shares toward 0. What is drawn beside the palette stack is drawn
    // offscreen, erases the colorants below it with its alpha and is drawn on the canvas; when the drawing has only the
    // process colorants, it gives the shares of cyan, magenta and yellow as the complements of its red, green and blue
    // instead, and is not drawn on the canvas. When the composition ends, the shares of the process colorants in each
    // pixel are converted together, as one CMYK color, with the color converter of the target, so that a palette color
    // of the process colorants looks as in the rendering mode PaletteColorOrder, and each spot colorant gives the tint
    // of its share, its CMYK appearance times the share; the product of the colors of each pixel is multiplied into the
    // canvas. Only the visible colorants have colorant separations: the separation of one colorant does not depend on
    // the others. The planes are written in bands of rows, in parallel, and a group writes only the pixels that its
    // mask covers. When the settings name a receiver of the colorant separations (ColorantComposition.Receiver), the
    // composition keeps the context layer too: in each pixel that a group covers, the number of its palette color, and
    // in each pixel that what is drawn beside the palette stack covers, none. When the composition ends, the receiver gets
    // the colorant separations and the context layer in place of their composition into the canvas.
    internal sealed class SkiaColorantComposition : IDisposable
    {
        // The number of rows in a band of the planes, which one worker writes.
        private const int RowsOfBand = 16;

        // The margin around the bounds of what a group writes, in pixels, for the antialiasing.
        private const int MarginOfBounds = 2;

        // A pixel of Rgba8888 that is opaque white: the color of a pixel without colorant.
        private const uint White = 0xFFFFFFFFu;

        private readonly Skia_GraphicsTarget target;
        private readonly SkiaEncoding encoding;
        private readonly ColorantComposition settings;
        private readonly SKRectI bounds;              // The bounds of the planes on the device of the canvas.
        private readonly SKBitmap mask;               // The coverage mask of a group, alpha only, or null when the clip is empty.
        private readonly SKCanvas maskCanvas;
        private SKRectI maskWritten = SKRectI.Empty;  // The part of the mask that the last group wrote.
        private readonly List<ColorantSeparation> separations = new List<ColorantSeparation>();
        private readonly Dictionary<Colorant, ColorantSeparation> separationsByColorant = new Dictionary<Colorant, ColorantSeparation>();
        private readonly ushort[] context;            // The context layer, which the shared pool lends, or null without a receiver.
        private readonly List<SymColor> contextColors = new List<SymColor>();   // The palette colors of the context layer, by their numbers less 1.
        private readonly Dictionary<SymColor, ushort> numbersOfContextColors = new Dictionary<SymColor, ushort>();

        // Open the colorant composition of a drawing on the canvas of a graphics target, over the clip of the canvas.
        // When the drawing has only the process colorants, the visible process colorants get their colorant separations
        // at once, so that what is drawn beside the palette stack before the first palette color gives them its
        // complements.
        // target: the graphics target.
        // encoding: the encoding of the target, which writes the content of the groups.
        // settings: the settings of the composition.
        public SkiaColorantComposition(Skia_GraphicsTarget target, SkiaEncoding encoding, ColorantComposition settings)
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

            if (settings.Receiver != null) {
                context = ArrayPool<ushort>.Shared.Rent(bounds.Width * bounds.Height);
                Array.Clear(context, 0, bounds.Width * bounds.Height);
            }

            if (HasOnlyProcessColorants) {
                foreach (Colorant colorant in Colorant.ProcessColorants) {
                    if (settings.IsVisible(colorant))
                        GetSeparation(colorant);
                }
            }
        }

        // Whether the clip of the canvas is empty, so that the composition draws nothing.
        private bool IsEmpty
        {
            get { return mask == null; }
        }

        // Whether the drawing has only the process colorants: its coloring technique is laser printing
        // (ColorantComposition.ColoringTechnique).
        private bool HasOnlyProcessColorants
        {
            get { return settings.ColoringTechnique == ColoringTechnique.LaserPrinting; }
        }

        // Write the transparency group of a palette color into the colorant separations: its share of each visible
        // colorant that is its component, with its α and B, and the erasure of the other visible colorants with its α,
        // when the palette color has the knockout. A group that changes no visible colorant is not written.
        // group: the transparency group, in the rendering mode Colorants.
        public void WriteGroup(TransparencyGroup group)
        {
            if (IsEmpty)
                return;

            float intensity = target.Intensity;
            List<ColorantStep> steps = new List<ColorantStep>();
            foreach (InkComponent component in group.InkComponents) {
                if (settings.IsVisible(component.Colorant))
                    steps.Add(new ColorantStep(GetSeparation(component.Colorant).Plane, group.BlendMode, component.Factor * intensity, group.Opacity));
            }

            if (group.Color.Knockout) {
                foreach (ColorantSeparation separation in separations) {
                    if (!HasComponent(group, separation.Colorant))
                        steps.Add(new ColorantStep(separation.Plane, ColorBlendMode.Normal, 0, group.Opacity));
                }
            }

            if (steps.Count == 0)
                return;

            SKRectI written = WriteMask(group);
            if (!written.IsEmpty)
                CompositeMask(written, steps, (context != null) ? NumberOfContextColor(group.Color) : (ushort)0);
        }

        // The number of a palette color in the context layer, which it gets the first time that it is written: the
        // groups are written in the order of the palette stack, so a later number is above an earlier one.
        // color: the palette color.
        private ushort NumberOfContextColor(SymColor color)
        {
            ushort number;
            if (!numbersOfContextColors.TryGetValue(color, out number)) {
                if (contextColors.Count == ushort.MaxValue)
                    throw new InvalidOperationException("The context layer has a number for at most " + ushort.MaxValue + " palette colors.");
                contextColors.Add(color);
                number = (ushort)contextColors.Count;
                numbersOfContextColors.Add(color, number);
            }
            return number;
        }

        // Draw what the drawing draws beside the palette stack, offscreen, and give it to the colorant separations in
        // its place: it erases the colorants below it with its alpha, or with only the process colorants, it gives
        // cyan, magenta and yellow the complements of its red, green and blue. Without only the process colorants, it
        // is then drawn on the canvas.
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
                captureCanvas.SetMatrix(GetMatrixToPlanes());
                target.DrawOnCanvas(captureCanvas, draw);

                SKRectI drawn = FindDrawnBounds(capture);
                if (drawn.IsEmpty)
                    return;

                CoverColorants(capture, drawn);

                if (!HasOnlyProcessColorants) {
                    using (SKPixmap pixels = capture.PeekPixels())
                    using (SKImage image = SKImage.FromPixels(pixels))
                        DrawOnCanvas(image, drawn, null);
                }
            }
        }

        // End the composition: give the colorant separations and the context layer to the receiver of the settings, or
        // without a receiver, compose them into the canvas.
        public void Finish()
        {
            if (IsEmpty)
                return;

            if (settings.Receiver != null) {
                Dictionary<Colorant, byte[]> planes = new Dictionary<Colorant, byte[]>();
                foreach (ColorantSeparation separation in separations)
                    planes.Add(separation.Colorant, separation.Plane);
                settings.Receiver.Receive(new ColorantSeparations(bounds.Width, bounds.Height, planes, context, contextColors.AsReadOnly()));
            }
            else {
                ComposeIntoCanvas();
            }
        }

        // Compose the colorants into the canvas: in each pixel, the shares of the visible process colorants converted
        // together, as one CMYK color, with the color converter of the target and without its intensity, which the
        // shares already have, times the tint of the share of each visible spot colorant, multiplied into the canvas. A
        // pixel without colorants is white, and leaves the canvas as it is. Each worker keeps the colors that it
        // converted, by the shares of the four process colorants, as the pixels of a map repeat few colors.
        private void ComposeIntoCanvas()
        {

            byte[][] processPlanes = new byte[Colorant.ProcessColorants.Count][];
            bool hasProcessInk = false;
            for (int i = 0; i < processPlanes.Length; ++i) {
                ColorantSeparation separation;
                if (separationsByColorant.TryGetValue(Colorant.ProcessColorants[i], out separation)) {
                    processPlanes[i] = separation.Plane;
                    hasProcessInk = true;
                }
            }

            List<ColorantSeparation> spotSeparations = separations.FindAll(separation => !separation.Colorant.IsProcessColorant);
            byte[][] spotPlanes = spotSeparations.ConvertAll(separation => separation.Plane).ToArray();
            uint[][] spotTints = spotSeparations.ConvertAll(separation => GetTints(separation.Colorant)).ToArray();
            if (!hasProcessInk && spotPlanes.Length == 0)
                return;

            int width = bounds.Width, height = bounds.Height;
            using (SKBitmap colors = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul))) {
                int colorRowBytes = colors.RowBytes;
                int bands = (height + RowsOfBand - 1) / RowsOfBand;
                Parallel.For(0, bands, () => new Dictionary<uint, uint>(), (band, state, converted) => {
                    Span<byte> colorPixels = colors.GetPixelSpan();
                    int top = band * RowsOfBand, bottom = Math.Min(height, top + RowsOfBand);
                    uint lastShares = 0, lastColor = White;
                    for (int y = top; y < bottom; ++y) {
                        Span<uint> row = MemoryMarshal.Cast<byte, uint>(colorPixels.Slice(y * colorRowBytes, width * 4));
                        int start = y * width;
                        for (int x = 0; x < width; ++x) {
                            uint processShares = 0;
                            for (int i = 0; i < processPlanes.Length; ++i) {
                                if (processPlanes[i] != null)
                                    processShares |= (uint)processPlanes[i][start + x] << (8 * i);
                            }

                            if (processShares != lastShares) {
                                lastColor = (processShares == 0) ? White : ConvertProcessShares(processShares, converted);
                                lastShares = processShares;
                            }

                            uint color = lastColor;
                            for (int i = 0; i < spotPlanes.Length; ++i) {
                                byte share = spotPlanes[i][start + x];
                                if (share != 0)
                                    color = MultiplyColors(color, spotTints[i][share]);
                            }
                            row[x] = color;
                        }
                    }
                    return converted;
                }, converted => { });

                using (SKPixmap pixels = colors.PeekPixels())
                using (SKImage image = SKImage.FromPixels(pixels))
                    DrawOnCanvas(image, new SKRectI(0, 0, width, height), paint => paint.BlendMode = SKBlendMode.Multiply);
            }
        }

        // The color of the shares of the four process colorants in a pixel, converted together as one CMYK color, as a
        // pixel of Rgba8888, from the colors that the worker converted, or converted and kept.
        // processShares: the shares of cyan, magenta, yellow and black, one byte each, from the lowest.
        // converted: the colors that the worker converted, by the shares.
        private uint ConvertProcessShares(uint processShares, Dictionary<uint, uint> converted)
        {
            uint color;
            if (!converted.TryGetValue(processShares, out color)) {
                SKColor rgb = target.ConvertColorAtFullIntensity(CmykColor.FromCmyk((processShares & 0xFF) / 255F, ((processShares >> 8) & 0xFF) / 255F,
                                                                                    ((processShares >> 16) & 0xFF) / 255F, (processShares >> 24) / 255F));
                color = ToPixel(rgb);
                converted.Add(processShares, color);
            }
            return color;
        }

        // The tints of a colorant, as pixels of Rgba8888, by its share from 0 to 255: the CMYK appearance of the
        // colorant times the share, with the color converter of the target and without its intensity, which the shares
        // already have.
        // colorant: the colorant.
        private uint[] GetTints(Colorant colorant)
        {
            uint[] tints = new uint[256];
            CmykColor appearance = colorant.Appearance;
            for (int share = 0; share < tints.Length; ++share) {
                float factor = share / 255F;
                tints[share] = ToPixel(target.ConvertColorAtFullIntensity(CmykColor.FromCmyk(appearance.Cyan * factor, appearance.Magenta * factor,
                                                                                               appearance.Yellow * factor, appearance.Black * factor)));
            }
            return tints;
        }

        // The colorant separation of a colorant, which the colorant gets the first time that it is written.
        // colorant: the colorant.
        private ColorantSeparation GetSeparation(Colorant colorant)
        {
            ColorantSeparation separation;
            if (!separationsByColorant.TryGetValue(colorant, out separation)) {
                separation = new ColorantSeparation(colorant, bounds.Width * bounds.Height);
                separations.Add(separation);
                separationsByColorant.Add(colorant, separation);
            }
            return separation;
        }

        // Whether a colorant is a component of a transparency group.
        // group: the transparency group.
        // colorant: the colorant.
        private static bool HasComponent(TransparencyGroup group, Colorant colorant)
        {
            foreach (InkComponent component in group.InkComponents) {
                if (component.Colorant == colorant)
                    return true;
            }
            return false;
        }

        // Write the coverage mask of a transparency group: its palette color coverages in one opaque color, at the
        // transformation of the canvas, after clearing what the last group wrote. Return the part of the planes that it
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

            SKMatrix toPlanes = GetMatrixToPlanes();
            SKRect written = SKRect.Empty;
            maskCanvas.SetMatrix(toPlanes);
            encoding.WriteContent(maskCanvas, group, SKColors.White, SKBlendMode.SrcOver, rectangle => {
                SKRect mapped = toPlanes.MapRect(Skia_GraphicsTarget.GetSKRect(rectangle));
                written = written.IsEmpty ? mapped : SKRect.Union(written, mapped);
            });
            maskCanvas.ResetMatrix();

            if (written.IsEmpty)
                return SKRectI.Empty;

            SKRectI margined = SKRectI.Inflate(SKRectI.Ceiling(written, true), MarginOfBounds, MarginOfBounds);
            maskWritten = SKRectI.Intersect(margined, new SKRectI(0, 0, bounds.Width, bounds.Height));
            return maskWritten;
        }

        // Composite the coverage mask of a group into the colorant separations, within a part of the planes: in each
        // run of pixels of a row that the mask covers, each step of the group moves the shares of its colorant, and the
        // context layer, when there is one, gets the number of the palette color of the group.
        // part: the part of the planes that the group wrote.
        // steps: the steps of the group, one for each colorant that it changes.
        // number: the number of the palette color of the group in the context layer.
        private void CompositeMask(SKRectI part, List<ColorantStep> steps, ushort number)
        {
            int width = bounds.Width, maskRowBytes = mask.RowBytes;
            ForEachBand(part, (top, bottom) => {
                ReadOnlySpan<byte> maskPixels = mask.GetPixelSpan();
                for (int y = top; y < bottom; ++y) {
                    ReadOnlySpan<byte> coverages = maskPixels.Slice(y * maskRowBytes, width);
                    int x = part.Left;
                    while (x < part.Right) {
                        int start = coverages.Slice(x, part.Right - x).IndexOfAnyExcept((byte)0);
                        if (start < 0)
                            break;
                        start += x;
                        int length = coverages.Slice(start, part.Right - start).IndexOf((byte)0);
                        int end = (length < 0) ? part.Right : start + length;
                        foreach (ColorantStep step in steps)
                            step.Write(coverages, step.Plane.AsSpan(y * width, width), start, end);
                        if (context != null)
                            context.AsSpan(y * width + start, end - start).Fill(number);
                        x = end;
                    }
                }
            });
        }

        // Give the colorant separations what is drawn beside the palette stack, within a part of the planes: by the
        // alpha a of the drawing, the share of each colorant moves toward 0, and with only the process colorants, the
        // shares of cyan, magenta and yellow move toward the complements of the red, green and blue of the drawing. A
        // pixel of the drawing has no palette color in the context layer.
        // capture: the drawing, of the size of the planes, with premultiplied alpha.
        // part: the part of the planes that the drawing covers.
        private void CoverColorants(SKBitmap capture, SKRectI part)
        {
            int width = bounds.Width, captureRowBytes = capture.RowBytes;
            ColorantSeparation[] covered = separations.ToArray();
            int[] channelsOfComplements = new int[covered.Length];
            for (int i = 0; i < covered.Length; ++i) {
                int index = Colorant.ProcessColorants.IndexOf(covered[i].Colorant);
                channelsOfComplements[i] = (HasOnlyProcessColorants && index >= 0 && index < 3) ? index : -1;
            }

            ForEachBand(part, (top, bottom) => {
                ReadOnlySpan<byte> pixels = capture.GetPixelSpan();
                for (int y = top; y < bottom; ++y) {
                    ReadOnlySpan<byte> row = pixels.Slice(y * captureRowBytes, width * 4);
                    for (int x = part.Left; x < part.Right; ++x) {
                        int alpha = row[x * 4 + 3];
                        if (alpha == 0)
                            continue;
                        if (context != null)
                            context[y * width + x] = 0;

                        for (int i = 0; i < covered.Length; ++i) {
                            int channel = channelsOfComplements[i];
                            int complement = (channel >= 0) ? alpha - row[x * 4 + channel] : 0;
                            ref byte share = ref covered[i].Plane[y * width + x];
                            share = (byte)Math.Min(255, (share * (255 - alpha) + 127) / 255 + complement);
                        }
                    }
                }
            });
        }

        // Write the planes in the bands of rows of a part of them, in parallel.
        // part: the part of the planes.
        // write: the writing of a band, which gets its first row and the row after its last.
        private static void ForEachBand(SKRectI part, Action<int, int> write)
        {
            int bands = (part.Height + RowsOfBand - 1) / RowsOfBand;
            Parallel.For(0, bands, band => {
                int top = part.Top + band * RowsOfBand;
                write(top, Math.Min(part.Bottom, top + RowsOfBand));
            });
        }

        // Draw an image of the size of the planes on the canvas of the target, at the place of the planes on its device,
        // within a part of the planes.
        // image: the image.
        // part: the part of the planes.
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

        // The transformation from the coordinates of the drawing to the pixels of the planes: that of the canvas, moved by
        // the place of the planes on its device.
        private SKMatrix GetMatrixToPlanes()
        {
            return SKMatrix.Concat(SKMatrix.CreateTranslation(-bounds.Left, -bounds.Top), target.Canvas.TotalMatrix);
        }

        // The bounds of the pixels that a drawing of the size of the planes covers: those that are not transparent.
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

        // The product of two pixels of Rgba8888 in red, green and blue, opaque.
        private static uint MultiplyColors(uint first, uint second)
        {
            uint product = 0xFF000000u;
            for (int shift = 0; shift < 24; shift += 8)
                product |= ((((first >> shift) & 0xFF) * ((second >> shift) & 0xFF) + 127) / 255) << shift;
            return product;
        }

        // A color as an opaque pixel of Rgba8888.
        private static uint ToPixel(SKColor color)
        {
            return (uint)color.Red | ((uint)color.Green << 8) | ((uint)color.Blue << 16) | 0xFF000000u;
        }

        // A value from 0 to 1 as a byte.
        // value: the value.
        private static byte ToByte(float value)
        {
            return (byte)Math.Round(255 * Math.Max(0, Math.Min(1, value)));
        }

        public void Dispose()
        {
            foreach (ColorantSeparation separation in separations)
                separation.Dispose();
            separations.Clear();
            separationsByColorant.Clear();
            if (context != null)
                ArrayPool<ushort>.Shared.Return(context);
            if (maskCanvas != null)
                maskCanvas.Dispose();
            if (mask != null)
                mask.Dispose();
        }

        // The colorant separation of a colorant: the share of the colorant in each pixel, from 0 to 255, row by row, in
        // a plane that the shared pool of arrays lends until the composition is disposed.
        private sealed class ColorantSeparation : IDisposable
        {
            public readonly Colorant Colorant;
            public readonly byte[] Plane;

            // Make the colorant separation of a colorant, in which the colorant has the share 0.
            // colorant: the colorant.
            // size: the number of pixels of the plane.
            public ColorantSeparation(Colorant colorant, int size)
            {
                Colorant = colorant;
                Plane = ArrayPool<byte>.Shared.Rent(size);
                Array.Clear(Plane, 0, size);
            }

            public void Dispose()
            {
                ArrayPool<byte>.Shared.Return(Plane);
            }
        }

        // A step of the composition of a transparency group into the colorant separation of one colorant: by the alpha
        // of the coverage mask times the opacity α of the group, the share s of each pixel moves toward the share that
        // the blend mode B of the group gives with the share S of the group in the colorant.
        private sealed class ColorantStep
        {
            public readonly byte[] Plane;
            private readonly ColorBlendMode blendMode;
            private readonly float share;
            private readonly float opacity;
            private readonly byte[] sharesUnderFullCoverage = new byte[256];  // The new share of each share, where the mask covers the pixel.

            // Make a step.
            // plane: the colorant separation of the colorant.
            // blendMode: the blend mode B of the group.
            // share: the share S of the group in the colorant, from 0 to 1.
            // opacity: the opacity α of the group.
            public ColorantStep(byte[] plane, ColorBlendMode blendMode, float share, float opacity)
            {
                Plane = plane;
                this.blendMode = blendMode;
                this.share = share;
                this.opacity = opacity;
                for (int s = 0; s < sharesUnderFullCoverage.Length; ++s)
                    sharesUnderFullCoverage[s] = Blend(s, opacity);
            }

            // Write the step into a row of the colorant separation, from start up to end.
            // coverages: the row of the coverage mask.
            // shares: the row of the colorant separation.
            // start, end: the pixels of the row that the step writes.
            public void Write(ReadOnlySpan<byte> coverages, Span<byte> shares, int start, int end)
            {
                for (int x = start; x < end; ++x) {
                    byte coverage = coverages[x];
                    shares[x] = (coverage == 255) ? sharesUnderFullCoverage[shares[x]] : Blend(shares[x], coverage / 255F * opacity);
                }
            }

            // A share s, moved by an alpha toward the share that the blend mode gives.
            // s: the share, from 0 to 255.
            // alpha: the alpha, from 0 to 1.
            private byte Blend(int s, float alpha)
            {
                float current = s / 255F;
                float blended = (blendMode == ColorBlendMode.Normal) ? share
                              : (blendMode == ColorBlendMode.Darken) ? Math.Max(current, share)
                              : current + share - current * share;
                return ToByte(current + alpha * (blended - current));
            }
        }
    }
}
