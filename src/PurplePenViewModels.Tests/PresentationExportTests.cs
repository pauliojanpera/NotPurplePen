// PresentationExportTests.cs
//
// Tests that a print and an export of a presentation have what the map view shows of it.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;
using NUnit.Framework;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using PurplePen.ViewModels;
using SkiaSharp;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Shows a presentation in the map view, as the user does, prints or exports it on a route, and compares the map view with what goes
    /// out. ScreenedViewTests compares the bits of the map view with those of a TIFF, and PrintAndExportRunnerTests has the presentations that
    /// a route cannot draw.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class PresentationExportTests
    {
        private const string MapWithInks = "inks.omap";
        private const float Dpi = 100;

        private OpenEvent openEvent = null!;

        /// <summary>
        /// Opens the event, and identifies the palette colors of its map. The page of Course 1 is tall and has the control descriptions, and
        /// that of Course 2 is wide.
        /// </summary>
        [SetUp]
        public async Task OpenTheEvent()
        {
            openEvent = await OpenEvent.OpenAsync(new StandInPrinting(printUsingPdf: true));
            openEvent.PdfWriter = new PdfWriter();
            openEvent.IdentifyMapColors();
        }

        /// <summary>Closes the event.</summary>
        [TearDown]
        public void CloseTheEvent()
        {
            openEvent.Dispose();
        }

        // Presentations of the application, one in IOF colors, and those that leave out a part of the content.
        private static IEnumerable<MapPresentation> Presentations => new[] {
            MapPresentation.Display, MapPresentation.PlatePrinting, MapPresentation.ProcessTones,
            MapPresentation.ProcessTones with { MapColors = PresentationMapColors.IofColors },
            MapPresentation.PlatePrinting with { HasBaseMap = false },
            MapPresentation.PlatePrinting with { HasControlDescriptions = false },
        };

        // The routes that draw pages in colors, each with each presentation with the whole content that it can draw.
        private static IEnumerable<TestCaseData> PresentationsOfRoutes =>
            from template in RouteTemplate.All
            where template.DrawsPresentation && template.Handoff != PrintHandoff.ReducedRaster
            from presentation in Presentations
            where presentation.HasBaseMap && presentation.HasControlDescriptions && template.DescribeObstacle(presentation) == null
            select new TestCaseData(template.Id, presentation);

        /// <summary>
        /// An image has the pixels that the map view draws of the same area at the same resolution, also when the export turns the wide page to
        /// portrait, and when the presentation has no base map or no control descriptions.
        /// </summary>
        /// <param name="presentation">The presentation.</param>
        /// <param name="course">The name of the course.</param>
        /// <param name="turnsWidePage">Whether the export turns a wide page.</param>
        [Test]
        public async Task ImageHasThePixelsOfTheView([ValueSource(nameof(Presentations))] MapPresentation presentation, [Values("Course 1", "Course 2")] string course, [Values] bool turnsWidePage)
        {
            Show(presentation, course);
            using SKBitmap image = SKBitmap.Decode((await RunAsync("image-file", course, new RouteSettings { ImageResolution = Dpi, TurnsWidePage = turnsWidePage })).Single());

            RectangleF page = GetPage(course);
            bool isWide = course == "Course 2";
            Assert.That(page.Width > page.Height, Is.EqualTo(isWide));
            Assert.That(image.Width > image.Height, Is.EqualTo(isWide && !turnsWidePage));

            Matrix mapToPixels = CreateMapToPixels(course, Dpi, isWide && turnsWidePage);
            SKColor[] view = Draw(Shown, mapToPixels, image.Info.Size);
            Assert.That(view.Distinct().Count(), Is.GreaterThan(100), "the map view shows a map or a course");
            Assert.That(image.Pixels.Zip(view).Count(pair => pair.First != pair.Second), Is.Zero);

            // The page of Course 2 has no control descriptions.
            MapPresentation withTheContent = presentation with { HasBaseMap = true, HasControlDescriptions = isWide ? presentation.HasControlDescriptions : true };
            if (withTheContent != presentation)
                Assert.That(Draw(Show(withTheContent, course), mapToPixels, image.Info.Size), Is.Not.EqualTo(view), "the map view leaves out the content");
        }

        /// <summary>
        /// The raster of a print has the content of the map view. The edges of the view are smooth and those of the raster are not, so the test
        /// compares the mean colors of squares.
        /// </summary>
        /// <param name="presentation">The presentation.</param>
        [TestCaseSource(nameof(Presentations))]
        public async Task PrintHasTheContentOfTheView(MapPresentation presentation)
        {
            const int rasterDpi = 600, width = 2, height = 3, side = 12;
            SetPage("Course 1", width, height);
            Show(presentation, "Course 1");
            await RunAsync("system-raster", "Course 1");
            Size size = new Size(width * rasterDpi, height * rasterDpi);
            SKColor[] printed = GetMeanColors(ReadPrintedRaster(), size, side);
            Matrix mapToPixels = CreateMapToPixels("Course 1", rasterDpi, isTurned: false);

            Assert.That(GetDifferentShare(printed, DrawView(presentation)), Is.LessThan(0.001));
            foreach (MapPresentation other in new[] { presentation with { HasBaseMap = !presentation.HasBaseMap }, presentation with { HasControlDescriptions = !presentation.HasControlDescriptions } })
                Assert.That(GetDifferentShare(printed, DrawView(other)), Is.GreaterThan(0.05), "another content");

            SKColor[] DrawView(MapPresentation shown) => GetMeanColors(Draw(Show(shown, "Course 1"), mapToPixels, new SKSizeI(size.Width, size.Height)), size, side);
        }

        /// <summary>
        /// The raster of a print, an image, the preview of a PDF and an SVG have each palette color as the map view shows it, within the level
        /// that the rounding of the shares of the colorants moves. The PDF of a presentation in spot colors has the spot colorants of the map.
        /// </summary>
        /// <param name="route">The route.</param>
        /// <param name="presentation">The presentation.</param>
        [TestCaseSource(nameof(PresentationsOfRoutes))]
        public async Task PaletteColorHasTheColorOfTheView(string route, MapPresentation presentation)
        {
            UseMapWithInks();
            SKColor[] inks = StripedMap.DrawInks(Show(presentation, "Course 1"));
            IReadOnlyList<string> files = await RunAsync(route, "Course 1");
            switch (route) {
                case "system-raster":
                    AssertHasInks(ReadPrintedRaster(), inks);
                    break;
                case "image-file":
                    using (SKBitmap image = SKBitmap.Decode(files.Single()))
                        AssertHasInks(image.Pixels, inks);
                    break;
                case "pdf-file":
                    AssertHasInks(openEvent.DrawPreview(openEvent.CreateRequest(route, presentation)), inks);
                    Assert.That(PdfFileContent.ReadSpotColorants(files.Single()), Is.EqualTo((presentation.Colorants == PresentationColorants.SpotColors) ? StripedMap.SpotColorantNames : Array.Empty<string>()));
                    break;
                case "svg-file":
                    Assert.That(StripedMap.ReadInksOfSvg(XElement.Load(files.Single()), MapWithInks).Zip(inks).All(pair => OutputColors.IsWithinALevel(pair.First.Rgb, pair.Second)), Is.True);
                    break;
                default:
                    Assert.Fail("no way to read the colors of " + route);
                    break;
            }
        }

        /// <summary>Without the base map, a PDF and an SVG have only the course, in the purple of the map, as the map view shows it.</summary>
        [Test]
        public async Task CourseWithoutTheBaseMapHasThePurpleOfTheMap()
        {
            const int dpiOfView = 300;      // The lines of the course are some pixels wide.
            MapPresentation presentation = MapPresentation.ProcessTones with { HasBaseMap = false, HasControlDescriptions = false };
            FindPurple.GetMapPurpleColor(Show(presentation, "Course 1"), openEvent.Controller.GetCourseAppearance()).GetCMYK(out float cyan, out float magenta, out float yellow, out float black);
            CmykColor purple = CmykColor.FromCmyk(cyan, magenta, yellow, black);
            Color color = PaperColorConverter.Instance.ToColor(purple);
            SKColor[] inks = { new SKColor(color.R, color.G, color.B) };

            AssertHasInks(Draw(Shown, CreateMapToPixels("Course 1", dpiOfView, isTurned: false), new SKSizeI(850 * dpiOfView / 100, 11 * dpiOfView)), inks, tolerance: 0);
            Assert.That(openEvent.DrawPreview(openEvent.CreateRequest("pdf-file", presentation)).Contains(inks[0]), Is.True, "the preview has the purple");
            Assert.That(OutputColors.ReadCmykOfPdf((await RunAsync("pdf-file", "Course 1")).Single()), Is.EqualTo(new[] { OutputColors.FormatCmyk(purple) }));
            Assert.That(OutputColors.ReadSvg(File.ReadAllText((await RunAsync("svg-file", "Course 1")).Single())), Is.EqualTo(new[] { (inks[0], OutputColors.FormatCmyk(purple)) }));
        }

        /// <summary>
        /// Two recipes give an image and a PDF of a course their own colors, whatever the map view shows before them, and their own folders: one
        /// beside the folder of the event, and one in it that has the name of the event.
        /// </summary>
        [Test]
        public async Task RecipesHaveTheirOwnColorsAndFolders()
        {
            UseMapWithInks();
            SKColor[] inksOfImage = StripedMap.DrawInks(Show(MapPresentation.PlatePrinting, "Course 1"));
            Show(MapPresentation.Display, "Course 1");
            foreach (Recipe recipe in new[] {
                new Recipe { Name = "Web", Look = MapPresentation.PlatePrinting, Destination = "file:image", Route = "image-file",
                             RouteSettings = new RouteSettings { Subfolder = "../Print/System", ImageFormat = BitmapCreationSettings.BitmapKind.Jpeg, ImageResolution = 600, ImageQuality = 95 } },
                new Recipe { Name = "Printer", Look = MapPresentation.ProcessTones, Destination = "file:pdf", Route = "pdf-file",
                             RouteSettings = new RouteSettings { Subfolder = "../Print/System", HasEventSubfolder = true } },
            }) {
                openEvent.ViewModel.SelectRecipeCommand.Execute(recipe with { AskedSteps = new[] { RecipeStep.Content } });
                await openEvent.ViewModel.RunRecipeCommand.ExecuteAsync(null);
                RecipePanelViewModel panel = openEvent.ViewModel.RecipePanel;
                panel.ContentStep.HasSelectedCourses = true;
                panel.ContentStep.SelectCourses(new[] { openEvent.FindCourse("Course 1") }, new Dictionary<Id<Course>, VariationChoices>());
                await panel.RunCommand.ExecuteAsync(null);
            }
            Assert.That(openEvent.ListWrittenFiles().Where(file => file != MapWithInks), Is.EqualTo(new[] { "../Print/System/Course 1.jpg", "../Print/System/GRC/Course 1.pdf" }));

            // JPEG moves the colors by a few levels.
            using SKBitmap image = SKBitmap.Decode(Path.Combine(openEvent.Folder, "..", "Print", "System", "Course 1.jpg"));
            Assert.That(image.Width, Is.EqualTo(1200).Within(1), "2 in at 600 dpi");
            AssertHasInks(image.Pixels, inksOfImage, tolerance: 3);
            Assert.That(OutputColors.ReadCmykOfPdf(Path.Combine(openEvent.Folder, "..", "Print", "System", "GRC", "Course 1.pdf")), Does.Contain(OutputColors.FormatCmyk(StripedMap.CmykValueOfInks)));
        }

        /// <summary>
        /// The parts of a course with a map exchange go out on one page when the user selects one map for them, and otherwise each on its own.
        /// </summary>
        /// <param name="route">The route.</param>
        /// <param name="isOnOneMap">Whether the parts are on one map.</param>
        [Test]
        public async Task MapExchangesAreOnOneMapWhenTheUserSelectsIt([Values("system-raster", "pdf-file", "svg-file", "image-file", "separated-tiff-file")] string route, [Values] bool isOnOneMap)
        {
            Show((route == "separated-tiff-file") ? MapPresentation.ScreenedLaserPrinting : MapPresentation.ProcessTones, "Exchg");
            IReadOnlyList<string> files = await RunAsync(route, "Exchg", new RouteSettings { ImageResolution = 40 }, new ContentSettings { HasMapExchangesOnOneMap = isOnOneMap });
            int pages = route switch {
                "system-raster" => CountPages(openEvent.Printing!.Pdf!),
                "pdf-file" => CountPages(File.ReadAllBytes(files.Single())),
                "svg-file" => Regex.Matches(File.ReadAllText(files.Single()), "<inkscape:page ").Count,
                _ => files.Count,
            };
            Assert.That(pages, Is.EqualTo(isOnOneMap ? 1 : 2));

            static int CountPages(byte[] file)
            {
                using PdfDocument pdf = PdfReader.Open(new MemoryStream(file), PdfDocumentOpenMode.Import);
                return pdf.PageCount;
            }
        }

        /// <summary>
        /// A print, a PDF and an SVG that turn a wide page have a portrait page, whose drawing is that of the wide page after a quarter turn
        /// clockwise. A tall page stays as it is.
        /// </summary>
        [Test]
        public async Task WidePageIsTurnedClockwise()
        {
            const int width = 3, height = 2;
            SetPage("Course 1", width, height);
            RouteSettings turning = new RouteSettings { TurnsWidePage = true };
            Show(MapPresentation.ProcessTones, "Course 1");

            // The raster of the print. The edges of the shapes can move by a part of a pixel.
            await RunAsync("system-raster", "Course 1");
            SKColor[] wide = ReadPrintedRaster();
            await RunAsync("system-raster", "Course 1", turning);
            Size size = new Size(width * 600, height * 600);
            Assert.That(ReadPageSize(openEvent.Printing!.Pdf!), Is.EqualTo((height, width)));
            SKColor[] turnedBack = new SKColor[wide.Length], portrait = ReadPrintedRaster();
            for (int y = 0; y < size.Height; ++y) {
                for (int x = 0; x < size.Width; ++x)
                    turnedBack[y * size.Width + x] = portrait[x * size.Height + (size.Height - 1 - y)];
            }
            Assert.That(GetDifferentShare(GetMeanColors(turnedBack, size, 12), GetMeanColors(wide, size, 12)), Is.LessThan(0.001));

            // The points of the paths of the PDF, in points of the page from its bottom left corner.
            PointF[] ofWide = await ExportPointsOfPdfAsync(null), ofTurned = await ExportPointsOfPdfAsync(turning);
            Assert.That(ofWide, Has.Length.GreaterThan(1000));
            Assert.That(ofTurned, Has.Length.EqualTo(ofWide.Length));
            Assert.That(ofTurned.Zip(ofWide.Select(point => new PointF(point.Y, 72 * width - point.X))).Max(pair => Math.Max(Math.Abs(pair.First.X - pair.Second.X), Math.Abs(pair.First.Y - pair.Second.Y))), Is.LessThan(0.05));

            // The size of the SVG. CourseSvgPageTests draws a turned page.
            foreach ((RouteSettings? settings, string sizeOfSvg) in new[] { (null, "76.2mm 50.8mm"), (turning, "50.8mm 76.2mm") }) {
                XElement svg = XElement.Load((await RunAsync("svg-file", "Course 1", settings)).Single());
                Assert.That((string?)svg.Attribute("width") + " " + (string?)svg.Attribute("height"), Is.EqualTo(sizeOfSvg));
            }

            SetPage("Course 1", height, width);
            await RunAsync("system-raster", "Course 1", turning);
            Assert.That(ReadPageSize(openEvent.Printing.Pdf!), Is.EqualTo((height, width)), "a tall page");

            async Task<PointF[]> ExportPointsOfPdfAsync(RouteSettings? settings)
            {
                string file = (await RunAsync("pdf-file", "Course 1", settings)).Single();
                Assert.That(ReadPageSize(File.ReadAllBytes(file)), Is.EqualTo((settings == turning) ? (height, width) : (width, height)));
                const int cornersOfTheClip = 4;     // The first path is the clip of the page, which begins at the top left corner of each page.
                return PdfFileContent.ReadPathPoints(file).Skip(cornersOfTheClip).ToArray();
            }

            static (float Width, float Height) ReadPageSize(byte[] file)
            {
                using PdfDocument pdf = PdfReader.Open(new MemoryStream(file), PdfDocumentOpenMode.Import);
                return ((float)pdf.Pages[0].Width.Inch, (float)pdf.Pages[0].Height.Inch);
            }
        }

        /// <summary>A TIFF has the depth reduction methods that the map view shows, also those that the user has not saved.</summary>
        [Test]
        public void TiffHasTheMethodsOfTheView()
        {
            Show(MapPresentation.ScreenedLaserPrinting with {
                DepthReductionMethods = new DepthReductionMethods(new Dictionary<InkUse, DepthReductionMethod> { { InkUse.Lines, ThresholdMethod.AmScreen("Fine", 150, 45, SpotFunction.Euclidean) } }, null)
            }, "Course 1");

            BitmapCreationSettings settings = (BitmapCreationSettings)openEvent.CreateRunner().CreateExecutor(openEvent.CreateRequest("separated-tiff-file", openEvent.Controller.Presentation)).ClassSettings;
            Assert.That(settings.Presentation, Is.EqualTo(Shown.Drawing.Presentation));
        }

        /// <summary>
        /// Two recipes have a target device each. The dots of the map view, the TIFF and the resolution in the bottom row of the panel are those of
        /// the device of the selected recipe.
        /// </summary>
        [Test]
        public async Task RecipesHaveTheirOwnTargetDevices()
        {
            const int dpiOfView = 600, width = 2, height = 3;
            SetPage("Course 1", width, height);
            DeviceProfile[] devices = { new DeviceProfile("Kirjuri", 600, 300, Colorant.ProcessColorants), new DeviceProfile("Office", 300, 600, Colorant.ProcessColorants) };
            RecipePanelViewModel panel = openEvent.ViewModel.RecipePanel;
            foreach (DeviceProfile device in devices) {
                DeviceProfiles.Write(device);
                openEvent.ViewModel.SelectPresetRecipeCommand.Execute(Recipe.ScreenedLaserPrintingId);
                panel.EditCommand.Execute(null);
                TargetDeviceTabViewModel choice = panel.DestinationTab.TargetDevice;
                choice.Device = choice.Devices.Single(candidate => candidate.Name == device.Name);
                panel.Name = device.Name;
                panel.SaveCommand.Execute(null);
            }

            foreach (DeviceProfile device in devices) {
                Select(OpenEvent.Recipes.Find("user:" + device.Name), "Course 1");
                panel.EditCommand.Execute(null);
                (int Across, int Down) samples = (device.SamplesPerInchAcross, device.SamplesPerInchDown);
                Assert.That(FindSampleSize(Draw(Shown, CreateMapToPixels("Course 1", dpiOfView, isTurned: false), new SKSizeI(width * dpiOfView, height * dpiOfView)), width * dpiOfView),
                            Is.EqualTo((dpiOfView / samples.Across, dpiOfView / samples.Down)), "the dots of the map view");
                Assert.That(panel.Effects, Does.Contain(new TextReference("PrintAndExport_samples", (float)samples.Across, (float)samples.Down)));

                PrintAndExportRequest request = panel.CreateRequest();
                request.Courses = CourseSelection.Of(openEvent.Controller.GetEventDB(), new[] { openEvent.FindCourse("Course 1") });
                request.CanOverwriteFiles = true;
                Assert.That(ReadTiffSize((await openEvent.RunAsync(request)).Single()), Is.EqualTo((width * samples.Across, height * samples.Down, samples.Across, samples.Down)));
            }
        }

        /// <summary>
        /// A recipe that an earlier version saved makes the TIFF that it made then: that of a device of 1200 × 600 samples to an inch with all the
        /// process colorants, which was the default device of that version.
        /// </summary>
        [Test]
        public async Task RecipeOfAnEarlierVersionMakesTheSameTiff()
        {
            SetPage("Course 1", 2, 3);
            RecipePanelViewModel panel = openEvent.ViewModel.RecipePanel;
            Recipes recipes = OpenEvent.Recipes;
            recipes.Save(new Recipe { Name = "Evening", Look = MapPresentation.ScreenedLaserPrinting, Destination = "file:separated-tiff", Route = "separated-tiff-file", RouteSettings = new RouteSettings { TargetDevice = "Device.json" } });
            recipes.WriteTo(UserSettings.Current);
            UserSettings.Current.Recipes[0]!["RouteSettings"]!["TargetDevice"] = "";
            UserSettings.Current.Save();
            openEvent.RestartUserSettings();

            Select(OpenEvent.Recipes.Find("user:Evening"), "Course 1");
            panel.EditCommand.Execute(null);
            PrintAndExportRequest request = panel.CreateRequest();
            request.Courses = CourseSelection.Of(openEvent.Controller.GetEventDB(), new[] { openEvent.FindCourse("Course 1") });
            request.CanOverwriteFiles = true;
            byte[] tiff = File.ReadAllBytes((await openEvent.RunAsync(request)).Single());

            string device = DeviceProfiles.Write(new DeviceProfile("Device", 1200, 600, Colorant.ProcessColorants));
            Show(MapPresentation.ScreenedLaserPrinting, "Course 1");
            byte[] expected = File.ReadAllBytes((await RunAsync("separated-tiff-file", "Course 1", new RouteSettings { TargetDevice = device })).Single());
            Assert.That(tiff.AsSpan().SequenceEqual(expected), Is.True);
        }

        private MapDisplay Shown => openEvent.ViewModel.MapDisplay!;

        // Shows a presentation of a course in the map view, at full intensity, in high quality and without the outline of the print
        // area, which the exports do not have.
        // presentation: the presentation.
        // course: the name of the course.
        private MapDisplay Show(MapPresentation presentation, string course)
        {
            return Select(new Recipe { Name = "Look", Look = presentation, Destination = "file:pdf", Route = "pdf-file" }, course);
        }

        // Selects a recipe, whose look the map view then shows of a course, as Show does.
        // recipe: the recipe.
        // course: the name of the course.
        private MapDisplay Select(Recipe recipe, string course)
        {
            openEvent.Controller.SelectTab(Array.IndexOf(openEvent.Controller.GetTabNames(), course));
            openEvent.ViewModel.SelectRecipeCommand.Execute(recipe);
            openEvent.ViewModel.UpdateStateOnIdle();
            Shown.MapIntensity = 1;
            Shown.AntiAlias = true;
            Shown.SetPrintArea(null);
            return Shown;
        }

        // Changes the map to the one with the stripes, one of which is an IOF color and the others own colors, and gives Course 1 a page of
        // 2 × 2 in, which has a stripe of each ink.
        private void UseMapWithInks()
        {
            StripedMap.WriteWithInks(Path.Combine(openEvent.Folder, MapWithInks));
            openEvent.Controller.ChangeMapFile(MapType.OCAD, Path.Combine(openEvent.Folder, MapWithInks), 10000, 0);
            openEvent.Controller.SetMapColorIdentification(new MapColorIdentification(openEvent.Controller.GetMapColorsToIdentify().Select(color =>
                KeyValuePair.Create(color.Key, (color.Key.Name == StripedMap.InkNames[1]) ? new MapColorAnswer(IofColor.FromName("Brown 50%")) : MapColorAnswer.OwnColor))));
            SetPage("Course 1", 2, 2);
        }

        // Gives a course a page without margins, whose print area fills it from the left edge of the present one, at the middle of its height.
        // course: the name of the course.
        // width, height: the size of the page, in inches.
        private void SetPage(string course, int width, int height)
        {
            CourseDesignator designator = new CourseDesignator(openEvent.FindCourse(course));
            RectangleF area = GetPage(course);
            SizeF size = new SizeF(width * 25.4F * GetScaleRatio(course), height * 25.4F * GetScaleRatio(course));
            openEvent.Controller.GetUndoMgr().BeginCommand(1, "Set the page");
            ChangeEvent.ChangePrintArea(openEvent.Controller.GetEventDB(), designator, false, new PrintArea(false, true, new RectangleF(new PointF(area.Left, area.Top + (area.Height - size.Height) / 2), size)) {
                pageWidth = Math.Min(width, height) * 100, pageHeight = Math.Max(width, height) * 100, pageMargins = 0, pageLandscape = width > height,
            });
            openEvent.Controller.GetUndoMgr().EndCommand(1);
        }

        private RectangleF GetPage(string course)
        {
            return openEvent.Controller.GetCurrentPrintAreaRectangle(new CourseDesignator(openEvent.FindCourse(course)));
        }

        private float GetScaleRatio(string course)
        {
            return CourseView.CreatePrintingCourseView(openEvent.Controller.GetEventDB(), new CourseDesignator(openEvent.FindCourse(course))).ScaleRatio;
        }

        // Creates the transformation from the map to the pixels of the page of a course.
        // isTurned: whether the page is turned a quarter turn clockwise.
        private Matrix CreateMapToPixels(string course, float dpi, bool isTurned)
        {
            RectangleF page = GetPage(course);
            float pixelsPerUnit = dpi / 25.4F / GetScaleRatio(course);
            Matrix mapToPixels = Geometry.CreateInvertedRectangleTransform(page, new RectangleF(0, 0, page.Width * pixelsPerUnit, page.Height * pixelsPerUnit));
            if (isTurned)
                mapToPixels.Multiply(new Matrix(0, 1, -1, 0, page.Height * pixelsPerUnit, 0), MatrixOrder.Append);
            return mapToPixels;
        }

        // Prints or exports the presentation that the map view shows of a course, and returns the files.
        // route: the identifier of the route.
        // settings: the settings of the route that are not its defaults, or null.
        // contentSettings: the choices of the content, or null for those that it has at first.
        private Task<IReadOnlyList<string>> RunAsync(string route, string course, RouteSettings? settings = null, ContentSettings? contentSettings = null)
        {
            return openEvent.RunAsync(openEvent.CreateRequest(route, openEvent.Controller.Presentation, settings, course, contentSettings: contentSettings));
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

        // Reads the pixels of the raster that is the only content of the printed page.
        private SKColor[] ReadPrintedRaster()
        {
            using PdfDocument pdf = PdfReader.Open(new MemoryStream(openEvent.Printing!.Pdf!), PdfDocumentOpenMode.Import);
            byte[] rgb = pdf.Pages[0].Resources.Elements.GetDictionary("/XObject")!.Elements.GetDictionary("/Image")!.Stream!.UnfilteredValue;
            SKColor[] pixels = new SKColor[rgb.Length / 3];
            for (int pixel = 0; pixel < pixels.Length; ++pixel)
                pixels[pixel] = new SKColor(rgb[3 * pixel], rgb[3 * pixel + 1], rgb[3 * pixel + 2]);
            return pixels;
        }

        // The size of a sample of a device in an image of its dots, in pixels: the color changes only at the multiples of the size.
        // pixels: the pixels of the image.
        // width: the width of the image.
        private static (int Across, int Down) FindSampleSize(SKColor[] pixels, int width)
        {
            const int trace = 3;        // Of the next sample
            int across = 0, down = 0;
            for (int index = 0; index < pixels.Length; ++index) {
                (int x, int y) = (index % width, index / width);
                if (x > 0 && !OutputColors.IsWithin(trace, pixels[index], pixels[index - 1]))
                    across = (int)BigInteger.GreatestCommonDivisor(across, x);
                if (y > 0 && !OutputColors.IsWithin(trace, pixels[index], pixels[index - width]))
                    down = (int)BigInteger.GreatestCommonDivisor(down, y);
            }
            return (across, down);
        }

        // Reads the size of a TIFF, in samples, and its samples to an inch.
        // fileName: the file, whose only directory has the values.
        private static (int Width, int Height, int SamplesPerInchAcross, int SamplesPerInchDown) ReadTiffSize(string fileName)
        {
            byte[] data = File.ReadAllBytes(fileName);
            int directory = BitConverter.ToInt32(data, 4);
            Dictionary<int, int> entries = Enumerable.Range(0, BitConverter.ToUInt16(data, directory)).Select(entry => directory + 2 + 12 * entry).ToDictionary(entry => (int)BitConverter.ToUInt16(data, entry));
            return (ReadNumber(256), ReadNumber(257), ReadRatio(282), ReadRatio(283));

            int ReadNumber(int tag) => (BitConverter.ToUInt16(data, entries[tag] + 2) == 3) ? BitConverter.ToUInt16(data, entries[tag] + 8) : BitConverter.ToInt32(data, entries[tag] + 8);
            int ReadRatio(int tag) => BitConverter.ToInt32(data, ReadNumber(tag)) / BitConverter.ToInt32(data, ReadNumber(tag) + 4);
        }

        // The mean colors of the squares of an image.
        // pixels: the pixels of the image.
        // size: the size of the image, a multiple of the side.
        // side: the side of a square, in pixels.
        private static SKColor[] GetMeanColors(SKColor[] pixels, Size size, int side)
        {
            Assert.That(pixels, Has.Length.EqualTo(size.Width * size.Height));
            int across = size.Width / side;
            int[] red = new int[across * (size.Height / side)], green = new int[red.Length], blue = new int[red.Length];
            for (int index = 0; index < pixels.Length; ++index) {
                int square = index / size.Width / side * across + index % size.Width / side;
                (red[square], green[square], blue[square]) = (red[square] + pixels[index].Red, green[square] + pixels[index].Green, blue[square] + pixels[index].Blue);
            }
            int count = side * side;
            return red.Select((sum, square) => new SKColor((byte)(sum / count), (byte)(green[square] / count), (byte)(blue[square] / count))).ToArray();
        }

        // The share of the squares whose mean colors differ clearly between two images.
        private static double GetDifferentShare(SKColor[] colors, SKColor[] otherColors)
        {
            const int clearDifference = 24;
            Assert.That(otherColors, Has.Length.EqualTo(colors.Length));
            return (double)colors.Zip(otherColors).Count(pair => Math.Abs(pair.First.Red - pair.Second.Red) > clearDifference || Math.Abs(pair.First.Green - pair.Second.Green) > clearDifference
                                                                  || Math.Abs(pair.First.Blue - pair.Second.Blue) > clearDifference) / colors.Length;
        }

        // Checks that the stripes of a page, which have its most frequent colors beside the paper, have the inks of the map view.
        // pixels: the pixels of the page.
        // inks: the inks.
        // tolerance: the most levels by which a component can differ.
        private static void AssertHasInks(SKColor[] pixels, SKColor[] inks, int tolerance = 1)
        {
            SKColor[] distinctInks = inks.Distinct().ToArray();
            SKColor[] stripes = pixels.Where(pixel => pixel != SKColors.White).GroupBy(pixel => pixel).OrderByDescending(group => group.Count()).Take(distinctInks.Length).Select(group => group.Key).ToArray();
            Assert.That(distinctInks.Where(ink => !stripes.Any(stripe => OutputColors.IsWithin(tolerance, stripe, ink))), Is.Empty, "the page has " + string.Join(", ", stripes));
        }
    }
}
