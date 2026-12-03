using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;

// Over all palette cutters of a map: the Simplify of each outline, with and without the inner join spikes of the
// stroker removed, checked against the outline.
public static class Spikes
{
    // Remove the spikes "L pivot, L pivot - after" that the stroker draws through the pivot of an inner join: a line out
    // to a point and a line back, each as long as the radius within a tolerance, which turn by more than 90 degrees.
    public static float SmoothJoin = 0.5f;
    public static bool CheckLengths = false;

    // The distance between the ends of a verb.
    static float Chord((SKPathVerb verb, SKPoint[] p, float w) v)
    {
        switch (v.verb) {
            case SKPathVerb.Line: return SKPoint.Distance(v.p[0], v.p[1]);
            case SKPathVerb.Quad: case SKPathVerb.Conic: return SKPoint.Distance(v.p[0], v.p[2]);
            case SKPathVerb.Cubic: return SKPoint.Distance(v.p[0], v.p[3]);
            default: return 0;
        }
    }

    public static SKPath RemoveSpikes(SKPath path, float radius, out int removed)
    {
        removed = 0;
        List<(SKPathVerb verb, SKPoint[] p, float w)> verbs = new List<(SKPathVerb, SKPoint[], float)>();
        using (SKPath.RawIterator it = path.CreateRawIterator()) {
            SKPoint[] p = new SKPoint[4];
            SKPathVerb verb;
            while ((verb = it.Next(p)) != SKPathVerb.Done)
                verbs.Add((verb, (SKPoint[])p.Clone(), verb == SKPathVerb.Conic ? it.ConicWeight() : 0));
        }
        SKPath result = new SKPath { FillType = path.FillType };
        for (int i = 0; i < verbs.Count; ++i) {
            var (verb, p, w) = verbs[i];
            if (verb == SKPathVerb.Line && i + 1 < verbs.Count && verbs[i + 1].verb == SKPathVerb.Line && i > 0 && i + 2 < verbs.Count) {
                SKPoint a = p[0], b = p[1], c = verbs[i + 1].p[1];
                float ab = SKPoint.Distance(a, b), bc = SKPoint.Distance(b, c), ac = SKPoint.Distance(a, c);
                float before = Chord(verbs[i - 1]), after = Chord(verbs[i + 2]);
                if (Math.Abs(bc - radius) < radius * 1e-3 && Math.Abs(ab - radius) < radius * 1e-3 && ac < radius * SmoothJoin &&
                    (!CheckLengths || (before >= ac && after >= ac))) {
                    result.LineTo(c);
                    ++i;
                    ++removed;
                    continue;
                }
            }
            switch (verb) {
                case SKPathVerb.Move: result.MoveTo(p[0]); break;
                case SKPathVerb.Line: result.LineTo(p[1]); break;
                case SKPathVerb.Quad: result.QuadTo(p[1], p[2]); break;
                case SKPathVerb.Conic: result.ConicTo(p[1], p[2], w); break;
                case SKPathVerb.Cubic: result.CubicTo(p[1], p[2], p[3]); break;
                case SKPathVerb.Close: result.Close(); break;
            }
        }
        return result;
    }

    public static int Run(IReadOnlyList<PaletteSeparation> separations, Skia_PathGeometry geometry, float samplesPerMm)
    {
        int outlines = 0, wrongPlain = 0, wrongClean = 0, changedByRemoval = 0, spikes = 0;
        Stopwatch watch = Stopwatch.StartNew();
        foreach (PaletteSeparation separation in separations)
            foreach (PaletteCutter cutter in separation.Cutters)
                foreach (SymbolCoverage coverage in cutter.SymbolCoverages)
                    foreach (ClippingObject clippingObject in coverage.ClippingObjects) {
                        StrokedShape stroked = clippingObject as StrokedShape;
                        if (stroked == null || stroked.Stroke.Width == 0)
                            continue;
                        foreach (FilledPath outline in clippingObject.GetOutlines(geometry, PaletteCutter.StrokeShapeTolerance)) {
                            if (outline.Bounds.IsEmpty) continue;
                            ++outlines;
                            using SKPath path = Program.ToSkPathPublic(outline);
                            using SKPath simple = path.Simplify();
                            long plain = simple == null ? -1 : Program.CountThickPublic(new List<SKPath> { path }, simple, samplesPerMm, null);
                            if (plain != 0) ++wrongPlain;
                            // The radius in the coordinates of the map: the pen's width times the scale of the placement.
                            float radius = stroked.Stroke.Width / 2 * Scale(clippingObject.Placement);
                            using SKPath clean = RemoveSpikes(path, radius, out int removed);
                            spikes += removed;
                            if (removed > 0) {
                                long change = Program.CountThickPublic(new List<SKPath> { path }, clean, samplesPerMm, null);
                                if (change != 0) ++changedByRemoval;
                            }
                            using SKPath cleanSimple = clean.Simplify();
                            long cleaned = cleanSimple == null ? -1 : Program.CountThickPublic(new List<SKPath> { path }, cleanSimple, samplesPerMm, null);
                            if (cleaned != 0) {
                                ++wrongClean;
                                Console.WriteLine($"  still wrong: {clippingObject} of {coverage.Symbol.Definition.Name} at {outline.Bounds}: {cleaned}");
                                Directory.CreateDirectory("spikes-out");
                                Minimize.WriteBinary(Path.Combine("spikes-out", $"wrong-{wrongClean}.bin"), clean);
                                File.WriteAllText(Path.Combine("spikes-out", $"wrong-{wrongClean}.txt"), $"{stroked.Stroke}\n{((PathShape)(stroked.Shape is OffsetPathShape o ? o.OffsetCurve : stroked.Shape)).Parts.Count}\n" + string.Join("\n", ((PathShape)(stroked.Shape is OffsetPathShape o2 ? o2.OffsetCurve : stroked.Shape)).Parts.Select(part => part.Kind + " " + string.Join(" ", (part.Points ?? new System.Drawing.PointF[0]).Select(q => $"{q.X:F5},{q.Y:F5}")))));
                            }
                        }
                    }
        Console.WriteLine($"{outlines} stroke outlines: Simplify wrong {wrongPlain}, after the spikes are removed wrong {wrongClean}; {spikes} spikes removed, the removal changed {changedByRemoval} outlines; {watch.Elapsed.TotalSeconds:F0} s");
        return 0;
    }

    static float Scale(Placement placement)
    {
        SinglePlacement single = placement as SinglePlacement ?? ((RepeatedPlacement)placement).Expand()[0];
        float[] e = single.Matrix.Elements;
        return (float)Math.Sqrt(Math.Abs(e[0] * e[3] - e[1] * e[2]));
    }
}
