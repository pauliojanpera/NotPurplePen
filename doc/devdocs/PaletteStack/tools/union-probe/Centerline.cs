using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;

// Find the shortest piece of the centerline of a stroked shape whose stroke shape Skia simplifies wrong.
public static class Centerline
{
    public static int Run(PaletteCutter cutter, Skia_PathGeometry geometry, int outlineIndex, string results)
    {
        // Find the clipping object and the placement that gave the outline.
        int index = 0;
        foreach (SymbolCoverage coverage in cutter.SymbolCoverages)
            foreach (ClippingObject clippingObject in coverage.ClippingObjects) {
                IReadOnlyList<FilledPath> outlines = clippingObject.GetOutlines(geometry, PaletteCutter.StrokeShapeTolerance).Where(o => !o.Bounds.IsEmpty).ToList();
                if (outlineIndex >= index + outlines.Count) { index += outlines.Count; continue; }
                StrokedShape stroked = clippingObject as StrokedShape;
                Console.WriteLine($"outline {outlineIndex}: {clippingObject} of {coverage.Symbol.Definition.Name}, placement steps {clippingObject.Placement.Steps.Count}");
                PathShape path = stroked.Shape as PathShape;
                Stroke pen = stroked.Stroke;
                Console.WriteLine($"pen {pen.Width} {pen.Caps} {pen.Join} {pen.MiterLimit}; parts {path.Parts.Count}");
                List<(PointF start, GraphicsPathPartKind kind, PointF[] points)> segments = Segments(path.Parts);
                Console.WriteLine($"{segments.Count} segments");
                Func<int, int, long> wrong = (from, to) => {
                    using SKPath centre = Build(segments, from, to);
                    using SKPaint paint = new SKPaint { Style = SKPaintStyle.Stroke, StrokeWidth = pen.Width, StrokeCap = Cap(pen.Caps), StrokeJoin = Join(pen.Join), StrokeMiter = pen.MiterLimit };
                    using SKPath outline = new SKPath();
                    paint.GetFillPath(centre, outline, 1 / (4 * PaletteCutter.StrokeShapeTolerance));
                    using SKPath simple = outline.Simplify();
                    return simple == null ? -1 : Program.CountThickPublic(new List<SKPath> { outline }, simple, 200, null);
                };
                int first = 0, last = segments.Count - 1;
                Console.WriteLine($"all: {wrong(first, last)}");
                // Shrink from each end while it stays wrong.
                for (int step = Math.Max(1, segments.Count / 2); step >= 1; step /= 2) {
                    while (last - first > step && wrong(first + step, last) != 0) first += step;
                    while (last - first > step && wrong(first, last - step) != 0) last -= step;
                }
                Console.WriteLine($"minimal: segments {first}..{last}: {wrong(first, last)}");
                using SKPath minimalCentre = Build(segments, first, last);
                File.WriteAllText(Path.Combine(results, "centerline.txt"), minimalCentre.ToSvgPathData());
                using SKPaint minimalPaint = new SKPaint { Style = SKPaintStyle.Stroke, StrokeWidth = pen.Width, StrokeCap = Cap(pen.Caps), StrokeJoin = Join(pen.Join), StrokeMiter = pen.MiterLimit };
                using SKPath minimalOutline = new SKPath();
                minimalPaint.GetFillPath(minimalCentre, minimalOutline, 1 / (4 * PaletteCutter.StrokeShapeTolerance));
                Minimize.WriteBinary(Path.Combine(results, "minimal-outline.bin"), minimalOutline);
                using SKPath minimalSimple = minimalOutline.Simplify();
                Program.CountThickPublic(new List<SKPath> { minimalOutline }, minimalSimple, 400, Path.Combine(results, "minimal-outline"));
                for (int s = first; s <= last; ++s)
                    Console.WriteLine($"  {segments[s].kind} from {segments[s].start}: {string.Join(" ", segments[s].points.Select(p => $"({p.X:F4},{p.Y:F4})"))}");
                return 0;
            }
        return 1;
    }

    static SKStrokeCap Cap(LineCapMode caps) => caps == LineCapMode.Round ? SKStrokeCap.Round : caps == LineCapMode.Square ? SKStrokeCap.Square : SKStrokeCap.Butt;
    static SKStrokeJoin Join(LineJoinMode join) => join == LineJoinMode.Round ? SKStrokeJoin.Round : join == LineJoinMode.Bevel ? SKStrokeJoin.Bevel : SKStrokeJoin.Miter;

    static List<(PointF, GraphicsPathPartKind, PointF[])> Segments(IReadOnlyList<GraphicsPathPart> parts)
    {
        List<(PointF, GraphicsPathPartKind, PointF[])> segments = new List<(PointF, GraphicsPathPartKind, PointF[])>();
        PointF current = PointF.Empty;
        foreach (GraphicsPathPart part in parts) {
            switch (part.Kind) {
                case GraphicsPathPartKind.Start: current = part.Points[0]; break;
                case GraphicsPathPartKind.Lines:
                    foreach (PointF p in part.Points) { segments.Add((current, GraphicsPathPartKind.Lines, new[] { p })); current = p; }
                    break;
                case GraphicsPathPartKind.Beziers:
                    for (int i = 0; i < part.Points.Length; i += 3) { segments.Add((current, GraphicsPathPartKind.Beziers, new[] { part.Points[i], part.Points[i + 1], part.Points[i + 2] })); current = part.Points[i + 2]; }
                    break;
            }
        }
        return segments;
    }

    static SKPath Build(List<(PointF start, GraphicsPathPartKind kind, PointF[] points)> segments, int from, int to)
    {
        SKPath path = new SKPath();
        path.MoveTo(segments[from].start.X, segments[from].start.Y);
        for (int s = from; s <= to; ++s) {
            PointF[] p = segments[s].points;
            if (segments[s].kind == GraphicsPathPartKind.Lines) path.LineTo(p[0].X, p[0].Y);
            else path.CubicTo(p[0].X, p[0].Y, p[1].X, p[1].Y, p[2].X, p[2].Y);
        }
        return path;
    }
}
