using System;
using System.Linq;
using System.Numerics;

namespace PurplePen.MapModel
{
    // The ink of a row of samples, a bit to a sample. The samples beside the row are blank.
    internal sealed class InkOfRow
    {
        // The first sample is the lowest bit of the second word. The words around those of the row are for the samples beside it.
        private readonly ulong[] words;
        private readonly int width;

        // Each byte with its bits turned around.
        private static readonly byte[] turnedBytes = Enumerable.Range(0, 256).Select(bits => (byte)Enumerable.Range(0, 8).Sum(bit => (bits >> bit & 1) << (7 - bit))).ToArray();

        // Make a blank row.
        // width: the number of the samples.
        public InkOfRow(int width)
        {
            this.width = width;
            words = new ulong[(width + 63) / 64 + 3];
        }

        // Make a row of up to 64 samples from their ink, the first in the lowest bit.
        public InkOfRow(int width, ulong ink)
            : this(width)
        {
            words[1] = ink;
        }

        public void Clear()
        {
            Array.Clear(words);
        }

        public bool IsBlank
        {
            get { return !words.AsSpan().ContainsAnyExcept(0UL); }
        }

        public bool IsInked(int x)
        {
            return (words[(x >> 6) + 1] >> (x & 63) & 1) != 0;
        }

        // Ink some samples. The first can be up to 64 samples before the row, and the last as far after it.
        public void Add(int first, int samples)
        {
            for (int x = first; x < first + samples; ++x)
                words[(x >> 6) + 1] |= 1UL << (x & 63);
        }

        // Read the row from bits, one to a sample, the first sample in the high bit of the first byte. A bit of 1 inks its sample.
        public void Read(ReadOnlySpan<byte> bits)
        {
            Clear();
            for (int i = 0; i < (width + 7) / 8; ++i)
                words[i / 8 + 1] |= (ulong)turnedBytes[bits[i]] << (8 * (i % 8));
            if ((width & 63) != 0)
                words[(width >> 6) + 1] &= ulong.MaxValue >> (64 - (width & 63));
        }

        // Get the ink of up to 64 samples, the first in the lowest bit. The first can be up to 64 samples before the row.
        public ulong Get(int first, int samples)
        {
            int word = (first >> 6) + 1, shift = first & 63;
            ulong ink = words[word] >> shift;
            if (shift > 0)
                ink |= words[word + 1] << (64 - shift);
            return ink & ulong.MaxValue >> (64 - samples);
        }

        // Find the first inked or the first blank sample from a place in the row on. Returns the number of the samples when there is none.
        public int FindInk(int start)
        {
            return Find(start, 0);
        }

        public int FindBlank(int start)
        {
            return Find(start, ulong.MaxValue);
        }

        // others: the bits of the samples that are skipped.
        private int Find(int start, ulong others)
        {
            if (start >= width)
                return width;
            int word = start >> 6;
            ulong found = (words[word + 1] ^ others) & ulong.MaxValue << (start & 63);
            while (found == 0) {
                if (64 * ++word >= width)
                    return width;
                found = words[word + 1] ^ others;
            }
            return Math.Min(width, 64 * word + BitOperations.TrailingZeroCount(found));
        }
    }
}
