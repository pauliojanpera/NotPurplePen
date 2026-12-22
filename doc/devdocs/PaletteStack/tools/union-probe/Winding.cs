using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;

// The union of a palette cutter as Skia_PathGeometry makes it, checked as the path operations give it (even-odd) and
// after ToWinding (nonzero).
public static class Winding
{
    public static int Run(PaletteCutter cutter, Skia_PathGeometry geometry, float samples)
    {
        MethodInfo unite = typeof(Skia_PathGeometry).GetMethod("UnitePaths", BindingFlags.NonPublic | BindingFlags.Static);
        MethodInfo quadratic = typeof(Skia_PathGeometry).GetMethod("MakeConicsQuadratic", BindingFlags.NonPublic | BindingFlags.Static);
        List<SKPath> expected = new List<SKPath>();
        foreach (SymbolCoverage coverage in cutter.SymbolCoverages)
            foreach (ClippingObject clippingObject in coverage.ClippingObjects)
                foreach (FilledPath outline in clippingObject.GetOutlines(geometry, PaletteCutter.StrokeShapeTolerance))
                    if (!outline.Bounds.IsEmpty) expected.Add(Program.ToSkPathPublic(outline));
        List<SKPath> inputs = expected.Select(p => (SKPath)quadratic.Invoke(null, new object[] { p, PaletteCutter.UnionTolerance })).ToList();
        SKPath union = (SKPath)unite.Invoke(null, new object[] { inputs });
        Console.WriteLine($"raw union fill {union?.FillType}: {Program.CountThickPublic(expected, union, samples, "raw")} thick samples");
        SKPath winding = union.ToWinding();
        Console.WriteLine($"after ToWinding, fill {winding?.FillType}: {Program.CountThickPublic(expected, winding, samples, "winding")} thick samples");
        winding.FillType = SKPathFillType.EvenOdd;
        Console.WriteLine($"ToWinding drawn even-odd: {Program.CountThickPublic(expected, winding, samples, null)} thick samples");
        return 0;
    }
}
