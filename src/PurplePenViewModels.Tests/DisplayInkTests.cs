// DisplayInkTests.cs
//
// Tests of the inks of the display, with which an end product on a display has the palette colors: the map view, the SVG export and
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
    /// Draws and exports an event whose map has stripes in three palette colors with the same CMYK value (StripedMap.WriteWithInks): an
    /// ink of the display that is given, one that is derived from the CMYK value, and one that is derived from two spot colorants.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class DisplayInkTests
    {
        private const string MapFile = "stripes.omap";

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
            StripedMap.WriteWithInks(path);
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
        /// A palette color has the RGB value of its ink of the display in the map view of an end product on a display, and in the SVG and the
        /// PDF in RGB with its preview. In the color model CMYK, the files have its CMYK value, which shows as the paper, also when the
        /// map gives an ink of the display.
        /// </summary>
        /// <param name="colorModel">The color model of the exports.</param>
        [TestCase(ColorModel.RGB)]
        [TestCase(ColorModel.CMYK)]
        public async Task PaletteColorHasTheRgbValueOfItsInkInTheViewAndTheExports(ColorModel colorModel)
        {
            Assert.That(StripedMap.DrawInks(CreateView(MapPresentation.Display)), Is.EqualTo(inksOfDisplay));

            Color onPaper = PaperColorConverter.Instance.ToColor(StripedMap.CmykValueOfInks);
            string? cmyk = (colorModel == ColorModel.CMYK) ? OutputColors.FormatCmyk(StripedMap.CmykValueOfInks) : null;
            SKColor[] shown = (colorModel == ColorModel.CMYK) ? Enumerable.Repeat(new SKColor(onPaper.R, onPaper.G, onPaper.B), inksOfDisplay.Length).ToArray() : inksOfDisplay;
            Assert.That(StripedMap.ReadInksOfSvg(XElement.Load(await ExportAsync("svg-file", colorModel)), MapFile), Is.EqualTo(shown.Select(color => (color, cmyk))), "the SVG");

            string pdf = await ExportAsync("pdf-file", colorModel);
            if (colorModel == ColorModel.CMYK)
                Assert.That(OutputColors.ReadCmykOfPdf(pdf).First(), Is.EqualTo(cmyk), "the PDF, whose first paints are those of the map");
            else
                Assert.That(OutputColors.ReadRgbOfPdf(pdf).Take(shown.Length), Is.EqualTo(shown), "the PDF, whose first paints are those of the map");

            HashSet<SKColor> preview = DrawPreview(colorModel);
            Assert.That(shown.Where(color => !preview.Any(pixel => OutputColors.IsWithinALevel(pixel, color))), Is.Empty, "the preview of the PDF, which rounds the shares of the colorants");
            Assert.That(preview.Contains(inksOfDisplay[0]), Is.EqualTo(colorModel == ColorModel.RGB), "the ink that the map gives in the preview of the PDF");
        }

        /// <summary>
        /// The map display tells the color in which it shows a palette color, for example to a dialog, within the level that the rounding
        /// of the shares in a view of colorants moves. An end product in spot colors shows the tints of the spot colorants, and one in RGB
        /// or in CMYK on paper the CMYK value.
        /// </summary>
        /// <param name="medium">The medium of the end product.</param>
        /// <param name="colorants">Its colorants.</param>
        [TestCase(PresentationMedium.Display, PresentationColorants.Rgb)]
        [TestCase(PresentationMedium.Paper, PresentationColorants.Rgb)]
        [TestCase(PresentationMedium.Paper, PresentationColorants.Cmyk)]
        [TestCase(PresentationMedium.Paper, PresentationColorants.SpotColors)]
        public void MapDisplayTellsTheColorThatItShows(PresentationMedium medium, PresentationColorants colorants)
        {
            MapDisplay view = CreateView(new MapPresentation { Medium = medium, Colorants = colorants });
            Color[] stripes = StripedMap.DrawInks(view).Select(color => Color.FromArgb(color.Red, color.Green, color.Blue)).ToArray();
            Assert.That(GetLevels(GetShownColors(view)), Is.EqualTo(GetLevels(stripes)).Within(1));

            if (medium == PresentationMedium.Paper && colorants != PresentationColorants.SpotColors)
                Assert.That(GetShownColors(view), Is.All.EqualTo(PaperColorConverter.Instance.ToColor(StripedMap.CmykValueOfInks)));
            else
                Assert.That(stripes[2], Is.Not.EqualTo(stripes[1]));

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
            MapDisplay view = openEvent.Controller.MapDisplay.CloneForOutput(MapPresentation.Display, DrawingTarget.Raster);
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
            MapDisplay view = openEvent.Controller.MapDisplay.CloneForOutput(MapPresentation.PlatePrinting, DrawingTarget.Raster);
            SKColor[] pixels = OutputColors.DrawView(view, new RectangleF(0, 0, 100, 100));

            view.HiddenColorants = Colorant.DisplayColorants;
            Assert.That(OutputColors.DrawView(view, new RectangleF(0, 0, 100, 100)), Is.EqualTo(pixels));
        }

        // Creates a map display that shows the map and the course as the map view.
        // presentation: the end product of the view.
        private MapDisplay CreateView(MapPresentation presentation)
        {
            MapDisplay view = openEvent.Controller.MapDisplay.CloneForOutput(presentation, DrawingTarget.Raster);
            view.SetPrintArea(null);
            return view;
        }

        // The colors in which a map display says that it shows the palette colors of the stripes.
        // view: the map display.
        private static Color[] GetShownColors(MapDisplay view)
        {
            return StripedMap.InkNames.Select(name => view.GetShownColor(view.GetMapColors().Single(color => color.Name == name))).ToArray();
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
