using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.Intrinsics;
using System.Threading.Tasks;

namespace PurplePen.MapModel
{
    // How the subsamples of the input of a depth reduction lie on the result pixels of a page, across and down: each
    // result pixel has a whole number of subsamples, or each subsample covers a whole number of result pixels. The first
    // subsample and the first result pixel start at the top left corner of the page, and the places to the left of it and
    // above it are negative.
    public readonly struct SubsampleGrid
    {
        // The subsamples of a result pixel, across and down: 1 where a subsample covers several result pixels.
        public readonly int SubsamplesAcross, SubsamplesDown;

        // The result pixels that a subsample covers, across and down: 1 where a result pixel has several subsamples.
        public readonly int PixelsAcross, PixelsDown;

        // Make a grid.
        // subsamplesAcross, subsamplesDown: the subsamples of a result pixel.
        // pixelsAcross, pixelsDown: the result pixels that a subsample covers.
        public SubsampleGrid(int subsamplesAcross, int subsamplesDown, int pixelsAcross = 1, int pixelsDown = 1)
        {
            if (subsamplesAcross <= 0 || subsamplesDown <= 0 || pixelsAcross <= 0 || pixelsDown <= 0)
                throw new ArgumentException("A result pixel has subsamples, and a subsample covers result pixels.");
            if ((subsamplesAcross > 1 && pixelsAcross > 1) || (subsamplesDown > 1 && pixelsDown > 1))
                throw new ArgumentException("A result pixel has several subsamples, or a subsample covers several result pixels, but not both in one direction.");

            SubsamplesAcross = subsamplesAcross;
            SubsamplesDown = subsamplesDown;
            PixelsAcross = pixelsAcross;
            PixelsDown = pixelsDown;
        }

        // The subsamples of a rectangle of result pixels.
        // pixels: the result pixels, from the top left corner of the page.
        public Rectangle GetSubsamples(Rectangle pixels)
        {
            return Rectangle.FromLTRB(FirstSubsample(pixels.Left, SubsamplesAcross, PixelsAcross), FirstSubsample(pixels.Top, SubsamplesDown, PixelsDown),
                                      FirstSubsample(pixels.Right - 1, SubsamplesAcross, PixelsAcross) + SubsamplesAcross,
                                      FirstSubsample(pixels.Bottom - 1, SubsamplesDown, PixelsDown) + SubsamplesDown);
        }

        // The first subsample of a result pixel in one direction.
        // pixel: the result pixel.
        // subsamples, pixels: the subsamples of a result pixel and the result pixels of a subsample in the direction.
        private static int FirstSubsample(int pixel, int subsamples, int pixels)
        {
            return (pixels == 1) ? pixel * subsamples : (int)Math.Floor((double)pixel / pixels);
        }
    }

    // A piece of the input of a depth reduction: the colorant separations of a rectangle of the subsamples of a page, with
    // their context layer.
    public sealed class DepthReductionInput
    {
        // Make a piece.
        // place: the place of the first subsample of the piece, from the top left corner of the page.
        // separations: the colorant separations of the piece.
        public DepthReductionInput(Point place, ColorantSeparations separations)
        {
            Subsamples = new Rectangle(place.X, place.Y, separations.Width, separations.Height);
            Separations = separations;
        }

        // The rectangle of the subsamples of the piece, from the top left corner of the page.
        public Rectangle Subsamples { get; }

        // The colorant separations of the piece.
        public ColorantSeparations Separations { get; }
    }

