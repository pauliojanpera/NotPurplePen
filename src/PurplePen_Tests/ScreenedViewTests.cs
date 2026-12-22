#if TEST

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using TestingUtils;

namespace PurplePen.Tests
{
    // The screened view of the map display (MapDisplay.ScreenedView), which shows the bits that a target device gets when it
    // prints a page. The page is a part of the print area of course 1 of the event of the image export's tests, whose
    // palette colors have an AM screen of their own.
    [TestClass]
    public class ScreenedViewTests: TestFixtureBase
    {
        private Controller controller;
        private MapDisplay display;
        private RectangleF page;
        private float scaleRatio;
        private DepthReductionMethods methods;

        [TestInitialize]
        public async Task Setup()
        {
            TestUI ui = TestUI.Create();
            controller = ui.controller;
            Assert.IsTrue(await controller.LoadInitialFile(TestUtil.GetTestFile("bitmapcreate\\GRC.ppen"), true), ui.output.ToString());
            controller.SelectTab(1);
            display = controller.MapDisplay;
            display.SetCourse(controller.GetCourseLayout());

            scaleRatio = 0.8F;
            RectangleF printArea = controller.GetCurrentPrintAreaRectangle(PrintAreaKind.OnePart);
            page = new RectangleF(printArea.X + printArea.Width / 3, printArea.Y + printArea.Height / 3, 60, 40);
            ThresholdMethod screen = ThresholdMethod.AmScreen("Lines", 150, 45, SpotFunction.Euclidean);
            methods = new DepthReductionMethods(controller.GetMapPaletteColors().Where((color, index) => index % 2 == 0)
                .GroupBy(color => (color.name, color.ocadId)).Select(group => new PaletteColorMethod(group.Key.name, group.Key.ocadId, screen)), null);
        }

        // On the grid of the TIFF of the image export, the view shows the bits of the TIFF of the same page: in a magnified
        // view, the pixel in the middle of each sample has the color of its bits. A device with one colorant shows its bits
        // also below black. The areas are in the middle of the page and over its top left corner.
        [TestMethod]
        public void ViewShowsTheBitsOfTheTiff()
        {
            string fileName = Path.Combine(Path.GetTempPath(), "screened-view-" + Environment.ProcessId + ".tif");
            CreateTiffTests.ReadTiff tiff;
            try {
                new ExportBitmap(display.CloneToFullIntensity()).CreateSeparatedTiff(fileName, page, null, scaleRatio, false, display.GetDepthReductionMethodSource(methods));
                tiff = CreateTiffTests.ReadTiff.Read(fileName);
            }
            finally {
                File.Delete(fileName);
            }

            List<Colorant[]> colorantsOfDevices = Colorant.ProcessColorants.Select(colorant => new[] { colorant }).ToList();
            colorantsOfDevices.Add(Colorant.ProcessColorants.ToArray());
            foreach (Rectangle samples in new[] { new Rectangle(1201, 333, 500, 200), new Rectangle(-150, -60, 400, 160) }) {
                foreach (Colorant[] colorants in colorantsOfDevices) {
                    byte[] view = DrawView(new DeviceProfile("Device", 1200, 600, colorants), samples, samples.Width * 3, samples.Height * 6);
                    int[] inked = new int[4];
                    for (int row = Math.Max(0, samples.Top); row < samples.Bottom; ++row) {
                        for (int column = Math.Max(0, samples.Left); column < samples.Right; ++column) {
                            float[] shares = Colorant.ProcessColorants.Select((colorant, plane) => (colorants.Contains(colorant) && tiff.IsInked(plane, column, row)) ? 1F : 0F).ToArray();
                            Color color = SwopColorConverter.Instance.ToColor(CmykColor.FromCmyk(shares[0], shares[1], shares[2], shares[3]));
                            int at = 3 * (((row - samples.Top) * 6 + 3) * samples.Width * 3 + (column - samples.Left) * 3 + 1);
                            if (color.R != view[at] || color.G != view[at + 1] || color.B != view[at + 2])
                                Assert.Fail($"sample ({column}, {row}), {string.Join(" ", colorants.Select(colorant => colorant.Name))}: ({view[at]}, {view[at + 1]}, {view[at + 2]}), not {color}");
                            for (int plane = 0; plane < 4; ++plane)
                                inked[plane] += (int)shares[plane];
                        }
                    }
                    for (int plane = 0; plane < 4; ++plane)
                        Assert.AreEqual(colorants.Contains(Colorant.ProcessColorants[plane]), inked[plane] > 0, "the area has bits of " + Colorant.ProcessColorants[plane]);
                }
            }
        }

