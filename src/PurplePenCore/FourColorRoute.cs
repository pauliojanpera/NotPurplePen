using System;
using System.Buffers;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;

using PurplePen.MapModel;
using PurplePen.Graphics2D;

namespace PurplePen
{
    // The four-color route: it draws a page of a map display on the grid of a device and reduces it to the bits of the
    // process colorants that the device gets. The map display draws the separations of its presentation in the process
    // colorants (DrawingTarget.Separations), supersampled and without antialiasing. The drawing gives the colorant
    // separations of the subsamples and its context layer to the composite depth reduction function
    // (CompositeDepthReduction), which reduces each result pixel once with the methods of the topmost use of an ink in it.
    // A use has the method that the presentation gives to it, or to the IOF color that the palette color is
    // (MapDisplay.DepthReductionMethodSource), and otherwise its colorants have the default: the methods that the presentation
    // gives to the process colorants, or the default screens of the device (DeviceProfile.GetDefaultMethod). The model-based error
    // diffusion makes its dots for the spread of the colorants on the paper of the device.
    //
    // A device that makes the dots itself separates the colors that it gets in RGB: those of the images, and, of a
    // presentation in RGB, the colors in which its palette colors composite (ColorsOfPage).
    public sealed class FourColorRoute
    {
        // The subsamples to an inch, across and down: squares of 1/2400 in. A resolution of the device that does not divide
        // them has the nearest whole number of subsamples to a result pixel.
        private const int SubsamplesPerInch = 2400;

        // The size of a tile of the page, in subsamples. The route draws the page in tiles that lie at the same places of the
        // page whatever part of it is reduced. A drawing cuts the lines at its border, which moves their edges, so only the
        // same tiles give the same bits. A tile is a block of the model-based error diffusion too.
        private const int TileWidth = 2048, TileHeight = 512;

        // The most subsamples of a band of a coarse input.
        private const int MaxSubsamplesOfCoarseBand = 6 << 20;

        // The most subsamples across and down of a pixel of an image that the device prints.
        private const int MaxSubsamplesOfImagePixel = 4;

        private readonly MapDisplay mapDisplay;
        private readonly DeviceProfile device;
        private readonly Matrix mapToPixels;
        private readonly float? imageResolution;
        private readonly ColorsOfPage colorsOfPage;         // Null for a page that the map display draws as colorant separations.
        private readonly Func<PaletteColorUse, DepthReductionMethod[]> getMethodsOfUse;
        private readonly DepthReductionMethod[] methodsWithoutPaletteColor;
        private readonly SubsampleGrid gridOfDevice;        // Of the bits that the device gets.
        private readonly BlocksOfPage tiles;

        // Make the route of a page.
        // mapDisplay: the map display, which the route draws as it is now, at full intensity, with the depth reduction methods
        //   of its presentation. A process colorant that it hides has no bits, and the others have the same bits as without
        //   hidden colorants.
        // device: the device. A process colorant that it does not print has no bits.
        // page, scaleRatio, turned: as in the transformation of the page (CreateMapToPixels).
        // imageResolution: the pixels to an inch of the image of the page that the device prints, or null when the page is no image.
        public FourColorRoute(MapDisplay mapDisplay, DeviceProfile device, RectangleF page, float scaleRatio, bool turned, float? imageResolution = null)
        {
            this.device = device;
            this.imageResolution = imageResolution;
            MapPresentation presentation = mapDisplay.Drawing.Presentation with { Medium = PresentationMedium.Paper, Colorants = PresentationColorants.Cmyk };
            this.mapDisplay = mapDisplay.CloneForOutput(presentation, DrawingTarget.Separations);
            this.mapDisplay.HiddenColorants = Colorant.ProcessColorants.Except(device.Colorants).Union(mapDisplay.HiddenColorants).ToList();
            if (device.HasOwnDots && mapDisplay.Drawing.Presentation.Colorants == PresentationColorants.Rgb)
                colorsOfPage = new ColorsOfPage(mapDisplay.CloneForOutput(mapDisplay.Drawing.Presentation, DrawingTarget.Separations), this.mapDisplay);

            mapToPixels = CreateMapToPixels(device, page, scaleRatio, turned);
            gridOfDevice = new SubsampleGrid(GetSubsamplesOfPixel(device.SamplesPerInchAcross), GetSubsamplesOfPixel(device.SamplesPerInchDown));
            tiles = new BlocksOfPage(new Size(TileWidth / gridOfDevice.SubsamplesAcross, TileHeight / gridOfDevice.SubsamplesDown));

            IDepthReductionMethodSource methods = this.mapDisplay.DepthReductionMethodSource;
            Func<Colorant, DepthReductionMethod> defaultOfColorant = colorant => methods.GetMethodOfProcessColorant(colorant) ?? device.GetDefaultMethod(colorant);
            IInkSource inkSource = this.mapDisplay.InkSource;
            Func<Ink, DepthReductionMethod[]> selectMethods = ink =>
                DepthReductionMethod.SelectMethods(ink, Colorant.ProcessColorants, defaultOfColorant)
                    .Select(method => method.OnGrid(device.SamplesPerInchAcross, device.SamplesPerInchDown)).ToArray();
            methodsWithoutPaletteColor = selectMethods(null);
            getMethodsOfUse = use => selectMethods(WithMethodOfUse(inkSource.GetInk(use.Color), use, methods));
        }

