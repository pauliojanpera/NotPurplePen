#if TEST
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using NUnit.Framework;

namespace PurplePen.MapModel.Tests
{
    // Tests of the model-based error diffusion of a colorant. The spread model calculates the paper from its dots.
    [TestFixture]
    public class ColorantDiffusionTests
    {
        // The spread of the colorants of a measured laser printer.
        private static readonly Dictionary<char, ColorantSpread> spreads = new Dictionary<char, ColorantSpread> {
            { 'C', new ColorantSpread(10, 12) }, { 'M', new ColorantSpread(11, 14) }, { 'Y', new ColorantSpread(3, 7) }, { 'K', new ColorantSpread(6, 10) },
        };

        // A flat tone covers the part of the paper that it asks for, from the lightest tone to the full one, in each square millimeter, also where
        // the blocks of the page meet. Each dot is at least as wide as a device pixel, and a full tone is solid.
        [Test]
        public void FlatToneCoversWhatItAsks([Values(600, 1200, 2400)] int samplesPerInch, [Values('C', 'M', 'Y', 'K')] char colorant)
        {
            double[] tones = { 0.01, 0.03, 0.1, 0.2, 0.28, 0.43, 0.5, 0.6, 0.71, 0.85, 0.95, 0.99, 1 };
            string[] faults = new string[tones.Length];
            Parallel.For(0, tones.Length, i => {
                Page page = new Page(spreads[colorant], samplesPerInch, new Size(samplesPerInch / 2, 256), new Size(samplesPerInch / 4, 128));
                page.Reduce((x, y) => tones[i]);

                int millimeter = (int)Math.Round(samplesPerInch / 25.4), border = millimeter / 2;
                double covered = page.GetCoverage(new Rectangle(border, 12, page.Size.Width - 2 * border, page.Size.Height - 24));
                if (Math.Abs(covered - tones[i]) > 0.004)
                    faults[i] = $"{tones[i]}: {covered:0.0000}";
                for (int y = 12; y + 24 <= page.Size.Height - 12; y += 24) {
                    for (int x = border; x + millimeter <= page.Size.Width - border; x += millimeter) {
                        double square = page.GetCoverage(new Rectangle(x, y, millimeter, 24));
                        if (Math.Abs(square - tones[i]) > 0.03)
                            faults[i] += $" ({x}, {y}): {square:0.000}";
                    }
                }

                // Each run of dots, but those that the borders of the page cut.
                int narrowest = Enumerable.Range(0, page.Size.Height).SelectMany(y => page.FindRuns(y)).Where(run => run.Start > 0 && run.End < page.Size.Width).Select(run => run.End - run.Start).DefaultIfEmpty(int.MaxValue).Min();
                if (narrowest < samplesPerInch / 600)
                    faults[i] += $" a dot of {narrowest} samples";
                if (tones[i] == 1 && page.Dots.Any(dot => dot == 0))
                    faults[i] += " blank samples in the full tone";
            });
            Assert.IsEmpty(string.Join("; ", faults.Where(fault => fault != null)));
        }

        // A device with as many samples down the page as across makes the tones too, though the ink of a row can cover the row below it whole.
        [Test]
        public void FlatToneOfAFineGridCoversWhatItAsks([Values('M', 'K')] char colorant)
        {
            foreach (double tone in new[] { 0.05, 0.28, 0.71, 0.95, 1 }) {
                Page page = new Page(spreads[colorant], 1200, new Size(600, 384), new Size(300, 192), 1200);
                page.Reduce((x, y) => tone);
                Assert.AreEqual(tone, page.GetCoverage(new Rectangle(20, 20, 560, 344)), 0.004, tone.ToString());
                Assert.IsTrue(tone < 1 || page.Dots.All(dot => dot != 0), "the full tone is solid");
            }
        }

