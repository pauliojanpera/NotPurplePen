using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;

// The trace of the union of a group by halves: it takes the outlines of a palette cutter as PaletteCutter.Union takes
// them, groups them by their connected bounds, and unites the largest group as UniteOrKeep does. It checks the result of
// each step against the outlines that the step covers, and saves the operands of each wrong step whose operands are
// right, the step that makes the union wrong.
//   unite <map> <separation index> <cutter index> <results folder> halves [samples per mm]
public static class Halves
{
    static readonly MethodInfo isShort = typeof(PaletteCutter).GetMethod("IsShortStrokedPath", BindingFlags.NonPublic | BindingFlags.Static);
    static readonly MethodInfo connect = typeof(PaletteCutter).GetMethod("Connect", BindingFlags.NonPublic | BindingFlags.Static);

    static Skia_PathGeometry geometry;
    static string results;
    static float samplesPerMm;
    static int saved;
    static Dictionary<string, int> outcomes = new Dictionary<string, int>();

    public static int Run(PaletteCutter cutter, Skia_PathGeometry pathGeometry, string resultsFolder, float samples)
    {
        geometry = pathGeometry;
        results = resultsFolder;
        samplesPerMm = samples;
        Directory.CreateDirectory(results);

        List<FilledPath> largest = LargestGroup(cutter, geometry);
        Stopwatch watch = Stopwatch.StartNew();
        IReadOnlyList<GraphicsPathPart> union = UniteOrKeep(largest, "");
        Console.WriteLine($"united by halves in {watch.Elapsed.TotalSeconds:F1} s");
        foreach (KeyValuePair<string, int> outcome in outcomes.OrderBy(o => o.Key))
            Console.WriteLine($"  {outcome.Key}: {outcome.Value}");
        return 0;
    }

    // The largest group of the outlines of a palette cutter, as PaletteCutter.Union takes and groups them.
    public static List<FilledPath> LargestGroup(PaletteCutter cutter, Skia_PathGeometry geometry)
    {
        List<FilledPath> outlines = new List<FilledPath>();
        foreach (SymbolCoverage coverage in cutter.SymbolCoverages)
            foreach (ClippingObject clippingObject in coverage.ClippingObjects) {
                if (isShort != null && (bool)isShort.Invoke(null, new object[] { clippingObject }))
                    continue;
                outlines.AddRange(clippingObject.GetOutlines(geometry, PaletteCutter.StrokeShapeTolerance).Where(o => !o.Bounds.IsEmpty));
            }
        int[] roots = (int[])connect.Invoke(null, new object[] { outlines.Select(o => o.Bounds).ToArray() });
        Dictionary<int, List<FilledPath>> groups = new Dictionary<int, List<FilledPath>>();
        for (int i = 0; i < outlines.Count; ++i) {
            if (!groups.TryGetValue(roots[i], out List<FilledPath> group))
                groups.Add(roots[i], group = new List<FilledPath>());
            group.Add(outlines[i]);
        }
        List<FilledPath> largest = groups.Values.OrderByDescending(g => g.Count).First();
        Console.WriteLine($"{outlines.Count} outlines in {groups.Count} groups, the largest {largest.Count}");
        return largest;
    }

    // Unite as PaletteCutter.UniteOrKeep does, and check the result of the step against the outlines of the group. Report
    // a wrong result whose operands are right.
    // group: the outlines.
    // place: the place of the step in the halving, a digit for each half taken.
    static IReadOnlyList<GraphicsPathPart> UniteOrKeep(List<FilledPath> group, string place)
    {
        IReadOnlyList<GraphicsPathPart> union = geometry.Unite(group, PaletteCutter.UnionTolerance);
        if (union != null) {
            Count($"united, {Size(group.Count)}");
            long thick = Check(group, union);
            if (thick != 0) {
                Console.WriteLine($"{place}: the union of {group.Count} outlines differs at {thick} thick samples");
                Save(place, group.Select(Program.ToSkPathPublic).ToArray(), union);
            }
            return union;
        }
        if (group.Count == 1) {
            Count("kept, 1");
            Console.WriteLine($"{place}: an outline kept, {Describe(group[0])}");
            return group[0].Parts;
        }

        int half = group.Count / 2;
        List<FilledPath> firstGroup = group.Take(half).ToList(), secondGroup = group.Skip(half).ToList();
        IReadOnlyList<GraphicsPathPart> first = UniteOrKeep(firstGroup, place + "0");
        IReadOnlyList<GraphicsPathPart> second = UniteOrKeep(secondGroup, place + "1");
        IReadOnlyList<GraphicsPathPart> both = geometry.Unite(new FilledPath[] {
            new FilledPath(first, AreaFillMode.Winding), new FilledPath(second, AreaFillMode.Winding) }, PaletteCutter.UnionTolerance);
        IReadOnlyList<GraphicsPathPart> result = both ?? first.Concat(second).ToList();
        Count($"{(both != null ? "halves united" : "halves side by side")}, {Size(group.Count)}");
        long resultThick = Check(group, result);
        if (resultThick != 0) {
            long firstThick = Check(firstGroup, first), secondThick = Check(secondGroup, second);
            Console.WriteLine($"{place}: {(both != null ? "the union of the halves" : "the halves side by side")} of {group.Count} outlines " +
                              $"differ at {resultThick} thick samples; the halves at {firstThick} and {secondThick}");
            if (firstThick == 0 && secondThick == 0) {
                using SKPath firstPath = Program.ToSkPathPublic(new FilledPath(first, AreaFillMode.Winding));
                using SKPath secondPath = Program.ToSkPathPublic(new FilledPath(second, AreaFillMode.Winding));
                Save(place, new SKPath[] { firstPath, secondPath }, result);
            }
        }
        return result;
    }

    // The number of thick samples at which a result differs from the outlines of a group, each drawn with its fill rule.
    static long Check(List<FilledPath> group, IReadOnlyList<GraphicsPathPart> result)
    {
        List<SKPath> operands = group.Select(Program.ToSkPathPublic).ToList();
        using SKPath resultPath = Program.ToSkPathPublic(new FilledPath(result, AreaFillMode.Winding));
        long thick = Program.CountThickPublic(operands, resultPath, samplesPerMm, null);
        foreach (SKPath operand in operands)
            operand.Dispose();
        return thick;
    }

    // Save the operands of a wrong step, and an image of the difference.
    static void Save(string place, SKPath[] operands, IReadOnlyList<GraphicsPathPart> result)
    {
        if (++saved > 6)
            return;
        string name = Path.Combine(results, "step-" + (place.Length == 0 ? "root" : place));
        Minimize.WriteBinary(name + ".bin", operands);
        using SKPath resultPath = Program.ToSkPathPublic(new FilledPath(result, AreaFillMode.Winding));
        Program.CountThickPublic(operands.ToList(), resultPath, samplesPerMm, name);
        Console.WriteLine($"  saved {name}.bin and {name}.png");
    }

    static void Count(string outcome)
    {
        outcomes.TryGetValue(outcome, out int count);
        outcomes[outcome] = count + 1;
    }

    // A size class of a group, for the counts of the outcomes.
    static string Size(int count)
    {
        int limit = 1;
        while (limit < count)
            limit *= 4;
        return "up to " + limit;
    }

    static string Describe(FilledPath outline)
    {
        RectangleF bounds = outline.Bounds;
        return $"{outline.FillRule} at ({bounds.X:F3}, {bounds.Y:F3}), {bounds.Width:F3} by {bounds.Height:F3} mm, {outline.Parts.Count} parts";
    }
}
