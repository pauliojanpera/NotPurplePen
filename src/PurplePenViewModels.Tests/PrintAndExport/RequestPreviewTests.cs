// RequestPreviewTests.cs
//
// Tests of the previews of the requests: the pages of each route that has pages, against the files that the same request writes.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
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
    /// Draws the pages of previews, as a view shows them. Course 1 has a tall page and Course 2 a wide one, Exchg has a map exchange, and the
    /// relay has variations. ScreenedViewTests compares the bits of the page of a TIFF with those of the TIFF.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class RequestPreviewTests
    {
        private const float Dpi = 100;      // The resolution of the exported images.

        private OpenEvent openEvent = null!;

        /// <summary>Opens the event.</summary>
        [OneTimeSetUp]
        public async Task OpenTheEvent()
        {
            openEvent = await OpenEvent.OpenAsync(new StandInPrinting(printUsingPdf: true));
        }

        /// <summary>Closes the event.</summary>
        [OneTimeTearDown]
        public void CloseTheEvent()
        {
            openEvent.Dispose();
        }

        // The routes, each with its content.
        private static IEnumerable<TestCaseData> SelectRoutes(bool hasPreview) =>
            from template in PrintRoute.All
            where template.HasPreview == hasPreview
            select new TestCaseData(template.Contents[0], template.Format).SetArgDisplayNames(template.Contents[0].ToString(), template.Format.ToString());

        private static IEnumerable<TestCaseData> RoutesWithPages => SelectRoutes(hasPreview: true);
        private static IEnumerable<TestCaseData> RoutesWithoutPages => SelectRoutes(hasPreview: false);

        /// <summary>
        /// Each route that has pages draws them, and a page of a course names the course with its variation and its part. The pages come in the
        /// order of the courses.
        /// </summary>
        /// <param name="content">The content.</param>
        /// <param name="format">The format.</param>
        [TestCaseSource(nameof(RoutesWithPages))]
        public void PagesOfTheRouteNameTheirCourses(PrintContent content, PrintFormat format)
        {
            EventDB eventDB = openEvent.Controller.GetEventDB();
            Id<Course>[] courses = { openEvent.FindCourse("Course 1"), openEvent.FindCourse("Exchg"), FindRelay() };
            PrintAndExportRequest request = CreateRequest(format, content: content);
            request.Courses = CourseSelection.Of(eventDB, courses);

            using RequestPreview preview = CreatePreview(request);
            Assert.That(preview.Pages.Select(page => page.PageNumber), Is.EqualTo(Enumerable.Range(1, preview.Pages.Count)));
            foreach (PreviewPage page in preview.Pages) {
                using SKBitmap image = DrawPage(page, preview.ColorConverter, 20);
                Assert.That(image.Pixels.Distinct().Count(), Is.GreaterThan(1), "page " + page.PageNumber + " has something");
            }

            CourseDesignator?[] shown = preview.Pages.Select(page => page.CourseDesignator).ToArray();
            if (content != PrintContent.CoursesAndMap) {
                Assert.That(shown, Is.Not.Empty.And.All.Null);
                return;
            }
            CourseDesignator[] variations = QueryEvent.EnumerateCourseDesignators(eventDB, courses[2..], new Dictionary<Id<Course>, VariationChoices>(), true).ToArray();
            Assert.That(variations, Has.Length.GreaterThan(1));
            Assert.That(shown, Is.EqualTo(new[] { new CourseDesignator(courses[0]), new CourseDesignator(courses[1], 0), new CourseDesignator(courses[1], 1) }.Concat(variations)));
        }

        /// <summary>A route that writes the data of the courses has no preview, and tells it.</summary>
        /// <param name="content">The content.</param>
        /// <param name="format">The format.</param>
        [TestCaseSource(nameof(RoutesWithoutPages))]
        public void RouteOfDataHasNoPreview(PrintContent content, PrintFormat format)
        {
            using RequestPreview preview = openEvent.CreateRunner().CreatePreview(CreateRequest(format, content: content));
            Assert.That(preview.Error, Is.InstanceOf<NotSupportedException>());
            Assert.That(preview.Pages, Is.Empty);
        }

        /// <summary>
        /// The page of an image for a display or for a printing press has the size and the pixels of the exported image, turned when the export turns it: at the
        /// resolution of the image, and magnified, where the view shows the pixels of the image. ProofTests has the images that a printer prints.
        /// </summary>
        /// <param name="course">The name of the course.</param>
        /// <param name="turnsWidePage">Whether the export turns a wide page.</param>
        /// <param name="isOnDisplay">Whether the image is for a display, whose colors differ from those of the plate printing.</param>
        [TestCase("Course 1", true, false)]
        [TestCase("Course 2", false, false)]
        [TestCase("Course 2", true, false)]
        [TestCase("Course 2", true, true)]
        public async Task PageOfAnImageHasItsPixels(string course, bool turnsWidePage, bool isOnDisplay)
        {
            PrintAndExportRequest request = openEvent.CreateRequest(PrintFormat.Png, isOnDisplay ? MapPresentation.Display : MapPresentation.PlatePrinting, new RouteSettings { ImageResolution = Dpi, TurnsWidePage = turnsWidePage }, course,
                                                                    device: isOnDisplay ? PresentationDevice.Display : PresentationDevice.PrintingPress);
            using SKBitmap file = SKBitmap.Decode((await openEvent.RunAsync(request)).Single());
            using RequestPreview preview = CreatePreview(request);
            PreviewPage page = preview.Pages.Single();
            Assert.That(file.Width > file.Height, Is.EqualTo(course == "Course 2" && !turnsWidePage));

            using SKBitmap image = DrawPage(page, preview.ColorConverter, Dpi);
            Assert.That(image.Info.Size, Is.EqualTo(file.Info.Size));
            Assert.That(CountDifferentPixels(image, file.GetPixel), Is.Zero);

            // The drawing of a part of the image cuts the lines at its border, which moves a few of the edges by a part of a pixel.
            const int magnification = 4, side = 200, clearDifference = 24;
            SKPointI corner = new SKPointI(file.Width / 2 - 30, file.Height / 2 - 40);
            using SKBitmap magnified = Draw(page, preview.ColorConverter, new RectangleF(corner.X, corner.Y, side, side), magnification * Dpi);
            Assert.That(magnified.Info.Size, Is.EqualTo(new SKSizeI(magnification * side, magnification * side)));
            Assert.That(CountDifferentPixels(magnified, (x, y) => file.GetPixel(corner.X + x / magnification, corner.Y + y / magnification), clearDifference), Is.LessThan(0.001 * magnified.Width * magnified.Height));
        }

        /// <summary>
        /// The pages of the SVG are those that its files have, in their order and in their sizes, also when a large print area is divided into pages
        /// and a wide page is turned. The preview of the PDF has the same pages.
        /// </summary>
        /// <param name="division">The division of the pages into files.</param>
        /// <param name="cropsLargePrintArea">Whether a large print area is cropped to its page.</param>
        /// <param name="turnsWidePage">Whether a wide page is turned to portrait.</param>
        [TestCase(CoursePdfSettings.PdfFileCreation.SingleFile, true, false)]
        [TestCase(CoursePdfSettings.PdfFileCreation.FilePerCourse, false, true)]
        [TestCase(CoursePdfSettings.PdfFileCreation.FilePerCoursePart, false, false)]
        public async Task PagesOfTheSvgAreThoseOfItsFiles(CoursePdfSettings.PdfFileCreation division, bool cropsLargePrintArea, bool turnsWidePage)
        {
            RouteSettings settings = new RouteSettings { FileDivision = division, CropsLargePrintArea = cropsLargePrintArea, TurnsWidePage = turnsWidePage };
            Id<Course>[] courses = { openEvent.FindCourse("Course 2"), openEvent.FindCourse("Exchg") };
            SetSmallPage(openEvent, courses[0]);
            PrintAndExportRequest request = CreateRequest(PrintFormat.Svg, settings), ofPdf = CreateRequest(PrintFormat.Pdf, settings);
            request.Courses = ofPdf.Courses = CourseSelection.Of(openEvent.Controller.GetEventDB(), courses);

            openEvent.DeleteWrittenFiles();
            List<(float Width, float Height)> pagesOfFiles = (await openEvent.RunAsync(request)).SelectMany(ReadPagesOfSvg).ToList();
            using RequestPreview preview = CreatePreview(request), previewOfPdf = CreatePreview(ofPdf);
            Assert.That(preview.Pages.Count(page => page.CourseDesignator.CourseId == courses[0]), cropsLargePrintArea ? Is.EqualTo(1) : Is.GreaterThan(1));
            Assert.That(preview.Pages.Select(GetSizeInMillimeters), Is.EqualTo(pagesOfFiles).Using<(float Width, float Height)>((size, other) => Math.Abs(size.Width - other.Width) < 0.01 && Math.Abs(size.Height - other.Height) < 0.01));
            Assert.That(preview.Pages.Any(page => page.PaperSize.Landscape), Is.EqualTo(!turnsWidePage));

            foreach ((PreviewPage page, PreviewPage pageOfPdf) in preview.Pages.Zip(previewOfPdf.Pages)) {
                Assert.That(page.CourseDesignator, Is.EqualTo(pageOfPdf.CourseDesignator));
                using SKBitmap image = DrawPage(page, preview.ColorConverter, 50), ofThePdf = DrawPage(pageOfPdf, previewOfPdf.ColorConverter, 50);
                Assert.That(CountDifferentPixels(image, ofThePdf.GetPixel), Is.Zero);
            }

            static (float, float) GetSizeInMillimeters(PreviewPage page) => (page.PaperSize.SizeInInches.Width * 25.4F, page.PaperSize.SizeInInches.Height * 25.4F);
        }

        /// <summary>
        /// A view that shows a part of a page draws that part as the whole page has it, on each route of the courses, also with the dots of the
        /// device and those of NotPurplePen. A view can show more than the page, and it can end the drawing.
        /// </summary>
        /// <param name="format">The format of the route.</param>
        /// <param name="look">The preset recipe that has the look, or "display".</param>
        [TestCase(PrintFormat.Raster, "display")]
        [TestCase(PrintFormat.Pdf, "display")]
        [TestCase(PrintFormat.Svg, "display")]
        [TestCase(PrintFormat.Png, "display")]
        [TestCase(PrintFormat.Png, Recipe.ProcessTonesId)]
        [TestCase(PrintFormat.SeparatedTiff, Recipe.ScreenedLaserPrintingId)]
        public void ViewShowsAPartOfThePage(PrintFormat format, string look)
        {
            const float viewDpi = 60;       // An image has finer pixels.
            using RequestPreview preview = CreatePreview(openEvent.CreateRequest(format, OpenEvent.FindLook(look)));
            PreviewPage page = preview.Pages.Single();
            using SKBitmap whole = DrawPage(page, preview.ColorConverter, viewDpi);
            SKPointI corner = new SKPointI(-20, -30), size = new SKPointI(whole.Width / 2, whole.Height / 2);
            using SKBitmap part = Draw(page, preview.ColorConverter, new RectangleF(corner.X * 100 / viewDpi, corner.Y * 100 / viewDpi, size.X * 100 / viewDpi, size.Y * 100 / viewDpi), viewDpi);
            int different = CountDifferentPixels(part, (x, y) => (x + corner.X < 0 || y + corner.Y < 0) ? SKColors.White : whole.GetPixel(x + corner.X, y + corner.Y));
            Assert.That(different, Is.LessThan(0.01 * part.Width * part.Height), "a line that the border of the drawing cuts can have other edges");

            using CancellationTokenSource ended = new CancellationTokenSource();
            ended.Cancel();
            Assert.That(() => Draw(page, preview.ColorConverter, new RectangleF(new PointF(), page.PaperSize.SizeInHundreths), viewDpi, ended.Token), Throws.InstanceOf<OperationCanceledException>());
        }

        /// <summary>
        /// The preview of a request that cannot be drawn tells why. What prevents only its files does not prevent the preview.
        /// </summary>
        [Test]
        public void PreviewTellsWhyTheRequestCannotBeDrawn()
        {
            PrintAndExportRunner runner = openEvent.CreateRunner();
            PrintAndExportRequest request = CreateRequest(PrintFormat.Pdf, new RouteSettings { OutputFolder = new OutputFolder(BaseFolder.Other, "no absolute path") });
            Assert.That(runner.Check(request).Single().IsObstacle, Is.True);
            CreatePreview(request).Dispose();

            string missingAnswers = string.Format(MiscText.MapColorsAreNotIdentified, openEvent.Controller.GetMapColorsToIdentify().Count);
            foreach ((MapPresentation presentation, PresentationDevice device, string obstacle) in new[] {
                (MapPresentation.ProcessTones with { MapColors = PresentationMapColors.IofColors }, PresentationDevice.Printer, missingAnswers), (MapPresentation.ScreenedLaserPrinting, PresentationDevice.Printer, MiscText.FormatCannotHaveTheLook),
                (MapPresentation.ProcessTones, PresentationDevice.Display, MiscText.FormatCannotHaveTheLook),
            }) {
                (request.Presentation, request.PresentationDevice) = (presentation, device);
                using RequestPreview preview = runner.CreatePreview(request);
                Assert.That(preview.Pages, Is.Empty);
                Assert.That((preview.Error.Message, runner.Check(request).First(finding => finding.IsObstacle).Message), Is.EqualTo((obstacle, obstacle)));
            }
        }

        private Id<Course> FindRelay()
        {
            EventDB eventDB = openEvent.Controller.GetEventDB();
            return eventDB.AllCourseIds.First(id => QueryEvent.HasVariations(eventDB, id));
        }

        // Creates a request, whose presentation the route can draw. That of a display has no dots, so its pages are soon drawn.
        private PrintAndExportRequest CreateRequest(PrintFormat format, RouteSettings? settings = null, string course = "Course 1", PrintContent content = PrintContent.CoursesAndMap)
        {
            return openEvent.CreateRequest(format, (format == PrintFormat.SeparatedTiff) ? MapPresentation.ScreenedLaserPrinting : MapPresentation.Display, settings, course, content);
        }

        private RequestPreview CreatePreview(PrintAndExportRequest request)
        {
            RequestPreview preview = openEvent.CreateRunner().CreatePreview(request);
            Assert.That(preview.Error, Is.Null);
            return preview;
        }

        // Gives a course a wide page of A5 without margins. Its print area stays, and is larger than the page.
        internal static void SetSmallPage(OpenEvent openEvent, Id<Course> course)
        {
            SetWidePage(openEvent, course, 827, 583, openEvent.Controller.GetCurrentPrintAreaRectangle(new CourseDesignator(course)));
        }

        // Gives a course a wide page without margins, and a print area.
        // width, height: the size of the page, in hundredths of an inch.
        // printArea: the print area, on the map.
        internal static void SetWidePage(OpenEvent openEvent, Id<Course> course, int width, int height, RectangleF printArea)
        {
            openEvent.Controller.GetUndoMgr().BeginCommand(1, "Set the page");
            ChangeEvent.ChangePrintArea(openEvent.Controller.GetEventDB(), new CourseDesignator(course), false, new PrintArea(false, false, printArea) {
                pageWidth = height, pageHeight = width, pageMargins = 0, pageLandscape = true,
            });
            openEvent.Controller.GetUndoMgr().EndCommand(1);
        }

        // Reads the sizes of the pages of an SVG file, in millimeters, in their order.
        private static IEnumerable<(float Width, float Height)> ReadPagesOfSvg(string file)
        {
            XNamespace inkscape = "http://www.inkscape.org/namespaces/inkscape";
            XElement svg = XElement.Load(file);
            XElement[] pages = svg.Descendants(inkscape + "page").ToArray();
            return (pages.Length > 0) ? pages.Select(ReadSize) : new[] { ReadSize(svg) };

            static (float, float) ReadSize(XElement element) => (ReadLength(element, "width"), ReadLength(element, "height"));
            static float ReadLength(XElement element, string name) => float.Parse(element.Attribute(name)!.Value.Replace("mm", ""), CultureInfo.InvariantCulture);
        }

        // Draws a whole page as a view shows it.
        internal static SKBitmap DrawPage(PreviewPage page, IColorConverter colorConverter, float dpi)
        {
            return Draw(page, colorConverter, new RectangleF(new PointF(), page.PaperSize.SizeInHundreths), dpi);
        }

        // Draws an area of a page as a view shows it.
        // area: the area, in hundredths of an inch.
        // dpi: the pixels of the view to an inch.
        internal static SKBitmap Draw(PreviewPage page, IColorConverter colorConverter, RectangleF area, float dpi, CancellationToken cancellationToken = default)
        {
            SKBitmap image = new SKBitmap((int)Math.Round(area.Width * dpi / 100), (int)Math.Round(area.Height * dpi / 100));
            using SKCanvas canvas = new SKCanvas(image);
            canvas.Clear(SKColors.White);
            canvas.Scale(dpi / 100);
            canvas.Translate(-area.Left, -area.Top);
            using Skia_GraphicsTarget target = new Skia_GraphicsTarget(canvas, ownCanvas: false, colorConverter);
            page.Draw(target, area, 100 / dpi, cancellationToken);
            return image;
        }

        // Counts the pixels of an image that differ from those that they are to be.
        // getExpected: gives the color of the pixel in a column and a row.
        // levels: the levels by which a component can differ.
        internal static int CountDifferentPixels(SKBitmap image, Func<int, int, SKColor> getExpected, int levels = 0)
        {
            SKColor[] pixels = image.Pixels;
            return Enumerable.Range(0, pixels.Length).Count(index => !OutputColors.IsWithin(levels, pixels[index], getExpected(index % image.Width, index / image.Width)));
        }
    }
}
