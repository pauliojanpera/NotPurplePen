using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;

namespace PurplePen.MapModel
{
    // The model-based error diffusion of a colorant on the grid of a device, with the spread of the colorant on the paper of the device
    // (SpreadModel).
    //
    // Each sample asks for an area of the paper. The diffusion goes through the rows from the top, each in the direction opposite to that of the
    // row above it, and makes a dot where about half of the paper that the dot would cover with its spread is asked for and not covered yet.
    // What is asked for less what the dots cover is the error. Along the row, half of it goes on past each device pixel, and the rest goes to the
    // next row. The error goes only to samples of the method, so a thin line gets all its colorant. The smallest dot is as wide as a device pixel.
    //
    // A page is reduced in blocks, each on its own, so that a part of a page has the dots of the whole page. In a tone that goes on over the
    // border of two blocks, each of them knows the dots of the other at the border: in each row the two share a dot near the border, whose place
    // follows from the tone and the row, and the first row of a block depends on the samples of that row alone.
    public sealed class ColorantDiffusion
    {
        // The height of a row, and an error, are divided into this many parts. An area is in cells of the spread model times parts of a row.
        private const int Parts = 256;

        // How the error that goes to the next row is divided between the sample below and those beside it, against and along the direction of the row.
        private const int WeightBelow = 5, WeightAgainst = 3, WeightAlong = 1;

        // The dots that blocks share lie at most this many device pixels from their border. A tone whose dots are farther from each other in a row
        // has none.
        private const int FarthestSharedDot = 12;

        // From a row to the next, the place of the shared dot moves by this part of the ways that it can go, as a part of 2^32. As in a flat tone,
        // the dots of a row are then about at the middle of the gaps of the row above it, and they do not stay in the same columns.
        private const uint StepOfSharedDots = 2319282340;       // 0.54

        // The mean error in the darkest tones, in areas of a dot.
        private const double MeanErrorOfDarkestTone = -0.18;

        private readonly SpreadModel model;
        private readonly int samplesOfDot;
        private readonly int reachOfSharedDots;     // The samples on each side of a border among which the shared dots are.
        private readonly int margin;                // The samples beside a block that tell what its dots cover.
        private readonly int[] targetsOfShares;
        private readonly int[] heights;         // The height that ink covers, and, from 1, how much of it ink that many rows away covers too.
        private readonly int areaOfDot;         // With its spread, away from other dots.
        private readonly int errorAlong;        // The part of an error that goes to the next sample of the row.
        private readonly int[] leads;           // For each target, how much before the half a dot is made, twice.
        private readonly int[] overlaps;        // For each target, how much of the height that ink covers the ink of the row above covers too, in a flat tone.
        private readonly int[] flows;           // For each target, the mean error that a sample gives to the next row in a flat tone.
        private readonly int[] variations;      // For each target, how much the errors that the first row of a block is taken to get vary.
        private readonly uint phase;            // Of the places of the shared dots.

