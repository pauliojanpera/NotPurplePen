using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;

// The time of the union of each group of the outlines of a palette cutter, without the check of the path operations:
// each path simplified and the paths united by pairs, as Unite did before the check; and with it, through Unite.
//   unite <map> <separation index> <cutter index> <results folder> timing
public static class Timing
{
    static readonly MethodInfo isShort = typeof(PaletteCutter).GetMethod("IsShortStrokedPath", BindingFlags.NonPublic | BindingFlags.Static);
    static readonly MethodInfo connect = typeof(PaletteCutter).GetMethod("Connect", BindingFlags.NonPublic | BindingFlags.Static);
    static readonly MethodInfo getPath = typeof(Skia_GraphicsTarget).GetMethod("GetPath", BindingFlags.NonPublic | BindingFlags.Static);
    static readonly MethodInfo makeConicsQuadratic = typeof(Skia_PathGeometry).GetMethod("MakeConicsQuadratic", BindingFlags.NonPublic | BindingFlags.Static);

    public static int Run(PaletteCutter cutter, Skia_PathGeometry geometry, bool inZOrder = false, bool withCheck = true)
    {
        List<FilledPath> outlines = new List<FilledPath>();
        foreach (SymbolCoverage coverage in cutter.SymbolCoverages)
            foreach (ClippingObject clippingObject in coverage.ClippingObjects) {
                if (isShort != null && (bool)isShort.Invoke(null, new object[] { clippingObject }))
                    continue;
                outlines.AddRange(clippingObject.GetOutlines(geometry, PaletteCutter.StrokeShapeTolerance).Where(o => !o.Bounds.IsEmpty));
            }
        int[] roots = (int[])connect.Invoke(null, new object[] { outlines.Select(o => o.Bounds).ToArray() });
        List<List<FilledPath>> groups = Enumerable.Range(0, outlines.Count).GroupBy(i => roots[i]).Select(g => g.Select(i => outlines[i]).ToList())
                                                  .OrderByDescending(g => g.Count).ToList();
        Console.WriteLine($"{outlines.Count} outlines in {groups.Count} groups, the largest {groups[0].Count}, {outlines.Sum(o => o.Parts.Sum(p => p.Points?.Length ?? 0))} points");

        if (inZOrder) {
            RectangleF all = outlines.Select(o => o.Bounds).Aggregate(RectangleF.Union);
            groups = groups.Select(g => g.OrderBy(o => ZOrder(o.Bounds, all)).ToList()).ToList();
        }
        Stopwatch watch = Stopwatch.StartNew();
        int failed = 0;
        foreach (List<FilledPath> group in groups) {
            List<SKPath> level = new List<SKPath>();
            foreach (FilledPath outline in group) {
                using SKPath withConics = (SKPath)getPath.Invoke(null, new object[] { new List<GraphicsPathPart>(outline.Parts), outline.FillRule });
                using SKPath path = (SKPath)makeConicsQuadratic.Invoke(null, new object[] { withConics, PaletteCutter.UnionTolerance });
                level.Add(path.Simplify() ?? new SKPath(path));
            }
            while (level.Count > 1) {
                List<SKPath> next = new List<SKPath>();
                for (int index = 0; index < level.Count; index += 2) {
                    if (index + 1 == level.Count) { next.Add(level[index]); continue; }
                    SKPath pair = level[index].Op(level[index + 1], SKPathOp.Union);
                    if (pair == null) { ++failed; pair = new SKPath(level[index]); }
                    next.Add(pair);
                }
                level = next;
            }
        }
        Console.WriteLine($"without the check{(inZOrder ? ", in Z order" : "")}: {watch.Elapsed.TotalSeconds:F1} s, {failed} operations without a result");
        if (!withCheck)
            return 0;

        watch.Restart();
        int none = 0;
        foreach (List<FilledPath> group in groups) {
            Stopwatch groupWatch = Stopwatch.StartNew();
            if (geometry.Unite(group, PaletteCutter.UnionTolerance) == null)
                ++none;
            if (groupWatch.Elapsed.TotalSeconds > 5)
                Console.WriteLine($"  a group of {group.Count} outlines: {groupWatch.Elapsed.TotalSeconds:F1} s");
        }
        Console.WriteLine($"with the check: {watch.Elapsed.TotalSeconds:F1} s, {none} groups without a union");
        return 0;
    }

    // The place of the center of a bounds on a Z-order curve over all the bounds, 16 bits for each coordinate.
    static ulong ZOrder(RectangleF bounds, RectangleF all)
    {
        uint x = (uint)Math.Clamp((bounds.X + bounds.Width / 2 - all.X) / all.Width * 65535, 0, 65535);
        uint y = (uint)Math.Clamp((bounds.Y + bounds.Height / 2 - all.Y) / all.Height * 65535, 0, 65535);
        ulong z = 0;
        for (int bit = 0; bit < 16; ++bit)
            z |= ((ulong)((x >> bit) & 1) << (2 * bit)) | ((ulong)((y >> bit) & 1) << (2 * bit + 1));
        return z;
    }
}
