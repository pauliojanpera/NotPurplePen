#if TEST

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using TestingUtils;

namespace PurplePen.Tests
{
    // The screened view of the map display (PresentationDrawing.ScreenedView), which shows the bits that a target device gets when it
    // prints a page, or its paper. The page is a part of the print area of course 1 of the event of the image export's tests, and the
    // presentation gives its lines and its areas AM screens of their own.
    [TestClass]
    public class ScreenedViewTests: TestFixtureBase
    {
        private TestUI ui;
        private Controller controller;
        private MapDisplay display;
        private RectangleF page;
        private float scaleRatio;
        private DepthReductionMethods methods;

        private static readonly DepthReductionMethods diffusionOfAllUses =
            new DepthReductionMethods(InkUses.All.ToDictionary(use => use, use => (DepthReductionMethod)ModelBasedErrorDiffusion.Instance), null);

        [TestInitialize]
        public async Task Setup()
        {
            ui = TestUI.Create();
            controller = ui.controller;
            Assert.IsTrue(await controller.LoadInitialFile(TestUtil.GetTestFile("bitmapcreate\\GRC.ppen"), true), ui.output.ToString());
            controller.SelectTab(1);
            display = controller.MapDisplay;
            display.SetCourse(controller.GetCourseLayout());

            scaleRatio = 0.8F;
            RectangleF printArea = controller.GetCurrentPrintAreaRectangle(PrintAreaKind.OnePart);
            page = new RectangleF(printArea.X + printArea.Width / 3, printArea.Y + printArea.Height / 3, 60, 40);
            methods = new DepthReductionMethods(new Dictionary<InkUse, DepthReductionMethod> {
                { InkUse.Lines, ThresholdMethod.AmScreen("Lines", 150, 45, SpotFunction.Euclidean) }, { InkUse.Areas, ThresholdMethod.AmScreen("Areas", 75, 30, SpotFunction.Euclidean) },
            }, null);
        }

        // On the grid of the TIFF of the image export, the view shows the bits of the TIFF of the same page: in a magnified
        // view, the pixel in the middle of each sample has the color of its bits. A device with one colorant shows its bits
        // also below black. The areas are in the middle of the page and over its top left corner. With the model-based error
        // diffusion, for all the uses or for two colorants of the points and the areas beside the screens of the others, the
        // dots of a part of the page are those of the page too.
        [TestMethod]
        [DataRow(false, false)]
        [DataRow(true, false)]
        [DataRow(false, true)]
        public void ViewShowsTheBitsOfTheTiff(bool diffusesUses, bool diffusesColorants)
        {
            if (diffusesUses)
                methods = diffusionOfAllUses;
            else if (diffusesColorants)
                methods = new DepthReductionMethods(new Dictionary<InkUse, DepthReductionMethod> { { InkUse.Lines, methods.GetMethodOfUse(InkUse.Lines) } },
                    new[] { Colorant.Magenta, Colorant.Black }.ToDictionary(colorant => colorant, colorant => (DepthReductionMethod)ModelBasedErrorDiffusion.Instance));
            CreateTiffTests.ReadTiff tiff = ExportTiffOfPage();
            foreach (Colorant colorant in Colorant.ProcessColorants)
                AssertViewShowsTheBits(tiff, new DeviceProfile("Device", 1200, 600, new[] { colorant }), colorant);
            AssertViewShowsTheBits(tiff, DeviceProfile.BrotherMfcL9550Cdw, Colorant.ProcessColorants.ToArray());
        }

