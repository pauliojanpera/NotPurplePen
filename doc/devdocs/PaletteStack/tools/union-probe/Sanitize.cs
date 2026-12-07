using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using SkiaSharp;

// The stroke of a saved centerline with and without its zero-length pieces, simplified with the gentle spikes removed.
//   sanitize <centerline.txt> ...
public static class Sanitize
{
    public static int Run(string[] files)
    {
        foreach (string file in files) {
            string[] lines = File.ReadAllLines(file);
            float width = float.Parse(Regex.Match(lines[0], @"width ([0-9.]+)").Groups[1].Value, CultureInfo.InvariantCulture);
            List<SKPoint> points = new List<SKPoint>();
            bool closed = lines.Any(l => l.StartsWith("Close"));
            foreach (string line in lines.Skip(2))
                foreach (Match m in Regex.Matches(line, @"(-?\d+\.\d+),(-?\d+\.\d+)"))
                    points.Add(new SKPoint(float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)));
            using SKPath original = Build(points, closed, false), clean = Build(points, closed, true);
            using SKPaint pen = new SKPaint { Style = SKPaintStyle.Stroke, StrokeWidth = width, StrokeCap = SKStrokeCap.Butt, StrokeJoin = SKStrokeJoin.Miter, StrokeMiter = 5 };
            using SKPath expected = new SKPath(), outline = new SKPath();
            pen.GetFillPath(original, expected, 250);
            pen.GetFillPath(clean, outline, 250);
            long sameRegion = Program.CountThickPublic(new List<SKPath> { expected }, outline, 200, null);
            using SKPath noSpikes = Spikes.RemoveSpikes(outline, width / 2, out int removed);
            using SKPath simple = noSpikes.Simplify();
            long thick = simple == null ? -1 : Program.CountThickPublic(new List<SKPath> { expected }, simple, 200, null);
            Console.WriteLine($"{file}: {points.Count} points; without the zero-length pieces the stroke differs at {sameRegion}; simplified {(simple == null ? "no result" : thick + " thick samples")}");
        }
        return 0;
    }

    // A path of cubic Bezier curves from the start point, leaving out the pieces whose points are all one point.
    static SKPath Build(List<SKPoint> points, bool closed, bool leaveOutZeroLength)
    {
        SKPath path = new SKPath();
        path.MoveTo(points[0]);
        for (int i = 1; i + 2 < points.Count; i += 3) {
            SKPoint start = points[i - 1];
            if (leaveOutZeroLength && start == points[i] && start == points[i + 1] && start == points[i + 2])
                continue;
            path.CubicTo(points[i], points[i + 1], points[i + 2]);
        }
        if (closed) path.Close();
        return path;
    }
}
