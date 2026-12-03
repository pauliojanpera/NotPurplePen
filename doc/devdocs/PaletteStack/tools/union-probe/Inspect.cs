using System;
using System.Collections.Generic;
using System.IO;
using SkiaSharp;

// Describe the operands of a saved group: their fill types, their verbs, and whether each simplifies right alone.
public static class Inspect
{
    public static int Run(string file)
    {
        SKPath[] paths = Minimize.ReadBinary(file);
        for (int i = 0; i < paths.Length && i < 12; ++i) {
            SKPath p = paths[i];
            int[] counts = new int[7];
            using (SKPath.RawIterator it = p.CreateRawIterator()) { SKPoint[] q = new SKPoint[4]; SKPathVerb v; while ((v = it.Next(q)) != SKPathVerb.Done) counts[(int)v]++; }
            using SKPath simple = p.Simplify();
            long thick = simple == null ? -1 : Program.CountThickPublic(new List<SKPath> { p }, simple, 200, null);
            Console.WriteLine($"{i}: {p.FillType} {p.Bounds} contours {counts[0]} lines {counts[1]} quads {counts[2]} conics {counts[3]} cubics {counts[4]}; simplified alone: {thick}");
        }
        return 0;
    }
}
