using System;
using System.IO;
using System.Linq;

namespace PurplePen.PrintingConditionProfile
{
    // Makes the ICC profile of a printing condition from its characterization data, and tells how much the profile differs from
    // each measured patch. README.md tells how to run it.
    internal static class Program
    {
        // The steps of the table along each colorant, and the largest difference to a patch that is accepted, as ΔE2000.
        private const int Steps = 7;
        private const double LargestAcceptedDifference = 1;

        private static int Main(string[] args)
        {
            if (args.Length != 2) {
                Console.Error.WriteLine("usage: PrintingConditionProfile <characterization data> <profile>");
                return 2;
            }

            Characterization characterization = Characterization.Read(args[0]);
            CielabColor[] colors = characterization.Patches.Select(patch => CielabColor.FromXyz(patch.Color.ToXyz() / characterization.Paper.ToXyz())).ToArray();
            TableFit fit = new TableFit(Steps, characterization.Patches);
            double[][] coordinates = new Func<CielabColor, double>[] { color => color.L, color => color.A, color => color.B }
                .Select(coordinate => fit.Solve(Array.ConvertAll(colors, color => coordinate(color)))).ToArray();
            CielabColor[] table = Enumerable.Range(0, coordinates[0].Length)
                .Select(i => new CielabColor((float)coordinates[0][i], (float)coordinates[1][i], (float)coordinates[2][i])).ToArray();
            table[0] = new CielabColor(100, 0, 0);      // The paper is white.

            byte[] data = ProfileWriter.Write(characterization.Name, characterization.Date, characterization.Paper, Steps, table);
            File.WriteAllBytes(args[1], data);
            return ReportDifferences(characterization, new CmykProfile(data)) <= LargestAcceptedDifference ? 0 : 1;
        }

        // Print the difference of the profile to each patch, and return the largest one.
        private static double ReportDifferences(Characterization characterization, CmykProfile profile)
        {
            double[] differences = characterization.Patches.Select(patch => {
                float[] shares = patch.Shares;
                CielabColor color = CielabColor.FromXyz(profile.GetColor(shares[0], shares[1], shares[2], shares[3]).ToXyz() * profile.Paper.ToXyz());
                double difference = color.GetDifference(patch.Color);
                Console.WriteLine(FormattableString.Invariant($"{string.Join(" ", shares.Select(share => Math.Round(share * 100)))}: measured {Describe(patch.Color)}, profile {Describe(color)}, difference {difference:F2}"));
                return difference;
            }).ToArray();

            Console.WriteLine(FormattableString.Invariant($"{differences.Length} patches: mean difference {differences.Average():F3}, largest {differences.Max():F2} ΔE2000"));
            return differences.Max();

            static string Describe(CielabColor color) => FormattableString.Invariant($"({color.L:F2}, {color.A:F2}, {color.B:F2})");
        }
    }
}
