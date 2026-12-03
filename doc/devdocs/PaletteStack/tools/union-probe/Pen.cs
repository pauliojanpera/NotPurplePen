using System;
using System.Collections.Generic;
using System.IO;
using SkiaSharp;

// The Simplify of the stroke shape of a centerline at several resolution scales and joins.
//   pen <centerline.txt> <width>
public static class Pen
{
    public static int Run(string file, float width)
    {
        using SKPath centre = SKPath.ParseSvgPathData(File.ReadAllText(file));
        foreach (SKStrokeJoin join in new[] { SKStrokeJoin.Round, SKStrokeJoin.Miter, SKStrokeJoin.Bevel })
            foreach (float scale in new[] { 1f, 10f, 40f, 100f, 250f, 1000f, 4000f }) {
                using SKPaint paint = new SKPaint { Style = SKPaintStyle.Stroke, StrokeWidth = width, StrokeCap = SKStrokeCap.Round, StrokeJoin = join, StrokeMiter = 5 };
                using SKPath outline = new SKPath();
                paint.GetFillPath(centre, outline, scale);
                using SKPath simple = outline.Simplify();
                long thick = simple == null ? -1 : Program.CountThickPublic(new List<SKPath> { outline }, simple, 200, null);
                int verbs = 0;
                using (SKPath.RawIterator it = outline.CreateRawIterator()) { SKPoint[] p = new SKPoint[4]; while (it.Next(p) != SKPathVerb.Done) ++verbs; }
                Console.WriteLine($"{join} scale {scale}: {verbs} verbs, {(simple == null ? "no result" : thick + " thick samples")}");
            }
        return 0;
    }
}