    // The composite depth reduction function of the four-color route: it reduces each result pixel once, with the methods
    // of the pixel, from the matrix of its subsamples: the shares of the process colorants and the depth reduction
    // context. The methods of a pixel are those of the ink of the topmost palette color of its subsamples, the palette
    // color with the highest number in the context layer, or for a pixel without a palette color those of its colorants
    // (DepthReductionMethod.SelectMethods). A threshold method compares the mean share of each colorant in the subsamples
    // of the pixel with its threshold at the place of the pixel in the page. The traversal state is the row of the page
    // that the function reduces next, so the bands of a page come to it in order.
    public sealed class CompositeDepthReduction
    {
        private readonly int firstColumn, width;
        private readonly SubsampleGrid grid;
        private readonly Func<SymColor, DepthReductionMethod[]> methodsOfPaletteColor;
        private readonly ThresholdMethod[] methodsWithoutPaletteColor;
        private readonly Dictionary<SymColor, ThresholdMethod[]> methodsByPaletteColor = new Dictionary<SymColor, ThresholdMethod[]>();
        private int nextRow;

        // Make the function for a page, or for a part of it.
        // firstPixel: the place of the first result pixel that the function reduces, from the top left corner of the page.
        // width: the result pixels across.
        // grid: how the subsamples of the input lie on the result pixels.
        // methodsOfPaletteColor: the methods of the process colorants for a pixel whose topmost palette color is a palette
        //   color, in the order of the process colorants (Colorant.ProcessColorants).
        // methodsWithoutPaletteColor: the methods of the process colorants for a pixel without a palette color.
        public CompositeDepthReduction(Point firstPixel, int width, SubsampleGrid grid, Func<SymColor, DepthReductionMethod[]> methodsOfPaletteColor,
                                       DepthReductionMethod[] methodsWithoutPaletteColor)
        {
            if (width <= 0)
                throw new ArgumentException("A page has result pixels.", nameof(width));
            if (methodsOfPaletteColor == null)
                throw new ArgumentNullException(nameof(methodsOfPaletteColor));

            firstColumn = firstPixel.X;
            nextRow = firstPixel.Y;
            this.width = width;
            this.grid = grid;
            this.methodsOfPaletteColor = methodsOfPaletteColor;
            this.methodsWithoutPaletteColor = ThresholdMethods(methodsWithoutPaletteColor);
        }

        // The row of the page that the function reduces next.
        public int NextRow
        {
            get { return nextRow; }
        }

        // Reduce the result pixels of a band, from the next row. The rows of threshold methods do not depend on each other,
        // so they are reduced in parallel. Returns for each row the bits of each process colorant, in the order of the
        // process colorants: one bit to a result pixel, the first in the high bit of the first byte. A bit of 1 inks its
        // sample. A process colorant without a colorant separation has the share 0.
        // band: the pieces of the input that hold the subsamples of the band, from left to right, each next to the one
        //   before it.
        // rows: the rows of result pixels of the band.
        public byte[][][] ReduceRows(IReadOnlyList<DepthReductionInput> band, int rows)
        {
            int firstRow = nextRow;
            Rectangle subsamples = grid.GetSubsamples(new Rectangle(firstColumn, firstRow, width, rows));
            List<ThresholdMethod> methods = new List<ThresholdMethod>();
            PieceOfBand[] pieces = MakePieces(band, subsamples, methods);
            ThresholdsOfBand thresholds = new ThresholdsOfBand(methods, new Rectangle(firstColumn, firstRow, width, rows));

            // The method of each process colorant, or -1 when it depends on the palette color of the pixel.
            int[] methodsOfColorants = Enumerable.Range(0, Colorant.ProcessColorants.Count).Select(k => {
                int[] methodsOfPaletteColors = pieces.SelectMany(piece => piece.GetMethods(k)).Distinct().ToArray();
                return (methodsOfPaletteColors.Length == 1) ? methodsOfPaletteColors[0] : -1;
            }).ToArray();

            // The rows of result pixels of the same subsamples have the same shares, so they are reduced together.
            byte[][][] bits = new byte[rows][][];
            Parallel.For(subsamples.Top / grid.SubsamplesDown, subsamples.Bottom / grid.SubsamplesDown, () => (new byte[width], new byte[width]), (rowOfCells, state, buffers) => {
                (byte[] shares, byte[] thresholdsOfPixels) = buffers;
                int start = Math.Max(firstRow, rowOfCells * grid.PixelsDown), end = Math.Min(firstRow + rows, (rowOfCells + 1) * grid.PixelsDown);
                for (int row = start; row < end; ++row)
                    bits[row - firstRow] = methodsOfColorants.Select(method => new byte[(width + 7) / 8]).ToArray();

                for (int k = 0; k < methodsOfColorants.Length; ++k) {
                    Array.Clear(shares);
                    if (pieces.Count(piece => piece.CopyShares(k, start, shares)) == 0)
                        continue;
                    for (int row = start; row < end; ++row) {
                        if (methodsOfColorants[k] < 0) {
                            foreach (PieceOfBand piece in pieces)
                                piece.CopyThresholds(k, row, thresholds, thresholdsOfPixels);
                        }
                        InkSamples(shares, (methodsOfColorants[k] >= 0) ? thresholds.GetRow(methodsOfColorants[k], row) : thresholdsOfPixels, bits[row - firstRow][k]);
                    }
                }
                return buffers;
            }, buffers => { });

            nextRow += rows;
            return bits;
        }

