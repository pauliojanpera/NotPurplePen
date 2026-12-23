using System;
using System.Buffers.Binary;
using System.IO;
using System.Numerics;
using System.Text;

namespace PurplePen
{
    // An ICC profile of a printing condition, as src/Tools/PrintingConditionProfile makes it from the characterization data of
    // the printing condition: a table of the colors of CMYK values on paper, at equal steps of each process colorant. It does
    // not change after it is made.
    public sealed class CmykProfile
    {
        private const int ColorantCount = 4, CoordinateCount = 3;

        private readonly byte[] data;
        private readonly int steps;
        private readonly Vector3[] table;     // L*, a* and b* by the steps of cyan, magenta, yellow and black, of which black changes fastest.

        // Read a profile.
        // data: the profile. Its table A2B0 has straight curves, as the tool writes it.
        public CmykProfile(byte[] data)
        {
            this.data = data;

            // The illuminant is in the header, and the white of the paper in an XYZType (ICC.1, sections 7.2 and 10.31).
            Paper = CielabColor.FromXyz(ReadXyz(FindTag("wtpt").Slice(8)) / ReadXyz(data.AsSpan(68)));

            // A lut16Type: the numbers of the colorants, the coordinates and the steps, a matrix, the numbers of the entries of the
            // curves, the curves of the colorants, the table and the curves of the coordinates (ICC.1, section 10.10).
            ReadOnlySpan<byte> lut = FindTag("A2B0");
            const int entriesOfStraightCurve = 2;
            if (ReadSignature(lut) != "mft2" || lut[8] != ColorantCount || lut[9] != CoordinateCount || ReadUInt16(lut, 48) != entriesOfStraightCurve || ReadUInt16(lut, 50) != entriesOfStraightCurve)
                throw new InvalidDataException("The profile has no table of CIELAB values by cyan, magenta, yellow and black with straight curves.");

            steps = lut[10];
            ReadOnlySpan<byte> values = lut.Slice(52 + ColorantCount * entriesOfStraightCurve * sizeof(ushort));
            table = new Vector3[steps * steps * steps * steps];
            for (int i = 0; i < table.Length; ++i) {
                int offset = i * CoordinateCount * sizeof(ushort);
                table[i] = new Vector3(ReadUInt16(values, offset) * 100F / 0xFF00, ReadUInt16(values, offset + 2) / 256F - 128, ReadUInt16(values, offset + 4) / 256F - 128);
            }
        }

        // The color of the paper, relative to a white that reflects all the light.
        public CielabColor Paper { get; }

        // A copy of the profile, for a file that embeds it.
        public byte[] ToArray()
        {
            return (byte[])data.Clone();
        }

        // The color of a CMYK value on the paper, relative to the white of the paper: the values of the table around it, interpolated
        // linearly in each process colorant.
        // cyan, magenta, yellow, black: the shares of the process colorants, from 0 to 1.
        public CielabColor GetColor(float cyan, float magenta, float yellow, float black)
        {
            ReadOnlySpan<float> shares = stackalloc float[] { cyan, magenta, yellow, black };
            Span<int> lowerSteps = stackalloc int[ColorantCount];
            Span<float> fractions = stackalloc float[ColorantCount];
            for (int i = 0; i < ColorantCount; ++i) {
                float place = shares[i] * (steps - 1);
                lowerSteps[i] = Math.Min((int)place, steps - 2);
                fractions[i] = place - lowerSteps[i];
            }

            // The colors at the corners of the cell of the table, by the bits of the colorants whose upper step they have, of which
            // black is the lowest.
            Span<Vector3> colors = stackalloc Vector3[1 << ColorantCount];
            for (int corner = 0; corner < colors.Length; ++corner) {
                int index = 0;
                for (int i = 0; i < ColorantCount; ++i)
                    index = index * steps + lowerSteps[i] + (corner >> (ColorantCount - 1 - i) & 1);
                colors[corner] = table[index];
            }

            for (int i = ColorantCount - 1; i >= 0; --i) {
                for (int corner = 0; corner < 1 << i; ++corner)
                    colors[corner] = Vector3.Lerp(colors[2 * corner], colors[2 * corner + 1], fractions[i]);
            }
            return new CielabColor(colors[0].X, colors[0].Y, colors[0].Z);
        }

        // The data of a tag.
        // signature: the signature of the tag.
        private ReadOnlySpan<byte> FindTag(string signature)
        {
            const int tableOffset = 128, entrySize = 12;
            int count = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(tableOffset));
            for (int i = 0; i < count; ++i) {
                ReadOnlySpan<byte> entry = data.AsSpan(tableOffset + sizeof(int) + i * entrySize, entrySize);
                if (ReadSignature(entry) == signature)
                    return data.AsSpan(BinaryPrimitives.ReadInt32BigEndian(entry.Slice(4)), BinaryPrimitives.ReadInt32BigEndian(entry.Slice(8)));
            }
            throw new InvalidDataException("The profile has no tag " + signature + ".");
        }

        private static string ReadSignature(ReadOnlySpan<byte> bytes)
        {
            return Encoding.ASCII.GetString(bytes.Slice(0, 4));
        }

        private static int ReadUInt16(ReadOnlySpan<byte> bytes, int offset)
        {
            return BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(offset));
        }

        // The tristimulus values of an XYZNumber: X, Y and Z, each with 16 bits after the binary point.
        private static Vector3 ReadXyz(ReadOnlySpan<byte> bytes)
        {
            return new Vector3(BinaryPrimitives.ReadInt32BigEndian(bytes), BinaryPrimitives.ReadInt32BigEndian(bytes.Slice(4)), BinaryPrimitives.ReadInt32BigEndian(bytes.Slice(8))) / 65536;
        }
    }
}
