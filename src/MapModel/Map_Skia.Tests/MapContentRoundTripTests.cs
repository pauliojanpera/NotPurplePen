using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;

using SkiaSharp;

namespace Map_Skia.Tests
{
    using PurplePen.Graphics2D;
    using PurplePen.MapModel;
    using Map_Skia;
    using NUnit.Framework;

    // Round-trips, through the records of its content (ticket 035), a map built to hold the parts of Map that the maps of
    // the rendering checks do not have, so that each kind of record and each of its fields is read back once: the GPS
    // reference with its points, the hidden layout layer, the symbol definitions that combinations hold without the
    // list of the map, one of them with a border of its own, a double line with dashes, the rotation center of an area,
    // the alignments of a text along a line, hidden objects of the image layer, and an image of the layout layer with
    // its data. RenderingUtil.VerifyTestFile round-trips the maps of the rendering checks.
    [TestFixture]
    public class MapContentRoundTripTests
    {
        // The area of the map that the drawings show, and their size in pixels.
        private static readonly RectangleF MapArea = new RectangleF(-20, -15, 40, 30);
        private static readonly Size PixelSize = new Size(400, 300);

        [Test]
        public void EachKindOfRecordAndEachOfItsFieldsComesBack()
        {
            using (Map map = CreateMap()) {
                RenderingUtil.CheckContentRoundTrip(map, PixelSize, MapArea, CreateRenderOptions(), true, false, true, TestContext.CurrentContext.TestDirectory);

                // The hidden layout layer is content too; the map that was read hides it, and draws the same without it.
                using (map.Write())
                    map.HideLayout = true;
                RenderingUtil.CheckContentRoundTrip(map, PixelSize, MapArea, CreateRenderOptions(), true, false, true, TestContext.CurrentContext.TestDirectory);
            }
        }

        // The records keep the depth reduction methods that a drawing gives to the uses of the inks and to the process
        // colorants, an AM screen and an array of thresholds, and the reader gives them back. The ink of a palette color has
        // the methods of the uses that the palette color has in the map, and that of its IOF color where the use of the IOF
        // color has a method of its own (NPP-080 and NPP-081).
        [Test]
        public void DepthReductionMethodsOfTheUsesAndOfTheProcessColorantsComeBack()
        {
            ThresholdMethod lines = ThresholdMethod.AmScreen("Lines", 150, 45, SpotFunction.Euclidean);
            ThresholdMethod array = new ThresholdMethod("Array", 3, 2, new byte[] { 1, 64, 128, 192, 255, 32 });
            ThresholdMethod black = ThresholdMethod.AmScreen("Screen of the process black", 106.07F, 45, SpotFunction.Euclidean);
            ThresholdMethod brownLines = ThresholdMethod.AmScreen("Brown lines", 200, 15, SpotFunction.Euclidean);
            IofColor iofBrown = IofColor.FromName("Brown 100%");
            DepthReductionMethods methods = new DepthReductionMethods(
                new Dictionary<InkUse, DepthReductionMethod> { { InkUse.Lines, lines }, { InkUse.Areas, array } },
                new Dictionary<Colorant, DepthReductionMethod> { { Colorant.Black, black } },
                new Dictionary<IofColorUse, DepthReductionMethod> { { new IofColorUse(iofBrown, InkUse.Lines), brownLines } });
            CheckMethodsComeBack(methods, new (string, InkUse, DepthReductionMethod)[] { ("Black", InkUse.Lines, lines), ("Brown", InkUse.Lines, brownLines), ("Blue", InkUse.Lines, lines), ("Yellow", InkUse.Lines, lines), ("Yellow", InkUse.Areas, array) },
                                 new Dictionary<Colorant, DepthReductionMethod> { { Colorant.Black, black } });
        }

        // The records keep the model-based error diffusion of each use of the inks and of each process colorant, and that of the use of an IOF
        // color beside a screen.
        [Test]
        public void ErrorDiffusionComesBack()
        {
            DepthReductionMethod diffusion = ModelBasedErrorDiffusion.Instance, screen = ThresholdMethod.AmScreen("Lines", 150, 45, SpotFunction.Euclidean);
            Dictionary<Colorant, DepthReductionMethod> ofColorants = Colorant.ProcessColorants.ToDictionary(colorant => colorant, colorant => diffusion);
            CheckMethodsComeBack(new DepthReductionMethods(InkUses.All.ToDictionary(use => use, use => diffusion), ofColorants),
                                 new[] { ("Black", InkUse.Lines, diffusion), ("Brown", InkUse.Lines, diffusion), ("Blue", InkUse.Lines, diffusion), ("Blue", InkUse.Points, diffusion), ("Yellow", InkUse.Lines, diffusion), ("Yellow", InkUse.Areas, diffusion) }, ofColorants);
            CheckMethodsComeBack(new DepthReductionMethods(new Dictionary<InkUse, DepthReductionMethod> { { InkUse.Lines, screen } }, null,
                                                           new Dictionary<IofColorUse, DepthReductionMethod> { { new IofColorUse(IofColor.FromName("Brown 100%"), InkUse.Lines), diffusion } }),
                                 new[] { ("Black", InkUse.Lines, screen), ("Brown", InkUse.Lines, diffusion), ("Blue", InkUse.Lines, screen), ("Yellow", InkUse.Lines, screen) }, new Dictionary<Colorant, DepthReductionMethod>());
        }

