using System;
using System.Collections.Generic;
using SkiaSharp;

// Synthetic cases of coincident curves in Skia's path operations.
public static class Synthetic
{
    public static int Run()
    {
        // Two identical circles.
        Check("identical circles", Circle(0, 0, 1), Circle(0, 0, 1));
        // Two half-discs of one circle that overlap by 7 degrees at each end.
        Check("half-discs overlapping 7 degrees", Sector(0, 0, 1, 0, 187), Sector(0, 0, 1, 173, 187));
        // Two strokes with round caps that meet end to end, as two pieces of a contour line.
        foreach (float width in new[] { 0.14f, 0.18f, 0.25f })
            foreach (float angle in new[] { 0f, 10f, 45f, 120f, 170f }) {
                using SKPath first = new SKPath(), second = new SKPath();
                first.MoveTo(0, 0); first.LineTo(1, 0);
                double radians = angle * Math.PI / 180;
                second.MoveTo(1, 0); second.LineTo(1 + (float)Math.Cos(radians), (float)Math.Sin(radians));
                Check($"round strokes {width} meeting at {angle} degrees", Stroke(first, width, SKStrokeCap.Round), Stroke(second, width, SKStrokeCap.Round));
            }
        // The same with curves.
        using (SKPath first = new SKPath(), second = new SKPath()) {
            first.MoveTo(0, 0); first.CubicTo(0.3f, 0.4f, 0.7f, -0.2f, 1, 0);
            second.MoveTo(1, 0); second.CubicTo(1.3f, 0.2f, 1.5f, 0.8f, 2, 0.6f);
            Check("round curved strokes meeting end to end", Stroke(first, 0.14f, SKStrokeCap.Round), Stroke(second, 0.14f, SKStrokeCap.Round));
        }
        // Half-discs of radius 0.07 whose centers differ a little, as the round caps of two strokes that meet.
        foreach (float offset in new[] { 0f, 1e-6f, 1e-5f, 3e-5f, 1e-4f, 3e-4f })
            foreach (float start in new[] { 0f, 33f, 161f })
                Check($"cap half-discs, centers {offset} apart, from {start}", Sector(4.3f, -98.56f, 0.07f, start, 187), Sector(4.3f + offset, -98.56f + offset, 0.07f, start + 173, 187));
        // Two identical circles as cubic Bezier curves.
        Check("identical cubic circles", CubicCircle(0, 0, 1), CubicCircle(0, 0, 1));
        Check("cubic half-discs overlapping", CubicSector(0, 0, 1, 0, 187), CubicSector(0, 0, 1, 173, 187));
        return 0;
    }

    static SKPath Circle(float x, float y, float r) { SKPath p = new SKPath(); p.AddCircle(x, y, r); return p; }

    static SKPath Sector(float x, float y, float r, float start, float sweep)
    {
        SKPath p = new SKPath();
        p.AddArc(new SKRect(x - r, y - r, x + r, y + r), start, sweep);
        p.Close();
        return p;
    }

    // A circle of four cubic Bezier curves, k = 4/3·tan(π/8).
    static SKPath CubicCircle(float x, float y, float r)
    {
        float k = 0.5522847f * r;
        SKPath p = new SKPath();
        p.MoveTo(x + r, y);
        p.CubicTo(x + r, y + k, x + k, y + r, x, y + r);
        p.CubicTo(x - k, y + r, x - r, y + k, x - r, y);
        p.CubicTo(x - r, y - k, x - k, y - r, x, y - r);
        p.CubicTo(x + k, y - r, x + r, y - k, x + r, y);
        p.Close();
        return p;
    }

    // A sector closed by its chord, its arc in cubic Bezier curves of at most 90 degrees.
    static SKPath CubicSector(float x, float y, float r, float start, float sweep)
    {
        SKPath p = new SKPath();
        int n = (int)Math.Ceiling(sweep / 90);
        double step = sweep / n * Math.PI / 180, a = start * Math.PI / 180;
        double k = 4.0 / 3 * Math.Tan(step / 4) * r;
        p.MoveTo(x + r * (float)Math.Cos(a), y + r * (float)Math.Sin(a));
        for (int i = 0; i < n; ++i) {
            double b = a + step;
            p.CubicTo((float)(x + r * Math.Cos(a) - k * Math.Sin(a)), (float)(y + r * Math.Sin(a) + k * Math.Cos(a)),
                      (float)(x + r * Math.Cos(b) + k * Math.Sin(b)), (float)(y + r * Math.Sin(b) - k * Math.Cos(b)),
                      (float)(x + r * Math.Cos(b)), (float)(y + r * Math.Sin(b)));
            a = b;
        }
        p.Close();
        return p;
    }

    static SKPath Stroke(SKPath path, float width, SKStrokeCap cap)
    {
        using SKPaint paint = new SKPaint { Style = SKPaintStyle.Stroke, StrokeWidth = width, StrokeCap = cap, StrokeJoin = SKStrokeJoin.Round };
        SKPath outline = new SKPath();
        paint.GetFillPath(path, outline, 250);
        return outline;
    }

    static void Check(string name, SKPath a, SKPath b)
    {
        using SKPath union = a.Op(b, SKPathOp.Union);
        long thick = union == null ? -1 : Program.CountThickPublic(new List<SKPath> { a, b }, union, 1000, null);
        Console.WriteLine($"{name}: {(union == null ? "no result" : thick + " thick samples")}");
    }
}
