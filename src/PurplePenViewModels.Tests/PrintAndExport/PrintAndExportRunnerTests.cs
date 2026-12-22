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
            printing = new StandInPrinting(printUsingPdf: true);
            runner = new PrintAndExportRunner(controller, new SymbolDB(Util.GetFileInAppDirectory("symbols.xml")), printing);
            openEvent.DeleteWrittenFiles();
            userInterface.Calls.Clear();
            userInterface.IsCancelled = false;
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
        [TestCase(PrintContent.Courses, PrintFormat.Pdf, "Course 1.pdf")]
        [TestCase(PrintContent.Courses, PrintFormat.Svg, "Course 1.svg")]
        [TestCase(PrintContent.Courses, PrintFormat.MapFile, "Course 1.ocd")]
        [TestCase(PrintContent.Courses, PrintFormat.IofXml, "GRC.xml")]
        [TestCase(PrintContent.Courses, PrintFormat.Gpx, "GRC.gpx")]
        [TestCase(PrintContent.Courses, PrintFormat.Kml, "Course 1.kml")]
        [TestCase(PrintContent.Courses, PrintFormat.RouteGadget, "GRC.xml", "GRC.gif")]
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

        /// <summary>A request prints without a user interface other than that of the printing.</summary>
        [Test]
        public async Task RequestPrintsWithoutAUserInterface()
        {
            PrintAndExportResult result = await runner.RunAsync(CreateRequest(PrintContent.Courses));

            Assert.That(result.Status, Is.EqualTo(PrintAndExportStatus.Completed));
            Assert.That(result.Files, Is.Empty);
            Assert.That(printing.Jobs, Has.Count.EqualTo(1));
            Assert.That(userInterface.Calls, Is.Empty);
        }

        /// <summary>A printing that takes a PDF shows its progress before each page, when the request asks for it.</summary>
        [Test]
        public async Task PrintingShowsItsProgress()
        {
            PrintAndExportRequest request = CreateRequest(PrintContent.Courses);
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
            userInterface.IsCancelled = true;
            PrintAndExportRequest request = CreateRequest(PrintContent.Courses);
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
        [TestCase(PrintFormat.Image)]
        [TestCase(PrintFormat.MapFile)]
        [TestCase(PrintFormat.IofXml)]
        [TestCase(PrintFormat.Gpx)]
        [TestCase(PrintFormat.RouteGadget)]
        public async Task ErrorOfAnExportComesBackInTheResult(PrintFormat format)
        {
            PrintAndExportRequest request = CreateRequest(PrintContent.Courses, format);
            request.RouteSettings.Folder = OutputFolder.Other;
            request.RouteSettings.OtherFolder = Path.Combine(openEvent.Folder, "GRC.ppen", "no folder");
            PrintAndExportResult result = await runner.RunAsync(request);

            Assert.That(result.Status, Is.EqualTo(PrintAndExportStatus.Failed));
            Assert.That(result.Error, Is.Not.Null);
            Assert.That(result.Files, Is.Empty);
            Assert.That(userInterface.Calls, Is.Empty);
        }

        /// <summary>An error of the printing comes back in the result, and the temporary PDF does not stay.</summary>
        [Test]
        public async Task ErrorOfThePrintingComesBackInTheResult()
        {
            printing.Error = new IOException("no paper");
            string[] temporaryFolders = Directory.GetDirectories(Path.GetTempPath(), "NotPurplePen-*");
            PrintAndExportResult result = await runner.RunAsync(CreateRequest(PrintContent.Courses));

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
            request.Route = "svg-file";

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

        /// <summary>The preview draws the pages that the request prints, and one copy of them.</summary>
        [Test]
        public void PreviewDrawsThePagesOfOneCopy()
        {
            PrintAndExportRequest request = CreateRequest(PrintContent.Courses);
            request.RouteSettings.Copies = 3;
            using RecordingPrintTarget pages = new RecordingPrintTarget();

            Assert.That(runner.DrawPreview(request, pages).Status, Is.EqualTo(PrintAndExportStatus.Completed));
            Assert.That(pages.Pages, Has.Count.EqualTo(1));
            Assert.That(printing.Jobs, Is.Empty);
        }

        /// <summary>A request without courses has an obstacle.</summary>
        [Test]
        public void RequestWithoutCoursesHasAnObstacle()
        {
            PrintAndExportRequest request = CreateRequest(PrintContent.Courses);
            request.Courses = CourseSelection.Of(controller.GetEventDB(), Array.Empty<Id<Course>>());

            Assert.That(DescribeFindings(request), Is.EqualTo(new[] { "obstacle: " + MiscText.NoCoursesSelected }));
        }

        /// <summary>A folder that does not exist is an obstacle.</summary>
        [Test]
        public void MissingFolderIsAnObstacle()
        {
            PrintAndExportRequest request = CreateRequest(PrintContent.Courses, PrintFormat.Pdf);
            request.RouteSettings.Folder = OutputFolder.Other;
            Assert.That(DescribeFindings(request), Is.EqualTo(new[] { "obstacle: " + MiscText.NoFolderSelected }));

            request.RouteSettings.OtherFolder = Path.Combine(openEvent.Folder, "missing");
            Assert.That(DescribeFindings(request), Is.EqualTo(new[] { "obstacle: " + string.Format(MiscText.FolderDoesNotExist, request.RouteSettings.OtherFolder) }));

            Directory.CreateDirectory(request.RouteSettings.OtherFolder);
            Assert.That(DescribeFindings(request), Is.Empty);
        }

        /// <summary>A TIFF that is larger than the print queue takes is an obstacle, and the check tells it as the export does, with the course.</summary>
        [Test]
        public async Task TooLargeTiffIsAnObstacle()
        {
            PrintAndExportRequest request = CreateRequest(PrintContent.Courses, PrintFormat.SeparatedTiff);
            request.Courses = CourseSelection.Of(controller.GetEventDB(), new[] { openEvent.FindCourse("Course 2") });
            string[] findings = DescribeFindings(request);

            Assert.That(findings, Has.Length.EqualTo(1));
            Assert.That(findings[0], Does.Contain("9984"));
            Assert.That(findings[0], Is.EqualTo("obstacle: Course 2: " + (await runner.RunAsync(request)).Error.Message));
        }

        /// <summary>A print area that a page crops is a note, and a print area that is divided into pages is not.</summary>
        [Test]
        public void CroppedPrintAreaIsANote()
        {
            ChangePrintArea("Course 1", width: 500, height: 500);
            PrintAndExportRequest request = CreateRequest(PrintContent.Courses);
            Assert.That(DescribeFindings(request), Is.EqualTo(new[] { "note: " + string.Format(MiscText.PrintAreaIsCropped, "Course 1") }));

            request.RouteSettings.CropLargePrintArea = false;
            Assert.That(DescribeFindings(request), Is.Empty);
            controller.Undo();
        }

        /// <summary>A map file is of the program of the map of the event, whatever format the request names.</summary>
        [Test]
        public void MapFileIsOfTheProgramOfTheMap()
        {
            PrintRoute route = runner.FindRoutes(PrintContent.Courses).Single(candidate => candidate.Id == "map-file");
            MapFileFormat ocad = new MapFileFormat(MapFileFormatKind.OCAD, 9);
            MapFileFormat mapper = new MapFileFormat(MapFileFormatKind.OpenMapper, OpenMapperSubKind.OMap, 9);

            Assert.That(runner.CompleteSettings(route, new RouteSettings()).MapFileFormat, Is.EqualTo(controller.MapDisplay.MapVersion));
            Assert.That(runner.CompleteSettings(route, new RouteSettings { MapFileFormat = ocad }).MapFileFormat, Is.EqualTo(ocad));
            Assert.That(runner.CompleteSettings(route, new RouteSettings { MapFileFormat = mapper }).MapFileFormat, Is.EqualTo(controller.MapDisplay.MapVersion));
        }

        /// <summary>The content limits the destinations, and a platform without printing has no printer.</summary>
        [Test]
        public void ContentLimitsTheDestinations()
        {
            string[] files = { "file:pdf", "file:svg", "file:separated-tiff", "file:image", "file:map-file", "file:iof-xml", "file:gpx", "file:kml", "file:route-gadget" };
            Assert.That(FindDestinations(runner, PrintContent.Courses), Is.EqualTo(files.Prepend("printer")));
            Assert.That(FindDestinations(runner, PrintContent.Descriptions), Is.EqualTo(new[] { "printer", "file:pdf" }));
            Assert.That(FindDestinations(runner, PrintContent.PunchCards), Is.EqualTo(new[] { "printer", "file:pdf" }));
            Assert.That(FindDestinations(new PrintAndExportRunner(controller, null, null), PrintContent.Courses), Is.EqualTo(files));
        }

        // ===== Helpers =====

        // Creates a request of the course Course 1 with the default settings of its route.
        // content: the content.
        // format: the format of the files, or null for the printer.
        private PrintAndExportRequest CreateRequest(PrintContent content, PrintFormat? format = null)
        {
            PrintRoute route = runner.FindRoutes(content).First(candidate =>
                format == null ? candidate.Destination.Kind == PrintDestinationKind.Printer : candidate.Destination == PrintDestination.OfFiles(format.Value));
            return new PrintAndExportRequest {
                Content = content,
                Courses = CourseSelection.Of(controller.GetEventDB(), new[] { openEvent.FindCourse("Course 1") }),
                Destination = route.Destination.Id,
                Route = route.Id,
            };
        }

        private string[] DescribeFindings(PrintAndExportRequest request)
        {
            return runner.Check(request).Select(finding => (finding.IsObstacle ? "obstacle: " : "note: ") + finding.Message).ToArray();
        }

        private static IEnumerable<string> FindDestinations(PrintAndExportRunner runner, PrintContent content)
        {
            return runner.FindRoutes(content).Select(route => route.Destination.Id).Distinct();
        }

        // Gives a course a print area whose size the user has set, on Letter paper.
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
        /// A user interface that keeps the names of the calls to it, and answers them with the default of their type.
        /// </summary>
        public class RecordingUserInterface : DispatchProxy
        {
            /// <summary>The names of the calls.</summary>
            public List<string> Calls { get; } = new List<string>();

            /// <summary>Whether the user has cancelled what shows its progress.</summary>
            public bool IsCancelled { get; set; }

            /// <inheritdoc/>
            protected override object? Invoke(MethodInfo? method, object?[]? arguments)
            {
                Calls.Add(method!.Name);
                if (method.Name == nameof(IUserInterface.UpdateProgressDialog))
                    return IsCancelled;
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