        // Check that the records of a map have depth reduction methods, and that a map that is read from them has the same records.
        // methods: the methods. The palette color Brown of the map is brown 100 %.
        // ofUses: the methods of the uses that the palette colors have in the map.
        // ofColorants: those of the process colorants.
        private static void CheckMethodsComeBack(DepthReductionMethods methods, (string Color, InkUse Use, DepthReductionMethod Method)[] ofUses, Dictionary<Colorant, DepthReductionMethod> ofColorants)
        {
            Dictionary<PaletteColorKey, MapColorAnswer> answers = new Dictionary<PaletteColorKey, MapColorAnswer>();
            using (Map map = CreateMap()) {
                // Two areas and a point symbol, as the map has only lines: yellow fills the areas, and blue is in the point.
                using (map.Write()) {
                    SymColor blue = map.AllColors.Single(color => color.Name == "Blue"), yellow = map.AllColors.Single(color => color.Name == "Yellow");
                    answers.Add(PaletteColorKey.Of(map.AllColors.Single(color => color.Name == "Brown")), new MapColorAnswer(IofColor.FromName("Brown 100%")));
                    map.AddSymdef(new AreaSymDef("Open land", "401.0", yellow, null));
                    Glyph spring = new Glyph();
                    spring.AddFilledCircle(blue, new PointF(0, 0), 0.6F);
                    spring.ConstructionComplete();
                    map.AddSymdef(new PointSymDef("Spring", "312.0", spring, false));
                }

                string record = WriteRecord(map, methods.ForInks(new MapColorIdentification(answers).ForMaps(new[] { map })));
                MapContentReader.RecordedDepthReductionMethods recorded;
                using (Map read = MapContentReader.Read(record, new Skia_TextMetrics(), new Skia_FileLoader(TestContext.CurrentContext.TestDirectory), null, out recorded)) {
                    CollectionAssert.AreEquivalent(ofUses, recorded.OfUses.Select(pair => (pair.Key.Color.Name, pair.Key.Use, pair.Value)));
                    CollectionAssert.AreEquivalent(ofColorants, recorded.OfProcessColorants);
                    MapContentComparison.AssertSameText(record, WriteRecord(read, recorded));
                }
            }
        }

        // The record of a map, as an XML element, with the depth reduction methods of a drawing.
        // map: the map.
        // methods: the methods.
        private static string WriteRecord(Map map, IDepthReductionMethodSource methods)
        {
            StringBuilder text = new StringBuilder();
            text.Append('<').Append(MapContentWriter.Prefix).Append("map xmlns:npp=\"").Append(MapContentWriter.Namespace).Append('"');
            MapContentWriter.WriteAttributes(text, map);
            text.Append(">\n");
            MapContentWriter.WriteRecords(text, map, null, methods);
            text.Append("</").Append(MapContentWriter.Prefix).Append("map>\n");
            return text.ToString();
        }

