#if TEST
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

namespace PurplePen.MapModel.Tests
{
    // Tests of the spread model: the part of the paper that rows of samples cover. DeviceProfileTests compares the model with the measured lines,
    // gaps and dots of a printer.
    [TestFixture]
    public class SpreadModelTests
    {
        private const double UsualBlur = 0.4;       // In device pixels.

        // The closing of the gaps of a measured printer, and another law.
        private static readonly GapClosing measuredClosing = new GapClosing(54, 254, 423), otherClosing = new GapClosing(25, 400, 200);

        private static readonly (int Across, int Down)[] grids = { (600, 600), (1200, 600), (2400, 600), (1200, 1200), (600, 1200) };

        // Each edge of wide ink moves by the spread, across the page and down it, to the nearest cell or strip, however much the device blurs it.
        [Test]
        public void EdgesOfWideInkMoveByTheSpread([Values(null, 0F, 5F, 12F)] float? blur)
        {
            foreach ((int across, int down) in grids) {
                int side = across / 60, sideDown = down / 60;       // 1/60 in
                foreach ((float edgeAcross, float edgeDown) in new[] { (0F, 0F), (5F, 12F), (12F, 5F), (40F, 7F), (7F, 40F), (50F, 50F) }) {
                    ColorantSpread spread = new ColorantSpread(edgeAcross, edgeDown, blur);
                    Paper paper = new Paper(spread, across, down, 3 * side, 3 * sideDown, (x, y) => x >= side && x < 2 * side && y >= sideDown && y < 2 * sideDown);
                    string name = $"{across} x {down}, {spread}";
                    (double left, double right) = paper.FindRunsAcross(3 * sideDown / 2 * paper.Model.StripsOfRow).Single();
                    Assert.AreEqual(25400 / 60.0 - spread.Across, left, 1.01 * paper.Cell, name);
                    Assert.AreEqual(2 * 25400 / 60.0 + spread.Across, right, 1.01 * paper.Cell, name);
                    (double top, double bottom) = paper.FindRunsDown(3 * side / 2 * paper.Model.CellsOfSample).Single();
                    Assert.AreEqual(25400 / 60.0 - spread.Down, top, 0.6 * paper.Strip, name);
                    Assert.AreEqual(2 * 25400 / 60.0 + spread.Down, bottom, 0.6 * paper.Strip, name);
                }
            }
        }

        // On a device whose narrow gaps close by more than the spread of their edges, a gap between wide ink does it the more the narrower it is, and from
        // both of its sides alike. The law is that of the distances on the paper, so it does not depend on the resolution. With the law of the measured
        // printer, a gap of 1/600 in fills. On another device, the gaps close by the spread only.
        [Test]
        public void NarrowGapsBetweenWideInkCloseByTheirLaw()
        {
            foreach (GapClosing law in new[] { measuredClosing, otherClosing, default })
            foreach (int samplesPerInch in new[] { 600, 1200, 2400 }) {
                int side = samplesPerInch / 60;
                for (int gap = 1; gap < 2 * side; ++gap) {
                    Paper paper = new Paper(new ColorantSpread(8, 8, null, law), samplesPerInch, 600, 2 * side + gap, 5, (x, y) => x < side || x >= side + gap);
                    double width = gap * 25400.0 / samplesPerInch, open = width - ((width < law.WidestGap) ? law.Largest * Math.Pow(1 - width / law.WidestGap, 2) : 0);
                    string name = $"{law}, {samplesPerInch} samples to an inch, a gap of {gap}";
                    List<(double From, double To)> covered = paper.FindRunsAcross(2 * paper.Model.StripsOfRow).ToList();
                    if (law == measuredClosing && gap <= samplesPerInch / 600)
                        Assert.AreEqual(1, covered.Count, name);
                    else if (open > 1.25 * 25400 / 600) {
                        // The blur of one side does not reach the edge of the other.
                        Assert.AreEqual(2, covered.Count, name);
                        Assert.AreEqual(open - 16, covered[1].From - covered[0].To, 2 * paper.Cell, name);
                        Assert.AreEqual(25400 / 60.0 + width / 2, (covered[0].To + covered[1].From) / 2, paper.Cell, name + " stays in its place");
                    }
                }
            }
        }

