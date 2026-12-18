using System;
using System.Drawing;
using NUnit.Framework;
using PurplePen.Graphics2D;
using PurplePen.MapModel;

namespace Map_Skia.Tests
{
    // The edges of the pattern fills of the Skia encoding. An area that a pattern fills completely covers the pixels of the
    // same area filled with a solid color: with smooth edges when the drawing is antialiased, and with hard edges when it is
    // not. The pattern is a hatching or an area pattern drawn glyph by glyph, which the encoding expands inside the clip of
    // the area, or an area pattern drawn with a pattern brush, whose placement turns the brush or not. A pattern that the
    // encoding expands is one shape that covers the area: Skia applies the coverage of an antialiased clip to each shape
    // drawn in it, so shapes that overlap at an edge add their coverage there.
    [TestFixture, Parallelizable(ParallelScope.Children)]
    public class PatternFillEdgeTests
    {
        // The pixels in a millimeter of the drawings.
        const float Scale = 20;

        // The largest difference of coverage, of 255, between a pixel of a pattern fill and the same pixel of the solid fill.
        const int Tolerance = 2;

        // The area of the drawings.
        static readonly RectangleF Area = new RectangleF(-1, -1, 7, 8);

        // The closed path of the area that is filled: a quadrilateral whose edges are slanted, and none of whose corners is
        // a corner of its bounds.
        static readonly PointF[] Corners = { new PointF(0.3F, 0), new PointF(5, 0.9F), new PointF(4.2F, 5.6F), new PointF(-0.2F, 4.4F), new PointF(0.3F, 0) };

        // An area that a pattern fills completely covers the pixels of the same area filled with a solid color, which has
        // smooth edges when the drawing is antialiased and hard edges when it is not.
        [TestCase("hatching", 0F, true, TestName = "{m}(hatching, antialiased)")]
        [TestCase("hatching", 0F, false, TestName = "{m}(hatching, aliased)")]
        [TestCase("glyphs", 0F, true, TestName = "{m}(area pattern drawn glyph by glyph, antialiased)")]
        [TestCase("glyphs", 0F, false, TestName = "{m}(area pattern drawn glyph by glyph, aliased)")]
        [TestCase("brush", 0F, true, TestName = "{m}(pattern brush, antialiased)")]
        [TestCase("brush", 0F, false, TestName = "{m}(pattern brush, aliased)")]
        [TestCase("brush", 20F, true, TestName = "{m}(turned pattern brush, antialiased)")]
        [TestCase("brush", 20F, false, TestName = "{m}(turned pattern brush, aliased)")]
        public void PatternFillCoversThePixelsOfTheSolidFill(string pattern, float angle, bool antiAlias)
        {
            byte[,] solid = DrawCoverage(black => new AreaSymDef("Solid", "1", black, null), angle, false, antiAlias);
            byte[,] filled = DrawCoverage(black => CreatePatternDefinition(black, pattern), angle, pattern == "brush", antiAlias);

            int partial = 0, largestDifference = 0;
            for (int x = 0; x < solid.GetLength(0); ++x) {
                for (int y = 0; y < solid.GetLength(1); ++y) {
                    if (solid[x, y] != 0 && solid[x, y] != 255)
                        ++partial;
                    largestDifference = Math.Max(largestDifference, Math.Abs(solid[x, y] - filled[x, y]));
                }
            }

            double perimeter = 0;
            for (int i = 1; i < Corners.Length; ++i)
                perimeter += Math.Sqrt((Corners[i].X - Corners[i - 1].X) * (Corners[i].X - Corners[i - 1].X) + (Corners[i].Y - Corners[i - 1].Y) * (Corners[i].Y - Corners[i - 1].Y));
            if (antiAlias)
                Assert.Greater(partial, perimeter * Scale / 2, "the pixels that the edges of the solid fill cover in part");
            else
                Assert.AreEqual(0, partial, "the pixels that the edges of the solid fill cover in part");
            Assert.LessOrEqual(largestDifference, Tolerance, "the largest difference of coverage from the solid fill, of 255");
        }

        // An area symbol definition without a solid fill, whose pattern in a color covers each point of the area: a
        // hatching whose one line covers the area, an area pattern whose one element covers the area, or an area pattern of
        // circles that overlap, which is not too coarse for a pattern brush at the scale.
        // color: the color of the pattern.
        // pattern: the kind of the pattern: hatching, glyphs or brush.
        static AreaSymDef CreatePatternDefinition(SymColor color, string pattern)
        {
            AreaSymDef symdef = new AreaSymDef("Pattern", "1", null, null);
            if (pattern == "hatching") {
                symdef.AddHatching(new AreaSymDef.HatchInfo() { hatchColor = color, hatchWidth = 30, hatchSpacing = 40, hatchAngle = 45, hatchRotateMode = AreaSymDef.RotateMode.Always });
            }
            else {
                bool isBrush = (pattern == "brush");
                Glyph circle = new Glyph();
                circle.AddFilledCircle(color, new PointF(0, 0), isBrush ? 1.6F : 30);
                circle.ConstructionComplete();
                symdef.AddPattern(new AreaSymDef.PatternInfo() {
                    patternGlyph = circle, patternWidth = isBrush ? 1 : 40, patternHeight = isBrush ? 1 : 40, patternAngle = 30, patternRotateMode = AreaSymDef.RotateMode.Always });
            }
            return symdef;
        }

        // Draw the area of a definition in black on a transparent bitmap of the area of the drawings at the scale, and tell
        // how much of each pixel it covers, from 0 to 255.
        // createSymdef: makes the area symbol definition in the black color.
        // angle: the angle of the area.
        // usePatternBrushes: whether the drawing fills an area pattern with a pattern brush.
        // antiAlias: whether the drawing is antialiased.
        static byte[,] DrawCoverage(Func<SymColor, AreaSymDef> createSymdef, float angle, bool usePatternBrushes, bool antiAlias)
        {
            Map map = new Map(new Skia_TextMetrics(), null);
            using (map.Write()) {
                SymColor black = map.AddColor("Black", 1, 0, 0, 0, 1, false);
                AreaSymDef symdef = createSymdef(black);
                map.AddSymdef(symdef);
                map.AddSymbol(new AreaSymbol(symdef, new SymPathWithHoles(new SymPath(Corners), null), angle, new PointF(2, 2)));
            }

            int width = (int)(Area.Width * Scale), height = (int)(Area.Height * Scale);
            using (map.Read())
            using (Skia_BitmapGraphicsTarget target = new Skia_BitmapGraphicsTarget(width, height, true, CmykColor.FromCmyka(0, 0, 0, 0, 0), Area, true)) {
                target.PushAntiAliasing(antiAlias);
                map.Draw(target, Area, new RenderOptions() { minResolution = 1 / Scale, usePatternBitmaps = usePatternBrushes, renderTemplates = RenderTemplateOption.MapOnly }, null);
                target.PopAntiAliasing();
                using (Skia_Bitmap bitmap = (Skia_Bitmap)target.FinishBitmap()) {
                    byte[,] coverage = new byte[width, height];
                    for (int x = 0; x < width; ++x) {
                        for (int y = 0; y < height; ++y)
                            coverage[x, y] = bitmap.Bitmap.GetPixel(x, y).Alpha;
                    }
                    return coverage;
                }
            }
        }
    }
}
