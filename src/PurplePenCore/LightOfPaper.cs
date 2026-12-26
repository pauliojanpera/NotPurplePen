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
    // The light of the paper on which a device has printed the bits that it got: each process colorant covers the part of the paper that its
    // spread model calculates from the bits (SpreadModel), and a place of the paper has the color of the colorants that cover it at full tone.
    //
    // The height of a row is divided into strips, in each of which the same rows of samples cover the paper. The light that a part of the paper
    // takes is a sum over the overlaps of the colorants in it: what the overlap of some colorants takes beyond what fewer of them take, times
    // the area of the overlap. So the area of each overlap is counted once for all the strips in which the same rows give it.
    internal sealed class LightOfPaper : LightOfPixels
    {
        private static readonly int colorants = Colorant.ProcessColorants.Count;

        private readonly SpreadModel[] models;              // Of each process colorant.
        private readonly int cellsOfSample, reachDown;
        private readonly double[] borders;                  // Of the strips in the height of a row, from 0 to 1.
        private readonly Cover[] covers;
        private readonly Overlap[] overlaps;                // The first is the whole paper. Each comes after its part.
        private readonly int[][] coversOfCombinations;      // For each combination of the colorants, by their bits, the covers of its colorants.
        private readonly int[][] overlapsOfCombinations;    // The same: the overlaps of some or all of its colorants.
        private readonly Vector4[] lightTakenByOverlap;     // By the bits of the colorants: beyond what the overlaps of fewer of them take.

        // The rows of bits that the next rows of the paper need, with the number of the first of them, and the next row of the paper.
        private readonly List<byte[][]> rows = new List<byte[][]>();
        private int firstRow, nextRow;
        private int cells;                                  // In a row.
        private CellsOfPixel[] cellsOfPixels;               // For each pixel of a row of the view.

        // Make the light of a view of a blank paper.
        // size, areaInPixels, colorConverter: as of any light.
        // device: the device.
        public LightOfPaper(Size size, RectangleF areaInPixels, IColorConverter colorConverter, DeviceProfile device)
            : base(size, areaInPixels, colorConverter)
        {
            models = Colorant.ProcessColorants.Select(colorant => new SpreadModel(device.Paper.GetSpread(colorant), device.SamplesPerInchAcross, device.SamplesPerInchDown)).ToArray();
            cellsOfSample = models[0].CellsOfSample;
            reachDown = (int)Math.Ceiling(models.Max(model => model.SpreadDown));

            // The ink of the rows above reaches down to the part of a row that the spread leaves, and that of the rows below reaches up as far.
            borders = models.SelectMany(model => new[] { model.SpreadDown % 1, 1 - model.SpreadDown % 1 }).Concat(new[] { 0.0, 1.0 }).Distinct().Order().ToArray();
            Cover[][] coversOfStrips = borders.Zip(borders.Skip(1), (top, bottom) => CreateCovers((top + bottom) / 2)).ToArray();
            covers = coversOfStrips.SelectMany(ofStrip => ofStrip).Distinct().ToArray();
            overlaps = CreateOverlaps(coversOfStrips);
            coversOfCombinations = SelectForCombinations(covers.Length, cover => 1 << covers[cover].Colorant);
            overlapsOfCombinations = SelectForCombinations(overlaps.Length, overlap => overlaps[overlap].Colorants);

            lightTakenByOverlap = (Vector4[])LightTakenByCombination.Clone();
            for (int combination = 1; combination < lightTakenByOverlap.Length; ++combination) {
                for (int part = 1; part < combination; ++part) {
                    if ((part & ~combination) == 0)
                        lightTakenByOverlap[combination] -= lightTakenByOverlap[part];
                }
            }
        }

        // The rows of samples whose ink covers a strip with a colorant: the row itself, and rows above and below it.
        private readonly record struct Cover(int Colorant, int RowsAbove, int RowsBelow);

        // An overlap of colorants, given by their bits, in the strips in which each of them has the same cover. It is the part of another overlap,
        // that of all but the last of the colorants, that the cover of the last one covers.
        private readonly record struct Overlap(int Colorants, int Part, int Cover, int[] Strips);

        // The cells of a row that a pixel of the view covers, in the words of the row, and the inverse of the number of the cells.
        private readonly record struct CellsOfPixel(int FirstWord, int LastWord, ulong InFirst, ulong InLast, float Inverse);

        // Create the covers of the process colorants in the strip at a place of the height of a row, from 0 to 1.
        private Cover[] CreateCovers(double place)
        {
            return models.Select((model, k) => new Cover(k, CountRows(model.SpreadDown - place), CountRows(model.SpreadDown - (1 - place)))).ToArray();

            static int CountRows(double reach) => Math.Max(0, (int)Math.Ceiling(reach));
        }

        private Overlap[] CreateOverlaps(Cover[][] coversOfStrips)
        {
            List<Overlap> created = new List<Overlap> { new Overlap(0, 0, 0, Enumerable.Range(0, coversOfStrips.Length).ToArray()) };
            for (int combination = 1; combination < 1 << colorants; ++combination) {
                int last = BitOperations.Log2((uint)combination), others = combination ^ (1 << last);
                foreach (Overlap part in created.Where(overlap => overlap.Colorants == others).ToArray()) {
                    foreach (IGrouping<Cover, int> strips in part.Strips.GroupBy(strip => coversOfStrips[strip][last]))
                        created.Add(new Overlap(combination, created.IndexOf(part), Array.IndexOf(covers, strips.Key), strips.ToArray()));
                }
            }
            return created.ToArray();
        }

        // Select for each combination of the colorants the numbers up to a count whose colorants are all in it, but not a number without colorants.
        private static int[][] SelectForCombinations(int count, Func<int, int> getColorants)
        {
            return Enumerable.Range(0, 1 << colorants).Select(combination => Enumerable.Range(0, count).Where(i => getColorants(i) != 0 && (getColorants(i) & ~combination) == 0).ToArray()).ToArray();
        }

        public override Size Reach
        {
            get { return new Size(models.Max(model => model.ReachAcross), reachDown); }
        }

        public override void Add(Rectangle band, byte[][][] bits)
        {
            if (cellsOfPixels == null) {
                firstRow = nextRow = band.Top;
                cells = band.Width * cellsOfSample;
                cellsOfPixels = Enumerable.Range(0, Size.Width).Select(x => FindCells((Left - band.Left + x * PixelsAcross) * cellsOfSample, PixelsAcross * cellsOfSample)).ToArray();
            }
            rows.AddRange(bits);
            AddRows(band.Bottom - reachDown);
        }

        public override void Finish()
        {
            AddRows(firstRow + rows.Count);
        }

        // Find the whole cells that are nearest to a pixel of the view, or the cell in its middle.
        // start, length: the place and the length of the pixel, in cells.
        private CellsOfPixel FindCells(double start, double length)
        {
            int from = (int)Math.Round(start), to = (int)Math.Round(start + length);
            if (from == to) {
                from = (int)Math.Floor(start + length / 2);
                to = from + 1;
            }
            int first = Math.Max(from, 0), last = Math.Min(to, cells) - 1;
            if (first > last)
                return new CellsOfPixel(0, -1, 0, 0, 0);
            ulong inFirst = ulong.MaxValue << (first & 63), inLast = ulong.MaxValue >> (63 - (last & 63));
            return new CellsOfPixel(first >> 6, last >> 6, inFirst, inLast, 1F / (to - from));
        }

        // Add the rows of the paper before a row, whose neighbours are here or blank.
        private void AddRows(int endRow)
        {
            if (endRow <= nextRow)
                return;

            Parallel.For(Math.Max(0, (int)Math.Floor((nextRow - Top) / PixelsDown)), Math.Min(Size.Height, (int)Math.Ceiling((endRow - Top) / PixelsDown)), () => new RowOfView(this), (y, state, rowOfView) => {
                rowOfView.Add(y, endRow);
                return rowOfView;
            }, rowOfView => { });

            nextRow = endRow;
            int unneeded = Math.Max(0, nextRow - reachDown - firstRow);
            rows.RemoveRange(0, unneeded);
            firstRow += unneeded;
        }

        // Adds light to the rows of the pixels of the view, one after another on a thread. It keeps the cells that the rows of samples cover, as
        // the next row of the paper needs some of them again.
        private sealed class RowOfView
        {
            private readonly LightOfPaper light;
            private readonly int words, kept;
            private readonly CoveredRow[] keptRows;     // For each process colorant and place among the kept rows.
            private readonly ulong[][] unions;          // For each cover, the cells that several rows cover.
            private readonly ulong[] blank;
            private readonly Vector4[] lightTakenByOverlap;     // For each overlap, over the height that it has in a row.

            // The cells that a row of samples covers with a colorant.
            private sealed class CoveredRow
            {
                public int Row = int.MinValue;
                public bool HasInk;
                public ulong[] Cells;
            }

            public RowOfView(LightOfPaper light)
            {
                this.light = light;
                words = (light.cells + 63) / 64;
                kept = 2 * light.reachDown + 1;
                keptRows = Enumerable.Range(0, colorants * kept).Select(i => new CoveredRow { Cells = new ulong[words] }).ToArray();
                unions = Array.ConvertAll(light.covers, cover => new ulong[words]);
                blank = new ulong[words];
                lightTakenByOverlap = new Vector4[light.overlaps.Length];
            }

            // Add the light of the part of a row of the view that lies between the next row of the paper and another one.
            // y: the row of the view.
            // endRow: the other row of the paper.
            public void Add(int y, int endRow)
            {
                double top = Math.Max(light.nextRow, light.Top + y * light.PixelsDown), bottom = Math.Min(endRow, light.Top + (y + 1) * light.PixelsDown);
                ulong[][] planes = new ulong[light.covers.Length][];
                double[] heights = new double[light.borders.Length - 1];
                for (int row = (int)Math.Floor(top); row < bottom; ++row) {
                    int covering = 0;
                    for (int i = 0; i < planes.Length; ++i) {
                        Cover cover = light.covers[i];
                        planes[i] = Unite(cover.Colorant, row - cover.RowsAbove, row + cover.RowsBelow, unions[i]);
                        if (planes[i] != blank)
                            covering |= 1 << cover.Colorant;
                    }
                    if (covering == 0)
                        continue;

                    for (int strip = 0; strip < heights.Length; ++strip)
                        heights[strip] = Math.Max(0, Math.Min(bottom, row + light.borders[strip + 1]) - Math.Max(top, row + light.borders[strip]));
                    foreach (int i in light.overlapsOfCombinations[covering]) {
                        double height = 0;
                        foreach (int strip in light.overlaps[i].Strips)
                            height += heights[strip];
                        lightTakenByOverlap[i] = light.lightTakenByOverlap[light.overlaps[i].Colorants] * (float)(height * light.PixelsAcross);
                    }
                    AddRow(planes, light.coversOfCombinations[covering], light.GetLightTaken(y));
                }
            }

            // The cells that rows of samples cover with a colorant.
            // k: the index of the process colorant.
            // first, last: the rows.
            // union: an array for the cells of several rows.
            private ulong[] Unite(int k, int first, int last, ulong[] union)
            {
                ulong[] united = blank;
                for (int row = first; row <= last; ++row) {
                    ulong[] cellsOfRow = FindCells(k, row);
                    if (united == blank || cellsOfRow == blank) {
                        united = (united == blank) ? cellsOfRow : united;
                        continue;
                    }
                    for (int i = 0; i < union.Length; ++i)
                        union[i] = united[i] | cellsOfRow[i];
                    united = union;
                }
                return united;
            }

            // The cells that a row of samples covers with a colorant.
            private ulong[] FindCells(int k, int row)
            {
                int index = row - light.firstRow;
                if (index < 0 || index >= light.rows.Count)
                    return blank;

                CoveredRow covered = keptRows[k * kept + index % kept];
                if (covered.Row != row) {
                    covered.Row = row;
                    covered.HasInk = light.models[k].CoverRow(light.rows[index][k], light.cells / light.cellsOfSample, covered.Cells);
                }
                return covered.HasInk ? covered.Cells : blank;
            }

            // Add the light of a row of the paper.
            // planes: for each cover, the cells that it covers.
            // covers: the covers of the colorants that cover something.
            // lightTaken: the light that is taken from the pixels of the view.
            private void AddRow(ulong[][] planes, int[] covers, Span<Vector4> lightTaken)
            {
                Overlap[] overlaps = light.overlaps;
                Span<ulong> cellsOfCovers = stackalloc ulong[planes.Length], cellsOfOverlaps = stackalloc ulong[overlaps.Length];
                Span<int> areas = stackalloc int[overlaps.Length];
                cellsOfOverlaps[0] = ulong.MaxValue;

                for (int x = 0; x < lightTaken.Length; ++x) {
                    CellsOfPixel pixel = light.cellsOfPixels[x];
                    int covering = 0;
                    for (int word = pixel.FirstWord; word <= pixel.LastWord; ++word) {
                        ulong inPixel = ((word == pixel.FirstWord) ? pixel.InFirst : ulong.MaxValue) & ((word == pixel.LastWord) ? pixel.InLast : ulong.MaxValue);
                        int coveringWord = 0;
                        foreach (int cover in covers) {
                            ulong covered = planes[cover][word] & inPixel;
                            cellsOfCovers[cover] = covered;
                            if (covered != 0)
                                coveringWord |= 1 << light.covers[cover].Colorant;
                        }
                        covering |= coveringWord;
                        foreach (int i in light.overlapsOfCombinations[coveringWord]) {
                            ref readonly Overlap overlap = ref overlaps[i];
                            ulong overlapping = cellsOfOverlaps[overlap.Part] & cellsOfCovers[overlap.Cover];
                            cellsOfOverlaps[i] = overlapping;
                            areas[i] += BitOperations.PopCount(overlapping);
                        }
                    }

                    if (covering != 0) {
                        Vector4 taken = Vector4.Zero;
                        foreach (int i in light.overlapsOfCombinations[covering]) {
                            taken += lightTakenByOverlap[i] * areas[i];
                            areas[i] = 0;
                        }
                        lightTaken[x] += taken * pixel.Inverse;
                    }
                }
            }
        }
    }
}