        // Make the diffusion.
        // model: the spread model of the colorant on the grid of the device.
        // samplesOfDot: the samples across of a device pixel.
        // coverages: for each share of the colorant, from 0 to 255, the part of the paper that is to be covered, from 0 to 1.
        // phase: a part of 1, a different one for each colorant of a device, so that their shared dots do not lie on each other.
        public ColorantDiffusion(SpreadModel model, int samplesOfDot, IReadOnlyList<double> coverages, double phase)
        {
            this.model = model;
            this.samplesOfDot = samplesOfDot;
            this.phase = (uint)(phase * uint.MaxValue);
            reachOfSharedDots = (FarthestSharedDot + 1) * samplesOfDot;
            margin = reachOfSharedDots + model.ReachAcross;
            FullTarget = model.CellsOfSample * Parts;
            targetsOfShares = coverages.Select((coverage, share) => (share > 0) ? Math.Max(1, (int)Math.Round(coverage * FullTarget)) : 0).ToArray();

            double height = 1 + 2 * model.SpreadDown;
            heights = Enumerable.Range(0, (int)Math.Ceiling(height)).Select(rows => (int)Math.Round((height - rows) * Parts)).ToArray();
            areaOfDot = (samplesOfDot * model.CellsOfSample + 2 * model.SpreadAcross) * heights[0];
            errorAlong = (int)Math.Round(Math.Pow(0.5, 1.0 / samplesOfDot) * Parts);

            // The error leaks from a row to the next one between two dots, the more the lighter the tone is. A dot that is made this much
            // earlier leaves no error on the average, so the first row of a shape has as much colorant as the others.
            double leak = (double)areaOfDot * (Parts - errorAlong) / Parts;
            leads = Enumerable.Range(0, FullTarget + 1).Select(target => (int)Math.Round(areaOfDot * leak / (6.0 * target + leak))).ToArray();

            // In a flat tone, both grow about with the third power of the tone. In a dark one, the error is below 0 on the average, as a gap is
            // made when the dots cover more than what is asked for. The full tone has no gaps.
            double[] cubes = Enumerable.Range(0, FullTarget + 1).Select(target => Math.Pow((double)target / FullTarget, 3)).ToArray();
            overlaps = Array.ConvertAll(cubes, cube => (int)Math.Round((heights[0] - Parts) * cube));
            flows = Array.ConvertAll(cubes, cube => (cube < 1) ? (int)Math.Round(MeanErrorOfDarkestTone * leak * cube) : 0);
            variations = Enumerable.Range(0, FullTarget + 1).Select(target => (int)Math.Round(areaOfDot * Math.Min(0.1, (double)target / FullTarget) * (FullTarget - target) / FullTarget)).ToArray();
        }

        // The area that a sample asks for when the colorant is to cover all of it.
        public int FullTarget { get; }

        // The area that a sample asks for with a share of the colorant, from 0 to 255. It is more than 0 for each share but 0.
        public int GetTarget(byte share)
        {
            return targetsOfShares[share];
        }

        // Reduce a block of a page.
        // targets: the area that each sample of the block asks for, row by row, or 0 for a sample that the method does not reduce.
        // size: the samples of the block, across and down.
        // place: the place of the first sample of the block, from the top left corner of the page.
        // dots: 1 for each sample that another method inks, and 0 for the others. Gets 1 for each sample that this method inks.
        public void Reduce(int[] targets, Size size, Point place, byte[] dots)
        {
            if (targets.AsSpan(0, size.Width * size.Height).IndexOfAnyExcept(0) >= 0)
                new Block(this, targets, size, place, dots).Reduce();
        }

        // Find the shared dot of a row at a border of blocks. Returns its first sample, from the first sample to the right of the border, or null when
        // the tone is too light for one. It is at most as far from the border as the dots of a row are from each other, the more often the nearer. In
        // the darkest tones, whose gaps are narrow, it is at the border.
        // target: the area that the samples at the border ask for.
        // row: the row of the page.
        private int? FindSharedDot(int target, int row)
        {
            double distance = (double)areaOfDot / target;
            if (distance > FarthestSharedDot * samplesOfDot)
                return null;
            double part = ((uint)row * StepOfSharedDots + phase) / (uint.MaxValue + 1.0);
            double place = (part < 0.5) ? Math.Sqrt(2 * part) - 1 : 1 - Math.Sqrt(2 * (1 - part));
            return (int)Math.Floor(place * distance * FindFreedomOfSharedDot(target) - samplesOfDot / 2.0 + 0.5);
        }

        // Find the error that a sample in the first row of a block is taken to get from the row above it, which another block has: that of a flat tone
        // on the average. It varies from sample to sample, so that the dots along the row are not all in the same rows from there on.
        // target: the area that the sample asks for.
        // column, row: the place of the sample in the page.
        private int FindErrorFromAbove(int target, int column, int row)
        {
            uint hash = (uint)column * 2654435769 ^ (uint)row * 2246822519 ^ phase;
            hash = (hash ^ hash >> 15) * 2654435761;
            hash = (hash ^ hash >> 13) * 3266489917;
            hash ^= hash >> 16;
            return flows[target] + (int)((hash - 0x80000000L) * variations[target] >> 31);
        }

        // Find how freely the shared dots of a tone move, from 0 at the border to 1.
        // target: what the samples ask for.
        private double FindFreedomOfSharedDot(int target)
        {
            return Math.Min(1, 10.0 * (FullTarget - target) / FullTarget);
        }