        // Beside a line of one device pixel, a gap does not close by more than the spread. It closes more beside wider ink, up to ink of the width that the
        // law tells, which is that of ten device pixels here.
        [Test]
        public void GapsCloseMoreBesideWiderInk()
        {
            double[] open = Enumerable.Range(1, 14).Select(pixels => {
                Paper paper = new Paper(new ColorantSpread(8, 8, null, measuredClosing), 1200, 600, 4 * pixels + 4, 5, (x, y) => x < 2 * pixels || x >= 2 * pixels + 4);
                (double From, double To)[] covered = paper.FindRunsAcross(2 * paper.Model.StripsOfRow).ToArray();
                return covered[1].From - covered[0].To;
            }).ToArray();
            Assert.Greater(open[0], 25400 / 300.0 - 16);
            for (int i = 1; i < 10; ++i)
                Assert.Less(open[i], open[i - 1] + 0.001, $"ink of {i + 1} device pixels");
            Assert.Less(open[9], open[0] - 20);
            Assert.That(open.Skip(10), Is.All.EqualTo(open[9]).Within(0.001));
        }

        // A dot of one device pixel covers less than its edges with their spread would. Two dots that meet at their corners cover more than two far from
        // each other.
        [Test]
        public void SmallInkCoversLess()
        {
            foreach ((int across, int down) in grids) {
                int pixelsPerInch = Math.Min(across, down), samplesOfPixel = across / pixelsPerInch, rowsOfPixel = down / pixelsPerInch;
                foreach (double pixels in new[] { 0.07, 0.2, 0.33 }) {
                    ColorantSpread spread = new ColorantSpread((float)(pixels * 25400 / pixelsPerInch), (float)(pixels * 25400 / pixelsPerInch));
                    double CountPixels(params (int X, int Y)[] dots) => new Paper(spread, across, down, 20 * samplesOfPixel, 9 * rowsOfPixel, (x, y) => dots.Contains((x / samplesOfPixel, y / rowsOfPixel))).GetCoverage() * 20 * 9;
                    double dot = CountPixels((5, 4));
                    string name = $"{across} x {down}, a spread of {pixels} device pixels";
                    Assert.Greater(dot, 0.5, name);
                    Assert.Less(dot, 0.85 * Math.Pow(1 + 2 * pixels, 2), name);
                    Assert.AreEqual(2 * dot, CountPixels((5, 4), (12, 5)), 0.001, name);
                    Assert.Greater(CountPixels((5, 4), (6, 5)), 2 * dot + 0.02, name);
                }
            }
        }

        // The lines of 1 to 4 device pixels of another printer than the measured one, of 600 samples to an inch (US patent 8,773,718, column 9), have widths
        // of 0.55, 2.4, 3.65 and 4.6 device pixels. The model gives them with a blur of its own: such a printer makes the thinnest line narrower than its
        // samples, and the wider ones wider.
        [Test]
        public void LinesOfAnotherPrinterFollowTheSameLaws()
        {
            double[] measured = { 0.55, 2.4, 3.65, 4.6 };
            for (int pixels = 1; pixels <= measured.Length; ++pixels) {
                Paper paper = new Paper(new ColorantSpread(13, 13, 42), 600, 600, 20, 9, (x, y) => x >= 8 && x < 8 + pixels);
                (double from, double to) = paper.FindRunsAcross(4 * paper.Model.StripsOfRow).Single();
                Assert.AreEqual(measured[pixels - 1], (to - from) * 600 / 25400, 0.2, $"a line of {pixels}");
            }
        }

