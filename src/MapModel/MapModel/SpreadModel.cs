using System;
using System.Numerics;

namespace PurplePen.MapModel
{
    // How far a colorant spreads past the edges of its ink on the paper, in micrometers: across the page at the edges that go down it, and
    // down the page at the edges that go across it. They are distances on the paper, so they do not depend on the resolution of a device.
    public readonly record struct ColorantSpread(float Across, float Down);

    // The spread model of a colorant on the grid of a device: it calculates from the samples that the device inks which part of the paper the
    // colorant covers. Each edge of the ink moves outward by the spread. A narrow gap across the page closes by more than the spread of its
    // edges, the more the narrower it is, so one of 1/600 in fills. The measured lines and gaps show the same law for each colorant.
    //
    // The model divides a sample into cells across the page. In a row of samples, each cell is covered or blank over the whole height of the
    // row. The ink of a row covers the same cells above and below the row too, as far as the spread down the page goes.
    public sealed class SpreadModel
    {
        private const double MicrometersPerInch = 25400;

        // The cells to an inch. A sample has a whole number of them, and at most as many as the second.
        private const int CellsPerInch = 19200, MaxCellsOfSample = 32;

        // The law of the narrow gaps, in micrometers: a gap of the width w closes by LargestClosing × (1 - w / ClosingGap)² beside the spread of
        // its edges, and one that is wider than ClosingGap by the spread only.
        private const double ClosingGap = 254, LargestClosing = 54;

        private readonly int[] closings;        // For each number of samples in a gap, the cells by which it closes beside the spread of its edges.

        // Make the model.
        // spread: the spread of the colorant.
        // samplesPerInchAcross, samplesPerInchDown: the samples of the device to an inch.
        public SpreadModel(ColorantSpread spread, int samplesPerInchAcross, int samplesPerInchDown)
        {
            if (!(spread.Across >= 0 && spread.Down >= 0) || float.IsInfinity(spread.Across) || float.IsInfinity(spread.Down))
                throw new ArgumentOutOfRangeException(nameof(spread), spread, "The spread is a distance.");
            if (samplesPerInchAcross <= 0 || samplesPerInchDown <= 0)
                throw new ArgumentException("The grid of a device has samples across and down.");

            CellsOfSample = Math.Clamp((int)Math.Round((double)CellsPerInch / samplesPerInchAcross), 1, MaxCellsOfSample);
            double sample = MicrometersPerInch / samplesPerInchAcross, cell = sample / CellsOfSample;
            SpreadAcross = (int)Math.Round(spread.Across / cell);
            closings = new int[(int)Math.Ceiling(ClosingGap / sample)];
            for (int gap = 1; gap < closings.Length; ++gap)
                closings[gap] = (int)Math.Round(LargestClosing * Math.Pow(1 - gap * sample / ClosingGap, 2) / cell);

            SpreadDown = spread.Down * samplesPerInchDown / MicrometersPerInch;
            ReachAcross = Math.Max(closings.Length, (int)Math.Ceiling((double)SpreadAcross / CellsOfSample));
        }

        // The cells across of a sample.
        public int CellsOfSample { get; }

        // How far each edge of the ink moves across the page, in cells.
        internal int SpreadAcross { get; }

        // How far the ink of a row reaches above and below the row, in the heights of a row.
        public double SpreadDown { get; }

        // The samples beside a place that tell whether the place is covered.
        public int ReachAcross { get; }

        // The cells by which a gap across the page closes beside the spread of its edges. The ink to the left of the gap covers half of them,
        // rounded down.
        // samples: the blank samples of the gap.
        internal int GetClosing(int samples)
        {
            return (samples < closings.Length) ? closings[samples] : 0;
        }

        // Find the cells that the ink of a row of samples covers. Returns false, with blank cells, for a row without ink.
        // bits: the bits of the row, one to a sample, the first sample in the high bit of the first byte. A bit of 1 inks its sample.
        // width: the number of the samples. The model takes those beside them as blank.
        // cells: gets the cells of the samples, the first cell in the low bit of the first word.
        public bool CoverRow(ReadOnlySpan<byte> bits, int width, Span<ulong> cells)
        {
            cells.Clear();
            int start = FindSample(bits, 0, width, true);
            if (start == width)
                return false;

            int from = start * CellsOfSample - SpreadAcross;
            while (true) {
                int end = FindSample(bits, start, width, false);
                int to = end * CellsOfSample + SpreadAcross;
                start = FindSample(bits, end, width, true);
                if (start == width) {
                    Cover(cells, from, Math.Min(to, width * CellsOfSample));
                    return true;
                }

                // The ink goes on over a gap that fills.
                int closing = GetClosing(start - end);
                int blank = start * CellsOfSample - SpreadAcross - to - closing;
                if (blank > 0) {
                    to += closing / 2;
                    Cover(cells, from, to);
                    from = to + blank;
                }
            }
        }

        // Find the first sample of a row, from a place on, that is inked or that is blank. Returns the number of the samples when there is none.
        // bits, width: the row, as in CoverRow.
        // start: the first place.
        // isInked: whether the sample is inked.
        private static int FindSample(ReadOnlySpan<byte> bits, int start, int width, bool isInked)
        {
            if (start >= width)
                return width;

            byte others = isInked ? (byte)0 : (byte)0xFF;
            int at = start >> 3;
            int found = (bits[at] ^ others) & (0xFF >> (start & 7));
            if (found == 0) {
                int skipped = bits.Slice(at + 1).IndexOfAnyExcept(others);
                if (skipped < 0)
                    return width;
                at += 1 + skipped;
                found = bits[at] ^ others;
            }
            return Math.Min(width, 8 * at + BitOperations.LeadingZeroCount((uint)found) - 24);
        }

        // Cover cells.
        // cells: the cells of a row.
        // from, to: the first cell, which can be before the row, and the cell after the last.
        private static void Cover(Span<ulong> cells, int from, int to)
        {
            from = Math.Max(from, 0);
            if (from >= to)
                return;

            int first = from >> 6, last = (to - 1) >> 6;
            ulong ofFirst = ulong.MaxValue << (from & 63), ofLast = ulong.MaxValue >> (63 - ((to - 1) & 63));
            if (first == last) {
                cells[first] |= ofFirst & ofLast;
                return;
            }
            cells[first] |= ofFirst;
            cells.Slice(first + 1, last - first - 1).Fill(ulong.MaxValue);
            cells[last] |= ofLast;
        }
    }
}
