#if TEST
using System;
using System.Drawing;
using System.Linq;
using NUnit.Framework;
using PurplePen.Graphics2D;

namespace PurplePen.MapModel.Tests
{
    // The IOF colors, with their names and their inks, and what a palette color draws in the symbol definitions of a map
    // (SymDef.GetInkUses, SymDef.IsFillOfLine).
    [TestFixture]
    public class IofColorTests
    {
        // ===== The IOF colors =====

        [TestCase("White", "")]
        [TestCase("Olive green", "Yellow 100%, Green 50%")]
        [TestCase("Dark green", "Green 100%, Black 50%")]
        [TestCase("Brown 50%", "Brown 50%")]
        [TestCase("Yellow 50% + Green 20%", "Yellow 50%, Green 20%")]
        [TestCase("Green for Ski-O 100%", "Green for Ski-O 100%")]
        public void NameTellsTheBaseColorsWithTheirPercentages(string name, string parts)
        {
            IofColor color = IofColor.FromName(name);
            Assert.AreEqual(parts, string.Join(", ", color.Parts));
            Assert.AreEqual(name, color.Name);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("Brown")]
        [TestCase("brown 50%")]
        [TestCase("Pink 50%")]
        [TestCase("Brown 0%")]
        [TestCase("Brown 101%")]
        [TestCase("Brown -5%")]
        [TestCase("Brown 50")]
        [TestCase("50%")]
        [TestCase("Brown 50% + ")]
        [TestCase("Brown 50% + Brown 30%")]
        [TestCase("Dark green 50%")]
        public void OtherTextIsNoName(string text)
        {
            Assert.IsNull(IofColor.FromName(text));
        }

        [Test]
        public void StandardColorsAreTwentyFiveAndTheirNamesNameThem()
        {
            Assert.AreEqual(25, IofColor.StandardColors.Distinct().Count());
            CollectionAssert.AreEqual(IofColor.StandardColors, IofColor.StandardColors.Select(color => IofColor.FromName(color.Name)));
        }

        [Test]
        public void ColorsAreEqualWhenTheyHaveTheSamePartsInAnyOrder()
        {
            IofColor color = new IofColor(new IofColorPart[] { new IofColorPart(Colorant.IofGreen, 50), new IofColorPart(Colorant.IofYellow, 100) });
            Assert.AreEqual(IofColor.OliveGreen, color);
            Assert.AreEqual(IofColor.OliveGreen.GetHashCode(), color.GetHashCode());
            Assert.AreSame(IofColor.OliveGreen.Ink, color.Ink);
            Assert.AreNotEqual(IofColor.OliveGreen, new IofColor(new IofColorPart[] { new IofColorPart(Colorant.IofGreen, 50) }));
            Assert.AreNotEqual(IofColor.OliveGreen, new IofColor(new IofColorPart[] { new IofColorPart(Colorant.IofGreen, 100), new IofColorPart(Colorant.IofYellow, 50) }));
            Assert.AreNotEqual(IofColor.White, IofColor.Black);
        }