        // A brown contour of 0.14 mm, with 56 % of magenta, all the yellow and 18 % of black, asks 71 %, 100 % and 28 % of the paper. In each
        // direction it has as much of each colorant as its samples ask for, all along it, without gaps that the eye can see, and in its middle.
        // It crosses borders of blocks.
        [TestCase('M', 0.71)]
        [TestCase('Y', 1)]
        [TestCase('K', 0.28)]
        public void ContourHasItsColorantInItsMiddle(char colorant, double tone)
        {
            const double width = 140, bin = 42.33, across = 25400.0 / 1200, down = 25400.0 / 600;
            Size size = new Size(600, 300);
            double[] directions = { 0, 10, 18.4, 30, 45, 60, 71.6, 80, 90, 120, 160 };
            string[] faults = new string[directions.Length];
            Parallel.For(0, directions.Length, i => {
                double cosine = Math.Cos(directions[i] * Math.PI / 180), sine = Math.Sin(directions[i] * Math.PI / 180);
                List<double> offsets = new List<double>();
                for (int place = 0; place < 4; ++place) {
                    // The line goes through the page near its middle, and its places differ by parts of a sample.
                    double middleX = size.Width * across / 2 + 13 * place, middleY = size.Height * down / 2 + 31 * place;
                    double FindOffset(double x, double y) => (middleX - x) * sine + (y - middleY) * cosine;
                    double askedOfPage = 0;
                    Page page = new Page(spreads[colorant], 1200, size, new Size(size.Width / 3, 128));
                    page.Reduce((x, y) => {
                        if (Math.Abs(FindOffset((x + 0.5) * across, (y + 0.5) * down)) > width)
                            return 0;
                        int inside = 0;
                        for (int subsample = 0; subsample < 8; ++subsample)
                            inside += (Math.Abs(FindOffset((x + 0.25 + subsample % 2 / 2.0) * across, (y + 0.125 + subsample / 2 / 4.0) * down)) <= width / 2) ? 1 : 0;
                        askedOfPage += tone * inside / 8;
                        return tone * inside / 8;
                    });

                    // The covered paper in parts of the line.
                    double ink = page.GetCoverage(new Rectangle(new Point(), size)) * size.Width * size.Height / askedOfPage;
                    double cell = across / page.Model.CellsOfSample, offset = 0;
                    double[] parts = new double[(int)(9000 / bin)];
                    page.ForEachCoveredCell((cellOfRow, y, part) => {
                        double x = (cellOfRow + 0.5) * cell, z = (y + 0.5) * down;
                        int at = (int)Math.Floor(((x - middleX) * cosine + (z - middleY) * sine) / bin + parts.Length / 2.0);
                        if (at >= 0 && at < parts.Length) {
                            parts[at] += part * cell * down;
                            offset += part * cell * down * FindOffset(x, z);
                        }
                    });
                    offsets.Add(offset / parts.Sum());

                    double[] millimeters = parts.Chunk(24).Where(chunk => chunk.Length == 24).Select(chunk => chunk.Average() / parts.Average()).ToArray();
                    int gap = 0, longestGap = 0;
                    foreach (double part in parts) {
                        gap = (part < 0.1 * parts.Average()) ? gap + 1 : 0;
                        longestGap = Math.Max(longestGap, gap);
                    }
                    if (Math.Abs(ink - 1) > 0.05 || millimeters.Any(inkOfPart => Math.Abs(inkOfPart - 1) > 0.25) || longestGap * bin > 200)
                        faults[i] += $" place {place}: ink {ink:0.00}, in each millimeter {string.Join(" ", millimeters.Select(inkOfPart => inkOfPart.ToString("0.00")))}, a gap of {longestGap * bin:0} micrometers";
                }
                if (Math.Abs(offsets.Average()) > 12)
                    faults[i] += $" {offsets.Average():0.0} micrometers from the middle";
            });
            Assert.IsEmpty(string.Join("; ", faults.Select((fault, i) => (fault != null) ? $"{directions[i]} degrees:{fault}" : null).Where(fault => fault != null)));
        }

