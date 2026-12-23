using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SkiaSharp;

// Try the union of two operands in several ways, and check each with samples.
//   variants <operands.bin>
public static class Variants
{
    public static int Run(string file)
    {
        SKPath[] ops = Minimize.ReadBinary(file);
        SKPath a = ops[0], b = ops[1];
        Report("A.Op(B)", a, b, () => a.Op(b, SKPathOp.Union));
        Report("B.Op(A)", a, b, () => b.Op(a, SKPathOp.Union));
        Report("builder", a, b, () => { using var builder = new SKPath.OpBuilder(); builder.Add(a, SKPathOp.Union); builder.Add(b, SKPathOp.Union); var r = new SKPath(); return builder.Resolve(r) ? r : null; });
        Report("simplify concat", a, b, () => { var c = new SKPath { FillType = SKPathFillType.Winding }; c.AddPath(a); c.AddPath(b); return c.Simplify(); });
        Report("quads", a, b, () => Quads(a).Op(Quads(b), SKPathOp.Union));
        SKPoint joint = new SKPoint(4.3f, -98.56f);
        Report("quads at the joint only", a, b, () => QuadsWhere(a, c => Near(c, joint)).Op(QuadsWhere(b, c => Near(c, joint)), SKPathOp.Union));
        Report("quads elsewhere only", a, b, () => QuadsWhere(a, c => !Near(c, joint)).Op(QuadsWhere(b, c => !Near(c, joint)), SKPathOp.Union));
        Report("quads in A at the joint", a, b, () => QuadsWhere(a, c => Near(c, joint)).Op(b, SKPathOp.Union));
        Report("quads in B at the joint", a, b, () => a.Op(QuadsWhere(b, c => Near(c, joint)), SKPathOp.Union));
        Report("A moved 1e-4", a, b, () => { var m = new SKPath(a); m.Transform(SKMatrix.CreateTranslation(1e-4f, 0)); return m.Op(b, SKPathOp.Union); });
        Describe("A", a);
        Describe("B", b);
        return 0;
    }

    static bool Near(SKPoint center, SKPoint joint)
    {
        return Math.Abs(center.X - joint.X) < 0.001 && Math.Abs(center.Y - joint.Y) < 0.001;
    }

    // The path with the conics whose circle's center passes a test made quadratic curves.
    static SKPath QuadsWhere(SKPath path, Func<SKPoint, bool> test)
    {
        SKPath result = new SKPath { FillType = path.FillType };
        using (SKPath.RawIterator iterator = path.CreateRawIterator()) {
            SKPoint[] p = new SKPoint[4];
            SKPathVerb verb;
            while ((verb = iterator.Next(p)) != SKPathVerb.Done) {
                switch (verb) {
                    case SKPathVerb.Move: result.MoveTo(p[0]); break;
                    case SKPathVerb.Line: result.LineTo(p[1]); break;
                    case SKPathVerb.Quad: result.QuadTo(p[1], p[2]); break;
                    case SKPathVerb.Conic:
                        double w = iterator.ConicWeight(), w2 = w * w;
                        double mx = (p[0].X + p[2].X) / 2.0, my = (p[0].Y + p[2].Y) / 2.0;
                        SKPoint center = new SKPoint((float)(mx + (mx - p[1].X) * w2 / (1 - w2)), (float)(my + (my - p[1].Y) * w2 / (1 - w2)));
                        if (test(center)) {
                            SKPoint[] quads = SKPath.ConvertConicToQuads(p[0], p[1], p[2], (float)w, 3);
                            for (int i = 1; i + 1 < quads.Length; i += 2) result.QuadTo(quads[i], quads[i + 1]);
                        }
                        else {
                            result.ConicTo(p[1], p[2], (float)w);
                        }
                        break;
                    case SKPathVerb.Cubic: result.CubicTo(p[1], p[2], p[3]); break;
                    case SKPathVerb.Close: result.Close(); break;
                }
            }
        }
        return result;
    }

    static SKPath Quads(SKPath path)
    {
        SKPath result = new SKPath { FillType = path.FillType };
        using (SKPath.RawIterator iterator = path.CreateRawIterator()) {
            SKPoint[] p = new SKPoint[4];
            SKPathVerb verb;
            while ((verb = iterator.Next(p)) != SKPathVerb.Done) {
                switch (verb) {
                    case SKPathVerb.Move: result.MoveTo(p[0]); break;
                    case SKPathVerb.Line: result.LineTo(p[1]); break;
                    case SKPathVerb.Quad: result.QuadTo(p[1], p[2]); break;
                    case SKPathVerb.Conic:
                        SKPoint[] quads = SKPath.ConvertConicToQuads(p[0], p[1], p[2], iterator.ConicWeight(), 3);
                        for (int i = 1; i + 1 < quads.Length; i += 2) result.QuadTo(quads[i], quads[i + 1]);
                        break;
                    case SKPathVerb.Cubic: result.CubicTo(p[1], p[2], p[3]); break;
                    case SKPathVerb.Close: result.Close(); break;
                }
            }
        }
        return result;
    }

    static void Report(string name, SKPath a, SKPath b, Func<SKPath> unite)
    {
        SKPath r = unite();
        long thick = r == null ? -1 : Program.CountThickPublic(new List<SKPath> { a, b }, r, 400, null);
        Console.WriteLine($"{name}: {(r == null ? "no result" : thick + " thick samples")}");
    }

    // The conics of a path with the centers of their circles, and the ends of each contour.
    static void Describe(string name, SKPath path)
    {
        Console.WriteLine($"{name}: fill {path.FillType}, bounds {path.Bounds}");
        using SKPath.RawIterator iterator = path.CreateRawIterator();
        SKPoint[] p = new SKPoint[4];
        SKPathVerb verb;
        while ((verb = iterator.Next(p)) != SKPathVerb.Done) {
            if (verb == SKPathVerb.Conic) {
                double w = iterator.ConicWeight(), w2 = w * w;
                double mx = (p[0].X + p[2].X) / 2.0, my = (p[0].Y + p[2].Y) / 2.0;
                double cx = mx + (mx - p[1].X) * w2 / (1 - w2), cy = my + (my - p[1].Y) * w2 / (1 - w2);
                double r = Math.Sqrt((p[0].X - cx) * (p[0].X - cx) + (p[0].Y - cy) * (p[0].Y - cy));
                Console.WriteLine($"  conic {p[0]} -> {p[2]} w {w:F6}: center ({cx:F6}, {cy:F6}) r {r:F6}");
            }
        }
    }
}
