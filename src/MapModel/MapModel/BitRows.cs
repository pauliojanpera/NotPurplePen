using System;
using System.Buffers.Binary;
using System.Runtime.Intrinsics;

namespace PurplePen.MapModel
{
    // Rows of samples of 1 bit, as a row of a TIFF of 1 bit holds them: the first sample in the high bit of the first byte. A bit of 1 inks its
    // sample.
    internal static class BitRows
    {
        // Set the bits of the samples whose value is at least their threshold, and clear the others.
        // values, thresholds: the values and the thresholds of the samples.
        // bits: gets the bits.
        public static void Reduce(ReadOnlySpan<byte> values, ReadOnlySpan<byte> thresholds, Span<byte> bits)
        {
            // The first of eight samples has the high bit of their byte.
            Vector128<byte> lastOfEightFirst = Vector128.Create((byte)7, 6, 5, 4, 3, 2, 1, 0, 15, 14, 13, 12, 11, 10, 9, 8);
            int x = 0;
            for (; x <= values.Length - Vector128<byte>.Count; x += Vector128<byte>.Count) {
                Vector128<byte> isInked = Vector128.GreaterThanOrEqual(Vector128.Create(values.Slice(x)), Vector128.Create(thresholds.Slice(x)));
                uint bitsOfSamples = Vector128.Shuffle(isInked, lastOfEightFirst).ExtractMostSignificantBits();
                bits[x >> 3] = (byte)bitsOfSamples;
                bits[(x >> 3) + 1] = (byte)(bitsOfSamples >> 8);
            }
            bits.Slice(x >> 3).Clear();
            for (; x < values.Length; ++x) {
                if (values[x] >= thresholds[x])
                    bits[x >> 3] |= (byte)(0x80 >> (x & 7));
            }
        }

        // Set the bits of samples that are inked, and leave the others as they are.
        // dots: 1 for each inked sample, and 0 for the others.
        // bits: the bits of a row.
        // first: the place of the first of the samples in the row.
        public static void Ink(ReadOnlySpan<byte> dots, Span<byte> bits, int first)
        {
            int x = 0, shift = first & 7;
            for (; x <= dots.Length - 8; x += 8) {
                // The product gathers the low bits of the eight bytes in its highest byte, that of the first byte in the high bit.
                ulong eight = BinaryPrimitives.ReadUInt64LittleEndian(dots.Slice(x)) * 0x8040201008040201 >> 56;
                int at = (first + x) >> 3;
                bits[at] |= (byte)(eight >> shift);
                if (shift > 0)
                    bits[at + 1] |= (byte)(eight << (8 - shift));
            }
            for (; x < dots.Length; ++x) {
                if (dots[x] != 0)
                    bits[(first + x) >> 3] |= (byte)(0x80 >> ((first + x) & 7));
            }
        }

        // Read samples from the bits of a row.
        // bits: the bits.
        // first: the place of the first of the samples in the row.
        // dots: gets 1 for each inked sample, and 0 for the others.
        public static void Read(ReadOnlySpan<byte> bits, int first, Span<byte> dots)
        {
            for (int x = 0; x < dots.Length; ++x)
                dots[x] = (byte)(bits[(first + x) >> 3] >> (7 - ((first + x) & 7)) & 1);
        }

        // Copy samples of a row to a row of their own.
        // bits: the bits of the row.
        // first, count: the place of the first of the samples in the row, and their number.
        public static byte[] Copy(ReadOnlySpan<byte> bits, int first, int count)
        {
            byte[] copy = new byte[(count + 7) / 8];
            int shift = first & 7;
            bits = bits.Slice(first >> 3);
            for (int i = 0; i < copy.Length; ++i)
                copy[i] = (byte)(bits[i] << shift | ((shift > 0 && i + 1 < bits.Length) ? bits[i + 1] >> (8 - shift) : 0));
            if (count % 8 != 0)
                copy[copy.Length - 1] &= (byte)(0xFF00 >> (count % 8));
            return copy;
        }
    }
}
