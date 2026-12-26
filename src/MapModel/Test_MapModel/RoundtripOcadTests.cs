/* Copyright (c) 2006-2008, Peter Golde
 * All rights reserved.
 * 
 * Redistribution and use in source and binary forms, with or without 
 * modification, are permitted provided that the following conditions are 
 * met:
 * 
 * 1. Redistributions of source code must retain the above copyright
 * notice, this list of conditions and the following disclaimer.
 * 
 * 2. Redistributions in binary form must reproduce the above copyright
 * notice, this list of conditions and the following disclaimer in the
 * documentation and/or other materials provided with the distribution.
 * 
 * 3. Neither the name of Peter Golde, nor "Purple Pen", nor the names
 * of its contributors may be used to endorse or promote products
 * derived from this software without specific prior written permission.
 * 
 * THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND
 * CONTRIBUTORS "AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES,
 * INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF
 * MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
 * DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT OWNER OR
 * CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
 * SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING,
 * BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR
 * SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS
 * INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY,
 * WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING
 * NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE
 * USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY
 * OF SUCH DAMAGE.
 */

#if TEST
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Drawing;
using System.IO;
using NUnit.Framework;
using PurplePen.Graphics2D;
using TestingUtils;

namespace PurplePen.MapModel.Tests
{
    [TestFixture]
    public class RoundtripOcadTests 
    {
        [SetUp]
        public void Init()
        {
        }

        // Try to round trip an ocad file, and dump the original and the round
        // trip version. Returns true if the dumps compare equal.
        static bool RoundTripOcadFile(string mapOrigFileName)
        {
            string directory = Path.GetDirectoryName(mapOrigFileName);
            string basename = Path.GetFileNameWithoutExtension(mapOrigFileName);
            string mapNewFileName = Path.Combine(directory, basename + "_new_temp.ocd");
            string dumpOrigFileName = Path.Combine(directory, basename + "_dump_temp.txt");
            string dumpNewFileName = Path.Combine(directory, basename + "_new_dump_temp.txt");
            MapFileFormat format;

            // Create and open the map file.
            Map map = new Map(new Skia_TextMetrics(), new Skia_FileLoader(directory));
            format = InputOutput.ReadFile(mapOrigFileName, map);

            // Save the file again.
            InputOutput.WriteFile(mapNewFileName, map, format);

            // Dump the original file.
            using (TextWriter writer = new StreamWriter(dumpOrigFileName, false, System.Text.Encoding.UTF8)) {
                DebugCode.OcadDump dump = new DebugCode.OcadDump();
                dump.DumpFile(mapOrigFileName, writer);
            }

            // Dump the new file.
            using (TextWriter writer = new StreamWriter(dumpNewFileName, false, System.Text.Encoding.UTF8)) {
                DebugCode.OcadDump dump = new DebugCode.OcadDump();
                dump.DumpFile(mapNewFileName, writer);
            }

            return TestUtil.CompareTextFiles(dumpOrigFileName, dumpNewFileName);
        }

        void CheckTest(string filename)
        {
            string fullname = TestUtil.GetTestFile("io\\" + filename);
            bool ok = RoundTripOcadFile(fullname);
            Assert.IsTrue(ok, string.Format("Roundtrip test {0} did not compare correctly.", filename));
        }

        [Test]
        public void IconTest()
        {
            CheckTest("icontest.ocd");
        }

        [Test]
        public void Areas()
        {
            CheckTest("isomarea.ocd");
            CheckTest("holes.ocd");
        }

        [Test]
        public void Points()
        {
            CheckTest("isompoints.ocd");
        }

        // Dump an OCAD file, with a line feed at the end of each line.
        static string DumpOcadFile(string filename)
        {
            using (StringWriter writer = new StringWriter() { NewLine = "\n" }) {
                new DebugCode.OcadDump().DumpFile(filename, writer);
                return writer.ToString();
            }
        }

        // Write a map as an OCAD file of a version, and dump the file.
        static string WriteAndDump(Map map, string basename, int version)
        {
            string filename = TestUtil.GetTestFile("io\\" + basename + "_new_temp.ocd");
            InputOutput.WriteFile(filename, map, new MapFileFormat(MapFileFormatKind.OCAD, version));
            return DumpOcadFile(filename);
        }

        // Dump an OCAD file, and the file that its map is written as in the same version.
        static void DumpOriginalAndNew(string testFile, out string originalDump, out string newDump)
        {
            string filename = TestUtil.GetTestFile(testFile);
            Map map = new Map(new Skia_TextMetrics(), new Skia_FileLoader(Path.GetDirectoryName(filename)));
            MapFileFormat format = InputOutput.ReadFile(filename, map);

            originalDump = DumpOcadFile(filename);
            newDump = WriteAndDump(map, Path.GetFileNameWithoutExtension(filename), format.version);
        }

        // Get the strings of a type from the dump of an OCAD file, each as its first field and the numbers of the fields with
        // the given codes, such as "Purple: c15 m90 y0 k25". A field that a string does not have is 0.
        static List<string> StringsInDump(string dump, OcadStringParam type, string codes)
        {
            return Regex.Matches(dump, "String of type " + (int)type + @"\n  ObjIndex=0\n  firstField=(.*)\n((  code=.*\n)*)")
                .Select(match => match.Groups[1].Value + ":" + string.Concat(codes.Select(code => {
                    Match field = Regex.Match(match.Groups[2].Value, "code=" + code + @", value=(\S+)");
                    return " " + code + (field.Success ? NormalizeNumber(field.Groups[1].Value) : "0");
                })))
                .ToList();
        }

