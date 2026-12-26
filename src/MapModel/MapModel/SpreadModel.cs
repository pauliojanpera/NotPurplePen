using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace PurplePen.MapModel
{
    // How a colorant spreads on the paper of a device. All are distances on the paper, in micrometers.
    // Across, Down: how far the straight edges of wide ink move outward, across the page at the edges that go down it, and down the page at the
    //   edges that go across it.
    // Blur: the standard deviation of the Gaussian with which the device blurs the ink. Null, when it is not known, is the usual blur of a laser
    //   printer of the resolution.
    // GapClosing: how the narrow gaps close beside that.
    public readonly record struct ColorantSpread(float Across, float Down, float? Blur = null, GapClosing GapClosing = default);

    // By how much more than the spread of its edges a narrow gap across the page closes between wide ink, in micrometers: a gap of the width w by
    // Largest × (1 - w / WidestGap)², and one that is not narrower than WidestGap by nothing. Beside ink of one device pixel the closing is 0, and it
    // grows with the width of the ink up to its full measure beside ink of WideInk.
    public readonly record struct GapClosing(float Largest, float WidestGap, float WideInk);

    // The spread model of a colorant on the grid of a device: it calculates from the samples that the device inks which part of the paper the
    // colorant covers (CoveredPaper).
    //
    // The device exposes the ink of its samples with a blur, and the colorant covers the paper where the exposure is above a threshold. The
    // threshold moves each straight edge of wide ink outward by the spread. No place of a single dot gets the full exposure, so the dot is smaller
    // than the spread of its edges tells, and dots near each other make each other larger. On some devices, a narrow gap across the page closes by
    // more than the spread of its edges (GapClosing).
    //
    // The model divides a sample into cells across the page and into strips down it. A colorant covers a cell of a strip or leaves it blank. The
    // ink of the samples in a window around a sample tells which of its cells are covered. Most windows are at many places of a page, so the model
    // keeps the cells that it has calculated for them. Several threads can use a model at the same time.
    public sealed class SpreadModel
    {
        private const double MicrometersPerInch = 25400;

        // The cells across and the strips down in a device pixel, the smallest square of whole samples. A sample has at most 8 of them in each
        // direction, so that its cells are in a word.
        private const int CellsOfPixel = 16, StripsOfPixel = 8, MostOfSample = 8;

        // The usual blur of a laser printer, in device pixels: at the half of its peak, the spot of the laser is about as wide as a device pixel. A
        // blur that is less than LeastBlur changes hardly a cell.
        private const double UsualBlur = 0.4, LeastBlur = 0.05;

        // A window reaches at least this far past its sample, and at least a device pixel, and the threshold gives a spread up to this large, in standard
        // deviations of the blur. The ink at the border of a window is taken to go on, and the ink beside it gives a few hundredths of the full exposure
        // at the most.
        private const double ReachOfBlur = 1.65, LargestSpreadOfThreshold = 2;

        private readonly double blur;               // In device pixels.
        private readonly double widerAcross;        // How much wider than its samples the ink is at each edge, in device pixels.
        private readonly double threshold;
        private readonly int samplesOfWindow, rowsOfWindow;
        private readonly int cellsOfEdge;           // The cells that a straight edge down the page moves.
        private readonly int[] closings;            // For each number of samples in a gap, the cells by which it closes beside the spread of its edges.
        private readonly int samplesOfFullClosing;  // How much wider than a device pixel the ink beside such a gap is.
        private readonly ulong everyStrip;          // The first cell of each strip of a sample.

        // For each cell across of a sample, the parts of the blur on the right side of the edges at the borders of the samples of a window, for the
        // left edges and for the right edges of ink.
        private readonly double[][] fromLeftEdge, fromRightEdge;

        // For each strip of a sample, the parts of the blur in the rows of a window, and in what the ink is higher than its rows at an upper edge above
        // each row and at a lower edge there.
        private readonly double[][] inRow, aboveUpperEdge, belowLowerEdge;

        // The covered cells by a hash of the ink of the window, and the ink of the window, combined with the cells: of an entry that two threads write at
        // the same time, the two parts do not fit together.
        private const int BitsOfPlace = 16;
        private readonly ulong[] keptCells = new ulong[1 << BitsOfPlace], keptInk = new ulong[1 << BitsOfPlace];

        // Make the model.
        // spread: the spread of the colorant.
        // samplesPerInchAcross, samplesPerInchDown: the samples of the device to an inch.
        public SpreadModel(ColorantSpread spread, int samplesPerInchAcross, int samplesPerInchDown)
        {
            GapClosing gapClosing = spread.GapClosing;
            if (!new[] { spread.Across, spread.Down, spread.Blur ?? 0, gapClosing.Largest, gapClosing.WidestGap, gapClosing.WideInk }.All(distance => distance >= 0 && !float.IsInfinity(distance)))
                throw new ArgumentOutOfRangeException(nameof(spread), spread, "The spread is made of distances.");
            if (samplesPerInchAcross <= 0 || samplesPerInchDown <= 0)
                throw new ArgumentException("The grid of a device has samples across and down.");

            int pixelsPerInch = Math.Min(samplesPerInchAcross, samplesPerInchDown);
            SamplesOfPixel = (int)Math.Round((double)samplesPerInchAcross / pixelsPerInch);
            RowsOfPixel = (int)Math.Round((double)samplesPerInchDown / pixelsPerInch);
            CellsOfSample = Math.Clamp(CellsOfPixel / SamplesOfPixel, 1, MostOfSample);
            StripsOfRow = Math.Clamp(StripsOfPixel / RowsOfPixel, 1, MostOfSample);
            everyStrip = Enumerable.Range(0, StripsOfRow).Aggregate(0UL, (cells, strip) => cells | 1UL << (strip * CellsOfSample));

            // The threshold gives the edges the smaller of the two spreads, and the ink is wider or higher by the rest of the larger one.
            double pixel = MicrometersPerInch / pixelsPerInch, across = spread.Across / pixel, down = spread.Down / pixel;
            blur = Math.Max(LeastBlur, spread.Blur / pixel ?? UsualBlur);
            double spreadOfThreshold = Math.Min(Math.Min(across, down), LargestSpreadOfThreshold * blur);
            threshold = IntegrateGaussian(-spreadOfThreshold / blur);
            widerAcross = across - spreadOfThreshold;
            double higherDown = down - spreadOfThreshold;

            // The ink of a window is in a word. A window that would be larger gets smaller in the direction in which it then still has the larger part of
            // its reach.
            double reachAcross = (ReachOfBlur * blur + widerAcross) * SamplesOfPixel, reachDown = (ReachOfBlur * blur + higherDown) * RowsOfPixel;
            SamplesAround = Math.Max(SamplesOfPixel, (int)Math.Ceiling(reachAcross));
            RowsAround = Math.Max(RowsOfPixel, (int)Math.Ceiling(reachDown));
            while ((2 * SamplesAround + 1) * (2 * RowsAround + 1) > 64) {
                if ((SamplesAround - 1) / reachAcross >= (RowsAround - 1) / reachDown)
                    --SamplesAround;
                else
                    --RowsAround;
            }
            samplesOfWindow = 2 * SamplesAround + 1;
            rowsOfWindow = 2 * RowsAround + 1;

            // Places are in device pixels from the first sample of the window. An edge at the border of the window is far away.
            double[] placesOfCells = Enumerable.Range(0, CellsOfSample).Select(cell => (SamplesAround + (cell + 0.5) / CellsOfSample) / SamplesOfPixel).ToArray();
            double[] placesOfStrips = Enumerable.Range(0, StripsOfRow).Select(strip => (RowsAround + (strip + 0.5) / StripsOfRow) / RowsOfPixel).ToArray();
            double[][] FindParts(double[] places, int count, Func<double, int, double> findPart) => Array.ConvertAll(places, place => Enumerable.Range(0, count).Select(i => findPart(place, i)).ToArray());
            double PassEdge(double place, int border, int borders, int ofBorder, double moved) =>
                (border == 0) ? 1 : (border == borders) ? 0 : IntegrateGaussian((place - (double)border / ofBorder - moved) / blur);
            fromLeftEdge = FindParts(placesOfCells, samplesOfWindow + 1, (place, border) => PassEdge(place, border, samplesOfWindow, SamplesOfPixel, -widerAcross));
            fromRightEdge = FindParts(placesOfCells, samplesOfWindow + 1, (place, border) => PassEdge(place, border, samplesOfWindow, SamplesOfPixel, widerAcross));
            inRow = FindParts(placesOfStrips, rowsOfWindow, (place, row) => PassEdge(place, row, rowsOfWindow, RowsOfPixel, 0) - PassEdge(place, row + 1, rowsOfWindow, RowsOfPixel, 0));
            aboveUpperEdge = FindParts(placesOfStrips, rowsOfWindow, (place, row) => PassEdge(place, row, rowsOfWindow, RowsOfPixel, -higherDown) - PassEdge(place, row, rowsOfWindow, RowsOfPixel, 0));
            belowLowerEdge = FindParts(placesOfStrips, rowsOfWindow, (place, row) => PassEdge(place, row, rowsOfWindow, RowsOfPixel, 0) - PassEdge(place, row, rowsOfWindow, RowsOfPixel, higherDown));

            int cellsOfPixel = CellsOfSample * SamplesOfPixel;
            cellsOfEdge = (int)Math.Ceiling(across * cellsOfPixel - 0.5);
            closings = new int[(gapClosing.Largest > 0) ? (int)Math.Ceiling(gapClosing.WidestGap / pixel * SamplesOfPixel) : 0];
            for (int gap = 1; gap < closings.Length; ++gap)
                closings[gap] = (int)Math.Round(gapClosing.Largest * Math.Pow(1 - gap * pixel / SamplesOfPixel / gapClosing.WidestGap, 2) / pixel * cellsOfPixel);
            samplesOfFullClosing = Math.Max(1, (int)Math.Round((gapClosing.WideInk / pixel - 1) * SamplesOfPixel));
        }

        // The cells across of a sample, and the strips down.
        public int CellsOfSample { get; }
        public int StripsOfRow { get; }

        // The samples beside a place, and the rows above and below it, that tell whether the place is covered.
        public int ReachAcross
        {
            get { return (closings.Length > 0) ? Math.Max(SamplesAround, closings.Length + SamplesOfPixel + samplesOfFullClosing) : SamplesAround; }
        }

        public int ReachDown
        {
            get { return RowsAround; }
        }

        // The samples across and the rows of a device pixel.
        internal int SamplesOfPixel { get; }
        internal int RowsOfPixel { get; }

        // The samples before and after the sample in the middle of a window, and the rows above and below it.
        internal int SamplesAround { get; }
        internal int RowsAround { get; }

        // The part of a Gaussian blur that comes from one side of a place (Abramowitz and Stegun, 26.2.17).
        // z: the place, in standard deviations from the middle of the Gaussian.
        private static double IntegrateGaussian(double z)
        {
            double t = 1 / (1 + 0.2316419 * Math.Abs(z));
            double rest = Math.Exp(-z * z / 2) / Math.Sqrt(2 * Math.PI) * t * (0.319381530 + t * (-0.356563782 + t * (1.781477937 + t * (-1.821255978 + t * 1.330274429))));
            return (z >= 0) ? 1 - rest : rest;
        }

        // Find the cells that the colorant covers in a row of samples. The cells of a sample are in a word, one strip after another from the top, and
        // the first cell of a strip in the lowest of its bits.
        // rows: the ink of the rows from RowsAround above the row to as far below it, or null for a row without ink.
        // covered: gets the cells of each sample of the row.
        internal void Cover(ReadOnlySpan<InkOfRow> rows, Span<ulong> covered)
        {
            Span<ulong> ink = stackalloc ulong[rowsOfWindow];
            ulong mask = ulong.MaxValue >> (64 - samplesOfWindow);
            int samplesOfStep = 64 - 2 * SamplesAround;
            for (int first = 0; first < covered.Length; first += samplesOfStep) {
                // The ink of the windows of some samples.
                ulong some = 0, all = ulong.MaxValue;
                for (int row = 0; row < ink.Length; ++row) {
                    ink[row] = (rows[row] != null) ? rows[row].Get(first - SamplesAround, 64) : 0;
                    some |= ink[row];
                    all &= ink[row];
                }

                Span<ulong> ofStep = covered.Slice(first, Math.Min(samplesOfStep, covered.Length - first));
                if (some == 0) {
                    ofStep.Clear();
                }
                else if (all == ulong.MaxValue) {
                    ofStep.Fill(ulong.MaxValue >> (64 - CellsOfSample * StripsOfRow));
                }
                else {
                    for (int x = 0; x < ofStep.Length; ++x) {
                        ulong window = 0;
                        for (int row = ink.Length - 1; row >= 0; --row) {
                            window = window << samplesOfWindow | ink[row] & mask;
                            ink[row] >>= 1;
                        }
                        ofStep[x] = FindCovered(window);
                    }
                }
            }
            if (closings.Length > 0)
                CloseGaps(rows, covered);
        }

        // Find the cells that the colorant covers in the sample in the middle of a window.
        // ink: the ink of the window, row by row from the top, each from its first sample in the lowest bit.
        private ulong FindCovered(ulong ink)
        {
            int place = (int)(ink * 0x9E3779B97F4A7C15 >> (64 - BitsOfPlace));
            ulong cells = Volatile.Read(ref keptCells[place]);
            if ((Volatile.Read(ref keptInk[place]) ^ cells) != ink) {
                cells = CalculateCovered(ink);
                Volatile.Write(ref keptCells[place], cells);
                Volatile.Write(ref keptInk[place], ink ^ cells);
            }
            return cells;
        }

        private ulong CalculateCovered(ulong ink)
        {
            List<(int From, int To)>[] runsOfRows = Enumerable.Range(0, rowsOfWindow).Select(row => FindRuns(ink >> row * samplesOfWindow)).ToArray();
            double[] exposures = new double[rowsOfWindow];
            ulong covered = 0;
            for (int cell = 0; cell < CellsOfSample; ++cell) {
                for (int row = 0; row < rowsOfWindow; ++row)
                    exposures[row] = runsOfRows[row].Sum(run => fromLeftEdge[cell][run.From] - fromRightEdge[cell][run.To]);

                // An edge between two rows is where their exposures differ.
                for (int strip = 0; strip < StripsOfRow; ++strip) {
                    double exposure = exposures[0] * inRow[strip][0];
                    for (int row = 1; row < rowsOfWindow; ++row) {
                        double difference = exposures[row] - exposures[row - 1];
                        exposure += exposures[row] * inRow[strip][row] + ((difference > 0) ? difference * aboveUpperEdge[strip][row] : -difference * belowLowerEdge[strip][row]);
                    }
                    if (exposure > threshold)
                        covered |= 1UL << (strip * CellsOfSample + cell);
                }
            }
            return covered;
        }

        // Find the runs of the ink of a row of a window, each from the border before its first sample to the one after its last. Ink goes on over a gap that
        // the wider ink fills.
        private List<(int From, int To)> FindRuns(ulong ink)
        {
            List<(int From, int To)> runs = new List<(int From, int To)>();
            for (int x = 0; x < samplesOfWindow; ++x) {
                if ((ink >> x & 1) == 0)
                    continue;
                if (runs.Count > 0 && x - runs[^1].To <= 2 * widerAcross * SamplesOfPixel)
                    runs[^1] = (runs[^1].From, x + 1);
                else
                    runs.Add((x, x + 1));
            }
            return runs;
        }

        // Cover the parts of the narrow gaps of a row by which they close beside the spread of their edges. A gap closes when it goes on in the rows above
        // and below the row.
        // rows, covered: as in Cover.
        private void CloseGaps(ReadOnlySpan<InkOfRow> rows, Span<ulong> covered)
        {
            InkOfRow above = rows[RowsAround - 1], row = rows[RowsAround], below = rows[RowsAround + 1];
            if (row == null)
                return;

            for (int startOfInk = row.FindInk(0), end = row.FindBlank(startOfInk), next = row.FindInk(end); next < covered.Length; end = row.FindBlank(next), next = row.FindInk(end)) {
                bool isFilled = false;
                if (next - end < closings.Length && end - startOfInk > SamplesOfPixel && IsBlankInTheMiddle(above, end, next) && IsBlankInTheMiddle(below, end, next)) {
                    int narrowerInk = Math.Min(end - startOfInk, row.FindBlank(next) - next);
                    int closing = closings[next - end] * Math.Clamp(narrowerInk - SamplesOfPixel, 0, samplesOfFullClosing) / samplesOfFullClosing;
                    isFilled = (next - end) * CellsOfSample <= 2 * cellsOfEdge + closing;
                    if (isFilled) {
                        Cover(covered, end * CellsOfSample, next * CellsOfSample);
                    }
                    else if (closing > 0) {
                        Cover(covered, end * CellsOfSample, end * CellsOfSample + cellsOfEdge + closing / 2);
                        Cover(covered, next * CellsOfSample - cellsOfEdge - (closing + 1) / 2, next * CellsOfSample);
                    }
                }
                if (!isFilled)
                    startOfInk = next;
            }
        }

        // Is a row blank in the middle of a gap of another row? The gap is from the sample after some ink to the first sample of the next ink.
        private static bool IsBlankInTheMiddle(InkOfRow row, int gap, int endOfGap)
        {
            return row == null || !row.IsInked((gap + endOfGap - 1) / 2) && !row.IsInked((gap + endOfGap) / 2);
        }

        // Cover all the strips of a row from a cell to another.
        private void Cover(Span<ulong> covered, int from, int to)
        {
            for (int cell = from; cell < to; ++cell)
                covered[cell / CellsOfSample] |= everyStrip << (cell % CellsOfSample);
        }
    }
}
