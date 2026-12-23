using System.Drawing;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;

namespace PurplePen.Tests
{
    // The colors of the user interface that the map view draws over the map. They are RGB values, and a drawing shows them as the
    // code has them, whatever conversion its CMYK values have.
    [TestClass]
    public class HighlightTests: TestFixtureBase
    {
        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void HighlightShowsTheColorsOfTheCode(bool isOnPaper)
        {
            using (SKBitmap bitmap = new SKBitmap(100, 100)) {
                using (SKCanvas canvas = new SKCanvas(bitmap))
                using (Skia_GraphicsTarget target = new Skia_GraphicsTarget(canvas, false, isOnPaper ? PaperColorConverter.Instance : DisplayColorConverter.Instance)) {
                    canvas.Clear(SKColors.White);
                    new RectangleHighlight(new RectangleF(10, 10, 30, 30)).DrawHighlight(target, new Matrix(), 1);

                    CourseObj rectangle = new RectSpecialCourseObj(SpecialId(1), new CourseAppearance(), false, new SpecialColor(SpecialColor.ColorKind.Black), LineKind.Single, 4, 0, 0, 0, new RectangleF(55, 55, 35, 35));
                    rectangle.DrawHighlight(target, new Matrix(), 1);
                }

                // DarkBlue is 0, 0, 139, and 64 of the 255 steps of it are over white.
                Assert.AreEqual(new SKColor(191, 191, 226), bitmap.GetPixel(25, 25), "the inside of the selected area");
                Assert.AreEqual(ToSkia(Color.Red), bitmap.GetPixel(25, 10), "the edge of the selected area");
                Assert.AreEqual(ToSkia(Color.Blue), bitmap.GetPixel(55, 55), "a handle of the selected object");
                Assert.IsTrue(bitmap.Pixels.Contains(ToSkia(NormalCourseAppearance.highlightColor)), "the selected object");
            }
        }

        private static SKColor ToSkia(Color color)
        {
            return new SKColor(color.R, color.G, color.B);
        }
    }
}
