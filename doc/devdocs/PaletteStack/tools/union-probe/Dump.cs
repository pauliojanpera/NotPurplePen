using System;
using System.IO;
using SkiaSharp;

public static class Dump
{
    public static int Run(string file, float width, float scale)
    {
        using SKPath centre = SKPath.ParseSvgPathData(File.ReadAllText(file));
        using SKPaint paint = new SKPaint { Style = SKPaintStyle.Stroke, StrokeWidth = width, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };
        using SKPath outline = new SKPath();
        paint.GetFillPath(centre, outline, scale);
        Console.WriteLine("outline:");
        Print(outline);
        using SKPath simple = outline.Simplify();
        Console.WriteLine("simplified:");
        Print(simple);
        return 0;
    }

    // Print the verbs of the paths of a binary file.
    public static int PrintFile(string file)
    {
        foreach (SKPath path in Minimize.ReadBinary(file)) {
            Console.WriteLine($"path, {path.FillType}, {path.PointCount} points:");
            Print(path);
        }
        return 0;
    }

    static void Print(SKPath path)
    {
        using SKPath.RawIterator it = path.CreateRawIterator();
        SKPoint[] p = new SKPoint[4];
        SKPathVerb verb;
        while ((verb = it.Next(p)) != SKPathVerb.Done) {
            switch (verb) {
                case SKPathVerb.Move: Console.WriteLine($"  M {p[0].X:F5},{p[0].Y:F5}"); break;
                case SKPathVerb.Line: Console.WriteLine($"  L {p[1].X:F5},{p[1].Y:F5}"); break;
                case SKPathVerb.Quad: Console.WriteLine($"  Q {p[1].X:F5},{p[1].Y:F5} {p[2].X:F5},{p[2].Y:F5}"); break;
                case SKPathVerb.Conic: Console.WriteLine($"  K {p[1].X:F5},{p[1].Y:F5} {p[2].X:F5},{p[2].Y:F5} w{it.ConicWeight():F4}"); break;
                case SKPathVerb.Cubic: Console.WriteLine($"  C {p[1].X:F5},{p[1].Y:F5} {p[2].X:F5},{p[2].Y:F5} {p[3].X:F5},{p[3].Y:F5}"); break;
                case SKPathVerb.Close: Console.WriteLine("  Z"); break;
            }
        }
    }
}