        // Rows of any ink cover the cells whose exposure is above the threshold, by a calculation in floating point: the ink, as much wider and higher at its
        // edges as the larger spread is larger than the smaller one, is blurred by a Gaussian. Beside that, they cover the parts of the narrow gaps
        // between wide ink by which these close.
        [Test]
        public void RowsCoverWhereTheExposureIsAboveTheThreshold()
        {
            Random random = new Random(52);
            int near = 0, compared = 0;
            for (int round = 0; round < 40; ++round) {
                (int across, int down) = grids[round % grids.Length];
                int pixelsPerInch = Math.Min(across, down), samplesOfPixel = across / pixelsPerInch, rowsOfPixel = down / pixelsPerInch, width = 24 * samplesOfPixel, height = 6 * rowsOfPixel;
                double pixel = 25400.0 / pixelsPerInch, share = random.NextDouble(), blur = (round % 3 == 0) ? UsualBlur : 0.2 + 0.3 * random.NextDouble();
                GapClosing law = (round % 4 == 0) ? default : (round % 4 == 1) ? otherClosing : measuredClosing;
                ColorantSpread spread = new ColorantSpread(random.Next(0, 30), random.Next(0, 30), (round % 3 == 0) ? null : (float)(blur * pixel), law);
                bool[,] ink = new bool[height, width];
                for (int y = 0; y < height; ++y) {
                    for (int x = 0; x < width; ++x)
                        ink[y, x] = (x % samplesOfPixel > 0 && random.Next(4) > 0) ? ink[y, x - 1] : random.NextDouble() < share;
                }

                // Places and distances are in device pixels.
                double smaller = Math.Min(spread.Across, spread.Down) / pixel, widerAcross = spread.Across / pixel - smaller, higherDown = spread.Down / pixel - smaller;
                double threshold = Integrate(-smaller / blur), size = 1.0 / rowsOfPixel, wideInk = Math.Max(1.001, law.WideInk / pixel);
                double Expose(double place, double from, double to) => Integrate((place - from) / blur) - Integrate((place - to) / blur);
                Paper paper = new Paper(spread, across, down, width, height, (x, y) => ink[y, x]);
                double cellSize = 1.0 / samplesOfPixel / paper.Model.CellsOfSample;
                List<(double From, double To)>[] runsOfRows = Enumerable.Range(0, height).Select(FindRuns).ToArray();
                List<(double From, double To, bool IsSure)>[] closedOfRows = Enumerable.Range(0, height).Select(FindClosed).ToArray();
                for (int cell = 0; cell < width * paper.Model.CellsOfSample; ++cell) {
                    double x = (cell + 0.5) * cellSize;
                    double[] exposuresOfRows = Array.ConvertAll(runsOfRows, runs => runs.Sum(run => Expose(x, run.From - widerAcross, run.To + widerAcross)));
                    for (int strip = 0; strip < height * paper.Model.StripsOfRow; ++strip) {
                        double y = (strip + 0.5) / paper.Model.StripsOfRow * size, exposure = 0;
                        for (int border = 0; border <= height; ++border) {
                            double above = (border > 0) ? exposuresOfRows[border - 1] : 0, below = (border < height) ? exposuresOfRows[border] : 0;
                            exposure += below * Expose(y, border * size, (border + 1) * size);
                            exposure += (below > above) ? (below - above) * Expose(y, border * size - higherDown, border * size) : (above - below) * Expose(y, border * size, border * size + higherDown);
                        }
                        List<(double From, double To, bool IsSure)> closed = closedOfRows[strip / paper.Model.StripsOfRow];
                        bool isClosed = closed.Any(part => x > part.From - 2 * cellSize && x < part.To + 2 * cellSize), isSurelyClosed = closed.Any(part => part.IsSure && x > part.From + 2 * cellSize && x < part.To - 2 * cellSize);
                        ++compared;
                        if (isClosed != isSurelyClosed || !isClosed && Math.Abs(exposure - threshold) < 0.04)
                            ++near;
                        else
                            Assert.AreEqual(isClosed || exposure > threshold, paper.IsCovered(strip, cell), $"round {round}, {across} x {down}, {spread}, cell {cell} of the strip {strip}: exposure {exposure:0.000}, threshold {threshold:0.000}");
                    }
                }

                // The runs of the ink of a row. Ink goes on over a gap that the wider ink fills.
                List<(double From, double To)> FindRuns(int row)
                {
                    List<(double From, double To)> runs = new List<(double From, double To)>();
                    for (int x = 0; x < width; ++x) {
                        if (ink[row, x] && runs.Count > 0 && (double)x / samplesOfPixel - runs[^1].To <= 2 * widerAcross)
                            runs[^1] = (runs[^1].From, (x + 1.0) / samplesOfPixel);
                        else if (ink[row, x])
                            runs.Add(((double)x / samplesOfPixel, (x + 1.0) / samplesOfPixel));
                    }
                    return runs;
                }

                // The parts of the narrow gaps of a row that their closing covers, with the spread of the edges. A gap closes the less, the narrower the ink
                // beside it is, and not at all when ink in the row above or below ends the gap. The model closes a gap by whole cells, so it is not sure whether
                // it closes one by less than two.
                List<(double From, double To, bool IsSure)> FindClosed(int row)
                {
                    List<(double From, double To, bool IsSure)> closed = new List<(double From, double To, bool IsSure)>();
                    int startOfInk = -1, end = -1;
                    for (int x = 0; x < width; ++x) {
                        if (!ink[row, x])
                            continue;
                        if (end >= 0 && end < x) {
                            int next = x, endAfter = x;
                            while (endAfter < width && ink[row, endAfter])
                                ++endAfter;
                            double gap = (double)(next - end) / samplesOfPixel, narrower = (double)Math.Min(end - startOfInk, endAfter - next) / samplesOfPixel, spreadAcross = spread.Across / pixel;
                            bool goesOn = new[] { row - 1, row + 1 }.All(beside => beside < 0 || beside >= height || !ink[beside, (end + next - 1) / 2] && !ink[beside, (end + next) / 2]);
                            double closing = (goesOn && gap * pixel < law.WidestGap) ? law.Largest * Math.Pow(1 - gap * pixel / law.WidestGap, 2) / pixel * Math.Clamp((narrower - 1) / (wideInk - 1), 0, 1) : 0;
                            bool isFilled = law != default && goesOn && narrower > 1 && 2 * spreadAcross + closing >= gap;
                            double ofGap = isFilled ? gap : closing / 2 + spreadAcross;
                            if (closing > 0 || isFilled) {
                                bool isSure = closing >= 2 * cellSize;
                                closed.Add(((double)end / samplesOfPixel, (double)end / samplesOfPixel + ofGap, isSure));
                                closed.Add(((double)next / samplesOfPixel - ofGap, (double)next / samplesOfPixel, isSure));
                            }
                            startOfInk = isFilled ? startOfInk : next;
                        }
                        startOfInk = (startOfInk < 0) ? x : startOfInk;
                        end = x + 1;
                    }
                    return closed;
                }
            }
            Assert.Less((double)near / compared, 0.35, "cells near the threshold");
        }

