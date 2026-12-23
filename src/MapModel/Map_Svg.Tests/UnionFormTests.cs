using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Xml.Linq;
using Map_SkiaStd;
using NUnit.Framework;
using PurplePen.Graphics2D;
using PurplePen.MapModel;

namespace Map_Svg.Tests
{
    // Checks the structure of the union form of the SVG export (ticket 032): each palette cutter of a transparency group
    // is one group that carries its number in its palette separation (data-u), with one fill under a clip of its union
    // (PaletteCutter.Union); a pattern cutter's group also carries the symbol definition and the place of its coverage
    // prototype; the union keeps its curves; and the hit layer (data-h) holds the palette color coverages as the base
    // form writes them, hidden, with their symbol keys.
    [TestFixture]
    public class UnionFormTests
    {
        private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

        // The metrics the application lays text out with, and the font data of the faces drawn in.
        private static readonly ITextMetrics TextMetrics = new Skia_TextMetrics();
        private static readonly IFontSubsetProvider FontSubsets = new SkiaFontSubsetProvider();

        // Write the drawing of a map into the SVG target in the union form, in one part shown on one page, and return the
        // document, which the loop's results keep under its name.
        // name: the name of the document in the loop's results.
        // map: the map.
        private static XDocument WriteUnionForm(string name, Map map)
        {
            RectangleF area;
            using (map.Read())
                area = map.Bounds;
            area.Inflate(1, 1);
            using (Svg_GraphicsTarget target = new Svg_GraphicsTarget(DisplayColorConverter.Instance, TestCmykProfile.Data, SvgBitmapOptions.Default, TextMetrics, FontSubsets))
            using (Matrix mapToPage = new Matrix()) {
                RenderOptions options = new RenderOptions();
                options.usePatternBitmaps = true;
                options.useUnionForm = true;
                options.minResolution = 0.001F;

                object part = new object();
                target.BeginPart(part);
                target.BeginMap(map, "map");
                using (map.Read())
                    map.Draw(target, area, options, null);
                target.EndMap();
                target.EndPart();

                mapToPage.Translate(-area.Left, area.Bottom);
                mapToPage.Scale(1, -1);
                target.AddPage(area.Size, area, mapToPage, new object[] { part }, null);
                string document = target.FinishDocument();
                LoopResults.SaveSvg("union-form-" + name, document);
                return XDocument.Parse(document);
            }
        }

        // A map with the geometric conversions of Skia, which the union needs.
        private static Map CreateMap()
        {
            return new Map(new Skia_TextMetrics(), new Skia_FileLoader(AppContext.BaseDirectory), new Skia_PathGeometry());
        }

        // Add an area of an area symbol to a map, whose outline is a polygon.
        // map: the map, open for writing.
        // symdef: the area symbol definition.
        // coordinates: the corners of the polygon, x and y in turn.
        private static void AddArea(Map map, AreaSymDef symdef, params float[] coordinates)
        {
            PointF[] points = new PointF[coordinates.Length / 2 + 1];
            for (int i = 0; i < coordinates.Length / 2; ++i)
                points[i] = new PointF(coordinates[2 * i], coordinates[2 * i + 1]);
            points[points.Length - 1] = points[0];
            map.AddSymbol(new AreaSymbol(symdef, new SymPathWithHoles(new SymPath(points), null), 0, new PointF(0, 0)));
        }

        // The transparency group of the palette color at a position in the color table.
        // document: the document.
        // position: the position.
        private static XElement TransparencyGroup(XDocument document, int position)
        {
            string text = position.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return document.Descendants(Svg + "g").Single(group => (string)group.Attribute("data-c") == text);
        }

        // The path data of the clip that an element refers to with clip-path.
        // document: the document.
        // element: the element.
        private static string ClipData(XDocument document, XElement element)
        {
            string reference = (string)element.Attribute("clip-path");
            string id = reference.Substring("url(#".Length, reference.Length - "url(#".Length - 1);
            XElement clip = document.Descendants(Svg + "clipPath").Single(clipPath => (string)clipPath.Attribute("id") == id);
            return string.Concat(clip.Descendants(Svg + "path").Select(path => (string)path.Attribute("d")));
        }