        // The image export makes the TIFF of a presentation for the target device that it gets, with the bits that the map view shows of
        // the presentation for the same device: also with another resolution than that of the print queue, with a colorant alone, without
        // the base map and without the control descriptions. The magnified view has square pixels, as in the map viewer, at least three to a
        // sample across and down.
        [TestMethod]
        [DataRow(1200, 600, false, true, true)]
        [DataRow(600, 600, false, true, true)]
        [DataRow(600, 1200, true, true, true)]
        [DataRow(600, 300, false, false, true)]
        [DataRow(600, 300, false, true, false)]
        public void ExportHasTheBitsOfTheViewOfTheTargetDevice(int samplesPerInchAcross, int samplesPerInchDown, bool isBlackOnly, bool hasBaseMap, bool hasControlDescriptions)
        {
            const int width = 200, height = 150;
            int pixelsAcross = 3 * Math.Max(1, samplesPerInchDown / samplesPerInchAcross), pixelsDown = 3 * Math.Max(1, samplesPerInchAcross / samplesPerInchDown);
            DeviceProfile device = new DeviceProfile("Device", samplesPerInchAcross, samplesPerInchDown, isBlackOnly ? new[] { Colorant.Black } : Colorant.ProcessColorants);
            MapPresentation presentation = MakePresentation() with { HasBaseMap = hasBaseMap, HasControlDescriptions = hasControlDescriptions };
            controller.ShowPresentation(presentation, device);
            display.SetCourse(controller.GetCourseLayout());

            BitmapCreationSettings settings = new BitmapCreationSettings {
                CourseIds = new[] { CourseId(1) }, AllCourses = false, Presentation = presentation, ExportedBitmapKind = BitmapCreationSettings.BitmapKind.Tiff, TargetDevice = device,
                outputDirectory = Path.Combine(Path.GetTempPath(), "screened-view-" + Guid.NewGuid().ToString("N")),
            };
            Directory.CreateDirectory(settings.outputDirectory);
            CreateTiffTests.ReadTiff tiff;
            try {
                ui.MakeBitmapCreation(settings).CreateBitmaps();
                tiff = CreateTiffTests.ReadTiff.Read(Directory.GetFiles(settings.outputDirectory).Single());
            }
            finally {
                Directory.Delete(settings.outputDirectory, true);
            }
            CollectionAssert.AreEqual(new uint[] { (uint)samplesPerInchAcross, 1, (uint)samplesPerInchDown, 1 }, tiff.Fields[282].Concat(tiff.Fields[283]).ToArray());

            // A magnified view of the samples in the middle of the page, which have the map and the course, and one of those beside the corner of
            // the control descriptions. The pixel in the middle of each sample has the color of its bits.
            ScreenedView view = display.Drawing.ScreenedView;
            float across = 25.4F / samplesPerInchAcross * view.ScaleRatio, down = 25.4F / samplesPerInchDown * view.ScaleRatio;
            PointF descriptions = controller.GetEventDB().AllSpecials.Single(special => special.kind == SpecialKind.Descriptions).locations[0];
            Point corner = new Point((int)((descriptions.X - view.Page.Left) / across), (int)((view.Page.Bottom - descriptions.Y) / down));
            Dictionary<string, int> inked = new Dictionary<string, int>();
            foreach (Rectangle samples in new[] { new Rectangle(tiff.Width / 2, tiff.Height / 2, width, height), new Rectangle(corner.X, corner.Y, width, height) }) {
                byte[] pixels = DrawView(new RectangleF(view.Page.Left + samples.Left * across, view.Page.Bottom - samples.Bottom * down, samples.Width * across, samples.Height * down), width * pixelsAcross, height * pixelsDown);
                string name = (samples.Location == corner) ? "descriptions" : "map";
                inked[name] = 0;
                for (int row = 0; row < height; ++row) {
                    for (int column = 0; column < width; ++column) {
                        float[] shares = Enumerable.Range(0, 4).Select(plane => tiff.IsInked(plane, samples.Left + column, samples.Top + row) ? 1F : 0F).ToArray();
                        Color color = PaperColorConverter.Instance.ToColor(CmykColor.FromCmyk(shares[0], shares[1], shares[2], shares[3]));
                        int at = 3 * ((row * pixelsDown + pixelsDown / 2) * width * pixelsAcross + column * pixelsAcross + pixelsAcross / 2);
                        if (color.R != pixels[at] || color.G != pixels[at + 1] || color.B != pixels[at + 2])
                            Assert.Fail($"sample ({column}, {row}) of the {name}: ({pixels[at]}, {pixels[at + 1]}, {pixels[at + 2]}), not {color}");
                        inked[name] += shares.Count(share => share > 0);
                    }
                }
            }
            Assert.AreEqual(hasBaseMap, inked["map"] > 0, "the samples of the map");
            Assert.IsTrue(inked["descriptions"] > 0 || !hasControlDescriptions, "the samples of the control descriptions");
        }

