using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using NUnit.Framework;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;
using TestingUtils;

namespace Map_Skia.Tests
{
    // Tests of the union of a palette cutter (PaletteCutter.Union) and of the stroke shape (StrokedShape.GetStrokeShapes),
    // which Skia makes through the geometric conversions of Graphics2D (Skia_PathGeometry), ticket 032. A union is
    // checked against the clipping objects that it unites with samples without antialiasing: a sample differs where the
    // union covers it and no clipping object does, or the other way, and a differing sample whose eight neighbours all
    // differ is thick. An outline differs from its exact form by less than a sample along its edges, so a right union has
    // no thick differing sample, and a wrong one, as the union of the contour lines of LordHill.ocd in phase 0 of the
    // flattening work, has areas of them.
    [TestFixture]
    public class PaletteCutterUnionTests
    {
        // Make a map with the geometric conversions of Skia and one palette color, black.
        // black: receives the palette color.
        static Map CreateMap(out SymColor black)
        {
            Map map = new Map(new Skia_TextMetrics(), null, new Skia_PathGeometry());
            using (map.Write())
                black = map.AddColor("Black", 1, 0, 0, 0, 1, false);
            return map;
        }

        // A closed path through corners.
        // coordinates: the corners, x and y in turn.
        static SymPath ClosedPath(params float[] coordinates)
        {
            PointF[] points = new PointF[coordinates.Length / 2 + 1];
            for (int i = 0; i < coordinates.Length / 2; ++i)
                points[i] = new PointF(coordinates[2 * i], coordinates[2 * i + 1]);
            points[points.Length - 1] = points[0];
            return new SymPath(points);
        }

        // Add an area symbol definition filled with a palette color, and its areas.
        // map: the map, within Map.Write.
        // color: the palette color.
        // areas: the areas.
        static void AddFilledAreas(Map map, SymColor color, params SymPathWithHoles[] areas)
        {
            AreaSymDef symdef = new AreaSymDef("Area", "401.0", color, null);
            map.AddSymdef(symdef);
            foreach (SymPathWithHoles area in areas)
                map.AddSymbol(new AreaSymbol(symdef, area, 0, new PointF()));
        }

        // The only palette cutter of the full coverage of the first palette separation that has one.
        // map: the map, within Map.Read.
        static PaletteCutter FullCoverageCutter(Map map)
        {
            return map.PaletteSeparations.Where(separation => separation.Cutters.Count > 0).First()
                      .Cutters.First(cutter => cutter.Prototype == CoveragePrototype.FullCoverage);
        }

        // The Skia path of the parts of a path, with a fill rule.
        // parts: the parts.
        // fillRule: the fill rule.
        static SKPath ToSkPath(IReadOnlyList<GraphicsPathPart> parts, AreaFillMode fillRule)
        {
            SKPath path = new SKPath { FillType = (fillRule == AreaFillMode.Alternate) ? SKPathFillType.EvenOdd : SKPathFillType.Winding };
            foreach (GraphicsPathPart part in parts) {
                switch (part.Kind) {
                    case GraphicsPathPartKind.Start:
                        path.MoveTo(part.Points[0].X, part.Points[0].Y);
                        break;
                    case GraphicsPathPartKind.Lines:
                        foreach (PointF point in part.Points)
                            path.LineTo(point.X, point.Y);
                        break;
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
                    case GraphicsPathPartKind.Close:
                        path.Close();
                        break;
                }
            }
            return path;
        }

        // The path of the union of a palette cutter.
        // cutter: the palette cutter.
        // fillRule: the fill rule with which the path fills.
        static SKPath UnionPath(PaletteCutter cutter, AreaFillMode fillRule)
        {
            FilledShape union = (FilledShape)cutter.Union;
            return ToSkPath(((PathShape)union.Shape).Parts, fillRule);
        }

        // The outlines of the clipping objects of a palette cutter that its union takes, as Skia paths in the coordinates of
        // the map: all but the stroked paths shorter than PaletteCutter.ShortestStrokedPath.
        // cutter: the palette cutter.
        // pathGeometry: the geometric conversions.
        static List<SKPath> Outlines(PaletteCutter cutter, IPathGeometry pathGeometry)
        {
            List<SKPath> outlines = new List<SKPath>();
            foreach (SymbolCoverage coverage in cutter.SymbolCoverages) {
                foreach (ClippingObject clippingObject in coverage.ClippingObjects) {
                    if (PaletteCutter.IsShortStrokedPath(clippingObject))
                        continue;
                    foreach (FilledPath outline in clippingObject.GetOutlines(pathGeometry, PaletteCutter.StrokeShapeTolerance))
                        outlines.Add(ToSkPath(outline.Parts, outline.FillRule));
                }
            }
            return outlines;
        }