        [Test]
        public void EachPaletteCutterIsOneFillUnderAClipOfItsUnion()
        {
            using (Map map = CreateMap()) {
                SymColor green = new SymColor("Green", 1, 0.8F, 0, 1, 0, false);
                using (map.Write()) {
                    map.AddColor(green);
                    AreaSymDef filled = new AreaSymDef("Filled", "401.0", green, null);
                    map.AddSymdef(filled);
                    AddArea(map, filled, 0, 0, 4, 0, 4, 4, 0, 4);
                    AddArea(map, filled, 2, 2, 6, 2, 6, 6, 2, 6);
                    AreaSymDef hatched = new AreaSymDef("Hatched", "402.0", null, null);
                    AreaSymDef.HatchInfo hatching = new AreaSymDef.HatchInfo();
                    hatching.hatchColor = green;
                    hatching.hatchWidth = 0.12F;
                    hatching.hatchSpacing = 0.5F;
                    hatching.hatchAngle = 45;
                    hatched.AddHatching(hatching);
                    map.AddSymdef(hatched);
                    AddArea(map, hatched, 10, 0, 14, 0, 14, 4, 10, 4);
                }

                XDocument document = WriteUnionForm("cutters", map);
                XElement transparencyGroup = TransparencyGroup(document, 0);
                List<XElement> cutters = transparencyGroup.Elements(Svg + "g").Where(group => group.Attribute("data-u") != null).ToList();
                Assert.AreEqual(2, cutters.Count, "one group for each palette cutter");
                Assert.AreEqual("0", (string)cutters[0].Attribute("data-u"), "the full coverage is the first palette cutter");
                Assert.AreEqual(1, cutters[0].Descendants(Svg + "path").Count(), "one fill");
                StringAssert.DoesNotContain("M", ClipData(document, cutters[0]).Substring(1).ToUpperInvariant(), "the union of the two squares is one outline");
                Assert.IsNotNull(cutters[1].Attribute("data-g"), "the pattern cutter carries the place of its coverage prototype");
                Assert.IsNotNull(cutters[1].Attribute("data-s"), "the pattern cutter carries the symbol definition of its prototype");
            }
        }

        [Test]
        public void TheHitLayerHoldsTheCoveragesWithTheirKeys()
        {
            using (Map map = CreateMap()) {
                SymColor blue = new SymColor("Blue", 1, 1, 0, 0, 0, false);
                List<string> keys = new List<string>();
                using (map.Write()) {
                    map.AddColor(blue);
                    AreaSymDef filled = new AreaSymDef("Filled", "401.0", blue, null);
                    map.AddSymdef(filled);
                    AddArea(map, filled, 0, 0, 4, 0, 4, 4, 0, 4);
                    AddArea(map, filled, 2, 2, 6, 2, 6, 6, 2, 6);
                }
                using (map.Read())
                    keys.AddRange(map.AllSymbols.Select(symbol => symbol.Key.Text));

                XDocument document = WriteUnionForm("hit-layer", map);
                XElement hitLayer = TransparencyGroup(document, 0).Elements(Svg + "g").Single(group => group.Attribute("data-h") != null);
                StringAssert.Contains("visibility:hidden", (string)hitLayer.Attribute("style"));
                StringAssert.Contains("pointer-events:painted", (string)hitLayer.Attribute("style"));
                List<string> written = hitLayer.Descendants().Where(element => element.Attribute("data-k") != null)
                                               .SelectMany(element => ((string)element.Attribute("data-k")).Split(' ')).ToList();
                CollectionAssert.AreEquivalent(keys, written, "the hit layer carries the key of each symbol");
            }
        }

        [Test]
        public void TheUnionKeepsTheCurvesOfACircle()
        {
            using (Map map = CreateMap()) {
                SymColor black = new SymColor("Black", 1, 0, 0, 0, 1, false);
                using (map.Write()) {
                    map.AddColor(black);
                    Glyph glyph = new Glyph();
                    glyph.AddFilledCircle(black, new PointF(0, 0), 4);
                    glyph.ConstructionComplete();
                    PointSymDef symdef = new PointSymDef("Dot", "501.0", glyph, false);
                    map.AddSymdef(symdef);
                    map.AddSymbol(new PointSymbol(symdef, new PointF(0, 0), 0, null));
                    map.AddSymbol(new PointSymbol(symdef, new PointF(3, 0), 0, null));
                }

                XDocument document = WriteUnionForm("circles", map);
                XElement cutter = TransparencyGroup(document, 0).Elements(Svg + "g").Single(group => group.Attribute("data-u") != null);
                string data = ClipData(document, cutter);
                Assert.That(data.IndexOfAny(new[] { 'q', 'Q', 'c', 'C', 'a', 'A' }) >= 0, "the union of two circles is written with curves: " + data);
            }
        }
    }
}