        // The transformation from the map to the result pixels, from the top left corner of the page.
        public Matrix MapToPixels
        {
            get { return mapToPixels.Clone(); }
        }

        // Create the transformation from the map to the result pixels of a page, from its top left corner.
        // device: the device.
        // page: the page on the map.
        // scaleRatio: the ratio of the print scale to the map scale (CourseView.ScaleRatio).
        // turned: whether the page is turned a quarter turn clockwise.
        public static Matrix CreateMapToPixels(DeviceProfile device, RectangleF page, float scaleRatio, bool turned)
        {
            // The map in inches, turned on request, in result pixels.
            float inchesOfUnit = 1 / 25.4F / scaleRatio;
            Matrix mapToPixels = new Matrix(1, 0, 0, 1, -page.Left, -page.Bottom);
            mapToPixels.Multiply(new Matrix(inchesOfUnit, 0, 0, -inchesOfUnit, 0, 0), MatrixOrder.Append);
            if (turned)
                mapToPixels.Multiply(new Matrix(0, 1, -1, 0, page.Height * inchesOfUnit, 0), MatrixOrder.Append);
            mapToPixels.Multiply(new Matrix(device.SamplesPerInchAcross, 0, 0, device.SamplesPerInchDown, 0, 0), MatrixOrder.Append);
            return mapToPixels;
        }

        // The result pixels of a page on the grid of a device, across and down.
        // device, page, scaleRatio, turned: as in the transformation of the page.
        public static Size GetPageSize(DeviceProfile device, RectangleF page, float scaleRatio, bool turned)
        {
            SizeF inches = new SizeF(page.Width / 25.4F / scaleRatio, page.Height / 25.4F / scaleRatio);
            if (turned)
                inches = new SizeF(inches.Height, inches.Width);
            return new Size((int)Math.Ceiling(inches.Width * device.SamplesPerInchAcross), (int)Math.Ceiling(inches.Height * device.SamplesPerInchDown));
        }

        // Reduce result pixels to the bits that the device gets, in bands of rows from the top.
        // pixels: the result pixels, from the top left corner of the page. The places to the left of the page and above it are
        //   negative.
        // receiveBand: gets the result pixels of each band, and for each of its rows the bits of each process colorant, as the
        //   composite depth reduction function gives them (CompositeDepthReduction.ReduceRows).
        // throwOnCancel: called now and then to throw if the reduction is to stop, or null.
        public void Reduce(Rectangle pixels, Action<Rectangle, byte[][][]> receiveBand, Action throwOnCancel = null)
        {
            Reduce(pixels, gridOfDevice, tiles.Size.Height, tiles.FindTouched, receiveBand, throwOnCancel);
        }

