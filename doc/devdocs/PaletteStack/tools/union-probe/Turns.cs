using System;
using System.Collections.Generic;
using SkiaSharp;

// The failing operations with their operands turned by quarter turns, which take floats to floats exactly.
public static class Turns
{
    public static readonly SKMatrix[] QuarterTurns = {
        SKMatrix.Identity,
        new SKMatrix(0, -1, 0, 1, 0, 0, 0, 0, 1),   // (x, y) -> (-y, x)
        new SKMatrix(-1, 0, 0, 0, -1, 0, 0, 0, 1),  // (x, y) -> (-x, -y)
        new SKMatrix(0, 1, 0, -1, 0, 0, 0, 0, 1),   // (x, y) -> (y, -x)
    };

    public static int Run(string simplifyFile, string pairFile)
    {
        SKPath outline = Minimize.ReadBinary(simplifyFile)[0];
        SKPath[] pair = Minimize.ReadBinary(pairFile);
        for (int turn = 0; turn < 4; ++turn) {
            SKMatrix forward = QuarterTurns[turn];
            forward.TryInvert(out SKMatrix back);
            using SKPath turned = new SKPath(outline);
            turned.Transform(forward);
            using SKPath simple = turned.Simplify();
            simple?.Transform(back);
            long thick = simple == null ? -1 : Program.CountThickPublic(new List<SKPath> { outline }, simple, 40, null);
            using SKPath a = new SKPath(pair[0]), b = new SKPath(pair[1]);
            a.Transform(forward); b.Transform(forward);
            using SKPath union = a.Op(b, SKPathOp.Union);
            union?.Transform(back);
            long thickPair = union == null ? -1 : Program.CountThickPublic(new List<SKPath> { pair[0], pair[1] }, union, 400, null);
            Console.WriteLine($"turn {turn * 90}: simplify of outline 52 {thick}, union of the pair {thickPair}");
        }
        return 0;
    }
}