        // The records keep the inks of the display and of the base colors of the IOF, with their colorants, and which ink of a
        // palette color is derived from which (tickets 070 and 076).
        [Test]
        public void InksOfTheDisplayAndOfTheIofBaseColorsAndTheSourcesOfTheDerivedInksComeBack()
        {
            using (Map map = new Map(new Skia_TextMetrics(), new Skia_FileLoader(TestContext.CurrentContext.TestDirectory), null)) {
                using (map.Write()) {
                    Colorant brown = new Colorant("BROWN", CmykColor.FromCmyk(0, 0.56F, 1, 0.18F), new ColorantScreen(150, 45));
                    map.AddSpotColorant(brown);

                    SymColor derivedFromPlates = new SymColor("Brown 50%", 1, 0, 0.28F, 0.5F, 0.09F, false);
                    derivedFromPlates.SetSpotComposition(new InkComponent[] { new InkComponent(brown, 0.5F) });
                    derivedFromPlates.DeriveInk(ColoringTechnique.LaserPrinting, ColoringTechnique.PlatePrinting);
                    derivedFromPlates.DeriveInk(ColoringTechnique.Display, ColoringTechnique.PlatePrinting);
                    derivedFromPlates.SetInk(IofColor.FromName("Brown 50%").Ink);
                    map.AddColor(derivedFromPlates);

                    SymColor derivedFromDisplay = new SymColor("Green", 2, 0.76F, 0, 0.91F, 0, false);
                    derivedFromDisplay.SetInk(Ink.FromRgb("Green of the display", 0.24F, 1, 0.09F));
                    derivedFromDisplay.DeriveInk(ColoringTechnique.LaserPrinting, ColoringTechnique.Display);
                    map.AddColor(derivedFromDisplay);

                    map.AddColor("Black", 3, 0, 0, 0, 1, true);
                }

                string record = MapContentComparison.ContentRecord(map);
                foreach (string line in new string[] {
                    "<npp:colorant position=\"4\" name=\"BROWN\" coloring-technique=\"plate-printing\" appearance=\"0,.56,1,.18\" screen-frequency=\"150\" screen-angle=\"45\"/>",
                    "<npp:colorant position=\"5\" name=\"Brown\" coloring-technique=\"iof-base-colors\"/>",
                    "<npp:colorant position=\"6\" name=\"Red\" coloring-technique=\"display\" appearance=\"0,1,1,0\"/>",
                    "<npp:ink coloring-technique=\"laser-printing\" source=\"plate-printing\" name=\"Brown 50%\">",
                    "<npp:ink coloring-technique=\"display\" source=\"plate-printing\"/>",
                    "<npp:ink coloring-technique=\"iof-base-colors\" name=\"Brown 50%\">",
                    "<npp:ink coloring-technique=\"laser-printing\" source=\"display\" name=\"Green\">",
                    "<npp:ink coloring-technique=\"display\" name=\"Green of the display\">",
                    "<npp:ink coloring-technique=\"display\" source=\"laser-printing\"/>",
                })
                    StringAssert.Contains(line + "\n", record);

                using (Map read = MapContentReader.Read(record, new Skia_TextMetrics(), new Skia_FileLoader(TestContext.CurrentContext.TestDirectory), null)) {
                    MapContentComparison.AssertSameNonDrawingParts(map, read);
                    MapContentComparison.AssertSameText(record, MapContentComparison.ContentRecord(read));
                }
            }
        }

        // The render options of the drawings: the resolution of their pixels, with pattern fills.
        private static RenderOptions CreateRenderOptions()
        {
            RenderOptions renderOptions = new RenderOptions();
            renderOptions.usePatternBitmaps = true;
            renderOptions.minResolution = MapArea.Width / PixelSize.Width;
            renderOptions.renderTemplates = RenderTemplateOption.MapAndTemplates;
            return renderOptions;
        }