        // The number of thick differing samples between paths and one path, drawn without antialiasing over the bounds of
        // all of them, at most 25 million samples, at a number of samples for each millimetre.
        // expected: the paths that the result should cover together.
        // result: the path.
        // samplesPerMillimetre: the number of samples for each millimetre.
        static long CountThickDifferingSamples(IReadOnlyList<SKPath> expected, SKPath result, double samplesPerMillimetre)
        {
            SKRect bounds = result.Bounds;
            foreach (SKPath path in expected)
                bounds = bounds.IsEmpty ? path.Bounds : SKRect.Union(bounds, path.Bounds);
            double scale = samplesPerMillimetre;
            if (bounds.Width * bounds.Height * scale * scale > 25E6)
                scale = Math.Sqrt(25E6 / (bounds.Width * bounds.Height));
            int width = (int)Math.Ceiling(bounds.Width * scale) + 2, height = (int)Math.Ceiling(bounds.Height * scale) + 2;
            byte[] expectedSamples = Draw(expected, bounds, scale, width, height);
            byte[] resultSamples = Draw(new SKPath[] { result }, bounds, scale, width, height);

            long thick = 0;
            for (int y = 1; y < height - 1; ++y) {
                for (int x = 1; x < width - 1; ++x) {
                    bool allDiffer = true;
                    for (int dy = -1; dy <= 1 && allDiffer; ++dy) {
                        for (int dx = -1; dx <= 1 && allDiffer; ++dx) {
                            int index = (y + dy) * width + x + dx;
                            allDiffer = (expectedSamples[index] != 0) != (resultSamples[index] != 0);
                        }
                    }
                    if (allDiffer)
                        ++thick;
                }
            }
            return thick;
        }

        // Draw paths without antialiasing into samples of one byte each.
        static byte[] Draw(IEnumerable<SKPath> paths, SKRect bounds, double scale, int width, int height)
        {
            using (SKBitmap bitmap = new SKBitmap(width, height, SKColorType.Alpha8, SKAlphaType.Premul)) {
                using (SKCanvas canvas = new SKCanvas(bitmap)) {
                    canvas.Clear(SKColors.Transparent);
                    canvas.Translate(1, 1);
                    canvas.Scale((float)scale);
                    canvas.Translate(-bounds.Left, -bounds.Top);
                    using (SKPaint paint = new SKPaint { Color = SKColors.Black, IsAntialias = false })
                        foreach (SKPath path in paths)
                            canvas.DrawPath(path, paint);
                }
                return bitmap.Bytes;
            }
        }

        // The number of figures of a path.
        static int CountFigures(IReadOnlyList<GraphicsPathPart> parts)
        {
            return parts.Count(part => part.Kind == GraphicsPathPartKind.Start);
        }

        [Test]
        public void UnionOfOverlappingAreasIsOneOutline()
        {
            Map map = CreateMap(out SymColor black);
            using (map.Write())
                AddFilledAreas(map, black, new SymPathWithHoles(ClosedPath(0, 0, 4, 0, 4, 4, 0, 4), null),
                               new SymPathWithHoles(ClosedPath(2, 2, 6, 2, 6, 6, 2, 6), null));

            using (map.Read()) {
                PaletteCutter cutter = FullCoverageCutter(map);
                IReadOnlyList<GraphicsPathPart> parts = ((PathShape)cutter.Union.Shape).Parts;
                Assert.That(CountFigures(parts), Is.EqualTo(1), "the union of two overlapping squares is one outline");
                using (SKPath union = UnionPath(cutter, AreaFillMode.Winding))
                    Assert.That(CountThickDifferingSamples(Outlines(cutter, map.PathGeometry), union, 100), Is.EqualTo(0));
            }
        }

        [Test]
        public void UnionIsExplicit()
        {
            // An area with a hole under the even-odd rule, and an area that covers half of the hole: the union keeps the
            // other half of the hole, and its holes wind against the outlines, so both fill rules fill the same points.
            Map map = CreateMap(out SymColor black);
            using (map.Write())
                AddFilledAreas(map, black, new SymPathWithHoles(ClosedPath(0, 0, 10, 0, 10, 10, 0, 10), new SymPath[] { ClosedPath(3, 3, 7, 3, 7, 7, 3, 7) }),
                               new SymPathWithHoles(ClosedPath(2, 2, 5, 2, 5, 8, 2, 8), null));

            using (map.Read()) {
                PaletteCutter cutter = FullCoverageCutter(map);
                List<SKPath> outlines = Outlines(cutter, map.PathGeometry);
                using (SKPath nonzero = UnionPath(cutter, AreaFillMode.Winding))
                using (SKPath evenOdd = UnionPath(cutter, AreaFillMode.Alternate)) {
                    Assert.That(CountThickDifferingSamples(outlines, nonzero, 100), Is.EqualTo(0), "the union under the nonzero rule");
                    Assert.That(CountThickDifferingSamples(outlines, evenOdd, 100), Is.EqualTo(0), "the union under the even-odd rule");
                }
            }
        }

