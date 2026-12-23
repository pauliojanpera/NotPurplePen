using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PdfSharp.Pdf;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using static RenderingTestCases.ColorSquaresMap;

namespace Map_PDF.Tests
{
    // The PDF files that are printed with the printing inks of the IOF (IofPrintingInks, InksOfPlates): the plates that Ghostscript
    // separates them into (PdfSeparations), and the CMYK values that show the inks on a device without them. The palette colors of the
    // maps have only CMYK values, which tell nothing of the IOF colors that the user has identified them as.
    [TestFixture]
    public class IofPrintingInkTests
    {
        private const string Yellow = "PANTONE 136 C", Green = "PANTONE 361 C", Grey = "PANTONE 428 C", Brown = "PANTONE 471 C", Blue = "PANTONE 299 C", Black = "Black", Purple = "PANTONE Purple C";

        // One step of a byte, in which a share that a plate rounds can differ.
        private const float ShareTolerance = 1.5F / 255;

        private static readonly RectangleF area = new RectangleF(0, 0, 60, 10);

        private string folder;

        [OneTimeSetUp]
        public void MakeFolder()
        {
            folder = Directory.CreateTempSubdirectory("npp-iof-printing-inks-").FullName;
        }

        [OneTimeTearDown]
        public void DeleteFolder()
        {
            Directory.Delete(folder, true);
        }

        // ISOM 2017, section 2.12.2: the full tones of black, brown, blue, green and purple are printed over the colors below them. The
        // others erase the colors below them, as a print house clears the plates under them, and so does an area in a full tone.
        [Test]
        public void PlatesBelowAPaletteColorStayOrAreErasedAsTheIofPrintsIt()
        {
            string[] names = { "Yellow 100%", "Green 100%", "Green 60%", "Olive green", "Black 100%", "Brown 100%", "Brown 50%", "Blue 100%", "Dark green", "White", "Purple 100%" };
            Map map = CreateMap();
            using (map.Write()) {
                Dictionary<string, SymColor> colors = names.ToDictionary(name => name, name => AddProcessColor(map, name, 0.1F, 0.2F, 0.3F, 0.4F));
                AddLineOverArea(0, "Brown 100%", "Green 100%");
                AddLineOverArea(5, "Brown 50%", "Green 100%");
                AddLineOverArea(10, "Black 100%", "Olive green");
                AddLineOverArea(15, "Blue 100%", "Yellow 100%");
                AddLineOverArea(20, "Purple 100%", "Dark green");
                AddLineOverArea(25, "White", "Dark green");
                AddLineOverArea(30, "Green 60%", "Yellow 100%");
                AddArea(map, colors["Yellow 100%"], 35, 0);
                AddArea(map, colors["Green 60%"], 35, 2);
                AddArea(map, colors["Olive green"], 40, 0);
                AddArea(map, colors["White"], 40, 2);

                // Adds an area at a place, with a line across it.
                void AddLineOverArea(float left, string line, string areaBelow)
                {
                    AddArea(map, colors[areaBelow], left, 0);
                    LineSymDef symdef = new LineSymDef(line, (map.AllSymdefs.Count + 1).ToString(), colors[line], 1, LineJoinMode.Miter, LineCapMode.Flat);
                    map.AddSymdef(symdef);
                    map.AddSymbol(new LineSymbol(symdef, new SymPath(new[] { new PointF(left, 2), new PointF(left + 5, 2) })));
                }
            }

            PdfSeparations separations = Separate(map, "overprint");
            Assert.AreEqual("PANTONE 361 C 1, PANTONE 471 C 1", DescribePlates(2, 2), "a contour over an area of green");
            Assert.AreEqual("PANTONE 361 C 1", DescribePlates(2, 0.8F), "beside the contour");
            Assert.AreEqual("PANTONE 471 C 0.5", DescribePlates(7, 2), "a tint of brown over green");
            Assert.AreEqual("PANTONE 136 C 1, PANTONE 361 C 0.5, Black 1", DescribePlates(12, 2), "black over olive green");
            Assert.AreEqual("PANTONE 136 C 1, PANTONE 299 C 1", DescribePlates(17, 2), "blue over yellow");
            Assert.AreEqual("PANTONE 361 C 1, Black 0.5, PANTONE Purple C 1", DescribePlates(22, 2), "purple over dark green");
            Assert.AreEqual("", DescribePlates(27, 2), "a white line over dark green");
            Assert.AreEqual("PANTONE 361 C 0.6", DescribePlates(32, 2), "a line of green 60 % over yellow");
            Assert.AreEqual("PANTONE 136 C 1", DescribePlates(37, 1), "yellow");
            Assert.AreEqual("PANTONE 361 C 0.6", DescribePlates(37, 3), "green 60 % over yellow");
            Assert.AreEqual("PANTONE 136 C 1, PANTONE 361 C 0.5", DescribePlates(42, 1), "olive green");
            Assert.AreEqual("", DescribePlates(42, 3), "white over olive green");

            // The shares of the plates that have ink at a point, in the printing order.
            string DescribePlates(float x, float y)
            {
                CollectionAssert.IsSubsetOf(separations.Colorants, new[] { "Cyan", "Magenta", "Yellow", Black, Yellow, Green, Brown, Blue, Purple });
                return string.Join(", ", new[] { Yellow, Green, Brown, Blue, Black, Purple, "Cyan", "Magenta", "Yellow" }.Select(name => (name, share: separations.GetShare(name, new PointF(x, y))))
                    .Where(plate => plate.share > ShareTolerance).Select(plate => FormattableString.Invariant($"{plate.name} {Math.Round(plate.share, 2):0.##}")));
            }
        }