        // Make the pieces of a band from its input.
        // band: the pieces of the input.
        // subsamples: the subsamples of the band, which the pieces hold.
        // methods: gets the methods of the band, to whose indexes the pieces refer.
        private PieceOfBand[] MakePieces(IReadOnlyList<DepthReductionInput> band, Rectangle subsamples, List<ThresholdMethod> methods)
        {
            PieceOfBand[] pieces = new PieceOfBand[band.Count];
            int right = subsamples.Left, firstPixel = 0;
            for (int i = 0; i < pieces.Length; ++i) {
                Rectangle piece = band[i].Subsamples;
                if (piece.Left > right || piece.Top > subsamples.Top || piece.Bottom < subsamples.Bottom)
                    throw new ArgumentException("The pieces of the input of a band hold the subsamples of its result pixels.", nameof(band));
                right = piece.Right;
                pieces[i] = new PieceOfBand(this, band[i], firstPixel, methods);
                firstPixel = pieces[i].EndPixel;
            }
            if (right < subsamples.Right)
                throw new ArgumentException("The pieces of the input of a band hold the subsamples of its result pixels.", nameof(band));
            return pieces;
        }

        // Set the bits of the result pixels whose share reaches their threshold.
        // shares, thresholds: the shares and the thresholds of the result pixels of a row.
        // bits: the bits of the row, all 0.
        private static void InkSamples(byte[] shares, byte[] thresholds, byte[] bits)
        {
            // The first of eight result pixels has the high bit of their byte.
            Vector128<byte> lastOfEightFirst = Vector128.Create((byte)7, 6, 5, 4, 3, 2, 1, 0, 15, 14, 13, 12, 11, 10, 9, 8);
            int x = 0;
            for (; x <= shares.Length - Vector128<byte>.Count; x += Vector128<byte>.Count) {
                Vector128<byte> isInked = Vector128.GreaterThanOrEqual(Vector128.Create(shares, x), Vector128.Create(thresholds, x));
                uint bitsOfPixels = Vector128.Shuffle(isInked, lastOfEightFirst).ExtractMostSignificantBits();
                bits[x >> 3] = (byte)bitsOfPixels;
                bits[(x >> 3) + 1] = (byte)(bitsOfPixels >> 8);
            }
            for (; x < shares.Length; ++x) {
                if (shares[x] >= thresholds[x])
                    bits[x >> 3] |= (byte)(0x80 >> (x & 7));
            }
        }

        // The threshold methods of the process colorants for a palette color, which the function asks once.
        // color: the palette color.
        private ThresholdMethod[] MethodsOf(SymColor color)
        {
            ThresholdMethod[] methods;
            if (!methodsByPaletteColor.TryGetValue(color, out methods)) {
                methods = ThresholdMethods(methodsOfPaletteColor(color));
                methodsByPaletteColor.Add(color, methods);
            }
            return methods;
        }

