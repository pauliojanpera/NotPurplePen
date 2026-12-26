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
    // row above it, and makes a dot where about half of the paper that the dot would newly cover is asked for and not covered yet. What is asked
    // for less what the dots cover is the error. Along the row, half of it goes on past each device pixel, and the rest goes to the next row. The
    // error goes only to samples of the method, so a thin line gets all its colorant. The half varies a little from sample to sample, as if by
    // chance, so that the dots of a flat tone do not settle into columns. The smallest dot is as wide as a device pixel. A wide area of the full
    // tone is solid, and the colorant spreads over its edges.
    //
    // A page is reduced in blocks, each on its own, so that a part of a page has the dots of the whole page. A block knows the ink of the blocks
    // beside it at their borders. The first row of a block depends on the samples of that row alone, and in a tone that goes on over the border
    // of two blocks beside each other, both have the same ink in the seam, the samples near the border: that of a flat tone, which the diffusion
    // makes for itself far from any border.
    public sealed class ColorantDiffusion
    {
        // An area is in parts of a cell. A part of an error is in parts of 1, whose number has this many bits.
        private const int PartsOfCell = 32, BitsOfPart = 10;

        // How the error that goes to the next row is divided between the sample below and those beside it, against and along the direction of the row.
        private const int WeightBelow = 5, WeightAgainst = 3, WeightAlong = 1;

        // The parts that the samples beside the one below get, by the samples that take the error: 1 for the one against the direction, 2 for the one
        // below and 4 for the one along it.
        private static readonly (int Against, int Along)[] partsOfNextRow = Enumerable.Range(0, 8).Select(takers => {
            int against = (takers & 1) * WeightAgainst, below = (takers >> 1 & 1) * WeightBelow, along = (takers >> 2) * WeightAlong, all = Math.Max(1, against + below + along);
            return ((against << BitsOfPart) / all, (along << BitsOfPart) / all);
        }).ToArray();

        // How much the area at which a dot is made varies, in parts of the area of a dot.
        private const double VariationOfThreshold = 0.25;

        // The device pixels of a seam on each side of the border, and those in which the tone goes on in a block that has the seam.
        private const int PixelsOfSeam = 3, PixelsBesideSeam = 13;

        // The full tone is solid where it is at least this many device pixels wide and high, or half as many up to the border of the block.
        private const int PixelsOfSolid = 12;

        // The most samples of a dot. The ink around it is in a word.
        private const int LargestDot = 16;

        // The tones that the diffusion makes for itself, in parts of the full target. A tone has the seam and the errors of the nearest of them.
        private static readonly double[] madeTones = { 0.01, 0.02, 0.04, 0.07, 0.1, 0.15, 0.2, 0.25, 0.3, 0.35, 0.4, 0.45, 0.5, 0.55, 0.6, 0.65, 0.7, 0.75, 0.8, 0.84, 0.88, 0.91, 0.94, 0.97, 0.99, 1 };

        private readonly SpreadModel model;
        private readonly NewlyCoveredAreas areas;
        private readonly int samplesOfDot, samplesOfSeam, samplesBesideSeam;
        private readonly int margin;                // The samples beside a block that its seams and the ink around its dots reach.
        private readonly int areaOfDot;             // Away from other ink.
        private readonly int largestVariation;      // Of the area at which a dot is made.
        private readonly int errorAlong;            // The part of an error that goes to the next sample of the row.
        private readonly int[] targetsOfShares;
        private readonly int[] leads;               // For each target, how much before the half a dot is made, twice.
        private readonly byte[] tonesOfTargets;     // For each target, the nearest of the tones that the diffusion makes for itself.
        private readonly Lazy<FlatTone>[] flatTones;
        private readonly uint phase;                // Of the places of the flat tones that the seams have.

        // Make the diffusion.
        // model: the spread model of the colorant on the grid of the device.
        // coverages: for each share of the colorant, from 0 to 255, the part of the paper that is to be covered, from 0 to 1.
        // phase: a part of 1, a different one for each colorant of a device, so that the ink of their seams does not lie on each other.
        public ColorantDiffusion(SpreadModel model, IReadOnlyList<double> coverages, double phase)
        {
            this.model = model;
            this.phase = (uint)(phase * uint.MaxValue);
            samplesOfDot = Math.Min(model.SamplesOfPixel, LargestDot);
            samplesOfSeam = Math.Min(PixelsOfSeam * samplesOfDot, (64 - samplesOfDot) / 2);
            samplesBesideSeam = PixelsBesideSeam * samplesOfDot;
            areas = new NewlyCoveredAreas(model, 2 * samplesOfDot);
            margin = samplesOfSeam + samplesOfDot + 2 * areas.ReachAcross;

            FullTarget = model.CellsOfSample * model.StripsOfRow * PartsOfCell;
            targetsOfShares = coverages.Select((coverage, share) => (share > 0) ? Math.Max(1, (int)Math.Round(coverage * FullTarget)) : 0).ToArray();
            areaOfDot = FindNewlyCoveredArea(new ulong[2 * areas.ReachDown + 1], samplesOfDot, -areas.ReachAcross, samplesOfDot + areas.ReachAcross);
            largestVariation = (int)Math.Round(VariationOfThreshold * areaOfDot);
            errorAlong = (int)Math.Round(Math.Pow(0.5, 1.0 / samplesOfDot) * (1 << BitsOfPart));

            // The error leaks from a row to the next one between two dots, the more the lighter the tone is. A dot that is made this much
            // earlier leaves no error on the average, so the first row of a shape has as much colorant as the others.
            double leak = areaOfDot * (1 - Math.Pow(0.5, 1.0 / samplesOfDot));
            leads = Enumerable.Range(0, FullTarget + 1).Select(target => (int)Math.Round(areaOfDot * leak / (6.0 * target + leak))).ToArray();

            tonesOfTargets = Enumerable.Range(0, FullTarget + 1)
                .Select(target => (byte)Enumerable.Range(0, madeTones.Length).MinBy(tone => Math.Abs(madeTones[tone] - (double)target / FullTarget))).ToArray();
            flatTones = Array.ConvertAll(madeTones, tone => new Lazy<FlatTone>(() => MakeFlatTone(Math.Max(1, (int)Math.Round(tone * FullTarget)))));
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
                new Block(this, targets, size, place, dots, target => flatTones[tonesOfTargets[target]].Value).Reduce();
        }

        // Find the area that new ink covers of the paper that the other ink leaves blank. ink, samples, from, to: as in NewlyCoveredAreas.Find.
        private int FindNewlyCoveredArea(ReadOnlySpan<ulong> ink, int samples, int from, int to)
        {
            return PartsOfCell * areas.Find(ink, samples, from, to);
        }

        // What a block takes for the ink and the errors of a flat tone in the blocks beside it.
        // MeanError, LargestDifference: of the errors that the samples get from the row above, and how much an error differs from the mean at the most.
        // Overlap: the part of what the ink of a row covers alone that the ink of the other rows covers too. It is below 0 when the rows make each
        //   other cover more.
        // Seam: the ink of a seam in some rows, from its first sample, in the lowest bit, to the last sample of a dot that begins in the seam.
        private sealed record FlatTone(int MeanError, int LargestDifference, double Overlap, ulong[] Seam);

        // Make a flat tone far from any border.
        private FlatTone MakeFlatTone(int target)
        {
            const int pixels = 200, height = 72, firstRow = 24, endRow = 68;
            Size size = new Size(pixels * samplesOfDot, height);
            int[] targets = new int[size.Width * height];
            byte[] dots = new byte[targets.Length];
            Array.Fill(targets, target);
            List<double> errors = new List<double>();
            new Block(this, targets, size, new Point(), dots, nearest => new FlatTone(0, 0, 0, null)).Reduce((row, errorsOfRow) => {
                if (row >= firstRow && row < endRow)
                    errors.AddRange(errorsOfRow.Select(error => (double)error));
            });

            // The rows cover together what they are asked for.
            long coveredAlone = Enumerable.Range(firstRow, endRow - firstRow).Sum(row => CountCellsCoveredAlone(dots.AsSpan(row * size.Width, size.Width)));
            double overlap = 1 - (double)target / PartsOfCell * size.Width * (endRow - firstRow) / coveredAlone;
            ulong[] seam = Enumerable.Range(firstRow, endRow - firstRow).Select(row => FindSeam(dots.AsSpan(row * size.Width, size.Width))).ToArray();

            // Errors between two bounds, each as often as the others, have this distance from their mean to the bounds.
            double mean = errors.Average(), largestDifference = Math.Sqrt(3 * errors.Average(error => (error - mean) * (error - mean)));
            return new FlatTone((int)Math.Round(mean), (int)Math.Round(largestDifference), overlap, seam);
        }

        // Find a number that varies from sample to sample of the page as if by chance.
        // largest: the largest number. The least one is below 0 by as much.
        // column, row: the place of the sample in the page.
        // series: another number for numbers that do not depend on each other.
        private int FindVariation(int largest, int column, int row, uint series)
        {
            uint hash = (uint)column * 2654435769 ^ (uint)row * 2246822519 ^ phase ^ series;
            hash = (hash ^ hash >> 15) * 2654435761;
            hash = (hash ^ hash >> 13) * 3266489917;
            hash ^= hash >> 16;
            return (int)((hash - 0x80000000L) * largest >> 31);
        }

        // Count the cells that the ink of a row covers without other rows.
        private long CountCellsCoveredAlone(ReadOnlySpan<byte> dotsOfRow)
        {
            InkOfRow ink = new InkOfRow(dotsOfRow.Length);
            for (int x = 0; x < dotsOfRow.Length; ++x) {
                if (dotsOfRow[x] != 0)
                    ink.Add(x, 1);
            }

            ulong[] covered = new ulong[dotsOfRow.Length];
            long count = 0;
            for (int place = 0; place <= 2 * model.RowsAround; ++place) {
                InkOfRow[] rows = new InkOfRow[2 * model.RowsAround + 1];
                rows[place] = ink;
                model.Cover(rows, covered);
                count += covered.Sum(cells => (long)BitOperations.PopCount(cells));
            }
            return count;
        }

        // Find the ink in the middle of a row, as the ink of a seam. It has whole dots only, each with its first sample in the seam.
        private ulong FindSeam(ReadOnlySpan<byte> dotsOfRow)
        {
            ulong seam = 0;
            int first = dotsOfRow.Length / 2 - samplesOfSeam, end = first + 2 * samplesOfSeam;
            for (int x = 0; x < end; ++x) {
                int startOfInk = x;
                while (x < dotsOfRow.Length && dotsOfRow[x] != 0)
                    ++x;
                int from = Math.Max(startOfInk, first), to = Math.Min(x, end);
                if (startOfInk >= first && startOfInk < x)
                    to = Math.Max(to, from + samplesOfDot);
                if (to - from >= samplesOfDot)
                    seam |= ((1UL << (to - from)) - 1) << (from - first);
            }
            return seam;
        }

        // A row of samples of a block, with the margins beside them.
        private sealed class Row
        {
            public readonly int[] Targets;          // As of the block.
            public readonly int[] Errors;           // What the rows above left to the samples.
            public readonly InkOfRow Ink;
            public bool HasTargets;
            public ulong? LeftSeam, RightSeam;      // As of the flat tone, or null for a border without a seam.
            public int FirstFree, EndOfFree;        // The samples of the block that are not in a seam.

            public Row(int width)
            {
                Targets = new int[width];
                Errors = new int[width];
                Ink = new InkOfRow(width);
            }
        }

        // The reduction of a block. The rows have the numbers of the rows of the block, and the first row of the block below it has the next one.
        private sealed class Block
        {
            private const int NoInk = int.MinValue / 2;

            private readonly ColorantDiffusion diffusion;
            private readonly int[] targets;
            private readonly byte[] dots;
            private readonly Size size;
            private readonly Point place;
            private readonly InkOfRow[] solidAreas;             // The ink of the rows in them, or null for a block without the full tone.
            private readonly Func<int, FlatTone> getFlatTone;   // Of a target.
            private readonly int left, right, samplesOfDot;     // The first sample of the block in a row, and the sample after its last.
            private readonly Row[] rows;                        // The next row, the row and those above it, by the remainder of their number.
            private readonly Row below, nothing;                // The first row of the block below, and a row without samples.
            private readonly int[] errorsFromBelow;
            private readonly Row[] rowsAround;                  // Those around a row whose ink its dots count in, or null for another one.
            private readonly ulong[] inkAround;                 // Of these rows near a dot.

            public Block(ColorantDiffusion diffusion, int[] targets, Size size, Point place, byte[] dots, Func<int, FlatTone> getFlatTone)
            {
                this.diffusion = diffusion;
                this.targets = targets;
                this.size = size;
                this.place = place;
                this.dots = dots;
                this.getFlatTone = getFlatTone;
                samplesOfDot = diffusion.samplesOfDot;
                left = diffusion.margin;
                right = left + size.Width;

                int width = right + diffusion.margin;
                rows = Enumerable.Range(0, diffusion.areas.ReachDown + 2).Select(i => new Row(width)).ToArray();
                below = new Row(width);
                nothing = new Row(width);
                errorsFromBelow = new int[width];
                rowsAround = new Row[2 * diffusion.areas.ReachDown + 1];
                inkAround = new ulong[rowsAround.Length];
                solidAreas = FindSolidAreas();
            }

            // Reduce the block.
            // receiveErrors: gets for each row its number and the errors that its samples got from the row above, or null.
            public void Reduce(Action<int, ArraySegment<int>> receiveErrors = null)
            {
                Load(size.Height);
                MakeDots(size.Height);

                Load(0);
                for (int number = 0; number < size.Height; ++number) {
                    if (number < size.Height - 1)
                        Load(number + 1);
                    Row row = GetRow(number);
                    receiveErrors?.Invoke(number, new ArraySegment<int>(row.Errors, left, size.Width));
                    MakeDots(number);
                    for (int x = 0; x < size.Width; ++x)
                        dots[number * size.Width + x] = row.Ink.IsInked(left + x) ? (byte)1 : (byte)0;
                }
            }

            // Find where the full tone is solid. Returns the ink of each row there, or null for a block without the full tone.
            private InkOfRow[] FindSolidAreas()
            {
                int full = diffusion.FullTarget, width = size.Width, least = PixelsOfSolid * diffusion.model.RowsOfPixel, leastAcross = PixelsOfSolid * samplesOfDot;
                if (targets.AsSpan(0, width * size.Height).IndexOf(full) < 0)
                    return null;

                // The heights of the full tone at the samples of a row, and the row after its last one.
                InkOfRow[] found = new InkOfRow[size.Height];
                int[] heights = new int[width], ends = new int[width];
                for (int row = 0; row < size.Height; ++row) {
                    for (int x = 0; x < width; ++x) {
                        if (targets[row * width + x] != full) {
                            heights[x] = 0;
                        }
                        else if (row >= ends[x]) {
                            for (ends[x] = row + 1; ends[x] < size.Height && targets[ends[x] * width + x] == full; )
                                ++ends[x];
                            heights[x] = ends[x] - row + ((row == 0) ? least / 2 : 0) + ((ends[x] == size.Height) ? least / 2 : 0);
                        }
                    }
                    found[row] = new InkOfRow(width);
                    for (int start = 0, end; start < width; start = end + 1) {
                        for (end = start; end < width && heights[end] >= least; )
                            ++end;
                        if (end - start + ((start == 0) ? leastAcross / 2 : 0) + ((end == width) ? leastAcross / 2 : 0) >= leastAcross)
                            found[row].Add(start, end - start);
                    }
                }
                return found;
            }

            private Row GetRow(int number)
            {
                return (number == size.Height) ? below : rows[number % rows.Length];
            }

            private bool IsFirstOfItsBlock(int number)
            {
                return number == 0 || number == size.Height;
            }

            // Load a row. The first row of the block below is taken to have the samples of the last row of the block. The samples of solid areas have
            // ink and ask for nothing, as those of another method.
            private void Load(int number)
            {
                Row row = GetRow(number);
                Array.Clear(row.Errors);
                row.Ink.Clear();
                int rowOfTargets = Math.Min(number, size.Height - 1), start = rowOfTargets * size.Width;
                InkOfRow solid = solidAreas?[rowOfTargets];
                for (int x = 0; x < size.Width; ++x) {
                    bool hasInk = solid != null && solid.IsInked(x) || dots[start + x] != 0;
                    row.Targets[left + x] = hasInk ? 0 : targets[start + x];
                    if (hasInk)
                        row.Ink.Add(left + x, 1);
                }
                row.HasTargets = row.Targets.AsSpan(left, size.Width).IndexOfAnyExcept(0) >= 0;
                row.LeftSeam = FindSeam(row, number, left, left);
                row.RightSeam = FindSeam(row, number, right, right - diffusion.samplesBesideSeam);
                row.FirstFree = (row.LeftSeam != null) ? left + diffusion.samplesOfSeam : left;
                row.EndOfFree = (row.RightSeam != null) ? right - diffusion.samplesOfSeam : right;
            }

            // Find the seam of a row at a border, or null when the tone does not go on beside the border.
            // border: the first sample to the right of the border.
            // nearest: the first of the samples whose tone is that of the seam.
            private ulong? FindSeam(Row row, int number, int border, int nearest)
            {
                int target = row.Targets[nearest];
                if (target == 0 || size.Width < 2 * diffusion.samplesBesideSeam || row.Targets.AsSpan(nearest, diffusion.samplesBesideSeam).IndexOfAnyExcept(target) >= 0)
                    return null;
                ulong[] seam = getFlatTone(target).Seam;
                return seam?[(uint)(place.Y + number + 7 * (place.X + border - left) + (int)(diffusion.phase >> 20)) % (uint)seam.Length];
            }

            private bool IsInBlock(int x)
            {
                return x >= left && x < right;
            }

            // Does the method decide about the ink of a sample? The samples of the seams have the ink of a flat tone.
            private static bool IsFree(Row row, int x)
            {
                return x >= row.FirstFree && x < row.EndOfFree && row.Targets[x] > 0 && !row.Ink.IsInked(x);
            }

            // Make the dots of a row, and give its errors on.
            //
            // The dots of the first row of a block depend on the row alone. The row above it, of another block, is taken to cover a part of them and to
            // give errors as in a flat tone. The block above takes what is different: that part, and half of the errors that leave the row.
            private void MakeDots(int number)
            {
                Row row = GetRow(number);
                if (!row.HasTargets)
                    return;

                bool isFirst = IsFirstOfItsBlock(number), isBelow = number == size.Height;
                for (int i = 0; i < rowsAround.Length; ++i) {
                    int other = number - diffusion.areas.ReachDown + i;
                    rowsAround[i] = (other == number || !isFirst && (other >= 0 && other < number || other == size.Height)) ? GetRow(other) : null;
                }
                int[] targetsOfRow = row.Targets, errors = row.Errors;
                Row next = (number < size.Height - 1) ? GetRow(number + 1) : nothing;
                if (number == size.Height - 1) {
                    for (int x = left; x < right; ++x)
                        errors[x] += errorsFromBelow[x];
                }
                InkSeam(row, number, row.LeftSeam, left);
                InkSeam(row, number, row.RightSeam, right);

                int step = (number % 2 == 0 || isBelow) ? 1 : -1, last = NoInk, ahead = 0, startOfRun = NoInk;
                for (int x = (step > 0) ? left : right - 1; IsInBlock(x); x += step) {
                    int target = targetsOfRow[x];
                    if (row.Ink.IsInked(x))
                        last = x;
                    if (target == 0) {
                        ahead = 0;
                        startOfRun = NoInk;
                        continue;
                    }
                    if (startOfRun == NoInk)
                        startOfRun = x;

                    int error = target + errors[x] + ahead, meanError = 0;
                    if (isFirst) {
                        // The errors vary, so that the dots along the row are not all in the same rows from there on.
                        FlatTone tone = getFlatTone(target);
                        meanError = tone.MeanError;
                        int errorFromAbove = meanError + diffusion.FindVariation(tone.LargestDifference, place.X + x - left, place.Y + number, 0);
                        error += errorFromAbove;
                        if (isBelow)
                            errorsFromBelow[x] -= errorFromAbove;
                    }
                    if (IsFree(row, x))
                        error -= MakeDot(row, number, x, step, error, ref last);

                    // The error goes on.
                    bool goesOn = targetsOfRow[x + step] > 0;
                    ahead = goesOn ? error * diffusion.errorAlong >> BitsOfPart : 0;
                    int rest = error - ahead;
                    if (isFirst) {
                        int toBlockAbove = (rest - meanError) / 2;
                        rest -= toBlockAbove;
                        if (isBelow) {
                            errorsFromBelow[x] += toBlockAbove;
                            continue;
                        }
                    }
                    if (!GiveToNextRow(next, x, step, rest)) {
                        // Below the row, nothing takes the error: it stays in the row.
                        if (goesOn)
                            ahead += rest;
                        else
                            GiveBack(next, x, startOfRun, step, rest);
                    }
                }
            }

            // Give an error to the samples of the next row near a sample. Returns false when none of them takes it.
            private static bool GiveToNextRow(Row next, int x, int step, int error)
            {
                int takers = ((next.Targets[x - step] > 0) ? 1 : 0) | ((next.Targets[x] > 0) ? 2 : 0) | ((next.Targets[x + step] > 0) ? 4 : 0);
                if (takers == 0)
                    return false;

                (int partAgainst, int partAlong) = partsOfNextRow[takers];
                int against = error * partAgainst >> BitsOfPart, along = error * partAlong >> BitsOfPart;
                next.Errors[x - step] += against;
                next.Errors[x + step] += along;
                next.Errors[x] += error - against - along;
                return true;
            }

            // Give the error at the end of a run of samples to the nearest sample below the run. An error at the end of a shape is lost.
            private static void GiveBack(Row next, int end, int start, int step, int error)
            {
                for (int x = end; x != start - step; x -= step) {
                    if (next.Targets[x] > 0) {
                        next.Errors[x] += error;
                        return;
                    }
                }
            }

            // Make a dot when enough is asked for at a sample, or go on with the ink before it. Returns the area that is taken from the error.
            // row, number: the row and its number.
            // step: the direction of the row, 1 to the right or -1 to the left.
            // error: what the sample and those before it ask for beyond what they got.
            // last: the last inked sample before the sample, or NoInk. Gets that of the dot.
            private int MakeDot(Row row, int number, int x, int step, int error, ref int last)
            {
                // A new dot has all its samples. At the end of a run, it goes back over blank samples. Ink goes on by one sample.
                int first = x, end = x, sum = row.Targets[x], samples = 1;
                if (last != x - step) {
                    for (; samples < samplesOfDot && IsFree(row, end + step); ++samples)
                        sum += row.Targets[end += step];
                    for (; samples < samplesOfDot && IsFree(row, first - step); ++samples)
                        sum += row.Targets[first -= step];
                    if (samples < samplesOfDot)
                        return 0;
                }
                int target = sum / samples, asked = 2 * error + sum - row.Targets[x] + diffusion.leads[target];
                if (asked <= 0)
                    return 0;

                // The ink goes on over a gap that is not wider than a dot.
                int startOfGap = last + step;
                if (Math.Abs(first - startOfGap) <= samplesOfDot) {
                    while (startOfGap != first && IsFree(row, startOfGap))
                        startOfGap += step;
                    if (startOfGap == first)
                        first = last + step;
                }

                int leftmost = Math.Min(first, end), covered = FindNewlyCoveredArea(row, leftmost, Math.Abs(end - first) + 1), overlap = FindOverlap(number, covered, target);
                int least = covered - overlap, largestVariation = diffusion.largestVariation;
                if (asked < least - largestVariation || asked < least + diffusion.FindVariation(largestVariation, place.X + x - left, place.Y + number, 1))
                    return 0;
                row.Ink.Add(leftmost, Math.Abs(end - first) + 1);
                last = end;
                if (number == size.Height)
                    errorsFromBelow[x] -= overlap;
                return covered - overlap;
            }

            // Find the area that new ink in the row that gets its dots covers on the side of the block. In the first row of a block it is what the ink of
            // the row covers alone.
            // first, samples: the new ink.
            private int FindNewlyCoveredArea(Row row, int first, int samples)
            {
                int reachAcross = diffusion.areas.ReachAcross;
                for (int i = 0; i < rowsAround.Length; ++i)
                    inkAround[i] = (rowsAround[i] != null) ? rowsAround[i].Ink.Get(first - reachAcross, samples + 2 * reachAcross) : 0;
                inkAround[diffusion.areas.ReachDown] &= ~(((1UL << samples) - 1) << reachAcross);

                // At a seam, the other block takes what the ink covers on its side.
                int from = (row.LeftSeam != null) ? Math.Max(left - first, -reachAcross) : -reachAcross;
                int to = (row.RightSeam != null) ? Math.Min(right - first, samples + reachAcross) : samples + reachAcross;
                return diffusion.FindNewlyCoveredArea(inkAround, samples, from, to);
            }

            // Find the part of what the ink of a row covers alone that the block above the row covers too, or 0 for a row that is not the first of its
            // block.
            // covered: what the ink covers.
            // target: what the samples ask for.
            private int FindOverlap(int number, int covered, int target)
            {
                return IsFirstOfItsBlock(number) ? (int)(covered * getFlatTone(target).Overlap) : 0;
            }

            // Ink a seam of a row, and take what it covers on the side of the block from the errors of the samples there.
            // seam: the seam, or null for none.
            // border: the first sample to the right of the border.
            private void InkSeam(Row row, int number, ulong? seam, int border)
            {
                if (seam == null)
                    return;
                int first = border - diffusion.samplesOfSeam, samples = 2 * diffusion.samplesOfSeam + samplesOfDot - 1;
                for (int i = 0; i < samples; ++i) {
                    int offset = (border == left) ? i : samples - 1 - i, nearest = Math.Clamp(first + offset, left, right - 1);
                    if ((seam.Value >> offset & 1) == 0)
                        continue;
                    int covered = FindNewlyCoveredArea(row, first + offset, 1), overlap = FindOverlap(number, covered, row.Targets[nearest]);
                    row.Errors[nearest] -= covered - overlap;
                    if (number == size.Height)
                        errorsFromBelow[nearest] -= overlap;
                    row.Ink.Add(first + offset, 1);
                }
            }
        }
    }
}
