using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using NUnit.Framework;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using TestingUtils;

namespace Map_Skia.Tests
{
    // The uses of the inks in a drawing (NPP-080): each clipping object and each pattern fill tells whether the ink draws points,
    // lines or areas, the context layer of the four-color route gives the topmost use of each subsample, and the composite
    // depth reduction function reduces each result pixel with the method of its topmost use.
    [TestFixture]
    public class InkUseTests
    {
        static readonly RectangleF Area = new RectangleF(0, 0, 40, 10);
        const float SubsampleSize = 0.05F;

        static InkUseTests()
        {
            RenderingTests.RegisterRobotoFonts();
        }

        // What the symbols of a map draw. The marsh (308) and the green stripes (407 and 409) are area symbols whose hatchings
        // are lines. The open land with scattered trees (404) is an area with a pattern of points, the indistinct marsh (310)
        // has only a pattern, and an earth bank (104) is a line with ticks.
        [TestCase("101.0", InkUse.Lines)]
        [TestCase("104.0", InkUse.Lines | InkUse.Points)]
        [TestCase("113.1", InkUse.Points)]
        [TestCase("308.0", InkUse.Lines)]
        [TestCase("310.0", InkUse.Points)]
        [TestCase("401.0", InkUse.Areas)]
        [TestCase("404.0", InkUse.Areas | InkUse.Points)]
        [TestCase("407.0", InkUse.Lines)]
        [TestCase("409.0", InkUse.Lines)]
        public void SymbolsOfAMapDrawPointsLinesOrAreas(string symbolId, InkUse uses)
        {
            using (Map map = ReadMap("openmapper\\Hakola malli.omap"))
            using (map.Read())
                Assert.AreEqual(uses, GetDrawnUses(map).Where(pair => pair.Key.symdef.SymbolId == symbolId).Aggregate(InkUse.None, (all, pair) => all | pair.Value));
        }

        // The uses of the clipping objects are the uses that the symbol definitions tell, in each palette color.
        [Test]
        public void DrawnUsesAreThoseOfTheSymbolDefinitions([Values("openmapper\\Hakola malli.omap", "rendering\\SalmonLaSac.ocd", "marymoor.ocd", "openmapper\\TeanawayValley.ocd")] string fileName)
        {
            using (Map map = ReadMap(fileName))
            using (map.Read()) {
                foreach (KeyValuePair<(SymDef symdef, SymColor color), InkUse> pair in GetDrawnUses(map))
                    Assert.AreEqual(pair.Value, pair.Value & pair.Key.symdef.GetInkUses(pair.Key.color), "{0} in {1}", pair.Key.symdef.Name, pair.Key.color.Name);
            }
        }

        // The uses in which the symbols of a map draw their palette colors, by the clipping objects and the pattern fills.
        // map: the map.
        static Dictionary<(SymDef symdef, SymColor color), InkUse> GetDrawnUses(Map map)
        {
            Dictionary<(SymDef symdef, SymColor color), InkUse> uses = new Dictionary<(SymDef symdef, SymColor color), InkUse>();
            foreach (SymbolCoverage coverage in map.PaletteSeparations.SelectMany(separation => separation.SymbolCoverages)) {
                foreach ((InkUse use, IReadOnlyList<ClippingObject> clippingObjects) in coverage.GetClippingObjectsOfUses(0))
                    uses[(coverage.Symbol.Definition, coverage.Color)] = uses.GetValueOrDefault((coverage.Symbol.Definition, coverage.Color)) | use;
            }
            return uses;
        }

        // The context layer has the topmost use of each subsample, and an area covers the lines and the points of its palette
        // color, so no line stays in the area.
        [Test]
        public void AreaCoversTheLinesAndThePointsOfItsPaletteColor()
        {
            SymColor green;
            using (Map map = CreateMap(out green)) {
                CapturedSeparations capture = CapturedSeparations.Draw(map, Area, SubsampleSize, OverprintMode.None);
                for (float x = 0.5F; x < 20; ++x)
                    for (float y = 0.5F; y < 10; ++y)
                        Assert.AreEqual(new PaletteColorUse(green, InkUse.Areas), capture.TopmostAt(x, y), "the area at ({0}, {1})", x, y);
                foreach (float x in new[] { 21F, 25F, 35F }) {
                    Assert.AreEqual(new PaletteColorUse(green, InkUse.Lines), capture.TopmostAt(x, 5), "the line at " + x);
                    Assert.AreEqual(default(PaletteColorUse), capture.TopmostAt(x, 1), "no palette color at " + x);
                }
                Assert.AreEqual(new PaletteColorUse(green, InkUse.Points), capture.TopmostAt(30, 2), "the point beside the line");
                Assert.AreEqual(new PaletteColorUse(green, InkUse.Lines), capture.TopmostAt(38, 5), "the line over the point");
                CollectionAssert.AreEquivalent(new[] { default, new PaletteColorUse(green, InkUse.Lines) },
                                               Enumerable.Range(0, 100).Select(i => capture.TopmostAt(22 + i * 0.05F, 8.5F)).Distinct(), "the text above the line");
            }
        }

