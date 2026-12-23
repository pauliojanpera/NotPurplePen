using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using Map_SkiaStd;
using NUnit.Framework;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using TestingUtils;

namespace Map_Svg.Tests
{
    // Writes maps into SVG documents with their content (MapContentWriter, ticket 035), and checks that the metadata of a
    // document carries, in the record of each map, the records that the writer gives for the map, so that the SVG and
    // the PDF can carry the same content; that the record of a template that the document draws refers to the record of
    // the map of the template; and that a document without the content holds only the tables of what it draws.
    [TestFixture]
    public class MapContentTests
    {
        private static readonly XNamespace Npp = "https://pauliojanpera.github.io/NotPurplePen/svg";

        // The resolution of the drawings, in millimetres of map: the step the target writes coordinates in.
        private const float Resolution = 0.001F;

        // Draw a map into an SVG document, which carries the content of the maps it draws or leaves it out.
        // name: the name the document is saved under in the loop's results.
        // map: the map.
        // writeMapContent: whether the document carries the content of the maps.
        // Returns the text of the document.
        private static string WriteMap(string name, Map map, bool writeMapContent)
        {
            RectangleF area;
            using (map.Read())
                area = map.Bounds;
            area.Inflate(1, 1);
            using (Svg_GraphicsTarget target = new Svg_GraphicsTarget(DisplayColorConverter.Instance, TestCmykProfile.Data, SvgBitmapOptions.Default,
                                                                      new Skia_TextMetrics(), new SkiaFontSubsetProvider()))
            using (Matrix mapToPage = new Matrix()) {
                target.WriteMapContent = writeMapContent;
                RenderOptions options = new RenderOptions();
                options.usePatternBitmaps = true;
                options.minResolution = Resolution;
                options.renderTemplates = RenderTemplateOption.MapAndTemplates;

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
                LoopResults.SaveSvg("content-" + name, document);
                return document;
            }
        }

        // Load a map of the Skia rendering tests.
        // fileName: the name of its file in skia_render.
        private static Map LoadMap(string fileName)
        {
            return ComparisonCase.LoadMap(TestUtil.GetTestFile(Path.Combine("skia_render", fileName)));
        }

        // The text of the record of a map with its content, as the writer gives it and the document writes it.
        // number: the number of the record.
        // label: the label of the map.
        // views: the views of the pages that show the map.
        // map: the map.
        // recordNumberOfTemplateMap: the number of the record of the map of each template that the document draws.
        private static string ExpectedRecord(int number, string label, string views, Map map, int recordNumberOfTemplateMap)
        {
            StringBuilder text = new StringBuilder();
            text.Append("<npp:map n=\"").Append(number).Append("\" label=\"").Append(label).Append("\" views=\"").Append(views).Append('"');
            MapContentWriter.WriteAttributes(text, map);
            text.Append(">\n");
            MapContentWriter.WriteRecords(text, map, key => recordNumberOfTemplateMap);
            text.Append("</npp:map>\n");
            return text.ToString();
        }

        // The number of the records of maps in the text of a document.
        // document: the text of the document.
        private static int CountOfMapRecords(string document)
        {
            int count = 0;
            for (int index = document.IndexOf("<npp:map ", StringComparison.Ordinal); index >= 0; index = document.IndexOf("<npp:map ", index + 1, StringComparison.Ordinal))
                ++count;
            return count;
        }

        // The record of a map in the text of a document: from the start of its start tag to the end of its end tag, or to
        // the end of its start tag when it is empty.
        // document: the text of the document.
        // number: the number of the record.
        private static string RecordInDocument(string document, int number)
        {
            string start = "<npp:map n=\"" + number + "\" ";
            int begin = document.IndexOf(start, StringComparison.Ordinal);
            Assert.GreaterOrEqual(begin, 0, "the document holds the record of map " + number);
            int endOfStartTag = document.IndexOf('>', begin);
            if (document[endOfStartTag - 1] == '/')
                return document.Substring(begin, endOfStartTag + 2 - begin);
            const string endTag = "</npp:map>\n";
            int end = document.IndexOf(endTag, begin, StringComparison.Ordinal);
            return document.Substring(begin, end + endTag.Length - begin);
        }

