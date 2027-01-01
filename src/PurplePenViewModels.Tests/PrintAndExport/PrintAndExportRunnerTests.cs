// PrintAndExportRunnerTests.cs
//
// Tests of the core of the prints and the exports without the dialog: the routes, the check and the run of a request.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Runs requests on an event that a controller has open without a user interface: a stand-in keeps the calls that the
    /// controller makes to it.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class PrintAndExportRunnerTests
    {
        private StandInPrinting printing = null!;
        private OpenEvent openEvent = null!;
        private RecordingUserInterface userInterface = null!;
        private Controller controller = null!;
        private PrintAndExportRunner runner = null!;

        /// <summary>Opens the event with a controller that has no user interface.</summary>
        [OneTimeSetUp]
        public async Task OpenTheEvent()
        {
            openEvent = await OpenEvent.OpenAsync();
            IUserInterface standIn = DispatchProxy.Create<IUserInterface, RecordingUserInterface>();
            userInterface = (RecordingUserInterface)standIn;
            controller = new Controller(standIn);
            Assert.That(await controller.LoadInitialFile(Path.Combine(openEvent.Folder, "GRC.ppen"), false), Is.True);
        }

        /// <summary>Forgets what the other tests printed, wrote and asked.</summary>
        [SetUp]
        public void Initialize()
        {
            UsePrinting(printUsingPdf: true);
            openEvent.DeleteWrittenFiles();
            openEvent.RestartUserSettings();
            controller.SetMapColorIdentification(MapColorIdentification.None);
            userInterface.Calls.Clear();
            userInterface.Answers.Clear();
        }

        /// <summary>Closes the event.</summary>
        [OneTimeTearDown]
        public void CloseTheEvent()
        {
            controller.Dispose();
            openEvent.Dispose();
        }

        /// <summary>A request writes its files without a user interface, and the result names them.</summary>
        /// <param name="content">The content.</param>
        /// <param name="format">The format of the files.</param>
        /// <param name="files">The names of the files.</param>
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.Pdf, "Course 1.pdf")]
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.Svg, "Course 1.svg")]
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.MapFile, "Course 1.ocd")]
        [TestCase(PrintContent.Courses, PrintFormat.IofXml, "GRC.xml")]
        [TestCase(PrintContent.Courses, PrintFormat.Gpx, "GRC.gpx")]
        [TestCase(PrintContent.Courses, PrintFormat.Kml, "Course 1.kml")]
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.RouteGadget, "GRC.xml", "GRC.gif")]
        [TestCase(PrintContent.Descriptions, PrintFormat.Pdf, "GRC - Control descriptions.pdf")]
        [TestCase(PrintContent.PunchCards, PrintFormat.Pdf, "GRC - Punch cards.pdf")]
        public async Task RequestWritesItsFilesWithoutAUserInterface(PrintContent content, PrintFormat format, params string[] files)
        {
            PrintAndExportResult result = await runner.RunAsync(CreateRequest(content, format));

            Assert.That(result.Error, Is.Null);
            Assert.That(result.Status, Is.EqualTo(PrintAndExportStatus.Completed));
            Assert.That(result.Files, Is.EqualTo(files.Select(file => Path.Combine(openEvent.Folder, file))));
            Assert.That(result.Files, Has.All.Exist);
            Assert.That(userInterface.Calls, Is.Empty);
        }

        /// <summary>A PDF of courses carries the content of the maps that it draws when the request chooses so.</summary>
        /// <param name="mapContent">The choice.</param>
        /// <param name="expected">What the stand-in of the PDF tells of the content of the maps.</param>
        [TestCase(true, "with map content")]
        [TestCase(false, "without map content")]
        public async Task PdfCarriesTheMapContentThatTheRequestChooses(bool mapContent, string expected)
        {
            PrintAndExportRequest request = CreateRequest(PrintContent.CoursesAndMap, PrintFormat.Pdf);
            request.RouteSettings.MapContent = mapContent;
            PrintAndExportResult result = await runner.RunAsync(request);

            Assert.That(result.Error, Is.Null);
            Assert.That(File.ReadLines(result.Files.Single()).First(), Does.EndWith(", " + expected));
        }

        /// <summary>A request prints without a user interface other than that of the printing.</summary>
        [Test]
        public async Task RequestPrintsWithoutAUserInterface()
        {
            PrintAndExportResult result = await runner.RunAsync(CreateRequest(PrintContent.CoursesAndMap));

            Assert.That(result.Status, Is.EqualTo(PrintAndExportStatus.Completed));
            Assert.That(result.Files, Is.Empty);
            Assert.That(printing.Jobs, Has.Count.EqualTo(1));
            Assert.That(userInterface.Calls, Is.Empty);
        }

        /// <summary>The PDF of a print job has the title of the event as its name, with the characters that the platform allows there.</summary>
        [Test]
        public async Task PdfOfAPrintJobHasTheTitleOfTheEvent()
        {
            UndoMgr undoMgr = controller.GetUndoMgr();
            undoMgr.BeginCommand(1, "title");
            ChangeEvent.ChangeEventTitle(controller.GetEventDB(), "Iltarasti: 1/2?");
            undoMgr.EndCommand(1);
            try {
                PrintAndExportResult result = await runner.RunAsync(CreateRequest(PrintContent.CoursesAndMap));
                Assert.That(result.Error, Is.Null);
                Assert.That(printing.Jobs.Single(), Does.StartWith(OperatingSystem.IsWindows() ? "Iltarasti_ 1_2_.pdf\n" : "Iltarasti: 1_2?.pdf\n"));
            }
            finally {
                controller.Undo();
            }
        }

        /// <summary>A printing that takes a PDF shows its progress before each page, when the request asks for it.</summary>
        [Test]
        public async Task PrintingShowsItsProgress()
        {
            PrintAndExportRequest request = CreateRequest(PrintContent.CoursesAndMap);
            request.RouteSettings.Copies = 2;
            request.ShowsProgress = true;
            PrintAndExportResult result = await runner.RunAsync(request);

            Assert.That(result.Status, Is.EqualTo(PrintAndExportStatus.Completed));
            Assert.That(printing.Jobs, Has.Count.EqualTo(1));
            Assert.That(userInterface.Calls, Is.EqualTo(new[] { "ShowProgressDialog", "UpdateProgressDialog", "UpdateProgressDialog", "EndProgressDialog" }));
        }

        /// <summary>A printing that the user cancels while its pages are drawn prints nothing.</summary>
        [Test]
        public async Task CancelledPrintingPrintsNothing()
        {
            userInterface.Answers.Add(nameof(IUserInterface.UpdateProgressDialog), true);
            PrintAndExportRequest request = CreateRequest(PrintContent.CoursesAndMap);
            request.ShowsProgress = true;
            PrintAndExportResult result = await runner.RunAsync(request);

            Assert.That(result.Status, Is.EqualTo(PrintAndExportStatus.Failed));
            Assert.That(result.Error.Message, Is.EqualTo(MiscText.CancelledByUser));
            Assert.That(printing.Jobs, Is.Empty);
            Assert.That(userInterface.Calls, Is.EqualTo(new[] { "ShowProgressDialog", "UpdateProgressDialog", "EndProgressDialog" }));
        }

        /// <summary>An error of an export comes back in the result.</summary>
        /// <param name="format">The format of the files.</param>
        [TestCase(PrintFormat.Pdf)]
        [TestCase(PrintFormat.Svg)]
        [TestCase(PrintFormat.Png)]
        [TestCase(PrintFormat.MapFile)]
        [TestCase(PrintFormat.IofXml)]
        [TestCase(PrintFormat.Gpx)]
        [TestCase(PrintFormat.RouteGadget)]
        public async Task ErrorOfAnExportComesBackInTheResult(PrintFormat format)
        {
            PrintAndExportRequest request = CreateRequest((format == PrintFormat.RouteGadget) ? PrintContent.CoursesAndMap : PrintContent.Courses, format);
            request.RouteSettings.OutputFolder = new OutputFolder(BaseFolder.Other, Path.Combine(openEvent.Folder, "GRC.ppen", "no folder"));
            PrintAndExportResult result = await runner.RunAsync(request);

            Assert.That(result.Status, Is.EqualTo(PrintAndExportStatus.Failed));
            Assert.That(result.Error, Is.Not.Null);
            Assert.That(result.Files, Is.Empty);
            Assert.That(userInterface.Calls, Is.Empty);
        }

        /// <summary>An error of the printing comes back in the result, and the temporary PDF does not stay.</summary>
        /// <param name="printUsingPdf">Whether the platform takes the pages as a PDF.</param>
        [Test]
        public async Task ErrorOfThePrintingComesBackInTheResult([Values] bool printUsingPdf)
        {
            UsePrinting(printUsingPdf);
            printing.Error = new IOException("no paper");
            string[] temporaryFolders = Directory.GetDirectories(Path.GetTempPath(), "NotPurplePen-*");
            PrintAndExportResult result = await runner.RunAsync(CreateRequest(PrintContent.CoursesAndMap));

            Assert.That(result.Status, Is.EqualTo(PrintAndExportStatus.Failed));
            Assert.That(result.Error.Message, Is.EqualTo("no paper"));
            Assert.That(Directory.GetDirectories(Path.GetTempPath(), "NotPurplePen-*"), Is.EquivalentTo(temporaryFolders));
            Assert.That(userInterface.Calls, Is.Empty);
        }

        /// <summary>A request that names no route fails.</summary>
        [Test]
        public async Task RequestWithoutARouteFails()
        {
            PrintAndExportRequest request = CreateRequest(PrintContent.Descriptions, PrintFormat.Pdf);
            request.Format = PrintFormat.Svg;

            Assert.That((await runner.RunAsync(request)).Status, Is.EqualTo(PrintAndExportStatus.Failed));
        }

        /// <summary>A request that would overwrite files ends with their names, and writes them when it can overwrite.</summary>
        [Test]
        public async Task RequestOverwritesFilesOnlyWhenItCan()
        {
            string file = Path.Combine(openEvent.Folder, "GRC.xml");
            File.WriteAllText(file, "old");
            PrintAndExportRequest request = CreateRequest(PrintContent.Courses, PrintFormat.IofXml);

            PrintAndExportResult result = await runner.RunAsync(request);
            Assert.That(result.Status, Is.EqualTo(PrintAndExportStatus.FilesExist));
            Assert.That(result.Files, Is.EqualTo(new[] { file }));
            Assert.That(File.ReadAllText(file), Is.EqualTo("old"));

            request.CanOverwriteFiles = true;
            result = await runner.RunAsync(request);
            Assert.That(result.Status, Is.EqualTo(PrintAndExportStatus.Completed));
            Assert.That(File.ReadAllText(file), Does.Contain("CourseData"));
        }

        /// <summary>When the user cancels a request in the dialog of the progress, no file comes of it, and the result tells it.</summary>
        [Test]
        public async Task UserCancelsTheRequest()
        {
            PrintAndExportRequest request = CreateRequest(PrintContent.CoursesAndMap, PrintFormat.Pdf);
            request.ShowsProgress = true;
            userInterface.Answers.Add(nameof(IUserInterface.UpdateProgressDialog), true);
            PrintAndExportResult result = await runner.RunAsync(request);

            Assert.That((result.Status, result.IsCancelled, result.Error.Message), Is.EqualTo((PrintAndExportStatus.Failed, true, MiscText.CancelledByUser)));
            Assert.That(openEvent.ListWrittenFiles(), Is.Empty);
        }

        /// <summary>The preview draws the pages that the request prints, and one copy of them.</summary>
        [Test]
        public void PreviewDrawsThePagesOfOneCopy()
        {
            PrintAndExportRequest request = CreateRequest(PrintContent.CoursesAndMap);
            request.RouteSettings.Copies = 3;
            using RequestPreview preview = runner.CreatePreview(request);

            Assert.That(preview.Error, Is.Null);
            Assert.That(preview.Pages, Has.Count.EqualTo(1));
            Assert.That(printing.Jobs, Is.Empty);
        }

        /// <summary>A request without courses has an obstacle.</summary>
        [Test]
        public void RequestWithoutCoursesHasAnObstacle()
        {
            PrintAndExportRequest request = CreateRequest(PrintContent.CoursesAndMap);
            request.Courses = CourseSelection.Of(controller.GetEventDB(), Array.Empty<Id<Course>>());

            Assert.That(DescribeFindings(request), Is.EqualTo(new[] { "obstacle: " + MiscText.NoCoursesSelected }));
        }

        /// <summary>
        /// The run makes the folder of the files, which is a path from the folder of the event or of the map, or an absolute path. A folder that does
        /// not exist is no obstacle.
        /// </summary>
        /// <param name="baseFolder">The base folder.</param>
        /// <param name="path">The path from it, or from the folder of the event for another folder.</param>
        [TestCase(BaseFolder.EventFile, "")]
        [TestCase(BaseFolder.EventFile, "a/../b/PDF")]
        [TestCase(BaseFolder.MapFile, "maps/new")]
        [TestCase(BaseFolder.MapFile, "../beside")]
        [TestCase(BaseFolder.Other, "missing/PDF/")]
        public async Task RunMakesTheFolderOfTheFiles(BaseFolder baseFolder, string path)
        {
            string expected = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(openEvent.Folder, path)));
            PrintAndExportRequest request = CreateRequest(PrintContent.CoursesAndMap, PrintFormat.Pdf);
            request.RouteSettings.OutputFolder = new OutputFolder(baseFolder, (baseFolder == BaseFolder.Other) ? Path.Combine(openEvent.Folder, path) : path);
            Assert.That(runner.Folders.Find(request.RouteSettings.OutputFolder), Is.EqualTo(expected));
            Assert.That(DescribeFindings(request), Is.Empty);

            PrintAndExportResult result = await runner.RunAsync(request);
            Assert.That(result.Error, Is.Null);
            Assert.That(result.Files, Is.EqualTo(new[] { Path.Combine(expected, "Course 1.pdf") }));
            Assert.That(result.Files, Has.All.Exist);
        }

        /// <summary>
        /// Another folder whose path is missing or not absolute, or whose drive there is not, is an obstacle, and the request fails with it. A print
        /// has no folder.
        /// </summary>
        [Test]
        public async Task FolderThatCannotBeMadeIsAnObstacle()
        {
            string pathIsNotAbsolute = string.Format(MiscText.FolderPathIsNotAbsolute, openEvent.Folder);
            await AssertObstacleAsync("", MiscText.NoFolderSelected);
            await AssertObstacleAsync("maps", pathIsNotAbsolute);
            await AssertObstacleAsync("../maps", pathIsNotAbsolute);
            if (OperatingSystem.IsWindows()) {
                string missingDrive = Enumerable.Range('A', 26).Select(letter => (char)letter + @":\").Last(drive => !Directory.Exists(drive));
                foreach (string path in new[] { @"\maps", @"C:maps", @"\\", @"\\server", @"\\server\" })
                    await AssertObstacleAsync(path, pathIsNotAbsolute);
                await AssertObstacleAsync(missingDrive + "maps", string.Format(MiscText.DriveIsNotAvailable, missingDrive));
            }

            PrintAndExportRequest print = CreateRequest(PrintContent.CoursesAndMap);
            print.RouteSettings.OutputFolder = new OutputFolder(BaseFolder.Other, "");
            Assert.That(DescribeFindings(print), Is.Empty);

            async Task AssertObstacleAsync(string path, string obstacle)
            {
                PrintAndExportRequest request = CreateRequest(PrintContent.CoursesAndMap, PrintFormat.Pdf);
                request.RouteSettings.OutputFolder = new OutputFolder(BaseFolder.Other, path);
                Assert.That(DescribeFindings(request), Is.EqualTo(new[] { "obstacle: " + obstacle }), path);
                PrintAndExportResult result = await runner.RunAsync(request);
                Assert.That((result.Status, result.Error?.Message), Is.EqualTo((PrintAndExportStatus.Failed, obstacle)), path);
            }
        }

        /// <summary>
        /// The files have names that Windows allows, also when their names come from the event file. On Windows, the event file has such a name already.
        /// </summary>
        /// <param name="fileName">The name of the file in the request.</param>
        /// <param name="expected">The name of the file that the request writes.</param>
        [TestCase("A/B: 1?", "A_B_ 1_.xml")]
        [TestCase("", "Iltarasti_ Espoo_.xml")]
        [TestCase(null, "Iltarasti_ Espoo_.xml")]
        public async Task FileNamesAreValidOnWindows(string? fileName, string expected)
        {
            string eventFile = Path.Combine(openEvent.Folder, OperatingSystem.IsWindows() ? "Iltarasti_ Espoo_.ppen" : "Iltarasti: Espoo?.ppen");
            File.Copy(Path.Combine(openEvent.Folder, "GRC.ppen"), eventFile);
            using Controller controllerOfCopy = new Controller(DispatchProxy.Create<IUserInterface, RecordingUserInterface>());
            Assert.That(await controllerOfCopy.LoadInitialFile(eventFile, false), Is.True);

            PrintAndExportRequest request = CreateRequest(PrintContent.Courses, PrintFormat.IofXml);
            request.RouteSettings.FileName = fileName;
            PrintAndExportResult result = await CreateRunner(controllerOfCopy).RunAsync(request);
            Assert.That(result.Error, Is.Null);
            Assert.That(result.Files, Is.EqualTo(new[] { Path.Combine(openEvent.Folder, expected) }));
            Assert.That(result.Files, Has.All.Exist);
        }

        /// <summary>
        /// A request whose format cannot have its presentation on the device has only that obstacle, whatever the request lacks beside it, and fails with it.
        /// The TIFF has what NotPurplePen rasterizes, and the others do not. An SVG has no spot colorants yet.
        /// </summary>
        /// <param name="format">The format.</param>
        /// <param name="look">The identifier of the preset recipe whose look is the presentation, or "display".</param>
        [Test]
        public async Task FormatThatCannotHaveThePresentationIsAnObstacle([Values(PrintFormat.Raster, PrintFormat.Pdf, PrintFormat.Svg, PrintFormat.Png, PrintFormat.Jpeg, PrintFormat.Gif, PrintFormat.SeparatedTiff)] PrintFormat format,
                                                                          [Values("display", "plate-printing", "process-tones", "screened-laser-printing")] string look)
        {
            bool canDraw = (format == PrintFormat.SeparatedTiff) == (look == "screened-laser-printing") && !(format == PrintFormat.Svg && look == "plate-printing");
            string? obstacle = canDraw ? null : MiscText.FormatCannotHaveTheLook;
            PrintRoute printRoute = runner.FindRoutes(PrintContent.CoursesAndMap).Single(candidate => candidate.Format == format);
            PrintAndExportRequest request = CreateRequest(printRoute, OpenEvent.FindLook(look));
            Assert.That(printRoute.Takes(request.PresentationDevice, request.Presentation), Is.EqualTo(canDraw));

            request.Courses = CourseSelection.Of(controller.GetEventDB(), Array.Empty<Id<Course>>());
            Assert.That(DescribeFindings(request), Is.EqualTo(new[] { "obstacle: " + (obstacle ?? MiscText.NoCoursesSelected) }));
            PrintAndExportResult result = await runner.RunAsync(request);
            Assert.That(result.Error?.Message, Is.EqualTo(obstacle));
        }

        /// <summary>
        /// A presentation in IOF colors needs the answer of the user for each palette color of the map: each route stops without one, tells how
        /// many are missing, and runs after the user has given them. A presentation without the base map, or with the own numbers of the map,
        /// also when the brown lines have a depth reduction method of their own, and a route that draws no presentation need none.
        /// </summary>
        /// <param name="format">The format of the route.</param>
        [Test]
        public async Task PresentationInIofColorsNeedsTheAnswerOfEachMapColor([Values(PrintFormat.Raster, PrintFormat.Pdf, PrintFormat.Svg, PrintFormat.Png, PrintFormat.SeparatedTiff)] PrintFormat format)
        {
            PrintRoute printRoute = runner.FindRoutes(PrintContent.CoursesAndMap).Single(candidate => candidate.Format == format);
            MapPresentation withMethodOfBrownLines = MapPresentation.ScreenedLaserPrinting with {
                DepthReductionMethods = new DepthReductionMethods(null, null, new Dictionary<IofColorUse, DepthReductionMethod> { { new IofColorUse(IofColor.FromName("Brown 100%"), InkUse.Lines), ThresholdMethod.AmScreen("Fine", 200, 45, SpotFunction.Euclidean) } })
            };
            MapPresentation inNumbers = (format == PrintFormat.SeparatedTiff) ? withMethodOfBrownLines : MapPresentation.ProcessTones, inIofColors = inNumbers with { MapColors = PresentationMapColors.IofColors };
            PrintAndExportRequest request = CreateRequest(printRoute, inIofColors);
            request.CanOverwriteFiles = true;
            request.RouteSettings = new RouteSettings { TargetDevice = DeviceProfiles.BrotherMfcL9550CdwId };
            KeyValuePair<PaletteColorKey, MapColorAnswer>[] answers = controller.GetMapColorsToIdentify().Select(color => KeyValuePair.Create(color.Key, color.Suggestion?.Answer ?? MapColorAnswer.OwnColor)).ToArray();
            Assert.That(answers, Has.Length.GreaterThan(3));

            foreach (int missingCount in new[] { answers.Length, 2 }) {
                controller.SetMapColorIdentification(new MapColorIdentification(answers.Skip(missingCount)));
                string message = string.Format(MiscText.MapColorsAreNotIdentified, missingCount);
                Assert.That(runner.Check(request).Select(finding => (finding.Message, finding.IsObstacle, finding.IsOfMapColorIdentification)), Is.EqualTo(new[] { (message, true, true) }));
                Assert.That((await runner.RunAsync(request)).Error?.Message, Is.EqualTo(message));
                Assert.That(printing.Jobs, Is.Empty);
                Assert.That(openEvent.ListWrittenFiles(), Is.Empty);
                foreach (MapPresentation presentation in new[] { inNumbers, inIofColors with { HasMap = false } }) {
                    PrintAndExportRequest withoutAnswers = CreateRequest(printRoute, presentation);
                    withoutAnswers.RouteSettings = request.RouteSettings;
                    Assert.That(DescribeFindings(withoutAnswers), Is.Empty);
                }
            }

            controller.SetMapColorIdentification(new MapColorIdentification(answers));
            Assert.That(DescribeFindings(request), Is.Empty);
            Assert.That((await runner.RunAsync(request)).Status, Is.EqualTo(PrintAndExportStatus.Completed));
        }

        /// <summary>A request of a route that draws a presentation fails without one.</summary>
        [Test]
        public async Task RequestWithoutItsPresentationFails()
        {
            PrintAndExportRequest request = CreateRequest(PrintContent.CoursesAndMap, PrintFormat.Pdf);
            request.Presentation = null;
            Assert.That((await runner.RunAsync(request)).Error, Is.InstanceOf<ArgumentException>());
        }

        /// <summary>
        /// A TIFF that the print queue does not take is a note, with the course of the first one that is too large. A target device whose samples
        /// the queue does not take, as the default device, is a note about all of them. The export writes the TIFF. A device that there is not is
        /// an obstacle.
        /// </summary>
        [Test]
        public async Task TiffThatThePrintQueueDoesNotTakeIsANote()
        {
            PrintAndExportRequest request = CreateRequest(PrintContent.CoursesAndMap, PrintFormat.SeparatedTiff);
            Assert.That(DescribeFindings(request), Is.EqualTo(new[] { "note: " + string.Format(MiscText.TiffHasOtherResolution, "Generic Laser Printer", 600, 600, 1200, 600) }));
            request.RouteSettings = new RouteSettings { TargetDevice = DeviceProfiles.BrotherMfcL9550CdwId };
            Assert.That(DescribeFindings(request), Is.Empty);

            request.Courses = CourseSelection.Of(controller.GetEventDB(), new[] { openEvent.FindCourse("Course 1"), openEvent.FindCourse("Course 2") });
            Assert.That(DescribeFindings(request).Single(), Does.StartWith("note: Course 2: ").And.Contain("9984"));

            string device = DeviceProfiles.Write(new DeviceProfile("Kirjuri", 600, 300, Colorant.ProcessColorants));
            request.RouteSettings = new RouteSettings { TargetDevice = device };
            request.Courses = CourseSelection.Of(controller.GetEventDB(), new[] { openEvent.FindCourse("Course 1") });
            Assert.That(DescribeFindings(request), Is.EqualTo(new[] { "note: " + string.Format(MiscText.TiffHasOtherResolution, "Kirjuri", 600, 300, 1200, 600) }));
            Assert.That((await runner.RunAsync(request)).Files.Single(), Does.Exist);

            DeviceProfiles.Delete(device);
            string obstacle = string.Format(MiscText.TargetDeviceIsMissing, "Kirjuri");
            Assert.That(DescribeFindings(request), Is.EqualTo(new[] { "obstacle: " + obstacle }));
            Assert.That((await runner.RunAsync(request)).Error!.Message, Is.EqualTo(obstacle));
        }

        /// <summary>A print area that a page crops is a note, and a print area that is divided into pages is not.</summary>
        [Test]
        public void CroppedPrintAreaIsANote()
        {
            ChangePrintArea("Course 1", width: 500, height: 500);
            PrintAndExportRequest request = CreateRequest(PrintContent.CoursesAndMap);
            Assert.That(DescribeFindings(request), Is.EqualTo(new[] { "note: " + string.Format(MiscText.PrintAreaIsCropped, "Course 1") }));

            request.RouteSettings = new RouteSettings { CropsLargePrintArea = false };
            Assert.That(DescribeFindings(request), Is.Empty);
            controller.Undo();
        }

        /// <summary>A map file is of the program of the map of the event, whatever format the request names.</summary>
        [Test]
        public void MapFileIsOfTheProgramOfTheMap()
        {
            PrintRoute route = runner.FindRoutes(PrintContent.CoursesAndMap).Single(candidate => candidate.Format == PrintFormat.MapFile);
            MapFileFormat ocad = new MapFileFormat(MapFileFormatKind.OCAD, 9);
            MapFileFormat mapper = new MapFileFormat(MapFileFormatKind.OpenMapper, OpenMapperSubKind.OMap, 9);

            Assert.That(runner.CompleteSettings(route, new RouteSettings()).MapFileFormat, Is.EqualTo(controller.MapDisplay.MapVersion));
            Assert.That(runner.CompleteSettings(route, new RouteSettings { MapFileFormat = ocad }).MapFileFormat, Is.EqualTo(ocad));
            Assert.That(runner.CompleteSettings(route, new RouteSettings { MapFileFormat = mapper }).MapFileFormat, Is.EqualTo(controller.MapDisplay.MapVersion));
        }

        /// <summary>The content tells the connections and the formats by each, and a platform without printing has no direct connection.</summary>
        [Test]
        public void ContentHasItsConnectionsAndFormats()
        {
            const string drawn = "File: Pdf Svg Png Jpeg Gif SeparatedTiff", direct = "Direct: Raster, ";
            Assert.That(DescribeRoutes(runner, PrintContent.CoursesAndMap), Is.EqualTo(direct + drawn + " MapFile RouteGadget"));
            Assert.That(DescribeRoutes(runner, PrintContent.Courses), Is.EqualTo(direct + drawn + " MapFile IofXml Gpx Kml"));
            Assert.That(DescribeRoutes(runner, PrintContent.Map), Is.EqualTo(direct + drawn));
            Assert.That(DescribeRoutes(runner, PrintContent.Descriptions), Is.EqualTo(direct + "File: Pdf"));
            Assert.That(DescribeRoutes(runner, PrintContent.PunchCards), Is.EqualTo(direct + "File: Pdf"));

            PrintAndExportRunner withoutPrinting = new PrintAndExportRunner(controller, null, null);
            Assert.That((runner.Connections.Count, withoutPrinting.Connections.Single(), DescribeRoutes(withoutPrinting, PrintContent.Map)), Is.EqualTo((2, DeviceConnection.File, drawn)));
        }

        /// <summary>
        /// Each presentation device takes the content by its connections and in its formats: a printer by both connections, a printing press and a display as
        /// files without the dots of NotPurplePen, and no device the courses as data. The files for a display have a look for a display, and those for the
        /// others one for paper. The courses and the map go out in the same drawings together and alone. The files for RouteGadget are for a display.
        /// </summary>
        /// <param name="device">The device.</param>
        /// <param name="look">The identifier of the preset recipe whose look is the presentation, or "display".</param>
        /// <param name="drawn">The connections and the formats of the drawings of the courses and the map.</param>
        /// <param name="sheets">Those of the control descriptions, and of the punch cards.</param>
        /// <param name="dataWithMap">Those of the data of the courses with the map.</param>
        /// <param name="data">Those of the data of the courses without the map.</param>
        [TestCase(PresentationDevice.Printer, "process-tones", "Direct: Raster, File: Pdf Svg Png Jpeg Gif", "Direct: Raster, File: Pdf", "", "")]
        [TestCase(PresentationDevice.Printer, "plate-printing", "Direct: Raster, File: Pdf Png Jpeg Gif", "Direct: Raster, File: Pdf", "", "")]
        [TestCase(PresentationDevice.Printer, "screened-laser-printing", "File: SeparatedTiff", "Direct: Raster, File: Pdf", "", "")]
        [TestCase(PresentationDevice.Printer, "display", "Direct: Raster", "Direct: Raster, File: Pdf", "", "")]
        [TestCase(PresentationDevice.PrintingPress, "process-tones", "File: Pdf Svg Png Jpeg Gif", "File: Pdf", "", "")]
        [TestCase(PresentationDevice.PrintingPress, "plate-printing", "File: Pdf Png Jpeg Gif", "File: Pdf", "", "")]
        [TestCase(PresentationDevice.PrintingPress, "screened-laser-printing", "", "File: Pdf", "", "")]
        [TestCase(PresentationDevice.PrintingPress, "display", "", "File: Pdf", "", "")]
        [TestCase(PresentationDevice.Display, "process-tones", "", "File: Pdf", "File: RouteGadget", "")]
        [TestCase(PresentationDevice.Display, "screened-laser-printing", "", "File: Pdf", "File: RouteGadget", "")]
        [TestCase(PresentationDevice.Display, "display", "File: Pdf Svg Png Jpeg Gif", "File: Pdf", "File: RouteGadget", "")]
        [TestCase(PresentationDevice.None, "display", "", "", "File: MapFile", "File: MapFile IofXml Gpx Kml")]
        public void DeviceTakesTheContentInItsFormats(PresentationDevice device, string look, string drawn, string sheets, string dataWithMap, string data)
        {
            string Describe(PrintContent content, bool isDrawn) => DescribeRoutes(runner, content, route => route.DrawsPresentation == isDrawn && route.Takes(device, isDrawn ? OpenEvent.FindLook(look) : null));
            Assert.That(Enum.GetValues<PrintContent>().Select(content => Describe(content, isDrawn: true)), Is.EqualTo(new[] { drawn, drawn, drawn, "", "" }));
            Assert.That(Enum.GetValues<PrintContent>().Select(content => Describe(content, isDrawn: false)), Is.EqualTo(new[] { dataWithMap, data, "", sheets, sheets }));
        }

        // ===== Helpers =====

        // Changes the printing of the platform to another stand-in.
        // printUsingPdf: whether the platform takes the pages as a PDF.
        private void UsePrinting(bool printUsingPdf)
        {
            printing = new StandInPrinting(printUsingPdf);
            runner = CreateRunner(controller);
        }

        private PrintAndExportRunner CreateRunner(Controller controller)
        {
            return new PrintAndExportRunner(controller, new SymbolDB(Util.GetFileInAppDirectory("symbols.xml")), printing);
        }

        // Creates a request of the course Course 1 with the default settings of its route, and with a presentation that the route can draw.
        // content: the content.
        // format: the format of the files, or null for the printer.
        private PrintAndExportRequest CreateRequest(PrintContent content, PrintFormat? format = null)
        {
            PrintRoute route = runner.FindRoutes(content).Single(candidate => candidate.Format == (format ?? PrintFormat.Raster));
            return CreateRequest(route, (format == PrintFormat.SeparatedTiff) ? MapPresentation.ScreenedLaserPrinting : MapPresentation.ProcessTones, content);
        }

        // Creates a request of the course Course 1 with the default settings of a route.
        // route: the route.
        // presentation: the presentation, which a route that draws none leaves out.
        // content: the content, or null for that of the presentation, or for the first one of a route that draws none.
        private PrintAndExportRequest CreateRequest(PrintRoute route, MapPresentation presentation, PrintContent? content = null)
        {
            PrintContent contentOfRequest = content ?? (route.DrawsPresentation ? OpenEvent.ContentOf(presentation) : route.Contents[0]);
            return new PrintAndExportRequest {
                Content = contentOfRequest,
                Courses = CourseSelection.Of(controller.GetEventDB(), new[] { openEvent.FindCourse("Course 1") }),
                Presentation = route.DrawsPresentation ? presentation with { HasCourses = contentOfRequest != PrintContent.Map, HasMap = contentOfRequest != PrintContent.Courses } : null,
                PresentationDevice = RecipePanelOptions.DeviceOf(contentOfRequest, route.Format, presentation),
                Connection = route.Connection,
                Format = route.Format,
            };
        }

        private string[] DescribeFindings(PrintAndExportRequest request)
        {
            IReadOnlyList<PrintAndExportFinding> findings = runner.Check(request);
            Assert.That(findings.Where(finding => finding.IsObstacle).Select(finding => finding.Question), Has.None.Null, "the user corrects an obstacle in the question that it is in");
            return findings.Select(finding => (finding.IsObstacle ? "obstacle: " : "note: ") + finding.Message).ToArray();
        }

        // Describes the connections of a content, each with its formats.
        // isAmong: tells whether a route is among them, or null for all the routes.
        private static string DescribeRoutes(PrintAndExportRunner runner, PrintContent content, Func<PrintRoute, bool>? isAmong = null)
        {
            return string.Join(", ", runner.FindRoutes(content).Where(isAmong ?? (route => true)).GroupBy(route => route.Connection).Select(group => group.Key + ": " + string.Join(" ", group.Select(route => route.Format))));
        }

        // Gives a course a print area whose size the user has set, on Letter paper. The undo of the controller takes it back.
        // courseName: the name of the course.
        // width, height: the size of the print area on the map, in millimeters.
        private void ChangePrintArea(string courseName, float width, float height)
        {
            UndoMgr undoMgr = controller.GetUndoMgr();
            undoMgr.BeginCommand(1, "print area");
            ChangeEvent.ChangePrintArea(controller.GetEventDB(), new CourseDesignator(openEvent.FindCourse(courseName)), true, new PrintArea {
                printAreaRectangle = new System.Drawing.RectangleF(0, 0, width, height), pageWidth = 850, pageHeight = 1100, pageMargins = 25,
            });
            undoMgr.EndCommand(1);
        }

        /// <summary>
        /// A user interface that keeps the names of the calls to it, and answers them with the default of their type or as a test tells.
        /// </summary>
        public class RecordingUserInterface : DispatchProxy
        {
            /// <summary>The names of the calls.</summary>
            public List<string> Calls { get; } = new List<string>();

            /// <summary>The answers to some calls by their names.</summary>
            public Dictionary<string, object> Answers { get; } = new Dictionary<string, object>();

            /// <inheritdoc/>
            protected override object? Invoke(MethodInfo? method, object?[]? arguments)
            {
                Calls.Add(method!.Name);
                if (Answers.TryGetValue(method.Name, out object? answer))
                    return answer;
                Type type = method.ReturnType;
                if (type == typeof(Task))
                    return Task.CompletedTask;
                if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>)) {
                    Type resultType = type.GetGenericArguments()[0];
                    return typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(resultType).Invoke(null, new[] { resultType.IsValueType ? Activator.CreateInstance(resultType) : null });
                }
                return (type.IsValueType && type != typeof(void)) ? Activator.CreateInstance(type) : null;
            }
        }
    }
}
