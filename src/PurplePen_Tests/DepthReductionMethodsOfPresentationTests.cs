#if TEST

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using TestingUtils;

namespace PurplePen.Tests
{
    // The depth reduction methods of a presentation (MapPresentation.DepthReductionMethods), which reduce each map.
    [TestClass]
    public class DepthReductionMethodsOfPresentationTests : TestFixtureBase
    {
        private static readonly Dictionary<InkUse, DepthReductionMethod> methods = new Dictionary<InkUse, DepthReductionMethod> {
            { InkUse.Points, ThresholdMethod.ClusteredDotScreen(4, 4) }, { InkUse.Lines, ThresholdMethod.ClusteredDotScreen(3, 3) }, { InkUse.Areas, ThresholdMethod.ClusteredDotScreen(6, 2) },
        };

        // The same presentation reduces a map of Mapper and a map of OCAD, which have different palettes, with its methods. The bits
        // that change with the method of one use are those of the result pixels whose topmost use it is. Each use has such bits in
        // both maps, and they are the bits of a reduction of all the uses with that method.
        [TestMethod]
        public void EachUseHasItsMethodInEachMap()
        {
            MapPresentation presentation = MakePresentation(methods);
            foreach (string mapFile in new[] { "openmapper\\Hakola malli.omap", "marymoor.ocd" }) {
                MapDisplay display = new MapDisplay();
                display.SetMapFile(MapType.OCAD, TestUtil.GetTestFile("..\\MapModel\\TestFiles\\" + mapFile));
                byte[] bits = Reduce(display, presentation);
                foreach (InkUse use in InkUses.All) {
                    byte[] withAnotherMethod = Reduce(display, MakePresentation(new Dictionary<InkUse, DepthReductionMethod>(methods) { [use] = ThresholdMethod.ClusteredDotScreen(5, 1) }));
                    byte[] ofAllUses = Reduce(display, MakePresentation(InkUses.All.ToDictionary(all => all, all => methods[use])));
                    int bitsOfUse = 0;
                    for (int i = 0; i < bits.Length; ++i) {
                        int changed = bits[i] ^ withAnotherMethod[i];
                        Assert.AreEqual(0, changed & (bits[i] ^ ofAllUses[i]), $"{mapFile}, {use}, byte {i}");
                        bitsOfUse += BitOperations.PopCount((uint)changed);
                    }
                    Assert.IsTrue(bitsOfUse > 100, $"{mapFile}: {bitsOfUse} bits change with the method of the {use}");
                }
            }
        }

        // The model-based error diffusion of one use changes the bits of that use, and the others keep the bits of their screens.
        [TestMethod]
        public void ErrorDiffusionOfAUseLeavesTheBitsOfTheOthers()
        {
            Dictionary<RectangleF, InkUse> shapes = new Dictionary<RectangleF, InkUse> {
                { new RectangleF(1, 1, 18, 2), InkUse.Lines }, { new RectangleF(1, 5, 18, 2), InkUse.Lines }, { new RectangleF(3, 13, 2, 2), InkUse.Points }, { new RectangleF(11, 12, 8, 4), InkUse.Areas },
            };
            string mapFile = Path.Combine(Path.GetTempPath(), "error-diffusion-" + Guid.NewGuid().ToString("N") + ".ocd");
            try {
                WriteMapOfUses(mapFile, "Brown", CmykColor.FromCmyk(0, 0.56F, 1, 0.18F));
                MapDisplay display = new MapDisplay();
                display.SetMapFile(MapType.OCAD, mapFile);
                byte[] screened = Reduce(display, MakePresentation(methods));
                foreach (InkUse use in InkUses.All) {
                    byte[] bits = Reduce(display, MakePresentation(new Dictionary<InkUse, DepthReductionMethod>(methods) { [use] = ModelBasedErrorDiffusion.Instance }));
                    foreach ((RectangleF area, InkUse useOfShape) in shapes)
                        Assert.AreEqual(use != useOfShape, HaveSameBits(bits, screened, display, area), $"the error diffusion of the {use} in the {useOfShape}");
                }
            }
            finally {
                File.Delete(mapFile);
            }
        }