        // A row of samples of a block, with the margins beside them.
        private sealed class Row
        {
            public readonly int[] Targets;      // As of the block. The samples of the margins up to the shared dots have those of the block near the border.
            public readonly int[] Errors;       // What the rows above left to the samples.
            public readonly byte[] Dots;        // As of the block.
            public readonly ulong[] Cells;      // Those that the ink of the row covers.
            public int LeftShared, RightShared; // The first samples of the shared dots, or -1.
            public bool HasTargets;

            public Row(int width, int cells)
            {
                Targets = new int[width];
                Errors = new int[width];
                Dots = new byte[width];
                Cells = new ulong[(cells + 63) / 64];
            }
        }

        // The reduction of a block.
        private sealed class Block
        {
            private const int NoDot = int.MinValue / 2;

            // A full tone is solid farther than this many rows from its upper edge. Nearer to it, gaps make up for the ink that goes over the edge.
            private const int RowsOfEdge = 6;

            private readonly ColorantDiffusion diffusion;
            private readonly SpreadModel model;
            private readonly int[] targets;
            private readonly byte[] dots;
            private readonly Size size;
            private readonly Point place;
            private readonly int left, right, samplesOfDot;     // The first sample of the block in a row, and the sample after its last.
            private readonly Row[] rows;                        // The next row, the row and those above it, by the remainder of their number.
            private readonly Row below, nothing;                // The first row of the block below, and a row without samples.
            private readonly int[] errorsFromBelow;
            private readonly byte[] bits;
            private readonly ulong[][] covers;                  // The cells that rows above cover, each in the nearest of them, and those that the row below covers.
            private readonly int[] heightsOfCovers;             // How much of the height that ink covers they cover.

            public Block(ColorantDiffusion diffusion, int[] targets, Size size, Point place, byte[] dots)
            {
                this.diffusion = diffusion;
                this.targets = targets;
                this.size = size;
                this.place = place;
                this.dots = dots;
                model = diffusion.model;
                samplesOfDot = diffusion.samplesOfDot;
                left = diffusion.margin;
                right = left + size.Width;

                int width = right + diffusion.margin, cells = width * model.CellsOfSample, rowsAbove = diffusion.heights.Length - 1;
                rows = Enumerable.Range(0, rowsAbove + 3).Select(i => new Row(width, cells)).ToArray();
                below = new Row(width, cells);
                nothing = new Row(width, cells);
                errorsFromBelow = new int[width];
                bits = new byte[(width + 7) / 8];
                covers = Enumerable.Range(0, rowsAbove + 1).Select(i => new ulong[below.Cells.Length]).ToArray();
                heightsOfCovers = diffusion.heights.Skip(1).Append(0).ToArray();
            }

            public void Reduce()
            {
                Load(below, size.Height);
                FindCovers(-1);
                MakeDots(below, nothing, 1, true, errorsFromBelow);
                FindCells(below);

                Load(rows[0], 0);
                for (int row = 0; row < size.Height; ++row) {
                    Row current = rows[row % rows.Length], next = rows[(row + 1) % rows.Length];
                    bool isLast = row == size.Height - 1;
                    if (isLast)
                        next = nothing;
                    else
                        Load(next, row + 1);

                    if (current.HasTargets) {
                        FindCovers(row);
                        if (isLast) {
                            for (int x = 0; x < errorsFromBelow.Length; ++x)
                                current.Errors[x] += errorsFromBelow[x];
                        }
                        MakeDots(current, next, (row % 2 == 0) ? 1 : -1, row == 0, null);
                        InkFilledGaps(current);
                        WriteDots(current, row);
                    }
                    FindCells(current);
                    if (row > 1)
                        InkCoveredSamples(row - 1, rows[(row - 2) % rows.Length], current);
                }
                if (size.Height > 1)
                    InkCoveredSamples(size.Height - 1, rows[(size.Height - 2) % rows.Length], below);
            }