        // Where blocks meet in a flat tone, the paper has the tone: neither a light nor a dark line shows their border, however thin.
        [Test]
        public void BlocksMeetInAFlatTone([Values('M', 'K')] char colorant)
        {
            foreach (double tone in new[] { 0.1, 0.28, 0.43, 0.6, 0.71, 0.85, 0.95, 1 }) {
                Size block = new Size(256, 128);
                Page page = new Page(spreads[colorant], 1200, new Size(4 * block.Width, 12 * block.Height), block);
                page.Reduce((x, y) => tone);
                double GetCoverageOfColumns(int fromBorder, int columns) => Enumerable.Range(1, 3).Average(i => page.GetCoverage(new Rectangle(i * block.Width + fromBorder, 16, columns, page.Size.Height - 32)));
                double GetCoverageOfRows(int fromBorder, int rows) => Enumerable.Range(1, 11).Average(i => page.GetCoverage(new Rectangle(16, i * block.Height + fromBorder, page.Size.Width - 32, rows)));
                Assert.AreEqual(tone, GetCoverageOfColumns(-8, 16), 0.025, $"{tone}: the columns beside the borders");
                Assert.AreEqual(tone, GetCoverageOfRows(-4, 8), 0.025, $"{tone}: the rows beside the borders");
                for (int column = -24; column < 24; column += 2)
                    Assert.AreEqual(tone, GetCoverageOfColumns(column, 2), 0.1, $"{tone}: the columns from {column}");
                for (int row = -6; row < 6; ++row)
                    Assert.AreEqual(tone, GetCoverageOfRows(row, 1), 0.1, $"{tone}: the row {row}");
            }
        }

        // An area of the full tone is solid where blocks meet in it, and gaps near its edges make up for the ink that goes over them.
        [Test]
        public void FullToneIsSolidFarFromItsEdges([Values('C', 'M', 'Y', 'K')] char colorant)
        {
            Page page = new Page(spreads[colorant], 1200, new Size(640, 384), new Size(256, 128));
            Rectangle area = new Rectangle(30, 20, 580, 344);
            page.Reduce((x, y) => area.Contains(x, y) ? 1 : 0);
            for (int y = area.Top + 8; y < area.Bottom - 8; ++y) {
                for (int x = area.Left + 8; x < area.Right - 8; ++x)
                    Assert.AreNotEqual(0, page.Dots[y * page.Size.Width + x], $"({x}, {y})");
            }
            Assert.AreEqual(1, page.GetCoverage(new Rectangle(new Point(), page.Size)) * page.Size.Width * page.Size.Height / area.Width / area.Height, 0.003);
        }

        // The dots of another method stay as they are, and beside them the diffusion covers as much more of the paper as its samples ask for.
        [Test]
        public void DotsOfAnotherMethodAreCountedIn()
        {
            Size size = new Size(512, 128);
            Page page = new Page(spreads['M'], 1200, size, size);
            bool IsOfOther(int x) => x % 32 < 8;
            for (int i = 0; i < page.Dots.Length; ++i)
                page.Dots[i] = (byte)(IsOfOther(i % size.Width) && i / size.Width % 4 < 2 ? 1 : 0);
            byte[] ofOther = (byte[])page.Dots.Clone();
            page.CoverPaper();
            double coveredByOther = page.GetCoverage(new Rectangle(new Point(), size));

            page.Reduce((x, y) => IsOfOther(x) ? 0 : 0.4);
            for (int i = 0; i < page.Dots.Length; ++i)
                Assert.IsTrue(!IsOfOther(i % size.Width) || page.Dots[i] == ofOther[i]);
            Assert.AreEqual(0.4 * 24 / 32, page.GetCoverage(new Rectangle(new Point(), size)) - coveredByOther, 0.01);
        }

        // A page of a device, which the diffusion reduces in blocks.
        private sealed class Page
        {
            private readonly Size block;
            private readonly ColorantDiffusion diffusion;
            private ulong[][] cellsOfRows;  // Those that the ink of each row covers, after the reduction.

            public Page(ColorantSpread spread, int samplesPerInchAcross, Size size, Size block, int samplesPerInchDown = 600)
            {
                this.block = block;
                Size = size;
                Model = new SpreadModel(spread, samplesPerInchAcross, samplesPerInchDown);
                diffusion = new ColorantDiffusion(Model, samplesPerInchAcross / Math.Min(samplesPerInchAcross, samplesPerInchDown), Enumerable.Range(0, 256).Select(share => share / 255.0).ToArray(), 0.25);
                Dots = new byte[size.Width * size.Height];
            }

            public Size Size { get; }
            public SpreadModel Model { get; }
            public byte[] Dots { get; }

