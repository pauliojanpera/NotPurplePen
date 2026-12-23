using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using PdfSharp.Pdf;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using TestingUtils;
using static RenderingTestCases.ColorSquaresMap;

namespace Map_PDF.Tests
{
    // The colorant separations of the PDF files that the PDF encoding writes, as Ghostscript draws them (PdfSeparations), against
    // the PDF exports of OCAD and the separations that Mapper exports, and the color spaces of the inks.
    [TestFixture]
    public class PdfColorantTests
    {
        // One step of a byte, in which a share that a plate rounds can differ.
        private const float ShareTolerance = 1.5F / 255;

        // The area of the maps of squares.
        private static readonly RectangleF area = new RectangleF(0, 0, 20, 10);

        private string folder;

        [OneTimeSetUp]
        public void MakeFolder()
        {
            folder = Directory.CreateTempSubdirectory("npp-pdf-colorants-").FullName;
        }

        [OneTimeTearDown]
        public void DeleteFolder()
        {
            Directory.Delete(folder, true);
        }

        // OCAD's PDF export in process colors writes each palette color of the sample of ticket NPP-027 as a transparency group
        // with its opacity and its blend mode, and overprints the colors with the overprint flag. The palette color order in CMYK
        // and laser printing by colorants composite alike.
        [TestCase(RenderingMode.PaletteColorOrder)]
        [TestCase(RenderingMode.Colorants)]
        public void ProcessColorantsOfTheSampleAreThoseOfOcad(RenderingMode renderingMode)
        {
            RenderOptions options = new RenderOptions { renderingMode = renderingMode, coloringTechnique = ColoringTechnique.LaserPrinting, overprintMode = OverprintMode.ByPaletteColor };
            int regions = CompareSampleWithOcad(options, "ocad-viewer-export-cmyk.pdf", new[] { "Cyan", "Magenta", "Yellow", "Black" }, region => true);
            Assert.AreEqual(336, regions);
        }

        // OCAD's PDF export of the spot color separations writes no blend modes, and only the colors with shares of the spot
        // colorants.
        [Test]
        public void SpotColorantsOfTheSampleAreThoseOfOcad()
        {
            RenderOptions options = new RenderOptions { renderingMode = RenderingMode.Colorants, coloringTechnique = ColoringTechnique.PlatePrinting, overprintMode = OverprintMode.None };
            int regions = CompareSampleWithOcad(options, "ocad-viewer-export-spot-combined.pdf", new[] { "Spot Violet", "Spot Blue", "Spot Brown" },
                                                region => region.GetProperty("stack").EnumerateArray().All(color => color.GetString().StartsWith("Spot", StringComparison.Ordinal)));
            Assert.AreEqual(100, regions);
        }

        // Mapper draws the colorant separation of each colorant in priority order: a mixture draws with its factors, the knockout
        // erases the colorants that the palette color has no component for, and a later palette color replaces an earlier one. The
        // map is that of the Skia encoding.
        [Test]
        public void SpotColorantsFollowTheSeparationsThatMapperExports()
        {
            Map map = CreateMap();
            using (map.Write()) {
                SymColor a = AddSpotColor(map, "Spot A 100", new InkComponent(SpotA, 1));
                AddArea(map, a, 0, 0);
                AddArea(map, AddSpotColor(map, "Mixture A 40 B 60", new InkComponent(SpotA, 0.4F), new InkComponent(SpotB, 0.6F)), 0, 5);
                AddArea(map, AddSpotColor(map, "Spot B 50 knockout", new InkComponent(SpotB, 0.5F)), 2, 0);
                AddArea(map, AddSpotColor(map, "Spot B 50 overprint", new InkComponent(SpotB, 0.5F)), 10, 0);
                AreaSymDef underB = AddArea(map, a, 10, 0);
                AddArea(map, AddProcessColor(map, "Cyan 100", 1, 0, 0, 0), 14, 0);
                map.AddSymbol(new AreaSymbol(underB, new SymPathWithHoles(CreateSquarePath(14, 0, 4), null), 0, new PointF()));
            }

            PdfSeparations separations = Separate(map, "mapper", ColoringTechnique.PlatePrinting);
            AssertShare(separations, SpotA, 1, 1, 1, "the spot colorant A alone");
            AssertShare(separations, SpotA, 1, 6, 0.4F, "the spot colorant A of the mixture");
            AssertShare(separations, SpotB, 1, 6, 0.6F, "the spot colorant B of the mixture");
            AssertShare(separations, SpotA, 3, 1, 0, "the spot colorant A under the knockout");
            AssertShare(separations, SpotB, 3, 1, 0.5F, "the spot colorant B of the knockout");
            AssertShare(separations, SpotA, 11, 1, 1, "the spot colorant A under the overprint of B");
            AssertShare(separations, SpotB, 11, 1, 0.5F, "the spot colorant B over A");
            AssertShare(separations, SpotA, 15, 1, 1, "the spot colorant A under cyan");
            AssertShare(separations, Colorant.Cyan, 15, 1, 1, "cyan over the spot colorant A");
        }