        [Test]
        public void ColorHasEachBaseColorOnceWithAPercentage()
        {
            Assert.Throws<ArgumentException>(() => new IofColorPart(new Colorant("Brown", CmykColor.FromCmyk(0, 0.5F, 1, 0), null), 50));
            Assert.Throws<ArgumentNullException>(() => new IofColorPart(null, 50));
            Assert.Throws<ArgumentOutOfRangeException>(() => new IofColorPart(Colorant.IofBrown, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new IofColorPart(Colorant.IofBrown, 101));
            Assert.Throws<ArgumentException>(() => new IofColor(new IofColorPart[] { new IofColorPart(Colorant.IofBrown, 50), new IofColorPart(Colorant.IofBrown, 30) }));
            Assert.Throws<ArgumentException>(() => new IofColor(new IofColorPart[1]));
            Assert.Throws<ArgumentNullException>(() => new IofColor(null));
        }

        [Test]
        public void SharesOfTheInkAreThePercentages()
        {
            Ink ink = IofColor.FromName("Yellow 50% + Green 20%").Ink;
            Assert.AreEqual(ColoringTechnique.IofBaseColors, ink.ColoringTechnique);
            CollectionAssert.AreEqual(new InkComponent[] { new InkComponent(Colorant.IofYellow, 0.5F), new InkComponent(Colorant.IofGreen, 0.2F) }, ink.Components);
            CollectionAssert.AreEqual(Colorant.IofBaseColors.Select(baseColor => new InkComponent(baseColor, 0)), IofColor.White.Ink.Components);
        }

        // ===== What a palette color draws =====

        // The palette colors of the map of the symbol definitions, from the lowest up.
        private SymColor fill, edge, other;

        private Map map;

        [SetUp]
        public void MakeTheMap()
        {
            map = new Map(new GDIPlus_TextMetrics(), null);
            using (map.Write()) {
                fill = map.AddColor("Fill", 1, 0, 0.3F, 0.5F, 0, false);
                edge = map.AddColor("Edge", 2, 0, 0, 0, 1, false);
                other = map.AddColor("Other", 3, 1, 0, 0, 0, false);
            }
        }

        [Test]
        public void GlyphIsPoints()
        {
            CheckUses(new PointSymDef("Point", "1", CreateGlyph(fill, edge), false), InkUse.Points, InkUse.Points);
        }

        [Test]
        public void StrokesOfALineAreLinesAndItsGlyphsArePoints()
        {
            LineSymDef line = CreateLine("1", edge, 0.5F);
            line.SetSecondLine(fill, 0.3F, LineJoinMode.Round, LineCapMode.Flat);
            line.SetGlyphs(new LineSymDef.GlyphInfo[] { new LineSymDef.GlyphInfo { glyph = CreateGlyph(edge), location = LineSymDef.GlyphLocation.Start, number = 1 } });
            CheckUses(line, InkUse.Lines, InkUse.Lines | InkUse.Points);
        }

        [Test]
        public void AreaHasTheUsesOfItsParts()
        {
            LineSymDef border = CreateLine("1", edge, 0.14F);
            CheckUses(border, InkUse.None, InkUse.Lines);
            CheckUses(new AreaSymDef("Area with a border", "2", fill, border), InkUse.Areas, InkUse.Lines);

            AreaSymDef hatched = new AreaSymDef("Hatched area", "3", fill, null);
            hatched.AddHatching(new AreaSymDef.HatchInfo { hatchColor = edge, hatchWidth = 0.1F, hatchSpacing = 0.3F });
            CheckUses(hatched, InkUse.Areas, InkUse.Lines);

            AreaSymDef patterned = new AreaSymDef("Area with a pattern", "4", fill, null);
            patterned.AddPattern(new AreaSymDef.PatternInfo { patternWidth = 1, patternHeight = 1, patternGlyph = CreateGlyph(edge, fill) });
            CheckUses(patterned, InkUse.Areas | InkUse.Points, InkUse.Points);
        }

        [Test]
        public void CombinedDefinitionHasTheUsesOfItsComponents()
        {
            LineSymDef line = CreateLine("1", fill, 0.3F);
            AreaSymDef area = new AreaSymDef("Area", "2", fill, null);
            CheckUses(new AreaComboSymDef("Combined", "3", new SymDef[] { line, area, CreateLine("4", edge, 0.1F) }), InkUse.Areas | InkUse.Lines, InkUse.Lines);
            CheckUses(new LineComboSymDef("Combined line", "5", new LineSymDef[] { line, CreateLine("6", edge, 0.5F) }), InkUse.Lines, InkUse.Lines);
        }

        [Test]
        public void TextIsLines()
        {
            TextSymDef text = new TextSymDef("Text", "1", TextSymDef.PreferredSymbolKind.NormalText, null);
            text.SetFont("Roboto", 4, TextEffects.Regular, edge, 4, 0, 0, 0, null, 0, 1, TextSymDefHorizAlignment.Left, TextSymDefVertAlignment.Baseline);
            text.SetFraming(new TextSymDef.Framing { framingStyle = TextSymDef.FramingStyle.Line, framingColor = fill, lineWidth = 0.1F });
            CheckUses(text, InkUse.Lines, InkUse.Lines);
        }

        // The width of a stroke in the middle, and that of the other palette color, which is below it or on both sides of it.
        [TestCase(0.3F, 0.5F, true, Description = "a road between its edges")]
        [TestCase(0.3F, 0.9F, true, Description = "each edge is as wide as the fill")]
        [TestCase(0.1F, 0.9F, false, Description = "a thin line in the middle of a wide band")]
        [TestCase(0.5F, 0.3F, false, Description = "the palette color reaches further")]
        [TestCase(0.5F, 0.5F, false, Description = "the palette colors reach as far")]
        public void FillOfALineIsBetweenItsEdges(float widthOfFill, float widthOfOther, bool isFill)
        {
            LineSymDef line = CreateLine("1", edge, widthOfOther);
            line.SetSecondLine(fill, widthOfFill, LineJoinMode.Round, LineCapMode.Flat);
            LineComboSymDef combined = new LineComboSymDef("Combined line", "2", new LineSymDef[] { CreateLine("3", edge, widthOfOther), CreateLine("4", fill, widthOfFill) });
            using (map.Write()) {
                map.AddSymdef(line);
                map.AddSymdef(combined);
            }
            foreach (SymDef symdef in new SymDef[] { line, combined }) {
                Assert.AreEqual(isFill, symdef.IsFillOfLine(fill));
                Assert.IsFalse(symdef.IsFillOfLine(other));
            }
        }

        [Test]
        public void DoubleLineHasAFillAndEdges()
        {
            LineSymDef road = new LineSymDef("Road", "1", null, 0, LineJoinMode.Round, LineCapMode.Flat);
            road.SetDoubleLines(new LineSymDef.DoubleLineInfo { doubleFillColor = fill, doubleLeftColor = edge, doubleRightColor = edge, doubleThick = 0.4F, doubleLeftWidth = 0.14F, doubleRightWidth = 0.14F });
            CheckUses(road, InkUse.Lines, InkUse.Lines);
            Assert.IsTrue(road.IsFillOfLine(fill));
            Assert.IsFalse(road.IsFillOfLine(edge));
        }

        // Check what a symbol definition draws with the palette colors of the map.
        // symdef: the symbol definition.
        // usesOfFill, usesOfEdge: what it draws with the two palette colors that it has.
        private void CheckUses(SymDef symdef, InkUse usesOfFill, InkUse usesOfEdge)
        {
            using (map.Write())
                map.AddSymdef(symdef);
            Assert.AreEqual(usesOfFill, symdef.GetInkUses(fill));
            Assert.AreEqual(usesOfEdge, symdef.GetInkUses(edge));
            Assert.AreEqual(InkUse.None, symdef.GetInkUses(other));
        }

        private static LineSymDef CreateLine(string symbolId, SymColor color, float width)
        {
            return new LineSymDef("Line " + symbolId, symbolId, color, width, LineJoinMode.Round, LineCapMode.Flat);
        }

        // Make a glyph with a dot of each of the palette colors.
        private static Glyph CreateGlyph(params SymColor[] colors)
        {
            Glyph glyph = new Glyph();
            foreach (SymColor color in colors)
                glyph.AddFilledCircle(color, new PointF(0, 0), 0.5F);
            glyph.ConstructionComplete();
            return glyph;
        }
    }
}
#endif