        [TestCase("layout_objects11.ocd")]
        [TestCase("mainglyph9.ocd")]
        [TestCase("graphicobjects9.ocd")]
        [TestCase("Hakola malli.omap")]
        public void TheRecordOfAMapCarriesTheRecordsThatTheWriterGivesForItsContent(string fileName)
        {
            using (Map map = LoadMap(fileName)) {
                string document = WriteMap(Path.GetFileNameWithoutExtension(fileName), map, true);
                Assert.AreEqual(1, CountOfMapRecords(document), "the document draws no template");
                Assert.AreEqual(ExpectedRecord(1, "map", "page", map, 0), RecordInDocument(document, 1));
            }
        }

        [Test]
        public void TheRecordOfADrawnTemplateRefersToTheRecordOfTheMapOfTheTemplate()
        {
            string templatePath = TestUtil.GetTestFile(Path.Combine("skia_render", "mainglyph9.ocd"));
            using (Map map = LoadMap("graphicobjects9.ocd"))
            using (Map templateMap = LoadMap("mainglyph9.ocd")) {
                // The template lies on the map: its center on the center of the map, at the scale of the map.
                using (map.Write()) {
                    RectangleF bounds = map.Bounds;
                    PointF center = new PointF(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
                    map.Templates = new List<TemplateInfo> { new TemplateInfo(templatePath, center, 254, 0, true) };
                }

                string document = WriteMap("template", map, true);
                Assert.AreEqual(2, CountOfMapRecords(document), "the map and the map of its template");
                StringAssert.Contains("<npp:template file-name=\"mainglyph9.ocd\" ", document, "the record of the template names its file without its folder");
                StringAssert.IsMatch("<npp:template [^>]* map=\"2\"/>\n", RecordInDocument(document, 1), "the record of the template refers to the record of its map");
                Assert.AreEqual(ExpectedRecord(1, "map", "page", map, 2), RecordInDocument(document, 1));

                // The record of the map of the template carries the content of the template's map, which is the content of
                // the same file loaded alone, as the template's map draws all its objects in the page.
                Assert.AreEqual(ExpectedRecord(2, "mainglyph9.ocd", "page", templateMap, 0), RecordInDocument(document, 2));
            }
        }

        [Test]
        public void WithoutTheContentTheRecordOfAMapHoldsTheTablesOfWhatTheDocumentDraws()
        {
            using (Map map = LoadMap("graphicobjects9.ocd")) {
                string document = WriteMap("graphicobjects9-without-content", map, false);
                XElement record = XDocument.Parse(document).Descendants(Npp + "map").Single();
                CollectionAssert.AreEqual(new string[] { "n", "label", "views" }, record.Attributes().Select(attribute => attribute.Name.LocalName).ToArray(),
                                          "the record of the map has no attributes of the content");
                CollectionAssert.IsSubsetOf(record.Elements().Select(element => element.Name.LocalName).Distinct().ToArray(), new string[] { "color", "symdef" },
                                            "the record holds only the tables of the palette colors and the symbol definitions drawn");
                Assert.IsTrue(record.Elements(Npp + "symdef").All(symdef => symdef.Attribute("kind") == null), "a symbol definition is identified, not described");

                // The symbol definitions keep the numbers of their places in the list of the map.
                using (map.Read()) {
                    List<SymDef> symdefs = map.AllSymdefs.ToList();
                    foreach (XElement symdef in record.Elements(Npp + "symdef")) {
                        int number = int.Parse((string)symdef.Attribute("n"), System.Globalization.CultureInfo.InvariantCulture);
                        Assert.AreEqual(symdefs[number - 1].Name, (string)symdef.Attribute("name"), "the name of symbol definition " + number);
                    }
                }
            }
        }
    }
}
