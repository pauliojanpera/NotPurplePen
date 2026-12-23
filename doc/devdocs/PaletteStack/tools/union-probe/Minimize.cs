using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SkiaSharp;

// Minimize a wrong union: find where it differs, keep the contours that reach there, and remove contours of the two
// operands while the union stays wrong there.
//   minimize <operands file> <results folder>
public static class Minimize
{
    public static int Run(string file, string results)
    {
        SKPath[] read = ReadBinary(file);
        return Run(read[0], read[1], results);
    }

    // Write paths exactly: the fill type, then each verb with the bits of its points and of the weight of a conic.
    public static void WriteBinary(string file, params SKPath[] paths)
    {
        using BinaryWriter writer = new BinaryWriter(File.Create(file));
        writer.Write(paths.Length);
        foreach (SKPath path in paths) {
            writer.Write((int)path.FillType);
            List<(SKPathVerb, SKPoint[], float)> verbs = new List<(SKPathVerb, SKPoint[], float)>();
            using (SKPath.RawIterator iterator = path.CreateRawIterator()) {
                SKPoint[] p = new SKPoint[4];
                SKPathVerb verb;
                while ((verb = iterator.Next(p)) != SKPathVerb.Done)
                    verbs.Add((verb, (SKPoint[])p.Clone(), verb == SKPathVerb.Conic ? iterator.ConicWeight() : 0));
            }
            writer.Write(verbs.Count);
            foreach ((SKPathVerb verb, SKPoint[] p, float w) in verbs) {
                writer.Write((int)verb);
                foreach (SKPoint point in p) { writer.Write(point.X); writer.Write(point.Y); }
                writer.Write(w);
            }
        }
    }

    public static SKPath[] ReadBinary(string file)
    {
        using BinaryReader reader = new BinaryReader(File.OpenRead(file));
        SKPath[] paths = new SKPath[reader.ReadInt32()];
        for (int k = 0; k < paths.Length; ++k) {
            SKPath path = new SKPath { FillType = (SKPathFillType)reader.ReadInt32() };
            int count = reader.ReadInt32();
            for (int v = 0; v < count; ++v) {
                SKPathVerb verb = (SKPathVerb)reader.ReadInt32();
                SKPoint[] p = new SKPoint[4];
                for (int i = 0; i < 4; ++i) p[i] = new SKPoint(reader.ReadSingle(), reader.ReadSingle());
                float w = reader.ReadSingle();
                switch (verb) {
                    case SKPathVerb.Move: path.MoveTo(p[0]); break;
                    case SKPathVerb.Line: path.LineTo(p[1]); break;
                    case SKPathVerb.Quad: path.QuadTo(p[1], p[2]); break;
                    case SKPathVerb.Conic: path.ConicTo(p[1], p[2], w); break;
                    case SKPathVerb.Cubic: path.CubicTo(p[1], p[2], p[3]); break;
                    case SKPathVerb.Close: path.Close(); break;
                }
            }
            paths[k] = path;
        }
        return paths;
    }

    public static int Run(SKPath pathA, SKPath pathB, string results)
    {
        SKPathFillType fillA = pathA.FillType, fillB = pathB.FillType;
        using SKPath union = pathA.Op(pathB, SKPathOp.Union);
        SKRect all = SKRect.Union(pathA.Bounds, pathB.Bounds);
        SKRect region = DifferingRegion(new[] { pathA, pathB }, union, all, 20);
        Console.WriteLine($"differs within {region}");
        region.Inflate(0.5f, 0.5f);

        List<SKPath> a = Contours(pathA, fillA).Where(c => c.Bounds.IntersectsWith(region)).ToList();
        List<SKPath> b = Contours(pathB, fillB).Where(c => c.Bounds.IntersectsWith(region)).ToList();
        Console.WriteLine($"{a.Count} + {b.Count} contours reach the region; wrong: {Thick(a, b, fillA, fillB, region)}");
        if (Thick(a, b, fillA, fillB, region) == 0) {
            Console.WriteLine("The contours that reach the region alone unite right.");
            return 0;
        }
        for (int round = 0; round < 3; ++round) {
            a = Reduce(a, list => Thick(list, b, fillA, fillB, region) > 0);
            b = Reduce(b, list => Thick(a, list, fillA, fillB, region) > 0);
            Console.WriteLine($"round {round}: {a.Count} + {b.Count} contours");
        }
        using SKPath pa = Join(a, fillA), pb = Join(b, fillB);
        using SKPath minimalUnion = pa.Op(pb, SKPathOp.Union);
        File.WriteAllText(Path.Combine(results, "minimal.txt"), $"{fillA}\n{pa.ToSvgPathData()}\n{fillB}\n{pb.ToSvgPathData()}\n{minimalUnion?.ToSvgPathData() ?? "null"}\n");
        WriteBinary(Path.Combine(results, "minimal.bin"), pa, pb);
        Console.WriteLine($"A: {pa.Bounds} {Describe(pa)}\nB: {pb.Bounds} {Describe(pb)}\nunion: {Describe(minimalUnion)}; wrong: {Thick(a, b, fillA, fillB, region)}");
        SKRect minimalRegion = DifferingRegion(new[] { pa, pb }, minimalUnion, SKRect.Union(pa.Bounds, pb.Bounds), 200);
        Console.WriteLine($"minimal differs within {minimalRegion}");
        Program.CountThickPublic(new List<SKPath> { pa, pb }, minimalUnion, 400, Path.Combine(results, "minimal"));
        return 0;
    }

