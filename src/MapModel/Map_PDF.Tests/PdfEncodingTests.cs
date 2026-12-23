using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using NUnit.Framework;
using PdfSharp.Pdf;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using TestingUtils;
using static RenderingTestCases.ColorSquaresMap;

namespace Map_PDF.Tests
{
    // What the PDF encoding writes for the palette colors of a map: their transparency groups, the shapes and the patterns
    // in them, and their references to the embedded document of the maps.
    [TestFixture]
    public class PdfEncodingTests
    {
        private string folder;

        [OneTimeSetUp]
        public void MakeFolder()
        {
            folder = Directory.CreateTempSubdirectory("npp-pdf-encoding-").FullName;
        }

        [OneTimeTearDown]
        public void DeleteFolder()
        {
            Directory.Delete(folder, true);
        }

        [TestCase(OverprintMode.None, "Normal 1, Normal 1, Normal 0.5, Normal 0.5")]
        [TestCase(OverprintMode.ByPaletteColor, "Normal 1, Darken 1, Multiply 0.5, Normal 0.5")]
        [TestCase(OverprintMode.Darken, "Normal 1, Normal 1, Normal 0.5, Darken 0.5")]
        [TestCase(OverprintMode.Multiply, "Normal 1, Normal 1, Normal 0.5, Multiply 0.5")]
        public void EachPaletteColorIsOneGroupInTheOrderOfTheStackWithItsBlendModeAndOpacity(OverprintMode overprintMode, string expectedGroups)
        {
            Map map = CreateMap();
            using (map.Write()) {
                AddArea(map, AddProcessColor(map, "Yellow", 0, 0, 1, 0), 0, 0);
                AddArea(map, AddProcessColor(map, "Cyan Darken", 1, 0, 0, 0, ColorBlendMode.Darken), 2, 0);
                AddArea(map, AddProcessColor(map, "Magenta Multiply 50 %", 0, 1, 0, 0, ColorBlendMode.Multiply, 0.5F), 4, 0);
                SymColor overprinted = new SymColor("Black 50 % with the overprint flag", 4, 0, 0, 0, 1, true) { Opacity = 0.5F };
                AreaSymDef symdef = AddArea(map, map.AddColor(overprinted), 6, 0);
                map.AddSymbol(new AreaSymbol(symdef, new SymPathWithHoles(CreateSquarePath(8, 0, 4), null), 0, new PointF()));
            }

            IReadOnlyList<PaintedGroup> groups = DrawMap(map, "groups-" + overprintMode, new RenderOptions { overprintMode = overprintMode }).Pages.Single();
            Assert.AreEqual(expectedGroups, string.Join(", ", groups));
            CollectionAssert.AreEqual(groups.Select(group => group.FillOpacity), groups.Select(group => group.StrokeOpacity));
            CollectionAssert.AreEqual(new[] { "0", "1", "2", "3" }, groups.Select(group => group.References['c']));
            CollectionAssert.AreEqual(new[] { "0 0 1 0", "1 0 0 0", "0 1 0 0", "0 0 0 1" }, groups.Select(group => string.Join(" ", group.Operators.Single(pdfOperator => pdfOperator.Name == "k").Operands)));
            Assert.AreEqual(2, groups[3].DrawnObjects.Count, "the two squares of one palette color are in its group");
        }

        // The overprint flag of a palette color of an OCAD file keeps the process colorants of which it has no share, in the
        // overprint mode that takes the behavior of the palette colors from the map.
        [TestCase(OverprintMode.None, false)]
        [TestCase(OverprintMode.ByPaletteColor, true)]
        public void OverprintFlagOverprintsInTheModeByPaletteColor(OverprintMode overprintMode, bool overprints)
        {
            Map map = CreateMap();
            using (map.Write())
                AddArea(map, map.AddColor(new SymColor("Purple", 1, 0, 1, 0, 0, true)), 0, 0);

            PaintedGroup group = DrawMap(map, "overprint-" + overprintMode, new RenderOptions { overprintMode = overprintMode }).Pages.Single().Single();
            Assert.AreEqual(overprints, group.Overprints);
            Assert.AreEqual(!overprints, group.IsIsolated, "a group that overprints sees its backdrop");
            Assert.AreEqual(overprints ? null : "/DeviceCMYK", group.ColorSpace);
        }

