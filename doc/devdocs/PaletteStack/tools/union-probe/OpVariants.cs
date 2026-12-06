using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using PurplePen.MapModel;
using SkiaSharp;

// The union of two saved operands under each symmetry of the square, in both orders and with the operands reversed,
// each checked with samples and with the check of the path operations.
//   opvariants <operands.bin> [samples per mm]
public static class OpVariants
{
    static readonly Type boundariesType = typeof(Skia_PathGeometry).GetNestedType("Boundaries", BindingFlags.NonPublic);
    static readonly MethodInfo hold = boundariesType.GetMethod("Hold");
    static readonly float LineDistance = PaletteCutter.UnionTolerance *
        (float)typeof(Skia_PathGeometry).GetField("LineDistanceInTolerances", BindingFlags.NonPublic | BindingFlags.Static).GetRawConstantValue();

    public static int Run(string file, float samplesPerMm)
    {
        SKPath[] saved = Minimize.ReadBinary(file);
        SKPath a = saved[0], b = saved[1];
        Console.WriteLine($"A: {a.PointCount} points, {a.FillType}, {a.Bounds}; B: {b.PointCount} points, {b.FillType}, {b.Bounds}");
        object boundaries = Activator.CreateInstance(boundariesType, new object[] { new SKPath[] { a, b }, LineDistance });
        SKMatrix[] symmetries = {
            SKMatrix.Identity,
            new SKMatrix(0, -1, 0, 1, 0, 0, 0, 0, 1), new SKMatrix(-1, 0, 0, 0, -1, 0, 0, 0, 1), new SKMatrix(0, 1, 0, -1, 0, 0, 0, 0, 1),
            new SKMatrix(-1, 0, 0, 0, 1, 0, 0, 0, 1), new SKMatrix(1, 0, 0, 0, -1, 0, 0, 0, 1), new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            new SKMatrix(0, -1, 0, -1, 0, 0, 0, 0, 1) };
        string[] names = { "as they are", "turned 90", "turned 180", "turned 270", "reflected in y", "reflected in x", "reflected in y = x", "reflected in y = -x" };
        for (int s = 0; s < symmetries.Length; ++s) {
            foreach (bool swapped in new[] { false, true })
                foreach (bool reversed in new[] { false, true }) {
                    using SKPath first = Moved(swapped ? b : a, symmetries[s], reversed), second = Moved(swapped ? a : b, symmetries[s], reversed);
                    SKPath result = first.Op(second, SKPathOp.Union);
                    if (result != null) {
                        symmetries[s].TryInvert(out SKMatrix back);
                        result.Transform(back);
                    }
                    long thick = result == null ? -1 : Program.CountThickPublic(new List<SKPath> { a, b }, result, samplesPerMm, null);
                    bool held = result != null && (bool)hold.Invoke(boundaries, new object[] { result });
                    Console.WriteLine($"{names[s]}{(swapped ? ", B with A" : "")}{(reversed ? ", reversed" : "")}: " +
                                      $"{(result == null ? "no result" : thick + " thick samples, " + (held ? "held" : "refused"))}");
                    result?.Dispose();
                }
        }
        return 0;
    }

    static SKPath Moved(SKPath path, SKMatrix matrix, bool reversed)
    {
        SKPath moved = new SKPath(path);
        moved.Transform(matrix);
        if (!reversed)
            return moved;
        SKPath turned = new SKPath { FillType = path.FillType };
        turned.AddPathReverse(moved);
        moved.Dispose();
        return turned;
    }
}
