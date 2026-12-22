using System;
using System.Collections.Generic;
using System.Drawing;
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
            Rectangle subsamples = grid.GetSubsamples(new Rectangle(firstColumn, nextRow, width, rows));
            List<ThresholdMethod> methods = new List<ThresholdMethod>();
            PieceOfRows[] pieces = new PieceOfRows[band.Count];
            int right = subsamples.Left, firstPixel = 0;
            for (int i = 0; i < pieces.Length; ++i) {
                Rectangle piece = band[i].Subsamples;
                if (piece.Left > right || piece.Top > subsamples.Top || piece.Bottom < subsamples.Bottom)
                    throw new ArgumentException("The pieces of the input of a band hold the subsamples of its result pixels.", nameof(band));
                right = piece.Right;
                pieces[i] = new PieceOfRows(this, band[i], firstPixel, methods);
                firstPixel = pieces[i].EndPixel;
            }
            if (right < subsamples.Right)
                throw new ArgumentException("The pieces of the input of a band hold the subsamples of its result pixels.", nameof(band));

            byte[][][] bits = new byte[rows][][];
            int firstRow = nextRow;
            Parallel.For(0, rows, () => new byte[methods.Count][], (row, state, thresholds) => {
                for (int i = 0; i < thresholds.Length; ++i) {
                    if (thresholds[i] == null)
                        thresholds[i] = new byte[width];
                    methods[i].CopyThresholds(firstColumn, firstRow + row, thresholds[i]);
                }

                bits[row] = new byte[Colorant.ProcessColorants.Count][];
                for (int k = 0; k < bits[row].Length; ++k)
                    bits[row][k] = new byte[(width + 7) / 8];
                foreach (PieceOfRows piece in pieces)
                    piece.ReduceRow(firstRow + row, thresholds, bits[row]);
                return thresholds;
            }, thresholds => { });

            nextRow += rows;
            return bits;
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

        // A piece of the input of a band, as the reduction of its rows reads it: the result pixels in cells of the same
        // subsamples, each a result pixel, or the result pixels across that a subsample covers.
        private sealed class PieceOfRows
        {
            private readonly SubsampleGrid grid;
            private readonly Rectangle subsamples;
            private readonly byte[][] planes;
            private readonly ushort[] context;
            private readonly int[] methodsOfNumbers;    // For each number of the context layer and process colorant, the index of the method.
            private readonly int firstPixel;
            private readonly int[] columnsOfCells;      // For each cell, its first subsample across, from the left of the piece.
            private readonly int[] endsOfCells;         // For each cell, the result pixel after its last.

            // Make the piece of the rows of a band.
            // reduction: the function that reduces the band.
            // input: the piece of the input.
            // firstPixel: the first result pixel across of the piece, from the first of the band.
            // methods: the methods of the band, which gets those of the piece that it does not have.
            public PieceOfRows(CompositeDepthReduction reduction, DepthReductionInput input, int firstPixel, List<ThresholdMethod> methods)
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

            // Reduce the result pixels of the piece in a row.
            // row: the row of the page.
            // thresholds: the thresholds of each method of the band in the row.
            // bits: gets the bits of each process colorant.
            public void ReduceRow(int row, byte[][] thresholds, byte[][] bits)
            {
                int across = grid.SubsamplesAcross, down = grid.SubsamplesDown, count = across * down;
                int firstSubsample = (grid.GetSubsamples(new Rectangle(0, row, 1, 1)).Top - subsamples.Top) * subsamples.Width;

                int start = firstPixel;
                for (int cell = 0; cell < columnsOfCells.Length; ++cell) {
                    int at = firstSubsample + columnsOfCells[cell], end = endsOfCells[cell];
                    int topmost = -1;
                    for (int k = 0; k < planes.Length; ++k) {
                        byte[] plane = planes[k];
                        if (plane == null)
                            continue;

                        int sum = 0;
                        for (int j = 0, rowAt = at; j < down; ++j, rowAt += subsamples.Width) {
                            for (int i = 0; i < across; ++i)
                                sum += plane[rowAt + i];
                        }
                        if (sum == 0)
                            continue;

                        if (topmost < 0) {
                            for (int j = 0, rowAt = at; j < down; ++j, rowAt += subsamples.Width) {
                                for (int i = 0; i < across; ++i)
                                    topmost = Math.Max(topmost, context[rowAt + i]);
                            }
                        }

                        // The mean share, rounded, reaches the threshold when the rounded sum reaches it in each subsample.
                        int roundedSum = sum + count / 2;
                        byte[] thresholdsOfRow = thresholds[methodsOfNumbers[topmost * planes.Length + k]], bitsOfRow = bits[k];
                        for (int x = start; x < end; ++x) {
                            if (roundedSum >= thresholdsOfRow[x] * count)
                                bitsOfRow[x >> 3] |= (byte)(0x80 >> (x & 7));
                        }
                    }
                    start = end;
                }
            }
        }
    }
}