        // The methods of the process colorants as threshold methods, which the function can apply.
        // methods: the methods, one for each process colorant.
        private static ThresholdMethod[] ThresholdMethods(DepthReductionMethod[] methods)
        {
            if (methods == null || methods.Length != Colorant.ProcessColorants.Count)
                throw new ArgumentException("A pixel has a method for each process colorant.", nameof(methods));
            ThresholdMethod[] thresholdMethods = new ThresholdMethod[methods.Length];
            for (int k = 0; k < methods.Length; ++k) {
                thresholdMethods[k] = methods[k] as ThresholdMethod;
                if (thresholdMethods[k] == null)
                    throw new NotSupportedException("The composite depth reduction function applies threshold methods only, not " + ((methods[k] != null) ? methods[k].GetType().Name : "null") + ".");
            }
            return thresholdMethods;
        }

        // The thresholds of the methods of a band. The array of a method tiles the page, so its rows come again in the band.
        private sealed class ThresholdsOfBand
        {
            private readonly int firstRow;
            private readonly byte[][][] rowsOfMethods;      // For each method, the thresholds in each row of the band until they come again.

            // methods: the methods.
            // band: the result pixels of the band, from the top left corner of the page.
            public ThresholdsOfBand(List<ThresholdMethod> methods, Rectangle band)
            {
                firstRow = band.Top;
                rowsOfMethods = methods.Select(method => Enumerable.Range(band.Top, Math.Min(band.Height, method.TileHeight)).Select(row => {
                    byte[] thresholds = new byte[band.Width];
                    method.CopyThresholds(band.Left, row, thresholds);
                    return thresholds;
                }).ToArray()).ToArray();
            }

            // The thresholds of a method in the result pixels of a row.
            // method: the index of the method.
            // row: the row of the page.
            public byte[] GetRow(int method, int row)
            {
                return rowsOfMethods[method][(row - firstRow) % rowsOfMethods[method].Length];
            }
        }

        // A piece of the input of a band, as the reduction of its rows reads it: the result pixels in cells of the same
        // subsamples, each a result pixel, or the result pixels across that a subsample covers.
        private sealed class PieceOfBand
        {
            private readonly SubsampleGrid grid;
            private readonly Rectangle subsamples;
            private readonly byte[][] planes;
            private readonly ushort[] context;
            private readonly int[] methodsOfNumbers;    // For each number of the context layer and process colorant, the index of the method.
            private readonly int firstPixel;
            private readonly int[] columnsOfCells;      // For each cell, its first subsample across, from the left of the piece.
            private readonly int[] endsOfCells;         // For each cell, the result pixel after its last.

            // Make the piece of a band.
            // reduction: the function that reduces the band.
            // input: the piece of the input.
            // firstPixel: the first result pixel across of the piece, from the first of the band.
            // methods: the methods of the band, which gets those of the piece that it does not have.
            public PieceOfBand(CompositeDepthReduction reduction, DepthReductionInput input, int firstPixel, List<ThresholdMethod> methods)
            {
                grid = reduction.grid;
                subsamples = input.Subsamples;
                context = input.Separations.Context;
                planes = new byte[Colorant.ProcessColorants.Count][];
                for (int k = 0; k < planes.Length; ++k)
                    planes[k] = input.Separations.GetPlane(Colorant.ProcessColorants[k]);

                methodsOfNumbers = new int[(1 + input.Separations.PaletteColors.Count) * planes.Length];
                for (int i = 0; i < methodsOfNumbers.Length; ++i) {
                    int number = i / planes.Length;
                    ThresholdMethod method = ((number == 0) ? reduction.methodsWithoutPaletteColor : reduction.MethodsOf(input.Separations.PaletteColors[number - 1]))[i % planes.Length];
                    methodsOfNumbers[i] = methods.IndexOf(method);
                    if (methodsOfNumbers[i] < 0) {
                        methodsOfNumbers[i] = methods.Count;
                        methods.Add(method);
                    }
                }

                this.firstPixel = firstPixel;
                List<int> columns = new List<int>(), ends = new List<int>();
                for (int x = firstPixel; x < reduction.width; ++x) {
                    int column = grid.GetSubsamples(new Rectangle(reduction.firstColumn + x, 0, 1, 1)).Left - subsamples.Left;
                    if (column + grid.SubsamplesAcross > subsamples.Width)
                        break;
                    if (columns.Count > 0 && columns[columns.Count - 1] == column) {
                        ends[ends.Count - 1] = x + 1;
                    }
                    else {
                        columns.Add(column);
                        ends.Add(x + 1);
                    }
                }
                columnsOfCells = columns.ToArray();
                endsOfCells = ends.ToArray();
            }

