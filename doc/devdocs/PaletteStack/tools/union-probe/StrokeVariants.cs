using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using PurplePen.MapModel;
using SkiaSharp;

// Variants of the stroke shape of a saved centerline, each simplified and checked against the stroke that Skia draws.
//   strokevariants <minimal-centerline.txt> [samples per mm]
public static class StrokeVariants
{
    static readonly MethodInfo removeSpikes = typeof(Skia_PathGeometry).GetMethod("RemoveGentleJoinSpikes", BindingFlags.NonPublic | BindingFlags.Static);

    public static int Run(string file, float samplesPerMm)
    {
        string[] lines = File.ReadAllLines(file);
        Match penLine = Regex.Match(lines[0], @"pen ([0-9.]+) (\w+) (\w+) miter limit ([0-9.]+)");
        float width = float.Parse(penLine.Groups[1].Value, CultureInfo.InvariantCulture);
        SKStrokeCap cap = penLine.Groups[2].Value == "Round" ? SKStrokeCap.Round : penLine.Groups[2].Value == "Square" ? SKStrokeCap.Square : SKStrokeCap.Butt;
        SKStrokeJoin join = penLine.Groups[3].Value == "Round" ? SKStrokeJoin.Round : penLine.Groups[3].Value == "Bevel" ? SKStrokeJoin.Bevel : SKStrokeJoin.Miter;
        float miterLimit = float.Parse(penLine.Groups[4].Value, CultureInfo.InvariantCulture);
        List<SKPoint[]> segments = new List<SKPoint[]>();
        foreach (string line in lines.Skip(1)) {
            float[] numbers = Regex.Matches(line, @"-?[0-9]+(\.[0-9]+)?(E-?[0-9]+)?").Select(m => float.Parse(m.Value, CultureInfo.InvariantCulture)).ToArray();
            SKPoint[] points = new SKPoint[numbers.Length / 2];
            for (int i = 0; i < points.Length; ++i)
                points[i] = new SKPoint(numbers[2 * i], numbers[2 * i + 1]);
            segments.Add(points);
        }
        using SKPath centre = new SKPath();
        centre.MoveTo(segments[0][0]);
        foreach (SKPoint[] s in segments) {
            if (s.Length == 2) centre.LineTo(s[1]);
            else centre.CubicTo(s[1], s[2], s[3]);
        }

        // Simplify the stroke shape of the centerline in a way, and check the result against the stroke shape as it is.
        void Check(string name, SKStrokeJoin variantJoin, float scale, bool withoutSpikes, Func<SKPath, SKPath> simplify = null)
        {
            using SKPaint pen = new SKPaint { Style = SKPaintStyle.Stroke, StrokeWidth = width, StrokeCap = cap, StrokeJoin = variantJoin, StrokeMiter = miterLimit, IsAntialias = false };
            using SKPath outline = new SKPath();
            pen.GetFillPath(centre, outline, scale);
            using SKPath shape = withoutSpikes ? (SKPath)removeSpikes.Invoke(null, new object[] { outline, width / 2 }) : new SKPath(outline);
            using SKPath simple = simplify == null ? shape.Simplify() : simplify(shape);
            long thick = simple == null ? -1 : Program.CountThickPublic(new List<SKPath> { shape }, simple, samplesPerMm, null);
            Console.WriteLine($"{name}: {(simple == null ? "no result" : thick + " thick samples")}, {shape.PointCount} points");
        }

        // Simplify a path transformed by a matrix, and transform the result back.
        SKPath SimplifyTransformed(SKPath path, SKMatrix matrix)
        {
            using SKPath transformed = new SKPath(path);
            transformed.Transform(matrix);
            SKPath simple = transformed.Simplify();
            simple?.Transform(matrix.Invert());
            return simple;
        }

        Check("as the union makes it (scale 250)", join, 250, true);
        foreach (float scale in new[] { 1f, 10f, 50f, 100f, 200f, 300f, 500f, 1000f, 4000f })
            Check($"scale {scale}", join, scale, true);
        Check("with the gentle spikes", join, 250, false);
        Check("round joins", SKStrokeJoin.Round, 250, true);
        Check("bevel joins", SKStrokeJoin.Bevel, 250, true);
        Check("even-odd", join, 250, true, p => { using SKPath e = new SKPath(p) { FillType = SKPathFillType.EvenOdd }; return e.Simplify(); });
        Check("snapped to 1e-4", join, 250, true, p => { using SKPath q = Snap(p, 1e-4f); return q.Simplify(); });
        Check("snapped to 1e-5", join, 250, true, p => { using SKPath q = Snap(p, 1e-5f); return q.Simplify(); });
        Check("reversed", join, 250, true, p => { using SKPath r = new SKPath { FillType = p.FillType }; r.AddPathReverse(p); return r.Simplify(); });
        Check("turned 90", join, 250, true, p => SimplifyTransformed(p, new SKMatrix(0, -1, 0, 1, 0, 0, 0, 0, 1)));
        Check("turned 180", join, 250, true, p => SimplifyTransformed(p, new SKMatrix(-1, 0, 0, 0, -1, 0, 0, 0, 1)));
        Check("turned 270", join, 250, true, p => SimplifyTransformed(p, new SKMatrix(0, 1, 0, -1, 0, 0, 0, 0, 1)));
        Check("mirrored", join, 250, true, p => SimplifyTransformed(p, new SKMatrix(-1, 0, 0, 0, 1, 0, 0, 0, 1)));
        return 0;
    }

    // A copy of a path with its points on a grid.
    static SKPath Snap(SKPath path, float step)
    {
        SKPath snapped = new SKPath { FillType = path.FillType };
        using SKPath.RawIterator iterator = path.CreateRawIterator();
        SKPoint[] p = new SKPoint[4];
        SKPathVerb verb;
        SKPoint S(SKPoint q) => new SKPoint((float)Math.Round(q.X / step) * step, (float)Math.Round(q.Y / step) * step);
        while ((verb = iterator.Next(p)) != SKPathVerb.Done) {
            switch (verb) {
                case SKPathVerb.Move: snapped.MoveTo(S(p[0])); break;
                case SKPathVerb.Line: snapped.LineTo(S(p[1])); break;
                case SKPathVerb.Quad: snapped.QuadTo(S(p[1]), S(p[2])); break;
                case SKPathVerb.Conic: snapped.ConicTo(S(p[1]), S(p[2]), iterator.ConicWeight()); break;
                case SKPathVerb.Cubic: snapped.CubicTo(S(p[1]), S(p[2]), S(p[3])); break;
                case SKPathVerb.Close: snapped.Close(); break;
            }
        }
        return snapped;
    }
}