        // Reduce result pixels with a coarse input, for a view that shows them too small to be told apart: each of its
        // subsamples covers one or more result pixels whole. The bits have the tones that the device gets, and the edges of the
        // drawing are as coarse as the subsamples.
        // pixels, receiveBand, throwOnCancel: as in the reduction to the bits that the device gets.
        // subsamplesOfPixel: the subsamples of the input to a result pixel, which the time of the drawing follows. The input has
        //   about as many, nearly square, and at most one.
        public void ReduceCoarsely(Rectangle pixels, double subsamplesOfPixel, Action<Rectangle, byte[][][]> receiveBand, Action throwOnCancel = null)
        {
            double inchesOfSubsample = Math.Sqrt(1 / subsamplesOfPixel / device.SamplesPerInchAcross / device.SamplesPerInchDown);
            SubsampleGrid grid = new SubsampleGrid(1, 1, Math.Max(1, (int)Math.Round(inchesOfSubsample * device.SamplesPerInchAcross)),
                                                         Math.Max(1, (int)Math.Round(inchesOfSubsample * device.SamplesPerInchDown)));
            int bandHeight = Math.Max(1, MaxSubsamplesOfCoarseBand / grid.GetSubsamples(pixels).Width) * grid.PixelsDown;
            Reduce(pixels, grid, bandHeight, band => new List<Rectangle> { band }, receiveBand, throwOnCancel);
        }

        // Reduce result pixels in bands of rows from the top, whose borders lie at the multiples of a height.
        // pixels, receiveBand, throwOnCancel: as in the reduction to the bits that the device gets.
        // grid: how the subsamples of the input lie on the result pixels.
        // bandHeight: the height of a band, in result pixels.
        // getPieces: gives the pieces in which the input of a band is drawn, in result pixels, from left to right.
        private void Reduce(Rectangle pixels, SubsampleGrid grid, int bandHeight, Func<Rectangle, List<Rectangle>> getPieces, Action<Rectangle, byte[][][]> receiveBand,
                            Action throwOnCancel)
        {
            CompositeDepthReduction reduction = new CompositeDepthReduction(pixels.Location, pixels.Width, grid, getMethodsOfUse, methodsWithoutPaletteColor, device.Diffusions, tiles);
            while (reduction.NextRow < pixels.Bottom) {
                int top = reduction.NextRow;
                Rectangle band = Rectangle.FromLTRB(pixels.Left, top, pixels.Right, Math.Min(pixels.Bottom, BlocksOfPage.FloorToMultiple(top, bandHeight) + bandHeight));
                List<DrawnPiece> pieces = new List<DrawnPiece>();
                byte[][][] bits;
                try {
                    foreach (Rectangle piece in getPieces(band)) {
                        DrawnPiece drawnPiece = new DrawnPiece(grid.GetSubsamples(piece), device.HasOwnDots);
                        pieces.Add(drawnPiece);
                        DrawPiece(drawnPiece, grid, throwOnCancel);
                    }
                    bits = reduction.ReduceRows(pieces.ConvertAll(piece => piece.ToInput()), band.Height);
                }
                finally {
                    foreach (DrawnPiece piece in pieces)
                        piece.Dispose();
                }
                receiveBand(band, bits);
            }
        }

        // Draw a piece of the input. The piece of an image has the shares of the pixels of the image, when they are larger than the subsamples.
        // piece: the piece.
        // grid: how the subsamples of the input lie on the result pixels.
        // throwOnCancel: called now and then to throw if the drawing is to stop, or null.
        private void DrawPiece(DrawnPiece piece, SubsampleGrid grid, Action throwOnCancel)
        {
            SizeF subsamplesOfPixel = new SizeF((float)grid.SubsamplesAcross / grid.PixelsAcross, (float)grid.SubsamplesDown / grid.PixelsDown);
            if (imageResolution is float resolution) {
                SizeF subsamplesOfImagePixel = new SizeF(device.SamplesPerInchAcross * subsamplesOfPixel.Width / resolution, device.SamplesPerInchDown * subsamplesOfPixel.Height / resolution);
                if (subsamplesOfImagePixel.Width >= 2 && subsamplesOfImagePixel.Height >= 2) {
                    PixelsOfImage pixels = new PixelsOfImage(piece.Subsamples, subsamplesOfImagePixel);
                    using (DrawnPiece image = new DrawnPiece(pixels.Subsamples, device.HasOwnDots)) {
                        DrawSubsamples(image, new SizeF(pixels.SubsamplesAcross * resolution / device.SamplesPerInchAcross, pixels.SubsamplesDown * resolution / device.SamplesPerInchDown), throwOnCancel);
                        piece.ReceivePixels(image, pixels);
                    }
                    return;
                }
            }
            DrawSubsamples(piece, subsamplesOfPixel, throwOnCancel);
        }