            // Reduce the page. asked: gives the part of a sample that is to be covered.
            public void Reduce(Func<int, int, double> asked)
            {
                foreach (Rectangle touched in new BlocksOfPage(block).FindTouched(new Rectangle(new Point(), Size))) {
                    Rectangle pixels = Rectangle.Intersect(touched, new Rectangle(new Point(), Size));
                    int[] targets = new int[pixels.Width * pixels.Height];
                    byte[] dots = new byte[targets.Length];
                    for (int i = 0; i < targets.Length; ++i) {
                        int x = pixels.Left + i % pixels.Width, y = pixels.Top + i / pixels.Width;
                        targets[i] = (int)Math.Round(asked(x, y) * diffusion.FullTarget);
                        dots[i] = Dots[y * Size.Width + x];
                    }
                    diffusion.Reduce(targets, pixels.Size, pixels.Location, dots);
                    for (int row = 0; row < pixels.Height; ++row)
                        Array.Copy(dots, row * pixels.Width, Dots, (pixels.Top + row) * Size.Width + pixels.Left, pixels.Width);
                }
                CoverPaper();
            }

            // Calculate the paper from the dots.
            public void CoverPaper()
            {
                cellsOfRows = new ulong[Size.Height][];
                for (int y = 0; y < Size.Height; ++y) {
                    byte[] bits = new byte[(Size.Width + 7) / 8];
                    foreach ((int start, int end) in FindRuns(y)) {
                        for (int x = start; x < end; ++x)
                            bits[x / 8] |= (byte)(0x80 >> (x % 8));
                    }
                    cellsOfRows[y] = new ulong[(Size.Width * Model.CellsOfSample + 63) / 64];
                    Model.CoverRow(bits, Size.Width, cellsOfRows[y]);
                }
            }

            // Find what of a word of the cells of a row the ink covers: the cells that the ink of the row covers whole, and those that the ink of
            // the row above or of the row below covers in part, or both of them. The spread down the page is less than the height of a row.
            private (ulong Whole, ulong FromOneSide, ulong FromBothSides) FindCovered(int y, int word)
            {
                ulong whole = cellsOfRows[y][word], above = (y > 0) ? cellsOfRows[y - 1][word] & ~whole : 0, below = (y < Size.Height - 1) ? cellsOfRows[y + 1][word] & ~whole : 0;
                return (whole, above ^ below, above & below);
            }

            // The part of the paper that is covered in a rectangle of samples.
            public double GetCoverage(Rectangle samples)
            {
                int from = samples.Left * Model.CellsOfSample, to = samples.Right * Model.CellsOfSample;
                double covered = 0;
                for (int y = samples.Top; y < samples.Bottom; ++y) {
                    for (int word = from / 64; word * 64 < to; ++word) {
                        ulong inside = (from > word * 64 ? ulong.MaxValue << (from % 64) : ulong.MaxValue) & (to < word * 64 + 64 ? ulong.MaxValue >> (64 - to % 64) : ulong.MaxValue);
                        (ulong whole, ulong fromOneSide, ulong fromBothSides) = FindCovered(y, word);
                        covered += BitOperations.PopCount(whole & inside) + BitOperations.PopCount(fromOneSide & inside) * Model.SpreadDown
                                   + BitOperations.PopCount(fromBothSides & inside) * Math.Min(1, 2 * Model.SpreadDown);
                    }
                }
                return covered / (to - from) / samples.Height;
            }

            // Call an action for each cell that is covered, with the cell, the row and the covered part.
            public void ForEachCoveredCell(Action<int, int, double> action)
            {
                for (int y = 0; y < Size.Height; ++y) {
                    for (int word = 0; word < cellsOfRows[y].Length; ++word) {
                        (ulong whole, ulong fromOneSide, ulong fromBothSides) = FindCovered(y, word);
                        for (ulong cells = whole | fromOneSide | fromBothSides; cells != 0; cells &= cells - 1) {
                            int bit = BitOperations.TrailingZeroCount(cells);
                            action(64 * word + bit, y, (whole >> bit & 1) != 0 ? 1 : (fromOneSide >> bit & 1) != 0 ? Model.SpreadDown : Math.Min(1, 2 * Model.SpreadDown));
                        }
                    }
                }
            }

            // The runs of inked samples of a row: the first sample and the one after the last.
            public IEnumerable<(int Start, int End)> FindRuns(int y)
            {
                int start = -1;
                for (int x = 0; x <= Size.Width; ++x) {
                    bool isInked = x < Size.Width && Dots[y * Size.Width + x] != 0;
                    if (isInked && start < 0) {
                        start = x;
                    }
                    else if (!isInked && start >= 0) {
                        yield return (start, x);
                        start = -1;
                    }
                }
            }
        }
    }
}
#endif
