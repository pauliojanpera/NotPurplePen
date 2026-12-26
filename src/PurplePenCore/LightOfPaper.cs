using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;

using PurplePen.MapModel;
using PurplePen.Graphics2D;

namespace PurplePen
{
    // The light of the paper on which a device has printed the bits that it got: each process colorant covers the cells of the paper that its
    // spread model calculates from the bits (CoveredPaper), and a cell has the color of the colorants that cover it at full tone.
    //
    // A pixel of the view covers whole cells in whole strips of the paper. The light that they take is a sum over the overlaps of the colorants
    // in them: what the overlap of some colorants takes beyond what fewer of them take, times the cells of the overlap.
    internal sealed class LightOfPaper : LightOfPixels
    {
        private static readonly int colorants = Colorant.ProcessColorants.Count;

        // For each combination of the colorants, by their bits, the combinations of some or all of its colorants in their order, without that of none.
        private static readonly int[][] partsOfCombinations =
            Enumerable.Range(0, 1 << colorants).Select(combination => Enumerable.Range(1, combination).Where(part => (part & ~combination) == 0).ToArray()).ToArray();

        private readonly IReadOnlyList<SpreadModel> models;     // Of each process colorant.
        private readonly int cellsOfSample, stripsOfRow, reachDown;
        private readonly Vector4[] lightTakenByOverlap;         // By the bits of the colorants: beyond what the overlaps of fewer of them take, over a pixel.

        // The rows of bits that the next rows of the paper need, with the number of the first of them, and the next row of the paper.
        private readonly List<byte[][]> rows = new List<byte[][]>();
        private int firstRow, nextRow;
        private int samples;                                    // In a row.
        private PartOfPaper[] cellsOfPixels;                    // For each pixel of a row of the view, from the first cell of the row.
        private SamplesOfPixel[] samplesOfPixels;               // The same.

        // Make the light of a view of a blank paper.
        // size, areaInPixels, colorConverter: as of any light.
        // device: the device.
        public LightOfPaper(Size size, RectangleF areaInPixels, IColorConverter colorConverter, DeviceProfile device)
            : base(size, areaInPixels, colorConverter)
        {
            models = device.SpreadModels;
            cellsOfSample = models[0].CellsOfSample;
            stripsOfRow = models[0].StripsOfRow;
            reachDown = models.Max(model => model.ReachDown);

            lightTakenByOverlap = (Vector4[])LightTakenByCombination.Clone();
            for (int combination = 1; combination < lightTakenByOverlap.Length; ++combination) {
                foreach (int part in partsOfCombinations[combination]) {
                    if (part != combination)
                        lightTakenByOverlap[combination] -= lightTakenByOverlap[part];
                }
            }
            for (int combination = 1; combination < lightTakenByOverlap.Length; ++combination)
                lightTakenByOverlap[combination] *= (float)(PixelsAcross * PixelsDown);
        }

        // The cells or the strips that a pixel of the view covers, from the first one to the one after the last.
        private readonly record struct PartOfPaper(int From, int To)
        {
            // Find the whole cells or strips that are nearest to a pixel of the view, or the one in its middle.
            // start, length: the place and the length of the pixel, in cells or strips.
            public static PartOfPaper FindNearest(double start, double length)
            {
                int from = (int)Math.Round(start), to = (int)Math.Round(start + length), middle = (int)Math.Floor(start + length / 2);
                return (from < to) ? new PartOfPaper(from, to) : new PartOfPaper(middle, middle + 1);
            }
        }

        // The samples of a row that a pixel of the view covers, from the first to the last one, and the cells of these two, in all their strips.
        private readonly record struct SamplesOfPixel(int First, int Last, ulong CellsOfFirst, ulong CellsOfLast);

        public override Size Reach
        {
            get { return new Size(models.Max(model => model.ReachAcross), reachDown); }
        }

        public override void Add(Rectangle band, byte[][][] bits)
        {
            if (cellsOfPixels == null) {
                firstRow = nextRow = band.Top;
                samples = band.Width;
                cellsOfPixels = Enumerable.Range(0, Size.Width).Select(x => PartOfPaper.FindNearest((Left - band.Left + x * PixelsAcross) * cellsOfSample, PixelsAcross * cellsOfSample)).ToArray();
                samplesOfPixels = Array.ConvertAll(cellsOfPixels, FindSamples);
            }
            rows.AddRange(bits);
            AddRows(band.Bottom - reachDown);
        }

        public override void Finish()
        {
            AddRows(firstRow + rows.Count);
        }

        // Find the samples of a row to which cells belong, without those beside the row.
        private SamplesOfPixel FindSamples(PartOfPaper cells)
        {
            int from = Math.Max(cells.From, 0), last = Math.Min(cells.To, samples * cellsOfSample) - 1;
            if (from > last)
                return new SamplesOfPixel(0, -1, 0, 0);

            // The cells of one strip, and then of all strips.
            ulong everyStrip = Enumerable.Range(0, stripsOfRow).Aggregate(0UL, (firstCells, strip) => firstCells | 1UL << (strip * cellsOfSample));
            ulong ofFirst = (1UL << cellsOfSample) - (1UL << (from % cellsOfSample)), ofLast = (2UL << (last % cellsOfSample)) - 1;
            return new SamplesOfPixel(from / cellsOfSample, last / cellsOfSample, ofFirst * everyStrip, ofLast * everyStrip);
        }

