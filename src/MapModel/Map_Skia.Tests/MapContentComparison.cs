using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using SkiaSharp;

namespace Map_Skia.Tests
{
    using PurplePen.MapModel;
    using NUnit.Framework;

    // Compares a map with the map that is read back from the records of its content (ticket 035): the text of the
    // records, the parts of the maps that do not draw, and the pixels of their drawings.
    public static class MapContentComparison
    {
        // The record of a map with the records of its content, as an XML element that declares the namespace of its
        // prefix, as the metadata of a vector file holds it.
        // map: the map.
        public static string ContentRecord(Map map)
        {
            StringBuilder text = new StringBuilder();
            text.Append('<').Append(MapContentWriter.Prefix).Append("map xmlns:npp=\"").Append(MapContentWriter.Namespace).Append('"');
            MapContentWriter.WriteAttributes(text, map);
            text.Append(">\n");
            MapContentWriter.WriteRecords(text, map, null);
            text.Append("</").Append(MapContentWriter.Prefix).Append("map>\n");
            return text.ToString();
        }

        // Check that the content written from the map that was read is the text of the content of the map, and name the
        // first line that differs.
        // expected: the text of the content of the map.
        // actual: the text of the content of the map that was read.
        public static void AssertSameText(string expected, string actual)
        {
            if (expected == actual)
                return;

            string[] expectedLines = expected.Split('\n');
            string[] actualLines = actual.Split('\n');
            int line = 0;
            while (line < expectedLines.Length && line < actualLines.Length && expectedLines[line] == actualLines[line])
                ++line;
            Assert.Fail("The content written from the map that was read differs from the content of the map at line {0}:\n" +
                        "expected: {1}\nactual:   {2}", line + 1,
                        line < expectedLines.Length ? expectedLines[line] : "(end)", line < actualLines.Length ? actualLines[line] : "(end)");
        }

        // Check that the parts of a map that do not draw are the same in the map that was read: the symbol keys, the names
        // and the ids of the symbol definitions and of the palette colors, the visibility of the symbol definitions, the
        // scales, the print area, the metric, the file information, the georeferencing, the counter of the symbol keys and
        // the templates. A record that the writer leaves out shows here, as the text of the records cannot show it.
        // map: the map.
        // readMap: the map that was read from the records of its content.
        public static void AssertSameNonDrawingParts(Map map, Map readMap)
        {
            using (map.Read())
            using (readMap.Read()) {
                Assert.AreEqual(map.MapScale, readMap.MapScale, "map scale");
                Assert.AreEqual(map.PrintScale, readMap.PrintScale, "print scale");
                Assert.AreEqual(map.PrintArea, readMap.PrintArea, "print area");
                Assert.AreEqual(map.UseEuclideanMetric, readMap.UseEuclideanMetric, "metric");
                Assert.AreEqual(map.HideTemplates, readMap.HideTemplates, "hidden templates");
                Assert.AreEqual(map.HideLayout, readMap.HideLayout, "hidden layout layer");
                Assert.AreEqual(string.IsNullOrEmpty(map.FileInformation) ? null : map.FileInformation,
                                string.IsNullOrEmpty(readMap.FileInformation) ? null : readMap.FileInformation, "file information");
                Assert.AreEqual(map.SymbolKeyCounter, readMap.SymbolKeyCounter, "counter of the symbol keys");
                Assert.IsTrue(map.RealWorldCoords.Equals(readMap.RealWorldCoords), "real-world coordinates");
                Assert.AreEqual(map.RealWorldCoords.Proj4String, readMap.RealWorldCoords.Proj4String, "Proj4 string");
                Assert.AreEqual(map.GpsReferenceInfo.GpsReferenceOn, readMap.GpsReferenceInfo.GpsReferenceOn, "GPS reference");
                Assert.AreEqual(map.GpsReferenceInfo.ReferencePoints.Count, readMap.GpsReferenceInfo.ReferencePoints.Count, "GPS reference points");

                Assert.AreEqual(map.AllColorants.Select(colorant => colorant.Name).ToArray(), readMap.AllColorants.Select(colorant => colorant.Name).ToArray(), "colorants");
                Assert.AreEqual(map.AllColors.Select(color => color.Name + "/" + color.OcadId).ToArray(),
                                readMap.AllColors.Select(color => color.Name + "/" + color.OcadId).ToArray(), "palette colors");
                Assert.AreEqual(map.AllColors.Select(DescribeInks).ToArray(), readMap.AllColors.Select(DescribeInks).ToArray(), "inks of the palette colors");
                Assert.AreEqual(map.AllSymdefs.Select(symdef => symdef.GetType().Name + "/" + symdef.SymbolId + "/" + symdef.Name + "/" + map.IsSymdefVisible(symdef)).ToArray(),
                                readMap.AllSymdefs.Select(symdef => symdef.GetType().Name + "/" + symdef.SymbolId + "/" + symdef.Name + "/" + readMap.IsSymdefVisible(symdef)).ToArray(),
                                "symbol definitions");
                Assert.AreEqual(SymbolKeys(map), SymbolKeys(readMap), "symbol keys");

                IList<TemplateInfo> templates = map.Templates ?? new List<TemplateInfo>();
                IList<TemplateInfo> readTemplates = readMap.Templates ?? new List<TemplateInfo>();
                Assert.AreEqual(templates.Count, readTemplates.Count, "templates");
                for (int index = 0; index < templates.Count; ++index) {
                    TemplateInfo template = templates[index], readTemplate = readTemplates[index];
                    Assert.AreEqual(Util.FileNameWithoutFolder(template.absoluteFileName), readTemplate.absoluteFileName, "file of a template");
                    Assert.AreEqual(template.centerPoint, readTemplate.centerPoint, "center of a template");
                    Assert.AreEqual(new float[] { template.dpi, template.angle, template.scaleX, template.scaleY, template.shearAngle },
                                    new float[] { readTemplate.dpi, readTemplate.angle, readTemplate.scaleX, readTemplate.scaleY, readTemplate.shearAngle },
                                    "placement of a template");
                    Assert.AreEqual(template.visible, readTemplate.visible, "visibility of a template");
                    Assert.AreEqual(template.drawAboveMap, readTemplate.drawAboveMap, "template above the map");
                }
            }
        }