        // A view whose pixels cover many samples shows the tone of the bits: each pixel has the mean light of the pixels of the
        // magnified view that it covers. The edges of the view are as coarse as its input, so they can differ.
        [TestMethod]
        public void ViewOfManySamplesInAPixelShowsTheTone()
        {
            const int across = 40, down = 32, magnifiedPixels = 25;
            Rectangle samples = new Rectangle(1200, 340, across * magnifiedPixels / 2, down * magnifiedPixels / 4);
            byte[] magnified = DrawView(DeviceProfile.Default, samples, across * magnifiedPixels, down * magnifiedPixels);
            byte[] view = DrawView(DeviceProfile.Default, samples, across, down);

            double difference = 0, sum = 0, sumOfMagnified = 0;
            for (int y = 0; y < down; ++y) {
                for (int x = 0; x < across; ++x) {
                    for (int component = 0; component < 3; ++component) {
                        double light = 0;
                        for (int j = 0; j < magnifiedPixels; ++j)
                            for (int i = 0; i < magnifiedPixels; ++i)
                                light += ToLight(magnified[3 * ((y * magnifiedPixels + j) * across * magnifiedPixels + x * magnifiedPixels + i) + component]);
                        light /= magnifiedPixels * magnifiedPixels;
                        double lightOfView = ToLight(view[3 * (y * across + x) + component]);
                        difference += Math.Abs(light - lightOfView);
                        sum += lightOfView;
                        sumOfMagnified += light;
                    }
                }
            }
            int count = 3 * across * down;
            Console.WriteLine($"mean light {sum / count:0.0000}, of the magnified view {sumOfMagnified / count:0.0000}, mean difference of a pixel {difference / count:0.0000}");
            Assert.AreEqual(sumOfMagnified / count, sum / count, 0.005, "the mean light");
            Assert.IsTrue(difference / count < 0.03, "the mean difference of a pixel");
        }

        // The view has the resolution of the target device: with 600 × 600 samples to an inch, a magnified view has squares of
        // one color, a combination of the process colorants. The pixels at the edges of a square can show a trace of the next.
        [TestMethod]
        public void ViewHasTheResolutionOfTheTargetDevice()
        {
            const int magnification = 8;
            Rectangle samples = new Rectangle(600, 340, 150, 100);
            byte[] view = DrawView(new DeviceProfile("Device", 600, 600, Colorant.ProcessColorants), samples, samples.Width * magnification, samples.Height * magnification);
            HashSet<int> colors = new HashSet<int>();
            for (int row = 0; row < samples.Height; ++row) {
                for (int column = 0; column < samples.Width; ++column) {
                    List<int> colorsOfSample = new List<int>();
                    for (int y = row * magnification + 1; y < (row + 1) * magnification - 1; ++y) {
                        for (int x = column * magnification + 1; x < (column + 1) * magnification - 1; ++x) {
                            int at = 3 * (y * samples.Width * magnification + x);
                            colorsOfSample.Add(view[at] << 16 | view[at + 1] << 8 | view[at + 2]);
                        }
                    }
                    Assert.AreEqual(1, colorsOfSample.Distinct().Count(), $"the colors of the sample ({column}, {row})");
                    colors.Add(colorsOfSample[0]);
                }
            }
            Assert.IsTrue(colors.Count > 2 && colors.Count <= 16, colors.Count + " colors of the combinations of the process colorants");
        }

        // Drawings that wait for another one go in the order in which a viewer needs them: the visible area, its surroundings
        // and the whole map, also when the whole map is smaller than the visible area. A drawing that waits stops when it is
        // cancelled.
        [TestMethod]
        public void VisibleAreaIsDrawnBeforeItsSurroundingsAndTheWholeMap()
        {
            RectangleF bounds = display.Bounds;
            RectangleF map = RectangleF.Inflate(bounds, bounds.Width, bounds.Height);
            foreach (RectangleF visible in new[] { new RectangleF(page.Location, new SizeF(20, 10)), RectangleF.Inflate(bounds, 20, 30) }) {
                (string name, RectangleF area)[] waiting = {
                    ("whole map", bounds), ("surroundings", RectangleF.Inflate(visible, visible.Width, visible.Height)), ("cancelled", visible), ("visible area", visible)
                };
                display.ScreenedView = new ScreenedView(DeviceProfile.Default, page, scaleRatio, methods);

                // The first drawing goes on until each of the others waits.
                ConcurrentQueue<string> drawn = new ConcurrentQueue<string>();
                using (CountdownEvent othersWait = new CountdownEvent(waiting.Length))
                using (ManualResetEventSlim firstDraws = new ManualResetEventSlim()) {
                    Task first = StartDrawing(map, () => {
                        firstDraws.Set();
                        Assert.IsTrue(othersWait.Wait(30000), "the other drawings wait");
                    }, () => drawn.Enqueue("first"));
                    Assert.IsTrue(firstDraws.Wait(30000), "the first drawing draws");
                    Task[] others = waiting.Select(drawing => StartDrawing(drawing.area, () => {
                        othersWait.Signal();
                        if (drawing.name == "cancelled")
                            throw new OperationCanceledException();
                    }, () => drawn.Enqueue(drawing.name))).ToArray();
                    Assert.ThrowsExactly<AggregateException>(() => Task.WaitAll(others.Append(first).ToArray()));
                    CollectionAssert.AreEqual(waiting.Select(drawing => drawing.name == "cancelled").ToArray(), others.Select(other => other.IsFaulted).ToArray());
                    Assert.IsTrue(first.IsCompletedSuccessfully, first.Exception?.ToString());
                }
                Assert.AreEqual("first, visible area, surroundings, whole map", string.Join(", ", drawn));
            }
        }