        // The brown lines of two maps have the method that the presentation gives to the lines of the IOF color, although the browns
        // of the maps have different names and CMYK values. The brown points and areas, the lines in brown 50 % and the lines in a
        // palette color that is not identified have the methods of their uses. It is the same whether the presentation has the own
        // numbers of the map or the shades of the IOF colors.
        [TestMethod]
        public void LinesOfAnIofColorHaveTheirMethodInEachMap()
        {
            IofColor brown = IofColor.FromName("Brown 100%");
            DepthReductionMethod methodOfBrownLines = ThresholdMethod.ClusteredDotScreen(5, 1);
            DepthReductionMethods methodsOfPresentation = new DepthReductionMethods(methods, null, new Dictionary<IofColorUse, DepthReductionMethod> { { new IofColorUse(brown, InkUse.Lines), methodOfBrownLines } });
            Dictionary<string, (RectangleF Area, DepthReductionMethod Method)> shapes = new Dictionary<string, (RectangleF Area, DepthReductionMethod Method)> {
                { "the brown line", (new RectangleF(1, 1, 18, 2), methodOfBrownLines) }, { "the line in brown 50 %", (new RectangleF(1, 5, 18, 2), methods[InkUse.Lines]) },
                { "the line that is not identified", (new RectangleF(1, 9, 18, 2), methods[InkUse.Lines]) }, { "the brown point", (new RectangleF(3, 13, 2, 2), methods[InkUse.Points]) },
                { "the brown area", (new RectangleF(11, 12, 8, 4), methods[InkUse.Areas]) },
            };

            string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "methods-of-iof-colors-" + Guid.NewGuid().ToString("N"))).FullName;
            try {
                foreach ((string name, CmykColor value) in new[] { ("PMS471_Ruskea", CmykColor.FromCmyk(0, 0.56F, 1, 0.18F)), ("Contours", CmykColor.FromCmyk(0.15F, 0.6F, 0.8F, 0.1F)) }) {
                    MapDisplay display = new MapDisplay();
                    string mapFile = Path.Combine(folder, name + ".ocd");
                    WriteMapOfUses(mapFile, name, value);
                    display.SetMapFile(MapType.OCAD, mapFile);
                    display.MapColorIdentification = new MapColorIdentification(new Dictionary<PaletteColorKey, MapColorAnswer> {
                        { new PaletteColorKey(name, 1), new MapColorAnswer(brown) }, { new PaletteColorKey("Light " + name, 2), new MapColorAnswer(IofColor.FromName("Brown 50%")) },
                    });

                    foreach (PresentationMapColors mapColors in Enum.GetValues<PresentationMapColors>()) {
                        MapPresentation presentation = MapPresentation.ScreenedLaserPrinting with { MapColors = mapColors, DepthReductionMethods = methodsOfPresentation };
                        byte[] bits = Reduce(display, presentation);
                        foreach (DepthReductionMethod method in methods.Values.Append(methodOfBrownLines)) {
                            byte[] ofOneMethod = Reduce(display, presentation with { DepthReductionMethods = new DepthReductionMethods(InkUses.All.ToDictionary(use => use, use => method), null) });
                            foreach ((string shape, (RectangleF area, DepthReductionMethod methodOfShape)) in shapes)
                                Assert.AreEqual(method == methodOfShape, HaveSameBits(bits, ofOneMethod, display, area), $"{name}, {mapColors}: {shape} with {method}");
                        }
                    }
                }
            }
            finally {
                Directory.Delete(folder, true);
            }
        }

        // The lines of a course have the method that the presentation gives to the lines in purple 100 %, although the user has given
        // no answers. Without the base map and the control descriptions, a drawing has no other lines.
        [TestMethod]
        public async Task LinesOfACourseHaveTheMethodOfPurple()
        {
            TestUI ui = TestUI.Create();
            Assert.IsTrue(await ui.controller.LoadInitialFile(TestUtil.GetTestFile("bitmapcreate\\GRC.ppen"), true), ui.output.ToString());
            ui.controller.SelectTab(1);
            MapPresentation presentation = MakePresentation(methods) with { HasBaseMap = false, HasControlDescriptions = false };
            ui.controller.ShowPresentation(presentation, DeviceProfile.BrotherMfcL9550Cdw);
            MapDisplay display = ui.controller.MapDisplay;
            display.SetCourse(ui.controller.GetCourseLayout());

            RectangleF page = Geometry.RectangleFromCenterSize(ui.controller.GetCurrentPrintAreaRectangle(PrintAreaKind.OnePart).Center(), new SizeF(60, 40));
            DepthReductionMethod methodOfPurpleLines = ThresholdMethod.ClusteredDotScreen(5, 1);
            byte[] bits = ReduceWith(new DepthReductionMethods(methods, null, new Dictionary<IofColorUse, DepthReductionMethod> { { new IofColorUse(IofColor.Purple, InkUse.Lines), methodOfPurpleLines } }));
            CollectionAssert.AreEqual(ReduceWith(new DepthReductionMethods(new Dictionary<InkUse, DepthReductionMethod>(methods) { [InkUse.Lines] = methodOfPurpleLines }, null)), bits);
            CollectionAssert.AreNotEqual(ReduceWith(new DepthReductionMethods(methods, null)), bits);

            byte[] ReduceWith(DepthReductionMethods methodsOfPresentation) => Reduce(display, presentation with { DepthReductionMethods = methodsOfPresentation }, page);
        }

        // Write an OCAD map with a line, a point and an area in a brown, a line in a lighter brown, and a line in green, on a page of
        // 20 × 17 mm.
        // fileName: the path of the file.
        // name, value: the name and the CMYK value of the brown.
        private static void WriteMapOfUses(string fileName, string name, CmykColor value)
        {
            using (Map map = new Map(new Skia_TextMetrics(), null)) {
                using (map.Write()) {
                    SymColor brown = map.AddColor(name, 1, value.Cyan, value.Magenta, value.Yellow, value.Black, false);
                    SymColor lightBrown = map.AddColor("Light " + name, 2, value.Cyan / 2, value.Magenta / 2, value.Yellow / 2, value.Black / 2, false);
                    SymColor green = map.AddColor("Green", 3, 0.76F, 0, 0.91F, 0, false);
                    int number = 100;
                    foreach ((SymColor color, float y) in new[] { (brown, 2F), (lightBrown, 6F), (green, 10F) }) {
                        LineSymDef line = new LineSymDef(color.Name, ++number + ".0", color, 3, LineJoinMode.Miter, LineCapMode.Flat);
                        map.AddSymdef(line);
                        map.AddSymbol(new LineSymbol(line, new SymPath(new[] { new PointF(0, y), new PointF(20, y) })));
                    }

                    Glyph dot = new Glyph();
                    dot.AddFilledCircle(brown, new PointF(0, 0), 4);
                    dot.ConstructionComplete();
                    PointSymDef point = new PointSymDef("Point", "201.0", dot, false);
                    map.AddSymdef(point);
                    map.AddSymbol(new PointSymbol(point, new PointF(4, 14), 0, null));
                    AreaSymDef area = new AreaSymDef("Area", "301.0", brown, null);
                    map.AddSymdef(area);
                    map.AddSymbol(new AreaSymbol(area, new SymPathWithHoles(new SymPath(new[] { new PointF(10, 11.7F), new PointF(20, 11.7F), new PointF(20, 17), new PointF(10, 17), new PointF(10, 11.7F) }), null), 0, new PointF()));
                }
                InputOutput.WriteFile(fileName, map, new MapFileFormat(MapFileFormatKind.OCAD, 12));
            }
        }

        private static MapPresentation MakePresentation(IReadOnlyDictionary<InkUse, DepthReductionMethod> methodsOfUses)
        {
            return MapPresentation.ScreenedLaserPrinting with { DepthReductionMethods = new DepthReductionMethods(methodsOfUses, null) };
        }

        // The page of 40 × 30 mm in the middle of a map.
        private static RectangleF PageOf(MapDisplay display)
        {
            return Geometry.RectangleFromCenterSize(display.Bounds.Center(), new SizeF(40, 30));
        }

        // Reduce the page in the middle of a map for the device of the TIFF export. Returns the bits of the process colorants, row by
        // row.
        // display: the map display, which shows the presentation.
        // presentation: the presentation.
        private static byte[] Reduce(MapDisplay display, MapPresentation presentation)
        {
            return Reduce(display, presentation, PageOf(display));
        }

        // Reduce a page.
        // page: the page on the map.
        private static byte[] Reduce(MapDisplay display, MapPresentation presentation, RectangleF page)
        {
            display.Drawing = new PresentationDrawing(presentation, DrawingTarget.Raster);
            List<byte> reduced = new List<byte>();
            new FourColorRoute(display, DeviceProfile.BrotherMfcL9550Cdw, page, 1, false).Reduce(new Rectangle(new Point(0, 0), FourColorRoute.GetPageSize(DeviceProfile.BrotherMfcL9550Cdw, page, 1, false)),
                (band, bits) => reduced.AddRange(bits.SelectMany(row => row).SelectMany(bitsOfColorant => bitsOfColorant)));
            return reduced.ToArray();
        }

        // Have two reductions of the page of a map the same bits in an area?
        // bits, others: the bits, as Reduce gives them.
        // display: the map display.
        // area: the area, in map coordinates.
        private static bool HaveSameBits(byte[] bits, byte[] others, MapDisplay display, RectangleF area)
        {
            RectangleF page = PageOf(display);
            int width = FourColorRoute.GetPageSize(DeviceProfile.BrotherMfcL9550Cdw, page, 1, false).Width, bytesOfRow = (width + 7) / 8;
            Rectangle pixels = Rectangle.FromLTRB((int)Math.Ceiling((area.Left - page.Left) / 25.4F * 1200), (int)Math.Ceiling((page.Bottom - area.Bottom) / 25.4F * 600),
                                                  (int)Math.Floor((area.Right - page.Left) / 25.4F * 1200), (int)Math.Floor((page.Bottom - area.Top) / 25.4F * 600));
            for (int y = pixels.Top; y < pixels.Bottom; ++y) {
                for (int x = pixels.Left; x < pixels.Right; ++x) {
                    for (int k = 0; k < 4; ++k) {
                        int at = (y * 4 + k) * bytesOfRow + x / 8;
                        if (((bits[at] ^ others[at]) & (0x80 >> (x % 8))) != 0)
                            return false;
                    }
                }
            }
            return true;
        }
    }
}

#endif
