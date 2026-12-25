// PrintAndExportDialogViewModelTests.cs
//
// Tests of the view model of the print and export dialog: how it opens, its tabs, its bottom row and its run.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;
using NUnit.Framework;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Tests the dialog on an event that is open in the main window's view model. A stand-in dialog service answers the dialogs
    /// that the dialog opens.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class PrintAndExportDialogViewModelTests
    {
        // A presentation of the user.
        private static readonly MapPresentation eveningMap = MapPresentation.ProcessTones with { Id = null, Name = "Evening map" };

        private OpenEvent openEvent = null!;
        private PrintAndExportEventChoices eventChoices = null!;

        /// <summary>Opens the event.</summary>
        [OneTimeSetUp]
        public async Task OpenTheEvent()
        {
            openEvent = await OpenEvent.OpenAsync();
        }

        /// <summary>Closes the event.</summary>
        [OneTimeTearDown]
        public void CloseTheEvent()
        {
            openEvent.Dispose();
        }

        /// <summary>Forgets what the other tests chose, wrote and asked, and shows a presentation that each route but that of the TIFF can draw.</summary>
        [SetUp]
        public void Initialize()
        {
            openEvent.DeleteWrittenFiles();
            openEvent.RestartUserSettings();
            openEvent.Messages.Clear();
            openEvent.Answer = null;
            openEvent.Printing = new StandInPrinting(printUsingPdf: true);
            openEvent.Show(MapPresentation.ProcessTones);
            openEvent.Controller.SetMapColorIdentification(MapColorIdentification.None);
            eventChoices = new PrintAndExportEventChoices(openEvent.Controller.GetEventDB());
        }

        // ===== How the dialog opens =====

        /// <summary>The starts of the File menu, with the content and the destination of each.</summary>
        public static readonly TestCaseData[] Starts = {
            new TestCaseData(PrintAndExportStart.PrintCourses, PrintContent.Courses, "printer").SetArgDisplayNames("PrintCourses"),
            new TestCaseData(PrintAndExportStart.PrintDescriptions, PrintContent.Descriptions, "printer").SetArgDisplayNames("PrintDescriptions"),
            new TestCaseData(PrintAndExportStart.PrintPunchCards, PrintContent.PunchCards, "printer").SetArgDisplayNames("PrintPunchCards"),
            new TestCaseData(PrintAndExportStart.CoursePdf, PrintContent.Courses, "file:pdf").SetArgDisplayNames("CoursePdf"),
            new TestCaseData(PrintAndExportStart.DescriptionPdf, PrintContent.Descriptions, "file:pdf").SetArgDisplayNames("DescriptionPdf"),
            new TestCaseData(PrintAndExportStart.PunchCardPdf, PrintContent.PunchCards, "file:pdf").SetArgDisplayNames("PunchCardPdf"),
            new TestCaseData(PrintAndExportStart.CourseSvg, PrintContent.Courses, "file:svg").SetArgDisplayNames("CourseSvg"),
            new TestCaseData(PrintAndExportStart.CourseImages, PrintContent.Courses, "file:image").SetArgDisplayNames("CourseImages"),
            new TestCaseData(PrintAndExportStart.CourseMapFiles, PrintContent.Courses, "file:map-file").SetArgDisplayNames("CourseMapFiles"),
            new TestCaseData(PrintAndExportStart.IofXml, PrintContent.Courses, "file:iof-xml").SetArgDisplayNames("IofXml"),
            new TestCaseData(PrintAndExportStart.Gpx, PrintContent.Courses, "file:gpx").SetArgDisplayNames("Gpx"),
            new TestCaseData(PrintAndExportStart.Kml, PrintContent.Courses, "file:kml").SetArgDisplayNames("Kml"),
            new TestCaseData(PrintAndExportStart.RouteGadget, PrintContent.Courses, "file:route-gadget").SetArgDisplayNames("RouteGadget"),
            new TestCaseData(PrintAndExportStart.Publish, PrintContent.Courses, "file:image").SetArgDisplayNames("Publish"),
        };

        /// <summary>Each command of the File menu opens the dialog with its content and destination, on the first tab and without marks.</summary>
        /// <param name="start">The start of the command.</param>
        /// <param name="content">The content.</param>
        /// <param name="destination">The destination.</param>
        [TestCaseSource(nameof(Starts))]
        public async Task CommandOpensTheDialogWithItsContentAndDestination(PrintAndExportStart start, PrintContent content, string destination)
        {
            // The last use of the user has another content and another destination.
            Remember(content == PrintContent.Descriptions ? PrintContent.Courses : PrintContent.Descriptions, "file:pdf");

            PrintAndExportDialogViewModel? shown = null;
            openEvent.Answer = dialog => {
                shown = (PrintAndExportDialogViewModel)dialog;
                return Task.FromResult(false);
            };
            await openEvent.ViewModel.PrintAndExportCommand.ExecuteAsync(start);

            Assert.That((shown!.Content, shown.Route.Destination.Id), Is.EqualTo((content, destination)));
            Assert.That(shown.SelectedTab, Is.SameAs(shown.ContentTab));
            Assert.That(shown.Tabs.Where(tab => tab.HasUnseenChange), Is.Empty);
        }

        /// <summary>Without a start, the dialog opens with the last use of the user, and at first with the courses to the printer.</summary>
        [Test]
        public void DialogWithoutAStartOpensWithTheLastUse()
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(null);
            Assert.That((dialog.Content, dialog.Route.Destination.Id), Is.EqualTo((PrintContent.Courses, "printer")));

            Remember(PrintContent.Descriptions, "file:pdf");
            dialog = OpenDialog(null);
            Assert.That((dialog.Content, dialog.Route.Destination.Id), Is.EqualTo((PrintContent.Descriptions, "file:pdf")));
        }

        /// <summary>The command of the images opens the dialog with the kind of image that can have the presentation.</summary>
        [Test]
        public void ImagesOpenWithTheKindOfImageOfThePresentation()
        {
            foreach ((MapPresentation presentation, string route) in new[] { (MapPresentation.ScreenedLaserPrinting, "separated-tiff-file"), (MapPresentation.PlatePrinting, "image-file") }) {
                openEvent.Show(presentation);
                PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.CourseImages);
                Assert.That((dialog.Route.Id, dialog.SelectedTab), Is.EqualTo((route, dialog.ContentTab)));
            }
        }

        /// <summary>
        /// When no destination of a command can have the presentation that the map view shows, the dialog opens on the destinations, which tell
        /// why, with one that can have it. The user can select neither that destination nor its preset, and does not choose a printer.
        /// </summary>
        [Test]
        public void CommandWhoseDestinationCannotHaveThePresentationOpensTheDestinations()
        {
            openEvent.Show(MapPresentation.ScreenedLaserPrinting);
            foreach (PrintAndExportStart start in new[] { PrintAndExportStart.CoursePdf, PrintAndExportStart.PrintCourses }) {
                PrintAndExportDialogViewModel dialog = OpenDialog(start);
                Assert.That((dialog.Route.Id, dialog.SelectedTab), Is.EqualTo(("separated-tiff-file", dialog.DestinationTab)));
                PrintAndExportOption[] options = dialog.DestinationTab.Printers.Concat(dialog.DestinationTab.PageFiles).ToArray();
                Assert.That(options.Where(option => option.IsAvailable).Select(option => option.Name.Key), Is.EqualTo(new[] { "PrintAndExport_destination_SeparatedTiff" }));
                Assert.That(options.Where(option => !option.IsAvailable).Select(option => option.Obstacle), Is.All.EqualTo(TextReference.Literal(MiscText.RouteTakesNoReducedPresentation)));
                Assert.That(dialog.DestinationTab.DataFiles.Select(option => option.IsAvailable), Is.All.True, "the course data has no presentation");

                Assert.That((dialog.DestinationTab.CanChangePrinter, dialog.DestinationTab.AsksPrinterLater), Is.EqualTo((false, false)));
                dialog.ContentTab.Contents.Single(option => option.Name.Key == "PrintAndExport_content_Descriptions").IsSelected = true;
                Assert.That((dialog.DestinationTab.CanChangePrinter, dialog.DestinationTab.AsksPrinterLater), Is.EqualTo((openEvent.Printing!.CanChangePrinter, !openEvent.Printing.CanChangePrinter)));
            }
            Assert.That(OpenDialog(PrintAndExportStart.PrintDescriptions).Route.Destination.Id, Is.EqualTo("printer"), "the descriptions have no presentation");
        }

        /// <summary>On a platform that has no printing, the commands that print open the dialog with a PDF.</summary>
        [Test]
        public void PrintingWithoutAPrinterOpensWithAPdf()
        {
            openEvent.Printing = null;
            Assert.That(OpenDialog(PrintAndExportStart.PrintCourses).Route.Destination.Id, Is.EqualTo("file:pdf"));
        }

        /// <summary>The last choices are there after the application restarts, and the courses are again all the courses.</summary>
        [Test]
        public async Task LastChoicesSurviveARestart()
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.CourseSvg);
            dialog.ContentTab.SelectCourses(new[] { openEvent.FindCourse("Course 1") }, new Dictionary<Id<Course>, VariationChoices>());
            dialog.FilesTab.FileNamePrefix = "p";
            dialog.FormatTab.SvgIsCompressed = true;
            await dialog.RunCommand.ExecuteAsync(null);
            Assert.That(Path.Combine(openEvent.Folder, "p-Course 1.svgz"), Does.Exist);

            Assert.That(OpenDialog(null).Courses.CourseIds, Is.EqualTo(new[] { openEvent.FindCourse("Course 1") }), "the event stays open");

            openEvent.RestartUserSettings();
            eventChoices = new PrintAndExportEventChoices(openEvent.Controller.GetEventDB());
            dialog = OpenDialog(null);
            Assert.That(dialog.Route.Id, Is.EqualTo("svg-file"));
            Assert.That(dialog.FilesTab.FileNamePrefix, Is.EqualTo("p"));
            Assert.That(dialog.FormatTab.SvgIsCompressed, Is.True);
            Assert.That(dialog.Courses.CourseIds, Has.Length.EqualTo(4));
        }

        /// <summary>
        /// The user divides a large print area into pages, turns a wide page and puts the map exchanges on one map, on each route that draws the
        /// courses. The route has the same choices after a restart. The page of an image and that of the TIFF are the print area itself.
        /// </summary>
        /// <param name="destination">The destination of the route.</param>
        [Test]
        public void RouteRemembersTheChoicesOfThePages([Values("printer", "file:pdf", "file:svg", "file:image", "file:separated-tiff")] string destination)
        {
            bool isImage = destination is "file:image" or "file:separated-tiff";
            if (destination == "file:separated-tiff")
                openEvent.Show(MapPresentation.ScreenedLaserPrinting);
            PrintAndExportDialogViewModel dialog = OpenDialog(null);
            Select(dialog, PrintContent.Courses, destination);
            Assert.That((dialog.PageTab.HasPrintAreaChoice, dialog.PageTab.HasTurnChoice, dialog.PageTab.HasPaperChoice), Is.EqualTo((!isImage, true, false)));
            AssertPages(new CoursePageChoices(), isImage ? "PrintAndExport_pageOfPrintArea" : "PrintCourses_comboBoxMultiPage_Items");

            if (!isImage)
                dialog.PageTab.PrintAreaIndex = 1;
            dialog.PageTab.TurnsWidePage = true;
            dialog.ContentTab.HasMapExchangesOnOneMap = true;
            CoursePageChoices chosen = new CoursePageChoices { HasMapExchangesOnOneMap = true, CropsLargePrintArea = isImage, TurnsWidePage = true };
            AssertPages(chosen, isImage ? "PrintAndExport_turnedPage" : "PrintCourses_comboBoxMultiPage_Items1 PrintAndExport_turnedPage");

            PrintAndExportMemory memory = PrintAndExportMemory.ReadFrom(UserSettings.Current);
            memory.Remember(dialog.CreateRequest());
            memory.WriteTo(UserSettings.Current);
            UserSettings.Current.Save();
            openEvent.RestartUserSettings();
            dialog = OpenDialog(null);
            Assert.That(dialog.Route.Destination.Id, Is.EqualTo(destination));
            AssertPages(chosen, isImage ? "PrintAndExport_turnedPage" : "PrintCourses_comboBoxMultiPage_Items1 PrintAndExport_turnedPage");

            // The class of the route gets the choices, and the tab tells them.
            void AssertPages(CoursePageChoices expected, string summary)
            {
                object settings = openEvent.CreateRunner().CreateExecutor(dialog.CreateRequest()).ClassSettings;
                Assert.That(settings.GetType().GetField("PageChoices")!.GetValue(settings), Is.EqualTo(expected));
                Assert.That((dialog.PageTab.PrintAreaIndex, dialog.PageTab.TurnsWidePage, dialog.ContentTab.HasMapExchangesOnOneMap), Is.EqualTo((expected.CropsLargePrintArea ? 0 : 1, expected.TurnsWidePage, expected.HasMapExchangesOnOneMap)));
                Assert.That(string.Join(" ", dialog.PageTab.Summary.Select(text => text.Key)), Is.EqualTo(summary));
            }
        }

        /// <summary>The name of the file belongs to the open event, so another event that the application opens does not have it.</summary>
        [Test]
        public async Task FileNameBelongsToTheEvent()
        {
            Assert.That(await RunIofXmlCommandAsync("other"), Is.EqualTo("GRC"));
            Assert.That(await RunIofXmlCommandAsync(null), Is.EqualTo("other"));

            Assert.That(await openEvent.Controller.LoadNewFile(Path.Combine(openEvent.Folder, "GRC.ppen")), Is.True);
            Assert.That(await RunIofXmlCommandAsync(null), Is.EqualTo("GRC"));

            // Returns the name of the file with which the dialog opens. The user exports with a new name, or cancels when it is null.
            async Task<string?> RunIofXmlCommandAsync(string? newFileName)
            {
                string? fileName = null;
                openEvent.Answer = async dialog => {
                    PrintAndExportDialogViewModel printAndExport = (PrintAndExportDialogViewModel)dialog;
                    fileName = printAndExport.FilesTab.FileName;
                    if (newFileName == null)
                        return false;
                    printAndExport.FilesTab.FileName = newFileName;
                    await printAndExport.RunCommand.ExecuteAsync(null);
                    return true;
                };
                await openEvent.ViewModel.PrintAndExportCommand.ExecuteAsync(PrintAndExportStart.IofXml);
                return fileName;
            }
        }

        /// <summary>The courses of an event are kept without those that the event does not have any more, and all the courses stay all the courses.</summary>
        [Test]
        public void CoursesFollowTheEvent()
        {
            EventDB eventDB = openEvent.Controller.GetEventDB();
            Id<Course> course = openEvent.FindCourse("Course 1"), otherCourse = openEvent.FindCourse("Course 2");
            PrintAndExportDialogViewModel some = OpenDialog(PrintAndExportStart.CoursePdf), all = OpenDialog(PrintAndExportStart.CourseSvg);
            some.ContentTab.SelectCourses(new[] { Id<Course>.None, course, otherCourse }, new Dictionary<Id<Course>, VariationChoices>());
            eventChoices.Remember(some.CreateRequest());
            eventChoices.Remember(all.CreateRequest());

            UndoMgr undoMgr = openEvent.Controller.GetUndoMgr();
            undoMgr.BeginCommand(1, "delete");
            ChangeEvent.DeleteCourse(eventDB, course);
            Id<Course> newCourse = ChangeEvent.CreateCourse(eventDB, CourseKind.Normal, "New", ControlLabelKind.Sequence, 0, "", 10000, -1, null, DescriptionKind.Symbols, 0, false, false);
            undoMgr.EndCommand(1);

            Assert.That(OpenDialog(PrintAndExportStart.CoursePdf).Courses.CourseIds, Is.EqualTo(new[] { Id<Course>.None, otherCourse }));
            CourseSelection courses = OpenDialog(PrintAndExportStart.CourseSvg).Courses;
            Assert.That(courses.CourseIds, Does.Contain(newCourse).And.Not.Contain(course));
            Assert.That(courses.IsAllCourses, Is.True);
            openEvent.Controller.Undo();
        }

        /// <summary>The designer shows the dialog and each tab without an event.</summary>
        [Test]
        public void DesignerShowsEachTab()
        {
            foreach (PrintAndExportTabViewModel tab in new PrintAndExportDialogViewModel().Tabs) {
                object ofDesigner = Activator.CreateInstance(tab.GetType())!;
                foreach (PropertyInfo property in tab.GetType().GetProperties().Where(property => property.GetIndexParameters().Length == 0))
                    Assert.DoesNotThrow(() => property.GetValue(ofDesigner), tab.GetType().Name + "." + property.Name);
            }
        }

        // ===== The tabs =====

        /// <summary>A route shows only the tabs of its own settings.</summary>
        /// <param name="content">The content.</param>
        /// <param name="destination">The destination.</param>
        /// <param name="tabs">The names of the tabs.</param>
        [TestCase(PrintContent.Courses, "printer", "content destination route page job")]
        [TestCase(PrintContent.Courses, "file:pdf", "content destination route page files format")]
        [TestCase(PrintContent.Courses, "file:svg", "content destination route page files format")]
        [TestCase(PrintContent.Courses, "file:separated-tiff", "content destination route page files format")]
        [TestCase(PrintContent.Courses, "file:image", "content destination route page files format")]
        [TestCase(PrintContent.Courses, "file:map-file", "content destination route files format")]
        [TestCase(PrintContent.Courses, "file:iof-xml", "content destination route files format")]
        [TestCase(PrintContent.Courses, "file:gpx", "content destination route files format")]
        [TestCase(PrintContent.Courses, "file:kml", "content destination route files")]
        [TestCase(PrintContent.Courses, "file:route-gadget", "content destination route files format")]
        [TestCase(PrintContent.Descriptions, "printer", "content destination route page")]
        [TestCase(PrintContent.Descriptions, "file:pdf", "content destination route page files")]
        [TestCase(PrintContent.PunchCards, "printer", "content destination route page")]
        [TestCase(PrintContent.PunchCards, "file:pdf", "content destination route page files")]
        public void RouteShowsTheTabsOfItsSettings(PrintContent content, string destination, string tabs)
        {
            if (destination == "file:separated-tiff")
                openEvent.Show(MapPresentation.ScreenedLaserPrinting);
            PrintAndExportDialogViewModel dialog = OpenDialog(null);
            Select(dialog, content, destination);
            Assert.That(DescribeTabs(dialog, tab => tab.HasChoices), Is.EqualTo(tabs));

            // The button Next goes through them, and ends at the last.
            List<PrintAndExportTabViewModel> visited = new List<PrintAndExportTabViewModel> { dialog.SelectedTab };
            while (dialog.NextCommand.CanExecute(null)) {
                dialog.NextCommand.Execute(null);
                visited.Add(dialog.SelectedTab);
            }
            Assert.That(DescribeTabs(dialog, visited.Contains), Is.EqualTo(tabs));
            Assert.That(visited, Has.All.Matches<PrintAndExportTabViewModel>(tab => tab.Summary.Count > 0));
        }

        /// <summary>The descriptions go to the printer or into a PDF, and a content gets its last destination back.</summary>
        [Test]
        public void ContentLimitsTheDestinationsAndKeepsItsOwn()
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.CourseSvg);
            Assert.That(dialog.DestinationTab.PageFiles.Concat(dialog.DestinationTab.DataFiles).Count(), Is.EqualTo(9));

            dialog.ContentTab.Contents[1].IsSelected = true;
            Assert.That(dialog.Content, Is.EqualTo(PrintContent.Descriptions));
            Assert.That(dialog.DestinationTab.Printers, Has.Count.EqualTo(1));
            Assert.That(dialog.DestinationTab.PageFiles, Has.Count.EqualTo(1));
            Assert.That(dialog.DestinationTab.DataFiles, Is.Empty);

            dialog.ContentTab.Contents[0].IsSelected = true;
            Assert.That(dialog.Route.Destination.Id, Is.EqualTo("file:svg"));
        }

        /// <summary>A choice marks the tabs whose choices it changes, and a mark goes when the user opens the tab.</summary>
        [Test]
        public void ChangedTabIsMarkedUntilItIsOpened()
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.CoursePdf);
            dialog.NextCommand.Execute(null);
            dialog.DestinationTab.PageFiles.Single(option => option.Name.Key!.EndsWith("Image")).IsSelected = true;
            Assert.That(DescribeTabs(dialog, tab => tab.HasUnseenChange), Is.EqualTo("route page files format"));

            dialog.NextCommand.Execute(null);
            Assert.That(DescribeTabs(dialog, tab => tab.HasUnseenChange), Is.EqualTo("page files format"));

            dialog.SelectedTabIndex = dialog.Tabs.ToList().IndexOf(dialog.FilesTab);
            dialog.FilesTab.Subfolder = "maps";
            Assert.That(DescribeTabs(dialog, tab => tab.HasUnseenChange), Is.EqualTo("page format"));
        }

        /// <summary>A route keeps its settings while the user tries another one.</summary>
        [Test]
        public void RouteKeepsItsSettingsInTheDialog()
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.PrintCourses);
            dialog.JobTab.Copies = 3;
            dialog.SelectDestination(PrintDestination.OfFiles(PrintFormat.Pdf));
            Assert.That(dialog.JobTab.HasChoices, Is.False);
            dialog.SelectDestination(PrintDestination.Printer);
            Assert.That(dialog.JobTab.Copies, Is.EqualTo(3));
        }

        /// <summary>
        /// The tab of the content names the presentation, and asks whether the map exchanges are on one map, as the event has a course with some.
        /// A route that draws no presentation has neither.
        /// </summary>
        [Test]
        public void ContentTabTellsThePresentation()
        {
            openEvent.Show(MapPresentation.PlatePrinting);
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.CourseImages);
            Assert.That(dialog.ContentTab.PresentationName, Is.EqualTo(new TextReference("Presentation_plate-printing")));
            Assert.That(dialog.ContentTab.Summary.Last(), Is.EqualTo(new TextReference("Presentation_plate-printing")));

            openEvent.Show(eveningMap);
            dialog = OpenDialog(PrintAndExportStart.CoursePdf);
            Assert.That(dialog.ContentTab.PresentationName, Is.EqualTo(TextReference.Literal("Evening map")));
            Assert.That((dialog.ContentTab.HasPresentation, dialog.ContentTab.HasMapExchangeChoice), Is.EqualTo((true, true)));

            foreach (PrintAndExportStart start in new[] { PrintAndExportStart.IofXml, PrintAndExportStart.DescriptionPdf }) {
                dialog = OpenDialog(start);
                Assert.That((dialog.ContentTab.HasPresentation, dialog.ContentTab.HasMapExchangeChoice, dialog.CreateRequest().Presentation), Is.EqualTo((false, false, (MapPresentation?)null)));
            }
        }

        /// <summary>The button names the presentation that goes out, with the changes that the map view shows, and only its action when there is none.</summary>
        [Test]
        public void ButtonNamesThePresentation()
        {
            TextReference print = new TextReference("PrintCourses_okButton_Text"), export = new TextReference("PrintAndExport_exportButton");
            openEvent.Show(MapPresentation.PlatePrinting);
            Assert.That(OpenDialog(PrintAndExportStart.PrintCourses).RunName, Is.EqualTo(new TextReference("PrintAndExport_nameOf", print, new TextReference("Presentation_plate-printing"))));

            openEvent.Show(eveningMap with { HasBaseMap = false });
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.CourseSvg);
            Assert.That(dialog.RunName, Is.EqualTo(new TextReference("PrintAndExport_nameOf", export, TextReference.Literal("Evening map"))));
            Assert.That(dialog.CreateRequest().Presentation, Is.EqualTo(eveningMap with { HasBaseMap = false }));
            dialog.SelectDestination(PrintDestination.OfFiles(PrintFormat.Kml));
            Assert.That(dialog.RunName, Is.EqualTo(export));
            dialog.SelectContent(PrintContent.PunchCards);
            Assert.That(dialog.RunName, Is.EqualTo(print));
        }

        /// <summary>The bottom row tells who draws the pages and makes the dots, and the colors and the samples that the destination gets.</summary>
        /// <param name="route">The route.</param>
        /// <param name="content">The content.</param>
        /// <param name="presentationId">The identifier of the presentation that the map view shows.</param>
        /// <param name="effects">The texts of the bottom row.</param>
        [TestCase("system-raster", PrintContent.Courses, "display", "ApplicationDraws DriverReducesDepth Rgb")]
        [TestCase("system-raster", PrintContent.Courses, "plate-printing", "ApplicationDraws DriverReducesDepth PrintInRgb")]
        [TestCase("image-file", PrintContent.Courses, "display", "ApplicationDraws Rgb 200×200")]
        [TestCase("image-file", PrintContent.Courses, "plate-printing", "ApplicationDraws PrintInRgb 200×200")]
        [TestCase("pdf-file", PrintContent.Courses, "display", "ReaderDraws Rgb")]
        [TestCase("pdf-file", PrintContent.Courses, "process-tones", "ReaderDraws Cmyk")]
        [TestCase("pdf-file", PrintContent.Courses, "plate-printing", "ReaderDraws SpotColors")]
        [TestCase("svg-file", PrintContent.Courses, "display", "ReaderDraws Rgb")]
        [TestCase("svg-file", PrintContent.Courses, "process-tones", "ReaderDraws CmykAndRgb")]
        [TestCase("separated-tiff-file", PrintContent.Courses, "screened-laser-printing", "ApplicationDraws MethodsApply Cmyk 1200×600")]
        [TestCase("kml-file", PrintContent.Courses, "display", "Data")]
        [TestCase("system-raster", PrintContent.Descriptions, "display", "ApplicationDraws DriverReducesDepth PrintInRgb")]
        [TestCase("pdf-file", PrintContent.Descriptions, "process-tones", "ReaderDraws Rgb")]
        public void BottomRowTellsWhatTheRouteDoes(string route, PrintContent content, string presentationId, string effects)
        {
            openEvent.Show(OpenEvent.Presentations.All.Single(presentation => presentation.Id == presentationId));
            PrintAndExportDialogViewModel dialog = OpenDialog(null);
            Select(dialog, content, openEvent.CreateRunner().FindRoutes(content).Single(candidate => candidate.Id == route).Destination.Id);
            Assert.That(string.Join(" ", dialog.Effects.Select(effect => (effect.Key == "PrintAndExport_samples") ? string.Join("×", effect.Arguments) : effect.Key!.Replace("PrintAndExport_effect_", ""))), Is.EqualTo(effects));
        }

        /// <summary>A resolution that is no number gives the default resolution.</summary>
        [Test]
        public void ResolutionThatIsNoNumberIsTheDefault()
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.CourseImages);
            dialog.FormatTab.ImageResolutionText = "72.5";
            Assert.That(dialog.CreateRequest().RouteSettings.ImageResolution, Is.EqualTo(72.5F));
            foreach (string text in new[] { "", "many", "0", "-5" }) {
                dialog.FormatTab.ImageResolutionText = text;
                Assert.That(dialog.CreateRequest().RouteSettings.ImageResolution, Is.EqualTo(200F), text);
            }
        }

        /// <summary>The paper of the descriptions changes with the paper size control.</summary>
        [Test]
        public void PaperIsThatOfTheControl()
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.PrintDescriptions);
            dialog.PageTab.Paper.PaperWidth = 1169;
            dialog.PageTab.Paper.PaperHeight = 1654;
            dialog.PageTab.Paper.Landscape = true;
            dialog.PageTab.Paper.PaperMarginLeft = 55;

            PrintingPaperSizeWithMargins paper = dialog.CreateRequest().RouteSettings.Paper;
            Assert.That((paper.PaperSize.Name, paper.PaperSize.Landscape, paper.MarginSize.LeftInHundreths), Is.EqualTo(("A3", true, 55F)));
            Assert.That(dialog.PageTab.Summary.Select(text => text.ToString()), Is.EqualTo(new[] { "A3", MiscText.Landscape }));
        }

        /// <summary>The tab of the files shows the whole path of the folder, and whether the export makes the folder.</summary>
        [Test]
        public void FilesTabShowsThePathOfTheFolder()
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.CoursePdf);
            Assert.That(dialog.FilesTab.FolderPath, Is.EqualTo(new TextReference("PrintAndExport_folderPath", openEvent.Folder)));

            List<string?> changes = new List<string?>();
            dialog.FilesTab.PropertyChanged += (sender, change) => changes.Add(change.PropertyName);
            dialog.FilesTab.Subfolder = " ../maps ";
            Assert.That(changes, Does.Contain(nameof(dialog.FilesTab.FolderPath)));
            string folder = Path.Combine(Path.GetDirectoryName(openEvent.Folder)!, "maps");
            Assert.That(dialog.FilesTab.FolderPath, Is.EqualTo(new TextReference("PrintAndExport_newFolderPath", folder)));
            Assert.That(dialog.FilesTab.Summary.Skip(1).Select(text => text.ToString()), Is.EqualTo(new[] { "PrintAndExport_eventFileFolder", "../maps" }));

            dialog.FilesTab.HasEventSubfolder = true;
            Assert.That(dialog.FilesTab.FolderPath, Is.EqualTo(new TextReference("PrintAndExport_newFolderPath", Path.Combine(folder, "GRC"))));

            dialog.FilesTab.IsOtherFolder = true;
            Assert.That(dialog.FilesTab.Summary.Last().ToString(), Is.EqualTo(Path.Combine(openEvent.Folder, "../maps", "GRC")));
            dialog.FilesTab.OtherFolder = "";
            Assert.That(dialog.FilesTab.FolderPath, Is.EqualTo(TextReference.Literal("")));
        }

        /// <summary>The tab of the destinations shows the printer that NotPurplePen has selected, where it can select one.</summary>
        [Test]
        public async Task DestinationTabShowsThePrinter()
        {
            Assert.That(OpenDialog(PrintAndExportStart.PrintCourses).DestinationTab.ChangePrinterCommand.CanExecute(null), Is.False);

            openEvent.Printing = new StandInPrinting(printUsingPdf: false);
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.PrintCourses);
            Assert.That(dialog.DestinationTab.Summary.Single().ToString(), Is.EqualTo("Printer 1"));
            await dialog.DestinationTab.ChangePrinterCommand.ExecuteAsync(null);
            Assert.That(dialog.DestinationTab.Summary.Single().ToString(), Is.EqualTo("Printer 2"));
        }

        // ===== The run =====

        /// <summary>A request that has an obstacle cannot run, and the bottom row tells why.</summary>
        [Test]
        public void ObstacleStopsTheRun()
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.PrintCourses);
            Assert.That(dialog.RunCommand.CanExecute(null) && dialog.PreviewCommand.CanExecute(null), Is.True);

            dialog.ContentTab.SelectCourses(Array.Empty<Id<Course>>(), new Dictionary<Id<Course>, VariationChoices>());
            dialog.Update();
            Assert.That(dialog.Findings.Select(finding => finding.Text.ToString()), Is.EqualTo(new[] { MiscText.NoCoursesSelected }));
            Assert.That(dialog.RunCommand.CanExecute(null) || dialog.PreviewCommand.CanExecute(null), Is.False);
        }

        /// <summary>
        /// The dialog tells how many palette colors of the map the presentation in IOF colors needs identified, and opens the identification.
        /// The run is available after the user has confirmed an answer for each.
        /// </summary>
        [Test]
        public async Task MissingAnswersOfTheMapColorsStopTheRun()
        {
            openEvent.Show(MapPresentation.ProcessTones with { MapColors = PresentationMapColors.IofColors });
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.CoursePdf);
            dialog.ContentTab.SelectCourses(new[] { openEvent.FindCourse("Course 1") }, new Dictionary<Id<Course>, VariationChoices>());
            int count = openEvent.Controller.GetMapColorsToIdentify().Count;
            AssertMissing(count);

            await dialog.IdentifyMapColorsCommand.ExecuteAsync(null);
            AssertMissing(count);

            int missingCount = 0;
            openEvent.Answer = view => {
                MapColorIdentificationDialogViewModel identification = (MapColorIdentificationDialogViewModel)view;
                identification.ConfirmSuggestionsCommand.Execute(null);
                missingCount = identification.Rows.Count(row => !row.IsConfirmed);
                return Task.FromResult(true);
            };
            await dialog.IdentifyMapColorsCommand.ExecuteAsync(null);
            Assert.That(missingCount, Is.InRange(1, count - 1), "some palette colors have no suggestion");
            AssertMissing(missingCount);

            openEvent.Answer = view => {
                foreach (MapColorRow row in ((MapColorIdentificationDialogViewModel)view).Rows.Where(row => !row.IsConfirmed))
                    row.SelectedOption = row.Options.Single(option => option.Answer?.Equals(MapColorAnswer.OwnColor) == true);
                return Task.FromResult(true);
            };
            await dialog.IdentifyMapColorsCommand.ExecuteAsync(null);
            Assert.That(dialog.Findings, Is.Empty);
            await dialog.RunCommand.ExecuteAsync(null);
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] { "Course 1.pdf" }));

            void AssertMissing(int expectedCount)
            {
                Assert.That(dialog.Findings, Is.EqualTo(new[] { new OutputFinding(TextReference.Literal(string.Format(MiscText.MapColorsAreNotIdentified, expectedCount)), IsObstacle: true, IsOfMapColorIdentification: true) }));
                Assert.That(dialog.RunCommand.CanExecute(null) || dialog.PreviewCommand.CanExecute(null), Is.False);
            }
        }

        /// <summary>When the printing fails, the dialog tells the reason and stays open, and the user can try again.</summary>
        [Test]
        public async Task FailedRunKeepsTheDialogOpen()
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.PunchCardPdf);
            dialog.SelectDestination(PrintDestination.Printer);
            bool isCompleted = false;
            dialog.Completed += () => isCompleted = true;

            openEvent.Printing!.Error = new IOException("no paper");
            await dialog.RunCommand.ExecuteAsync(null);
            Assert.That(openEvent.Messages, Has.Count.EqualTo(1));
            Assert.That(openEvent.Messages[0], Does.Contain("GRC").And.EndWith("no paper"));
            Assert.That((isCompleted, dialog.IsRunning), Is.EqualTo((false, false)));

            openEvent.Printing.Error = null;
            await dialog.RunCommand.ExecuteAsync(null);
            Assert.That(isCompleted, Is.True);
            Assert.That(openEvent.Printing.Jobs, Has.Count.EqualTo(1));
        }

        /// <summary>The dialog asks before it overwrites files, shows them on the tab of the files, and stays open when the user declines.</summary>
        [Test]
        public async Task OverwritingIsAsked()
        {
            string file = Path.Combine(openEvent.Folder, "GRC.xml");
            File.WriteAllText(file, "old");
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.IofXml);
            bool isCompleted = false;
            dialog.Completed += () => isCompleted = true;
            Assert.That(dialog.FilesTab.ExistingFiles, Is.Empty, "the tab is not open");
            dialog.SelectedTabIndex = dialog.Tabs.ToList().IndexOf(dialog.FilesTab);
            Assert.That(dialog.FilesTab.ExistingFiles, Is.EqualTo(new[] { "GRC.xml" }));

            IReadOnlyList<string>? asked = null;
            bool isAccepted = false;
            openEvent.Answer = question => {
                asked = ((OverwritingFilesDialogViewModel)question).Filenames;
                return Task.FromResult(isAccepted);
            };
            await dialog.RunCommand.ExecuteAsync(null);
            Assert.That(asked, Is.EqualTo(new[] { file }));
            Assert.That(isCompleted, Is.False);
            Assert.That(File.ReadAllText(file), Is.EqualTo("old"));

            isAccepted = true;
            await dialog.RunCommand.ExecuteAsync(null);
            Assert.That(isCompleted, Is.True);
            Assert.That(File.ReadAllText(file), Does.Contain("CourseData"));
        }

        /// <summary>
        /// The dialog asks about objects that are not drawn before it draws the map, and neither for a file without the map nor for a presentation
        /// without the base map.
        /// </summary>
        [Test]
        public async Task MapIsConfirmedWhenItIsDrawn()
        {
            int questions = 0;
            Func<Task<bool>> declineMapAsync = () => {
                ++questions;
                return Task.FromResult(false);
            };
            PrintAndExportDialogViewModel dialog = openEvent.OpenDialog(PrintAndExportStart.PrintCourses, eventChoices, declineMapAsync);
            await dialog.RunCommand.ExecuteAsync(null);
            Assert.That(questions, Is.EqualTo(1));
            Assert.That(openEvent.Printing!.Jobs, Is.Empty);

            dialog.SelectDestination(PrintDestination.OfFiles(PrintFormat.IofXml));
            await dialog.RunCommand.ExecuteAsync(null);
            Assert.That(Path.Combine(openEvent.Folder, "GRC.xml"), Does.Exist);
            openEvent.Show(MapPresentation.ProcessTones with { HasBaseMap = false });
            await openEvent.OpenDialog(PrintAndExportStart.PrintCourses, eventChoices, declineMapAsync).RunCommand.ExecuteAsync(null);
            Assert.That(openEvent.Printing.Jobs, Has.Count.EqualTo(1));
            Assert.That(questions, Is.EqualTo(1));
        }

        /// <summary>The preview shows the pages of the request.</summary>
        [Test]
        public async Task PreviewShowsThePages()
        {
            int pages = 0;
            openEvent.Answer = preview => {
                pages = ((PrintPreviewDialogViewModel)preview).PageCount;
                return Task.FromResult(true);
            };
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.PrintCourses);
            dialog.ContentTab.SelectCourses(new[] { openEvent.FindCourse("Course 1"), openEvent.FindCourse("Exchg") }, new Dictionary<Id<Course>, VariationChoices>());
            dialog.JobTab.Copies = 2;
            await dialog.PreviewCommand.ExecuteAsync(null);
            Assert.That(pages, Is.EqualTo(3));

            dialog.SelectDestination(PrintDestination.OfFiles(PrintFormat.Gpx));
            Assert.That(dialog.PreviewCommand.CanExecute(null), Is.False, "a file with course data has no pages");
        }

        /// <summary>
        /// The preview converts the colors as the output does: as the medium of the presentation, and without a presentation a print as the paper
        /// and a PDF as the display.
        /// </summary>
        [Test]
        public async Task PreviewConvertsTheColorsAsTheOutput()
        {
            IColorConverter? colorConverter = null;
            openEvent.Answer = preview => {
                colorConverter = ((PrintPreviewDialogViewModel)preview).ColorConverter;
                return Task.FromResult(true);
            };
            foreach ((MapPresentation presentation, IColorConverter expected) in new (MapPresentation, IColorConverter)[] { (MapPresentation.Display, DisplayColorConverter.Instance), (MapPresentation.ProcessTones, PaperColorConverter.Instance) }) {
                openEvent.Show(presentation);
                await AssertPreviewHasColorsAsync(PrintAndExportStart.PrintCourses, expected);
                await AssertPreviewHasColorsAsync(PrintAndExportStart.CoursePdf, expected);
                await AssertPreviewHasColorsAsync(PrintAndExportStart.PrintDescriptions, PaperColorConverter.Instance);
                await AssertPreviewHasColorsAsync(PrintAndExportStart.PrintPunchCards, PaperColorConverter.Instance);
                await AssertPreviewHasColorsAsync(PrintAndExportStart.DescriptionPdf, DisplayColorConverter.Instance);
                await AssertPreviewHasColorsAsync(PrintAndExportStart.PunchCardPdf, DisplayColorConverter.Instance);
            }

            async Task AssertPreviewHasColorsAsync(PrintAndExportStart start, IColorConverter expected)
            {
                PrintAndExportDialogViewModel dialog = OpenDialog(start);
                dialog.ContentTab.SelectCourses(new[] { openEvent.FindCourse("Course 1") }, new Dictionary<Id<Course>, VariationChoices>());
                colorConverter = null;
                await dialog.PreviewCommand.ExecuteAsync(null);
                Assert.That(colorConverter, Is.SameAs(expected));
            }
        }

        // ===== The texts =====

        /// <summary>
        /// Each text that the dialog names is among the English and the Finnish texts of the user interface, with a place for each of
        /// its values.
        /// </summary>
        [Test]
        public void TextsExist()
        {
            Dictionary<string, string> english = ReadTexts("UIText.resx"), finnish = ReadTexts("UIText.fi.resx");
            HashSet<TextReference> texts = new HashSet<TextReference>();
            foreach (bool printUsingPdf in new[] { true, false }) {
                PrintAndExportDialogViewModel dialog;
                foreach (RouteCase route in RouteCase.All.Where(route => route.PrintUsingPdf == printUsingPdf || route.Files.Count > 0)) {
                    dialog = route.OpenDialog(openEvent, null);
                    AddTexts(dialog, texts);
                    if (dialog.PageTab.HasPrintAreaChoice)
                        dialog.PageTab.PrintAreaIndex = 1;
                    if (dialog.PageTab.HasTurnChoice)
                        dialog.PageTab.TurnsWidePage = true;
                    dialog.JobTab.Copies = 2;
                    dialog.FilesTab.IsMapFileFolder = true;
                    dialog.FilesTab.Subfolder = "new";
                    dialog.FormatTab.WorldFile = true;
                    dialog.ContentTab.SelectCourses(new[] { openEvent.FindCourse("Course 1") }, new Dictionary<Id<Course>, VariationChoices>());
                    dialog.Update();
                    AddTexts(dialog, texts);
                }

                openEvent.Show(eveningMap);
                AddTexts(OpenDialog(PrintAndExportStart.CoursePdf), texts);
                dialog = OpenDialog(PrintAndExportStart.Publish);
                AddTexts(dialog, texts);
                dialog.FilesTab.OtherFolder = "missing";
                dialog.FilesTab.IsOtherFolder = true;
                AddTexts(dialog, texts);
                texts.UnionWith(dialog.Findings.Select(finding => finding.Text));
            }

            texts.UnionWith(texts.SelectMany(text => text.Arguments).OfType<TextReference>().ToArray());
            Assert.That(texts, Has.Count.GreaterThan(70));
            foreach (TextReference text in texts.Where(text => text.Key != null)) {
                foreach (Dictionary<string, string> language in new[] { english, finnish }) {
                    Assert.That(language, Does.ContainKey(text.Key!));
                    Assert.That(Regex.Matches(language[text.Key!], @"\{\d\}").Select(match => match.Value).Distinct().Count(), Is.EqualTo(text.Arguments.Count), text.Key);
                }
            }
        }

        // The texts that a dialog names now.
        private static void AddTexts(PrintAndExportDialogViewModel dialog, HashSet<TextReference> texts)
        {
            texts.UnionWith(dialog.Tabs.Select(tab => tab.Title));
            texts.UnionWith(dialog.Tabs.SelectMany(tab => tab.Summary));
            texts.UnionWith(dialog.Effects);
            texts.Add(dialog.RunName);
            foreach (PrintAndExportOption option in new[] { dialog.ContentTab.Contents, dialog.DestinationTab.Presets, dialog.DestinationTab.Printers, dialog.DestinationTab.PageFiles, dialog.DestinationTab.DataFiles, dialog.RouteTab.Routes }.SelectMany(options => options)) {
                texts.Add(option.Name);
                if (option.Description != null)
                    texts.Add(option.Description);
            }
            texts.UnionWith(dialog.DestinationTab.Presets.Select(preset => preset.OutputNames).Append(dialog.DestinationTab.DeletePresetName));
            texts.UnionWith(dialog.DestinationTab.Presets.SelectMany(preset => preset.Outputs).Select(output => output.Name));
            texts.UnionWith(new[] { dialog.ContentTab.PresentationName, dialog.FilesTab.EventSubfolderChoice, dialog.FilesTab.FolderPath });
        }

        private static Dictionary<string, string> ReadTexts(string file)
        {
            return XDocument.Load(Path.Combine(OpenEvent.FindSources(), "AvPurplePen", file)).Root!.Elements("data").ToDictionary(data => data.Attribute("name")!.Value, data => data.Element("value")!.Value);
        }

        // ===== Helpers =====

        // Opens the dialog with the last choices in the user settings.
        // start: the start, or null for the last use.
        private PrintAndExportDialogViewModel OpenDialog(PrintAndExportStart? start)
        {
            return openEvent.OpenDialog(start, eventChoices);
        }

        // Writes a use of a route into the user settings.
        // content: the content.
        // destination: the destination.
        private void Remember(PrintContent content, string destination)
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(null);
            Select(dialog, content, destination);
            PrintAndExportMemory memory = PrintAndExportMemory.ReadFrom(UserSettings.Current);
            memory.Remember(dialog.CreateRequest());
            memory.WriteTo(UserSettings.Current);
        }

        private void Select(PrintAndExportDialogViewModel dialog, PrintContent content, string destination)
        {
            dialog.SelectContent(content);
            dialog.SelectDestination(openEvent.CreateRunner().FindRoutes(content).Select(route => route.Destination).First(candidate => candidate.Id == destination));
        }

        // The names of the tabs that a condition picks.
        private static string DescribeTabs(PrintAndExportDialogViewModel dialog, Func<PrintAndExportTabViewModel, bool> isPicked)
        {
            return string.Join(" ", dialog.Tabs.Where(isPicked).Select(tab => tab.Title.Key!.Replace("PrintAndExport_", "").Replace("Tab", "")));
        }
    }
}
