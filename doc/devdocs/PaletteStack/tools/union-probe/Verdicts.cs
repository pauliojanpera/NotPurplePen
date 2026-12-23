using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;

// The verdicts of the check of the path operations (the OutlineIndex of Skia_PathGeometry.Operate) against the samples: each
// simplification of each outline of a palette cutter, and each union of its groups by pairs, as they are, each with
// whether its samples are right and whether the check holds it. Saves the operands of the first operations that the
// check refuses although they are right, and of those that it holds although they are wrong.
//   unite <map> <separation index> <cutter index> <results folder> verdicts [samples per mm]
public static class Verdicts
{
    static readonly MethodInfo isShort = typeof(PaletteCutter).GetMethod("IsShortStrokedPath", BindingFlags.NonPublic | BindingFlags.Static);
    static readonly MethodInfo connect = typeof(PaletteCutter).GetMethod("Connect", BindingFlags.NonPublic | BindingFlags.Static);
    static readonly MethodInfo getPath = typeof(Skia_GraphicsTarget).GetMethod("GetPath", BindingFlags.NonPublic | BindingFlags.Static);
    static readonly MethodInfo makeConicsQuadratic = typeof(Skia_PathGeometry).GetMethod("MakeConicsQuadratic", BindingFlags.NonPublic | BindingFlags.Static);
    static readonly MethodInfo makeBoundaries = typeof(Skia_PathGeometry).GetMethod("MakeBoundaries", BindingFlags.NonPublic | BindingFlags.Static);
    static readonly MethodInfo getParts = typeof(Skia_PathGeometry).GetMethod("GetParts", BindingFlags.NonPublic | BindingFlags.Static);

    static readonly float LineDistance = PaletteCutter.UnionTolerance *
        (float)typeof(Skia_PathGeometry).GetField("LineDistanceInTolerances", BindingFlags.NonPublic | BindingFlags.Static).GetRawConstantValue();

    static int refusedRight, heldWrong, heldRight, refusedWrong, saved;
    static string results;
    static float samplesPerMm;

    public static int Run(PaletteCutter cutter, Skia_PathGeometry geometry, string resultsFolder, float samples)
    {
        results = resultsFolder;
        samplesPerMm = samples;
        Directory.CreateDirectory(results);
        List<FilledPath> outlines = new List<FilledPath>();
        foreach (SymbolCoverage coverage in cutter.SymbolCoverages)
            foreach (ClippingObject clippingObject in coverage.ClippingObjects) {
                if (isShort != null && (bool)isShort.Invoke(null, new object[] { clippingObject }))
                    continue;
                outlines.AddRange(clippingObject.GetOutlines(geometry, PaletteCutter.StrokeShapeTolerance).Where(o => !o.Bounds.IsEmpty));
            }
        int[] roots = (int[])connect.Invoke(null, new object[] { outlines.Select(o => o.Bounds).ToArray() });
        Dictionary<int, List<SKPath>> groups = new Dictionary<int, List<SKPath>>();
        Stopwatch watch = Stopwatch.StartNew();
        for (int index = 0; index < outlines.Count; ++index) {
            using SKPath withConics = (SKPath)getPath.Invoke(null, new object[] { new List<GraphicsPathPart>(outlines[index].Parts), outlines[index].FillRule });
            SKPath path = (SKPath)makeConicsQuadratic.Invoke(null, new object[] { withConics, PaletteCutter.UnionTolerance });
            SKPath simple = path.Simplify();
            Judge($"simplify {index}", new SKPath[] { path }, simple);
            if (!groups.TryGetValue(roots[index], out List<SKPath> group))
                groups.Add(roots[index], group = new List<SKPath>());
            group.Add(simple ?? path);
        }
        Console.WriteLine($"{outlines.Count} simplifications in {watch.Elapsed.TotalSeconds:F1} s");

        foreach (List<SKPath> group in groups.Values) {
            List<SKPath> level = group;
            int depth = 0;
            while (level.Count > 1) {
                List<SKPath> next = new List<SKPath>();
                for (int index = 0; index < level.Count; index += 2) {
                    if (index + 1 == level.Count) {
                        next.Add(level[index]);
                        continue;
                    }
                    SKPath pair = level[index].Op(level[index + 1], SKPathOp.Union);
                    Judge($"union at level {depth} pair {index / 2} of a group of {group.Count}", new SKPath[] { level[index], level[index + 1] }, pair);
                    next.Add(pair ?? level[index]);
                }
                level = next;
                ++depth;
            }
        }
        Console.WriteLine($"right and held {heldRight}, right and refused {refusedRight}, wrong and held {heldWrong}, wrong and refused {refusedWrong}; " +
                          $"{watch.Elapsed.TotalSeconds:F1} s");
        return 0;
    }