        // Draw the subsamples of a piece, which receives the colorant separations of the drawing.
        // piece: the piece.
        // subsamplesOfPixel: the subsamples of the piece to a result pixel, across and down.
        // throwOnCancel: as in DrawPiece.
        private void DrawSubsamples(DrawnPiece piece, SizeF subsamplesOfPixel, Action throwOnCancel)
        {
            Matrix transform = MapToPixels;
            transform.Multiply(new Matrix(subsamplesOfPixel.Width, 0, 0, subsamplesOfPixel.Height, 0, 0), MatrixOrder.Append);
            transform.Translate(-piece.Subsamples.X, -piece.Subsamples.Y, MatrixOrder.Append);
            Matrix toMap = transform.Clone();
            toMap.Invert();

            MapDisplay drawn = colorsOfPage?.MapDisplay ?? mapDisplay;
            drawn.ColorantSeparationReceiver = piece;
            using (IGraphicsBitmap bitmap = Services.BitmapLoader.CreateEmptyBitmap(piece.Subsamples.Width, piece.Subsamples.Height, (colorsOfPage != null) ? Color.White : null)) {
                using (IBitmapGraphicsTarget target = bitmap.GetGraphicsTarget(false, (colorsOfPage != null) ? drawn.ColorConverter : DisplayColorConverter.Instance)) {
                    target.PushTransform(transform);
                    drawn.Draw(target, Geometry.TransformRectangle(toMap, new RectangleF(0, 0, piece.Subsamples.Width, piece.Subsamples.Height)),
                               Geometry.TransformDistance(1, toMap), throwOnCancel);
                    target.PopTransform();
                    target.FinishBitmap();
                }
                if (colorsOfPage != null)
                    piece.ReceiveColors(bitmap, colorsOfPage);
            }
        }

        // An ink of a palette color with the method that a source of methods gives to one of its uses, or the ink as it is.
        // ink: the ink.
        // use: the palette color and the use.
        // methods: the source of the depth reduction methods.
        private static Ink WithMethodOfUse(Ink ink, PaletteColorUse use, IDepthReductionMethodSource methods)
        {
            DepthReductionMethod method = methods.GetMethodOfUse(use);
            return (method != null) ? ink.WithDepthReductionMethod(method) : ink;
        }

        // The subsamples of a result pixel in a direction in which the device has a number of samples to an inch.
        private static int GetSubsamplesOfPixel(int samplesPerInch)
        {
            return Math.Max(1, (int)Math.Round((double)SubsamplesPerInch / samplesPerInch));
        }

        // The colors of a page whose palette colors composite in RGB, and their separation into the process colorants. A color that is that of a palette
        // color has the shares of its ink of laser printing, and the others are separated as those of an image.
        private sealed class ColorsOfPage
        {
            private readonly Dictionary<int, Vector4> sharesOfPaletteColors = new Dictionary<int, Vector4>();
            private readonly bool[] isPrinted;

            // mapDisplay: the map display that draws the page in RGB.
            // separations: the map display that draws the colorant separations of the page, with the process colorants that the device does not print hidden.
            public ColorsOfPage(MapDisplay mapDisplay, MapDisplay separations)
            {
                MapDisplay = mapDisplay;
                isPrinted = Colorant.ProcessColorants.Select(colorant => !separations.HiddenColorants.Contains(colorant)).ToArray();

                // Of two palette colors with the same color, the one with less colorant gives the shares.
                IInkSource inks = separations.InkSource;
                foreach (SymColor paletteColor in mapDisplay.PaletteStack.Entries.Where(entry => entry.Kind == PaletteStackEntryKind.PaletteColor).Select(entry => entry.Color)) {
                    Color color = mapDisplay.GetShownColor(paletteColor);
                    Vector4 shares = Vector4.Zero;
                    foreach (InkComponent component in inks.GetInk(paletteColor).Components)
                        shares[Colorant.ProcessColorants.IndexOf(component.Colorant)] = InkComponent.ToByte(component.Factor);
                    int key = ToKey(color.R, color.G, color.B);
                    if (!sharesOfPaletteColors.TryGetValue(key, out Vector4 others) || Vector4.Dot(shares, Vector4.One) < Vector4.Dot(others, Vector4.One))
                        sharesOfPaletteColors[key] = shares;
                }
            }