        [Test]
        public void UnionKeepsTheCurves()
        {
            // Two overlapping circles of a point symbol: the union is two arcs, as curves, and no polyline.
            Map map = CreateMap(out SymColor black);
            using (map.Write()) {
                Glyph glyph = new Glyph();
                glyph.AddFilledCircle(black, new PointF(0, 0), 4);
                glyph.ConstructionComplete();
                PointSymDef symdef = new PointSymDef("Dot", "501.0", glyph, false);
                map.AddSymdef(symdef);
                map.AddSymbol(new PointSymbol(symdef, new PointF(0, 0), 0, null));
                map.AddSymbol(new PointSymbol(symdef, new PointF(3, 0), 0, null));
            }

            using (map.Read()) {
                PaletteCutter cutter = FullCoverageCutter(map);
                IReadOnlyList<GraphicsPathPart> parts = ((PathShape)cutter.Union.Shape).Parts;
                Assert.That(CountFigures(parts), Is.EqualTo(1));
                int curves = parts.Where(part => part.Kind == GraphicsPathPartKind.Quadratics || part.Kind == GraphicsPathPartKind.Beziers ||
                                                 part.Kind == GraphicsPathPartKind.Conics).Sum(part => part.Points.Length / 2);
                int lines = parts.Where(part => part.Kind == GraphicsPathPartKind.Lines).Sum(part => part.Points.Length);
                Assert.That(curves, Is.GreaterThan(0), "the arcs are curves");
                Assert.That(lines, Is.LessThanOrEqualTo(2), "no arc is a polyline");
                using (SKPath union = UnionPath(cutter, AreaFillMode.Winding))
                    Assert.That(CountThickDifferingSamples(Outlines(cutter, map.PathGeometry), union, 200), Is.EqualTo(0));
            }
        }

        [Test]
        public void UnionIsADerivedValue()
        {
            Map map = CreateMap(out SymColor black);
            using (map.Write())
                AddFilledAreas(map, black, new SymPathWithHoles(ClosedPath(0, 0, 4, 0, 4, 4, 0, 4), null));

            PaletteCutter cutter;
            using (map.Read()) {
                cutter = FullCoverageCutter(map);
                Assert.That(cutter.Union, Is.SameAs(cutter.Union), "the second read gives the union that the first made");
            }
            using (map.Write())
                AddFilledAreas(map, black, new SymPathWithHoles(ClosedPath(5, 5, 6, 5, 6, 6, 5, 6), null));
            using (map.Read()) {
                Assert.Throws<MapUsageException>(() => { ClippingObject union = cutter.Union; }, "a change of the map makes the union invalid");
                Assert.That(CountFigures(((PathShape)FullCoverageCutter(map).Union.Shape).Parts), Is.EqualTo(2));
            }
        }

        [Test]
        public void UnionNeedsTheGeometricConversions()
        {
            Map map = new Map(new Skia_TextMetrics(), null);
            using (map.Write()) {
                SymColor black = map.AddColor("Black", 1, 0, 0, 0, 1, false);
                AddFilledAreas(map, black, new SymPathWithHoles(ClosedPath(0, 0, 4, 0, 4, 4, 0, 4), null));
            }
            using (map.Read())
                Assert.Throws<MapUsageException>(() => { ClippingObject union = FullCoverageCutter(map).Union; });
        }