        // The preview of the TIFF of a course shows the paper on which the device has printed the bits of the TIFF, also when the export turns the
        // wide page of the course: each pixel has the mean light of the part of the paper that it covers, where each colorant covers what its
        // spread model calculates. The areas are in the middle of the page and over its corners. The paper beside the page is white, and the
        // edges of a pixel are as exact as the transformations to the map and back.
        [TestMethod]
        [DataRow(1200, 600, false, 1200, false)]
        [DataRow(1200, 600, true, 1200, false)]
        [DataRow(600, 1200, true, 1200, false)]
        [DataRow(600, 600, true, 2400, false)]
        [DataRow(1200, 2400, false, 2400, false)]
        [DataRow(1200, 600, true, 1200, true)]
        public void PreviewHasThePaperThatTheSpreadModelCalculates(int samplesPerInchAcross, int samplesPerInchDown, bool turnsWidePage, int pixelsPerInch, bool isDiffused)
        {
            if (isDiffused)
                methods = diffusionOfAllUses;
            const int width = 400, height = 260, trace = 3;
            DevicePaper paper = new DevicePaper("Paper", new Dictionary<Colorant, ColorantSpread> {
                { Colorant.Cyan, new ColorantSpread(10, 12) }, { Colorant.Magenta, new ColorantSpread(25, 30) }, { Colorant.Yellow, new ColorantSpread(0, 0) }, { Colorant.Black, new ColorantSpread(6, 45) },
            });
            SetWidePage(CourseId(2));
            BitmapCreationSettings settings = new BitmapCreationSettings {
                CourseIds = new[] { CourseId(2) }, AllCourses = false, Presentation = MakePresentation(), ExportedBitmapKind = BitmapCreationSettings.BitmapKind.Tiff,
                TargetDevice = new DeviceProfile("Device", samplesPerInchAcross, samplesPerInchDown, Colorant.ProcessColorants, paper), PageChoices = new CoursePageChoices { TurnsWidePage = turnsWidePage },
                outputDirectory = Path.Combine(Path.GetTempPath(), "screened-view-" + Guid.NewGuid().ToString("N")),
            };
            Directory.CreateDirectory(settings.outputDirectory);
            CreateTiffTests.ReadTiff tiff;
            PreviewPage previewPage;
            try {
                BitmapCreation creation = ui.MakeBitmapCreation(settings);
                creation.CreateBitmaps();
                tiff = CreateTiffTests.ReadTiff.Read(Directory.GetFiles(settings.outputDirectory).Single());
                previewPage = creation.CreatePreviewPages().Single();
            }
            finally {
                Directory.Delete(settings.outputDirectory, true);
            }
            Assert.AreEqual(!turnsWidePage, tiff.Width * samplesPerInchDown > tiff.Height * samplesPerInchAcross, "a wide page");
            Assert.AreEqual(new CourseDesignator(CourseId(2)), previewPage.CourseDesignator);
            Assert.AreEqual(100F * tiff.Width / samplesPerInchAcross, previewPage.PaperSize.SizeInHundreths.Width, 0.001F);
            Assert.AreEqual(100F * tiff.Height / samplesPerInchDown, previewPage.PaperSize.SizeInHundreths.Height, 0.001F);

            HashSet<Color> colorsOfCombinations = new HashSet<Color>(Enumerable.Range(0, 16).Select(ToColor));
            int mixed = 0, columns = width * samplesPerInchAcross / pixelsPerInch, rows = height * samplesPerInchDown / pixelsPerInch;
            foreach (Point first in new[] { new Point(tiff.Width / 2, tiff.Height / 2), new Point(-columns / 4, -rows / 5), new Point(tiff.Width - columns * 3 / 4, tiff.Height - rows * 4 / 5) }) {
                Color[] calculated = CalculatePaper(tiff, settings.TargetDevice, first, new Size(width, height), pixelsPerInch);
                byte[] view = DrawPage(previewPage, new RectangleF(100F * first.X / samplesPerInchAcross, 100F * first.Y / samplesPerInchDown, 100F * width / pixelsPerInch, 100F * height / pixelsPerInch), pixelsPerInch);
                for (int pixel = 0; pixel < calculated.Length; ++pixel) {
                    Color color = calculated[pixel];
                    if (Math.Abs(color.R - view[3 * pixel]) > trace || Math.Abs(color.G - view[3 * pixel + 1]) > trace || Math.Abs(color.B - view[3 * pixel + 2]) > trace)
                        Assert.Fail($"pixel ({pixel % width}, {pixel / width}) from the sample {first}: ({view[3 * pixel]}, {view[3 * pixel + 1]}, {view[3 * pixel + 2]}), not {color}");
                    if (!colorsOfCombinations.Contains(color))
                        ++mixed;
                }
            }
            Assert.IsTrue(mixed > 1000, mixed + " pixels that colorants cover in part");
        }