        // What lies farther than the reach of the model does not change a place of the paper.
        [Test]
        public void InkBeyondTheReachChangesNothing()
        {
            Random random = new Random(95);
            for (int round = 0; round < 30; ++round) {
                (int across, int down) = grids[round % grids.Length];
                ColorantSpread spread = new ColorantSpread(random.Next(0, 100), random.Next(0, 100), (round % 2 == 0) ? null : random.Next(0, 40), (round % 3 == 0) ? default : (round % 3 == 1) ? otherClosing : measuredClosing);
                SpreadModel model = new SpreadModel(spread, across, down);
                int width = 2 * model.ReachAcross + 21, height = 2 * model.ReachDown + 5;
                double share = random.NextDouble();
                bool[,] ink = new bool[height, width], other = new bool[height, width];
                for (int y = 0; y < height; ++y) {
                    for (int x = 0; x < width; ++x) {
                        ink[y, x] = random.NextDouble() < share;
                        other[y, x] = (x >= 10 && x < width - 10 && y >= 2 && y < height - 2) ? ink[y, x] : random.NextDouble() < 0.5;
                    }
                }
                Paper paper = new Paper(spread, across, down, width, height, (x, y) => ink[y, x]), otherPaper = new Paper(spread, across, down, width, height, (x, y) => other[y, x]);
                for (int strip = 0; strip < model.StripsOfRow; ++strip) {
                    for (int cell = 0; cell < model.CellsOfSample; ++cell) {
                        int stripOfPaper = height / 2 * model.StripsOfRow + strip, cellOfPaper = width / 2 * model.CellsOfSample + cell;
                        Assert.AreEqual(paper.IsCovered(stripOfPaper, cellOfPaper), otherPaper.IsCovered(stripOfPaper, cellOfPaper), $"round {round}, {across} x {down}, {spread}");
                    }
                }
            }
        }