        [Test]
        public void StrokeShapeIsWithinTheTolerance()
        {
            // A cubic Bezier curve stroked 0.35 mm wide with round caps, as phase 0 of the flattening work measured the
            // outline of Skia: each point of the stroke shape lies half the width from the curve, within the tolerance.
            PointF[] curve = { new PointF(0, 0), new PointF(2, 3), new PointF(5, -3), new PointF(8, 1) };
            List<GraphicsPathPart> parts = new List<GraphicsPathPart> {
                new GraphicsPathPart(GraphicsPathPartKind.Start, new PointF[] { curve[0] }),
                new GraphicsPathPart(GraphicsPathPartKind.Beziers, new PointF[] { curve[1], curve[2], curve[3] }) };
            StrokedShape stroked = new StrokedShape(new PathShape(parts), new Stroke(0.35F, LineCapMode.Round, LineJoinMode.Round, 5), Placement.Identity);
            using (Skia_PathGeometry pathGeometry = new Skia_PathGeometry()) {
                IReadOnlyList<FilledShape> strokeShapes = stroked.GetStrokeShapes(pathGeometry, PaletteCutter.StrokeShapeTolerance);
                Assert.That(strokeShapes.Count, Is.EqualTo(1));

                PointF[] samples = Enumerable.Range(0, 20001).Select(i => PointOfCubic(curve, i / 20000.0)).ToArray();
                double largest = 0;
                using (SKPath outline = ToSkPath(((PathShape)strokeShapes[0].Shape).Parts, AreaFillMode.Winding))
                using (SKPathMeasure measure = new SKPathMeasure(outline, false)) {
                    do {
                        for (float distance = 0; distance <= measure.Length; distance += 0.002F) {
                            measure.GetPosition(distance, out SKPoint point);
                            double nearest = samples.Min(sample => Math.Sqrt((sample.X - point.X) * (sample.X - point.X) + (sample.Y - point.Y) * (sample.Y - point.Y)));
                            largest = Math.Max(largest, Math.Abs(nearest - 0.175));
                        }
                    } while (measure.NextContour());
                }
                // The samples of the curve are 0.0006 mm apart at most, which the distance to the nearest of them adds.
                Assert.That(largest, Is.LessThan(PaletteCutter.StrokeShapeTolerance + 0.0006));
            }
        }

        // The point of a cubic Bezier curve at a parameter.
        static PointF PointOfCubic(PointF[] p, double t)
        {
            double u = 1 - t;
            return new PointF((float)(u * u * u * p[0].X + 3 * u * u * t * p[1].X + 3 * u * t * t * p[2].X + t * t * t * p[3].X),
                              (float)(u * u * u * p[0].Y + 3 * u * u * t * p[1].Y + 3 * u * t * t * p[2].Y + t * t * t * p[3].Y));
        }

        [Test]
        public void StrokeShapeOfAWavyLineUnitesRight()
        {
            // A piece of a contour line of LordHill.ocd, four cubic Bezier curves stroked 0.14 mm wide with round caps and
            // joins, whose outline the stroker takes through each join and back: with these spikes, the path operations of
            // Skia made a straight line of its inner side (Skia_PathGeometry.RemoveGentleJoinSpikes).
            List<GraphicsPathPart> parts = new List<GraphicsPathPart> {
                new GraphicsPathPart(GraphicsPathPartKind.Start, new PointF[] { new PointF(0.57F, -62.25F) }),
                new GraphicsPathPart(GraphicsPathPartKind.Beziers, new PointF[] {
                    new PointF(0.42F, -62.16F), new PointF(0.40F, -62.05F), new PointF(0.27F, -61.93F),
                    new PointF(-0.07F, -61.63F), new PointF(-0.24F, -61.48F), new PointF(-0.60F, -61.20F),
                    new PointF(-0.76F, -61.10F), new PointF(-0.82F, -61.01F), new PointF(-0.99F, -60.94F),
                    new PointF(-1.14F, -60.90F), new PointF(-1.22F, -61.00F), new PointF(-1.36F, -60.97F) }) };
            using (Skia_PathGeometry pathGeometry = new Skia_PathGeometry())
            using (SKPath centerline = ToSkPath(parts, AreaFillMode.Winding))
            using (SKPaint pen = new SKPaint { Style = SKPaintStyle.Stroke, StrokeWidth = 0.14F, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round })
            using (SKPath drawn = new SKPath()) {
                pen.GetFillPath(centerline, drawn, 250);
                IReadOnlyList<GraphicsPathPart> strokeShape = pathGeometry.GetStrokeShape(parts, 0.14F, LineCapMode.Round, LineJoinMode.Round, 5,
                                                                                          PaletteCutter.StrokeShapeTolerance);
                IReadOnlyList<GraphicsPathPart> union = pathGeometry.Unite(new FilledPath[] { new FilledPath(strokeShape, AreaFillMode.Winding) },
                                                                           PaletteCutter.UnionTolerance);
                using (SKPath united = ToSkPath(union, AreaFillMode.Winding))
                    Assert.That(CountThickDifferingSamples(new SKPath[] { drawn }, united, 400), Is.EqualTo(0));
            }
        }