            // The result pixel across after the last of the piece, from the first of the band.
            public int EndPixel
            {
                get { return (endsOfCells.Length > 0) ? endsOfCells[endsOfCells.Length - 1] : firstPixel; }
            }

            // The indexes of the methods of a process colorant for the numbers of the context layer.
            // k: the index of the process colorant.
            public IEnumerable<int> GetMethods(int k)
            {
                return methodsOfNumbers.Where((method, i) => i % planes.Length == k);
            }

            // Copy the shares of a process colorant in the result pixels of the piece in a row: the mean share of the subsamples
            // of each, rounded. Returns false, and copies nothing, when they have none.
            // k: the index of the process colorant.
            // row: the row of the page.
            // shares: gets the shares that are more than 0, for the result pixels from the first of the band.
            public bool CopyShares(int k, int row, byte[] shares)
            {
                if (planes[k] == null)
                    return false;
                ReadOnlySpan<byte> subsamplesOfRow = planes[k].AsSpan(FirstSubsample(row), grid.SubsamplesDown * subsamples.Width);
                if (subsamplesOfRow.IndexOfAnyExcept((byte)0) < 0)
                    return false;

                int count = grid.SubsamplesAcross * grid.SubsamplesDown;
                int start = firstPixel;
                for (int cell = 0; cell < columnsOfCells.Length; ++cell) {
                    int sum = 0;
                    for (int at = columnsOfCells[cell]; at < subsamplesOfRow.Length; at += subsamples.Width) {
                        for (int i = 0; i < grid.SubsamplesAcross; ++i)
                            sum += subsamplesOfRow[at + i];
                    }
                    int end = endsOfCells[cell];
                    if (sum != 0)
                        shares.AsSpan(start, end - start).Fill((byte)((sum + count / 2) / count));
                    start = end;
                }
                return true;
            }

            // Copy the thresholds of a process colorant in the result pixels of the piece in a row, each from the method of its
            // topmost palette color.
            // k: the index of the process colorant.
            // row: the row of the page.
            // thresholds: the thresholds of the methods of the band.
            // thresholdsOfPixels: gets the thresholds, for the result pixels from the first of the band.
            public void CopyThresholds(int k, int row, ThresholdsOfBand thresholds, byte[] thresholdsOfPixels)
            {
                ReadOnlySpan<ushort> contextOfRow = context.AsSpan(FirstSubsample(row), grid.SubsamplesDown * subsamples.Width);
                int start = firstPixel;
                for (int cell = 0; cell < columnsOfCells.Length; ++cell) {
                    int topmost = 0;
                    for (int at = columnsOfCells[cell]; at < contextOfRow.Length; at += subsamples.Width) {
                        for (int i = 0; i < grid.SubsamplesAcross; ++i)
                            topmost = Math.Max(topmost, contextOfRow[at + i]);
                    }
                    int end = endsOfCells[cell];
                    Array.Copy(thresholds.GetRow(methodsOfNumbers[topmost * planes.Length + k], row), start, thresholdsOfPixels, start, end - start);
                    start = end;
                }
            }

            // The place in a plane of the first subsample of a row of result pixels.
            // row: the row of the page.
            private int FirstSubsample(int row)
            {
                return (grid.GetSubsamples(new Rectangle(0, row, 1, 1)).Top - subsamples.Top) * subsamples.Width;
            }
        }
    }
}