        // Write a number of an OCAD file in one form. OCAD writes some numbers with one decimal, such as 30.0.
        static string NormalizeNumber(string number)
        {
            return double.Parse(number, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
        }

        // Get the percentages of the colors from the dump of an OCAD file.
        static List<string> ColorsInDump(string dump)
        {
            return StringsInDump(dump, OcadStringParam.Color, "cmyk");
        }

        // Get the fonts of the layout texts and their sizes in points from the dump of an OCAD file, such as "Verdana: s12".
        // An OCAD 11 file has them in strings of their own, and an OCAD 12 or later file in the strings of the objects.
        static List<string> LayoutFontsInDump(string dump)
        {
            return Regex.Matches(dump, @"  Object String=([^\t]*)\t(?:.*\t)?s([\d.]+)")
                .Select(match => match.Groups[1].Value + ": s" + NormalizeNumber(match.Groups[2].Value))
                .Concat(StringsInDump(dump, OcadStringParam.LayoutFontAttributes, "s"))
                .Distinct()
                .ToList();
        }

        // The percentages of the colors and the font sizes of the layout texts are written as the original file has them.
        [TestCase("skia_render\\wholestructure.ocd", "Yellow 100%/Green 50%: c40 m30 y90 k0")]
        [TestCase("skia_render\\LordHill.ocd", "Yellow 50%/Green 50%: c38 m13.5 y85 k0")]
        [TestCase("skia_render\\layout_objects12.ocd", "Yellow100%/Green 50%: c38 m27 y100 k0", "Verdana: s34", "Times New Roman: s27", "Verdana: s12")]
        [TestCase("skia_render\\layout_objects11.ocd", "Yellow100%/Green 50%: c38 m27 y100 k0", "Verdana: s34", "Times New Roman: s27", "Verdana: s12")]
        public void ColorPercentagesAndLayoutFontSizes(string testFile, string expectedColor, params string[] expectedLayoutFonts)
        {
            DumpOriginalAndNew(testFile, out string originalDump, out string newDump);

            CollectionAssert.AreEqual(ColorsInDump(originalDump), ColorsInDump(newDump));
            CollectionAssert.Contains(ColorsInDump(newDump), expectedColor);
            CollectionAssert.AreEqual(expectedLayoutFonts, LayoutFontsInDump(newDump));
            CollectionAssert.IsSubsetOf(expectedLayoutFonts, LayoutFontsInDump(originalDump));
        }

        // Get the numbers of the spot color separations from the dump of an OCAD file: the appearance and the halftone screen
        // of each spot color separation, and the shares of the colors in them, such as "Orange: p50".
        static List<string> SpotColorSeparationsInDump(string dump)
        {
            return StringsInDump(dump, OcadStringParam.SpotColor, "cmykfa")
                .Concat(Regex.Matches(dump, @"  code=s, value=(.*)\n  code=p, value=(\S+)")
                    .Select(match => match.Groups[1].Value + ": p" + NormalizeNumber(match.Groups[2].Value)))
                .ToList();
        }

        // The numbers of the spot color separations are written as the original file has them.
        [TestCase("ocadimport\\Hakola malli OCAD12.ocd", "Violetti: c30 m100 y0 k0 f0 a0", "PMS361_Vihrea: p30")]
        [TestCase("ocadimport\\ssl_issprom2019.ocd", "Process Musta: c0 m0 y0 k100 f1500 a45", "Process Musta: p30")]
        public void SpotColorSeparations(string testFile, string expectedSeparation, string expectedShare)
        {
            DumpOriginalAndNew(testFile, out string originalDump, out string newDump);

            CollectionAssert.AreEqual(SpotColorSeparationsInDump(originalDump), SpotColorSeparationsInDump(newDump));
            CollectionAssert.IsSubsetOf(new string[] { expectedSeparation, expectedShare }, SpotColorSeparationsInDump(newDump));
        }

        // Each half of a percent and each half of a point is written as that number.
        [TestCase(11)]
        [TestCase(12)]
        public void HalvesOfPercentsAndOfPoints(int version)
        {
            Map map = new Map(new Skia_TextMetrics(), null);
            List<string> expectedColors = new List<string>();
            List<string> expectedLayoutFonts = new List<string>();

            using (map.Write()) {
                for (int i = 0; i <= 200; ++i) {
                    float percentage = i / 2F;
                    map.AddColorBottom("Color", (short)i, percentage / 100F, percentage / 100F, percentage / 100F, percentage / 100F, false);
                    expectedColors.Add(string.Format(CultureInfo.InvariantCulture, "Color: c{0} m{0} y{0} k{0}", percentage));
                }
                for (int i = 2; i <= 200; ++i) {
                    float points = i / 2F;
                    map.AddSymbol(new ImageTextSymbol(map.GetLayoutSymDef(), new string[] { "Text" }, CmykColor.FromCmyk(0, 0, 0, 1), "Arial",
                                                      Geometry.MmFromPoints(points), new PointF(0, 0), 0, 0, true, i));
                    expectedLayoutFonts.Add(string.Format(CultureInfo.InvariantCulture, "Arial: s{0}", points));
                }
            }

            string dump = WriteAndDump(map, "halves" + version, version);
            CollectionAssert.AreEqual(expectedColors, ColorsInDump(dump));
            CollectionAssert.AreEquivalent(expectedLayoutFonts, LayoutFontsInDump(dump));
        }
    }

}

#endif //TEST
