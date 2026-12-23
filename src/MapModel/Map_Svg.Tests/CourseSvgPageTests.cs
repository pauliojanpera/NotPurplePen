using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;
using SkiaSharp;

namespace Map_Svg.Tests
{
    // Draws pages of the SVG export of the reference events in Chromium and compares each with the page as the
    // application draws it with the Skia target, within the pixel tolerance of the rendering comparison (F-1): each
    // exported page draws as the application draws it. A page is drawn whole, its paper filling the image, at a
    // resolution at which every page of the reference events, on Letter or Tabloid paper, is a whole number of pixels
    // across and down. The culture and the measurement system are fixed, as the baseline tests fix them.
    //
    // A page goes to the loop's results named page-<name>, as the comparison names its cases. Its SVG goes under svg/
    // and its measurements under measurements/ in every run. Its images go there only when it falls outside the
    // tolerance, as the comparison keeps a case's: Chromium's image under renderings/ and the image of the pixels
    // outside the tolerance under differences/, and the page as the application draws it under course-pages/, as
    // nothing else holds it: unlike a case's reference, it is drawn anew in every run and recorded nowhere. The
    // directory of renderings, when there is one, keeps Chromium's image and the application's of every page, under
    // renderings/ and course-pages/, as the gallery needs them, and its course-pages/ serves as the reference folder of
    // the gallery's tools.
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US"), UsMeasurementSystem]
    public class CourseSvgPageTests
    {
        // The resolution pages are drawn at, in pixels to the inch. At 100, the smallest text of the reference pages,
        // the 2.3 mm Arial of printarea2's legend, which the tests draw in Liberation Sans, has stems 0.8 pixels wide,
        // and its i and l stand 2 pixels apart. A stem across two columns of pixels shades both alike, Chromium at 153
        // to 157 and Skia at 183 to 186, as Chromium shades glyphs darker (T-10), so two such stems side by side, as in
        // "il" and "ll", make a band four pixels wide of one shade, with no edge within the tolerance's reach, which the
        // tolerance holds as the inside of a shape: 34 pixels lie outside it, by up to 26 levels. At 150 and at 200,
        // each of the 20 pages of the seven reference events draws within it.
        internal const float PixelsPerInch = 150;

        // The page with an image whose colours the application converts from a color profile.
        private const string PageWithConvertedColors = "JpegData-Photos";

        // The pages compared, each with its name, its event's file, the kind of map the event is drawn on, the courses
        // exported, whether the course is drawn in upper and lower purple, the file the page is written in, and whether
        // the presentation turns a wide page; and what it covers.
        internal static readonly TestCaseData[] Pages = {
            // An OpenMapper map.
            Page("printarea2-Course1", "modes/printarea2.ppen", MapType.OCAD, new int[] { 1 }, false, "Course 1.svg"),
            // An OCAD map with area patterns, multi-colored point symbols and text along lines.
            Page("MadronaPermanent11-Course1", "controller/Madrona Permanent11.ppen", MapType.OCAD, new int[] { 1 }, false, "Course 1.svg"),
            // A bitmap map.
            Page("LincolnPark-Short", "controller/Lincoln Park.ppen", MapType.Bitmap, new int[] { 1 }, false, "Short.svg"),
            // A JPEG map and JPEG images, each written as its data where the browsers draw that as the application draws
            // the image, and encoded anew where they would draw it turned, or where the application converts its colours (B-3).
            Page(PageWithConvertedColors, "svg_jpeg/JPEG data.ppen", MapType.Bitmap, new int[] { 1 }, false, "Photos.svg"),
            // The map in two parts, with the course's lower layer between them.
            Page("OverprintTestLowerPurple-Course12", "courseprinting/Overprint test.ppen", MapType.OCAD, new int[] { 1 }, true, "Course 12.svg"),
            // A part of a course with map exchanges, with no map.
            Page("mapexchange1-Course5-2", "controller/mapexchange1.ppen", MapType.None, new int[] { 6 }, false, "Course 5-2.svg"),
            // A georeferenced map, its page of all controls.
            Page("testproj2-AllControls", "gpx/testproj2.ppen", MapType.OCAD, new int[] { 0 }, false, "All controls.svg"),
            // The first page, which is wide, turned a quarter turn clockwise to portrait by the presentation.
            Page("printarea2-Course1-turned", "modes/printarea2.ppen", MapType.OCAD, new int[] { 1 }, false, "Course 1.svg", true),
        };