            // Load a row of the block. The first row of the block below is taken to have the samples of the last row of the block.
            private void Load(Row row, int number)
            {
                int start = Math.Min(number, size.Height - 1) * size.Width;
                Array.Clear(row.Targets);
                Array.Clear(row.Errors);
                Array.Clear(row.Dots);
                targets.AsSpan(start, size.Width).CopyTo(row.Targets.AsSpan(left));
                dots.AsSpan(start, size.Width).CopyTo(row.Dots.AsSpan(left));
                row.LeftShared = row.RightShared = -1;
                row.HasTargets = row.Targets.AsSpan(left, size.Width).IndexOfAnyExcept(0) >= 0;
                if (!row.HasTargets || size.Width < 2 * diffusion.margin)
                    return;

                // The row goes from one shared dot to the other, or to the border. Each of the two blocks takes a half of a shared dot.
                row.LeftShared = FindSharedDot(row.Targets, left, left, place.Y + number);
                row.RightShared = FindSharedDot(row.Targets, right, right - diffusion.reachOfSharedDots, place.Y + number);
                if (row.LeftShared >= 0)
                    Array.Clear(row.Targets, 0, row.LeftShared);
                if (row.RightShared >= 0)
                    Array.Clear(row.Targets, row.RightShared + samplesOfDot, row.Targets.Length - row.RightShared - samplesOfDot);
                foreach (int shared in new[] { row.LeftShared, row.RightShared }) {
                    for (int x = shared; shared >= 0 && x < shared + samplesOfDot; ++x) {
                        row.Targets[x] = (row.Targets[x] + 1) / 2;
                        row.Dots[x] = 1;
                    }
                }
            }

            // Find the shared dot of a row at a border of the block. Returns its first sample, or -1 when the tone does not go on in the block as far
            // from the border as the shared dots can be. So a thin line along the border has none, and each block makes its part of the line.
            // The samples beyond the border get the targets of the block, as its mirror image.
            // border: the first sample to the right of the border.
            // nearest: the first of the samples of the block that are nearest to the border.
            private int FindSharedDot(int[] targetsOfRow, int border, int nearest, int rowOfPage)
            {
                int reach = diffusion.reachOfSharedDots;
                if (targetsOfRow.AsSpan(nearest, reach).Contains(0))
                    return -1;
                int? shared = diffusion.FindSharedDot(targetsOfRow[(nearest == border) ? border : border - 1], rowOfPage);
                if (shared == null)
                    return -1;

                Span<int> beyond = targetsOfRow.AsSpan((nearest == border) ? border - reach : border, reach);
                targetsOfRow.AsSpan(nearest, reach).CopyTo(beyond);
                beyond.Reverse();
                return border + shared.Value;
            }

            private bool IsInBlock(int x)
            {
                return x >= left && x < right;
            }

            // Find what the ink of the rows around a row covers of the paper that the ink of the row would cover.
            // number: the row of the block, or -1 for one of which only itself is known.
            private void FindCovers(int number)
            {
                for (int i = 0; i < covers.Length; ++i)
                    Array.Clear(covers[i]);
                for (int above = 1; above < covers.Length && above <= number; ++above) {
                    ulong[] cells = rows[(number - above) % rows.Length].Cells, cover = covers[above - 1];
                    for (int i = 0; i < cells.Length; ++i) {
                        ulong nearer = 0;
                        for (int j = 0; j < above - 1; ++j)
                            nearer |= covers[j][i];
                        cover[i] = cells[i] & ~nearer;
                    }
                }

                int rowsToBelow = (number >= 0) ? size.Height - number : diffusion.heights.Length;
                heightsOfCovers[covers.Length - 1] = (rowsToBelow < diffusion.heights.Length) ? diffusion.heights[rowsToBelow] : 0;
                if (rowsToBelow < diffusion.heights.Length)
                    below.Cells.CopyTo(covers[covers.Length - 1], 0);
            }

