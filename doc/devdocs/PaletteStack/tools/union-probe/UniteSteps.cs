using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;

// The trace of the steps of Skia_PathGeometry.Unite on the largest group of a palette cutter: the conics made quadratic,
// each path simplified, the paths united by pairs level by level (UnitePaths), and the contours oriented for the nonzero
// rule (OrientForNonzero). It checks each step against its operands and saves the operands of the first wrong steps.
//   unite <map> <separation index> <cutter index> <results folder> steps [samples per mm]
public static class UniteSteps
{
    static readonly MethodInfo getPath = typeof(Skia_GraphicsTarget).GetMethod("GetPath", BindingFlags.NonPublic | BindingFlags.Static);
    static readonly MethodInfo makeConicsQuadratic = typeof(Skia_PathGeometry).GetMethod("MakeConicsQuadratic", BindingFlags.NonPublic | BindingFlags.Static);
    static readonly MethodInfo orientForNonzero = typeof(Skia_PathGeometry).GetMethod("OrientForNonzero", BindingFlags.NonPublic | BindingFlags.Static);

    public static int Run(PaletteCutter cutter, Skia_PathGeometry geometry, string results, float samplesPerMm)
    {
        Directory.CreateDirectory(results);
        List<FilledPath> group = Halves.LargestGroup(cutter, geometry);
        Stopwatch watch = Stopwatch.StartNew();
        List<SKPath> paths = new List<SKPath>();
        foreach (FilledPath outline in group) {
            using SKPath withConics = (SKPath)getPath.Invoke(null, new object[] { new List<GraphicsPathPart>(outline.Parts), outline.FillRule });
            paths.Add((SKPath)makeConicsQuadratic.Invoke(null, new object[] { withConics, PaletteCutter.UnionTolerance }));
        }

        List<SKPath> level = new List<SKPath>();
        int wrongSimple = 0;
        for (int i = 0; i < paths.Count; ++i) {
            SKPath simple = paths[i].Simplify();
            if (simple == null) {
                Console.WriteLine($"path {i}: no simplification");
                return 0;
            }
            long thick = Program.CountThickPublic(new List<SKPath> { paths[i] }, simple, samplesPerMm, null);
            if (thick != 0) {
                ++wrongSimple;
                Console.WriteLine($"path {i} at {paths[i].Bounds}: simplified wrong at {thick} thick samples");
                if (wrongSimple <= 3)
                    Save(results, $"simplify-{i}", new SKPath[] { paths[i] }, simple, samplesPerMm);
            }
            level.Add(simple);
        }
        Console.WriteLine($"{paths.Count} paths simplified, {wrongSimple} wrong, {watch.Elapsed.TotalSeconds:F1} s");

        int depth = 0, wrongOps = 0, ops = 0;
        while (level.Count > 1) {
            List<SKPath> next = new List<SKPath>();
            for (int index = 0; index < level.Count; index += 2) {
                if (index + 1 == level.Count) {
                    next.Add(level[index]);
                    continue;
                }
                SKPath pair = level[index].Op(level[index + 1], SKPathOp.Union);
                ++ops;
                if (pair == null) {
                    Console.WriteLine($"level {depth} pair {index / 2}: no result");
                    return 0;
                }
                long thick = Program.CountThickPublic(new List<SKPath> { level[index], level[index + 1] }, pair, samplesPerMm, null);
                if (thick != 0) {
                    ++wrongOps;
                    Console.WriteLine($"level {depth} pair {index / 2} at {pair.Bounds}: wrong at {thick} thick samples " +
                                      $"({level[index].PointCount} + {level[index + 1].PointCount} points, {level[index].FillType} + {level[index + 1].FillType})");
                    if (wrongOps <= 3)
                        Save(results, $"op-{depth}-{index / 2}", new SKPath[] { level[index], level[index + 1] }, pair, samplesPerMm);
                }
                next.Add(pair);
            }
            level = next;
            ++depth;
        }
        Console.WriteLine($"{ops} operations in {depth} levels, {wrongOps} wrong, {watch.Elapsed.TotalSeconds:F1} s");

        SKPath union = level[0];
        long unionThick = Program.CountThickPublic(paths, union, samplesPerMm, null);
        Console.WriteLine($"the union, under {union.FillType}, differs from the paths at {unionThick} thick samples");
        IReadOnlyList<GraphicsPathPart> oriented = (IReadOnlyList<GraphicsPathPart>)orientForNonzero.Invoke(null, new object[] { union });
        using SKPath orientedPath = Program.ToSkPathPublic(new FilledPath(oriented, AreaFillMode.Winding));
        long orientedThick = Program.CountThickPublic(new List<SKPath> { union }, orientedPath, samplesPerMm, null);
        Console.WriteLine($"the oriented union, under the nonzero rule, differs from the union at {orientedThick} thick samples");
        if (orientedThick != 0)
            Save(results, "orient", new SKPath[] { union }, orientedPath, samplesPerMm);
        return 0;
    }

    // Save the operands of a wrong step as binary paths, and an image of the difference of its result.
    static void Save(string results, string name, SKPath[] operands, SKPath result, float samplesPerMm)
    {
        string file = Path.Combine(results, name);
        Minimize.WriteBinary(file + ".bin", operands);
        Program.CountThickPublic(operands.ToList(), result, samplesPerMm, file);
        Console.WriteLine($"  saved {file}.bin and {file}.png");
    }
}