    // Judge the result of an operation with the samples and with the check.
    static void Judge(string name, SKPath[] operands, SKPath result)
    {
        if (result == null) {
            Console.WriteLine($"{name}: no result");
            return;
        }
        long thick = Program.CountThickPublic(operands.ToList(), result, samplesPerMm, null);
        OutlineIndex boundaries = (OutlineIndex)makeBoundaries.Invoke(null, new object[] { operands, LineDistance });
        bool held = boundaries.HoldsLinesOf((IReadOnlyList<GraphicsPathPart>)getParts.Invoke(null, new object[] { result }));
        if (thick == 0 && held) { ++heldRight; return; }
        if (thick == 0) ++refusedRight; else if (held) ++heldWrong; else ++refusedWrong;
        string lines = operands.Sum(o => o.PointCount) < 20000 ? Lines(operands, result) : "operands too large to list the lines";
        Console.WriteLine($"{name}: {thick} thick samples, {(held ? "held" : "refused")}; {lines}");
        if (++saved <= 6) {
            string file = Path.Combine(results, $"{(thick == 0 ? "refused-right" : held ? "held-wrong" : "refused-wrong")}-{saved}");
            Minimize.WriteBinary(file + ".bin", operands.Concat(new[] { result }).ToArray());
        }
    }

    // The lines of a result that lie farthest from the edges of the operands, found with the edges flattened finely.
    static string Lines(SKPath[] operands, SKPath result)
    {
        List<(SKPoint, SKPoint)> edges = new List<(SKPoint, SKPoint)>();
        foreach (SKPath operand in operands) {
            using SKPath.RawIterator iterator = operand.CreateRawIterator();
            SKPoint[] p = new SKPoint[4];
            SKPoint start = SKPoint.Empty, current = SKPoint.Empty;
            SKPathVerb verb;
            while ((verb = iterator.Next(p)) != SKPathVerb.Done) {
                switch (verb) {
                    case SKPathVerb.Move: edges.Add((current, start)); start = current = p[0]; break;
                    case SKPathVerb.Line: edges.Add((p[0], p[1])); current = p[1]; break;
                    case SKPathVerb.Quad:
                    case SKPathVerb.Conic:
                    case SKPathVerb.Cubic: {
                        int last = verb == SKPathVerb.Cubic ? 3 : 2;
                        float w = verb == SKPathVerb.Conic ? iterator.ConicWeight() : 1;
                        SKPoint previous = p[0];
                        for (int i = 1; i <= 256; ++i) {
                            double t = i / 256.0, u = 1 - t;
                            SKPoint q;
                            if (last == 3)
                                q = new SKPoint((float)(u * u * u * p[0].X + 3 * u * u * t * p[1].X + 3 * u * t * t * p[2].X + t * t * t * p[3].X),
                                                (float)(u * u * u * p[0].Y + 3 * u * u * t * p[1].Y + 3 * u * t * t * p[2].Y + t * t * t * p[3].Y));
                            else {
                                double a = u * u, b = 2 * w * u * t, c = t * t, sum = a + b + c;
                                q = new SKPoint((float)((a * p[0].X + b * p[1].X + c * p[2].X) / sum), (float)((a * p[0].Y + b * p[1].Y + c * p[2].Y) / sum));
                            }
                            edges.Add((previous, q));
                            previous = q;
                        }
                        current = p[last];
                        break;
                    }
                    case SKPathVerb.Close: edges.Add((current, start)); current = start; break;
                }
            }
            edges.Add((current, start));
        }
        double Distance(SKPoint point)
        {
            double best = double.MaxValue;
            foreach ((SKPoint from, SKPoint to) in edges) {
                double dx = (double)to.X - from.X, dy = (double)to.Y - from.Y, l = dx * dx + dy * dy;
                double t = l == 0 ? 0 : Math.Max(0, Math.Min(1, ((point.X - from.X) * dx + (point.Y - from.Y) * dy) / l));
                double x = from.X + t * dx - point.X, y = from.Y + t * dy - point.Y;
                best = Math.Min(best, Math.Sqrt(x * x + y * y));
            }
            return best;
        }
        List<string> far = new List<string>();
        using (SKPath.RawIterator iterator = result.CreateRawIterator()) {
            SKPoint[] p = new SKPoint[4];
            SKPoint start = SKPoint.Empty, current = SKPoint.Empty;
            SKPathVerb verb;
            void Line(SKPoint from, SKPoint to)
            {
                if (SKPoint.Distance(from, to) <= PaletteCutter.UnionTolerance) return;
                double worst = 0;
                for (int quarter = 1; quarter <= 3; ++quarter)
                    worst = Math.Max(worst, Distance(new SKPoint(from.X + (to.X - from.X) * quarter / 4, from.Y + (to.Y - from.Y) * quarter / 4)));
                if (worst > PaletteCutter.UnionTolerance)
                    far.Add($"line ({from.X:F5}, {from.Y:F5}) to ({to.X:F5}, {to.Y:F5}), {SKPoint.Distance(from, to):F5} long, {worst:F6} off");
            }
            while ((verb = iterator.Next(p)) != SKPathVerb.Done) {
                switch (verb) {
                    case SKPathVerb.Move: Line(current, start); start = current = p[0]; break;
                    case SKPathVerb.Line: Line(p[0], p[1]); current = p[1]; break;
                    case SKPathVerb.Quad: case SKPathVerb.Conic: current = p[2]; break;
                    case SKPathVerb.Cubic: current = p[3]; break;
                    case SKPathVerb.Close: Line(current, start); current = start; break;
                }
            }
            Line(current, start);
        }
        return far.Count == 0 ? "no line off the edges" : string.Join("; ", far.Take(4)) + (far.Count > 4 ? $"; and {far.Count - 4} more" : "");
    }
}
