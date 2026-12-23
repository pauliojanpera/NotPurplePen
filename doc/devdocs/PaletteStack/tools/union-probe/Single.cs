using System;
using System.Collections.Generic;
using SkiaSharp;

// Variants of the Simplify of one outline.
//   single <outline.bin>
public static class Single
{
    public static int Run(string file)
    {
        SKPath outline = Minimize.ReadBinary(file)[0];
        Check("simplify as it is", outline, () => outline.Simplify());
        Check("op union with nothing", outline, () => outline.Op(new SKPath(), SKPathOp.Union));
        foreach (float shift in new[] { 1e-5f, 1e-4f, 1e-3f })
            Check($"moved {shift}", outline, () => { var m = new SKPath(outline); m.Transform(SKMatrix.CreateTranslation(shift, shift)); var r = m.Simplify(); r?.Transform(SKMatrix.CreateTranslation(-shift, -shift)); return r; });
        Check("rotated 1e-4 rad", outline, () => { var m = new SKPath(outline); m.Transform(SKMatrix.CreateRotation(1e-4f)); var r = m.Simplify(); r?.Transform(SKMatrix.CreateRotation(-1e-4f)); return r; });
        Check("even-odd fill", outline, () => { var m = new SKPath(outline) { FillType = SKPathFillType.EvenOdd }; return m.Simplify(); });
        return 0;
    }

    static void Check(string name, SKPath outline, Func<SKPath> make)
    {
        SKPath result = make();
        long thick = result == null ? -1 : Program.CountThickPublic(new List<SKPath> { outline }, result, 40, null);
        Console.WriteLine($"{name}: {(result == null ? "no result" : thick + " thick samples")}");
    }
}