            // The map display that draws the page.
            public MapDisplay MapDisplay { get; }

            // Does the device print a process colorant?
            // k: the index of the process colorant.
            public bool IsPrinted(int k)
            {
                return isPrinted[k];
            }

            // Separate a color. Returns the shares of the process colorants, from 0 to 255.
            public Vector4 Separate(byte red, byte green, byte blue)
            {
                return sharesOfPaletteColors.TryGetValue(ToKey(red, green, blue), out Vector4 shares) ? shares : RgbSeparation.Separate(new Vector3(red, green, blue));
            }

            private static int ToKey(byte red, byte green, byte blue)
            {
                return red << 16 | green << 8 | blue;
            }
        }

        // The pixels of an image under a piece of the input, and the subsamples by which they are drawn, from the top left corner of the page.
        private readonly struct PixelsOfImage
        {
            private readonly SizeF subsamplesOfPixel;

            // piece: the subsamples of the piece.
            // subsamplesOfPixel: the subsamples of the piece to a pixel of the image.
            public PixelsOfImage(Rectangle piece, SizeF subsamplesOfPixel)
            {
                this.subsamplesOfPixel = subsamplesOfPixel;
                SubsamplesAcross = Math.Min(MaxSubsamplesOfImagePixel, (int)subsamplesOfPixel.Width);
                SubsamplesDown = Math.Min(MaxSubsamplesOfImagePixel, (int)subsamplesOfPixel.Height);
                Pixels = Rectangle.FromLTRB(FindColumn(piece.Left), FindRow(piece.Top), FindColumn(piece.Right - 1) + 1, FindRow(piece.Bottom - 1) + 1);
            }

            // The pixels of the image that the piece touches.
            public Rectangle Pixels { get; }

            // The subsamples of a pixel, across and down, and those of all the pixels.
            public int SubsamplesAcross { get; }
            public int SubsamplesDown { get; }
            public Rectangle Subsamples
            {
                get { return new Rectangle(Pixels.X * SubsamplesAcross, Pixels.Y * SubsamplesDown, Pixels.Width * SubsamplesAcross, Pixels.Height * SubsamplesDown); }
            }

            // The column and the row of the pixel that has the middle of a subsample of the piece.
            public int FindColumn(int subsample)
            {
                return (int)Math.Floor((subsample + 0.5) / subsamplesOfPixel.Width);
            }

            public int FindRow(int subsample)
            {
                return (int)Math.Floor((subsample + 0.5) / subsamplesOfPixel.Height);
            }
        }

        // A piece of the input of the reduction, whose drawing gives its colorant separations. It copies them into arrays that
        // the shared pool lends until the piece is disposed, as a receiver uses those of the drawing during its call only.
        private sealed class DrawnPiece : IColorantSeparationReceiver, IDisposable
        {
            private readonly bool separatesAsDevice;
            private readonly Dictionary<Colorant, byte[]> planes = new Dictionary<Colorant, byte[]>();
            private readonly ushort[] context;
            private IReadOnlyList<PaletteColorUse> uses = Array.Empty<PaletteColorUse>();

            // Make a piece without colorants, which its drawing writes.
            // subsamples: the subsamples of the piece, from the top left corner of the page.
            // separatesAsDevice: whether the images are separated as a device separates them.
            public DrawnPiece(Rectangle subsamples, bool separatesAsDevice)
            {
                Subsamples = subsamples;
                this.separatesAsDevice = separatesAsDevice;
                context = ArrayPool<ushort>.Shared.Rent(subsamples.Width * subsamples.Height);
                Array.Clear(context);
            }

            // The subsamples of the piece, from the top left corner of the page.
            public Rectangle Subsamples { get; }

            Func<Vector3, Vector4> IColorantSeparationReceiver.RgbSeparation
            {
                get { return separatesAsDevice ? RgbSeparation.Separate : IColorantSeparationReceiver.ComplementsOfRgb; }
            }

