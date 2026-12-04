using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;

// The probe of the union of a palette cutter: it loads a map, lists its palette separations and cutters, and unites the
// outlines of the clipping objects of one cutter in two ways, checking each result with samples without antialiasing:
//   list <map>
//   unite <map> <separation index> <cutter index> <results folder> [pairs|groups] [samples per mm]
// "pairs" unites all outlines by pairs as phase 0 united a run, and checks each operation; "groups" unites the outlines
// whose bounds are connected, as PaletteCutter.Union does, and checks the result; "halves" traces the union of the
// largest group by halves (Halves.cs), "steps" the steps of its union in Skia_PathGeometry.Unite (UniteSteps.cs), and
// "outline" reduces the centerline of one of its outlines that Skia simplifies wrong (Outline.cs).
public static class Program
{
    public static int Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        if (args[0] == "minimize")
            return Minimize.Run(args[1], args[2]);
        if (args[0] == "synthetic")
            return Synthetic.Run();
        if (args[0] == "inspect")
            return Inspect.Run(args[1]);
        if (args[0] == "sanitize")
            return Sanitize.Run(args.Skip(1).ToArray());
        if (args[0] == "turns")
            return Turns.Run(args[1], args[2]);
        if (args[0] == "dump")
            return Dump.Run(args[1], float.Parse(args[2]), float.Parse(args[3]));
        if (args[0] == "pen")
            return Pen.Run(args[1], float.Parse(args[2]));
        if (args[0] == "opvariants")
            return OpVariants.Run(args[1], args.Length > 2 ? float.Parse(args[2]) : 20);
        if (args[0] == "strokevariants")
            return StrokeVariants.Run(args[1], args.Length > 2 ? float.Parse(args[2]) : 400);
        if (args[0] == "print")
            return Dump.PrintFile(args[1]);
        if (args[0] == "single")
            return Single.Run(args[1]);
        if (args[0] == "variants")
            return Variants.Run(args[1]);
        using Skia_PathGeometry geometry = new Skia_PathGeometry();
        Map map = new Map(new Skia_TextMetrics(), new Skia_FileLoader(Path.GetDirectoryName(Path.GetFullPath(args[1]))), geometry);
        InputOutput.ReadFile(args[1], map);
        using (map.Read()) {
            IReadOnlyList<PaletteSeparation> separations = map.PaletteSeparations;
            if (args[0] == "list") {
                for (int s = 0; s < separations.Count; ++s) {
                    PaletteSeparation separation = separations[s];
                    Console.WriteLine($"{s}: {separation.Color.Name} ({separation.SymbolCoverages.Count} coverages)");
                    for (int c = 0; c < separation.Cutters.Count; ++c)
                        Console.WriteLine($"    {c}: {separation.Cutters[c]}");
                }
                return 0;
            }

            if (args[0] == "spikes")
                return Spikes.Run(separations, geometry, args.Length > 2 ? float.Parse(args[2]) : 40);
            if (args[0] == "all") {
                // Each palette cutter's union as PaletteCutter.Union makes it, against the outlines of the clipping
                // objects that it takes: a stroked path shorter than PaletteCutter.ShortestStrokedPath is left out.
                float allSamples = args.Length > 3 ? float.Parse(args[3]) : 20;
                Stopwatch total = Stopwatch.StartNew();
                int cutters = 0, wrongCutters = 0;
                for (int s = 0; s < separations.Count; ++s)
                    for (int c = 0; c < separations[s].Cutters.Count; ++c) {
                        PaletteCutter each = separations[s].Cutters[c];
                        List<SKPath> expected = new List<SKPath>();
                        foreach (SymbolCoverage coverage in each.SymbolCoverages)
                            foreach (ClippingObject clippingObject in coverage.ClippingObjects) {
                                if (IsShort(clippingObject)) continue;
                                expected.AddRange(clippingObject.GetOutlines(geometry, PaletteCutter.StrokeShapeTolerance).Where(o => !o.Bounds.IsEmpty).Select(ToSkPath));
                            }
                        Stopwatch cutterWatch = Stopwatch.StartNew();
                        long cutterThick, ruleThick = 0;
                        double unionSeconds = 0;
                        try {
                            IReadOnlyList<GraphicsPathPart> unionParts = ((PathShape)each.Union.Shape).Parts;
                            unionSeconds = cutterWatch.Elapsed.TotalSeconds;
                            using SKPath cutterUnion = Skia(unionParts, SKPathFillType.Winding);
                            cutterThick = CountThick(expected, cutterUnion, allSamples, null);
                            // The union is explicit: the even-odd rule fills the same samples as the nonzero rule.
                            using SKPath evenOdd = Skia(unionParts, SKPathFillType.EvenOdd);
                            ruleThick = CountThick(new List<SKPath> { cutterUnion }, evenOdd, allSamples, null);
                        }
                        catch (InvalidOperationException e) {
                            Console.WriteLine($"  {e.Message}");
                            cutterThick = -1;
                        }
                        ++cutters;
                        if (cutterThick != 0 || ruleThick != 0) ++wrongCutters;
                        Console.WriteLine($"{s}.{c} {separations[s].Color.Name}, {each}: {(cutterThick < 0 ? "no union" : cutterThick + " thick samples")}, " +
                                          $"{ruleThick} between the fill rules, union {unionSeconds:F1} s, {cutterWatch.Elapsed.TotalSeconds:F1} s");
                    }
                Console.WriteLine($"{wrongCutters} wrong of {cutters} palette cutters in {total.Elapsed.TotalSeconds:F1} s");
                return 0;
            }
            PaletteCutter cutter = separations[int.Parse(args[2])].Cutters[int.Parse(args[3])];
            string results = args[4];
            Directory.CreateDirectory(results);
            string way = args.Length > 5 ? args[5] : "groups";
            float samplesPerMm = args.Length > 6 && way != "centerline" ? float.Parse(args[6]) : 20;
            if (way == "halves")
                return Halves.Run(cutter, geometry, results, samplesPerMm);
            if (way == "steps")
                return UniteSteps.Run(cutter, geometry, results, samplesPerMm);
            if (way == "timing")
                return Timing.Run(cutter, geometry);
            if (way == "timingz")
                return Timing.Run(cutter, geometry, true, false);
            if (way == "verdicts")
                return Verdicts.Run(cutter, geometry, results, samplesPerMm);
            if (way == "orientcheck")
                return OrientCheck.Run(cutter, geometry, results, samplesPerMm);
            if (way == "outline")
                return Outline.Run(cutter, geometry, results, int.Parse(args[6]));

            Stopwatch watch = Stopwatch.StartNew();
            List<FilledPath> outlines = new List<FilledPath>();
            foreach (SymbolCoverage coverage in cutter.SymbolCoverages)
                foreach (ClippingObject clippingObject in coverage.ClippingObjects)
                    outlines.AddRange(clippingObject.GetOutlines(geometry, PaletteCutter.StrokeShapeTolerance).Where(o => !o.Bounds.IsEmpty));
            Console.WriteLine($"{outlines.Count} outlines of {cutter.SymbolCoverages.Count} coverages in {watch.Elapsed.TotalSeconds:F1} s");

            List<SKPath> paths = outlines.Select(ToSkPath).ToList();
            if (way == "winding")
                return Winding.Run(cutter, geometry, args.Length > 6 ? float.Parse(args[6]) : 20);
            if (way == "centerline") {
                Directory.CreateDirectory(results);
                return Centerline.Run(cutter, geometry, int.Parse(args[6]), results);
            }
            if (way == "simplifycheck") {
                int wrongSimplify = 0;
                for (int i = 0; i < paths.Count; ++i) {
                    using SKPath quadratic = Skia_PathGeometry_MakeConicsQuadratic(paths[i]);
                    using SKPath simple = quadratic.Simplify();
                    long thickSimple = simple == null ? -1 : CountThick(new List<SKPath> { paths[i] }, simple, samplesPerMm, null);
                    if (thickSimple != 0) {
                        ++wrongSimplify;
                        if (wrongSimplify <= 5) {
                            Console.WriteLine($"outline {i} ({outlines[i].FillRule}, {CountVerbs(paths[i])}) at {outlines[i].Bounds}: {(thickSimple < 0 ? "no result" : thickSimple + " thick samples")}");
                            Directory.CreateDirectory(results);
                            Minimize.WriteBinary(Path.Combine(results, $"simplify-{i}.bin"), paths[i]);
                            if (simple != null) CountThick(new List<SKPath> { paths[i] }, simple, samplesPerMm, Path.Combine(results, $"simplify-{i}"));
                        }
                    }
                }
                Console.WriteLine($"{wrongSimplify} of {paths.Count} outlines simplify wrong");
                return 0;
            }
            if (way == "groupcheck")
                return CheckGroups(geometry, outlines, results, samplesPerMm);
            if (way == "pairs")
                return UniteByPairs(paths, results, samplesPerMm);

            watch.Restart();
            ClippingObject union = cutter.Union;
            Console.WriteLine($"union in {watch.Elapsed.TotalSeconds:F1} s");
            using SKPath unionPath = Skia(((PathShape)union.Shape).Parts, SKPathFillType.Winding);
            long thick = CountThick(paths, unionPath, samplesPerMm, Path.Combine(results, "groups"));
            Console.WriteLine($"union differs at {thick} thick samples, {CountVerbs(unionPath)}");
            return 0;
        }
    }

    // Unite by pairs, each path simplified first, and check each operation; save the operands of the first wrong one.
    static int UniteByPairs(List<SKPath> paths, string results, float samplesPerMm)
    {
        List<SKPath> level = paths.Select(p => p.Simplify() ?? new SKPath(p)).ToList();
        int depth = 0, wrong = 0, failed = 0, checkedCount = 0;
        Stopwatch watch = Stopwatch.StartNew();
        while (level.Count > 1) {
            List<SKPath> next = new List<SKPath>();
            for (int i = 0; i < level.Count; i += 2) {
                if (i + 1 == level.Count) { next.Add(level[i]); continue; }
                SKPath pair = level[i].Op(level[i + 1], SKPathOp.Union);
                if (pair == null) {
                    ++failed;
                    Console.WriteLine($"level {depth} pair {i / 2}: no result");
                    Save(results, $"noresult-{depth}-{i / 2}", level[i], level[i + 1]);
                    pair = new SKPath(level[i]);
                }
                else {
                    long thick = CountThick(new List<SKPath> { level[i], level[i + 1] }, pair, samplesPerMm, null);
                    ++checkedCount;
                    if (thick > 0) {
                        ++wrong;
                        Console.WriteLine($"level {depth} pair {i / 2}: wrong at {thick} thick samples ({CountVerbs(level[i])} + {CountVerbs(level[i + 1])})");
                        if (wrong <= 5) {
                            Save(results, $"wrong-{depth}-{i / 2}", level[i], level[i + 1]);
                            Minimize.WriteBinary(Path.Combine(results, $"wrong-{depth}-{i / 2}.bin"), level[i], level[i + 1]);
                        }
                        if (wrong == 1) {
                            string minimal = Path.Combine(results, "minimal");
                            Directory.CreateDirectory(minimal);
                            Minimize.Run(level[i], level[i + 1], minimal);
                        }
                    }
                }
                next.Add(pair);
            }
            level = next;
            ++depth;
        }
        Console.WriteLine($"by pairs: {depth} levels, {checkedCount} checked, {wrong} wrong, {failed} without result, {watch.Elapsed.TotalSeconds:F1} s");
        return 0;
    }

    // Unite each group of outlines whose bounds are connected, as PaletteCutter.Union does, and check each union.
    static int CheckGroups(Skia_PathGeometry geometry, List<FilledPath> outlines, string results, float samplesPerMm)
    {
        RectangleF[] boxes = outlines.Select(o => o.Bounds).ToArray();
        int[] roots = ConnectBoxes(boxes);
        Dictionary<int, List<int>> groups = new Dictionary<int, List<int>>();
        for (int i = 0; i < roots.Length; ++i) {
            if (!groups.TryGetValue(roots[i], out List<int> g)) groups.Add(roots[i], g = new List<int>());
            g.Add(i);
        }
        Console.WriteLine($"{groups.Count} groups, the largest {groups.Values.Max(g => g.Count)} outlines");
        int wrong = 0;
        foreach (List<int> group in groups.Values.OrderByDescending(g => g.Count)) {
            List<FilledPath> members = group.Select(i => outlines[i]).ToList();
            IReadOnlyList<GraphicsPathPart> union = geometry.Unite(members, PaletteCutter.UnionTolerance);
            using SKPath unionPath = union == null ? null : Skia(union, SKPathFillType.Winding);
            List<SKPath> operands = members.Select(ToSkPath).ToList();
            long thick = unionPath == null ? -1 : CountThick(operands, unionPath, samplesPerMm, null);
            if (thick != 0) {
                ++wrong;
                Console.WriteLine($"group of {members.Count} outlines at {members[0].Bounds}: {(thick < 0 ? "no union" : thick + " thick samples")}");
                if (wrong <= 3) {
                    Directory.CreateDirectory(results);
                    Minimize.WriteBinary(Path.Combine(results, $"group-{wrong}.bin"), operands.ToArray());
                    if (unionPath != null) CountThick(operands, unionPath, samplesPerMm, Path.Combine(results, $"group-{wrong}"));
                }
            }
        }
        Console.WriteLine($"{wrong} wrong groups of {groups.Count}");
        return 0;
    }

    static int[] ConnectBoxes(RectangleF[] boxes)
    {
        int count = boxes.Length;
        int[] parent = Enumerable.Range(0, count).ToArray();
        int Find(int e) { while (parent[e] != e) { parent[e] = parent[parent[e]]; e = parent[e]; } return e; }
        int[] order = Enumerable.Range(0, count).OrderBy(i => boxes[i].Left).ToArray();
        List<int> open = new List<int>();
        foreach (int index in order) {
            RectangleF box = boxes[index];
            open.RemoveAll(other => boxes[other].Right < box.Left);
            foreach (int other in open)
                if (boxes[other].Top <= box.Bottom && box.Top <= boxes[other].Bottom) {
                    int a = Find(index), b = Find(other);
                    if (a != b) parent[Math.Max(a, b)] = Math.Min(a, b);
                }
            open.Add(index);
        }
        return Enumerable.Range(0, count).Select(Find).ToArray();
    }

    // Save the two operands of an operation as SVG path data, with their fill types.
    static void Save(string results, string name, SKPath a, SKPath b)
    {
        File.WriteAllText(Path.Combine(results, name + ".txt"), $"{a.FillType}\n{a.ToSvgPathData()}\n{b.FillType}\n{b.ToSvgPathData()}\n");
    }

    static string CountVerbs(SKPath path)
    {
        int lines = 0, quads = 0, conics = 0, cubics = 0, contours = 0;
        using (SKPath.RawIterator iterator = path.CreateRawIterator()) {
            SKPoint[] points = new SKPoint[4];
            SKPathVerb verb;
            while ((verb = iterator.Next(points)) != SKPathVerb.Done) {
                switch (verb) {
                    case SKPathVerb.Move: ++contours; break;
                    case SKPathVerb.Line: ++lines; break;
                    case SKPathVerb.Quad: ++quads; break;
                    case SKPathVerb.Conic: ++conics; break;
                    case SKPathVerb.Cubic: ++cubics; break;
                }
            }
        }
        return $"{contours} contours, {lines}/{quads}/{conics}/{cubics}";
    }

    // Count the samples, without antialiasing, at which the result differs from the union of the operands together with
    // all its eight neighbours. The grid covers the bounds of the operands at the samples per millimetre, at most 25
    // million samples.
    public static long CountThickPublic(List<SKPath> operands, SKPath result, float samplesPerMm, string imageFile)
    {
        return CountThick(operands, result, samplesPerMm, imageFile);
    }

    static long CountThick(List<SKPath> operands, SKPath result, float samplesPerMm, string imageFile)
    {
        SKRect bounds = SKRect.Empty;
        foreach (SKPath operand in operands)
            bounds = bounds.IsEmpty ? operand.Bounds : SKRect.Union(bounds, operand.Bounds);
        bounds = SKRect.Union(bounds, result.Bounds);
        double scale = samplesPerMm;
        double area = bounds.Width * bounds.Height * scale * scale;
        if (area > 25e6)
            scale = Math.Sqrt(25e6 / (bounds.Width * bounds.Height));
        int width = Math.Max(1, (int)Math.Ceiling(bounds.Width * scale) + 2), height = Math.Max(1, (int)Math.Ceiling(bounds.Height * scale) + 2);
        byte[] expected = Draw(operands, bounds, scale, width, height);
        byte[] actual = Draw(new List<SKPath> { result }, bounds, scale, width, height);
        bool[] differs = new bool[width * height];
        for (int i = 0; i < differs.Length; ++i)
            differs[i] = (expected[i] != 0) != (actual[i] != 0);
        long thick = 0;
        for (int y = 1; y < height - 1; ++y)
            for (int x = 1; x < width - 1; ++x) {
                bool all = true;
                for (int dy = -1; dy <= 1 && all; ++dy)
                    for (int dx = -1; dx <= 1 && all; ++dx)
                        all = differs[(y + dy) * width + x + dx];
                if (all) ++thick;
            }
        if (imageFile != null) {
            using SKBitmap image = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
            for (int y = 0; y < height; ++y)
                for (int x = 0; x < width; ++x) {
                    bool e = expected[y * width + x] != 0, a = actual[y * width + x] != 0;
                    image.SetPixel(x, y, e == a ? (e ? SKColors.Gray : SKColors.White) : (e ? SKColors.Red : SKColors.Blue));
                }
            using FileStream stream = File.Create(imageFile + ".png");
            image.Encode(stream, SKEncodedImageFormat.Png, 100);
        }
        return thick;
    }

    static byte[] Draw(List<SKPath> paths, SKRect bounds, double scale, int width, int height)
    {
        using SKBitmap bitmap = new SKBitmap(width, height, SKColorType.Alpha8, SKAlphaType.Premul);
        using (SKCanvas canvas = new SKCanvas(bitmap)) {
            canvas.Clear(SKColors.Transparent);
            canvas.Translate(1, 1);
            canvas.Scale((float)scale);
            canvas.Translate(-bounds.Left, -bounds.Top);
            using SKPaint paint = new SKPaint { Color = SKColors.Black, IsAntialias = false, Style = SKPaintStyle.Fill };
            foreach (SKPath path in paths)
                canvas.DrawPath(path, paint);
        }
        return bitmap.Bytes;
    }

    static SKPath Skia_PathGeometry_MakeConicsQuadratic(SKPath path)
    {
        System.Reflection.MethodInfo method = typeof(Skia_PathGeometry).GetMethod("MakeConicsQuadratic", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        return (SKPath)method.Invoke(null, new object[] { path, PaletteCutter.UnionTolerance });
    }

    // Whether a clipping object is a stroked path shorter than the union takes, measured with SKPathMeasure.
    static bool IsShort(ClippingObject clippingObject)
    {
        System.Reflection.MethodInfo rule = typeof(PaletteCutter).GetMethod("IsShortStrokedPath", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        if (rule != null)
            return (bool)rule.Invoke(null, new object[] { clippingObject });
        StrokedShape stroked = clippingObject as StrokedShape;
        PathShape path = stroked?.Shape as PathShape;
        if (path == null) return false;
        SinglePlacement placement = clippingObject.Placement as SinglePlacement ?? ((RepeatedPlacement)clippingObject.Placement).Expand()[0];
        float[] e = placement.Matrix.Elements;
        double sum = e[0] * e[0] + e[1] * e[1] + e[2] * e[2] + e[3] * e[3], det = e[0] * e[3] - e[1] * e[2];
        double scale = Math.Sqrt((sum + Math.Sqrt(Math.Max(0, sum * sum - 4 * det * det))) / 2);
        using SKPath skPath = Skia(path.Parts, SKPathFillType.Winding);
        using SKPathMeasure measure = new SKPathMeasure(skPath, false);
        double length = 0;
        do { length += measure.Length; } while (measure.NextContour());
        return length * scale < PaletteCutter.ShortestStrokedPath;
    }

    public static SKPath ToSkPathPublic(FilledPath path)
    {
        return ToSkPath(path);
    }

    static SKPath ToSkPath(FilledPath path)
    {
        return Skia(path.Parts, path.FillRule == AreaFillMode.Alternate ? SKPathFillType.EvenOdd : SKPathFillType.Winding);
    }

    static SKPath Skia(IReadOnlyList<GraphicsPathPart> parts, SKPathFillType fillType)
    {
        SKPath path = new SKPath { FillType = fillType };
        foreach (GraphicsPathPart part in parts) {
            switch (part.Kind) {
                case GraphicsPathPartKind.Start: path.MoveTo(part.Points[0].X, part.Points[0].Y); break;
                case GraphicsPathPartKind.Lines: foreach (PointF p in part.Points) path.LineTo(p.X, p.Y); break;
                case GraphicsPathPartKind.Beziers:
                    for (int i = 0; i < part.Points.Length; i += 3)
                        path.CubicTo(part.Points[i].X, part.Points[i].Y, part.Points[i + 1].X, part.Points[i + 1].Y, part.Points[i + 2].X, part.Points[i + 2].Y);
                    break;
                case GraphicsPathPartKind.Quadratics:
                    for (int i = 0; i < part.Points.Length; i += 2)
                        path.QuadTo(part.Points[i].X, part.Points[i].Y, part.Points[i + 1].X, part.Points[i + 1].Y);
                    break;
                case GraphicsPathPartKind.Conics:
                    for (int i = 0; i < part.Points.Length; i += 2)
                        path.ConicTo(part.Points[i].X, part.Points[i].Y, part.Points[i + 1].X, part.Points[i + 1].Y, part.Weights[i / 2]);
                    break;
                case GraphicsPathPartKind.Close: path.Close(); break;
            }
        }
        return path;
    }
}
