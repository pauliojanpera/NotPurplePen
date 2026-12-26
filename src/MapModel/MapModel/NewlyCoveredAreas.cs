using System;
using System.Numerics;
using System.Threading;

namespace PurplePen.MapModel
{
    // The areas of the paper that ink of a colorant newly covers beside other ink, as its spread model calculates them. The same ink is at many
    // places of a page, so the areas are kept. Several threads can use them at the same time.
    internal sealed class NewlyCoveredAreas
    {
        // The bits of the place of an area among those that are kept, and those of the area.
        private const int BitsOfPlace = 18, BitsOfArea = 16;

        private readonly SpreadModel model;

        // By the low bits of a hash of the ink. A word has the high bits of the hash, and the area in place of the low ones.
        private readonly ulong[] kept = new ulong[1 << BitsOfPlace];

        // Make the areas.
        // model: the spread model of the colorant.
        // mostSamples: the most samples that new ink can have, up to 32.
        public NewlyCoveredAreas(SpreadModel model, int mostSamples)
        {
            this.model = model;
            ReachAcross = Math.Min(2 * model.SamplesAround, (64 - mostSamples) / 2);
            ReachDown = 2 * model.RowsAround;
        }

        // The samples on each side of the new ink, and the rows above and below it, whose ink tells how much it covers: the new ink is in the windows of
        // the nearer half of them.
        public int ReachAcross { get; }
        public int ReachDown { get; }

        // Find the area that new ink in a row covers of the paper that the other ink leaves blank, in cells of a strip.
        // ink: the other ink of the rows from ReachDown above the row to as far below it. Each word has the samples from ReachAcross before the
        // new ink to as far after it, the first in the lowest bit.
        // samples: the samples of the new ink.
        // from, to: the part of the paper that counts, between two borders of samples from the first sample of the new ink. It is at most as wide
        // as the ink of a word.
        public int Find(ReadOnlySpan<ulong> ink, int samples, int from, int to)
        {
            const ulong bitsOfArea = (1UL << BitsOfArea) - 1;
            ulong hash = ((ulong)(byte)samples << 16 | (ulong)(byte)from << 8 | (byte)to) * 0x9E3779B97F4A7C15, factor = 0xD6E8FEB86659FD93;
            foreach (ulong inkOfRow in ink) {
                hash += inkOfRow * factor;
                factor = factor * 0xBF58476D1CE4E5B9 | 1;
            }
            hash = (hash ^ hash >> 32) * 0x94D049BB133111EB;
            hash ^= hash >> 32;

            ref ulong place = ref kept[(int)(hash & ((1UL << BitsOfPlace) - 1))];
            ulong found = Volatile.Read(ref place);
            if ((found & ~bitsOfArea) != (hash & ~bitsOfArea)) {
                found = hash & ~bitsOfArea | (uint)Calculate(ink, samples, from, to);
                Volatile.Write(ref place, found);
            }
            return (int)(found & bitsOfArea);
        }

        private int Calculate(ReadOnlySpan<ulong> ink, int samples, int from, int to)
        {
            int width = samples + 2 * ReachAcross;
            InkOfRow[] rows = new InkOfRow[ink.Length];
            for (int row = 0; row < rows.Length; ++row)
                rows[row] = (ink[row] != 0) ? new InkOfRow(width, ink[row]) : null;
            int before = CountCovered(rows, width, ReachAcross + from, ReachAcross + to);
            rows[ReachDown] = new InkOfRow(width, ink[ReachDown] | ((1UL << samples) - 1) << ReachAcross);
            return Math.Max(0, CountCovered(rows, width, ReachAcross + from, ReachAcross + to) - before);
        }

        // Count the cells that the colorant covers near new ink.
        // rows: the ink of the rows, as in Find.
        // width: the number of the samples of a row.
        // from, to: the first of the samples whose cells count, and the one after the last.
        private int CountCovered(ReadOnlySpan<InkOfRow> rows, int width, int from, int to)
        {
            Span<ulong> covered = stackalloc ulong[width];
            int count = 0;
            for (int above = 0; above <= 2 * model.RowsAround; ++above) {
                model.Cover(rows.Slice(above, 2 * model.RowsAround + 1), covered);
                for (int x = from; x < to; ++x)
                    count += BitOperations.PopCount(covered[x]);
            }
            return count;
        }
    }
}
