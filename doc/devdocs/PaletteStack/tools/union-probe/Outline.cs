using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;

// One outline of the largest group of a palette cutter that Skia simplifies wrong: the clipping object that gives it,
// and the shortest piece of its centerline whose stroke shape, made as Skia_PathGeometry.GetStrokeShape and Unite make
// it, Skia still simplifies wrong.
//   unite <map> <separation index> <cutter index> <results folder> outline <index in the group>
public static class Outline
{
    static readonly MethodInfo isShort = typeof(PaletteCutter).GetMethod("IsShortStrokedPath", BindingFlags.NonPublic | BindingFlags.Static);
    static readonly MethodInfo connect = typeof(PaletteCutter).GetMethod("Connect", BindingFlags.NonPublic | BindingFlags.Static);
    static readonly MethodInfo getPath = typeof(Skia_GraphicsTarget).GetMethod("GetPath", BindingFlags.NonPublic | BindingFlags.Static);
    static readonly MethodInfo makeConicsQuadratic = typeof(Skia_PathGeometry).GetMethod("MakeConicsQuadratic", BindingFlags.NonPublic | BindingFlags.Static);

    public static int Run(PaletteCutter cutter, Skia_PathGeometry geometry, string results, int groupIndex)
    {
        Directory.CreateDirectory(results);
        List<(FilledPath outline, ClippingObject clippingObject, SymbolCoverage coverage)> all = new List<(FilledPath, ClippingObject, SymbolCoverage)>();
        foreach (SymbolCoverage coverage in cutter.SymbolCoverages)
            foreach (ClippingObject clippingObject in coverage.ClippingObjects) {
                if (isShort != null && (bool)isShort.Invoke(null, new object[] { clippingObject }))
                    continue;
                foreach (FilledPath outline in clippingObject.GetOutlines(geometry, PaletteCutter.StrokeShapeTolerance).Where(o => !o.Bounds.IsEmpty))
                    all.Add((outline, clippingObject, coverage));
            }
        int[] roots = (int[])connect.Invoke(null, new object[] { all.Select(o => o.outline.Bounds).ToArray() });
        int largestRoot = roots.GroupBy(r => r).OrderByDescending(g => g.Count()).First().Key;
        var group = Enumerable.Range(0, all.Count).Where(i => roots[i] == largestRoot).Select(i => all[i]).ToList();
        var (found, foundObject, foundCoverage) = group[groupIndex];
        Console.WriteLine($"outline {groupIndex} of {group.Count}: {foundObject} of {foundCoverage.Symbol.Definition.Name} " +
                          $"({foundCoverage.Symbol.Definition.SymbolId}), {found.FillRule}, bounds {found.Bounds}");
        Console.WriteLine($"placement: {foundObject.Placement}");

        StrokedShape stroked = foundObject as StrokedShape;
        PathShape path = stroked?.Shape as PathShape;
        if (path == null) {
            Console.WriteLine("not a stroked path");
            return 0;
        }
        Stroke pen = stroked.Stroke;
        Console.WriteLine($"pen {pen.Width} {pen.Caps} {pen.Join} miter limit {pen.MiterLimit}, dashes {(pen.DashPattern == null ? "none" : string.Join(" ", pen.DashPattern))}; " +
                          $"{path.Parts.Count} parts: {string.Join(" ", path.Parts.Select(p => p.Kind + "(" + (p.Points?.Length ?? 0) + ")"))}");

        long Wrong(IReadOnlyList<GraphicsPathPart> centre, float samples, string image)
        {
            IReadOnlyList<GraphicsPathPart> shape = geometry.GetStrokeShape(centre, pen.Width, pen.Caps, pen.Join, pen.MiterLimit, PaletteCutter.StrokeShapeTolerance);
            using SKPath withConics = (SKPath)getPath.Invoke(null, new object[] { new List<GraphicsPathPart>(shape), AreaFillMode.Winding });
            using SKPath outline = (SKPath)makeConicsQuadratic.Invoke(null, new object[] { withConics, PaletteCutter.UnionTolerance });
            using SKPath simple = outline.Simplify();
            if (image != null)
                Minimize.WriteBinary(image + ".bin", outline);
            return simple == null ? -1 : Program.CountThickPublic(new List<SKPath> { outline }, simple, samples, image);
        }

        List<(PointF start, GraphicsPathPartKind kind, PointF[] points)> segments = Segments(path.Parts, out bool closed);
        Console.WriteLine($"{segments.Count} segments, {(closed ? "closed" : "open")}; the whole path: {Wrong(path.Parts, 20, null)} thick samples");
        int first = 0, last = segments.Count - 1;
        Func<int, int, long> wrong = (from, to) => Wrong(Build(segments, from, to, closed && from == 0 && to == segments.Count - 1), 100, null);
        Console.WriteLine($"as built from its segments: {wrong(first, last)} thick samples");
        for (int step = Math.Max(1, segments.Count / 2); step >= 1; step /= 2) {
            while (last - first > step && wrong(first + step, last) > 0) first += step;
            while (last - first > step && wrong(first, last - step) > 0) last -= step;
        }
        IReadOnlyList<GraphicsPathPart> minimal = Build(segments, first, last, closed && first == 0 && last == segments.Count - 1);
        Console.WriteLine($"minimal: segments {first}..{last}: {Wrong(minimal, 400, Path.Combine(results, "minimal-outline"))} thick samples at 400 for each mm");
        using (StreamWriter writer = File.CreateText(Path.Combine(results, "minimal-centerline.txt"))) {
            writer.WriteLine($"pen {pen.Width} {pen.Caps} {pen.Join} miter limit {pen.MiterLimit}");
            for (int s = first; s <= last; ++s)
                writer.WriteLine($"{segments[s].kind} from ({segments[s].start.X:R}, {segments[s].start.Y:R}): {string.Join(" ", segments[s].points.Select(p => $"({p.X:R}, {p.Y:R})"))}");
        }
        for (int s = first; s <= last && s < first + 40; ++s)
            Console.WriteLine($"  {segments[s].kind} from ({segments[s].start.X:F4}, {segments[s].start.Y:F4}): {string.Join(" ", segments[s].points.Select(p => $"({p.X:F4}, {p.Y:F4})"))}");
        return 0;
    }

