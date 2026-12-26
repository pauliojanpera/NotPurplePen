using System;
using System.Buffers;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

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
    // gives to the process colorants, or the default screens (DepthReductionMethod.OfProcessColorant). The model-based error
    // diffusion makes its dots for the spread of the colorants on the paper of the device.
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

        private readonly MapDisplay mapDisplay;
        private readonly DeviceProfile device;
        private readonly Matrix mapToPixels;
        private readonly Func<PaletteColorUse, DepthReductionMethod[]> getMethodsOfUse;
        private readonly DepthReductionMethod[] methodsWithoutPaletteColor;
        private readonly ColorantDiffusion[] diffusions;    // In the order of the process colorants.
        private readonly SubsampleGrid gridOfDevice;        // Of the bits that the device gets.
        private readonly BlocksOfPage tiles;

        // Make the route of a page.
        // mapDisplay: the map display, which the route draws as it is now, at full intensity, with the depth reduction methods
        //   of its presentation. A process colorant that it hides has no bits, and the others have the same bits as without
        //   hidden colorants.
        // device: the device. A process colorant that it does not print has no bits.
        // page, scaleRatio, turned: as in the transformation of the page (CreateMapToPixels).
        public FourColorRoute(MapDisplay mapDisplay, DeviceProfile device, RectangleF page, float scaleRatio, bool turned)
        {
            this.device = device;
            MapPresentation presentation = mapDisplay.Drawing.Presentation with { Medium = PresentationMedium.Paper, Colorants = PresentationColorants.Cmyk };
            this.mapDisplay = mapDisplay.CloneForOutput(presentation, DrawingTarget.Separations);
            this.mapDisplay.HiddenColorants = Colorant.ProcessColorants.Except(device.Colorants).Union(mapDisplay.HiddenColorants).ToList();

            mapToPixels = CreateMapToPixels(device, page, scaleRatio, turned);
            gridOfDevice = new SubsampleGrid(GetSubsamplesOfPixel(device.SamplesPerInchAcross), GetSubsamplesOfPixel(device.SamplesPerInchDown));
            tiles = new BlocksOfPage(new Size(TileWidth / gridOfDevice.SubsamplesAcross, TileHeight / gridOfDevice.SubsamplesDown));

            IDepthReductionMethodSource methods = this.mapDisplay.DepthReductionMethodSource;
            Func<Colorant, DepthReductionMethod> defaultOfColorant = colorant => methods.GetMethodOfProcessColorant(colorant) ?? DepthReductionMethod.OfProcessColorant(colorant);
            IInkSource inkSource = this.mapDisplay.InkSource;
            Func<Ink, DepthReductionMethod[]> selectMethods = ink =>
                DepthReductionMethod.SelectMethods(ink, Colorant.ProcessColorants, defaultOfColorant)
                    .Select(method => method.OnGrid(device.SamplesPerInchAcross, device.SamplesPerInchDown)).ToArray();
            methodsWithoutPaletteColor = selectMethods(null);
            getMethodsOfUse = use => selectMethods(WithMethodOfUse(inkSource.GetInk(use.Color), use, methods));

            // The lower of the resolutions divides the other, so it is that of the device pixels.
            int samplesOfDevicePixel = device.SamplesPerInchAcross / Math.Min(device.SamplesPerInchAcross, device.SamplesPerInchDown);
            diffusions = Colorant.ProcessColorants.Select((colorant, k) => new ColorantDiffusion(
                new SpreadModel(device.Paper.GetSpread(colorant), device.SamplesPerInchAcross, device.SamplesPerInchDown), samplesOfDevicePixel,
                PaperColorConverter.Instance.GetCoverages(colorant), (double)k / Colorant.ProcessColorants.Count)).ToArray();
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
            CompositeDepthReduction reduction = new CompositeDepthReduction(pixels.Location, pixels.Width, grid, getMethodsOfUse, methodsWithoutPaletteColor, diffusions, tiles);
            while (reduction.NextRow < pixels.Bottom) {
                int top = reduction.NextRow;
                Rectangle band = Rectangle.FromLTRB(pixels.Left, top, pixels.Right, Math.Min(pixels.Bottom, BlocksOfPage.FloorToMultiple(top, bandHeight) + bandHeight));
                List<DrawnPiece> pieces = new List<DrawnPiece>();
                byte[][][] bits;
                try {
                    foreach (Rectangle piece in getPieces(band)) {
                        DrawnPiece drawnPiece = new DrawnPiece(grid.GetSubsamples(piece));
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

        // Draw a piece of the input, which receives the colorant separations of the drawing.
        // piece: the piece.
        // grid: how the subsamples of the input lie on the result pixels.
        // throwOnCancel: called now and then to throw if the drawing is to stop, or null.
        private void DrawPiece(DrawnPiece piece, SubsampleGrid grid, Action throwOnCancel)
        {
            Matrix transform = MapToPixels;
            transform.Multiply(new Matrix((float)grid.SubsamplesAcross / grid.PixelsAcross, 0, 0, (float)grid.SubsamplesDown / grid.PixelsDown, 0, 0), MatrixOrder.Append);
            transform.Translate(-piece.Subsamples.X, -piece.Subsamples.Y, MatrixOrder.Append);
            Matrix toMap = transform.Clone();
            toMap.Invert();

            mapDisplay.ColorantSeparationReceiver = piece;
            using (IGraphicsBitmap bitmap = Services.BitmapLoader.CreateEmptyBitmap(piece.Subsamples.Width, piece.Subsamples.Height))
            using (IBitmapGraphicsTarget target = bitmap.GetGraphicsTarget(false, DisplayColorConverter.Instance)) {
                target.PushTransform(transform);
                mapDisplay.Draw(target, Geometry.TransformRectangle(toMap, new RectangleF(0, 0, piece.Subsamples.Width, piece.Subsamples.Height)),
                                Geometry.TransformDistance(1, toMap), throwOnCancel);
                target.PopTransform();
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

        // A piece of the input of the reduction, whose drawing gives its colorant separations. It copies them into arrays that
        // the shared pool lends until the piece is disposed, as a receiver uses those of the drawing during its call only.
        private sealed class DrawnPiece : IColorantSeparationReceiver, IDisposable
        {
            private readonly Dictionary<Colorant, byte[]> planes = new Dictionary<Colorant, byte[]>();
            private readonly ushort[] context;
            private IReadOnlyList<PaletteColorUse> uses = Array.Empty<PaletteColorUse>();

            // Make a piece without colorants, which its drawing writes.
            // subsamples: the subsamples of the piece, from the top left corner of the page.
            public DrawnPiece(Rectangle subsamples)
            {
                Subsamples = subsamples;
                context = ArrayPool<ushort>.Shared.Rent(subsamples.Width * subsamples.Height);
                Array.Clear(context);
            }

            // The subsamples of the piece, from the top left corner of the page.
            public Rectangle Subsamples { get; }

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
