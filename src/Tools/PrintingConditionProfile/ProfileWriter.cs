using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;

namespace PurplePen.PrintingConditionProfile
{
    // Writes an ICC profile of version 2 (ICC.1:2001-04) of a printing condition: the table from CMYK values to CIELAB values
    // relative to the paper, and the tags that a reader needs to use it.
    internal static class ProfileWriter
    {
        private const int HeaderSize = 128;

        private static readonly Vector3 d50 = new Vector3(0.9642F, 1, 0.8249F);

        // name: the name of the printing condition in the characterization data registry of the ICC.
        // date: the date of the characterization data.
        // paper: the color of the paper, relative to a white that reflects all the light.
        // steps: the steps of the table along each colorant.
        // table: the colors by the steps of cyan, magenta, yellow and black, of which black changes fastest.
        public static byte[] Write(string name, DateTime date, CielabColor paper, int steps, IReadOnlyCollection<CielabColor> table)
        {
            (string Signature, byte[] Data)[] tags = {
                ("desc", MakeDescription(name)),
                ("cprt", MakeText("No copyright, use freely")),
                ("targ", MakeText("ICCHDAT " + name)),       // The characterization data, by their name in the registry (ICC.1, section 9.2.14).
                ("wtpt", Concatenate(MakeSignature("XYZ "), new byte[4], MakeXyz(paper.ToXyz() * d50))),
                ("A2B0", MakeTable(steps, table)),
            };

            using (MemoryStream tagTable = new MemoryStream())
            using (MemoryStream tagData = new MemoryStream()) {
                tagTable.Write(MakeUInt32(tags.Length));
                int firstOffset = HeaderSize + 4 + 12 * tags.Length;
                foreach ((string signature, byte[] data) in tags) {
                    tagTable.Write(MakeSignature(signature));
                    tagTable.Write(MakeUInt32(firstOffset + (int)tagData.Position));
                    tagTable.Write(MakeUInt32(data.Length));
                    tagData.Write(data);
                    tagData.Write(new byte[(4 - data.Length % 4) % 4]);
                }
                return Concatenate(MakeHeader(firstOffset + (int)tagData.Length, date), tagTable.ToArray(), tagData.ToArray());
            }
        }

        // The header of an output profile whose rendering intent is relative colorimetric.
        private static byte[] MakeHeader(int size, DateTime date)
        {
            return Concatenate(MakeUInt32(size), new byte[4], MakeUInt32(0x02400000), MakeSignature("prtrCMYKLab "),
                               Concatenate(new[] { date.Year, date.Month, date.Day, date.Hour, date.Minute, date.Second }.Select(MakeUInt16).ToArray()),
                               MakeSignature("acsp"), new byte[24], MakeUInt32(1), MakeXyz(d50), new byte[48]);
        }

        // A textDescriptionType with no other text than the ASCII one.
        private static byte[] MakeDescription(string text)
        {
            return Concatenate(MakeSignature("desc"), new byte[4], MakeUInt32(text.Length + 1), Encoding.ASCII.GetBytes(text + "\0"), new byte[78]);
        }

        private static byte[] MakeText(string text)
        {
            return Concatenate(MakeSignature("text"), new byte[4], Encoding.ASCII.GetBytes(text + "\0"));
        }

        // A lut16Type with straight curves and the encoding of CIELAB of version 2.
        private static byte[] MakeTable(int steps, IEnumerable<CielabColor> table)
        {
            byte[] identity = Concatenate(Enumerable.Range(0, 9).Select(i => MakeFixed((i % 4 == 0) ? 1 : 0)).ToArray());
            byte[] MakeStraightCurves(int count) => Concatenate(Enumerable.Repeat(Concatenate(MakeUInt16(0), MakeUInt16(ushort.MaxValue)), count).ToArray());
            byte[] values = Concatenate(table.SelectMany(color => new[] {
                MakeUInt16((int)Math.Round(color.L * 0xFF00 / 100)), MakeUInt16((int)Math.Round((color.A + 128) * 256)), MakeUInt16((int)Math.Round((color.B + 128) * 256)),
            }).ToArray());
            return Concatenate(MakeSignature("mft2"), new byte[4], new byte[] { 4, 3, (byte)steps, 0 }, identity, MakeUInt16(2), MakeUInt16(2), MakeStraightCurves(4), values, MakeStraightCurves(3));
        }

        private static byte[] MakeXyz(Vector3 xyz)
        {
            return Concatenate(MakeFixed(xyz.X), MakeFixed(xyz.Y), MakeFixed(xyz.Z));
        }

        // A number with 16 bits after the binary point (s15Fixed16Number).
        private static byte[] MakeFixed(float number)
        {
            return MakeUInt32((int)Math.Round(number * 65536));
        }

        private static byte[] MakeUInt32(int number)
        {
            byte[] bytes = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(bytes, number);
            return bytes;
        }

        private static byte[] MakeUInt16(int number)
        {
            byte[] bytes = new byte[2];
            BinaryPrimitives.WriteUInt16BigEndian(bytes, checked((ushort)number));
            return bytes;
        }

        private static byte[] MakeSignature(string signature)
        {
            return Encoding.ASCII.GetBytes(signature);
        }

        private static byte[] Concatenate(params byte[][] parts)
        {
            return parts.SelectMany(part => part).ToArray();
        }
    }
}
