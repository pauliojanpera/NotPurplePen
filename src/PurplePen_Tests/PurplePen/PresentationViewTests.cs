using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;
using TestingUtils;

namespace PurplePen.Tests
{
    // The map view of the presentations that stand for the views that the View menu had before them: Display for Palette Color Order, Plate
    // Printing, Process Tones for Publishing: PDF, and Screened Laser Printing. The baselines are the drawings of the code that had these views.
    [TestClass]
    public class PresentationViewTests: TestFixtureBase
    {
        [DataTestMethod]
        [DataRow("display")]
        [DataRow("plate-printing")]
        [DataRow("process-tones")]
        [DataRow("screened-laser-printing")]
        public async Task PresentationShowsAsItsFormerView(string id)
        {
            // An event on a Mapper map with spot colorants, from which the purple of the courses comes.
            TestUI ui = TestUI.Create();
            Assert.IsTrue(await ui.controller.LoadInitialFile(TestUtil.GetTestFile("courseprinting\\Lord Hill Feb 2024 - Final.ppen"), true), ui.output.ToString());
            ui.controller.SelectTab(1);
            MapDisplay view = ui.controller.MapDisplay;
            MapPresentation[] presentations = {
                MapPresentation.Display, MapPresentation.PlatePrinting, MapPresentation.ProcessTones, MapPresentation.ScreenedLaserPrinting
            };
            ui.controller.ShowPresentation(presentations.Single(presentation => presentation.Id == id), DeviceProfile.Default);
            view.SetCourse(ui.controller.GetCourseLayout());

            // The page as the map view first shows it, and a detail in which a sample of the target device is larger than a pixel.
            RectangleF page = ui.controller.GetCurrentPrintAreaRectangle(PrintAreaKind.OnePart);
            view.MapIntensity = 0.7F;
            view.AntiAlias = false;
            AssertShows(view, page, 400, id.Replace('-', '_') + "_page");
            view.MapIntensity = 1;
            view.AntiAlias = true;
            AssertShows(view, new RectangleF(page.Left + page.Width / 2, page.Top + page.Height / 2, 12, 9), 600, id.Replace('-', '_') + "_detail");
        }

        // Draw an area of the map view, and compare it with its baseline pixel by pixel.
        // area: the area, in map coordinates.
        // width: the width of the drawing, in pixels.
        // baseline: the name of the baseline.
        private static void AssertShows(MapDisplay view, RectangleF area, int width, string baseline)
        {
            SKBitmap drawing = new SKBitmap(width, (int)Math.Round(width * area.Height / area.Width));
            view.Draw(new Skia_Bitmap(drawing), Geometry.CreateInvertedRectangleTransform(area, new RectangleF(0, 0, drawing.Width, drawing.Height)));
            BitmapTestUtil.CheckBitmapsBase(drawing, "mapdisplay\\" + baseline);
        }
    }
}
