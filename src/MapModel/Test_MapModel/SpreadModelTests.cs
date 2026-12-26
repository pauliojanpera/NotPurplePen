#if TEST
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace PurplePen.MapModel.Tests
{
    // Tests of the spread model: the part of the paper that a row of samples covers. DeviceProfileTests compares the model with the measured
    // lines and gaps of a printer.
    [TestFixture]
    public class SpreadModelTests
    {
        // Each edge of the ink moves by the spread, and a wide gap closes by the spread of its two edges.
        [Test]
        public void EdgesMoveByTheSpread()
        {
            foreach (int samplesPerInch in new[] { 600, 1200, 2400 }) {
                double sample = 25400.0 / samplesPerInch;
                int side = samplesPerInch / 60;     // 1/60 in, wider than the gaps that close by more.
                foreach (float spread in new[] { 0F, 5F, 12F, 40F }) {
                    SpreadModel model = new SpreadModel(new ColorantSpread(spread, 7), samplesPerInch, 600);
                    double cell = sample / model.CellsOfSample;
                    foreach (int width in new[] { 1, 2, side }) {
                        string name = $"{samplesPerInch} samples to an inch, spread {spread}, width {width}";
                        List<(int From, int To)> line = FindCovered(model, Ink(3 * side, (side, side + width)));
                        Assert.AreEqual(1, line.Count, name);
                        Assert.AreEqual(side * sample - spread, line[0].From * cell, cell / 2 + 0.001, name);
                        Assert.AreEqual((side + width) * sample + spread, line[0].To * cell, cell / 2 + 0.001, name);
                    }

                    List<(int From, int To)> beside = FindCovered(model, Ink(3 * side, (0, side), (2 * side, 3 * side)));
                    Assert.AreEqual(2, beside.Count);
                    Assert.AreEqual(side * sample + spread, beside[0].To * cell, cell / 2 + 0.001);
                    Assert.AreEqual(2 * side * sample - spread, beside[1].From * cell, cell / 2 + 0.001);
                    Assert.AreEqual((0, 3 * side * model.CellsOfSample), (beside[0].From, beside[1].To), "the ink stays in the row");
                }
            }
        }

        // The narrower a gap is, the more it closes beside the spread of its edges, and from its both sides. The law is that of the distances on the
        // paper, so it does not depend on the resolution.
        [Test]
        public void NarrowGapsCloseMore()
        {
            foreach (int samplesPerInch in new[] { 600, 1200, 2400 }) {
                SpreadModel model = new SpreadModel(new ColorantSpread(8, 8), samplesPerInch, 600);
                double sample = 25400.0 / samplesPerInch, cell = sample / model.CellsOfSample;
                int side = samplesPerInch / 60;
                for (int gap = 1; gap < side; ++gap) {
                    double closing = 54 * Math.Pow(Math.Max(0, 1 - gap * sample / 254), 2), left = gap * sample - 16 - closing;
                    List<(int From, int To)> covered = FindCovered(model, Ink(2 * side + gap, (0, side), (side + gap, 2 * side + gap)));
                    string name = $"{samplesPerInch} samples to an inch, a gap of {gap}";
                    if (left < -2 * cell) {
                        Assert.AreEqual(1, covered.Count, name);
                    }
                    else if (left > 2 * cell) {
                        Assert.AreEqual(2, covered.Count, name);
                        Assert.AreEqual(left, (covered[1].From - covered[0].To) * cell, 2 * cell, name);
                        Assert.AreEqual((side + gap / 2.0) * sample, (covered[0].To + covered[1].From) / 2.0 * cell, cell, name + " stays in its place");
                    }
                }
            }
        }

        // A row of many runs covers between two of them what these two cover alone, wherever they lie in the bytes of the row.
        [Test]
        public void RowCoversWhatItsRunsCover()
        {
            Random random = new Random(95);
            for (int round = 0; round < 400; ++round) {
                int width = random.Next(1, 200), samplesPerInch = new[] { 300, 600, 1200, 4800 }[round % 4];
                SpreadModel model = new SpreadModel(new ColorantSpread(random.Next(0, 60), 0), samplesPerInch, 600);
                double share = random.NextDouble();
                bool[] ink = Enumerable.Range(0, width).Select(x => random.NextDouble() < share).ToArray();

                List<(int From, int To)> runs = new List<(int From, int To)>();
                for (int x = 0; x < width; ++x) {
                    if (ink[x] && x > 0 && ink[x - 1])
                        runs[^1] = (runs[^1].From, x + 1);
                    else if (ink[x])
                        runs.Add((x, x + 1));
                }

                bool[] expected = new bool[width * model.CellsOfSample];
                if (runs.Count > 0) {
                    Expect(0, runs[0].To, runs[0]);
                    Expect(runs[^1].From, width, runs[^1]);
                }
                for (int i = 1; i < runs.Count; ++i)
                    Expect(runs[i - 1].From, runs[i].To, runs[i - 1], runs[i]);

                // Expect in the samples between two places the cells that some of the runs cover alone.
                void Expect(int start, int end, params (int From, int To)[] ofRuns)
                {
                    foreach ((int from, int to) in FindCovered(model, Ink(width, ofRuns))) {
                        for (int cell = Math.Max(from, start * model.CellsOfSample); cell < Math.Min(to, end * model.CellsOfSample); ++cell)
                            expected[cell] = true;
                    }
                }

                bool[] covered = new bool[expected.Length];
                foreach ((int from, int to) in FindCovered(model, ink))
                    Array.Fill(covered, true, from, to - from);
                CollectionAssert.AreEqual(expected, covered, "round " + round);
            }
        }

        // The spread down the page is a part of the height of a row.
        [Test]
        public void SpreadDownIsAPartOfTheHeightOfARow()
        {
            Assert.AreEqual(0.283, new SpreadModel(new ColorantSpread(0, 12), 1200, 600).SpreadDown, 0.001);
            Assert.AreEqual(1.134, new SpreadModel(new ColorantSpread(0, 12), 1200, 2400).SpreadDown, 0.001);
        }

        [Test]
        public void SpreadIsADistance()
        {
            foreach (ColorantSpread spread in new[] { new ColorantSpread(-1, 5), new ColorantSpread(5, -1), new ColorantSpread(float.NaN, 5), new ColorantSpread(5, float.PositiveInfinity) })
                Assert.Throws<ArgumentOutOfRangeException>(() => new SpreadModel(spread, 1200, 600), spread.ToString());
        }

        // Make a row of samples with runs of ink, each from its first sample to the one after its last.
        private static bool[] Ink(int width, params (int From, int To)[] runs)
        {
            bool[] ink = new bool[width];
            foreach ((int from, int to) in runs)
                Array.Fill(ink, true, from, to - from);
            return ink;
        }

        // Find the runs of the cells that a row covers.
        private static List<(int From, int To)> FindCovered(SpreadModel model, bool[] ink)
        {
            byte[] bits = new byte[(ink.Length + 7) / 8];
            for (int x = 0; x < ink.Length; ++x) {
                if (ink[x])
                    bits[x / 8] |= (byte)(0x80 >> (x % 8));
            }
            int count = ink.Length * model.CellsOfSample;
            ulong[] cells = new ulong[(count + 63) / 64];
            Assert.AreEqual(ink.Contains(true), model.CoverRow(bits, ink.Length, cells));

            List<(int From, int To)> covered = new List<(int From, int To)>();
            for (int i = 0; i < 64 * cells.Length; ++i) {
                if ((cells[i / 64] >> (i % 64) & 1) == 0)
                    continue;
                Assert.Less(i, count, "the cells of the samples");
                if (covered.Count > 0 && covered[^1].To == i)
                    covered[^1] = (covered[^1].From, i + 1);
                else
                    covered.Add((i, i + 1));
            }
            return covered;
        }
    }
}
#endif