        [Test]
        public void StrokeShapeOfATightCurveUnitesRight()
        {
            // A piece of a cliff of McHugh Creek.omap, four cubic Bezier curves stroked 0.2 mm wide with flat caps and miter
            // joins. The third turns tighter than the radius of the pen, and the path operations of Skia simplified the
            // stroke shape as it was with a straight line on no edge of it, and turned by 180 degrees right
            // (Skia_PathGeometry.Operate).
            List<GraphicsPathPart> parts = new List<GraphicsPathPart> {
                new GraphicsPathPart(GraphicsPathPartKind.Start, new PointF[] { new PointF(-164.002F, -4.041F) }),
                new GraphicsPathPart(GraphicsPathPartKind.Beziers, new PointF[] {
                    new PointF(-163.716F, -3.738F), new PointF(-163.711F, -2.654F), new PointF(-163.1F, -2.713F),
                    new PointF(-163.089F, -2.714F), new PointF(-162.108F, -3.076F), new PointF(-162.105F, -3.086F),
                    new PointF(-161.992F, -3.43F), new PointF(-162.642F, -3.24F), new PointF(-162.648F, -3.239F),
                    new PointF(-163.385F, -3.122F), new PointF(-163.78F, -4.755F), new PointF(-164.057F, -5.032F) }) };
            using (Skia_PathGeometry pathGeometry = new Skia_PathGeometry())
            using (SKPath centerline = ToSkPath(parts, AreaFillMode.Winding))
            using (SKPaint pen = new SKPaint { Style = SKPaintStyle.Stroke, StrokeWidth = 0.2F, StrokeCap = SKStrokeCap.Butt, StrokeJoin = SKStrokeJoin.Miter,
                                               StrokeMiter = 5 })
            using (SKPath drawn = new SKPath()) {
                pen.GetFillPath(centerline, drawn, 250);
                IReadOnlyList<GraphicsPathPart> strokeShape = pathGeometry.GetStrokeShape(parts, 0.2F, LineCapMode.Flat, LineJoinMode.Miter, 5,
                                                                                          PaletteCutter.StrokeShapeTolerance);
                IReadOnlyList<GraphicsPathPart> union = pathGeometry.Unite(new FilledPath[] { new FilledPath(strokeShape, AreaFillMode.Winding) },
                                                                           PaletteCutter.UnionTolerance);
                using (SKPath united = ToSkPath(union, AreaFillMode.Winding))
                    Assert.That(CountThickDifferingSamples(new SKPath[] { drawn }, united, 400), Is.EqualTo(0));
            }
        }

        [Test]
        public void UnionOfTheContourLinesOfLordHillIsRight()
        {
            // The brown palette color of LordHill.ocd, whose contour lines phase 0 of the flattening work united wrongly: two
            // of them meet at their round caps, whose conics lie nearly on one circle, and their union left one out.
            Map map = new Map(new Skia_TextMetrics(), new Skia_FileLoader(System.IO.Path.GetDirectoryName(TestUtil.GetTestFile("skia_render\\LordHill.ocd"))),
                              new Skia_PathGeometry());
            InputOutput.ReadFile(TestUtil.GetTestFile("skia_render\\LordHill.ocd"), map);
            using (map.Read()) {
                PaletteSeparation brown = map.PaletteSeparations.First(separation => separation.Color.Name == "Brown");
                PaletteCutter cutter = brown.Cutters.Single();
                using (SKPath union = UnionPath(cutter, AreaFillMode.Winding))
                    Assert.That(CountThickDifferingSamples(Outlines(cutter, map.PathGeometry), union, 20), Is.EqualTo(0));
            }
        }

        [Test]
        public void UnionOfTheBlackOfMcHughCreekIsRight()
        {
            // The full coverage of the black palette color of McHugh Creek.omap: the path operations of Skia simplified the
            // stroke shapes of three closed cliffs, which turn tighter than the radius of their pen, with a straight line
            // across the shape, and the union differed at 7 805 thick samples (Skia_PathGeometry.Operate).
            string file = TestUtil.GetTestFile("..\\..\\TestFiles\\courseprinting\\McHugh Creek.omap");
            Map map = new Map(new Skia_TextMetrics(), new Skia_FileLoader(System.IO.Path.GetDirectoryName(file)), new Skia_PathGeometry());
            InputOutput.ReadFile(file, map);
            using (map.Read()) {
                PaletteSeparation black = map.PaletteSeparations.Single(separation => separation.Color.Name == "Black 100%");
                PaletteCutter cutter = black.Cutters.Single(each => each.Prototype == CoveragePrototype.FullCoverage);
                using (SKPath union = UnionPath(cutter, AreaFillMode.Winding))
                    Assert.That(CountThickDifferingSamples(Outlines(cutter, map.PathGeometry), union, 20), Is.EqualTo(0));
            }
        }
    }
}