        // The rules of the rendering mode Colorants for a share of 0, a missing share, and the blend modes of the spot colorants.
        [Test]
        public void SharesCompositeByColorant()
        {
            Map map = CreateMap();
            using (map.Write()) {
                AddArea(map, AddProcessColor(map, "Cyan 60", 0.6F, 0, 0, 0), 0, 0);
                AddArea(map, AddSpotColor(map, "Spot A 50", new InkComponent(SpotA, 0.5F)), 2, 0);
                AddArea(map, AddSpotColor(map, "Spot A 0 B 30", new InkComponent(SpotA, 0), new InkComponent(SpotB, 0.3F)), 4, 0);
                AddArea(map, AddSpotColor(map, "Spot A 50 again", new InkComponent(SpotA, 0.5F)), 0, 5);
                AddArea(map, AddSpotColor(map, "Spot A 40 Multiply", ColorBlendMode.Multiply, new InkComponent(SpotA, 0.4F)), 2, 5);
                AddArea(map, AddSpotColor(map, "Spot A 30 B 70", new InkComponent(SpotA, 0.3F), new InkComponent(SpotB, 0.7F)), 10, 5);
                AddArea(map, AddSpotColor(map, "Spot A 60 B 40 Darken", ColorBlendMode.Darken, new InkComponent(SpotA, 0.6F), new InkComponent(SpotB, 0.4F)), 12, 5);
            }

            PdfSeparations separations = Separate(map, "shares", ColoringTechnique.PlatePrinting);
            AssertShare(separations, Colorant.Cyan, 3, 1, 0.6F, "cyan under the spot color");
            AssertShare(separations, SpotA, 3, 1, 0.5F, "the spot colorant A over cyan");
            AssertShare(separations, SpotA, 5, 1, 0, "the spot colorant A under its share 0");
            AssertShare(separations, SpotB, 5, 1, 0.3F, "the spot colorant B over A");
            AssertShare(separations, SpotA, 3, 6, 0.7F, "Multiply takes the product of the complements");
            AssertShare(separations, SpotA, 5, 6, 0.4F, "Multiply over the paper");
            AssertShare(separations, SpotA, 13, 6, 0.6F, "Darken takes the larger share of A");
            AssertShare(separations, SpotB, 13, 6, 0.7F, "Darken takes the larger share of B");
        }

        // A pattern overprints as the fills of its palette color do.
        [Test]
        public void PatternLeavesTheColorantsBelowIt()
        {
            Map map = CreateMap();
            using (map.Write()) {
                AddArea(map, AddProcessColor(map, "Cyan 60", 0.6F, 0, 0, 0), 0, 0);
                AreaSymDef symdef = new AreaSymDef("Hatched", "301", null, null);
                symdef.AddHatching(new AreaSymDef.HatchInfo { hatchColor = AddSpotColor(map, "Spot A 50", new InkComponent(SpotA, 0.5F)), hatchWidth = 1.5F, hatchSpacing = 3 });
                map.AddSymdef(symdef);
                map.AddSymbol(new AreaSymbol(symdef, new SymPathWithHoles(CreateSquarePath(0, 0, 4), null), 0, new PointF()));
            }

            PdfSeparations separations = Separate(map, "pattern", ColoringTechnique.PlatePrinting);
            AssertShare(separations, SpotA, 2, 3, 0.5F, "a line of the hatching");
            AssertShare(separations, Colorant.Cyan, 2, 3, 0.6F, "cyan under the line");
            AssertShare(separations, SpotA, 2, 1.5F, 0, "between the lines");
            AssertShare(separations, Colorant.Cyan, 2, 1.5F, 0.6F, "cyan between the lines");
        }

