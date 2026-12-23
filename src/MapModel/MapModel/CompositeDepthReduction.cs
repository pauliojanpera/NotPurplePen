using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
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
    // context. The methods of a pixel are those of the topmost use of an ink in its subsamples, the palette color and use
    // with the highest number in the context layer, or for a pixel without a palette color those of its colorants
    // (DepthReductionMethod.SelectMethods). A threshold method compares the mean share of each colorant in the subsamples
    // of the pixel with its threshold at the place of the pixel in the page. The traversal state is the row of the page
    // that the function reduces next, so the bands of a page come to it in order.
    public sealed class CompositeDepthReduction
    {
        private readonly int firstColumn, width;
        private readonly SubsampleGrid grid;
        private readonly Func<PaletteColorUse, DepthReductionMethod[]> getMethodsOfUse;
        private readonly ThresholdMethod[] methodsWithoutPaletteColor;
        private readonly Dictionary<PaletteColorUse, ThresholdMethod[]> methodsOfUses = new Dictionary<PaletteColorUse, ThresholdMethod[]>();
        private int nextRow;

        // Make the function for a page, or for a part of it.
        // firstPixel: the place of the first result pixel that the function reduces, from the top left corner of the page.
        // width: the result pixels across.
        // grid: how the subsamples of the input lie on the result pixels.
        // getMethodsOfUse: gives the methods of the process colorants for a pixel by its topmost palette color and use, in the
        //   order of the process colorants (Colorant.ProcessColorants).
        // methodsWithoutPaletteColor: the methods of the process colorants for a pixel without a palette color.
        public CompositeDepthReduction(Point firstPixel, int width, SubsampleGrid grid, Func<PaletteColorUse, DepthReductionMethod[]> getMethodsOfUse,
                                       DepthReductionMethod[] methodsWithoutPaletteColor)
        {
            if (width <= 0)
                throw new ArgumentException("A page has result pixels.", nameof(width));
            if (getMethodsOfUse == null)
                throw new ArgumentNullException(nameof(getMethodsOfUse));

            firstColumn = firstPixel.X;
            nextRow = firstPixel.Y;
            this.width = width;
            this.grid = grid;
            this.getMethodsOfUse = getMethodsOfUse;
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
            MethodSets methodSets = new MethodSets();
            PieceOfBand[] pieces = MakePieces(band, subsamples, methodSets);
            ThresholdsOfBand thresholds = new ThresholdsOfBand(methodSets, new Rectangle(firstColumn, firstRow, width, rows));

            // The rows of result pixels of the same subsamples have the same shares and the same methods, so they are reduced
            // together, and all the colorants share the runs of the pixels with the same methods.
            byte[][][] bits = new byte[rows][][];
            Parallel.For(subsamples.Top / grid.SubsamplesDown, subsamples.Bottom / grid.SubsamplesDown, () => (new byte[width], new byte[width], new List<RunOfPixels>()), (rowOfCells, state, buffers) => {
                (byte[] shares, byte[] thresholdsOfPixels, List<RunOfPixels> runs) = buffers;
                int start = Math.Max(firstRow, rowOfCells * grid.PixelsDown), end = Math.Min(firstRow + rows, (rowOfCells + 1) * grid.PixelsDown);
                for (int row = start; row < end; ++row)
                    bits[row - firstRow] = Colorant.ProcessColorants.Select(colorant => new byte[(width + 7) / 8]).ToArray();

                runs.Clear();
                for (int k = 0; k < Colorant.ProcessColorants.Count; ++k) {
                    Array.Clear(shares);
                    if (pieces.Count(piece => piece.CopyShares(k, start, shares)) == 0)
                        continue;
                    if (runs.Count == 0 && !thresholds.HasOneMethod(k)) {
                        foreach (PieceOfBand piece in pieces)
                            piece.AddRuns(start, runs);
                    }
                    for (int row = start; row < end; ++row)
                        InkSamples(shares, thresholds.GetRow(k, row, runs, thresholdsOfPixels), bits[row - firstRow][k]);
                }
                return buffers;
            }, buffers => { });

            nextRow += rows;
            return bits;
        }

        // Make the pieces of a band from its input.
        // band: the pieces of the input.
        // subsamples: the subsamples of the band, which the pieces hold.
        // methodSets: gets the sets of methods of the band, to whose indexes the pieces refer.
        private PieceOfBand[] MakePieces(IReadOnlyList<DepthReductionInput> band, Rectangle subsamples, MethodSets methodSets)
        {
            PieceOfBand[] pieces = new PieceOfBand[band.Count];
            int right = subsamples.Left, firstPixel = 0;
            for (int i = 0; i < pieces.Length; ++i) {
                Rectangle piece = band[i].Subsamples;
                if (piece.Left > right || piece.Top > subsamples.Top || piece.Bottom < subsamples.Bottom)
                    throw new ArgumentException("The pieces of the input of a band hold the subsamples of its result pixels.", nameof(band));
                right = piece.Right;
                pieces[i] = new PieceOfBand(this, band[i], firstPixel, methodSets);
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

        // The threshold methods of the process colorants for a use of a palette color, which the function asks once.
        // use: the palette color and the use.
        private ThresholdMethod[] MethodsOf(PaletteColorUse use)
        {
            ThresholdMethod[] methods;
            if (!methodsOfUses.TryGetValue(use, out methods)) {
                methods = ThresholdMethods(getMethodsOfUse(use));
                methodsOfUses.Add(use, methods);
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

        // Result pixels of a row, one after another, that have the same methods.
        // End: the result pixel after the last, from the first of the band. A run starts where the one before it ends.
        // MethodSet: the index of the methods in the sets of methods of the band.
        private readonly record struct RunOfPixels(int End, int MethodSet);

        // The different methods of a band, and the sets of them that its result pixels have, each with a method for each
        // process colorant.
        private sealed class MethodSets
        {
            private readonly List<ThresholdMethod> methods = new List<ThresholdMethod>();
            private readonly List<int[]> sets = new List<int[]>();      // For each set and process colorant, the index of the method.

            public IReadOnlyList<ThresholdMethod> Methods
            {
                get { return methods; }
            }

            // Add a set, unless the band has the same set already. Returns the index of the set.
            // methodsOfColorants: the method of each process colorant.
            public int Add(ThresholdMethod[] methodsOfColorants)
            {
                int[] set = Array.ConvertAll(methodsOfColorants, method => {
                    int index = methods.IndexOf(method);
                    if (index < 0) {
                        index = methods.Count;
                        methods.Add(method);
                    }
                    return index;
                });
                int same = sets.FindIndex(existing => existing.AsSpan().SequenceEqual(set));
                if (same >= 0)
                    return same;
                sets.Add(set);
                return sets.Count - 1;
            }

            // The index of the method of a process colorant in a set.
            // set: the index of the set.
            // k: the index of the process colorant.
            public int GetMethod(int set, int k)
            {
                return sets[set][k];
            }

            // Whether a process colorant has the same method in all the sets.
            // k: the index of the process colorant.
            public bool HasOneMethod(int k)
            {
                return sets.TrueForAll(set => set[k] == sets[0][k]);
            }
        }

        // The thresholds of the methods of a band. The array of a method tiles the page, so its rows come again in the band.
        private sealed class ThresholdsOfBand
        {
            private readonly MethodSets methodSets;
            private readonly int firstRow;
            private readonly byte[][][] rowsOfMethods;      // For each method, the thresholds in each row of the band until they come again.
            private readonly bool[] hasOneMethod;           // For each process colorant.

            // methodSets: the sets of methods of the band.
            // band: the result pixels of the band, from the top left corner of the page.
            public ThresholdsOfBand(MethodSets methodSets, Rectangle band)
            {
                this.methodSets = methodSets;
                firstRow = band.Top;
                rowsOfMethods = methodSets.Methods.Select(method => Enumerable.Range(band.Top, Math.Min(band.Height, method.TileHeight)).Select(row => {
                    byte[] thresholds = new byte[band.Width];
                    method.CopyThresholds(band.Left, row, thresholds);
                    return thresholds;
                }).ToArray()).ToArray();
                hasOneMethod = Enumerable.Range(0, Colorant.ProcessColorants.Count).Select(methodSets.HasOneMethod).ToArray();
            }

            // Whether a process colorant has the same method in all the result pixels of the band.
            // k: the index of the process colorant.
            public bool HasOneMethod(int k)
            {
                return hasOneMethod[k];
            }

            // The thresholds of a process colorant in the result pixels of a row.
            // k: the index of the process colorant.
            // row: the row of the page.
            // runs: the runs of the result pixels, which a colorant with one method does not need.
            // buffer: an array for the thresholds of several methods.
            public byte[] GetRow(int k, int row, List<RunOfPixels> runs, byte[] buffer)
            {
                if (hasOneMethod[k])
                    return GetRow(methodSets.GetMethod(0, k), row);

                int start = 0;
                foreach (RunOfPixels run in runs) {
                    GetRow(methodSets.GetMethod(run.MethodSet, k), row).AsSpan(start, run.End - start).CopyTo(buffer.AsSpan(start));
                    start = run.End;
                }
                return buffer;
            }

            // The thresholds of a method in the result pixels of a row.
            // method: the index of the method.
            // row: the row of the page.
            private byte[] GetRow(int method, int row)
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
            private readonly int[] methodSetsOfNumbers; // For each number of the context layer, the index of the set of methods.
            private readonly int firstPixel;
            private readonly int[] columnsOfCells;      // For each cell, its first subsample across, from the left of the piece.
            private readonly int[] endsOfCells;         // For each cell, the result pixel after its last.

            // Make the piece of a band.
            // reduction: the function that reduces the band.
            // input: the piece of the input.
            // firstPixel: the first result pixel across of the piece, from the first of the band.
            // methodSets: the sets of methods of the band, which gets those of the piece.
            public PieceOfBand(CompositeDepthReduction reduction, DepthReductionInput input, int firstPixel, MethodSets methodSets)
            {
                grid = reduction.grid;
                subsamples = input.Subsamples;
                context = input.Separations.Context;
                planes = new byte[Colorant.ProcessColorants.Count][];
                for (int k = 0; k < planes.Length; ++k)
                    planes[k] = input.Separations.GetPlane(Colorant.ProcessColorants[k]);

                methodSetsOfNumbers = input.Separations.Uses.Select(reduction.MethodsOf).Prepend(reduction.methodsWithoutPaletteColor).Select(methodSets.Add).ToArray();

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

            // Add the runs of the result pixels of the piece in a row, each pixel with the methods of its topmost use.
            // row: the row of the page.
            // runs: gets the runs after those of the pieces to the left, of which the last can go on in this piece.
            public void AddRuns(int row, List<RunOfPixels> runs)
            {
                ReadOnlySpan<ushort> topmostOfColumns = FindTopmostOfColumns(context.AsSpan(FirstSubsample(row), grid.SubsamplesDown * subsamples.Width));
                int cell = 0;
                while (cell < columnsOfCells.Length) {
                    ReadOnlySpan<ushort> fromCell = topmostOfColumns.Slice(columnsOfCells[cell]);
                    ushort topmost = fromCell[0];
                    for (int i = 1; i < grid.SubsamplesAcross; ++i)
                        topmost = Math.Max(topmost, fromCell[i]);

                    // The cell, and the next cells whose subsamples all have the same topmost number.
                    int sameColumns = fromCell.IndexOfAnyExcept(topmost);
                    int cells = (sameColumns < 0) ? columnsOfCells.Length - cell : Math.Clamp(sameColumns / grid.SubsamplesAcross, 1, columnsOfCells.Length - cell);
                    cell += cells;

                    RunOfPixels run = new RunOfPixels(endsOfCells[cell - 1], methodSetsOfNumbers[topmost]);
                    if (runs.Count > 0 && runs[runs.Count - 1].MethodSet == run.MethodSet)
                        runs[runs.Count - 1] = run;
                    else
                        runs.Add(run);
                }
            }

            // The topmost number of the context layer in each column of the subsamples of a row of result pixels.
            // numbers: the context layer of the subsamples, row by row.
            private ReadOnlySpan<ushort> FindTopmostOfColumns(ReadOnlySpan<ushort> numbers)
            {
                if (grid.SubsamplesDown == 1)
                    return numbers;

                Span<ushort> topmost = numbers.Slice(0, subsamples.Width).ToArray();
                for (int at = subsamples.Width; at < numbers.Length; at += subsamples.Width) {
                    ReadOnlySpan<ushort> numbersOfRow = numbers.Slice(at, subsamples.Width);
                    int x = 0;
                    for (; x <= topmost.Length - Vector<ushort>.Count; x += Vector<ushort>.Count)
                        Vector.Max(new Vector<ushort>(topmost.Slice(x)), new Vector<ushort>(numbersOfRow.Slice(x))).CopyTo(topmost.Slice(x));
                    for (; x < topmost.Length; ++x)
                        topmost[x] = Math.Max(topmost[x], numbersOfRow[x]);
                }
                return topmost;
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
