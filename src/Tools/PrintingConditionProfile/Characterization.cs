using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace PurplePen.PrintingConditionProfile
{
    // A measured patch of a test chart: the shares of cyan, magenta, yellow and black, from 0 to 1, and the color of the print.
    internal sealed record Patch(float[] Shares, CielabColor Color)
    {
        public bool IsPaper => Shares.All(share => share == 0);
    }

    // The characterization data of a printing condition: the patches of a test chart, printed and measured.
    internal sealed class Characterization
    {
        private static readonly string[] fieldNames = { "CMYK_C", "CMYK_M", "CMYK_Y", "CMYK_K", "LAB_L", "LAB_A", "LAB_B" };

        // The name of the printing condition, for example FOGRA51.
        public string Name { get; private init; }

        // When the data were made.
        public DateTime Date { get; private init; }

        // The patches, in the order of the file.
        public IReadOnlyList<Patch> Patches { get; private init; }

        // The color of the paper, relative to a white that reflects all the light.
        public CielabColor Paper => Patches.First(patch => patch.IsPaper).Color;

        // Read the data from a file in the text format of ISO 28178, whose fields are separated by white space.
        // path: the path of the file.
        public static Characterization Read(string path)
        {
            string[][] lines = File.ReadLines(path).Select(line => line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)).Where(fields => fields.Length > 0).ToArray();
            string[] formats = ReadSection("DATA_FORMAT").SelectMany(fields => fields).ToArray();
            int[] columns = Array.ConvertAll(fieldNames, name => Array.IndexOf(formats, name));

            return new Characterization {
                Name = ReadText("FILE_DESCRIPTOR"),
                Date = DateTime.Parse(ReadText("CREATED"), CultureInfo.InvariantCulture),
                Patches = ReadSection("DATA").Select(fields => {
                    float[] values = Array.ConvertAll(columns, column => float.Parse(fields[column], CultureInfo.InvariantCulture));
                    return new Patch(values.Take(4).Select(percentage => percentage / 100).ToArray(), new CielabColor(values[4], values[5], values[6]));
                }).ToArray(),
            };

            string ReadText(string keyword) => File.ReadLines(path).First(line => line.StartsWith(keyword, StringComparison.Ordinal)).Split('"')[1];
            IEnumerable<string[]> ReadSection(string name) => lines.SkipWhile(fields => fields[0] != "BEGIN_" + name).Skip(1).TakeWhile(fields => fields[0] != "END_" + name);
        }
    }
}