        // A page that is copied from a PDF of the encoding has names of the same form for its resources.
        [Test]
        public void DrawingOverACopiedPageLeavesWhatThePageDraws()
        {
            string copiedFile = Path.Combine(folder, "copied.pdf"), fileName = Path.Combine(folder, "over-copied.pdf");
            Map[] maps = { CreateMap(), CreateMap() };
            for (int index = 0; index < maps.Length; ++index) {
                using (maps[index].Write())
                    AddArea(maps[index], AddProcessColor(maps[index], "Square", 1 - index, index, 0, 0), 10 * index, 0);
            }
            PdfEncodingTests.DrawMap(maps[0], copiedFile, area, new RenderOptions());
            PdfEncodingTests.DrawMap(maps[1], fileName, area, new RenderOptions(), beginPage: writer => writer.BeginCopiedPage(copiedFile, 0));

            PdfSeparations separations = new PdfSeparations(fileName, folder, area);
            AssertShare(separations, Colorant.Cyan, 2, 2, 1, "the square of the copied page");
            AssertShare(separations, Colorant.Magenta, 12, 2, 1, "the square drawn over it");
            AssertShare(separations, Colorant.Magenta, 2, 2, 0, "the copied page is not replaced");
        }

        // The color space of an ink names its colorants, with the shares as its components, also a share of 0. A palette color
        // without an ink of the technique has the process colorants.
        [Test]
        public void InkIsAColorOfTheColorSpaceOfItsColorants()
        {
            Colorant spotBlack = new Colorant("Black", CmykColor.FromCmyk(0, 0, 0, 1), null);
            Map map = CreateMap();
            using (map.Write()) {
                map.AddSpotColorant(spotBlack);
                AddArea(map, AddSpotColor(map, "One", new InkComponent(SpotA, 0.25F)), 0, 0);
                AddArea(map, AddSpotColor(map, "Two", new InkComponent(SpotB, 0), new InkComponent(SpotA, 1)), 5, 0);
                AddArea(map, AddSpotColor(map, "Black of a plate", new InkComponent(spotBlack, 1)), 10, 0);
                AddArea(map, AddProcessColor(map, "Process", 0.1F, 0, 0.3F, 0), 15, 0);
            }

            CollectionAssert.AreEqual(new[] { "/Separation /Spot A: 0.25", "/DeviceN [/Spot B /Spot A]: 0 1", "/Separation /Black 2: 1", "/DeviceN [/Cyan /Magenta /Yellow /Black]: 0.1 0 0.3 0" },
                                      DescribeInks(map, ColoringTechnique.PlatePrinting));
            CollectionAssert.AreEqual(Enumerable.Repeat("/DeviceN [/Cyan /Magenta /Yellow /Black]", 4), DescribeInks(map, ColoringTechnique.LaserPrinting).Select(ink => ink.Substring(0, ink.IndexOf(':'))));
        }

        // The color space and the components of the ink of each group of a map.
        // map: the map.
        // technique: the coloring technique.
        private List<string> DescribeInks(Map map, ColoringTechnique technique)
        {
            string fileName = Path.Combine(folder, "inks-" + technique + ".pdf");
            PdfEncodingTests.DrawMap(map, fileName, area, CreateOptions(technique));
            List<string> inks = new List<string>();
            foreach (PaintedGroup group in new PdfPageStructure(fileName).Pages.Single()) {
                string name = group.Operators.First(pdfOperator => pdfOperator.Name == "cs").Operands[0];
                PdfArray colorSpace = (PdfArray)PdfPageStructure.FindResource(group.Form.Elements.GetDictionary("/Resources"), "/ColorSpace", name);
                PdfArray names = colorSpace.Elements[1] as PdfArray;
                string colorants = (names == null) ? colorSpace.Elements.GetName(1) : "[" + string.Join(" ", names.Elements.Cast<PdfName>().Select(colorant => colorant.Value)) + "]";
                Assert.AreEqual("/DeviceCMYK", colorSpace.Elements.GetName(2), "the alternate color space");
                inks.Add(colorSpace.Elements.GetName(0) + " " + colorants + ": " + string.Join(" ", group.Operators.First(pdfOperator => pdfOperator.Name == "scn").Operands));
            }
            return inks;
        }

