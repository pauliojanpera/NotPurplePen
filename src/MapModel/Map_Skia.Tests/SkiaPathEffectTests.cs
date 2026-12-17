using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using NUnit.Framework;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;

namespace Map_Skia.Tests
{
    // The abstractions of Skia in the Skia encoding. In their base cases, a run of dashes is one path with the dash effect
    // of Skia, and each clipping object of a repeated placement is one path with the 1D path effect of Skia. The tests
    // count the operations that a picture records while a map is drawn on it: a base case is one call however many dashes
    // or poses it has, and the other cases are a call for each dash or pose. A base case covers the pixels that its
    // expansion covers.
    [TestFixture]
    public class SkiaPathEffectTests
    {
        // The pixels in a millimeter of the drawings.
        const float Scale = 20;

        // A run of dashes on its own path is one call, and a run on an offset path, the dashed border of a double line, is a
        // call for each dash.
        [TestCase(false, true, TestName = "{m}(dashed line)")]
        [TestCase(true, false, TestName = "{m}(dashed border of a double line)")]
        public void RunOfDashesIsOneCallUnlessItIsOnAnOffsetPath(bool isBorder, bool isOneCall)
        {
            LineSymDef.DashInfo dashes = new LineSymDef.DashInfo() { dashLength = 1, firstDashLength = 1, lastDashLength = 1, gapLength = 0.5F };
            int[] operations = new float[] { 20, 40 }.Select(length => {
                Map map = CreateMap(black => {
                    if (!isBorder) {
                        LineSymDef dashed = new LineSymDef("Dashed", "1", black, 0.2F, LineJoinMode.Miter, LineCapMode.Round);
                        dashed.SetDashInfo(dashes);
                        return dashed;
                    }
                    LineSymDef doubled = new LineSymDef("Double", "1", null, 0, LineJoinMode.Miter, LineCapMode.Flat);
                    doubled.SetDoubleLines(new LineSymDef.DoubleLineInfo() { doubleThick = 0.8F, doubleLeftColor = black, doubleLeftWidth = 0.2F, doubleLeftDashed = true, doubleDashes = dashes });
                    return doubled;
                }, new PointF[] { new PointF(0, 0), new PointF(length, 0) });
                StrokedShape run = GetClippingObjects(map).OfType<StrokedShape>().Single(shape => shape.Stroke.DashPattern != null);
                Assert.AreEqual(isBorder, run.Shape is OffsetPathShape, "the run is on an offset path");
                return CountOperations(map, true);
            }).ToArray();

            Assert.AreEqual(isOneCall, operations[0] == operations[1], "the operations of the lines of 20 and 40 mm: {0} and {1}", operations[0], operations[1]);
        }

        // The glyphs along a line, from 1 mm after its start at a step of 2 mm, are one call for each clipping object of
        // the glyph in the base case. A glyph at the end of the path, a glyph at an inner vertex of the path, an area of a
        // glyph, which is under the even-odd rule, and a pen that Skia draws as a hairline with antialiasing are a call
        // for each pose.
        [TestCase("filled circle", 1F, false, true, TestName = "{m}(filled circle)")]
        [TestCase("tick", 1F, false, true, TestName = "{m}(tick)")]
        [TestCase("circle", 1F, false, true, TestName = "{m}(circle)")]
        [TestCase("tick", 0F, false, false, TestName = "{m}(tick at the end of the path)")]
        [TestCase("tick", 1F, true, false, TestName = "{m}(tick at an inner vertex)")]
        [TestCase("area", 1F, false, false, TestName = "{m}(area)")]
        [TestCase("thin tick", 1F, false, false, TestName = "{m}(tick as a hairline)")]
        public void GlyphsAlongALineAreOneCallInTheBaseCase(string glyphKind, float lastDistance, bool hasVertexAtAGlyph, bool isOneCall)
        {
            int[] operations = new float[] { 20, 40 }.Select(length => {
                List<PointF> points = new List<PointF> { new PointF(0, 0), new PointF(length, 0) };
                if (hasVertexAtAGlyph)
                    points.Insert(1, new PointF(5, 0));
                Map map = CreateMap(black => CreateGlyphLine(CreateGlyph(black, glyphKind), lastDistance), points.ToArray());
                Assert.IsTrue(GetClippingObjects(map).Any(clippingObject => clippingObject.Placement is RepeatedPlacement), "the glyphs have a repeated placement");
                return CountOperations(map, true);
            }).ToArray();

            Assert.AreEqual(isOneCall, operations[0] == operations[1], "the operations of the lines of 20 and 40 mm: {0} and {1}", operations[0], operations[1]);
        }