        // Add the rows of the paper before a row, whose neighbours are here or blank.
        private void AddRows(int endRow)
        {
            if (endRow <= nextRow)
                return;

            // A pixel that is smaller than a strip can have the strip beside it.
            int firstOfView = Math.Max(0, (int)Math.Floor((nextRow - Top) / PixelsDown) - 1), endOfView = Math.Min(Size.Height, (int)Math.Ceiling((endRow - Top) / PixelsDown) + 1);
            Parallel.For(firstOfView, endOfView, () => new RowOfView(this), (y, state, rowOfView) => {
                rowOfView.Add(y, endRow);
                return rowOfView;
            }, rowOfView => { });

            nextRow = endRow;
            int unneeded = Math.Max(0, nextRow - reachDown - firstRow);
            rows.RemoveRange(0, unneeded);
            firstRow += unneeded;
        }

        // Adds light to the rows of the pixels of the view, one after another on a thread.
        private sealed class RowOfView
        {
            private readonly LightOfPaper light;
            private readonly CoveredPaper[] papers;     // For each process colorant.
            private readonly ulong[][] covered;         // The same: the covered cells of the samples of a row.
            private readonly ulong[] blank;             // Those of a row without ink near it.
            private readonly int[] cellsOfOverlaps;     // For each pixel of the row, the cells of each overlap by the bits of its colorants.

            public RowOfView(LightOfPaper light)
            {
                this.light = light;
                papers = light.models.Select((model, k) => new CoveredPaper(model, light.samples, row => light.GetBits(row, k))).ToArray();
                covered = new ulong[papers.Length][];
                blank = new ulong[light.samples];
                cellsOfOverlaps = new int[light.Size.Width << colorants];
            }

            // Add the light of the part of a row of the view that lies between the next row of the paper and another one.
            // y: the row of the view.
            // endRow: the other row of the paper.
            public void Add(int y, int endRow)
            {
                int stripsOfRow = light.stripsOfRow, cellsOfSample = light.cellsOfSample;
                PartOfPaper strips = PartOfPaper.FindNearest((light.Top + y * light.PixelsDown) * stripsOfRow, light.PixelsDown * stripsOfRow);
                int from = Math.Max(strips.From, light.nextRow * stripsOfRow), to = Math.Min(strips.To, endRow * stripsOfRow);
                bool hasColorants = false;
                for (int row = (int)Math.Floor((double)from / stripsOfRow); row * stripsOfRow < to; ++row) {
                    for (int k = 0; k < colorants; ++k)
                        covered[k] = papers[k].Cover(row) ?? blank;
                    if (Array.TrueForAll(covered, ofColorant => ofColorant == blank))
                        continue;

                    int first = Math.Max(from - row * stripsOfRow, 0), end = Math.Min(to - row * stripsOfRow, stripsOfRow);
                    CountOverlaps(ulong.MaxValue >> (64 - (end - first) * cellsOfSample) << (first * cellsOfSample));
                    hasColorants = true;
                }
                if (!hasColorants)
                    return;

                Span<Vector4> lightTaken = light.GetLightTaken(y);
                for (int x = 0; x < lightTaken.Length; ++x) {
                    Span<int> cellsOfPixel = cellsOfOverlaps.AsSpan(x << colorants, 1 << colorants);
                    Vector4 taken = Vector4.Zero;
                    for (int overlap = 1; overlap < cellsOfPixel.Length; ++overlap) {
                        if (cellsOfPixel[overlap] != 0)
                            taken += light.lightTakenByOverlap[overlap] * cellsOfPixel[overlap];
                    }
                    lightTaken[x] += taken / ((light.cellsOfPixels[x].To - light.cellsOfPixels[x].From) * (strips.To - strips.From));
                }
                Array.Clear(cellsOfOverlaps);
            }

            // Count the cells of the overlaps in strips of a row for the pixels of the view.
            // cellsOfStrips: the cells of a sample in the strips.
            private void CountOverlaps(ulong cellsOfStrips)
            {
                Span<ulong> overlaps = stackalloc ulong[1 << colorants];
                for (int x = 0; x < light.samplesOfPixels.Length; ++x) {
                    SamplesOfPixel pixel = light.samplesOfPixels[x];
                    for (int sample = pixel.First; sample <= pixel.Last; ++sample) {
                        overlaps[0] = cellsOfStrips & ((sample == pixel.First) ? pixel.CellsOfFirst : ulong.MaxValue) & ((sample == pixel.Last) ? pixel.CellsOfLast : ulong.MaxValue);
                        int covering = 0;
                        for (int k = 0; k < covered.Length; ++k) {
                            ulong cells = covered[k][sample] & overlaps[0];
                            overlaps[1 << k] = cells;
                            covering |= (cells != 0) ? 1 << k : 0;
                        }
                        foreach (int overlap in partsOfCombinations[covering]) {
                            // The overlap of all but the first of the colorants comes before it.
                            overlaps[overlap] = overlaps[overlap & (overlap - 1)] & overlaps[overlap & -overlap];
                            cellsOfOverlaps[(x << colorants) + overlap] += BitOperations.PopCount(overlaps[overlap]);
                        }
                    }
                }
            }
        }

        // The bits of a process colorant in a row, or null beside the rows that are here.
        private byte[] GetBits(int row, int colorant)
        {
            int index = row - firstRow;
            return (index >= 0 && index < rows.Count) ? rows[index][colorant] : null;
        }
    }
}
