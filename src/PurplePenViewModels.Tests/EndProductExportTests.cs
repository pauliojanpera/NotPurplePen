// EndProductExportTests.cs
//
// Tests that an export of an end product has what the map view shows of it.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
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
    /// Shows an end product of the application in the map view, as the user does, and compares the map view with an image, with the
    /// raster of a print, with the preview of a PDF and with an SVG of the same end product. ScreenedViewTests compares the bits of the
    /// map view with those of a TIFF.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class EndProductExportTests
    {
        private const string MapWithInks = "inks.omap";
        private const float Dpi = 100;

        private OpenEvent openEvent = null!;

        /// <summary>Opens the event. The page of Course 1 is tall, and that of Course 2 is wide.</summary>
        [SetUp]
        public async Task OpenTheEvent()
        {
            openEvent = await OpenEvent.OpenAsync();
            openEvent.PdfWriter = new PdfWriter();
        }

        /// <summary>Closes the event.</summary>
        [TearDown]
        public void CloseTheEvent()
        {
            openEvent.Dispose();
        }

        // The end products that an image, a print and a PDF can have: all but the one whose dots NotPurplePen makes.
        private static IEnumerable<MapPresentation> EndProducts =>
            new[] { MapPresentation.Display, MapPresentation.PlatePrinting, MapPresentation.PublishedImage, MapPresentation.PublishedPdf };

        /// <summary>
        /// An image has the pixels that the map view draws of the same area at the same resolution, also when the end product turns the
        /// page to portrait.
        /// </summary>
        /// <param name="presentation">The end product.</param>
        /// <param name="course">The name of the course.</param>
        [Test]
        public void ImageHasThePixelsOfTheView([ValueSource(nameof(EndProducts))] MapPresentation presentation, [Values("Course 1", "Course 2")] string course)
        {
            Assert.That(openEvent.Controller.CreateBitmapFiles(new BitmapCreationSettings {
                CourseIds = new[] { openEvent.FindCourse(course) }, AllCourses = false, Presentation = presentation, Dpi = Dpi, outputDirectory = CreateFolder("images"),
            }), Is.True);
            using SKBitmap image = SKBitmap.Decode(Directory.GetFiles(CreateFolder("images")).Single());

            CourseDesignator designator = new CourseDesignator(openEvent.FindCourse(course));
            RectangleF page = openEvent.Controller.GetCurrentPrintAreaRectangle(designator);
            bool isWide = course == "Course 2";
            Assert.That(page.Width > page.Height, Is.EqualTo(isWide));
            Assert.That(image.Width > image.Height, Is.EqualTo(isWide && !presentation.TurnsWidePage));

            float pixelsPerUnit = Dpi / 25.4F / CourseView.CreatePrintingCourseView(openEvent.Controller.GetEventDB(), designator).ScaleRatio;
            Matrix mapToPixels = Geometry.CreateInvertedRectangleTransform(page, new RectangleF(0, 0, page.Width * pixelsPerUnit, page.Height * pixelsPerUnit));
            if (isWide && presentation.TurnsWidePage)
                mapToPixels.Multiply(new Matrix(0, 1, -1, 0, page.Height * pixelsPerUnit, 0), MatrixOrder.Append);
            SKColor[] view = Draw(Show(presentation, course), mapToPixels, image.Info.Size);
            Assert.That(view.Distinct().Count(), Is.GreaterThan(100), "the map view shows the map and the course");
            Assert.That(image.Pixels.Zip(view).Count(pair => pair.First != pair.Second), Is.Zero);
        }

        /// <summary>
        /// The raster of a print, the preview of a PDF and an SVG have each palette color as the map view shows it, within the level that
        /// the rounding of the shares of the colorants moves.
        /// </summary>
        /// <param name="presentation">The end product.</param>
        [TestCaseSource(nameof(EndProducts))]
        public void PaletteColorHasTheColorOfTheView(MapPresentation presentation)
        {
            StripedMap.WriteWithInks(Path.Combine(openEvent.Folder, MapWithInks));
            openEvent.Controller.ChangeMapFile(MapType.OCAD, Path.Combine(openEvent.Folder, MapWithInks), 10000, 0);
            SKColor[] inks = StripedMap.DrawInks(Show(presentation, "Course 1"));
            Id<Course>[] courseIds = { openEvent.FindCourse("Course 1") };

            string printed = Path.Combine(openEvent.Folder, "print.pdf");
            Assert.That(openEvent.Controller.PrintCourses(new RasterPdfPrintTarget(printed), new CoursePrintSettings { CourseIds = courseIds, AllCourses = false, Presentation = presentation }), Is.True);
            AssertHasInks(ReadRaster(printed), inks, "the raster of the print");

            using (RecordingPrintTarget recording = new RecordingPrintTarget()) {
                Assert.That(openEvent.Controller.PreviewCoursePdfPages(recording, new CoursePdfSettings { CourseIds = courseIds, AllCourses = false, Presentation = presentation, outputDirectory = CreateFolder("pdf") }), Is.True);
                AssertHasInks(OutputColors.DrawPreview(recording, Shown.ColorConverter), inks, "the preview of the PDF");
            }

            if (presentation.Colorants != PresentationColorants.SpotColors) {
                Assert.That(openEvent.Controller.CreateCourseSvgs(new CourseSvgSettings { CourseIds = courseIds, AllCourses = false, Presentation = presentation, outputDirectory = CreateFolder("svg") }), Is.True);
                XElement svg = XElement.Load(Directory.GetFiles(CreateFolder("svg")).Single());
                Assert.That(StripedMap.ReadInksOfSvg(svg, MapWithInks).Zip(inks).All(pair => OutputColors.IsWithinALevel(pair.First.Rgb, pair.Second)), Is.True, "the SVG");
            }
        }

        /// <summary>
        /// A TIFF has the depth reduction methods of the end product that the map view shows, when NotPurplePen makes its dots, and
        /// otherwise those that the user has given to Screened Laser Printing.
        /// </summary>
        [Test]
        public void TiffHasTheMethodsOfTheEndProduct()
        {
            MapPresentation screened = MapPresentation.ScreenedLaserPrinting with { DepthReductionMethods = MakeMethods(InkUse.Areas) };
            MapPresentation shown = MapPresentation.ScreenedLaserPrinting with { Id = null, Name = "Evening map", DepthReductionMethods = MakeMethods(InkUse.Lines) };
            Show(MapPresentation.Display, "Course 1");
            Assert.That(PresentationOfTiff().DepthReductionMethods, Is.EqualTo(DepthReductionMethods.None));

            MapPresentations presentations = MapPresentations.ReadFrom(UserSettings.Current);
            presentations.Save(screened);
            presentations.WriteTo(UserSettings.Current);
            Assert.That(PresentationOfTiff(), Is.EqualTo(screened with { Id = null }));

            Show(shown, "Course 1");
            Assert.That(PresentationOfTiff(), Is.EqualTo(shown));

            static DepthReductionMethods MakeMethods(InkUse use)
            {
                return new DepthReductionMethods(new Dictionary<InkUse, DepthReductionMethod> { { use, ThresholdMethod.AmScreen("Fine", 150, 45, SpotFunction.Euclidean) } }, null);
            }

            MapPresentation PresentationOfTiff()
            {
                PrintAndExportRequest request = new PrintAndExportRequest {
                    Content = PrintContent.Courses,
                    Courses = CourseSelection.Of(openEvent.Controller.GetEventDB(), new[] { openEvent.FindCourse("Course 1") }),
                    Destination = PrintDestination.OfFiles(PrintFormat.SeparatedTiff).Id,
                    Route = "separated-tiff-file",
                };
                return ((BitmapCreationSettings)openEvent.CreateRunner().CreateExecutor(request).ClassSettings).Presentation;
            }
        }

        private MapDisplay Shown => openEvent.ViewModel.MapDisplay!;

        // Shows an end product of a course in the map view, at full intensity, in high quality and without the outline of the print
        // area, which the exports do not have.
        // presentation: the end product.
        // course: the name of the course.
        private MapDisplay Show(MapPresentation presentation, string course)
        {
            openEvent.Controller.SelectTab(Array.IndexOf(openEvent.Controller.GetTabNames(), course));
            openEvent.ViewModel.SelectEndProductCommand.Execute(presentation);
            openEvent.ViewModel.UpdateStateOnIdle();
            Shown.MapIntensity = 1;
            Shown.AntiAlias = true;
            Shown.SetPrintArea(null);
            return Shown;
        }

        // Draws a map display into an image, and returns the pixels.
        // mapToPixels: takes the map to the pixels.
        // size: the size of the image.
        private static SKColor[] Draw(MapDisplay view, Matrix mapToPixels, SKSizeI size)
        {
            using IGraphicsBitmap bitmap = Services.BitmapLoader.CreateEmptyBitmap(size.Width, size.Height);
            view.Draw(bitmap, mapToPixels);
            SKColor[] pixels = new SKColor[size.Width * size.Height];
            byte[] row = new byte[3 * size.Width];
            for (int y = 0; y < size.Height; ++y) {
                bitmap.CopyRowRgb(y, row);
                for (int x = 0; x < size.Width; ++x)
                    pixels[y * size.Width + x] = new SKColor(row[3 * x], row[3 * x + 1], row[3 * x + 2]);
            }
            return pixels;
        }

        // Reads the pixels of the raster that is the only content of a printed page.
        // path: the path of the PDF.
        private static SKColor[] ReadRaster(string path)
        {
            using PdfDocument pdf = PdfReader.Open(path, PdfDocumentOpenMode.Import);
            byte[] rgb = pdf.Pages[0].Resources.Elements.GetDictionary("/XObject")!.Elements.GetDictionary("/Image")!.Stream!.UnfilteredValue;
            return Enumerable.Range(0, rgb.Length / 3).Select(pixel => new SKColor(rgb[3 * pixel], rgb[3 * pixel + 1], rgb[3 * pixel + 2])).ToArray();
        }

        // Checks that the stripes of a page, which have its most frequent colors beside the paper, have the inks of the map view.
        // pixels: the pixels of the page.
        // inks: the inks.
        // page: what has the page.
        private static void AssertHasInks(SKColor[] pixels, SKColor[] inks, string page)
        {
            SKColor[] distinctInks = inks.Distinct().ToArray();
            SKColor[] stripes = pixels.Where(pixel => pixel != SKColors.White).GroupBy(pixel => pixel).OrderByDescending(group => group.Count()).Take(distinctInks.Length).Select(group => group.Key).ToArray();
            Assert.That(distinctInks.Where(ink => !stripes.Any(stripe => OutputColors.IsWithinALevel(stripe, ink))), Is.Empty, page + " has " + string.Join(", ", stripes));
        }

        private string CreateFolder(string name)
        {
            return Directory.CreateDirectory(Path.Combine(openEvent.Folder, name)).FullName;
        }
    }
}