        // Start to draw an area of the screened map into a small bitmap, on a thread of its own.
        // area: the area, in map coordinates.
        // onThirdCheck: called when the drawing asks for the third time whether it is to stop. It asks first in the map display
        //   and then each time that it waits, and after its turn has come, as it draws.
        // onDrawn: called when the area is drawn.
        private Task StartDrawing(RectangleF area, Action onThirdCheck, Action onDrawn)
        {
            return Task.Factory.StartNew(() => {
                const int width = 60;
                int height = (int)Math.Round(width * area.Height / area.Width), checks = 0;
                using (IGraphicsBitmap bitmap = Services.BitmapLoader.CreateEmptyBitmap(width, height))
                using (IBitmapGraphicsTarget target = bitmap.GetGraphicsTarget(false, SwopColorConverter.Instance)) {
                    target.PushTransform(Geometry.CreateInvertedRectangleTransform(area, new RectangleF(0, 0, width, height)));
                    display.Draw(target, area, area.Width / width, () => {
                        if (++checks == 3)
                            onThirdCheck();
                    });
                    target.PopTransform();
                }
                onDrawn();
            }, TaskCreationOptions.LongRunning);
        }

        // The map display tells a change of its screened view, and a drawing of it for the printing or an export is not
        // screened and tells its changes to nobody.
        [TestMethod]
        public void MapDisplayTellsAChangeOfItsScreenedView()
        {
            int changes = 0;
            display.Changed += () => ++changes;
            display.ScreenedView = new ScreenedView(DeviceProfile.Default, page, scaleRatio, methods);
            Assert.AreEqual(1, changes);
            display.ScreenedView = new ScreenedView(DeviceProfile.Default, page, scaleRatio, methods);
            Assert.AreEqual(1, changes, "the same view");
            display.ScreenedView = new ScreenedView(DeviceProfile.Default, page, 1, methods);
            Assert.AreEqual(2, changes, "another scale ratio");

            MapDisplay clone = display.CloneToFullIntensity();
            Assert.IsNull(clone.ScreenedView);
            clone.Printing = true;
            clone.AntiAlias = !clone.AntiAlias;
            display.Clone().AntiAlias = !display.AntiAlias;
            Assert.AreEqual(2, changes, "changes of the clones");
        }

        // Draw a view of samples of the page into pixels, as the map viewer draws it. Returns the red, green and blue of each
        // pixel, from the top left.
        // device: the target device.
        // samples: the samples, from the top left corner of the page.
        // width, height: the pixels of the view.
        private byte[] DrawView(DeviceProfile device, Rectangle samples, int width, int height)
        {
            float across = 25.4F / device.SamplesPerInchAcross * scaleRatio, down = 25.4F / device.SamplesPerInchDown * scaleRatio;
            RectangleF area = new RectangleF(page.Left + samples.Left * across, page.Bottom - samples.Bottom * down, samples.Width * across, samples.Height * down);
            display.ScreenedView = new ScreenedView(device, page, scaleRatio, methods);

            byte[] rgb = new byte[3 * width * height], row = new byte[3 * width];
            using (IGraphicsBitmap bitmap = Services.BitmapLoader.CreateEmptyBitmap(width, height)) {
                display.Draw(bitmap, Geometry.CreateInvertedRectangleTransform(area, new RectangleF(0, 0, width, height)));
                for (int y = 0; y < height; ++y) {
                    bitmap.CopyRowRgb(y, row);
                    Array.Copy(row, 0, rgb, y * row.Length, row.Length);
                }
            }
            return rgb;
        }

        // The light of a component of sRGB, from 0 to 1.
        private static double ToLight(byte code)
        {
            double component = code / 255.0;
            return (component <= 0.04045) ? component / 12.92 : Math.Pow((component + 0.055) / 1.055, 2.4);
        }
    }
}

#endif