            // Make the dots of a row, and give its errors on.
            // row, next: the row and the one below it.
            // step: 1 for a row that goes to the right, or -1 for one that goes to the left.
            // isFirst: whether the row is the first of its block. Its dots depend on the row alone. The row above it, of another block, is taken to
            // overlap them and to give errors as in a flat tone. The block above takes what is different: the overlap that it has, and half of
            // the errors that leave the row.
            // errorsAbove: gets what the block above takes when the row belongs to the block below, or null for a row of the block.
            private void MakeDots(Row row, Row next, int step, bool isFirst, int[] errorsAbove)
            {
                int[] targetsOfRow = row.Targets, errors = row.Errors, targetsBelow = next.Targets, errorsBelow = next.Errors;
                byte[] dotsOfRow = row.Dots;
                int start = (step > 0) ? row.LeftShared : row.RightShared, finish = (step > 0) ? row.RightShared : row.LeftShared, toEnd = step * (samplesOfDot - 1);
                if (step < 0) {
                    start = (start >= 0) ? start - toEnd : -1;
                    finish = (finish >= 0) ? finish - toEnd : -1;
                }
                int leastArea = model.CellsOfSample * Math.Max(0, diffusion.heights[0] - heightsOfCovers.Sum());
                int last = NoDot, ahead = 0, startOfRun = -1, samplesToEndOfDot = 0, takenInAdvance = TakeInAdvance(row, finish, step, isFirst);
                for (int x = (step > 0) ? 0 : targetsOfRow.Length - 1; x >= 0 && x < targetsOfRow.Length; x += step) {
                    if (targetsOfRow[x] == 0) {
                        if (dotsOfRow[x] != 0)
                            last = x;
                        ahead = 0;
                        startOfRun = -1;
                        continue;
                    }
                    if (startOfRun < 0)
                        startOfRun = x;

                    int target = targetsOfRow[x], error = target + errors[x] + ahead;
                    if (isFirst) {
                        int errorFromAbove = diffusion.FindErrorFromAbove(target, place.X + x - left, (errorsAbove != null) ? place.Y + size.Height : place.Y);
                        error += errorFromAbove;
                        if (errorsAbove != null)
                            errorsAbove[x] -= errorFromAbove;
                    }
                    if (x == start || x == finish) {
                        // The half of the shared dot on the side of the block, with the closing of the gap before it when the row ends in it. No dot lies
                        // between it and the border, so in a dark tone the ink is to make up for the gaps beside it.
                        int first = x, end = x + toEnd;
                        while (x != end) {
                            x += step;
                            error += targetsOfRow[x] + errors[x];
                        }
                        int outer = MeasureFrom((first + end + 1) * model.CellsOfSample / 2, end, step), half = (first == start) ? outer : MeasureDot(first, end, last, step) - outer;
                        int tone = Math.Min(2 * targetsOfRow[x], diffusion.FullTarget);
                        error -= isFirst ? LeaveOverlap(half, tone, errorsAbove, x) : half;
                        error -= (int)(diffusion.flows[tone] * diffusion.FindFreedomOfSharedDot(tone));
                        if (first != start)
                            error += takenInAdvance;
                        last = x;
                    }
                    else if (samplesToEndOfDot > 0) {
                        --samplesToEndOfDot;
                    }
                    else if (IsInBlock(x)) {
                        // A new dot has all its samples. At the end of a run, it goes back over blank samples.
                        int first = x, end = x, sum = targetsOfRow[x], samples = 1;
                        if (last != x - step) {
                            for (; samples < samplesOfDot && IsBlank(row, end + step); ++samples)
                                sum += targetsOfRow[end += step];
                            for (; samples < samplesOfDot && IsBlank(row, first - step); ++samples)
                                sum += targetsOfRow[first -= step];
                        }
                        if (last == x - step || samples == samplesOfDot) {
                            int asked = 2 * error + sum - targetsOfRow[x] + diffusion.leads[(samples > 1) ? sum / samples : sum];
                            if (asked >= samples * leastArea) {
                                int area = MeasureDot(first, end, last, step), covered = isFirst ? LeaveOverlap(area, sum / samples, null, x) : area;
                                if (asked >= covered) {
                                    if (isFirst)
                                        LeaveOverlap(area, sum / samples, errorsAbove, x);
                                    dotsOfRow.AsSpan(Math.Min(first, end), samples).Fill(1);
                                    error -= covered;
                                    samplesToEndOfDot = Math.Abs(end - x);
                                    last = end;
                                }
                            }
                        }
                    }

                    // The errors go on.
                    bool goesOn = targetsOfRow[x + step] > 0;
                    ahead = goesOn ? error * diffusion.errorAlong >> 8 : 0;
                    int rest = error - ahead;
                    if (isFirst) {
                        int toBlockAbove = (rest - diffusion.flows[target]) / 2;
                        if (errorsAbove != null) {
                            errorsAbove[x] += toBlockAbove;
                            continue;
                        }
                        rest -= toBlockAbove;
                    }
                    int weightAgainst = (targetsBelow[x - step] > 0) ? WeightAgainst : 0, weightBelow = (targetsBelow[x] > 0) ? WeightBelow : 0,
                        weightAlong = (targetsBelow[x + step] > 0) ? WeightAlong : 0, weights = weightAgainst + weightBelow + weightAlong;
                    if (weights > 0) {
                        bool goesToAll = weights == WeightAgainst + WeightBelow + WeightAlong;
                        int against = goesToAll ? rest * WeightAgainst / (WeightAgainst + WeightBelow + WeightAlong) : rest * weightAgainst / weights;
                        int along = goesToAll ? rest * WeightAlong / (WeightAgainst + WeightBelow + WeightAlong) : rest * weightAlong / weights;
                        errorsBelow[x - step] += against;
                        errorsBelow[x + step] += along;
                        errorsBelow[x] += rest - against - along;
                    }
                    else if (goesOn) {
                        if (!IsSolidInLastRows(x))
                            ahead += rest;
                    }
                    else {
                        // The nearest sample below the run.
                        for (int back = x; back != startOfRun - step; back -= step) {
                            if (targetsBelow[back] > 0) {
                                errorsBelow[back] += rest;
                                break;
                            }
                        }
                    }
                }
            }