            // Take the colors of a drawing in RGB, separated. They have no palette colors.
            // bitmap: the drawn subsamples.
            // colorsOfPage: the colors.
            public void ReceiveColors(IGraphicsBitmap bitmap, ColorsOfPage colorsOfPage)
            {
                int width = Subsamples.Width;
                byte[][] planesOfColorants = new byte[Colorant.ProcessColorants.Count][];
                for (int k = 0; k < planesOfColorants.Length; ++k) {
                    if (colorsOfPage.IsPrinted(k))
                        planes.Add(Colorant.ProcessColorants[k], planesOfColorants[k] = ArrayPool<byte>.Shared.Rent(width * Subsamples.Height));
                }
                Parallel.For(0, Subsamples.Height, () => new byte[3 * width], (y, state, rgb) => {
                    bitmap.CopyRowRgb(y, rgb);
                    for (int start = 0, end; start < width; start = end) {
                        // The subsamples of a color that follow each other.
                        for (end = start + 1; end < width && rgb[3 * end] == rgb[3 * start] && rgb[3 * end + 1] == rgb[3 * start + 1] && rgb[3 * end + 2] == rgb[3 * start + 2]; ++end) {
                        }
                        Vector4 shares = colorsOfPage.Separate(rgb[3 * start], rgb[3 * start + 1], rgb[3 * start + 2]);
                        for (int k = 0; k < planesOfColorants.Length; ++k)
                            planesOfColorants[k]?.AsSpan(y * width + start, end - start).Fill((byte)(shares[k] + 0.5F));
                    }
                    return rgb;
                }, rgb => { });
            }

            public void Receive(ColorantSeparations separations)
            {
                int size = Subsamples.Width * Subsamples.Height;
                foreach (Colorant colorant in Colorant.ProcessColorants) {
                    byte[] plane = separations.GetPlane(colorant);
                    if (plane != null) {
                        planes.Add(colorant, ArrayPool<byte>.Shared.Rent(size));
                        Array.Copy(plane, planes[colorant], size);
                    }
                }
                Array.Copy(separations.Context, context, size);
                uses = separations.Uses.ToArray();
            }

            // Take the shares of the pixels of an image, each of which has the mean shares of its subsamples. The pixels have no palette colors.
            // image: the drawn subsamples of the pixels.
            // pixels: the pixels.
            public void ReceivePixels(DrawnPiece image, PixelsOfImage pixels)
            {
                int[] columns = Enumerable.Range(Subsamples.Left, Subsamples.Width).Select(x => pixels.FindColumn(x) - pixels.Pixels.Left).ToArray();
                foreach ((Colorant colorant, byte[] planeOfImage) in image.planes) {
                    byte[] plane = ArrayPool<byte>.Shared.Rent(Subsamples.Width * Subsamples.Height), sharesOfRow = new byte[pixels.Pixels.Width];
                    int rowOfShares = -1;
                    for (int y = 0; y < Subsamples.Height; ++y) {
                        int row = pixels.FindRow(Subsamples.Top + y) - pixels.Pixels.Top;
                        if (row != rowOfShares) {
                            for (int column = 0; column < sharesOfRow.Length; ++column)
                                sharesOfRow[column] = image.FindMeanShare(planeOfImage, new Rectangle(column * pixels.SubsamplesAcross, row * pixels.SubsamplesDown, pixels.SubsamplesAcross, pixels.SubsamplesDown));
                            rowOfShares = row;
                        }
                        for (int x = 0; x < columns.Length; ++x)
                            plane[y * columns.Length + x] = sharesOfRow[columns[x]];
                    }
                    planes.Add(colorant, plane);
                }
            }

            // Find the mean share of some subsamples in a plane of the piece.
            // plane: the plane.
            // subsamples: the subsamples, from the first one of the piece.
            private byte FindMeanShare(byte[] plane, Rectangle subsamples)
            {
                int sum = 0, count = subsamples.Width * subsamples.Height;
                for (int y = subsamples.Top; y < subsamples.Bottom; ++y) {
                    foreach (byte share in plane.AsSpan(y * Subsamples.Width + subsamples.Left, subsamples.Width))
                        sum += share;
                }
                return (byte)((sum + count / 2) / count);
            }

            // The piece as the composite depth reduction function takes it, until the piece is disposed.
            public DepthReductionInput ToInput()
            {
                return new DepthReductionInput(Subsamples.Location, new ColorantSeparations(Subsamples.Width, Subsamples.Height, planes, context, uses));
            }

            public void Dispose()
            {
                foreach (byte[] plane in planes.Values)
                    ArrayPool<byte>.Shared.Return(plane);
                planes.Clear();
                ArrayPool<ushort>.Shared.Return(context);
            }
        }
    }
}
