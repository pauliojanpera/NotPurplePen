using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;

// The simplification of each outline of a palette cutter as Unite makes it, and of the outline turned the other way,
// each checked with samples, with the sign of the area of the outline.
//   unite <map> <separation index> <cutter index> <results folder> orientcheck [samples per mm]
public static class OrientCheck
{
    static readonly MethodInfo isShort = typeof(PaletteCutter).GetMethod("IsShortStrokedPath", BindingFlags.NonPublic | BindingFlags.Static);
    static readonly MethodInfo getPath = typeof(Skia_GraphicsTarget).GetMethod("GetPath", BindingFlags.NonPublic | BindingFlags.Static);
    static readonly MethodInfo makeConicsQuadratic = typeof(Skia_PathGeometry).GetMethod("MakeConicsQuadratic", BindingFlags.NonPublic | BindingFlags.Static);

    public static int Run(PaletteCutter cutter, Skia_PathGeometry geometry, string results, float samplesPerMm)
    {
        Directory.CreateDirectory(results);
        Stopwatch watch = Stopwatch.StartNew();
        int count = 0, wrongAsIs = 0, wrongTurned = 0, wrongBoth = 0, wrongPositive = 0, wrongNegative = 0, negative = 0;
        foreach (SymbolCoverage coverage in cutter.SymbolCoverages)
            foreach (ClippingObject clippingObject in coverage.ClippingObjects) {
                if (isShort != null && (bool)isShort.Invoke(null, new object[] { clippingObject }))
                    continue;
                foreach (FilledPath outline in clippingObject.GetOutlines(geometry, PaletteCutter.StrokeShapeTolerance).Where(o => !o.Bounds.IsEmpty)) {
                    ++count;
                    using SKPath withConics = (SKPath)getPath.Invoke(null, new object[] { new List<GraphicsPathPart>(outline.Parts), outline.FillRule });
                    using SKPath path = (SKPath)makeConicsQuadratic.Invoke(null, new object[] { withConics, PaletteCutter.UnionTolerance });
                    using SKPath turned = new SKPath { FillType = path.FillType };
                    turned.AddPathReverse(path);
                    double area = SignedArea(path);
                    if (area < 0) ++negative;
                    long asIs = Thick(path, samplesPerMm), turnedThick = Thick(turned, samplesPerMm);
                    if (asIs != 0) ++wrongAsIs;
                    if (turnedThick != 0) ++wrongTurned;
                    if (asIs != 0 && turnedThick != 0) ++wrongBoth;
                    long positive = area >= 0 ? asIs : turnedThick, negativeThick = area >= 0 ? turnedThick : asIs;
                    if (positive != 0) ++wrongPositive;
                    if (negativeThick != 0) ++wrongNegative;
                    if (asIs != 0 || turnedThick != 0)
                        Console.WriteLine($"{clippingObject} of {coverage.Symbol.Definition.Name} at {outline.Bounds}: area {area:F4}, as it is {asIs}, turned {turnedThick}");
                }
            }
        Console.WriteLine($"{count} outlines ({negative} with a negative area) in {watch.Elapsed.TotalSeconds:F1} s: wrong as they are {wrongAsIs}, " +
                          $"turned {wrongTurned}, both ways {wrongBoth}; with a positive area {wrongPositive}, with a negative area {wrongNegative}");
        return 0;
    }

    static long Thick(SKPath path, float samplesPerMm)
    {
        using SKPath simple = path.Simplify();
        return simple == null ? -1 : Program.CountThickPublic(new List<SKPath> { path }, simple, samplesPerMm, null);
    }

    // The signed area of a path by its control polygons flattened: lines as they are, curves by 16 chords.
    internal static double SignedArea(SKPath path)
    {
        double sum = 0;
        SKPoint start = SKPoint.Empty, current = SKPoint.Empty;
        using SKPath.RawIterator iterator = path.CreateRawIterator();
        SKPoint[] p = new SKPoint[4];
        SKPathVerb verb;
        void Edge(SKPoint a, SKPoint b) { sum += (double)a.X * b.Y - (double)b.X * a.Y; }
        while ((verb = iterator.Next(p)) != SKPathVerb.Done) {
            switch (verb) {
                case SKPathVerb.Move:
                    if (current != start) Edge(current, start);
                    start = current = p[0];
                    break;
                case SKPathVerb.Line: Edge(current, p[1]); current = p[1]; break;
                case SKPathVerb.Quad:
                case SKPathVerb.Conic:
                case SKPathVerb.Cubic: {
                    int last = verb == SKPathVerb.Cubic ? 3 : 2;
                    SKPoint previous = current;
                    for (int i = 1; i <= 16; ++i) {
                        double t = i / 16.0, u = 1 - t;
                        SKPoint q = verb == SKPathVerb.Cubic
                            ? new SKPoint((float)(u * u * u * p[0].X + 3 * u * u * t * p[1].X + 3 * u * t * t * p[2].X + t * t * t * p[3].X),
                                          (float)(u * u * u * p[0].Y + 3 * u * u * t * p[1].Y + 3 * u * t * t * p[2].Y + t * t * t * p[3].Y))
                            : new SKPoint((float)(u * u * p[0].X + 2 * u * t * p[1].X + t * t * p[2].X), (float)(u * u * p[0].Y + 2 * u * t * p[1].Y + t * t * p[2].Y));
                        Edge(previous, q);
                        previous = q;
                    }
                    current = p[last];
                    break;
                }
                case SKPathVerb.Close: Edge(current, start); current = start; break;
            }
        }
        if (current != start) Edge(current, start);
        return sum / 2;
    }
}