    // The bounds, in the coordinates of the paths, of the samples where the result differs from the operands with
    // all eight neighbours, at a number of samples per millimetre over a rectangle.
    static SKRect DifferingRegion(SKPath[] operands, SKPath result, SKRect bounds, float samplesPerMm)
    {
        double scale = samplesPerMm;
        if (bounds.Width * bounds.Height * scale * scale > 25e6)
            scale = Math.Sqrt(25e6 / (bounds.Width * bounds.Height));
        int width = (int)Math.Ceiling(bounds.Width * scale) + 2, height = (int)Math.Ceiling(bounds.Height * scale) + 2;
        byte[] e = Draw(operands, bounds, scale, width, height), r = Draw(new[] { result }, bounds, scale, width, height);
        float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
        for (int y = 1; y < height - 1; ++y)
            for (int x = 1; x < width - 1; ++x) {
                bool all = true;
                for (int dy = -1; dy <= 1 && all; ++dy)
                    for (int dx = -1; dx <= 1 && all; ++dx) {
                        int i = (y + dy) * width + x + dx;
                        all = (e[i] != 0) != (r[i] != 0);
                    }
                if (all) {
                    float mx = (float)(bounds.Left + (x - 1) / scale), my = (float)(bounds.Top + (y - 1) / scale);
                    left = Math.Min(left, mx); right = Math.Max(right, mx); top = Math.Min(top, my); bottom = Math.Max(bottom, my);
                }
            }
        return left > right ? SKRect.Empty : new SKRect(left, top, right, bottom);
    }

    static byte[] Draw(SKPath[] paths, SKRect bounds, double scale, int width, int height)
    {
        using SKBitmap bitmap = new SKBitmap(width, height, SKColorType.Alpha8, SKAlphaType.Premul);
        using (SKCanvas canvas = new SKCanvas(bitmap)) {
            canvas.Clear(SKColors.Transparent);
            canvas.Translate(1, 1);
            canvas.Scale((float)scale);
            canvas.Translate(-bounds.Left, -bounds.Top);
            using SKPaint paint = new SKPaint { Color = SKColors.Black, IsAntialias = false };
            foreach (SKPath path in paths)
                if (path != null) canvas.DrawPath(path, paint);
        }
        return bitmap.Bytes;
    }

    static string Describe(SKPath path)
    {
        if (path == null) return "null";
        int[] counts = new int[7];
        using (SKPath.RawIterator iterator = path.CreateRawIterator()) {
            SKPoint[] points = new SKPoint[4];
            SKPathVerb verb;
            while ((verb = iterator.Next(points)) != SKPathVerb.Done)
                counts[(int)verb]++;
        }
        return $"move {counts[0]} line {counts[1]} quad {counts[2]} conic {counts[3]} cubic {counts[4]} close {counts[5]}";
    }

    static List<SKPath> Reduce(List<SKPath> list, Func<List<SKPath>, bool> isWrong)
    {
        int chunk = Math.Max(1, list.Count / 2);
        while (true) {
            bool removed = false;
            for (int start = 0; start < list.Count && list.Count > 1;) {
                List<SKPath> candidate = list.Take(start).Concat(list.Skip(start + chunk)).ToList();
                if (candidate.Count > 0 && isWrong(candidate)) {
                    list = candidate;
                    removed = true;
                }
                else {
                    start += chunk;
                }
            }
            if (chunk == 1 && !removed)
                return list;
            chunk = Math.Max(1, chunk / 2);
        }
    }

    static List<SKPath> Contours(SKPath path, SKPathFillType fill)
    {
        List<SKPath> contours = new List<SKPath>();
        SKPath current = null;
        using (SKPath.RawIterator iterator = path.CreateRawIterator()) {
            SKPoint[] p = new SKPoint[4];
            SKPathVerb verb;
            while ((verb = iterator.Next(p)) != SKPathVerb.Done) {
                switch (verb) {
                    case SKPathVerb.Move: current = new SKPath { FillType = fill }; contours.Add(current); current.MoveTo(p[0]); break;
                    case SKPathVerb.Line: current.LineTo(p[1]); break;
                    case SKPathVerb.Quad: current.QuadTo(p[1], p[2]); break;
                    case SKPathVerb.Conic: current.ConicTo(p[1], p[2], iterator.ConicWeight()); break;
                    case SKPathVerb.Cubic: current.CubicTo(p[1], p[2], p[3]); break;
                    case SKPathVerb.Close: current.Close(); break;
                }
            }
        }
        return contours;
    }

    static SKPath Join(List<SKPath> contours, SKPathFillType fill)
    {
        SKPath joined = new SKPath { FillType = fill };
        foreach (SKPath contour in contours)
            joined.AddPath(contour);
        return joined;
    }

    // The thick differing samples of the union of two lists of contours, within a region at 100 samples per millimetre.
    static long Thick(List<SKPath> a, List<SKPath> b, SKPathFillType fillA, SKPathFillType fillB, SKRect region)
    {
        using SKPath pa = Join(a, fillA), pb = Join(b, fillB);
        using SKPath union = pa.Op(pb, SKPathOp.Union);
        if (union == null) return 1;
        SKRect r = DifferingRegion(new[] { pa, pb }, union, region, 100);
        return r.IsEmpty ? 0 : 1;
    }
}