    static List<(PointF, GraphicsPathPartKind, PointF[])> Segments(IReadOnlyList<GraphicsPathPart> parts, out bool closed)
    {
        List<(PointF, GraphicsPathPartKind, PointF[])> segments = new List<(PointF, GraphicsPathPartKind, PointF[])>();
        PointF current = PointF.Empty;
        closed = false;
        foreach (GraphicsPathPart part in parts) {
            switch (part.Kind) {
                case GraphicsPathPartKind.Start: current = part.Points[0]; break;
                case GraphicsPathPartKind.Lines:
                    foreach (PointF p in part.Points) { segments.Add((current, GraphicsPathPartKind.Lines, new[] { p })); current = p; }
                    break;
                case GraphicsPathPartKind.Beziers:
                    for (int i = 0; i < part.Points.Length; i += 3) { segments.Add((current, GraphicsPathPartKind.Beziers, new[] { part.Points[i], part.Points[i + 1], part.Points[i + 2] })); current = part.Points[i + 2]; }
                    break;
                case GraphicsPathPartKind.Close: closed = true; break;
                default: throw new InvalidOperationException("A part of kind " + part.Kind);
            }
        }
        return segments;
    }

    static IReadOnlyList<GraphicsPathPart> Build(List<(PointF start, GraphicsPathPartKind kind, PointF[] points)> segments, int from, int to, bool close)
    {
        List<GraphicsPathPart> parts = new List<GraphicsPathPart> { new GraphicsPathPart(GraphicsPathPartKind.Start, new[] { segments[from].start }) };
        for (int s = from; s <= to; ++s)
            parts.Add(new GraphicsPathPart(segments[s].kind, segments[s].points));
        if (close)
            parts.Add(new GraphicsPathPart(GraphicsPathPartKind.Close, null));
        return parts;
    }
}
