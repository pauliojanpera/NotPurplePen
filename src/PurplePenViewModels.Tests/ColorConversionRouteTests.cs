// ColorConversionRouteTests.cs
//
// Tests of the colors of the views, the prints and the exports: each has the colors of the paper (PaperColorConverter) or those of
// the display (DisplayColorConverter), whatever the source of the colors is, and the files tell which colors they have.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Draws, prints and exports a course with a green and a brown that a map or the course has, and reads them from what it gets.
    /// </summary>
    [TestFixture("OCAD map"), TestFixture("Mapper map"), TestFixture("Course"), NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class ColorConversionRouteTests
    {
        private static readonly CmykColor[] cmykValues = { CmykColor.FromCmyk(0.76F, 0, 0.91F, 0), CmykColor.FromCmyk(0, 0.56F, 1, 0.18F) };
        private static readonly SKColor[] colorsOfPaper = { new SKColor(43, 169, 75), new SKColor(209, 118, 26) }, colorsOfDisplay = { new SKColor(61, 255, 23), new SKColor(209, 92, 0) };

        private readonly string source;
        private OpenEvent openEvent = null!;

        /// <summary>
        /// Creates the tests of a source of the colors.
        /// </summary>
        /// <param name="source">What has the colors.</param>
        public ColorConversionRouteTests(string source)
        {
            this.source = source;
        }

        /// <summary>Opens the event, and gives the colors to its map or to its course.</summary>
        [OneTimeSetUp]
        public async Task OpenTheEvent()
        {
            openEvent = await OpenEvent.OpenAsync(new StandInPrinting(printUsingPdf: true));
            openEvent.PdfWriter = new PdfWriter();

            CmykColor[] colorsOfMap = (source == "Course") ? new[] { CmykColor.FromCmyk(0, 0, 0, 0.2F) } : cmykValues;
            MapFileFormat format = (source == "OCAD map") ? new MapFileFormat(MapFileFormatKind.OCAD, 12) : new MapFileFormat(MapFileFormatKind.OpenMapper, OpenMapperSubKind.OMap, 9);
            string path = Path.Combine(openEvent.Folder, (source == "OCAD map") ? "stripes.ocd" : "stripes.omap");
            StripedMap.Write(path, format, colorsOfMap.Select((color, index) => new SymColor("Color " + index, (short)(index + 1), color.Cyan, color.Magenta, color.Yellow, color.Black, false)).ToList());
            openEvent.Controller.ChangeMapFile(MapType.OCAD, path, 10000, 0);
            openEvent.Controller.GetUndoMgr().BeginCommand(1, "Set the page and the lines");
            SetSmallPage();
            if (source == "Course")
                AddLinesToTheCourse();
            openEvent.Controller.GetUndoMgr().EndCommand(1);
            openEvent.ViewModel.UpdateStateOnIdle();
        }

        /// <summary>Closes the event.</summary>
        [OneTimeTearDown]
        public void CloseTheEvent()
        {
            openEvent.Dispose();
        }

        /// <summary>The map view has the colors of the display when the presentation is on a display, and otherwise those of the paper.</summary>
        /// <param name="medium">The medium of the presentation.</param>
        /// <param name="colorants">Its colorants.</param>
        [TestCase(PresentationMedium.Display, PresentationColorants.Rgb)]
        [TestCase(PresentationMedium.Paper, PresentationColorants.Rgb)]
        [TestCase(PresentationMedium.Paper, PresentationColorants.Cmyk)]
        [TestCase(PresentationMedium.Paper, PresentationColorants.SpotColors)]
        public void ViewHasTheColorsOfTheMediumOfThePresentation(PresentationMedium medium, PresentationColorants colorants)
        {
            MapDisplay view = openEvent.Controller.MapDisplay.CloneForOutput(new MapPresentation { Medium = medium, Colorants = colorants }, DrawingTarget.Raster);
            view.SetPrintArea(null);
            AssertHasColors(OutputColors.DrawView(view, GetPrintArea()), isPaper: medium == PresentationMedium.Paper);
        }

        /// <summary>The raster that a printer gets and the preview of a print have the colors of the medium of the presentation.</summary>
        /// <param name="isPaper">Whether the presentation is on paper.</param>
        [Test]
        public async Task PrintHasTheColorsOfTheMediumOfThePresentation([Values] bool isPaper)
        {
            PrintAndExportRequest request = CreateRequest(PrintFormat.Raster, isPaper);
            await openEvent.RunAsync(request);
            using PdfDocument pdf = PdfReader.Open(new MemoryStream(openEvent.Printing!.Pdf!), PdfDocumentOpenMode.Import);
            byte[] rgb = pdf.Pages[0].Resources.Elements.GetDictionary("/XObject")!.Elements.GetDictionary("/Image")!.Stream!.UnfilteredValue;
            AssertHasColors(Enumerable.Range(0, rgb.Length / 3).Select(pixel => new SKColor(rgb[3 * pixel], rgb[3 * pixel + 1], rgb[3 * pixel + 2])), isPaper);
            Assert.That(ReadOutputIntent(pdf), Is.Null, "the PDF only carries the raster to the printing of the operating system");

            AssertPreviewHasColors(PrintFormat.Raster, isPaper);
        }

        /// <summary>An image has the colors of the medium of the presentation, and it declares them sRGB.</summary>
        /// <param name="format">The format of the image.</param>
        /// <param name="isPaper">Whether the presentation is on paper.</param>
        [Test]
        public async Task ImageHasTheColorsOfTheMediumOfThePresentation([Values(PrintFormat.Png, PrintFormat.Jpeg)] PrintFormat format, [Values] bool isPaper)
        {
            string path = await ExportAsync(format, isPaper, new RouteSettings { ImageQuality = 100, ImageResolution = 100 });
            using SKBitmap image = SKBitmap.Decode(path);
            AssertHasColors(image.Pixels, isPaper);

            byte[] file = File.ReadAllBytes(path);
            if (format == PrintFormat.Png) {
                Assert.That(ReadPngChunks(file).Take(2), Is.EqualTo(new[] { "IHDR", "sRGB" }));
            }
            else {
                int profile = file.AsSpan().IndexOf("ICC_PROFILE\0"u8) + 14, segment = profile - 18;
                Assert.That(file.AsSpan(segment, 2).ToArray(), Is.EqualTo(new byte[] { 0xFF, 0xE2 }));
                using SKColorSpace colorSpace = SKColorSpace.CreateIcc(file.AsSpan(profile, file[segment + 2] * 256 + file[segment + 3] - 16));
                Assert.That(colorSpace.IsSrgb, Is.True);
            }
        }

        /// <summary>The image of the map for RouteGadget has the colors of the paper. It has no course.</summary>
        [Test]
        public async Task RouteGadgetImageHasTheColorsOfThePaper()
        {
            Assume.That(source, Is.Not.EqualTo("Course"));
            string path = await ExportAsync(PrintFormat.RouteGadget, isPaper: true);
            using SKBitmap image = SKBitmap.Decode(Path.ChangeExtension(path, ".gif"));
            AssertHasColors(image.Pixels, isPaper: true);
        }

        /// <summary>
        /// A PDF of a presentation on a display has the colors of the display in RGB, and one of a print in CMYK has the CMYK values. The preview has
        /// the colors of the medium. The output intent names the condition of the colors.
        /// </summary>
        /// <param name="isPaper">Whether the presentation is a print in CMYK.</param>
        [Test]
        public async Task PdfHasTheColorsOfThePresentation([Values] bool isPaper)
        {
            string path = await ExportAsync(PrintFormat.Pdf, isPaper);
            if (isPaper)
                Assert.That(OutputColors.ReadCmykOfPdf(path), Is.SupersetOf(cmykValues.Select(OutputColors.FormatCmyk)));
            else
                AssertHasColors(OutputColors.ReadRgbOfPdf(path), isPaper: false);
            AssertPreviewHasColors(PrintFormat.Pdf, isPaper);

            using PdfDocument pdf = PdfReader.Open(path, PdfDocumentOpenMode.Import);
            PdfDictionary outputIntent = ReadOutputIntent(pdf)!;
            Assert.That(outputIntent.Elements.GetName("/Type"), Is.EqualTo("/OutputIntent"));
            Assert.That(outputIntent.Elements.GetString("/RegistryName"), Is.EqualTo("http://www.color.org"));
            Assert.That((outputIntent.Elements.GetName("/S"), outputIntent.Elements.GetString("/OutputConditionIdentifier")), Is.EqualTo(isPaper ? ("/GTS_PDFX", "FOGRA51") : ("/GTS_PDFA1", "sRGB")));

            PdfDictionary? profile = outputIntent.Elements.GetDictionary("/DestOutputProfile");
            Assert.That(profile == null, Is.EqualTo(isPaper), "the registry of the ICC has FOGRA51");
            if (profile != null) {
                Assert.That(profile.Elements.GetInteger("/N"), Is.EqualTo(3));
                using SKColorSpace colorSpace = SKColorSpace.CreateIcc(profile.Stream!.UnfilteredValue);
                Assert.That(colorSpace.IsSrgb, Is.True);
            }
        }

        /// <summary>
        /// An SVG of a presentation on a display has the colors of the display. One of a print in CMYK has the CMYK values, and beside each of
        /// them the color of the paper. Its CMYK profile gives the color of the paper too, within 1 ΔE2000, to these values and to the palette
        /// colors of the test maps.
        /// </summary>
        /// <param name="isPaper">Whether the presentation is a print in CMYK.</param>
        [Test]
        public async Task SvgHasTheColorsOfThePresentation([Values] bool isPaper)
        {
            string svg = File.ReadAllText(await ExportAsync(PrintFormat.Svg, isPaper));
            List<(SKColor Rgb, string? Cmyk)> paints = OutputColors.ReadSvg(svg);
            AssertHasColors(paints.Select(paint => paint.Rgb), isPaper);
            Assert.That(paints.Select(paint => paint.Cmyk), isPaper ? Is.SupersetOf(cmykValues.Select(OutputColors.FormatCmyk)) : Is.All.Null);

            Match profileMatch = Regex.Match(svg, "<color-profile id=\"cmyk\" name=\"cmyk\" xlink:href=\"data:application/vnd.iccprofile;base64,([^\"]*)\"/>");
            Assert.That(profileMatch.Success, Is.EqualTo(isPaper));
            if (!isPaper)
                return;

            List<CmykColor> paintedValues = paints.Select(paint => ParseCmyk(paint.Cmyk!)).ToList();
            Assert.That(paints.Select(paint => paint.Rgb), Is.EqualTo(paintedValues.Select(PaperColorConverter.Instance.ToColor).Select(color => new SKColor(color.R, color.G, color.B))));
            CmykProfile profile = new CmykProfile(Convert.FromBase64String(profileMatch.Groups[1].Value));
            foreach (CmykColor value in paintedValues.Concat(ReadPaletteColorsOfTestMaps()).Distinct())
                Assert.That(profile.GetColor(value.Cyan, value.Magenta, value.Yellow, value.Black).GetDifference(PaperColorConverter.Instance.ToCielab(value)), Is.LessThanOrEqualTo(1), OutputColors.FormatCmyk(value));
        }

        /// <summary>
        /// The descriptions and the punch cards are in RGB in a PDF, which declares its colors sRGB.
        /// </summary>
        /// <param name="content">The content.</param>
        [TestCase(PrintContent.Descriptions)]
        [TestCase(PrintContent.PunchCards)]
        public async Task PdfOfDescriptionsAndOfPunchCardsIsInRgb(PrintContent content)
        {
            string path = (await openEvent.RunAsync(openEvent.CreateRequest(PrintFormat.Pdf, MapPresentation.ProcessTones, content: content))).Single();
            Assert.That(OutputColors.ReadCmykOfPdf(path), Is.Empty);
            Assert.That(OutputColors.ReadRgbOfPdf(path), Does.Contain(SKColors.Black));

            using PdfDocument pdf = PdfReader.Open(path, PdfDocumentOpenMode.Import);
            Assert.That(ReadOutputIntent(pdf)!.Elements.GetString("/OutputConditionIdentifier"), Is.EqualTo("sRGB"));
        }

        // Gives the course a page of two inches by two, in the middle of its print area, which has a stripe of each color of the map.
        private void SetSmallPage()
        {
            const int sideInHundredths = 200;
            float side = sideInHundredths * 0.254F;
            RectangleF area = GetPrintArea();
            ChangeEvent.ChangePrintArea(openEvent.Controller.GetEventDB(), new CourseDesignator(openEvent.FindCourse("Course 1")), false,
                new PrintArea(false, true, new RectangleF(area.Left + (area.Width - side) / 2, area.Top + (area.Height - side) / 2, side, side)) { pageWidth = sideInHundredths, pageHeight = sideInHundredths, pageMargins = 0, pageLandscape = false });
        }

        // Adds a line of each color to the event, across the page of the course.
        private void AddLinesToTheCourse()
        {
            RectangleF area = GetPrintArea();
            for (int index = 0; index < cmykValues.Length; ++index) {
                float y = area.Top + area.Height * (index + 1) / (cmykValues.Length + 1);
                ChangeEvent.AddLineSpecial(openEvent.Controller.GetEventDB(), new[] { new PointF(area.Left, y), new PointF(area.Right, y) }, new SpecialColor(cmykValues[index]), LineKind.Single, 10, 0, 0);
            }
        }

        private RectangleF GetPrintArea()
        {
            return openEvent.Controller.GetCurrentPrintAreaRectangle(new CourseDesignator(openEvent.FindCourse("Course 1")));
        }

        // Creates a request to print or export the course.
        // format: the format.
        // isPaper: whether the presentation is a print in CMYK or on a display.
        // settings: the settings of the route that are not its defaults, or null.
        private PrintAndExportRequest CreateRequest(PrintFormat format, bool isPaper, RouteSettings? settings = null)
        {
            return openEvent.CreateRequest(format, isPaper ? MapPresentation.ProcessTones : MapPresentation.Display, settings, content: (format == PrintFormat.RouteGadget) ? PrintContent.CourseData : PrintContent.CourseMaps);
        }

        // Exports the course, and returns the path of its first file.
        // format, isPaper, settings: as the request takes them.
        private async Task<string> ExportAsync(PrintFormat format, bool isPaper, RouteSettings? settings = null)
        {
            return (await openEvent.RunAsync(CreateRequest(format, isPaper, settings))).First();
        }

        // Checks the colors of the preview of the course. The proof of a print that a target device screens has them in its dots, so plate printing stands for
        // the paper.
        // format: the format.
        // isPaper: whether the presentation is on paper.
        private void AssertPreviewHasColors(PrintFormat format, bool isPaper)
        {
            AssertHasColors(openEvent.DrawPreview(openEvent.CreateRequest(format, isPaper ? MapPresentation.PlatePrinting : MapPresentation.Display)), isPaper);
        }

        // Checks that an output has the green and the brown as the paper or the display shows them, within two levels, and not as the
        // other one shows them.
        // colors: the colors of the output.
        // isPaper: whether the output has the colors of the paper.
        private static void AssertHasColors(IEnumerable<SKColor> colors, bool isPaper)
        {
            HashSet<SKColor> distinctColors = colors.ToHashSet();
            bool HasColor(SKColor expected) => distinctColors.Any(color => Math.Abs(color.Red - expected.Red) <= 2 && Math.Abs(color.Green - expected.Green) <= 2 && Math.Abs(color.Blue - expected.Blue) <= 2);
            Assert.That(colorsOfPaper.Select(HasColor), Is.All.EqualTo(isPaper), "the colors of the paper");
            Assert.That(colorsOfDisplay.Select(HasColor), Is.All.EqualTo(!isPaper), "the colors of the display");
        }

        // The CMYK value that an SVG has as text.
        // text: the text, for example ".76,0,.91,0".
        private static CmykColor ParseCmyk(string text)
        {
            float[] shares = text.Split(',').Select(share => float.Parse(share, CultureInfo.InvariantCulture)).ToArray();
            return CmykColor.FromCmyk(shares[0], shares[1], shares[2], shares[3]);
        }

        // The CMYK values of the palette colors of an OCAD map and of a Mapper map of the test files.
        private static IEnumerable<CmykColor> ReadPaletteColorsOfTestMaps()
        {
            foreach (string path in new[] { Path.Combine("TestFiles", "bitmapcreate", "GRC-Jan2017.ocd"), Path.Combine("MapModel", "TestFiles", "openmapper", "Hakola malli.omap") }) {
                using Map map = new Map(new Skia_TextMetrics(), null);
                InputOutput.ReadFile(Path.Combine(OpenEvent.FindSources(), path), map);
                using (map.Read()) {
                    foreach (SymColor color in map.AllColors)
                        yield return color.CmykColor;
                }
            }
        }

        // The output intent of a PDF, or null.
        // pdf: the PDF.
        private static PdfDictionary? ReadOutputIntent(PdfDocument pdf)
        {
            PdfArray? outputIntents = pdf.Internals.Catalog.Elements.GetArray("/OutputIntents");
            Assert.That(outputIntents?.Elements.Count ?? 1, Is.EqualTo(1));
            return outputIntents?.Elements.GetDictionary(0);
        }

        // The types of the chunks of a PNG file, in their order.
        // file: the bytes of the file.
        private static IEnumerable<string> ReadPngChunks(byte[] file)
        {
            const int signatureLength = 8, frameLength = 12;    // A chunk has its length, its type and its checksum around its data.
            for (int offset = signatureLength; offset < file.Length; offset += frameLength + ReadLength(offset))
                yield return Encoding.ASCII.GetString(file, offset + 4, 4);

            int ReadLength(int offset) => System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(offset));
        }
    }
}
