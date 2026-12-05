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
            if (args[0] == "strokes") {
                // The stroked shapes of each palette cutter by the width of their pens: how many have a pen of no width,
                // and where the first of them lie.
                for (int s = 0; s < separations.Count; ++s)
                    for (int c = 0; c < separations[s].Cutters.Count; ++c) {
                        List<(ClippingObject clip, Symbol symbol)> hairlines = new List<(ClippingObject, Symbol)>();
                        foreach (SymbolCoverage coverage in separations[s].Cutters[c].SymbolCoverages)
                            foreach (ClippingObject clippingObject in coverage.ClippingObjects)
                                if (clippingObject is StrokedShape stroked && !(stroked.Stroke.Width > 0))
                                    hairlines.Add((clippingObject, coverage.Symbol));
                        if (hairlines.Count == 0)
                            continue;
                        Console.WriteLine($"{s}.{c} {separations[s].Color.Name}: {hairlines.Count} stroked shapes with a pen of no width");
                        foreach ((ClippingObject clip, Symbol symbol) in hairlines.Take(5)) {
                            List<FilledPath> hairlineOutlines = clip.GetOutlines(geometry, PaletteCutter.StrokeShapeTolerance).ToList();
                            Console.WriteLine($"    {symbol?.Definition?.Name} ({symbol?.Key}): {hairlineOutlines.Count} outlines, " +
                                              string.Join("; ", hairlineOutlines.Select(o => $"{o.Bounds} {(o.Bounds.IsEmpty ? "empty" : "")}")));
                        }
                    }
                return 0;
            }
            if (args[0] == "near") {
                // The clipping objects near the given pixels of a case's image, as near <map> <area> <width,height> <pixels>,
                // with the area as the case's file gives it and one pixel "x<tab>y" on each line of the pixels' file: how
                // many pixels lie within a pixel and a half of a stroked shape whose pen is at most 0.01 mm wide on the
                // map, how many lie near only other objects, and how many near none, with the pens near them.
                float[] area = args[2].Split(',').Select(float.Parse).ToArray();
                int[] size = args[3].Split(',').Select(int.Parse).ToArray();
                float scale = size[0] / Math.Abs(area[2] - area[0]);
                PointF center = new PointF((area[0] + area[2]) / 2, (area[1] + area[3]) / 2);
                List<(string name, float width, SKPath outline)> objects = new List<(string, float, SKPath)>();
                foreach (PaletteSeparation separation in separations)
                    foreach (PaletteCutter nearCutter in separation.Cutters)
                        foreach (SymbolCoverage coverage in nearCutter.SymbolCoverages)
                            foreach (ClippingObject clippingObject in coverage.ClippingObjects) {
                                float width = -1;
                                if (clippingObject is StrokedShape stroked) {
                                    float[] m = clippingObject.Placement is SinglePlacement single ? single.Matrix.Elements : new float[] { float.NaN, 0, 0, float.NaN };
                                    width = stroked.Stroke.Width * (float)Math.Sqrt(Math.Abs(m[0] * m[3] - m[1] * m[2]));
                                }
                                foreach (FilledPath outline in clippingObject.GetOutlines(geometry, PaletteCutter.StrokeShapeTolerance))
                                    objects.Add(($"{separation.Color.Name}: {coverage.Symbol?.Definition?.Name}", width, ToSkPath(outline)));
                            }
                float reach = 1.5f / scale;
                int thin = 0, other = 0, none = 0;
                SortedDictionary<string, int> near = new SortedDictionary<string, int>();
                foreach (string line in File.ReadAllLines(args[4])) {
                    string[] xy = line.Split('\t');
                    float x = center.X + (float.Parse(xy[0]) + 0.5f - size[0] / 2f) / scale;
                    float y = center.Y - (float.Parse(xy[1]) + 0.5f - size[1] / 2f) / scale;
                    SKRect square = new SKRect(x - reach, y - reach, x + reach, y + reach);
                    using SKPath squarePath = new SKPath();
                    squarePath.AddRect(square);
                    List<(string name, float width)> nearby = new List<(string, float)>();
                    foreach ((string name, float width, SKPath outline) in objects) {
                        if (!outline.Bounds.IntersectsWith(square))
                            continue;
                        using SKPath common = squarePath.Op(outline, SKPathOp.Intersect);
                        if (common != null && !common.IsEmpty)
                            nearby.Add((name, width));
                    }
                    if (nearby.Any(o => o.width >= 0 && o.width <= 0.0105f))
                        ++thin;
                    else if (nearby.Count > 0)
                        ++other;
                    else
                        ++none;
                    foreach ((string name, float width) in nearby.Distinct()) {
                        string key = width < 0 ? $"{name} (filled)" : $"{name} (pen {width:0.####} mm)";
                        near[key] = near.TryGetValue(key, out int count) ? count + 1 : 1;
                    }
                }
                Console.WriteLine($"{thin} near a pen of at most 0.01 mm, {other} near only other objects, {none} near none");
                foreach (KeyValuePair<string, int> entry in near)
                    Console.WriteLine($"    {entry.Value} near {entry.Key}");
                return 0;
            }
            if (args[0] == "dropped") {
                // The stroked shapes whose union leaves out the middle of their path: for each, whether its stroke shape
                // holds that point, whether Skia simplifies the stroke shape with it, and whether the union of the
                // palette cutter holds it.
                for (int s = 0; s < separations.Count; ++s)
                    for (int c = 0; c < separations[s].Cutters.Count; ++c) {
                        PaletteCutter each = separations[s].Cutters[c];
                        using SKPath droppedUnion = Skia(((PathShape)each.Union.Shape).Parts, SKPathFillType.Winding);
                        foreach (SymbolCoverage coverage in each.SymbolCoverages)
                            foreach (ClippingObject clippingObject in coverage.ClippingObjects) {
                                if (!(clippingObject is StrokedShape stroked) || !(stroked.Shape is PathShape pathShape) || !(clippingObject.Placement is SinglePlacement single))
                                    continue;
                                List<GraphicsPathSegment> segments = PathCurves.GetFigures(pathShape.Parts).SelectMany(figure => figure).ToList();
                                if (segments.Count == 0)
                                    continue;
                                PointF local = PathCurves.PointAt(segments[segments.Count / 2], 0.5);
                                PointF[] mapped = { local };
                                single.Matrix.TransformPoints(mapped);
                                SKPoint middle = new SKPoint(mapped[0].X, mapped[0].Y);
                                if (droppedUnion.Contains(middle.X, middle.Y))
                                    continue;
                                FilledPath outline = clippingObject.GetOutlines(geometry, PaletteCutter.StrokeShapeTolerance).FirstOrDefault();
                                string inOutline = "no outline", inSimple = "-";
                                if (outline != null) {
                                    using SKPath outlinePath = ToSkPath(outline);
                                    inOutline = outlinePath.Contains(middle.X, middle.Y) ? "holds it" : "leaves it";
                                    IReadOnlyList<GraphicsPathPart> alone = geometry.Unite(new FilledPath[] { outline }, PaletteCutter.UnionTolerance);
                                    if (alone == null)
                                        inSimple = "gives none";
                                    else {
                                        using SKPath alonePath = Skia(alone, SKPathFillType.Winding);
                                        inSimple = alonePath.Contains(middle.X, middle.Y) ? "holds it" : "leaves it";
                                    }
                                }
                                Console.WriteLine($"{s}.{c} {coverage.Symbol?.Definition?.Name} ({coverage.Symbol?.Key}), pen {stroked.Stroke.Width:F3}, middle ({middle.X:F3}, {middle.Y:F3}): " +
                                                  $"stroke shape {inOutline}, its union alone {inSimple}, the union leaves it");
                            }
                    }
                return 0;
            }
            if (args[0] == "where") {
                // Where the union of one palette cutter differs from the outlines of its clipping objects: the map
                // coordinates of up to ten thick differing samples, and the clipping objects whose outlines lie there.
                PaletteCutter target = separations[int.Parse(args[2])].Cutters[int.Parse(args[3])];
                float whereSamples = args.Length > 4 ? float.Parse(args[4]) : 20;
                List<(ClippingObject clip, Symbol symbol, FilledPath outline)> all = new List<(ClippingObject, Symbol, FilledPath)>();
                foreach (SymbolCoverage coverage in target.SymbolCoverages)
                    foreach (ClippingObject clippingObject in coverage.ClippingObjects)
                        foreach (FilledPath outline in clippingObject.GetOutlines(geometry, PaletteCutter.StrokeShapeTolerance).Where(o => !o.Bounds.IsEmpty))
                            all.Add((clippingObject, coverage.Symbol, outline));
                List<SKPath> outlinePaths = all.Select(each => ToSkPath(each.outline)).ToList();
                using SKPath whereUnion = Skia(((PathShape)target.Union.Shape).Parts, SKPathFillType.Winding);
                List<SKPoint> points = new List<SKPoint>();
                long whereThick = CountThick(outlinePaths, whereUnion, whereSamples, null, points);
                Console.WriteLine($"{whereThick} thick samples");
                // The outline clusters by meetings, as PaletteCutter.Union makes them before the cuts of the stroke
                // shapes: the cluster of the outline that holds the first point, united by itself.
                if (points.Count > 0) {
                    OutlineIndex meetings = new OutlineIndex(all.Select(each => each.outline.Parts).ToList(), PaletteCutter.MeetingDistance, 8 * PaletteCutter.MeetingDistance);
                    int[] roots = meetings.ConnectMeetings(new List<OutlineIndex.CutEdge>(), 3 * PaletteCutter.MeetingDistance);
                    int holder = Enumerable.Range(0, all.Count).First(i => outlinePaths[i].Contains(points[0].X, points[0].Y));
                    List<int> members = Enumerable.Range(0, all.Count).Where(i => roots[i] == roots[holder]).ToList();
                    Console.WriteLine($"the cluster of outline {holder} has {members.Count} outlines, of {roots.Distinct().Count()} clusters");
                    IReadOnlyList<GraphicsPathPart> clusterUnion = geometry.Unite(members.Select(i => all[i].outline).ToList(), PaletteCutter.UnionTolerance);
                    if (clusterUnion == null)
                        Console.WriteLine("  its union by itself: none");
                    else {
                        using SKPath clusterPath = Skia(clusterUnion, SKPathFillType.Winding);
                        Console.WriteLine($"  its union by itself {(clusterPath.Contains(points[0].X, points[0].Y) ? "fills" : "leaves")} the first point");
                        // The union by pairs before OrientForNonzero, on the outlines with their conics made quadratic.
                        System.Reflection.MethodInfo unitePaths = typeof(Skia_PathGeometry).GetMethod("UnitePaths", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                        System.Reflection.MethodInfo quadratic = typeof(Skia_PathGeometry).GetMethod("MakeConicsQuadratic", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                        List<SKPath> quadratics = members.Select(i => (SKPath)quadratic.Invoke(null, new object[] { outlinePaths[i], PaletteCutter.UnionTolerance })).ToList();
                        using (SKPath byPairs = (SKPath)unitePaths.Invoke(null, new object[] { quadratics, PaletteCutter.UnionTolerance })) {
                            int contours = 0;
                            using (SKPath.Iterator iterator = byPairs.CreateIterator(false)) {
                                SKPoint[] scratch = new SKPoint[4];
                                SKPathVerb verb;
                                while ((verb = iterator.Next(scratch)) != SKPathVerb.Done)
                                    if (verb == SKPathVerb.Move) ++contours;
                            }
                            Console.WriteLine($"    by pairs, before OrientForNonzero: {contours} contours, {byPairs.FillType}, {(byPairs.Contains(points[0].X, points[0].Y) ? "fills" : "leaves")} the point");
                        }
                        // Each step of the union by pairs through Operate, with the contours of its result and the point.
                        System.Reflection.MethodInfo operate = typeof(Skia_PathGeometry).GetMethod("Operate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                        System.Reflection.MethodInfo isInAny = typeof(Skia_PathGeometry).GetMethod("IsInAny", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                        Func<SKPath[], SKPoint, bool> fillsAny = (Func<SKPath[], SKPoint, bool>)Delegate.CreateDelegate(typeof(Func<SKPath[], SKPoint, bool>), isInAny);
                        Func<SKPath[], SKPath> simplify = operands => operands[0].Simplify();
                        Func<SKPath[], SKPath> unite = operands => operands[0].Op(operands[1], SKPathOp.Union);
                        string Describe(SKPath path)
                        {
                            if (path == null) return "none";
                            int count = 0;
                            using (SKPath.Iterator iterator = path.CreateIterator(false)) {
                                SKPoint[] scratch = new SKPoint[4];
                                SKPathVerb verb;
                                while ((verb = iterator.Next(scratch)) != SKPathVerb.Done)
                                    if (verb == SKPathVerb.Move) ++count;
                            }
                            return $"{count} contours, {(path.Contains(points[0].X, points[0].Y) ? "fills" : "leaves")} the point";
                        }
                        List<SKPath> simples = quadratics.Select(q => (SKPath)operate.Invoke(null, new object[] { simplify, new SKPath[] { q }, PaletteCutter.UnionTolerance, fillsAny })).ToList();
                        for (int k = 0; k < simples.Count; ++k)
                            Console.WriteLine($"    simple {members[k]}: {Describe(simples[k])}");
                        SKPath pairA = (SKPath)operate.Invoke(null, new object[] { unite, new SKPath[] { simples[0], simples[1] }, PaletteCutter.UnionTolerance, fillsAny });
                        SKPath pairB = simples.Count > 3 ? (SKPath)operate.Invoke(null, new object[] { unite, new SKPath[] { simples[2], simples[3] }, PaletteCutter.UnionTolerance, fillsAny }) : null;
                        Console.WriteLine($"    pair A: {Describe(pairA)}; pair B: {Describe(pairB)}");
                        if (pairA != null && pairB != null) {
                            SKPath top = (SKPath)operate.Invoke(null, new object[] { unite, new SKPath[] { pairA, pairB }, PaletteCutter.UnionTolerance, fillsAny });
                            Console.WriteLine($"    top: {Describe(top)}");
                            using SKPath raw = pairA.Op(pairB, SKPathOp.Union);
                            Console.WriteLine($"    top as Skia gives it: {Describe(raw)}");
                            System.Reflection.MethodInfo contoursHold = typeof(Skia_PathGeometry).GetMethod("ContoursHold", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                            System.Reflection.MethodInfo fillHolds = typeof(Skia_PathGeometry).GetMethod("FillHolds", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                            object[] checkArgs = { new SKPath[] { pairA, pairB }, raw, 100 * PaletteCutter.UnionTolerance, fillsAny };
                            Console.WriteLine($"    on Skia's top: ContoursHold {(contoursHold == null ? "missing" : contoursHold.Invoke(null, checkArgs))}, FillHolds {fillHolds.Invoke(null, checkArgs)}");
                            using (SKPath.RawIterator iterator = pairB.CreateRawIterator()) {
                                SKPoint[] pts = new SKPoint[4];
                                SKPathVerb verb;
                                while ((verb = iterator.Next(pts)) != SKPathVerb.Done)
                                    Console.WriteLine($"      B {verb} {string.Join(" ", pts.Take(verb == SKPathVerb.Cubic ? 4 : verb == SKPathVerb.Quad || verb == SKPathVerb.Conic ? 3 : verb == SKPathVerb.Line ? 2 : 1).Select(q => $"({q.X:F4},{q.Y:F4})"))}");
                            }
                        }
                        foreach (List<GraphicsPathSegment> figure in PathCurves.GetFigures(clusterUnion)) {
                            using SKPath figurePath = Skia(PathCurves.GetParts(new[] { figure }), SKPathFillType.Winding);
                            double signed = 0;
                            foreach (GraphicsPathSegment segment in figure)
                                signed += (double)segment.Start.X * segment.End.Y - (double)segment.End.X * segment.Start.Y;
                            Console.WriteLine($"    contour of {figure.Count} lines and curves at {figurePath.Bounds}, {(signed > 0 ? "counterclockwise" : "clockwise")} by its chords, " +
                                              $"{(figurePath.Contains(points[0].X, points[0].Y) ? "holds" : "leaves")} the point");
                        }
                    }
                    // Each outline of the cluster, and its pairs united with SKPath.Op as they are, at the first point.
                    SKPoint first = points[0];
                    foreach (int member in members) {
                        StrokedShape strokedMember = all[member].clip as StrokedShape;
                        Console.WriteLine($"  outline {member}: {all[member].clip.GetType().Name} of {all[member].symbol?.Definition?.Name}" +
                                          $"{(strokedMember == null ? "" : $", pen {strokedMember.Stroke.Width:F3}")}, {all[member].outline.FillRule}, at {all[member].outline.Bounds}, " +
                                          $"{CountVerbs(outlinePaths[member])}, {(outlinePaths[member].Contains(first.X, first.Y) ? "holds" : "leaves")} the point");
                    }
                    for (int a = 0; a < members.Count; ++a)
                        for (int b = a + 1; b < members.Count; ++b) {
                            using SKPath pairUnion = outlinePaths[members[a]].Op(outlinePaths[members[b]], SKPathOp.Union);
                            Console.WriteLine($"  Op union of {members[a]} and {members[b]}: {(pairUnion == null ? "none" : (pairUnion.Contains(first.X, first.Y) ? "fills" : "leaves") + " the point")}");
                        }
                    foreach (int other in Enumerable.Range(0, all.Count).Where(i => outlinePaths[i].Bounds.Contains(points[0].X, points[0].Y)))
                        Console.WriteLine($"  outline {other} is in cluster {roots[other]}, the holder's is {roots[holder]}");
                }
                foreach (SKPoint point in points.Take(10)) {
                    bool inOutlines = outlinePaths.Any(path => path.Contains(point.X, point.Y)), inUnion = whereUnion.Contains(point.X, point.Y);
                    Console.WriteLine($"at ({point.X:F3}, {point.Y:F3}): outlines {(inOutlines ? "fill" : "leave")} it, the union {(inUnion ? "fills" : "leaves")} it");
                    for (int i = 0; i < all.Count; ++i) {
                        if (!outlinePaths[i].Bounds.Contains(point.X, point.Y))
                            continue;
                        (ClippingObject clip, Symbol symbol, FilledPath outline) = all[i];
                        StrokedShape stroked = clip as StrokedShape;
                        string pen = stroked == null ? "" : $", pen {stroked.Stroke.Width:F3}";
                        Console.WriteLine($"    {clip.GetType().Name} of {symbol?.Definition?.Name} ({symbol?.Key}){pen}, outline {outline.FillRule} at {outline.Bounds}, " +
                                          $"{(outlinePaths[i].Contains(point.X, point.Y) ? "holds" : "leaves")} the point");
                    }
                    // The union of the outlines whose bounds hold the point, by themselves.
                    List<FilledPath> near = Enumerable.Range(0, all.Count).Where(i => outlinePaths[i].Bounds.Contains(point.X, point.Y)).Select(i => all[i].outline).ToList();
                    IReadOnlyList<GraphicsPathPart> nearUnion = geometry.Unite(near, PaletteCutter.UnionTolerance);
                    if (nearUnion == null)
                        Console.WriteLine("    their union by themselves: none");
                    else {
                        using SKPath nearPath = Skia(nearUnion, SKPathFillType.Winding);
                        Console.WriteLine($"    their union by themselves {(nearPath.Contains(point.X, point.Y) ? "fills" : "leaves")} the point");
                    }
                }
                return 0;
            }
            if (args[0] == "all") {
                // Each palette cutter's union as PaletteCutter.Union makes it, against the outlines of the clipping
                // objects that it takes.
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
        return CountThick(operands, result, samplesPerMm, imageFile, null);
    }

    // CountThick, which also adds the map coordinates of each thick differing sample to points, when it is given.
    static long CountThick(List<SKPath> operands, SKPath result, float samplesPerMm, string imageFile, List<SKPoint> points)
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
                if (all) {
                    ++thick;
                    points?.Add(new SKPoint((float)(bounds.Left + (x - 1 + 0.5) / scale), (float)(bounds.Top + (y - 1 + 0.5) / scale)));
                }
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

    // Whether the union leaves a clipping object out: a stroked path shorter than the limit of a version of
    // PaletteCutter that has one (IsShortStrokedPath), and otherwise none, as the union takes every clipping object.
    static bool IsShort(ClippingObject clippingObject)
    {
        System.Reflection.MethodInfo rule = typeof(PaletteCutter).GetMethod("IsShortStrokedPath", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        return rule != null && (bool)rule.Invoke(null, new object[] { clippingObject });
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
