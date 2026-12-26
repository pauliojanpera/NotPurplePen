using System;
using System.Buffers;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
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

        // The result pixels all of whose subsamples are in a rectangle of subsamples.
        // subsamples: the subsamples, from the top left corner of the page.
        public Rectangle GetPixels(Rectangle subsamples)
        {
            return Rectangle.FromLTRB((int)Math.Ceiling((double)subsamples.Left / SubsamplesAcross) * PixelsAcross, (int)Math.Ceiling((double)subsamples.Top / SubsamplesDown) * PixelsDown,
                                      (int)Math.Floor((double)subsamples.Right / SubsamplesAcross) * PixelsAcross, (int)Math.Floor((double)subsamples.Bottom / SubsamplesDown) * PixelsDown);
        }

        // The first subsample of a result pixel in one direction.
        // pixel: the result pixel.
        // subsamples, pixels: the subsamples of a result pixel and the result pixels of a subsample in the direction.
        private static int FirstSubsample(int pixel, int subsamples, int pixels)
        {
            return (pixels == 1) ? pixel * subsamples : (int)Math.Floor((double)pixel / pixels);
        }
    }

    // The blocks of a page: rectangles of result pixels of one size, which lie at the multiples of the size from the top left corner of the page.
    public readonly struct BlocksOfPage
    {
        // The size of a block, in result pixels.
        public readonly Size Size;

        public BlocksOfPage(Size size)
        {
            if (size.Width <= 0 || size.Height <= 0)
                throw new ArgumentException("A block has result pixels.", nameof(size));
            Size = size;
        }

        // Find the blocks that a rectangle of result pixels touches, row by row.
        // pixels: the rectangle, from the top left corner of the page.
        public List<Rectangle> FindTouched(Rectangle pixels)
        {
            List<Rectangle> blocks = new List<Rectangle>();
            for (int top = FloorToMultiple(pixels.Top, Size.Height); top < pixels.Bottom; top += Size.Height) {
                for (int left = FloorToMultiple(pixels.Left, Size.Width); left < pixels.Right; left += Size.Width)
                    blocks.Add(new Rectangle(new Point(left, top), Size));
            }
            return blocks;
        }

        // The largest multiple of a size that is not more than a place, which can be negative.
        public static int FloorToMultiple(int place, int size)
        {
            return (int)Math.Floor((double)place / size) * size;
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
    // of the pixel with its threshold at the place of the pixel in the page. The model-based error diffusion makes the dots
    // of its pixels in blocks of the page (ColorantDiffusion), after the threshold methods, whose dots it counts in. The
    // traversal state is the row of the page that the function reduces next, so the bands of a page come to it in order.
    public sealed class CompositeDepthReduction
    {
        private readonly int firstColumn, width;
        private readonly SubsampleGrid grid;
        private readonly Func<PaletteColorUse, DepthReductionMethod[]> getMethodsOfUse;
        private readonly DepthReductionMethod[] methodsWithoutPaletteColor;
        private readonly Dictionary<PaletteColorUse, DepthReductionMethod[]> methodsOfUses = new Dictionary<PaletteColorUse, DepthReductionMethod[]>();
        private readonly IReadOnlyList<ColorantDiffusion> diffusions;
        private readonly BlocksOfPage blocks;
        private int nextRow;

        // Make the function for a page, or for a part of it.
        // firstPixel: the place of the first result pixel that the function reduces, from the top left corner of the page.
        // width: the result pixels across.
        // grid: how the subsamples of the input lie on the result pixels.
        // getMethodsOfUse: gives the methods of the process colorants for a pixel by its topmost palette color and use, in the
        //   order of the process colorants (Colorant.ProcessColorants).
        // methodsWithoutPaletteColor: the methods of the process colorants for a pixel without a palette color.
        // diffusions: the model-based error diffusion of each process colorant, or null for a page without the method.
        // blocks: the blocks in which the model-based error diffusion reduces the page. The bits of a part of the page are those
        //   of the page when the pieces of the input hold whole blocks.
        public CompositeDepthReduction(Point firstPixel, int width, SubsampleGrid grid, Func<PaletteColorUse, DepthReductionMethod[]> getMethodsOfUse,
                                       DepthReductionMethod[] methodsWithoutPaletteColor, IReadOnlyList<ColorantDiffusion> diffusions = null, BlocksOfPage blocks = default)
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
            this.diffusions = diffusions;
            this.blocks = blocks;
            this.methodsWithoutPaletteColor = CheckMethods(methodsWithoutPaletteColor);
        }

        // The row of the page that the function reduces next.
        public int NextRow
        {
            get { return nextRow; }
        }

        // Reduce the result pixels of a band, from the next row. Returns for each row the bits of each process colorant, in the
        // order of the process colorants: one bit to a result pixel, the first in the high bit of the first byte. A bit of 1
        // inks its sample. A process colorant without a colorant separation has the share 0.
        // band: the pieces of the input that hold the subsamples of the band, from left to right, each next to the one
        //   before it.
        // rows: the rows of result pixels of the band.
        public byte[][][] ReduceRows(IReadOnlyList<DepthReductionInput> band, int rows)
        {
            Rectangle asked = new Rectangle(firstColumn, nextRow, width, rows), held = FindHeldPixels(band, asked);
            nextRow += rows;

            // The dots of the error diffusion depend on all the pixels of their block, so the band has all those that the pieces hold.
            bool isDiffused = band.SelectMany(piece => piece.Separations.Uses).Select(MethodsOf).Append(methodsWithoutPaletteColor).Any(methods => methods.Contains(ModelBasedErrorDiffusion.Instance));
            if (!isDiffused)
                return new BandOfPage(this, band, asked).Reduce();
            return new BandOfPage(this, band, held).Reduce().Skip(asked.Top - held.Top).Take(rows)
                .Select(row => Array.ConvertAll(row, bits => BitRows.Copy(bits, asked.Left - held.Left, width))).ToArray();
        }

        // Find the result pixels whose subsamples the pieces of a band hold.
        // band: the pieces, as in ReduceRows.
        // asked: the result pixels of the band, which are among them.
        private Rectangle FindHeldPixels(IReadOnlyList<DepthReductionInput> band, Rectangle asked)
        {
            Rectangle subsamples = grid.GetSubsamples(asked);
            int right = subsamples.Left;
            foreach (DepthReductionInput piece in band) {
                if (piece.Subsamples.Left > right || piece.Subsamples.Top > subsamples.Top || piece.Subsamples.Bottom < subsamples.Bottom)
                    throw new ArgumentException("The pieces of the input of a band hold the subsamples of its result pixels.", nameof(band));
                right = piece.Subsamples.Right;
            }
            if (right < subsamples.Right)
                throw new ArgumentException("The pieces of the input of a band hold the subsamples of its result pixels.", nameof(band));
            return grid.GetPixels(Rectangle.FromLTRB(band[0].Subsamples.Left, band.Max(piece => piece.Subsamples.Top), right, band.Min(piece => piece.Subsamples.Bottom)));
        }

        // The methods of the process colorants for a use of a palette color, which the function asks once.
        // use: the palette color and the use.
        private DepthReductionMethod[] MethodsOf(PaletteColorUse use)
        {
            DepthReductionMethod[] methods;
            if (!methodsOfUses.TryGetValue(use, out methods)) {
                methods = CheckMethods(getMethodsOfUse(use));
                methodsOfUses.Add(use, methods);
            }
            return methods;
        }

        // Check that the function can apply the methods of the process colorants.
        // methods: the methods, one for each process colorant.
        private DepthReductionMethod[] CheckMethods(DepthReductionMethod[] methods)
        {
            if (methods == null || methods.Length != Colorant.ProcessColorants.Count)
                throw new ArgumentException("A pixel has a method for each process colorant.", nameof(methods));
            foreach (DepthReductionMethod method in methods) {
                if (method is not ThresholdMethod && (method is not ModelBasedErrorDiffusion || diffusions == null))
                    throw new NotSupportedException("The composite depth reduction function cannot apply " + ((method != null) ? method.GetType().Name : "null") + ".");
            }
            return methods;
        }

        // Result pixels of a row, one after another, that have the same methods.
        // End: the result pixel after the last, from the first of the band. A run starts where the one before it ends.
        // MethodSet: the index of the methods in the sets of methods of the band.
        private readonly record struct RunOfPixels(int End, int MethodSet);

        // The different methods of a band, and the sets of them that its result pixels have, each with a method for each
        // process colorant.
        private sealed class MethodSets
        {
            private readonly List<DepthReductionMethod> methods = new List<DepthReductionMethod>();
            private readonly List<int[]> sets = new List<int[]>();      // For each set and process colorant, the index of the method.

            public IReadOnlyList<DepthReductionMethod> Methods
            {
                get { return methods; }
            }

            // Add a set, unless the band has the same set already. Returns the index of the set.
            // methodsOfColorants: the method of each process colorant.
            public int Add(DepthReductionMethod[] methodsOfColorants)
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

            // Whether the error diffusion makes the dots of a process colorant in a set.
            // set, k: as in GetMethod.
            public bool IsDiffused(int set, int k)
            {
                return methods[sets[set][k]] is ModelBasedErrorDiffusion;
            }

            // Whether the error diffusion makes dots of a process colorant.
            // k: the index of the process colorant.
            public bool HasDiffusion(int k)
            {
                return Enumerable.Range(0, sets.Count).Any(set => IsDiffused(set, k));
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
                rowsOfMethods = methodSets.Methods.Select(method => CreateRows(method, band)).ToArray();
                hasOneMethod = Enumerable.Range(0, Colorant.ProcessColorants.Count).Select(methodSets.HasOneMethod).ToArray();
            }

            // Create the rows of thresholds of a method until they come again. Another method than a threshold method has thresholds that
            // no blank pixel reaches.
            private static byte[][] CreateRows(DepthReductionMethod method, Rectangle band)
            {
                return Enumerable.Range(band.Top, Math.Min(band.Height, (method as ThresholdMethod)?.TileHeight ?? 1)).Select(row => {
                    byte[] thresholds = new byte[band.Width];
                    if (method is ThresholdMethod thresholdMethod)
                        thresholdMethod.CopyThresholds(band.Left, row, thresholds);
                    else
                        thresholds.AsSpan().Fill(byte.MaxValue);
                    return thresholds;
                }).ToArray();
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

        // The reduction of a band of result pixels, which the pieces of the input hold.
        private sealed class BandOfPage
        {
            private readonly CompositeDepthReduction reduction;
            private readonly SubsampleGrid grid;
            private readonly Rectangle pixels;
            private readonly MethodSets methodSets = new MethodSets();
            private readonly PieceOfBand[] pieces;
            private readonly byte[][][] bits;               // For each row and process colorant.
            private readonly int firstRowOfCells;           // A row of cells is the rows of result pixels of the same subsamples.
            private readonly RunOfPixels[][] runsOfCells;   // For each row of cells, or null for a row whose runs no colorant needs.

            // reduction: the function that reduces the band.
            // input: the pieces of the input.
            // pixels: the result pixels of the band, from the top left corner of the page.
            public BandOfPage(CompositeDepthReduction reduction, IReadOnlyList<DepthReductionInput> input, Rectangle pixels)
            {
                this.reduction = reduction;
                this.pixels = pixels;
                grid = reduction.grid;
                pieces = new PieceOfBand[input.Count];
                for (int i = 0; i < pieces.Length; ++i)
                    pieces[i] = new PieceOfBand(reduction, input[i], pixels, (i > 0) ? pieces[i - 1].EndPixel : 0, methodSets);

                Rectangle subsamples = grid.GetSubsamples(pixels);
                firstRowOfCells = subsamples.Top / grid.SubsamplesDown;
                runsOfCells = new RunOfPixels[subsamples.Height / grid.SubsamplesDown][];
                bits = new byte[pixels.Height][][];
            }

            // Reduce the band. Returns for each row the bits of each process colorant.
            public byte[][][] Reduce()
            {
                ReduceByThresholds();
                Diffuse();
                return bits;
            }

            // Make the dots of the threshold methods. Their rows do not depend on each other, so they are reduced in parallel. The rows of
            // result pixels of the same subsamples have the same shares and the same methods, so they are reduced together, and all the
            // colorants share the runs of the pixels with the same methods.
            private void ReduceByThresholds()
            {
                ThresholdsOfBand thresholds = new ThresholdsOfBand(methodSets, pixels);
                bool[] hasDiffusion = Enumerable.Range(0, Colorant.ProcessColorants.Count).Select(methodSets.HasDiffusion).ToArray();
                Parallel.For(0, runsOfCells.Length, () => (new byte[pixels.Width], new byte[pixels.Width], new List<RunOfPixels>()), (rowOfCells, state, buffers) => {
                    (byte[] shares, byte[] thresholdsOfPixels, List<RunOfPixels> runs) = buffers;
                    (int start, int end) = FindRows(rowOfCells);
                    for (int row = start; row < end; ++row)
                        bits[row - pixels.Top] = Colorant.ProcessColorants.Select(colorant => new byte[(pixels.Width + 7) / 8]).ToArray();

                    runs.Clear();
                    for (int k = 0; k < Colorant.ProcessColorants.Count; ++k) {
                        Array.Clear(shares);
                        if (pieces.Count(piece => piece.CopyShares(k, start, shares)) == 0)
                            continue;
                        if (runs.Count == 0 && !thresholds.HasOneMethod(k)) {
                            foreach (PieceOfBand piece in pieces)
                                piece.AddRuns(start, runs);
                            runsOfCells[rowOfCells] = runs.ToArray();
                        }
                        if (hasDiffusion[k]) {
                            if (thresholds.HasOneMethod(k))
                                continue;
                            for (int i = 0; i < runs.Count; ++i) {
                                int startOfRun = (i > 0) ? runs[i - 1].End : 0;
                                if (methodSets.IsDiffused(runs[i].MethodSet, k))
                                    shares.AsSpan(startOfRun, runs[i].End - startOfRun).Clear();
                            }
                        }
                        for (int row = start; row < end; ++row)
                            BitRows.Reduce(shares, thresholds.GetRow(k, row, runs, thresholdsOfPixels), bits[row - pixels.Top][k]);
                    }
                    return buffers;
                }, buffers => { });
            }

            // The rows of the page of a row of cells: the first one and the one after the last.
            private (int Start, int End) FindRows(int rowOfCells)
            {
                int first = (firstRowOfCells + rowOfCells) * grid.PixelsDown;
                return (Math.Max(pixels.Top, first), Math.Min(pixels.Bottom, first + grid.PixelsDown));
            }

            // Make the dots of the error diffusion, in blocks of the page that do not depend on each other.
            private void Diffuse()
            {
                List<int> colorants = Enumerable.Range(0, Colorant.ProcessColorants.Count).Where(methodSets.HasDiffusion).ToList();
                if (colorants.Count == 0)
                    return;
                List<Rectangle> blocks = reduction.blocks.FindTouched(pixels);
                Parallel.For(0, blocks.Count * colorants.Count, i => Diffuse(Rectangle.Intersect(blocks[i / colorants.Count], pixels), colorants[i % colorants.Count]));
            }

            // Make the dots of the error diffusion of a process colorant in a block.
            // block: the result pixels of the block, from the top left corner of the page.
            // k: the index of the process colorant.
            private void Diffuse(Rectangle block, int k)
            {
                int[] targets = ArrayPool<int>.Shared.Rent(block.Width * block.Height);
                byte[] dots = ArrayPool<byte>.Shared.Rent(block.Width * block.Height);
                try {
                    if (FindTargets(block, k, targets)) {
                        // The dots of the threshold methods.
                        int column = block.Left - pixels.Left;
                        for (int row = 0; row < block.Height; ++row)
                            BitRows.Read(bits[block.Top + row - pixels.Top][k], column, dots.AsSpan(row * block.Width, block.Width));

                        reduction.diffusions[k].Reduce(targets, block.Size, block.Location, dots);
                        for (int row = 0; row < block.Height; ++row) {
                            // Blocks side by side can have bits in the same byte.
                            byte[] bitsOfRow = bits[block.Top + row - pixels.Top][k];
                            lock (bitsOfRow)
                                BitRows.Ink(dots.AsSpan(row * block.Width, block.Width), bitsOfRow, column);
                        }
                    }
                }
                finally {
                    ArrayPool<int>.Shared.Return(targets);
                    ArrayPool<byte>.Shared.Return(dots);
                }
            }

            // Find what the pixels of a block ask of the error diffusion of a process colorant. Returns false when they ask nothing.
            // block, k: the block and the index of the process colorant.
            // targets: gets the target of each pixel, row by row, or 0 for one that another method reduces (ColorantDiffusion.Reduce).
            private bool FindTargets(Rectangle block, int k, int[] targets)
            {
                Array.Clear(targets, 0, block.Width * block.Height);
                bool hasOneMethod = methodSets.HasOneMethod(k), hasTargets = false;
                int left = block.Left - pixels.Left, right = left + block.Width, row = block.Top;
                while (row < block.Bottom) {
                    int rowOfCells = grid.GetSubsamples(new Rectangle(0, row, 1, 1)).Top / grid.SubsamplesDown - firstRowOfCells;
                    Span<int> targetsOfRow = targets.AsSpan((row - block.Top) * block.Width, block.Width);
                    bool rowHasTargets = false;
                    if (hasOneMethod) {
                        rowHasTargets = FindTargetsOfRow(row, left, right, k, targetsOfRow);
                    }
                    else if (runsOfCells[rowOfCells] != null) {
                        int start = 0;
                        foreach (RunOfPixels run in runsOfCells[rowOfCells]) {
                            int from = Math.Max(start, left), to = Math.Min(run.End, right);
                            if (from < to && methodSets.IsDiffused(run.MethodSet, k))
                                rowHasTargets |= FindTargetsOfRow(row, from, to, k, targetsOfRow.Slice(from - left));
                            start = run.End;
                        }
                    }

                    // The next rows of the same subsamples have the same targets.
                    int end = Math.Min(block.Bottom, FindRows(rowOfCells).End);
                    for (++row; row < end; ++row) {
                        if (rowHasTargets)
                            targetsOfRow.CopyTo(targets.AsSpan((row - block.Top) * block.Width));
                    }
                    hasTargets |= rowHasTargets;
                }
                return hasTargets;
            }

            // Find the targets of pixels of a row. Returns false when they are all 0.
            // row: the row of the page.
            // from, to: the first pixel and the one after the last, from the first of the band.
            // k: the index of the process colorant.
            // targets: gets the targets of the pixels that have more than 0.
            private bool FindTargetsOfRow(int row, int from, int to, int k, Span<int> targets)
            {
                bool hasTargets = false;
                foreach (PieceOfBand piece in pieces)
                    hasTargets |= piece.CopyTargets(k, row, from, to, reduction.diffusions[k], targets);
                return hasTargets;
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
            // pixels: the result pixels of the band, from the top left corner of the page.
            // firstPixel: the first result pixel across of the piece, from the first of the band.
            // methodSets: the sets of methods of the band, which gets those of the piece.
            public PieceOfBand(CompositeDepthReduction reduction, DepthReductionInput input, Rectangle pixels, int firstPixel, MethodSets methodSets)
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
                for (int x = firstPixel; x < pixels.Width; ++x) {
                    int column = grid.GetSubsamples(new Rectangle(pixels.Left + x, 0, 1, 1)).Left - subsamples.Left;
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

            // Copy the targets of result pixels of the piece in a row for the error diffusion of a process colorant: the mean target of the
            // subsamples of each. Returns false, and copies nothing, when they are all 0.
            // k: the index of the process colorant.
            // row: the row of the page.
            // from, to: the first pixel and the one after the last, from the first of the band. Some of them can be beside the piece.
            // diffusion: the error diffusion of the colorant.
            // targets: gets the targets that are more than 0, for the pixels from the first of them.
            public bool CopyTargets(int k, int row, int from, int to, ColorantDiffusion diffusion, Span<int> targets)
            {
                int first = from;
                from = Math.Max(from, firstPixel);
                to = Math.Min(to, EndPixel);
                if (planes[k] == null || from >= to)
                    return false;
                ReadOnlySpan<byte> subsamplesOfRow = planes[k].AsSpan(FirstSubsample(row), grid.SubsamplesDown * subsamples.Width);

                bool hasTargets = false;
                int count = grid.SubsamplesAcross * grid.SubsamplesDown, cell = Array.BinarySearch(endsOfCells, from + 1);
                for (cell = (cell < 0) ? ~cell : cell; from < to; ++cell) {
                    int sum = 0, end = Math.Min(to, endsOfCells[cell]);
                    for (int at = columnsOfCells[cell]; at < subsamplesOfRow.Length; at += subsamples.Width) {
                        for (int i = 0; i < grid.SubsamplesAcross; ++i)
                            sum += diffusion.GetTarget(subsamplesOfRow[at + i]);
                    }
                    if (sum > 0) {
                        targets.Slice(from - first, end - from).Fill(Math.Max(1, (sum + count / 2) / count));
                        hasTargets = true;
                    }
                    from = end;
                }
                return hasTargets;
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