            // Take a half of what the shared dot at the end of a row covers from the samples before it, the more the nearer they are to it. So the dots
            // of the row keep their distance to it, as they do to a dot behind them. Returns what is taken.
            // finish: the first sample of the shared dot in the direction of the row, or -1.
            private int TakeInAdvance(Row row, int finish, int step, bool isFirst)
            {
                if (finish < 0)
                    return 0;
                int middle = (2 * finish + step * (samplesOfDot - 1) + 1) * model.CellsOfSample / 2, near = MeasureFrom(middle, finish, -step);
                int tone = Math.Min(2 * row.Targets[finish], diffusion.FullTarget);
                if (isFirst)
                    near = LeaveOverlap(near, tone, null, finish);
                int toTake = (int)(near / 2 * diffusion.FindFreedomOfSharedDot(tone)), taken = 0;
                for (int x = finish - step; taken < toTake && row.Targets[x] > 0; x -= step) {
                    int part = Math.Max(1, (toTake - taken) * (Parts - diffusion.errorAlong) / Parts);
                    row.Errors[x] -= part;
                    taken += part;
                }
                return taken;
            }

            // Leave the part of the area of a dot in the first row of a block that the row above it covers to the block above. Returns the rest.
            // target: what the samples of the dot ask for.
            // errorsAbove: the errors of the block above, or null when another block calculates them.
            private int LeaveOverlap(int area, int target, int[] errorsAbove, int x)
            {
                int overlap = (int)((long)area * diffusion.overlaps[target] / diffusion.heights[0]);
                if (errorsAbove != null)
                    errorsAbove[x] -= overlap;
                return area - overlap;
            }

            // Whether a sample is of the block and the method, and has no dot.
            private bool IsBlank(Row row, int x)
            {
                return IsInBlock(x) && row.Targets[x] > 0 && row.Dots[x] == 0;
            }

            // Whether the last rows of the block ask for all of a sample.
            private bool IsSolidInLastRows(int x)
            {
                if (!IsInBlock(x) || size.Height < RowsOfEdge)
                    return false;
                for (int row = size.Height - RowsOfEdge; row < size.Height; ++row) {
                    if (targets[row * size.Width + x - left] != diffusion.FullTarget)
                        return false;
                }
                return true;
            }

            // Measure the area that a dot covers and that nothing covers yet, with the closing of the gap before it.
            // first, end: its first and last sample in the direction of the row.
            // last: the last dot before it.
            // step: the direction of the row.
            private int MeasureDot(int first, int end, int last, int step)
            {
                int from = Math.Min(first, end) * model.CellsOfSample - model.SpreadAcross, to = (Math.Max(first, end) + 1) * model.CellsOfSample + model.SpreadAcross;
                int gap = Math.Abs(first - last) - 1;
                if (gap > model.ReachAcross)
                    return MeasureArea(from, to);

                int closing = model.GetClosing(gap), edge = (step > 0) ? (last + 1) * model.CellsOfSample + model.SpreadAcross : last * model.CellsOfSample - model.SpreadAcross;
                int blank = (step > 0) ? from - edge - closing : edge - to - closing;
                if (gap == 0 || blank <= 0)
                    return (step > 0) ? MeasureArea(edge, to) : MeasureArea(from, edge);

                int closingOfLeft = closing / 2;        // As in the spread model: the ink to the left of a gap covers this much of the closing.
                return (step > 0) ? MeasureArea(edge, edge + closingOfLeft) + MeasureArea(edge + closingOfLeft + blank, to)
                                  : MeasureArea(from, to + closingOfLeft) + MeasureArea(to + closingOfLeft + blank, edge);
            }

