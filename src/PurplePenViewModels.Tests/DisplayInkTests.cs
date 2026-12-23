// DisplayInkTests.cs
//
// Tests of the palette color order, which draws each palette color with its ink of the display: the map view, the SVG export
// and the PDF export have the same RGB value for a palette color, and the map view can hide red, green and blue.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;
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
    /// Draws and exports an event whose map the test writes as a Mapper file. The map has stripes in three palette colors with the
    /// same CMYK value: an ink of the display that is given, one that is derived from the CMYK value, and one that is derived from
    /// two spot colorants. The stripes go on far outside the course, so each page and each part of the view shows them.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class DisplayInkTests
    {
        private const string MapFile = "stripes.omap";
        private const float StripeWidth = 10, Period = 4 * StripeWidth;      // The fourth stripe is paper.

        private static readonly CmykColor cmykValue = CmykColor.FromCmyk(0.76F, 0, 0.91F, 0);
        private static readonly string[] colorNames = { "Given", "From CMYK", "From the plates" };

        private OpenEvent openEvent = null!;

        /// <summary>Opens the event, and changes its map to the one with the stripes.</summary>
        [OneTimeSetUp]
        public async Task OpenTheEvent()
        {
            openEvent = await OpenEvent.OpenAsync();
            openEvent.PdfWriter = new PdfWriter();
            string path = Path.Combine(openEvent.Folder, MapFile);
            WriteMap(path);
            openEvent.Controller.ChangeMapFile(MapType.OCAD, path, 10000, 0);
            openEvent.ViewModel.UpdateStateOnIdle();
        }

        /// <summary>Closes the event.</summary>
        [OneTimeTearDown]
        public void CloseTheEvent()
        {
            openEvent.Dispose();
        }

        /// <summary>
        /// A palette color has the same RGB value in the map view, in the SVG, in the PDF in RGB and in its preview. An SVG in the
        /// color model CMYK has the CMYK value of the palette color beside it, and a PDF in CMYK has only the CMYK value.
        /// </summary>
        /// <param name="colorModel">The color model of the exports.</param>
        [TestCase(ColorModel.RGB)]
        [TestCase(ColorModel.CMYK)]
        public async Task PaletteColorHasOneRgbValueInTheViewAndTheExports(ColorModel colorModel)
        {
            string[] view = ReadStripes(DrawView(RenderingMode.PaletteColorOrder));
            Assert.That(view.Take(2), Is.EqualTo(new[] { "#3dff17", "#20b457" }), "the ink that is given, and the conversion of the CMYK value");
            Assert.That(view[2], Is.EqualTo(ReadStripes(DrawView(RenderingMode.Colorants))[2]), "the color that plate printing shows");
            Assert.That(view.Distinct().Count(), Is.EqualTo(3));

            const string cmyk = ".76,0,.91,0";
            XElement svg = XElement.Load(await ExportAsync("svg-file", colorModel));
            Assert.That(ReadSvgPaints(svg).Select(paint => paint.Rgb), Is.EqualTo(view), "the SVG");
            Assert.That(ReadSvgPaints(svg).Select(paint => paint.Cmyk), Is.All.EqualTo((colorModel == ColorModel.CMYK) ? cmyk : null), "the CMYK values of the SVG");

            string[] fills = (colorModel == ColorModel.CMYK) ? new[] { cmyk } : view;
            Assert.That(ReadPdfFills(await ExportAsync("pdf-file", colorModel)).Take(fills.Length), Is.EqualTo(fills), "the PDF, whose first fills are those of the map");

            HashSet<string> preview = DrawPreview(colorModel);
            Assert.That(preview, Is.SupersetOf((colorModel == ColorModel.CMYK) ? new[] { "#20b457" } : view), "the preview of the PDF");
            Assert.That(preview.Contains(view[0]), Is.EqualTo(colorModel == ColorModel.RGB), "the preview of a PDF in CMYK shows the CMYK values");
        }

        /// <summary>
        /// A hidden colorant of the display has the share 0 in each pixel of the view: in the paper, in a map, in a map that is an
        /// image, in the course, and outside the print area. The others are in each pixel as they are when none is hidden.
        /// </summary>
        /// <param name="mapFile">The file of the map: the map with the stripes, or an image.</param>
        /// <param name="hiddenNames">The names of the hidden colorants.</param>
        [TestCase(MapFile, "Red")]
        [TestCase(MapFile, "Green")]
        [TestCase(MapFile, "Blue")]
        [TestCase(MapFile, "Red", "Blue")]
        [TestCase("Waterfall.png", "Red")]
        public void HiddenColorantOfTheDisplayIsOutOfTheWholeView(string mapFile, params string[] hiddenNames)
        {
            MapDisplay view = openEvent.Controller.MapDisplay.CloneToFullIntensity();
            view.RenderingMode = RenderingMode.PaletteColorOrder;
            if (mapFile != MapFile)
                view.SetMapFile(MapType.Bitmap, Path.Combine(OpenEvent.FindSources(), "MapModel", "TestFiles", "bitmaps", mapFile));
            RectangleF area = view.Bounds;
            view.SetPrintArea(RectangleF.Inflate(area, -area.Width / 4, -area.Height / 4));
            area = RectangleF.Inflate(area, area.Width / 8, area.Height / 8);

            SKColor[] pixels = DrawView(view, area);
            Assert.That(pixels, Has.Some.EqualTo(SKColors.White).And.Some.Not.EqualTo(SKColors.White), "the paper and the map");

            view.HiddenColorants = Colorant.DisplayColorants.Where(colorant => hiddenNames.Contains(colorant.Name)).ToList();
            byte Keep(string name, byte light) => hiddenNames.Contains(name) ? (byte)0 : light;
            Assert.That(DrawView(view, area), Is.EqualTo(pixels.Select(pixel => new SKColor(Keep("Red", pixel.Red), Keep("Green", pixel.Green), Keep("Blue", pixel.Blue))).ToArray()));
        }

        /// <summary>The colorants of the display do not change the plate printing, which has none of them.</summary>
        [Test]
        public void PlatePrintingHasNoColorantOfTheDisplay()
        {
            MapDisplay view = openEvent.Controller.MapDisplay.CloneToFullIntensity();
            SKColor[] pixels = DrawView(view, new RectangleF(0, 0, 100, 100));

            view.HiddenColorants = Colorant.DisplayColorants;
            Assert.That(DrawView(view, new RectangleF(0, 0, 100, 100)), Is.EqualTo(pixels));
        }

        // Writes the map with the stripes as a Mapper file.
        // path: the path of the file.
        private static void WriteMap(string path)
        {
            using Map map = new Map(new Skia_TextMetrics(), null);
            using (map.Write()) {
                map.MapScale = 10000;
                Colorant brown = new Colorant("BROWN", CmykColor.FromCmyk(0, 0.56F, 1, 0.18F), null), green = new Colorant("GREEN", CmykColor.FromCmyk(0.76F, 0, 0.91F, 0), null);
                map.AddSpotColorant(brown);
                map.AddSpotColorant(green);

                foreach (string name in colorNames) {
                    int index = Array.IndexOf(colorNames, name);
                    SymColor color = new SymColor(name, (short)index, cmykValue.Cyan, cmykValue.Magenta, cmykValue.Yellow, cmykValue.Black, false);
                    if (name == "Given")
                        color.SetInk(Ink.FromRgb(name, 0.24F, 1, 0.09F));
                    if (name == "From the plates") {
                        color.SetSpotComposition(new[] { new InkComponent(brown, 0.5F), new InkComponent(green, 0.3F) });
                        color.DeriveInk(ColoringTechnique.Display, ColoringTechnique.PlatePrinting);
                    }

                    AreaSymDef stripes = new AreaSymDef(name, (index + 1).ToString(CultureInfo.InvariantCulture) + ".0", map.AddColor(color), null);
                    map.AddSymdef(stripes);
                    for (float left = -500 + index * StripeWidth; left < 500; left += Period) {
                        PointF[] outline = { new PointF(left, -500), new PointF(left + StripeWidth, -500), new PointF(left + StripeWidth, 500), new PointF(left, 500), new PointF(left, -500) };
                        map.AddSymbol(new AreaSymbol(stripes, new SymPathWithHoles(new SymPath(outline), null), 0, new PointF()));
                    }
                }
            }
            InputOutput.WriteFile(path, map, new MapFileFormat(MapFileFormatKind.OpenMapper, OpenMapperSubKind.OMap, 9));
        }

        // Draws a period of the stripes far outside the course, as the map view draws them.
        // renderingMode: the rendering mode of the view.
        private SKColor[] DrawView(RenderingMode renderingMode)
        {
            MapDisplay view = openEvent.Controller.MapDisplay.CloneToFullIntensity();
            view.RenderingMode = renderingMode;
            view.SetPrintArea(null);
            return DrawView(view, new RectangleF(-500, 400, Period, Period));
        }

        // Draws an area of a map display into an image of 200 × 200 pixels, as the map view draws it.
        // view: the map display.
        // area: the area, in the coordinates of the map.
        private static SKColor[] DrawView(MapDisplay view, RectangleF area)
        {
            using SKBitmap image = new SKBitmap(200, 200);
            using SKCanvas canvas = new SKCanvas(image);
            canvas.Clear(SKColors.White);
            canvas.Scale(image.Width / area.Width, image.Height / area.Height);
            canvas.Translate(-area.Left, -area.Top);
            using Skia_GraphicsTarget target = new Skia_GraphicsTarget(canvas, ownCanvas: false, SwopColorConverter.Instance);
            view.Draw(target, area, area.Width / image.Width, null);
            return image.Pixels;
        }

        // The colors of the three stripes in an image of a period of them.
        private static string[] ReadStripes(SKColor[] pixels)
        {
            return Enumerable.Range(0, 3).Select(index => FormatRgb(pixels[100 * 200 + 25 + 50 * index])).ToArray();
        }

        private static string FormatRgb(SKColor color)
        {
            return FormattableString.Invariant($"#{color.Red:x2}{color.Green:x2}{color.Blue:x2}");
        }

        // Creates a request to export a course.
        // route: the identifier of the route.
        // colorModel: the color model.
        private PrintAndExportRequest CreateRequest(string route, ColorModel colorModel)
        {
            return new PrintAndExportRequest {
                Content = PrintContent.Courses,
                Courses = CourseSelection.Of(openEvent.Controller.GetEventDB(), new[] { openEvent.FindCourse("Course 1") }),
                Destination = FindRoute(route).Destination.Id,
                Route = route,
                RouteSettings = new RouteSettings { ColorModel = colorModel },
                CanOverwriteFiles = true,
            };
        }

        private PrintRoute FindRoute(string id)
        {
            return openEvent.CreateRunner().FindRoutes(PrintContent.Courses).Single(route => route.Id == id);
        }

        // Exports a course, and returns the path of the file.
        // route: the identifier of the route.
        // colorModel: the color model.
        private async Task<string> ExportAsync(string route, ColorModel colorModel)
        {
            PrintAndExportResult result = await openEvent.CreateRunner().RunAsync(CreateRequest(route, colorModel));
            Assert.That(result.Error, Is.Null);
            return Path.Combine(openEvent.Folder, "Course 1" + ((route == "svg-file") ? ".svg" : ".pdf"));
        }

        // Reads the colors in which the transparency groups of the palette colors of the stripes paint: the RGB value, and the
        // CMYK value that the group has beside it, or null.
        // svg: the document.
        private static IEnumerable<(string Rgb, string? Cmyk)> ReadSvgPaints(XElement svg)
        {
            XElement record = svg.Descendants().Single(element => element.Name.LocalName == "map" && (string?)element.Attribute("label") == MapFile);
            List<XElement> groups = svg.Descendants().Where(element => (string?)element.Attribute("data-m") == (string?)record.Attribute("n")).SelectMany(map => map.Descendants()).ToList();
            foreach (string name in colorNames) {
                string position = record.Elements().Single(element => element.Name.LocalName == "color" && (string?)element.Attribute("name") == name).Attribute("position")!.Value;
                string style = groups.Single(group => (string?)group.Attribute("data-c") == position).Attribute("style")!.Value;
                Match cmyk = Regex.Match(style, @"fill:#[0-9a-f]+ icc-color\(cmyk,([^)]*)\)");
                yield return (Regex.Match(style, "^fill:(#[0-9a-f]{6})").Groups[1].Value, cmyk.Success ? cmyk.Groups[1].Value : null);
            }
        }

        // Reads the colors of the fills of the only page of a PDF, each once, in the order in which the page draws them.
        // path: the path of the PDF.
        private static IEnumerable<string> ReadPdfFills(string path)
        {
            using PdfDocument pdf = PdfReader.Open(path, PdfDocumentOpenMode.Import);
            PdfPage page = pdf.Pages.Cast<PdfPage>().Single();
            string content = ReadPdfContent(page.Contents.CreateSingleContent(), page.Resources);
            return Regex.Matches(content, @"((?:[\d.]+\s+){3,4})(?:rg|k)\b").Select(match => {
                float[] values = match.Groups[1].Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(value => float.Parse(value, CultureInfo.InvariantCulture)).ToArray();
                return (values.Length == 3) ? FormatRgb(new SKColor((byte)Math.Round(values[0] * 255), (byte)Math.Round(values[1] * 255), (byte)Math.Round(values[2] * 255)))
                                            : string.Join(",", values.Select(value => value.ToString("#.##", CultureInfo.InvariantCulture).PadLeft(1, '0')));
            }).Distinct().ToList();
        }

        // Reads the content stream of a page or of a form XObject, with the content streams of the form XObjects that it paints in
        // their places.
        // content: the stream.
        // resources: the resources that the content stream names.
        private static string ReadPdfContent(PdfDictionary content, PdfDictionary resources)
        {
            return Regex.Replace(Encoding.ASCII.GetString(content.Stream!.UnfilteredValue), @"(/\S+)\s+Do\b", painting => {
                PdfDictionary xObject = resources.Elements.GetDictionary("/XObject")!.Elements.GetDictionary(painting.Groups[1].Value)!;
                return (xObject.Elements.GetName("/Subtype") == "/Form") ? ReadPdfContent(xObject, xObject.Elements.GetDictionary("/Resources")!) : "";
            });
        }

        // Draws the preview of the PDF of a course as the preview dialog shows it, and returns its colors.
        // colorModel: the color model of the PDF.
        private HashSet<string> DrawPreview(ColorModel colorModel)
        {
            using RecordingPrintTarget recording = new RecordingPrintTarget();
            PrintAndExportRequest request = CreateRequest("pdf-file", colorModel);
            Assert.That(openEvent.CreateRunner().DrawPreview(request, recording).Error, Is.Null);

            RecordedPrintPage page = recording.Pages.Single();
            using SKBitmap image = new SKBitmap((int)page.PaperSize.SizeInHundreths.Width, (int)page.PaperSize.SizeInHundreths.Height);
            using SKCanvas canvas = new SKCanvas(image);
            canvas.Clear(SKColors.White);
            using Skia_GraphicsTarget target = new Skia_GraphicsTarget(canvas, ownCanvas: false, FindRoute("pdf-file").GetPreviewColorConverter(request.RouteSettings));
            Assert.That(page.Draw(target), Is.True);
            return image.Pixels.Distinct().Select(FormatRgb).ToHashSet();
        }
    }
}