        // The inks of a palette color, as text: the coloring technique, the name and the components of each ink, the sources
        // of the derived inks, and the spot colorant that the palette color is as such.
        // color: the palette color.
        private static string DescribeInks(SymColor color)
        {
            IEnumerable<string> inks = color.Inks.Select(ink => ink.ColoringTechnique + " " + ink.Name + ": " + string.Join(", ",
                ink.Components.Select(component => component.Colorant.Name + " " + component.Factor.ToString(CultureInfo.InvariantCulture))));
            IEnumerable<string> sources = Ink.ColoringTechniques.Where(coloringTechnique => color.GetInkSource(coloringTechnique) != null)
                .Select(coloringTechnique => coloringTechnique + " from " + color.GetInkSource(coloringTechnique));
            return string.Join("; ", inks.Concat(sources)) + ((color.SpotColorant != null) ? "; the spot colorant " + color.SpotColorant.Name : "");
        }

        // The symbol keys of the symbols of a map and of the holes of its areas, in the order of the symbols.
        // map: the map.
        private static string[] SymbolKeys(Map map)
        {
            List<string> keys = new List<string>();
            foreach (Symbol symbol in map.AllSymbols) {
                keys.Add(symbol.Key == null ? null : symbol.Key.Text);
                AreaLikeSymbol area = symbol as AreaLikeSymbol;
                if (area != null) {
                    for (int index = 0; index < area.HoleCount; ++index) {
                        Symbol hole = area.GetHole(index);
                        keys.Add(hole.Key == null ? null : hole.Key.Text);
                    }
                }
            }
            return keys.ToArray();
        }

        // Check that two drawings have the same pixels, and count the pixels that differ.
        // expected: the drawing of the map.
        // actual: the drawing of the map that was read.
        public static void AssertSamePixels(SKBitmap expected, SKBitmap actual)
        {
            Assert.AreEqual(expected.Width, actual.Width, "width of the drawing");
            Assert.AreEqual(expected.Height, actual.Height, "height of the drawing");

            int differing = 0;
            int firstX = -1, firstY = -1;
            for (int y = 0; y < expected.Height; ++y) {
                for (int x = 0; x < expected.Width; ++x) {
                    if (expected.GetPixel(x, y) != actual.GetPixel(x, y)) {
                        if (differing == 0) {
                            firstX = x;
                            firstY = y;
                        }
                        ++differing;
                    }
                }
            }
            if (differing > 0)
                Assert.Fail("The map that was read from the records of its content draws {0} pixels otherwise than the map; the first is at ({1}, {2}).",
                            differing, firstX, firstY);
        }
    }
}