        // Calculate a view of the paper on which a device has printed a TIFF, from the cells that each row of samples covers and the heights in
        // which the same rows cover the paper. Returns the color of each pixel, from the top left.
        // first: the sample at the top left corner of the view, which can be beside the page.
        // size: the pixels of the view, each of which has whole cells.
        // pixelsPerInch: the pixels of the view to an inch.
        private static Color[] CalculatePaper(CreateTiffTests.ReadTiff tiff, DeviceProfile device, Point first, Size size, int pixelsPerInch)
        {
            SpreadModel[] models = Colorant.ProcessColorants.Select(colorant => new SpreadModel(device.Paper.GetSpread(colorant), device.SamplesPerInchAcross, device.SamplesPerInchDown)).ToArray();
            int cellsOfSample = models[0].CellsOfSample, cellsOfPixel = Math.DivRem(device.SamplesPerInchAcross * cellsOfSample, pixelsPerInch, out int remainder);
            Assert.AreEqual(0, remainder, "the cells of a pixel");
            double rowsOfPixel = (double)device.SamplesPerInchDown / pixelsPerInch;
            double[][] lights = Enumerable.Range(0, 16).Select(ToColor).Select(color => new[] { ToLight(color.R), ToLight(color.G), ToLight(color.B) }).ToArray();
            Dictionary<(int Plane, int Row), ulong[]> coveredCells = new Dictionary<(int Plane, int Row), ulong[]>();

            Color[] view = new Color[size.Width * size.Height];
            for (int y = 0; y < size.Height; ++y) {
                double top = first.Y + y * rowsOfPixel, bottom = top + rowsOfPixel;
                (int Plane, int Row, double Top, double Bottom)[] coveringRows = Enumerable.Range((int)top - 6, (int)rowsOfPixel + 13).Where(row => row >= 0 && row < tiff.Height)
                    .SelectMany(row => models.Select((model, plane) => (plane, row, row - model.SpreadDown, row + 1 + model.SpreadDown))).ToArray();
                double[] borders = coveringRows.SelectMany(covering => new[] { covering.Top, covering.Bottom, covering.Row, covering.Row + 1 }).Where(border => border > top && border < bottom)
                    .Append(top).Append(bottom).Distinct().Order().ToArray();

                double[,] light = new double[size.Width, 3];
                foreach ((double from, double to) in borders.Zip(borders.Skip(1))) {
                    double middle = (from + to) / 2;
                    bool isOnPage = middle > 0 && middle < tiff.Height;
                    ulong[][][] covering = Enumerable.Range(0, 4).Select(plane => coveringRows.Where(row => isOnPage && row.Plane == plane && row.Top < middle && row.Bottom > middle)
                        .Select(row => FindCells(plane, row.Row)).ToArray()).ToArray();
                    for (int cell = 0; cell < size.Width * cellsOfPixel; ++cell) {
                        int cellOfPage = first.X * cellsOfSample + cell, combination = 0;
                        if (cellOfPage >= 0 && cellOfPage < tiff.Width * cellsOfSample) {
                            for (int plane = 0; plane < 4; ++plane) {
                                if (Array.Exists(covering[plane], cells => (cells[cellOfPage / 64] >> (cellOfPage % 64) & 1) != 0))
                                    combination |= 1 << plane;
                            }
                        }
                        for (int component = 0; component < 3; ++component)
                            light[cell / cellsOfPixel, component] += lights[combination][component] * (to - from) / rowsOfPixel / cellsOfPixel;
                    }
                }
                for (int x = 0; x < size.Width; ++x)
                    view[y * size.Width + x] = Color.FromArgb(ToCode(light[x, 0]), ToCode(light[x, 1]), ToCode(light[x, 2]));
            }
            return view;

            // The cells of the page that a row of samples covers with a colorant.
            ulong[] FindCells(int plane, int row)
            {
                if (!coveredCells.TryGetValue((plane, row), out ulong[] cells)) {
                    cells = new ulong[tiff.Width * cellsOfSample / 64 + 1];
                    models[plane].CoverRow(tiff.Planes[plane][row], tiff.Width, cells);
                    coveredCells.Add((plane, row), cells);
                }
                return cells;
            }
        }