            // Measure the area that the part of a dot from a cell on covers and that nothing covers yet.
            // cell: the first cell in the direction of the row, or the one after it when the row goes to the left.
            // end: the last sample of the dot.
            private int MeasureFrom(int cell, int end, int step)
            {
                return (step > 0) ? MeasureArea(cell, (end + 1) * model.CellsOfSample + model.SpreadAcross) : MeasureArea(end * model.CellsOfSample - model.SpreadAcross, cell);
            }

            // Measure the area that ink in cells of the row covers and that nothing covers yet.
            // from, to: the first cell and the cell after the last.
            private int MeasureArea(int from, int to)
            {
                from = Math.Max(from, 0);
                to = Math.Min(to, covers[0].Length * 64);
                if (from >= to)
                    return 0;
                int area = (to - from) * diffusion.heights[0];
                for (int i = 0; i < covers.Length; ++i) {
                    if (heightsOfCovers[i] > 0)
                        area -= CountCells(covers[i], from, to) * heightsOfCovers[i];
                }
                return Math.Max(area, 0);
            }

            private static int CountCells(ulong[] cells, int from, int to)
            {
                int first = from >> 6, last = (to - 1) >> 6;
                ulong inFirst = ulong.MaxValue << (from & 63), inLast = ulong.MaxValue >> (63 - ((to - 1) & 63));
                if (first == last)
                    return BitOperations.PopCount(cells[first] & inFirst & inLast);
                int count = BitOperations.PopCount(cells[first] & inFirst) + BitOperations.PopCount(cells[last] & inLast);
                for (int i = first + 1; i < last; ++i)
                    count += BitOperations.PopCount(cells[i]);
                return count;
            }

            // Ink the samples of the method in the gaps that the spread fills, so that a full tone is solid.
            private void InkFilledGaps(Row row)
            {
                int last = NoDot;
                for (int x = 0; x < row.Dots.Length; ++x) {
                    if (row.Dots[x] == 0)
                        continue;
                    int gap = x - last - 1;
                    if (gap > 0 && gap <= model.ReachAcross && gap * model.CellsOfSample <= 2 * model.SpreadAcross + model.GetClosing(gap)) {
                        for (int i = Math.Max(last + 1, left); i < Math.Min(x, right); ++i) {
                            if (row.Targets[i] > 0)
                                row.Dots[i] = 1;
                        }
                    }
                    last = x;
                }
            }

            // Ink the blank samples of the full tone in a row of the block that the rows above and below it cover together.
            private void InkCoveredSamples(int number, Row above, Row row)
            {
                if (diffusion.heights.Length < 2 || 2 * diffusion.heights[1] < diffusion.heights[0])
                    return;
                for (int x = 0; x < size.Width; ++x) {
                    int at = number * size.Width + x;
                    if (targets[at] != diffusion.FullTarget || dots[at] != 0)
                        continue;
                    int from = (left + x) * model.CellsOfSample - model.SpreadAcross, to = from + model.CellsOfSample + 2 * model.SpreadAcross;
                    if (CountCells(above.Cells, from, to) == to - from && CountCells(row.Cells, from, to) == to - from)
                        dots[at] = 1;
                }
            }

            private void WriteDots(Row row, int number)
            {
                row.Dots.AsSpan(left, size.Width).CopyTo(dots.AsSpan(number * size.Width));
            }

            // Find the cells that the ink of a row covers.
            private void FindCells(Row row)
            {
                Array.Clear(bits);
                BitRows.Ink(row.Dots, bits, 0);
                model.CoverRow(bits, row.Dots.Length, row.Cells);
            }
        }
    }
}