        // Create the map: palette colors, a double line with dashes, an area combination of an area that is not in the
        // list of the map with a border that is not in it either and a line that is in it, a line combination with a
        // component of its own, a text for lines, the image layer and the layout layer, and an object of each.
        private static Map CreateMap()
        {
            Map map = new Map(new Skia_TextMetrics(), new Skia_FileLoader(TestContext.CurrentContext.TestDirectory), null);
            using (map.Write()) {
                SymColor black = map.AddColor("Black", 1, 0, 0, 0, 1, true);
                SymColor brown = map.AddColor("Brown", 2, 0, 0.56F, 1, 0.18F, true);
                SymColor blue = map.AddColor("Blue", 3, 1, 0.1F, 0, 0, false);
                SymColor yellow = map.AddColor("Yellow", 4, 0, 0.27F, 0.79F, 0, false);

                map.GpsReferenceInfo = new GpsReferenceInfo(true, 1.5F, new List<GpsReferencePoint> {
                    new GpsReferencePoint("North gate", new PointF(-10.5F, 7.25F), 24.938379, 60.169857, true),
                    new GpsReferencePoint(null, new PointF(12.125F, -8.5F), 24.941246, 60.167521, false),
                });

                // A road: a double line whose fill is dashed, without a main line.
                LineSymDef.DashInfo dashes = new LineSymDef.DashInfo();
                dashes.dashLength = 2;
                dashes.firstDashLength = 1;
                dashes.lastDashLength = 1.5F;
                dashes.gapLength = 0.5F;
                dashes.minGaps = 1;
                LineSymDef.DoubleLineInfo doubleLines = new LineSymDef.DoubleLineInfo();
                doubleLines.doubleThick = 0.8F;
                doubleLines.doubleFillColor = yellow;
                doubleLines.doubleLeftColor = black;
                doubleLines.doubleRightColor = brown;
                doubleLines.doubleLeftWidth = 0.12F;
                doubleLines.doubleRightWidth = 0.18F;
                doubleLines.doubleFillDashed = true;
                doubleLines.doubleDashes = dashes;
                LineSymDef road = new LineSymDef("Road", "503.0", null, 0, LineJoinMode.Round, LineCapMode.Flat);
                road.SetDoubleLines(doubleLines);
                map.AddSymdef(road);

                // An edge, in the list of the map, which both combinations use.
                LineSymDef edge = new LineSymDef("Edge", "506.0", black, 0.25F, LineJoinMode.Miter, LineCapMode.Round);
                map.AddSymdef(edge);

                // An area combination: an area of its own, hatched, with a border of its own, and the edge.
                LineSymDef ownBorder = new LineSymDef("Border of its own", null, brown, 0.15F, LineJoinMode.Bevel, LineCapMode.Square);
                AreaSymDef ownArea = new AreaSymDef("Area of its own", null, null, ownBorder);
                AreaSymDef.HatchInfo hatching = new AreaSymDef.HatchInfo();
                hatching.hatchColor = blue;
                hatching.hatchWidth = 0.1F;
                hatching.hatchSpacing = 0.6F;
                hatching.hatchAngle = 30;
                hatching.hatchOffset = 0.2F;
                hatching.hatchRotateMode = AreaSymDef.RotateMode.Always;
                ownArea.AddHatching(hatching);
                AreaComboSymDef marsh = new AreaComboSymDef("Marsh with an edge", "310.0", new SymDef[] { ownArea, edge });
                map.AddSymdef(marsh);

                // A line combination: the edge and a line of its own.
                LineSymDef ownLine = new LineSymDef("Line of its own", "", blue, 0.08F, LineJoinMode.Round, LineCapMode.Round);
                LineComboSymDef fence = new LineComboSymDef("Fence", "516.0", new LineSymDef[] { edge, ownLine });
                map.AddSymdef(fence);

                TextSymDef name = new TextSymDef("Name of a stream", "416.0", TextSymDef.PreferredSymbolKind.LineText, null);
                name.SetFont("Arial", 2.5F, TextEffects.Italic, blue, 3, 0, 0, 0, null, 0, 1, TextSymDefHorizAlignment.Left, TextSymDefVertAlignment.Baseline);
                map.AddSymdef(name);

                ImageSymDef imageLayer = new ImageSymDef(SymLayer.Image);
                map.AddSymdef(imageLayer);
                ImageSymDef layoutLayer = new ImageSymDef(SymLayer.Layout);
                map.AddSymdef(layoutLayer);

                map.AddSymbol(new LineSymbol(road, Path(new PointF(-18, -12), new PointF(-5, -4), new PointF(8, -10))));
                map.AddSymbol(new AreaSymbol(marsh, new SymPathWithHoles(Path(new PointF(-16, 2), new PointF(-4, 2), new PointF(-4, 12), new PointF(-16, 12), new PointF(-16, 2)), null),
                                             25, new PointF(-10.5F, 6.75F)));
                map.AddSymbol(new LineSymbol(fence, Path(new PointF(0, 12), new PointF(6, 4), new PointF(17, 9))));
                map.AddSymbol(new LineTextSymbol(name, Path(new PointF(-2, -13), new PointF(16, -6)), "Small brook",
                                                 TextSymDefHorizAlignment.Center, TextSymDefVertAlignment.TopAscent));

                // Objects of the image layer that are hidden, and an image of the layout layer with its data.
                map.AddSymbol(new ImageAreaSymbol(imageLayer, new SymPathWithHoles(Path(new PointF(2, -3), new PointF(9, -3), new PointF(9, 2), new PointF(2, -3)), null),
                                                  CmykColor.FromCmyk(0.1F, 0.2F, 0.3F, 0.4F), false, 3));
                map.AddSymbol(new ImageTextSymbol(imageLayer, new string[] { "Hidden", "  two spaces  " }, CmykColor.FromCmyk(0, 1, 1, 0), "Arial", 2,
                                                  new PointF(12, 0), 10, 0, false, 4));
                map.AddSymbol(new ImageBitmapSymbol(layoutLayer, "checks.png", new PointF(13, -11), 0.75F, 0.5F, PngOfChecks(), true, 5, map.FileLoader));
            }
            return map;
        }

        // A path through points.
        // points: the points.
        private static SymPath Path(params PointF[] points)
        {
            return new SymPath(points);
        }

        // The PNG data of a small image of colored checks, which the image of the layout layer embeds.
        private static byte[] PngOfChecks()
        {
            using (SKBitmap bitmap = new SKBitmap(6, 4))
            using (MemoryStream stream = new MemoryStream()) {
                SKColor[] colors = { SKColors.Red, SKColors.Lime, SKColors.Blue, SKColors.Yellow };
                for (int y = 0; y < bitmap.Height; ++y) {
                    for (int x = 0; x < bitmap.Width; ++x)
                        bitmap.SetPixel(x, y, colors[(x + 2 * y) % colors.Length]);
                }
                using (SKData data = bitmap.Encode(SKEncodedImageFormat.Png, 100))
                    data.SaveTo(stream);
                return stream.ToArray();
            }
        }
    }
}