        [Test]
        public void SpreadIsADistance()
        {
            foreach (ColorantSpread spread in new[] {
                new ColorantSpread(-1, 5), new ColorantSpread(5, -1), new ColorantSpread(float.NaN, 5), new ColorantSpread(5, float.PositiveInfinity), new ColorantSpread(5, 5, -1), new ColorantSpread(5, 5, float.NaN),
                new ColorantSpread(5, 5, null, new GapClosing(-1, 254, 423)), new ColorantSpread(5, 5, null, new GapClosing(54, float.PositiveInfinity, 423)), new ColorantSpread(5, 5, null, new GapClosing(54, 254, float.NaN)),
            })
                Assert.Throws<ArgumentOutOfRangeException>(() => new SpreadModel(spread, 1200, 600), spread.ToString());
        }

        // The integral of a Gaussian from its middle to each thousandth of a standard deviation, by the trapezoidal rule.
        private static readonly double[] integrals = MakeIntegrals();

        private static double[] MakeIntegrals()
        {
            double[] made = new double[8001];
            for (int i = 1; i < made.Length; ++i)
                made[i] = made[i - 1] + (Math.Exp(-(i - 1) * (i - 1) / 2e6) + Math.Exp(-i * i / 2e6)) / 2000 / Math.Sqrt(2 * Math.PI);
            return made;
        }

        // The integral of a Gaussian up to a place in standard deviations.
        private static double Integrate(double z)
        {
            return 0.5 + Math.Sign(z) * integrals[Math.Min(8000, (int)Math.Round(1000 * Math.Abs(z)))];
        }

        // The paper of a colorant under rows of samples.
        private sealed class Paper
        {
            private readonly ulong[][] coveredRows;
            private readonly int cells, strips;

            // isInked: whether the sample at a place across and down is inked.
            public Paper(ColorantSpread spread, int samplesPerInchAcross, int samplesPerInchDown, int width, int height, Func<int, int, bool> isInked)
            {
                Model = new SpreadModel(spread, samplesPerInchAcross, samplesPerInchDown);
                Cell = 25400.0 / samplesPerInchAcross / Model.CellsOfSample;
                Strip = 25400.0 / samplesPerInchDown / Model.StripsOfRow;
                cells = width * Model.CellsOfSample;
                strips = height * Model.StripsOfRow;
                byte[][] bits = Enumerable.Range(0, height).Select(y => {
                    byte[] bitsOfRow = new byte[(width + 7) / 8];
                    for (int x = 0; x < width; ++x) {
                        if (isInked(x, y))
                            bitsOfRow[x / 8] |= (byte)(0x80 >> (x % 8));
                    }
                    return bitsOfRow;
                }).ToArray();
                CoveredPaper paper = new CoveredPaper(Model, width, row => (row >= 0 && row < height) ? bits[row] : null);
                coveredRows = Enumerable.Range(0, height).Select(row => paper.Cover(row)?.ToArray() ?? new ulong[width]).ToArray();
            }

            public SpreadModel Model { get; }

            // The size of a cell and of a strip, in micrometers.
            public double Cell { get; }
            public double Strip { get; }

            public bool IsCovered(int strip, int cell)
            {
                return (coveredRows[strip / Model.StripsOfRow][cell / Model.CellsOfSample] >> (strip % Model.StripsOfRow * Model.CellsOfSample + cell % Model.CellsOfSample) & 1) != 0;
            }

            // The part of the paper that is covered.
            public double GetCoverage()
            {
                return (double)coveredRows.Sum(row => row.Sum(ofSample => BitOperations.PopCount(ofSample))) / cells / strips;
            }

            // The covered runs of a strip and of a column of cells, in micrometers.
            public IEnumerable<(double From, double To)> FindRunsAcross(int strip)
            {
                return FindRuns(cells, cell => IsCovered(strip, cell)).Select(run => (run.From * Cell, run.To * Cell));
            }

            public IEnumerable<(double From, double To)> FindRunsDown(int cell)
            {
                return FindRuns(strips, strip => IsCovered(strip, cell)).Select(run => (run.From * Strip, run.To * Strip));
            }

            private static IEnumerable<(int From, int To)> FindRuns(int count, Func<int, bool> isCovered)
            {
                int start = -1;
                for (int i = 0; i <= count; ++i) {
                    bool isInRun = i < count && isCovered(i);
                    if (isInRun && start < 0) {
                        start = i;
                    }
                    else if (!isInRun && start >= 0) {
                        yield return (start, i);
                        start = -1;
                    }
                }
            }
        }
    }
}
#endif