        // Each result pixel has the bits of a reduction with one method: that of its topmost use. The methods of the three uses
        // give different bits.
        [Test]
        public void EachResultPixelHasTheMethodOfItsTopmostUse()
        {
            Dictionary<InkUse, DepthReductionMethod> methods = new Dictionary<InkUse, DepthReductionMethod> {
                { InkUse.Points, ThresholdMethod.ClusteredDotScreen(4, 4) }, { InkUse.Lines, ThresholdMethod.ClusteredDotScreen(3, 3) }, { InkUse.Areas, ThresholdMethod.ClusteredDotScreen(6, 2) },
            };
            SymColor green;
            using (Map map = CreateMap(out green)) {
                CapturedSeparations capture = CapturedSeparations.Draw(map, Area, SubsampleSize, OverprintMode.None);
                byte[][][] mixed = Reduce(capture, use => methods[use.Use]);
                Dictionary<InkUse, byte[][][]> alone = methods.ToDictionary(pair => pair.Key, pair => Reduce(capture, use => pair.Value));

                Dictionary<InkUse, int> differences = methods.ToDictionary(pair => pair.Key, pair => 0);
                for (int row = 0; row < mixed.Length; ++row) {
                    for (int x = 0; x < capture.Width / 2; ++x) {
                        PaletteColorUse topmost = Enumerable.Range(0, 8).Select(i => capture.GetTopmost((row * 4 + i / 2) * capture.Width + x * 2 + i % 2)).MaxBy(use => use.Use);
                        for (int k = 0; k < Colorant.ProcessColorants.Count; ++k) {
                            bool isInked = IsInked(mixed[row][k], x);
                            Assert.AreEqual(topmost.Color != null && IsInked(alone[topmost.Color != null ? topmost.Use : InkUse.Areas][row][k], x), isInked, "colorant {0}, pixel ({1}, {2}), {3}", k, x, row, topmost);
                            foreach (InkUse other in methods.Keys) {
                                if (topmost.Color != null && IsInked(alone[other][row][k], x) != isInked)
                                    ++differences[topmost.Use];
                            }
                        }
                    }
                }
                Assert.IsTrue(differences.Values.All(count => count > 0), "the methods of the uses give different bits");
            }
        }

        // Reduce a capture, 2 × 4 subsamples to a result pixel. Returns the bits of each process colorant for each row.
        // capture: the capture.
        // getMethod: gives the method of the ink of a palette color for a use.
        static byte[][][] Reduce(CapturedSeparations capture, Func<PaletteColorUse, DepthReductionMethod> getMethod)
        {
            CompositeDepthReduction reduction = new CompositeDepthReduction(new Point(0, 0), capture.Width / 2, new SubsampleGrid(2, 4),
                use => DepthReductionMethod.SelectMethods(use.Color.GetInk(ColoringTechnique.LaserPrinting).WithDepthReductionMethod(getMethod(use)), Colorant.ProcessColorants, null),
                DepthReductionMethod.SelectMethods(null, Colorant.ProcessColorants, DepthReductionMethod.OfProcessColorant));
            return reduction.ReduceRows(new[] { new DepthReductionInput(new Point(0, 0), capture.Separations) }, capture.Height / 4);
        }

        static bool IsInked(byte[] bits, int x)
        {
            return (bits[x >> 3] & (0x80 >> (x & 7))) != 0;
        }

        // Make a map in one palette color: an area in the left half, a line across the map, a point in the area, one beside the
        // line and one below it, and a text above the line.
        static Map CreateMap(out SymColor green)
        {
            Map map = new Map(new Skia_TextMetrics(), null);
            using (map.Write()) {
                green = map.AddColor(new SymColor("Green", 1, 0.5F, 0, 0.6F, 0, false));
                LineSymDef line = new LineSymDef("Line", "1", green, 1.5F, LineJoinMode.Round, LineCapMode.Flat);
                map.AddSymdef(line);
                map.AddSymbol(new LineSymbol(line, new SymPath(new[] { new PointF(-1, 5), new PointF(41, 5) })));

                AreaSymDef area = new AreaSymDef("Area", "2", green, null);
                map.AddSymdef(area);
                map.AddSymbol(new AreaSymbol(area, new SymPathWithHoles(new SymPath(new[] { new PointF(-1, -1), new PointF(20, -1), new PointF(20, 11), new PointF(-1, 11), new PointF(-1, -1) }), null), 0, new PointF()));

                Glyph dot = new Glyph();
                dot.AddFilledCircle(green, new PointF(0, 0), 2);
                dot.ConstructionComplete();
                PointSymDef point = new PointSymDef("Point", "3", dot, false);
                map.AddSymdef(point);
                foreach (PointF location in new[] { new PointF(10, 8), new PointF(30, 2), new PointF(38, 5) })
                    map.AddSymbol(new PointSymbol(point, location, 0, null));

                TextSymDef text = new TextSymDef("Text", "4", TextSymDef.PreferredSymbolKind.NormalText, null);
                text.SetFont("Roboto", 3, TextEffects.Regular, green, 3, 0, 0, 0, null, 0, 1, TextSymDefHorizAlignment.Left, TextSymDefVertAlignment.TopAscent);
                map.AddSymdef(text);
                map.AddSymbol(new TextSymbol(text, new[] { "HHH" }, new PointF(22, 10), 0, 0, TextSymDefHorizAlignment.Default, TextSymDefVertAlignment.Default));
            }
            return map;
        }

        static Map ReadMap(string fileName)
        {
            Map map = new Map(new Skia_TextMetrics(), null);
            InputOutput.ReadFile(TestUtil.GetTestFile(fileName), map);
            return map;
        }
    }
}