        // The ticks along a slanted line, which are the base case, cover the pixels of the ticks along the same line with a
        // vertex at the middle tick, which are expanded, apart from pixels at their edges.
        [Test]
        public void TicksOfTheBaseCaseCoverThePixelsOfTheirExpansion()
        {
            Map stamped = CreateMap(black => CreateGlyphLine(CreateGlyph(black, "wide tick"), 1), new PointF[] { new PointF(0, 0), new PointF(8, 6) });
            Map expanded = CreateMap(black => CreateGlyphLine(CreateGlyph(black, "wide tick"), 1), new PointF[] { new PointF(0, 0), new PointF(4, 3), new PointF(8, 6) });
            Assert.Less(CountOperations(stamped, false), CountOperations(expanded, false), "the ticks of the slanted line are stamped, and those of the line with a vertex expanded");

            bool[,] stampedPixels = DrawPixels(stamped), expandedPixels = DrawPixels(expanded);
            int covered = 0, differing = 0;
            for (int x = 0; x < stampedPixels.GetLength(0); ++x) {
                for (int y = 0; y < stampedPixels.GetLength(1); ++y) {
                    if (expandedPixels[x, y])
                        ++covered;
                    if (stampedPixels[x, y] != expandedPixels[x, y])
                        ++differing;
                }
            }
            Assert.Greater(covered, 5 * 0.3F * 0.8F * Scale * Scale * 0.9F, "the five ticks cover their pixels");
            Assert.LessOrEqual(differing, covered / 100, "the pixels that differ, of {0} covered", covered);
        }

        // A glyph of a kind in a color: a filled circle, a stroked circle, a tick across a line, a wide tick, a thin tick,
        // or a triangle as an area.
        static Glyph CreateGlyph(SymColor color, string kind)
        {
            Glyph glyph = new Glyph();
            SymPath tick = new SymPath(new PointF[] { new PointF(0, -0.4F), new PointF(0, 0.4F) });
            switch (kind) {
                case "filled circle":
                    glyph.AddFilledCircle(color, new PointF(0, 0.5F), 0.5F);
                    break;
                case "circle":
                    glyph.AddCircle(color, new PointF(0, 0.5F), 0.1F, 0.6F);
                    break;
                case "tick":
                    glyph.AddLine(color, tick, 0.2F, LineJoinMode.Miter, LineCapMode.Flat);
                    break;
                case "wide tick":
                    glyph.AddLine(color, tick, 0.3F, LineJoinMode.Miter, LineCapMode.Flat);
                    break;
                case "thin tick":
                    glyph.AddLine(color, tick, 0.04F, LineJoinMode.Miter, LineCapMode.Flat);
                    break;
                case "area":
                    glyph.AddArea(color, new SymPathWithHoles(new SymPath(new PointF[] { new PointF(-0.3F, 0), new PointF(0.3F, 0), new PointF(0, 0.5F), new PointF(-0.3F, 0) }), null));
                    break;
                default:
                    throw new ArgumentException("No glyph of the kind " + kind, nameof(kind));
            }
            glyph.ConstructionComplete();
            return glyph;
        }