        // The view leaves out the colorants that the display hides, and the others have the bits of the TIFF. The TIFF has the
        // bits of all the colorants, whatever the display hides. A hidden spot colorant changes nothing, as laser printing has
        // no spot colorants.
        [TestMethod]
        public void ViewLeavesOutTheHiddenColorants()
        {
            Colorant spotColorant = new Colorant("Spot", CmykColor.FromCmyk(0, 1, 1, 0), null);
            DeviceProfile deviceWithoutCyan = new DeviceProfile("Device", 1200, 600, new[] { Colorant.Magenta, Colorant.Yellow, Colorant.Black });

            display.HiddenColorants = Colorant.ProcessColorants;
            CreateTiffTests.ReadTiff tiff = ExportTiffOfPage();
            AssertViewShowsTheBits(tiff, DeviceProfile.BrotherMfcL9550Cdw);

            display.HiddenColorants = new[] { Colorant.Cyan, Colorant.Magenta, Colorant.Yellow, spotColorant };
            AssertViewShowsTheBits(tiff, DeviceProfile.BrotherMfcL9550Cdw, Colorant.Black);
            display.HiddenColorants = new[] { Colorant.Black };
            AssertViewShowsTheBits(tiff, DeviceProfile.BrotherMfcL9550Cdw, Colorant.Cyan, Colorant.Magenta, Colorant.Yellow);
            AssertViewShowsTheBits(tiff, deviceWithoutCyan, Colorant.Magenta, Colorant.Yellow);
        }

