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
        // A colorant of a printer, with its spread and its grid.
        public sealed record Printer(string Name, ColorantSpread Spread, int SamplesPerInchAcross, int SamplesPerInchDown)
        {
            // The samples of a device pixel, across and down.
            public Size Pixel => new Size(Math.Max(1, SamplesPerInchAcross / SamplesPerInchDown), Math.Max(1, SamplesPerInchDown / SamplesPerInchAcross));

            public override string ToString() => Name;
        }

        // Printers that have little in common: a measured one by its colorants, whose narrow gaps close more than the others, the usual one with
        // several grids, and one that is sharp, one that blurs more, an old one of 300 samples to an inch, and one whose colorant spreads down the page only.
        private static readonly GapClosing closing = new GapClosing(54, 254, 423);
        private static readonly Printer[] printers = {
            new Printer("measured C", new ColorantSpread(10, 12, 17, closing), 1200, 600), new Printer("measured M", new ColorantSpread(11, 14, 17, closing), 1200, 600),
            new Printer("measured Y", new ColorantSpread(3, 7, 17, closing), 1200, 600), new Printer("measured K", new ColorantSpread(6, 10, 17, closing), 1200, 600),
            new Printer("usual 600 x 600", new ColorantSpread(10, 10), 600, 600), new Printer("usual 2400 x 600", new ColorantSpread(10, 10), 2400, 600),
            new Printer("usual 1200 x 1200", new ColorantSpread(10, 10), 1200, 1200), new Printer("usual 600 x 1200", new ColorantSpread(10, 10), 600, 1200),
            new Printer("sharp", new ColorantSpread(0, 0, 4), 600, 600), new Printer("blurred", new ColorantSpread(8, 8, 20), 600, 600),
            new Printer("old", new ColorantSpread(28, 28), 300, 300), new Printer("down the page only", new ColorantSpread(0, 30), 1200, 600),
        };

        private static Printer FindPrinter(string name)
        {
            return printers.Single(printer => printer.Name == name);
        }

        // A flat tone covers the part of the paper that it asks for, from the lightest tone to the full one, in each square of 24 device pixels, also
        // where the blocks of the page meet. In the dark tones it covers up to a hundredth more, as the ink beside a narrow gap closes it more when it
        // grows. Each dot is at least as wide as a device pixel, and a full tone is solid.
        [Test]
        public void FlatToneCoversWhatItAsks([ValueSource(nameof(printers))] Printer printer)
        {
            double[] tones = { 0.01, 0.03, 0.1, 0.2, 0.28, 0.43, 0.5, 0.6, 0.71, 0.85, 0.95, 0.99, 1 };
            string[] faults = new string[tones.Length];
            Parallel.For(0, tones.Length, i => {
                (int pixel, int rows) = (printer.Pixel.Width, printer.Pixel.Height);
                Page page = new Page(printer, new Size(300 * pixel, 256 * rows), new Size(150 * pixel, 128 * rows));
                page.Reduce((x, y) => tones[i]);

                double covered = page.GetCoverage(Rectangle.Inflate(new Rectangle(new Point(), page.Size), -12 * pixel, -12 * rows));
                if (Math.Abs(covered - tones[i]) > ((tones[i] < 0.6) ? 0.003 : 0.015))
                    faults[i] = $"{tones[i]}: {covered:0.0000}";
                for (int y = 12 * rows; y + 24 * rows <= page.Size.Height - 12 * rows; y += 24 * rows) {
                    for (int x = 12 * pixel; x + 24 * pixel <= page.Size.Width - 12 * pixel; x += 24 * pixel) {
                        double square = page.GetCoverage(new Rectangle(x, y, 24 * pixel, 24 * rows));
                        if (Math.Abs(square - tones[i]) > 0.03)
                            faults[i] += $" ({x}, {y}): {square:0.000}";
                    }
                }

                // Each run of dots, but those that the borders of the page cut.
                int narrowest = Enumerable.Range(0, page.Size.Height).SelectMany(y => page.FindRuns(y)).Where(run => run.Start > 0 && run.End < page.Size.Width).Select(run => run.End - run.Start).DefaultIfEmpty(int.MaxValue).Min();
                if (narrowest < pixel)
                    faults[i] += $" a dot of {narrowest} samples";
                if (tones[i] == 1 && page.Dots.Any(dot => dot == 0))
                    faults[i] += " blank samples in the full tone";
            });
            Assert.IsEmpty(string.Join("; ", faults.Where(fault => fault != null)));
        }

        // On a printer that blurs so much that a dot of a device pixel does not print alone, a flat tone covers what it asks for too, with wider dots. The
        // printers are one of 600 samples to an inch that prints a line of one of them about half as wide, and a finer one with the spot of that grid.
        [TestCase(13, 42, 600)]
        [TestCase(8, 17, 1200)]
        public void FlatToneIsRightWhereASingleDotDoesNotPrint(float edge, float blur, int samplesPerInch)
        {
            Printer printer = new Printer("", new ColorantSpread(edge, edge, blur), samplesPerInch, samplesPerInch);
            Size size = new Size(200, 192);
            Page single = new Page(printer, size, size);
            single.Dots[size.Width * size.Height / 2 + size.Width / 2] = 1;
            single.CoverPaper();
            Assert.Less(single.GetCoverage(new Rectangle(new Point(), size)) * single.Dots.Length, 0.5, "the single dot, in samples");

            Parallel.ForEach(new[] { 0.1, 0.28, 0.5, 0.9 }, tone => {
                Page page = new Page(printer, size, new Size(100, 96));
                page.Reduce((x, y) => tone);
                Assert.AreEqual(tone, page.GetCoverage(Rectangle.Inflate(new Rectangle(new Point(), size), -12, -12)), 0.03, tone.ToString());
            });
        }

        // A brown contour of 0.14 mm, with 56 % of magenta, all the yellow and 18 % of black, asks 71 %, 100 % and 28 % of the paper. In each
        // direction it has as much of each colorant as its samples ask for, all along it, without gaps that the eye can see, and in its middle. The
        // full tone spreads over its edges. The contour crosses borders of blocks.
        [TestCase("measured M", 0.71)]
        [TestCase("measured Y", 1)]
        [TestCase("measured K", 0.28)]
        [TestCase("usual 600 x 600", 0.71)]
        [TestCase("usual 600 x 600", 0.28)]
        [TestCase("usual 1200 x 1200", 0.28)]
        [TestCase("sharp", 0.71)]
        [TestCase("blurred", 0.71)]
        public void ContourHasItsColorantInItsMiddle(string nameOfPrinter, double tone)
        {
            Printer printer = FindPrinter(nameOfPrinter);
            const double width = 140, bin = 42.33;
            double across = 25400.0 / printer.SamplesPerInchAcross, down = 25400.0 / printer.SamplesPerInchDown;
            Size size = new Size(printer.SamplesPerInchAcross / 2, printer.SamplesPerInchDown / 2);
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
                    Page page = new Page(printer, size, new Size(size.Width / 3, 128));
                    page.Reduce((x, y) => {
                        if (Math.Abs(FindOffset((x + 0.5) * across, (y + 0.5) * down)) > width)
                            return 0;
                        int inside = 0;
                        for (int subsample = 0; subsample < 8; ++subsample)
                            inside += (Math.Abs(FindOffset((x + 0.25 + subsample % 2 / 2.0) * across, (y + 0.125 + subsample / 2 / 4.0) * down)) <= width / 2) ? 1 : 0;
                        askedOfPage += tone * inside / 8;
                        return tone * inside / 8;
                    });

                    // The covered cells in parts of the line.
                    double ink = page.GetCoverage(new Rectangle(new Point(), size)) * size.Width * size.Height / askedOfPage, offset = 0;
                    double[] parts = new double[(int)(9000 / bin)];
                    foreach ((int cell, int strip) in page.FindCoveredCells()) {
                        double x = (cell + 0.5) * across / page.Model.CellsOfSample, y = (strip + 0.5) * down / page.Model.StripsOfRow;
                        int at = (int)Math.Floor(((x - middleX) * cosine + (y - middleY) * sine) / bin + parts.Length / 2.0);
                        if (at >= 0 && at < parts.Length) {
                            ++parts[at];
                            offset += FindOffset(x, y);
                        }
                    }
                    offsets.Add(offset / parts.Sum());

                    double[] millimeters = parts.Chunk(24).Where(chunk => chunk.Length == 24).Select(chunk => chunk.Average() / parts.Average()).ToArray();
                    int gap = 0, longestGap = 0;
                    foreach (double part in parts) {
                        gap = (part < 0.1 * parts.Average()) ? gap + 1 : 0;
                        longestGap = Math.Max(longestGap, gap);
                    }
                    double mostInk = (tone < 1) ? 1.05 : 1.05 + 2 * printer.Spread.Down / width;
                    if (ink < 0.95 || ink > mostInk || millimeters.Any(inkOfPart => Math.Abs(inkOfPart - 1) > 0.25) || longestGap * bin > 200)
                        faults[i] += $" place {place}: ink {ink:0.00}, in each millimeter {string.Join(" ", millimeters.Select(inkOfPart => inkOfPart.ToString("0.00")))}, a gap of {longestGap * bin:0} micrometers";
                }
                if (Math.Abs(offsets.Average()) > 12)
                    faults[i] += $" {offsets.Average():0.0} micrometers from the middle";
            });
            Assert.IsEmpty(string.Join("; ", faults.Select((fault, i) => (fault != null) ? $"{directions[i]} degrees:{fault}" : null).Where(fault => fault != null)));
        }

        // Where blocks meet in a flat tone, the paper has the tone: neither a light nor a dark line shows their border to an eye that blurs a page by
        // 0.1 mm.
        [Test]
        public void BlocksMeetInAFlatTone([Values("measured M", "measured K", "usual 1200 x 1200")] string nameOfPrinter)
        {
            Printer printer = FindPrinter(nameOfPrinter);
            foreach (double tone in new[] { 0.1, 0.28, 0.43, 0.6, 0.71, 0.85, 0.95, 1 }) {
                Size block = new Size(256, 128);
                Page page = new Page(printer, new Size(4 * block.Width, 12 * block.Height), block);
                page.Reduce((x, y) => tone);
                double GetCoverageOfColumn(int fromBorder) => Enumerable.Range(1, 3).Average(i => page.GetCoverage(new Rectangle(i * block.Width + fromBorder, 16, 1, page.Size.Height - 32)));
                double GetCoverageOfRow(int fromBorder) => Enumerable.Range(1, 11).Average(i => page.GetCoverage(new Rectangle(16, i * block.Height + fromBorder, page.Size.Width - 32, 1)));
                AssertShowsNoLine(Enumerable.Range(-32, 64).Select(GetCoverageOfColumn).ToArray(), printer.SamplesPerInchAcross, "the columns");
                AssertShowsNoLine(Enumerable.Range(-16, 32).Select(GetCoverageOfRow).ToArray(), printer.SamplesPerInchDown, "the rows");
                Assert.AreEqual(tone, Enumerable.Range(-6, 12).Average(GetCoverageOfColumn), 0.01, $"{tone}: the seam");

                void AssertShowsNoLine(double[] coverages, int samplesPerInch, string name)
                {
                    double blur = 0.1 / 25.4 * samplesPerInch;
                    for (int middle = coverages.Length / 4; middle < coverages.Length * 3 / 4; ++middle) {
                        double[] weights = coverages.Select((coverage, i) => Math.Exp(-Math.Pow((i - middle) / blur, 2) / 2)).ToArray();
                        Assert.AreEqual(tone, coverages.Zip(weights, (coverage, weight) => coverage * weight).Sum() / weights.Sum(), 0.025, $"{tone}: {name} near {middle - coverages.Length / 2} from the borders");
                    }
                }
            }
        }

        // The last blocks of a page can be as narrow and as low as a sample. The tone of the page is right with them.
        [Test]
        public void LastBlocksOfAPageCanBeNarrow([ValueSource(nameof(printers))] Printer printer)
        {
            for (int rest = 1; rest < 40; rest += (rest < 12) ? 1 : 9) {
                Page page = new Page(printer, new Size(256 + rest, 128 + rest), new Size(256, 128));
                page.Reduce((x, y) => 0.5);
                Assert.AreEqual(0.5, page.GetCoverage(new Rectangle(new Point(), page.Size)), 0.02, $"{rest} samples in the last blocks");
            }
        }

        // The dots of a flat tone do not settle into columns, whatever the printer.
        [Test]
        public void DotsDoNotSettleIntoColumns([ValueSource(nameof(printers))] Printer printer)
        {
            foreach (double tone in new[] { 0.5, 0.6, 0.71, 0.8, 0.9 }) {
                Page page = new Page(printer, new Size(300 * printer.Pixel.Width, 300), new Size(600 * printer.Pixel.Width, 600));
                page.Reduce((x, y) => tone);
                double[] columns = Enumerable.Range(20, page.Size.Width - 40).Select(x => page.GetCoverage(new Rectangle(x, 20, 1, 260))).ToArray();
                double mean = columns.Average();
                Assert.Less(Math.Sqrt(columns.Average(column => (column - mean) * (column - mean))), 0.15, tone.ToString());
            }
        }

        // The full tone is solid up to its edges, also where blocks meet in it, and the colorant spreads over its edges.
        [Test]
        public void FullToneIsSolid([ValueSource(nameof(printers))] Printer printer)
        {
            Page page = new Page(printer, new Size(640, 384), new Size(256, 128));
            Rectangle area = new Rectangle(30, 40, 580, 320);
            page.Reduce((x, y) => area.Contains(x, y) ? 1 : 0);
            for (int i = 0; i < page.Dots.Length; ++i)
                Assert.AreEqual(area.Contains(i % page.Size.Width, i / page.Size.Width) ? 1 : 0, page.Dots[i], $"({i % page.Size.Width}, {i / page.Size.Width})");
            double over = page.GetCoverage(new Rectangle(new Point(), page.Size)) * page.Size.Width * page.Size.Height / area.Width / area.Height - 1;
            Assert.AreEqual(2 * printer.Spread.Across * printer.SamplesPerInchAcross / 25400 / area.Width + 2 * printer.Spread.Down * printer.SamplesPerInchDown / 25400 / area.Height, over, 0.001);
        }

        // The dots of another method stay as they are, and beside them the diffusion covers as much more of the paper as its samples ask for.
        [Test]
        public void DotsOfAnotherMethodAreCountedIn()
        {
            Size size = new Size(512, 128);
            Page page = new Page(FindPrinter("measured M"), size, size);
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
            private ulong[][] covered;      // For each row the covered cells of its samples, after the reduction.

            public Page(Printer printer, Size size, Size block)
            {
                this.block = block;
                Size = size;
                Model = new SpreadModel(printer.Spread, printer.SamplesPerInchAcross, printer.SamplesPerInchDown);
                diffusion = new ColorantDiffusion(Model, Enumerable.Range(0, 256).Select(share => share / 255.0).ToArray(), 0.25);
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
                byte[][] bits = Enumerable.Range(0, Size.Height).Select(y => {
                    byte[] bitsOfRow = new byte[(Size.Width + 7) / 8];
                    foreach ((int start, int end) in FindRuns(y)) {
                        for (int x = start; x < end; ++x)
                            bitsOfRow[x / 8] |= (byte)(0x80 >> (x % 8));
                    }
                    return bitsOfRow;
                }).ToArray();
                CoveredPaper paper = new CoveredPaper(Model, Size.Width, row => (row >= 0 && row < Size.Height) ? bits[row] : null);
                covered = Enumerable.Range(0, Size.Height).Select(row => paper.Cover(row)?.ToArray() ?? new ulong[Size.Width]).ToArray();
            }

            // The part of the paper that is covered in a rectangle of samples.
            public double GetCoverage(Rectangle samples)
            {
                long cells = 0;
                for (int y = samples.Top; y < samples.Bottom; ++y) {
                    foreach (ulong ofSample in covered[y].AsSpan(samples.Left, samples.Width))
                        cells += BitOperations.PopCount(ofSample);
                }
                return (double)cells / (Model.CellsOfSample * Model.StripsOfRow) / samples.Width / samples.Height;
            }

            // The covered cells, each with its place across, in cells, and down, in strips.
            public IEnumerable<(int Cell, int Strip)> FindCoveredCells()
            {
                for (int y = 0; y < covered.Length; ++y) {
                    for (int x = 0; x < covered[y].Length; ++x) {
                        for (ulong cells = covered[y][x]; cells != 0; cells &= cells - 1) {
                            (int strip, int cell) = Math.DivRem(BitOperations.TrailingZeroCount(cells), Model.CellsOfSample);
                            yield return (x * Model.CellsOfSample + cell, y * Model.StripsOfRow + strip);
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