        // Compare the separations of the sample of ticket NPP-027 with those of a PDF export of OCAD, in the regions of the cells of the
        // sample. Returns the number of the regions compared.
        // options: the render options of the drawing of the sample.
        // ocadExport: the file of OCAD's export.
        // colorants: the names of the colorants to compare.
        // isCompared: whether a region is compared.
        private int CompareSampleWithOcad(RenderOptions options, string ocadExport, string[] colorants, Func<JsonElement, bool> isCompared)
        {
            string oracle = Path.Combine(TestUtil.GetTestFileDirectory(), "..", "..", "..", "doc", "devdocs", "PaletteStack", "oracles", "ocad-blend-modes");
            Map map = new Map(new Skia_TextMetrics(), null);
            InputOutput.ReadFile(Path.Combine(oracle, "blend-modes-ocad12.ocd"), map);
            RectangleF bounds;
            using (map.Read())
                bounds = map.Bounds;
            string name = Path.GetFileNameWithoutExtension(ocadExport) + "-" + options.renderingMode;
            string fileName = Path.Combine(folder, name + ".pdf");
            PdfEncodingTests.DrawMap(map, fileName, bounds, options);
            PdfSeparations separations = new PdfSeparations(fileName, folder, bounds);

            string copyOfOcadExport = Path.Combine(folder, name + "-ocad.pdf");
            File.Copy(Path.Combine(oracle, ocadExport), copyOfOcadExport);
            PdfSeparations separationsOfOcad = new PdfSeparations(copyOfOcadExport, folder, null, new RectangleF(-5, -143, 134, 148));
            CollectionAssert.IsSubsetOf(colorants, separationsOfOcad.Colorants);
            CollectionAssert.IsSubsetOf(colorants, separations.Colorants);

            int regions = 0;
            using (JsonDocument sample = JsonDocument.Parse(File.ReadAllText(Path.Combine(oracle, "blend-modes-cells.json")))) {
                foreach (JsonElement cell in sample.RootElement.GetProperty("cells").EnumerateArray()) {
                    foreach (JsonElement region in cell.GetProperty("regions").EnumerateArray().Where(isCompared)) {
                        JsonElement point = region.GetProperty("point");
                        PointF location = new PointF(point[0].GetSingle(), point[1].GetSingle());
                        foreach (string colorant in colorants)
                            Assert.AreEqual(separationsOfOcad.GetShare(colorant, location), separations.GetShare(colorant, location), ShareTolerance,
                                            colorant + " of " + region.GetProperty("name") + " in " + cell.GetProperty("id"));
                        ++regions;
                    }
                }
            }
            return regions;
        }

        // The separations of the PDF of a map of squares, drawn by colorants with the blend modes of its palette colors.
        // map: the map.
        // name: the name of the file.
        // technique: the coloring technique.
        private PdfSeparations Separate(Map map, string name, ColoringTechnique technique)
        {
            string fileName = Path.Combine(folder, name + ".pdf");
            PdfEncodingTests.DrawMap(map, fileName, area, CreateOptions(technique));
            return new PdfSeparations(fileName, folder, area);
        }

        // The render options of a drawing by colorants with the blend modes of the palette colors.
        // technique: the coloring technique.
        private static RenderOptions CreateOptions(ColoringTechnique technique)
        {
            return new RenderOptions { renderingMode = RenderingMode.Colorants, coloringTechnique = technique, overprintMode = OverprintMode.ByPaletteColor, usePatternBitmaps = true };
        }

        // Check the share of a colorant at a point.
        private static void AssertShare(PdfSeparations separations, Colorant colorant, float x, float y, float expected, string message)
        {
            Assert.AreEqual(expected, separations.GetShare(colorant.Name, new PointF(x, y)), ShareTolerance, message);
        }
    }
}