        // A page to compare, as a test case named by its name.
        // name: the name.
        // eventFile: the event's file, among the application's test files.
        // mapType: the kind of map the event is drawn on.
        // courses: the ids of the courses to export, 0 for the page of all controls.
        // lowerPurpleLayer: whether to draw the course in upper and lower purple.
        // file: the name of the file the page is written in.
        // turnsWidePage: whether the presentation turns a page that is wider than it is tall to portrait.
        private static TestCaseData Page(string name, string eventFile, MapType mapType, int[] courses, bool lowerPurpleLayer, string file, bool turnsWidePage = false)
        {
            return new TestCaseData(name, eventFile, mapType, courses, lowerPurpleLayer, file, turnsWidePage).SetName(name);
        }

        // Export a page of an event, render its file in Chromium, and compare the image with the page as the
        // application draws it with the Skia target. The images go to the loop's results only when they differ beyond
        // the tolerance, unless the images of every page are kept.
        // name: the name of the page.
        // eventFile: the event's file, among the application's test files.
        // mapType: the kind of map the event is drawn on.
        // courses: the ids of the courses to export, 0 for the page of all controls.
        // lowerPurpleLayer: whether to draw the course in upper and lower purple.
        // file: the name of the file the page is written in.
        // turnsWidePage: whether the presentation turns a page that is wider than it is tall to portrait.
        [TestCaseSource(nameof(Pages))]
        public async Task AnExportedPageDrawsAsTheApplicationDrawsIt(string name, string eventFile, MapType mapType, int[] courses, bool lowerPurpleLayer, string file, bool turnsWidePage)
        {
            CourseExport.LoadedEvent loadedEvent = await CourseExport.LoadAsync(eventFile, mapType, lowerPurpleLayer);
            CourseSvgSettings settings = CourseExport.Export(loadedEvent, "pages/" + name, courses.Select(id => new Id<Course>(id)).ToArray(), turnsWidePage: turnsWidePage);
            ExportedPage page = ExportedPage.LayOut(loadedEvent, settings).Single(candidate => Path.GetFileName(candidate.FileName) == file);
            Assert.AreEqual(turnsWidePage, page.Page.isTurned, "the page is turned");

            string caseName = "page-" + name;
            string document = File.ReadAllText(page.FileName);
            string svgPath = LoopResults.SaveSvg(caseName, document);
            Size pixelSize = page.PixelSizeAt(PixelsPerInch);
            using (SKBitmap reference = page.RenderReference(loadedEvent, settings, pixelSize))
            using (SKBitmap rendering = await BrowserRenderer.RenderAsync(svgPath, pixelSize)) {
                // Beyond the tolerance, the comparison has saved Chromium's image and the difference image.
                PixelTolerance tolerance = DrawsText(document) ? PixelTolerance.Text : PixelTolerance.Default;
                string difference = ImageComparison.DescribeDifference(caseName, reference, rendering, (name == PageWithConvertedColors) ? tolerance.WithLossOfJpegEncoding() : tolerance);
                LoopResults.KeepRendering(Path.Combine("course-pages", caseName + ".png"), reference);
                if (difference != null) {
                    LoopResults.SaveImage(Path.Combine("course-pages", caseName + ".png"), reference);
                    Assert.Fail(difference + " The page as the application draws it is course-pages/" + caseName + ".png.");
                }
            }
        }

        // Whether a document draws text, and is compared within the tolerance for text, as Chromium shades glyphs
        // otherwise than Skia does: every page with a control number does.
        // document: the text of the document.
        internal static bool DrawsText(string document)
        {
            return document.Contains("<text", System.StringComparison.Ordinal);
        }
    }
}