        // A view whose pixels cover many samples shows the tone of the bits, or that of the paper: each pixel has the mean light of the pixels of
        // the magnified view that it covers. The edges of the view are as coarse as its input, so they can differ.
        [TestMethod]
        [DataRow(false, false)]
        [DataRow(true, false)]
        [DataRow(true, true)]
        public void ViewOfManySamplesInAPixelShowsTheTone(bool showsPaper, bool isDiffused)
        {
            if (isDiffused)
                methods = diffusionOfAllUses;
            const int across = 40, down = 32, magnifiedPixels = 25;
            Rectangle samples = new Rectangle(1200, 340, across * magnifiedPixels / 2, down * magnifiedPixels / 4);
            byte[] magnified = DrawView(DeviceProfile.BrotherMfcL9550Cdw, samples, across * magnifiedPixels, down * magnifiedPixels, showsPaper);
            byte[] view = DrawView(DeviceProfile.BrotherMfcL9550Cdw, samples, across, down, showsPaper);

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

        // A viewer draws the visible area, its surroundings and the whole map at the same time. The visible area is ready before
        // the surroundings, whose drawing gives way to it, and the whole map is the last, also when it is smaller than the
        // visible area.
        [TestMethod]
        public void VisibleAreaIsDrawnBeforeItsSurroundingsAndTheWholeMap()
        {
            RectangleF bounds = display.Bounds;
            display.Drawing = MakeDrawing(DeviceProfile.BrotherMfcL9550Cdw);
            foreach (RectangleF visible in new[] { new RectangleF(page.Location, new SizeF(20, 10)), RectangleF.Inflate(bounds, 20, 30) }) {
                RectangleF surroundings = RectangleF.Inflate(visible, visible.Width, visible.Height);
                ConcurrentQueue<string> drawn = new ConcurrentQueue<string>();
                using (CountdownEvent othersWait = new CountdownEvent(2))
                using (ManualResetEventSlim surroundingsDraw = new ManualResetEventSlim()) {
                    Task first = StartDrawing(surroundings, () => {
                        surroundingsDraw.Set();
                        Assert.IsTrue(othersWait.Wait(30000), "the other drawings wait");
                    }, () => drawn.Enqueue("surroundings"));
                    Assert.IsTrue(surroundingsDraw.Wait(30000), "the surroundings draw");
                    Task.WaitAll(first, StartDrawing(bounds, () => othersWait.Signal(), () => drawn.Enqueue("whole map")),
                                 StartDrawing(visible, () => othersWait.Signal(), () => drawn.Enqueue("visible area")));
                }
                Assert.AreEqual("visible area, surroundings, whole map", string.Join(", ", drawn));
            }
        }

        // Start to draw an area of the screened map as a view of 60 pixels across, on a thread of its own.
        // area: the area, in map coordinates.
        // onThirdCheck: called when the drawing asks for the third time whether it is to stop. It asks first in the map display
        //   and then each time that it waits for its turn, and after its turn has come, as it draws.
        // onDrawn: called when the area is drawn and the drawing still has its turn, so the calls come in the order of the turns.
        private Task StartDrawing(RectangleF area, Action onThirdCheck, Action onDrawn)
        {
            return Task.Factory.StartNew(() => {
                int checks = 0;
                display.Draw(BitmapReceiver.Create(onDrawn), area, area.Width / 60, () => {
                    if (++checks == 3)
                        onThirdCheck();
                });
            }, TaskCreationOptions.LongRunning);
        }

        // A graphics target that draws nothing, and tells when it gets a bitmap. A screened view is one bitmap.
        public class BitmapReceiver : DispatchProxy
        {
            private Action onBitmap;

            // Make a target.
            // onBitmap: called when the target gets a bitmap.
            internal static IGraphicsTarget Create(Action onBitmap)
            {
                IGraphicsTarget target = DispatchProxy.Create<IGraphicsTarget, BitmapReceiver>();
                ((BitmapReceiver)(object)target).onBitmap = onBitmap;
                return target;
            }

            // method: the method that is called.
            // arguments: the arguments of the call.
            protected override object Invoke(MethodInfo method, object[] arguments)
            {
                if (method.Name == nameof(IGraphicsTarget.DrawBitmap))
                    onBitmap();
                return null;
            }
        }

        // The map display tells a change of its screened view, and a drawing of it for an export is not a screened view and tells
        // its changes to nobody.
        [TestMethod]
        public void MapDisplayTellsAChangeOfItsScreenedView()
        {
            int changes = 0;
            display.Drawing = MakeDrawing(DeviceProfile.BrotherMfcL9550Cdw);
            display.Changed += () => ++changes;
            display.Drawing = MakeDrawing(DeviceProfile.BrotherMfcL9550Cdw);
            Assert.AreEqual(0, changes, "the same view");
            scaleRatio = 1;
            display.Drawing = MakeDrawing(DeviceProfile.BrotherMfcL9550Cdw);
            Assert.AreEqual(1, changes, "another scale ratio");
            methods = DepthReductionMethods.None;
            display.Drawing = MakeDrawing(DeviceProfile.BrotherMfcL9550Cdw);
            Assert.AreEqual(2, changes, "other methods");
            display.Drawing = MakeDrawing(DeviceProfile.BrotherMfcL9550Cdw, showsPaper: true);
            Assert.AreEqual(3, changes, "the paper");

            MapDisplay clone = display.CloneForOutput(display.Drawing.Presentation, DrawingTarget.Separations);
            Assert.IsNull(clone.Drawing.ScreenedView);
            clone.MapIntensity = 0.5F;
            clone.AntiAlias = !clone.AntiAlias;
            display.Clone().AntiAlias = !display.AntiAlias;
            Assert.AreEqual(3, changes, "changes of the clones");
        }

        // Give a course a wide page of 3 × 2 in without margins, in the middle of its print area.
        private void SetWidePage(Id<Course> courseId)
        {
            const int width = 300, height = 200;
            CourseDesignator designator = new CourseDesignator(courseId);
            float mapUnitsPerHundredth = 0.254F * CourseView.CreatePrintingCourseView(controller.GetEventDB(), designator).ScaleRatio;
            RectangleF area = Geometry.RectangleFromCenterSize(Geometry.RectCenter(controller.GetCurrentPrintAreaRectangle(designator)), new SizeF(width * mapUnitsPerHundredth, height * mapUnitsPerHundredth));
            controller.GetUndoMgr().BeginCommand(1, "Set the page");
            ChangeEvent.ChangePrintArea(controller.GetEventDB(), designator, false, new PrintArea(false, true, area) { pageWidth = height, pageHeight = width, pageMargins = 0, pageLandscape = true });
            controller.GetUndoMgr().EndCommand(1);
        }

        // The presentation of the view and of the TIFF.
        private MapPresentation MakePresentation()
        {
            return MapPresentation.ScreenedLaserPrinting with { DepthReductionMethods = methods };
        }

        // The drawing of the view for a target device.
        // device: the target device.
        // showsPaper: whether the view shows the paper of the device, and not the bits.
        private PresentationDrawing MakeDrawing(DeviceProfile device, bool showsPaper = false)
        {
            return new PresentationDrawing(MakePresentation(), DrawingTarget.Raster, new ScreenedView(device, page, scaleRatio, showsPaper: showsPaper));
        }

        // Export the TIFF of the page, and read it.
        private CreateTiffTests.ReadTiff ExportTiffOfPage()
        {
            string fileName = Path.Combine(Path.GetTempPath(), "screened-view-" + Guid.NewGuid().ToString("N") + ".tif");
            try {
                new ExportBitmap(display.CloneForOutput(MakePresentation(), DrawingTarget.Separations)).CreateSeparatedTiff(fileName, page, DeviceProfile.BrotherMfcL9550Cdw, null, scaleRatio);
                return CreateTiffTests.ReadTiff.Read(fileName);
            }
            finally {
                File.Delete(fileName);
            }
        }

        // Check that a magnified view has the bits of some of the colorants of a TIFF of the page, and no others. Each area has
        // bits of each colorant.
        // tiff: the TIFF.
        // device: the target device, on the grid of the TIFF.
        // colorants: the process colorants whose bits the view has.
        private void AssertViewShowsTheBits(CreateTiffTests.ReadTiff tiff, DeviceProfile device, params Colorant[] colorants)
        {
            string names = "[" + string.Join(" ", colorants.Select(colorant => colorant.Name)) + "]";
            foreach (Rectangle samples in new[] { new Rectangle(1201, 333, 500, 200), new Rectangle(-150, -60, 400, 160) }) {
                byte[] view = DrawView(device, samples, samples.Width * 3, samples.Height * 6);
                int[] inked = new int[4];
                for (int row = Math.Max(0, samples.Top); row < samples.Bottom; ++row) {
                    for (int column = Math.Max(0, samples.Left); column < samples.Right; ++column) {
                        float[] shares = Colorant.ProcessColorants.Select((colorant, plane) => (colorants.Contains(colorant) && tiff.IsInked(plane, column, row)) ? 1F : 0F).ToArray();
                        Color color = PaperColorConverter.Instance.ToColor(CmykColor.FromCmyk(shares[0], shares[1], shares[2], shares[3]));
                        int at = 3 * (((row - samples.Top) * 6 + 3) * samples.Width * 3 + (column - samples.Left) * 3 + 1);
                        if (color.R != view[at] || color.G != view[at + 1] || color.B != view[at + 2])
                            Assert.Fail($"sample ({column}, {row}), {names}: ({view[at]}, {view[at + 1]}, {view[at + 2]}), not {color}");
                        for (int plane = 0; plane < 4; ++plane)
                            inked[plane] += (int)shares[plane];
                    }
                }
                for (int plane = 0; plane < 4; ++plane)
                    Assert.AreEqual(colorants.Contains(Colorant.ProcessColorants[plane]), inked[plane] > 0, names + ": the area has bits of " + Colorant.ProcessColorants[plane]);
            }
        }

        // Draw a view of samples of the page into pixels, as the map viewer draws it. Returns the red, green and blue of each
        // pixel, from the top left.
        // device, showsPaper: as of its drawing.
        // samples: the samples, from the top left corner of the page.
        // width, height: the pixels of the view.
        private byte[] DrawView(DeviceProfile device, Rectangle samples, int width, int height, bool showsPaper = false)
        {
            float across = 25.4F / device.SamplesPerInchAcross * scaleRatio, down = 25.4F / device.SamplesPerInchDown * scaleRatio;
            RectangleF area = new RectangleF(page.Left + samples.Left * across, page.Bottom - samples.Bottom * down, samples.Width * across, samples.Height * down);
            display.Drawing = MakeDrawing(device, showsPaper);
            return DrawView(area, width, height);
        }

        // Draw a view of an area into pixels, as the map viewer draws it. Returns the red, green and blue of each pixel, from the top
        // left.
        // area: the area, in map coordinates.
        // width, height: the pixels of the view.
        private byte[] DrawView(RectangleF area, int width, int height)
        {
            using (IGraphicsBitmap bitmap = Services.BitmapLoader.CreateEmptyBitmap(width, height)) {
                display.Draw(bitmap, Geometry.CreateInvertedRectangleTransform(area, new RectangleF(0, 0, width, height)));
                return ReadPixels(bitmap);
            }
        }

        // Draw an area of a page of a preview into pixels, as the page viewer draws it. Returns the red, green and blue of each pixel,
        // from the top left.
        // previewPage: the page.
        // area: the area, in hundredths of an inch.
        // dpi: the pixels of the view to an inch.
        private static byte[] DrawPage(PreviewPage previewPage, RectangleF area, float dpi)
        {
            using (IGraphicsBitmap bitmap = Services.BitmapLoader.CreateEmptyBitmap((int)Math.Round(area.Width * dpi / 100), (int)Math.Round(area.Height * dpi / 100)))
            using (IBitmapGraphicsTarget target = bitmap.GetGraphicsTarget(false, PaperColorConverter.Instance)) {
                object paper = new object();
                target.CreateSolidBrush(paper, CmykColor.FromCmyk(0, 0, 0, 0));
                target.FillRectangle(paper, new RectangleF(0, 0, bitmap.PixelWidth, bitmap.PixelHeight));
                target.PushTransform(new Matrix(dpi / 100, 0, 0, dpi / 100, -area.Left * dpi / 100, -area.Top * dpi / 100));
                previewPage.Draw(target, area, 100 / dpi, CancellationToken.None);
                target.PopTransform();
                target.FinishBitmap();
                return ReadPixels(bitmap);
            }
        }

        // The red, green and blue of each pixel of a bitmap, from the top left.
        private static byte[] ReadPixels(IGraphicsBitmap bitmap)
        {
            byte[] rgb = new byte[3 * bitmap.PixelWidth * bitmap.PixelHeight], row = new byte[3 * bitmap.PixelWidth];
            for (int y = 0; y < bitmap.PixelHeight; ++y) {
                bitmap.CopyRowRgb(y, row);
                Array.Copy(row, 0, rgb, y * row.Length, row.Length);
            }
            return rgb;
        }

        // The light of a component of sRGB, from 0 to 1.
        private static double ToLight(byte code)
        {
            double component = code / 255.0;
            return (component <= 0.04045) ? component / 12.92 : Math.Pow((component + 0.055) / 1.055, 2.4);
        }

        // The component of sRGB of a light, from 0 to 1.
        private static byte ToCode(double light)
        {
            return (byte)Math.Round(255 * ((light <= 0.0031308) ? 12.92 * light : 1.055 * Math.Pow(light, 1 / 2.4) - 0.055));
        }

        // The color of a combination of the process colorants at full tone.
        // combination: the bits of the colorants, the first in the lowest bit.
        private static Color ToColor(int combination)
        {
            return PaperColorConverter.Instance.ToColor(CmykColor.FromCmyk(combination & 1, (combination >> 1) & 1, (combination >> 2) & 1, (combination >> 3) & 1));
        }
    }
}

#endif
