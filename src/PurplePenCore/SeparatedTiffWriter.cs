using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace PurplePen
{
    // Writes a classic TIFF of the colorant separations of the process colorants C, M, Y and K, 1 bit to a sample:
    // PhotometricInterpretation 5 (separated), InkSet 1 (CMYK), PlanarConfiguration 2 (a plane to each colorant), in strips
    // compressed with Deflate (Compression 8). The print queue of orienteering-tools takes such a TIFF at 1200 × 600 samples to
    // an inch, and its printer host prints it as it is. A bit of 1 inks its sample.
    public sealed class SeparatedTiffWriter
    {
        public const int Planes = 4;
        public const int RowsPerStrip = 64;

        private const ushort Short = 3, Long = 4, Rational = 5, Ascii = 2;

        private readonly int width, height, bytesPerRow, samplesPerInchAcross, samplesPerInchDown;
        private readonly List<byte[]>[] strips = new List<byte[]>[Planes];
        private readonly MemoryStream[] stripRows = new MemoryStream[Planes];
        private readonly int[] rowsWritten = new int[Planes];

        // Begin a TIFF of width × height samples.
        // samplesPerInchAcross, samplesPerInchDown: the samples to an inch, which the TIFF tells.
        public SeparatedTiffWriter(int width, int height, int samplesPerInchAcross, int samplesPerInchDown)
        {
            if (width <= 0 || height <= 0)
                throw new ArgumentException("A TIFF has at least one sample.");

            this.width = width;
            this.height = height;
            this.samplesPerInchAcross = samplesPerInchAcross;
            this.samplesPerInchDown = samplesPerInchDown;
            this.bytesPerRow = (width + 7) / 8;
            for (int plane = 0; plane < Planes; ++plane) {
                strips[plane] = new List<byte[]>();
                stripRows[plane] = new MemoryStream();
            }
        }

        public int Width
        {
            get { return width; }
        }

        public int Height
        {
            get { return height; }
        }

        // Add the next row of a plane: the bits of its samples, the first sample in the high bit of the first byte.
        // plane: 0 for C, 1 for M, 2 for Y and 3 for K.
        public void WriteRow(int plane, byte[] bits)
        {
            if (rowsWritten[plane] == height)
                throw new InvalidOperationException("Plane " + plane + " has all its rows.");

            stripRows[plane].Write(bits, 0, bytesPerRow);
            ++rowsWritten[plane];
            if (rowsWritten[plane] % RowsPerStrip == 0 || rowsWritten[plane] == height)
                strips[plane].Add(TakeStrip(plane));
        }

        // The rows of a plane since its last strip, compressed with Deflate.
        private byte[] TakeStrip(int plane)
        {
            MemoryStream compressed = new MemoryStream();
            using (ZLibStream zlib = new ZLibStream(compressed, CompressionLevel.Optimal, true)) {
                stripRows[plane].Position = 0;
                stripRows[plane].CopyTo(zlib);
            }
            stripRows[plane].SetLength(0);
            return compressed.ToArray();
        }

        // Write the TIFF, once each plane has all its rows.
        public void Save(Stream stream)
        {
            if (rowsWritten.Any(rows => rows != height))
                throw new InvalidOperationException("Each plane of the TIFF has " + height + " rows.");

            byte[][] allStrips = strips.SelectMany(planeStrips => planeStrips).ToArray();
            byte[] software = Encoding.ASCII.GetBytes("NotPurplePen\0");

            // The file: the header, the strips, the image file directory, and the values that do not fit in it.
            long offset = 8;
            var stripOffsets = new uint[allStrips.Length];
            for (int i = 0; i < allStrips.Length; ++i) {
                stripOffsets[i] = checked((uint)offset);
                offset += allStrips[i].Length;
            }
            offset += offset % 2;
            long directoryOffset = offset;
            const int entries = 16;
            offset += 2 + 12 * entries + 4;
            long bitsPerSampleOffset = offset;
            offset += 2 * Planes;
            long xResolutionOffset = offset;
            offset += 8;
            long yResolutionOffset = offset;
            offset += 8;
            long stripOffsetsOffset = offset;
            offset += 4 * allStrips.Length;
            long stripByteCountsOffset = offset;
            offset += 4 * allStrips.Length;
            long softwareOffset = offset;

            using (BinaryWriter writer = new BinaryWriter(stream, Encoding.ASCII, true)) {
                writer.Write((byte)'I');
                writer.Write((byte)'I');
                writer.Write((ushort)42);
                writer.Write(checked((uint)directoryOffset));
                foreach (byte[] strip in allStrips)
                    writer.Write(strip);
                if (writer.BaseStream.Position % 2 != 0)
                    writer.Write((byte)0);

                writer.Write((ushort)entries);
                WriteEntry(writer, 256, Long, 1, (uint)width);                                   // ImageWidth
                WriteEntry(writer, 257, Long, 1, (uint)height);                                  // ImageLength
                WriteEntry(writer, 258, Short, Planes, (uint)bitsPerSampleOffset);               // BitsPerSample
                WriteEntry(writer, 259, Short, 1, 8);                                            // Compression: Deflate
                WriteEntry(writer, 262, Short, 1, 5);                                            // PhotometricInterpretation: separated
                WriteEntry(writer, 273, Long, (uint)allStrips.Length, (uint)stripOffsetsOffset); // StripOffsets
                WriteEntry(writer, 277, Short, 1, Planes);                                       // SamplesPerPixel
                WriteEntry(writer, 278, Long, 1, RowsPerStrip);                                  // RowsPerStrip
                WriteEntry(writer, 279, Long, (uint)allStrips.Length, (uint)stripByteCountsOffset); // StripByteCounts
                WriteEntry(writer, 282, Rational, 1, (uint)xResolutionOffset);                   // XResolution
                WriteEntry(writer, 283, Rational, 1, (uint)yResolutionOffset);                   // YResolution
                WriteEntry(writer, 284, Short, 1, 2);                                            // PlanarConfiguration: planes
                WriteEntry(writer, 296, Short, 1, 2);                                            // ResolutionUnit: inch
                WriteEntry(writer, 305, Ascii, (uint)software.Length, (uint)softwareOffset);     // Software
                WriteEntry(writer, 332, Short, 1, 1);                                            // InkSet: CMYK
                WriteEntry(writer, 334, Short, 1, Planes);                                       // NumberOfInks
                writer.Write((uint)0);

                for (int plane = 0; plane < Planes; ++plane)
                    writer.Write((ushort)1);
                writer.Write((uint)samplesPerInchAcross);
                writer.Write((uint)1);
                writer.Write((uint)samplesPerInchDown);
                writer.Write((uint)1);
                foreach (uint stripOffset in stripOffsets)
                    writer.Write(stripOffset);
                foreach (byte[] strip in allStrips)
                    writer.Write((uint)strip.Length);
                writer.Write(software);
            }
        }

        // An entry of the image file directory. A value of one SHORT or LONG is in the entry, and other values are at
        // the offset that the entry gives.
        private static void WriteEntry(BinaryWriter writer, ushort tag, ushort type, uint count, uint valueOrOffset)
        {
            writer.Write(tag);
            writer.Write(type);
            writer.Write(count);
            if (count == 1 && type == Short) {
                writer.Write((ushort)valueOrOffset);
                writer.Write((ushort)0);
            }
            else {
                writer.Write(valueOrOffset);
            }
        }
    }
}