        // An area in a full tone erases the colors below it, for example a building over a yellow area.
        [Test]
        public void AreaInAFullToneErasesThePlatesBelowIt()
        {
            Map map = CreateMap();
            using (map.Write()) {
                AddArea(map, AddProcessColor(map, "Yellow 100%", 0, 0.27F, 0.79F, 0), 0, 0);
                AddArea(map, AddProcessColor(map, "Black 100%", 0, 0, 0, 1), 2, 0);
                AddArea(map, AddProcessColor(map, "Grey 100%", 0, 0, 0, 0.23F), 10, 0);
            }

            PdfSeparations separations = Separate(map, "areas");
            Assert.AreEqual(1, separations.GetShare(Yellow, new PointF(1, 2)), ShareTolerance, "yellow alone");
            Assert.AreEqual(0, separations.GetShare(Yellow, new PointF(3, 2)), ShareTolerance, "yellow below the building");
            Assert.AreEqual(1, separations.GetShare(Black, new PointF(3, 2)), ShareTolerance, "the building");
            Assert.AreEqual(1, separations.GetShare(Grey, new PointF(12, 2)), ShareTolerance, "grey");
        }

        // The alternate color space of an ink is DeviceCMYK, in which it has the CMYK value that shows the shade of its IOF color on the paper,
        // as the end product in CMYK has it (ShadeTable.Pms): a tint of one ink too, and a mixture at its own shares.
        [Test]
        public void InkShowsTheCmykValueOfItsShadeWithoutThePlates()
        {
            IofColor[] iofColors = IofColor.StandardColors.Where(color => color.Parts.Count > 0).Append(IofColor.FromName("Grey 100%")).Append(IofColor.FromName("Yellow 50% + Green 20%")).ToArray();
            Map map = CreateMap();
            using (map.Write()) {
                foreach (IofColor color in iofColors)
                    AddArea(map, AddProcessColor(map, color.Name, 0.1F, 0.2F, 0.3F, 0.4F), 0, 0);
            }

            string fileName = Path.Combine(folder, "appearances.pdf");
            Draw(map, fileName);
            PaintedGroup[] groups = new PdfPageStructure(fileName).Pages.Single().ToArray();
            Assert.AreEqual(iofColors.Length, groups.Length);
            for (int index = 0; index < groups.Length; ++index) {
                PdfArray colorSpace = (PdfArray)PdfPageStructure.FindResource(groups[index].Form.Elements.GetDictionary("/Resources"), "/ColorSpace", groups[index].Operators.First(pdfOperator => pdfOperator.Name == "cs").Operands[0]);
                float[] shares = groups[index].Operators.First(pdfOperator => pdfOperator.Name == "scn").Operands.Select(share => float.Parse(share, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                Assert.AreEqual("/DeviceCMYK", colorSpace.Elements.GetName(2));

                // Black and orange have only process colorants, whose shares are the CMYK value.
                string[] names = (colorSpace.Elements[1] as PdfArray)?.Elements.Cast<PdfName>().Select(name => name.Value).ToArray() ?? new[] { colorSpace.Elements.GetName(1) };
                CmykColor expected = ShadeTable.Pms.GetShade(iofColors[index]).Cmyk;
                float[] shown = names.All(name => name is "/Magenta" or "/Yellow" or "/Black") ? new[] { "/Cyan", "/Magenta", "/Yellow", "/Black" }.Select(name => shares.ElementAtOrDefault(Array.IndexOf(names, name))).ToArray()
                                                                                               : Evaluate(colorSpace.Elements.GetDictionary(3), shares);
                Assert.That(shown, Is.EqualTo(new[] { expected.Cyan, expected.Magenta, expected.Yellow, expected.Black }).Within(0.001F), iofColors[index].Name);

                // A color space of several inks names those of the single spot inks, by which a device with some of the inks shows them.
                if (colorSpace.Elements.Count > 4) {
                    PdfDictionary colorants = colorSpace.Elements.GetDictionary(4).Elements.GetDictionary("/Colorants");
                    CollectionAssert.AreEquivalent(names.Where(name => name != "/Black"), colorants.Elements.KeyNames.Select(name => name.Value));
                    foreach (string name in colorants.Elements.KeyNames.Select(name => name.Value))
                        CollectionAssert.AreEqual(new[] { "/Separation", name }, colorants.Elements.GetArray(name).Elements.Take(2).Cast<PdfName>().Select(element => element.Value));
                }
            }
        }

        // The value of a tint transformation that is a table (ISO 32000-1, 7.10.2), at shares that are on its grid.
        // function: the function, whose values have 16 bits.
        // shares: the shares.
        private static float[] Evaluate(PdfDictionary function, float[] shares)
        {
            Assert.AreEqual(0, function.Elements.GetInteger("/FunctionType"));
            Assert.AreEqual(16, function.Elements.GetInteger("/BitsPerSample"));
            int[] size = function.Elements.GetArray("/Size").Elements.Cast<PdfInteger>().Select(count => count.Value).ToArray();
            Assert.AreEqual(shares.Length, size.Length);
            int entry = 0, step = 1;
            for (int index = 0; index < size.Length; ++index) {
                float place = shares[index] * (size[index] - 1);
                Assert.AreEqual(Math.Round(place), place, 0.0001, "the share is on the grid");
                entry += (int)Math.Round(place) * step;
                step *= size[index];
            }
            byte[] samples = function.Stream.UnfilteredValue;
            Assert.AreEqual(8 * step, samples.Length);
            return Enumerable.Range(0, 4).Select(process => (samples[8 * entry + 2 * process] * 256 + samples[8 * entry + 2 * process + 1]) / (float)ushort.MaxValue).ToArray();
        }

        // Draw a map whose palette colors have the names of their IOF colors into a PDF, and separate it into its plates.
        private PdfSeparations Separate(Map map, string name)
        {
            string fileName = Path.Combine(folder, name + ".pdf");
            Draw(map, fileName);
            return new PdfSeparations(fileName, folder, area);
        }

        // Draw a map whose palette colors have the names of their IOF colors into a PDF with the printing inks of the IOF.
        private static void Draw(Map map, string fileName)
        {
            IInkSource inkSource;
            using (map.Read()) {
                MapColorIdentification identification = new MapColorIdentification(map.AllColors.Select(color => KeyValuePair.Create(PaletteColorKey.Of(color), new MapColorAnswer(IofColor.FromName(color.Name)))));
                PaletteStack.Builder stack = new PaletteStack.Builder();
                stack.AddPart(new PaletteStackMap(map, new PaletteStackMapSettings(null, null, null)), true, map.AllColors, true);
                inkSource = new InksOfPlates(identification.ForMaps(new[] { map }), stack.ToStack().FindInkUses(null));
            }
            PdfEncodingTests.DrawMap(map, fileName, area, new RenderOptions { renderingMode = RenderingMode.Colorants, inkSource = inkSource, overprintMode = OverprintMode.None });
        }
    }
}
