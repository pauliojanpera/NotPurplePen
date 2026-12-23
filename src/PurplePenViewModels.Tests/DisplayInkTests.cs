// DisplayInkTests.cs
//
// Tests of the inks of the display, with which the palette color order draws the palette colors: the map view, the SVG export and
// the PDF export in RGB have the same RGB value for a palette color, and the map view can hide red, green and blue.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using NUnit.Framework;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Draws and exports an event whose map the test writes as a Mapper file. The map has stripes in three palette colors with the
    /// same CMYK value: an ink of the display that is given, one that is derived from the CMYK value, and one that is derived from
    /// two spot colorants.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class DisplayInkTests
    {
        private const string MapFile = "stripes.omap";

        private static readonly CmykColor cmykValue = CmykColor.FromCmyk(0.76F, 0, 0.91F, 0);
        private static readonly string[] colorNames = { "Given", "From CMYK", "From the plates" };

        // The RGB values of the inks: the given one, the formula of OCAD and Mapper, and the product of the tints of the spot colorants.
        private static readonly SKColor[] inksOfDisplay = { new SKColor(26, 153, 51), new SKColor(61, 255, 23), new SKColor(179, 174, 93) };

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
        /// A palette color has the RGB value of its ink of the display in the palette color order of the map view, and in the SVG and the
        /// PDF in RGB with its preview. In the color model CMYK, the files have its CMYK value, which shows as the paper, also when the
        /// map gives an ink of the display.
        /// </summary>
        /// <param name="colorModel">The color model of the exports.</param>
        [TestCase(ColorModel.RGB)]
        [TestCase(ColorModel.CMYK)]
        public async Task PaletteColorHasTheRgbValueOfItsInkInTheViewAndTheExports(ColorModel colorModel)
        {
            Assert.That(ReadStripes(DrawStripes(CreateView(RenderingMode.PaletteColorOrder))), Is.EqualTo(inksOfDisplay));

            Color onPaper = PaperColorConverter.Instance.ToColor(cmykValue);
            string? cmyk = (colorModel == ColorModel.CMYK) ? OutputColors.FormatCmyk(cmykValue) : null;
            SKColor[] shown = (colorModel == ColorModel.CMYK) ? Enumerable.Repeat(new SKColor(onPaper.R, onPaper.G, onPaper.B), colorNames.Length).ToArray() : inksOfDisplay;
            Assert.That(ReadPaintsOfStripes(XElement.Load(await ExportAsync("svg-file", colorModel))), Is.EqualTo(shown.Select(color => (color, cmyk))), "the SVG");

            string pdf = await ExportAsync("pdf-file", colorModel);
            if (colorModel == ColorModel.CMYK)
                Assert.That(OutputColors.ReadCmykOfPdf(pdf).First(), Is.EqualTo(cmyk), "the PDF, whose first paints are those of the map");
            else
                Assert.That(OutputColors.ReadRgbOfPdf(pdf).Take(shown.Length), Is.EqualTo(shown), "the PDF, whose first paints are those of the map");

            HashSet<SKColor> preview = DrawPreview(colorModel);
            Assert.That(preview, Is.SupersetOf(shown.Distinct()), "the preview of the PDF");
            Assert.That(preview.Contains(inksOfDisplay[0]), Is.EqualTo(colorModel == ColorModel.RGB), "the ink that the map gives in the preview of the PDF");
        }

        /// <summary>
        /// The map display tells the color in which it shows a palette color, for example to a dialog, within the level that the rounding
        /// of the shares in a view of colorants moves. The plate printing shows the tints of the spot colorants, and the depth-reduced laser
        /// printing the CMYK value.
        /// </summary>
        /// <param name="renderingMode">The rendering mode of the view.</param>
        [TestCase(RenderingMode.Colorants)]
        [TestCase(RenderingMode.PaletteColorOrder)]
        public void MapDisplayTellsTheColorThatItShows(RenderingMode renderingMode)
        {
            MapDisplay view = CreateView(renderingMode);
            Color[] stripes = ReadStripes(DrawStripes(view)).Select(color => Color.FromArgb(color.Red, color.Green, color.Blue)).ToArray();
            Assert.That(GetLevels(GetShownColors(view)), Is.EqualTo(GetLevels(stripes)).Within(1));
            Assert.That(stripes[2], Is.Not.EqualTo(stripes[1]));

            view.ScreenedView = new ScreenedView(DeviceProfile.Default, new RectangleF(0, 0, 100, 100), 1, DepthReductionMethods.None);
            Assert.That(GetShownColors(view), Is.All.EqualTo(PaperColorConverter.Instance.ToColor(cmykValue)));

            static int[] GetLevels(Color[] colors) => colors.SelectMany(color => new int[] { color.R, color.G, color.B }).ToArray();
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

            SKColor[] pixels = OutputColors.DrawView(view, area);
            Assert.That(pixels, Has.Some.EqualTo(SKColors.White).And.Some.Not.EqualTo(SKColors.White), "the paper and the map");

            view.HiddenColorants = Colorant.DisplayColorants.Where(colorant => hiddenNames.Contains(colorant.Name)).ToList();
            byte Keep(string name, byte light) => hiddenNames.Contains(name) ? (byte)0 : light;
            Assert.That(OutputColors.DrawView(view, area), Is.EqualTo(pixels.Select(pixel => new SKColor(Keep("Red", pixel.Red), Keep("Green", pixel.Green), Keep("Blue", pixel.Blue))).ToArray()));
        }

        /// <summary>The colorants of the display do not change the plate printing, which has none of them.</summary>
        [Test]
        public void PlatePrintingHasNoColorantOfTheDisplay()
        {
            MapDisplay view = openEvent.Controller.MapDisplay.CloneToFullIntensity();
            SKColor[] pixels = OutputColors.DrawView(view, new RectangleF(0, 0, 100, 100));

            view.HiddenColorants = Colorant.DisplayColorants;
            Assert.That(OutputColors.DrawView(view, new RectangleF(0, 0, 100, 100)), Is.EqualTo(pixels));
        }

        // Writes the map with the stripes as a Mapper file.
        // path: the path of the file.
        private static void WriteMap(string path)
        {
            SymColor[] colors = colorNames.Select((name, index) => new SymColor(name, (short)index, cmykValue.Cyan, cmykValue.Magenta, cmykValue.Yellow, cmykValue.Black, false)).ToArray();
            colors[0].SetInk(Ink.FromRgb(colorNames[0], 0.1F, 0.6F, 0.2F));
            Colorant brown = new Colorant("BROWN", CmykColor.FromCmyk(0, 0.56F, 1, 0.18F), null), green = new Colorant("GREEN", cmykValue, null);
            colors[2].SetSpotComposition(new[] { new InkComponent(brown, 0.5F), new InkComponent(green, 0.3F) });
            colors[2].DeriveInk(ColoringTechnique.Display, ColoringTechnique.PlatePrinting);
            StripedMap.Write(path, new MapFileFormat(MapFileFormatKind.OpenMapper, OpenMapperSubKind.OMap, 9), colors, brown, green);
        }

        // Creates a map display that shows the map and the course as the map view.
        // renderingMode: the rendering mode of the view.
        private MapDisplay CreateView(RenderingMode renderingMode)
        {
            MapDisplay view = openEvent.Controller.MapDisplay.CloneToFullIntensity();
            view.RenderingMode = renderingMode;
            view.SetPrintArea(null);
            return view;
        }

        // Draws a period of the stripes far outside the course.
        // view: the map display.
        private static SKColor[] DrawStripes(MapDisplay view)
        {
            float period = (colorNames.Length + 1) * StripedMap.StripeWidth;
            return OutputColors.DrawView(view, new RectangleF(StripedMap.Left, 400, period, period));
        }

        // The colors of the stripes in an image of a period of them, which ends with a stripe of paper.
        private static SKColor[] ReadStripes(SKColor[] pixels)
        {
            int width = (int)Math.Sqrt(pixels.Length), stripeWidth = width / (colorNames.Length + 1);
            return colorNames.Select((name, index) => pixels[width / 2 * width + stripeWidth / 2 + stripeWidth * index]).ToArray();
        }

        // The colors in which a map display says that it shows the palette colors of the stripes.
        // view: the map display.
        private static Color[] GetShownColors(MapDisplay view)
        {
            return colorNames.Select(name => view.GetShownColor(view.GetMapColors().Single(color => color.Name == name))).ToArray();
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
            return result.Files.Single();
        }

        // Reads the paint of the transparency group of each palette color of the stripes: the RGB value, and the CMYK value that the
        // group has beside it, or null.
        // svg: the document.
        private static IEnumerable<(SKColor Rgb, string? Cmyk)> ReadPaintsOfStripes(XElement svg)
        {
            XElement record = svg.Descendants().Single(element => element.Name.LocalName == "map" && (string?)element.Attribute("label") == MapFile);
            List<XElement> groups = svg.Descendants().Where(element => (string?)element.Attribute("data-m") == (string?)record.Attribute("n")).SelectMany(map => map.Descendants()).ToList();
            foreach (string name in colorNames) {
                string position = record.Elements().Single(element => element.Name.LocalName == "color" && (string?)element.Attribute("name") == name).Attribute("position")!.Value;
                yield return OutputColors.ReadSvg(groups.Single(group => (string?)group.Attribute("data-c") == position).Attribute("style")!.Value).Single();
            }
        }

        // Draws the preview of the PDF of a course as the preview dialog shows it, and returns its colors.
        // colorModel: the color model of the PDF.
        private HashSet<SKColor> DrawPreview(ColorModel colorModel)
        {
            using RecordingPrintTarget recording = new RecordingPrintTarget();
            PrintAndExportRequest request = CreateRequest("pdf-file", colorModel);
            Assert.That(openEvent.CreateRunner().DrawPreview(request, recording).Error, Is.Null);
            return OutputColors.DrawPreview(recording, FindRoute("pdf-file").GetPreviewColorConverter(request.RouteSettings)).ToHashSet();
        }
    }
}