        // A line symbol definition without a line of its own, with a glyph from 1 mm after the start of the line at a
        // step of 2 mm, to a distance from its end.
        // glyph: the glyph.
        // lastDistance: the distance of the last glyph from the end of the line.
        static LineSymDef CreateGlyphLine(Glyph glyph, float lastDistance)
        {
            LineSymDef symdef = new LineSymDef("Glyphs", "1", null, 0, LineJoinMode.Miter, LineCapMode.Flat);
            symdef.SetGlyphs(new LineSymDef.GlyphInfo[] {
                new LineSymDef.GlyphInfo() { glyph = glyph, location = LineSymDef.GlyphLocation.Spaced, distance = 2, firstDistance = 1, lastDistance = lastDistance, number = 1 } });
            return symdef;
        }

        // A map in the euclidean metric with a black color and a line of a line symbol definition.
        // createSymdef: makes the line symbol definition in the black color.
        // points: the points of the line.
        static Map CreateMap(Func<SymColor, LineSymDef> createSymdef, PointF[] points)
        {
            Map map = new Map(new Skia_TextMetrics(), null);
            using (map.Write()) {
                map.UseEuclideanMetric = true;
                SymColor black = map.AddColor("Black", 1, 0, 0, 0, 1, false);
                LineSymDef symdef = createSymdef(black);
                map.AddSymdef(symdef);
                map.AddSymbol(new LineSymbol(symdef, new SymPath(points)));
            }
            return map;
        }

        // The clipping objects of the palette color coverages of a map.
        static List<ClippingObject> GetClippingObjects(Map map)
        {
            using (map.Read())
                return map.PaletteSeparations.SelectMany(separation => separation.SymbolCoverages).SelectMany(coverage => coverage.ClippingObjects).ToList();
        }

        // The area of the drawings: the map from 2 mm before the origin to 42 mm after it.
        static readonly RectangleF Area = new RectangleF(-2, -10, 44, 20);

        // The number of the operations that a picture records while a map is drawn on it at the scale.
        // map: the map.
        // antiAlias: whether the drawing is antialiased.
        static int CountOperations(Map map, bool antiAlias)
        {
            using (map.Read())
            using (SKPictureRecorder recorder = new SKPictureRecorder()) {
                SKCanvas canvas = recorder.BeginRecording(new SKRect(0, 0, Area.Width * Scale, Area.Height * Scale));
                canvas.Translate(-Area.Left * Scale, Area.Bottom * Scale);
                canvas.Scale(Scale, -Scale);
                using (Skia_GraphicsTarget target = new Skia_GraphicsTarget(canvas, false)) {
                    target.PushAntiAliasing(antiAlias);
                    map.Draw(target, Area, new RenderOptions() { minResolution = 1 / Scale, renderTemplates = RenderTemplateOption.MapOnly }, null);
                    target.PopAntiAliasing();
                }
                using (SKPicture picture = recorder.EndRecording())
                    return picture.ApproximateOperationCount;
            }
        }

        // Draw a map without antialiasing on a transparent bitmap of the area at the scale, and tell which pixels it covers.
        // map: the map.
        static bool[,] DrawPixels(Map map)
        {
            int width = (int)(Area.Width * Scale), height = (int)(Area.Height * Scale);
            using (map.Read())
            using (Skia_BitmapGraphicsTarget target = new Skia_BitmapGraphicsTarget(width, height, true, CmykColor.FromCmyka(0, 0, 0, 0, 0), Area, true)) {
                target.PushAntiAliasing(false);
                map.Draw(target, Area, new RenderOptions() { minResolution = 1 / Scale, renderTemplates = RenderTemplateOption.MapOnly }, null);
                target.PopAntiAliasing();
                using (Skia_Bitmap bitmap = (Skia_Bitmap)target.FinishBitmap()) {
                    bool[,] pixels = new bool[width, height];
                    for (int x = 0; x < width; ++x) {
                        for (int y = 0; y < height; ++y)
                            pixels[x, y] = bitmap.Bitmap.GetPixel(x, y).Alpha != 0;
                    }
                    return pixels;
                }
            }
        }
    }
}