        [Test]
        public void SharedShapesOfAGlyphAreOneFormXObject()
        {
            Map map = CreateMap();
            using (map.Write()) {
                Glyph glyph = new Glyph();
                SymColor black = AddProcessColor(map, "Black", 0, 0, 0, 1);
                glyph.AddFilledCircle(black, new PointF(0, 0), 1);
                glyph.AddCircle(black, new PointF(0, 0), 0.2F, 2);
                glyph.ConstructionComplete();
                PointSymDef symdef = new PointSymDef("Point", "101", glyph, false);
                map.AddSymdef(symdef);
                foreach (float x in new float[] { 3, 8, 13 })
                    map.AddSymbol(new PointSymbol(symdef, new PointF(x, 3), 0, null));
            }

            PaintedGroup group = DrawMap(map, "glyph", new RenderOptions()).Pages.Single().Single();
            string[] painted = group.Operators.Where(pdfOperator => pdfOperator.Name == "Do").Select(pdfOperator => pdfOperator.Operands[0]).ToArray();
            Assert.AreEqual(3, painted.Length);
            string sharedShapes = painted.Distinct().Single();
            PdfDictionary form = (PdfDictionary)PdfPageStructure.FindResource(group.Form.Elements.GetDictionary("/Resources"), "/XObject", sharedShapes);
            List<string> operators = PdfPageStructure.ReadOperators(form).Select(pdfOperator => pdfOperator.Name).ToList();
            CollectionAssert.IsSubsetOf(new[] { "f", "S" }, operators, "the filled part and the stroked part");
            CollectionAssert.IsEmpty(operators.Intersect(new[] { "k", "K", "rg", "RG", "cs", "scn" }), "the shared shapes take the color of the group");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void HatchingOfAnAreaClusterIsWrittenOnce(bool usePatternBrushes)
        {
            Map map = CreateMap();
            using (map.Write()) {
                AreaSymDef symdef = new AreaSymDef("Hatched", "301", null, null);
                symdef.AddHatching(new AreaSymDef.HatchInfo { hatchColor = AddProcessColor(map, "Cyan", 1, 0, 0, 0), hatchWidth = 0.2F, hatchSpacing = 0.5F, hatchAngle = 30 });
                map.AddSymdef(symdef);
                foreach (float left in new float[] { 0, 3 })
                    map.AddSymbol(new AreaSymbol(symdef, new SymPathWithHoles(CreateSquarePath(left, 0, 4), null), 0, new PointF()));
            }

            PaintedGroup group = DrawMap(map, "hatching-" + usePatternBrushes, new RenderOptions { usePatternBitmaps = usePatternBrushes }).Pages.Single().Single();
            Dictionary<char, string> drawnObject = group.DrawnObjects.Single();
            Assert.AreEqual("hatching.0", drawnObject['g']);
            Assert.AreEqual(2, drawnObject['k'].Split(' ').Length, "the pattern refers to both areas");
            Assert.AreEqual(usePatternBrushes ? 1 : 0, group.Operators.Count(pdfOperator => pdfOperator.Name == "scn"), "a fill with a tiling pattern");
            Assert.AreEqual(usePatternBrushes ? 0 : 1, group.Operators.Count(pdfOperator => pdfOperator.Name == "W"), "the lines within the clip of the union");
        }

        // The cell of an area pattern draws each of its elements once and whole, also those that go beyond the cell. The rows are
        // offset, so the elements of each other row are at the edge of the cell. Squares that overlap each other are one in each
        // cell of the pattern tile, which has two rows.
        [TestCase(0.5F, 5, 6)]
        [TestCase(1.2F, 1, 2)]
        public void CellOfAnAreaPatternDrawsEachElementOnce(float squareSize, int columns, int rows)
        {
            Map map = CreateMap();
            using (map.Write()) {
                Glyph square = new Glyph();
                square.AddArea(AddProcessColor(map, "Cyan", 1, 0, 0, 0), new SymPathWithHoles(CreateSquarePath(0, 0, squareSize), null));
                square.ConstructionComplete();
                AreaSymDef symdef = new AreaSymDef("Squares", "302", null, null);
                symdef.AddPattern(new AreaSymDef.PatternInfo { patternGlyph = square, patternWidth = 1, patternHeight = 1, offsetRows = true });
                map.AddSymdef(symdef);
                map.AddSymbol(new AreaSymbol(symdef, new SymPathWithHoles(CreateSquarePath(0, 0, 4), null), 0, new PointF()));
            }

            PaintedGroup group = DrawMap(map, "squares-" + columns, new RenderOptions { usePatternBitmaps = true }).Pages.Single().Single();
            string name = group.Operators.Single(pdfOperator => pdfOperator.Name == "scn").Operands.Last();
            PdfDictionary pattern = (PdfDictionary)PdfPageStructure.FindResource(group.Form.Elements.GetDictionary("/Resources"), "/Pattern", name);
            Assert.AreEqual((columns, rows), (pattern.Elements.GetReal("/XStep"), pattern.Elements.GetReal("/YStep")));

            List<PointF> corners = PdfPageStructure.ReadOperators(pattern).Where(pdfOperator => pdfOperator.Name == "m")
                .Select(pdfOperator => new PointF(float.Parse(pdfOperator.Operands[0], CultureInfo.InvariantCulture), float.Parse(pdfOperator.Operands[1], CultureInfo.InvariantCulture))).ToList();
            IEnumerable<(int, int)> expected = Enumerable.Range(0, columns).SelectMany(column => Enumerable.Range(0, rows).Select(row => (2 * column + row % 2, row)));
            CollectionAssert.AreEquivalent(expected, corners.Select(corner => ((int)Math.Round(2 * corner.X + 2 * columns) % (2 * columns), (int)Math.Round(corner.Y + rows) % rows)));

            PdfRectangle boundingBox = pattern.Elements.GetRectangle("/BBox");
            Assert.IsTrue(corners.All(corner => corner.X >= boundingBox.X1 && corner.X + squareSize <= boundingBox.X2 && corner.Y >= boundingBox.Y1 && corner.Y + squareSize <= boundingBox.Y2));
        }

        // The bounding box of a group holds a letter that goes beyond the bounding box of its symbol.
        [Test]
        public void GroupHoldsALetterBeyondTheBoundsOfItsSymbol()
        {
            Assert.AreEqual(ReadBoundingBox(0), ReadBoundingBox(2));

            // The bounding box of the group of a letter, in a text symbol of a width.
            PdfRectangle ReadBoundingBox(float symbolWidth)
            {
                Map map = CreateMap();
                using (map.Write())
                    AddLetter(map, AddProcessColor(map, "Black", 0, 0, 0, 1), 0, 10, symbolWidth);
                return DrawMap(map, "letter-" + symbolWidth, new RenderOptions()).Pages.Single().Single().Form.Elements.GetRectangle("/BBox");
            }
        }

        // Each reference of the drawn objects of a map has its record in the embedded document, and the records agree with each
        // other. The map has points, lines, dashes, hatchings, area patterns and texts.
        [Test]
        public void EachReferenceHasItsRecordInTheEmbeddedDocument()
        {
            string mapFile = TestUtil.GetTestFile("pdfrender\\marymoor.ocd");
            Map map = new Map(new Skia_TextMetrics(), new Skia_FileLoader(Path.GetDirectoryName(mapFile)));
            InputOutput.ReadFile(mapFile, map);
            PdfPageStructure structure = DrawMap(map, "marymoor", new RenderOptions { usePatternBitmaps = true, minResolution = 0.05F, renderTemplates = RenderTemplateOption.MapAndTemplates });

            int references = CheckReferences(structure, structure.ReadMapDocument());
            Assert.Greater(references, 1000);
            Assert.IsTrue(structure.Pages.Single().SelectMany(group => group.DrawnObjects).Any(drawnObject => drawnObject.ContainsKey('g')), "a pattern refers to its coverage prototype");
        }

        [Test]
        public void WithoutTheContentOfTheMapsTheDocumentHasWhatIsDrawn()
        {
            Map map = CreateMap();
            using (map.Write()) {
                AddArea(map, AddProcessColor(map, "Yellow", 0, 0, 1, 0), 0, 0);
                AddProcessColor(map, "Unused", 1, 0, 0, 0);
            }

            XElement recordOfMap = DrawMap(map, "tables", new RenderOptions(), writeMapContent: false).ReadMapDocument().Root.Elements().Single();
            Assert.AreEqual("map", (string)recordOfMap.Attribute("label"));
            Assert.AreEqual("Yellow", (string)recordOfMap.Elements(PdfPageStructure.Npp + "color").Single().Attribute("name"));
            Assert.AreEqual("0", (string)recordOfMap.Elements(PdfPageStructure.Npp + "symdef").Single().Attribute("colors"));
            Assert.IsEmpty(recordOfMap.Elements(PdfPageStructure.Npp + "symbol"));
        }

        [Test]
        public void DrawingWithoutAMapHasNoReferences()
        {
            Map map = CreateMap();
            using (map.Write())
                AddArea(map, AddProcessColor(map, "Yellow", 0, 0, 1, 0), 0, 0);

            string fileName = Path.Combine(folder, "no-map.pdf");
            IPdfDocumentWriter writer = new PdfWriter().CreateDocument(fileName, "no map", true);
            IGraphicsTarget target = writer.BeginPage(new SizeF(2, 2));
            using (map.Read())
                map.Draw(target, new RectangleF(0, 0, 20, 10), new RenderOptions(), null);
            writer.EndPage(target);
            writer.Save();

            PdfPageStructure structure = new PdfPageStructure(fileName);
            Assert.IsNull(structure.ReadMapDocument());
            Assert.IsEmpty(structure.Pages.Single().Single().References);
        }

        // Check that the target of each reference of a PDF file is in its embedded document: the map, the palette color, the
        // symbol definition with the coverage prototype, and each symbol, which is of the symbol definition. Returns the number of
        // the drawn objects.
        // structure: the pages of the file.
        // document: the embedded document, with the content of the maps.
        internal static int CheckReferences(PdfPageStructure structure, XDocument document)
        {
            XNamespace npp = PdfPageStructure.Npp;
            var recordsOfMaps = document.Root.Elements(npp + "map").ToDictionary(map => (string)map.Attribute("n"), map => (
                Colors: map.Elements(npp + "color").Select(color => (string)color.Attribute("position")).ToHashSet(),
                Symdefs: map.Elements(npp + "symdef").ToDictionary(symdef => (string)symdef.Attribute("n")),
                SymdefsOfSymbols: map.Elements(npp + "symbol").ToDictionary(symbol => (string)symbol.Attribute("key"), symbol => (string)symbol.Attribute("symdef"))));

            int drawnObjects = 0;
            foreach (PaintedGroup group in structure.Pages.SelectMany(groups => groups)) {
                Assert.IsTrue(recordsOfMaps[group.References['m']].Colors.Contains(group.References['c']), "the palette color " + group.References['c']);
                Assert.IsNotEmpty(group.DrawnObjects);
                foreach (Dictionary<char, string> references in group.DrawnObjects) {
                    var recordsOfMap = recordsOfMaps[references['m']];
                    XElement symdef = recordsOfMap.Symdefs[references['s']];
                    foreach (string symbolKey in references['k'].Split(' '))
                        Assert.AreEqual(references['s'], recordsOfMap.SymdefsOfSymbols[symbolKey], "the symbol definition of the symbol " + symbolKey);
                    if (references.ContainsKey('g')) {
                        string[] place = references['g'].Split('.');
                        foreach (string index in place.Take(place.Length - 2)) {
                            XElement component = symdef.Elements(npp + "component").ElementAt(int.Parse(index));
                            string number = (string)component.Attribute("symdef");
                            symdef = (number != null) ? recordsOfMap.Symdefs[number] : component.Elements().Single();
                        }
                        string prototype = (place[place.Length - 2] == "hatching") ? "hatch-info" : "pattern-info";
                        Assert.Greater(symdef.Elements(npp + prototype).Count(), int.Parse(place[place.Length - 1]), "the coverage prototype " + references['g']);
                    }
                    ++drawnObjects;
                }
            }
            return drawnObjects;
        }

        // Draw a map on the page of a CMYK PDF, and read its structure.
        // map: the map.
        // name: the name of the file.
        // options: the render options.
        // writeMapContent: whether the file carries the content of the map.
        private PdfPageStructure DrawMap(Map map, string name, RenderOptions options, bool writeMapContent = true)
        {
            RectangleF area;
            using (map.Read())
                area = map.Bounds;
            string fileName = Path.Combine(folder, name + ".pdf");
            DrawMap(map, fileName, area, options, writeMapContent);
            return new PdfPageStructure(fileName);
        }

        // Draw an area of a map on the page of a CMYK PDF, at the scale of the map.
        // map: the map.
        // fileName: the file.
        // area: the area, which the page shows.
        // options: the render options.
        // writeMapContent: whether the file carries the content of the map.
        // beginPage: begins the page, or null for an empty page of the size of the area.
        internal static void DrawMap(Map map, string fileName, RectangleF area, RenderOptions options, bool writeMapContent = true, Func<IPdfDocumentWriter, IGraphicsTarget> beginPage = null)
        {
            const float unitsPerMillimetre = 100 / 25.4F;
            IPdfDocumentWriter writer = new PdfWriter().CreateDocument(fileName, Path.GetFileNameWithoutExtension(fileName), true);
            writer.WriteMapContent = writeMapContent;
            IVectorFileTarget target = (IVectorFileTarget)(beginPage != null ? beginPage(writer) : writer.BeginPage(new SizeF(area.Width / 25.4F, area.Height / 25.4F)));
            using (Matrix transform = new Matrix()) {
                transform.Scale(unitsPerMillimetre, -unitsPerMillimetre);
                transform.Translate(-area.Left, -area.Bottom);
                target.PushTransform(transform);
                target.BeginMap(map, "map");
                using (map.Read())
                    map.Draw(target, area, options, null);
                target.EndMap();
                target.PopTransform();
            }
            writer.EndPage(target);
            writer.Save();
        }
    }
}
