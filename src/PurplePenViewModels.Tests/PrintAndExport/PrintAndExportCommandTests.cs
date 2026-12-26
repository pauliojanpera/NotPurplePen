// PrintAndExportCommandTests.cs
//
// Tests of the commands of the File menu that print and export.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Uses the commands as the user does. Each has a recipe of its own, whose choices the recipe panel asks before one run.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class PrintAndExportCommandTests : RecipePanelTestBase
    {
        // ===== What the commands ask =====

        /// <summary>The commands, with the content and the destination of each, and the questions of the panel.</summary>
        public static readonly TestCaseData[] Commands = {
            Command(nameof(PrintAndExportStart.PrintCourses), PrintContent.Courses, "printer", "Content Page JobAndFiles"),
            Command(nameof(PrintAndExportStart.PrintDescriptions), PrintContent.Descriptions, "printer", "Content Page"),
            Command(nameof(PrintAndExportStart.PrintPunchCards), PrintContent.PunchCards, "printer", "Content Page"),
            Command(nameof(PrintAndExportStart.CoursePdf), PrintContent.Courses, "file:pdf", "Content Page JobAndFiles"),
            Command(nameof(PrintAndExportStart.DescriptionPdf), PrintContent.Descriptions, "file:pdf", "Content Page JobAndFiles"),
            Command(nameof(PrintAndExportStart.PunchCardPdf), PrintContent.PunchCards, "file:pdf", "Content Page JobAndFiles"),
            Command(nameof(PrintAndExportStart.CourseSvg), PrintContent.Courses, "file:svg", "Content Page JobAndFiles"),
            Command(nameof(PrintAndExportStart.CourseImages), PrintContent.Courses, "file:image", "Content Page JobAndFiles"),
            Command(nameof(PrintAndExportStart.CourseMapFiles), PrintContent.Courses, "file:map-file", "Content JobAndFiles"),
            Command(nameof(PrintAndExportStart.IofXml), PrintContent.Courses, "file:iof-xml", "Content JobAndFiles"),
            Command(nameof(PrintAndExportStart.Gpx), PrintContent.Courses, "file:gpx", "Content JobAndFiles"),
            Command(nameof(PrintAndExportStart.Kml), PrintContent.Courses, "file:kml", "Content JobAndFiles"),
            Command(nameof(PrintAndExportStart.RouteGadget), PrintContent.Courses, "file:route-gadget", "Content JobAndFiles"),
        };

        private static TestCaseData Command(string name, PrintContent content, string destination, string questions)
        {
            return new TestCaseData(typeof(PrintAndExportStart).GetProperty(name)!.GetValue(null), content, destination, questions).SetArgDisplayNames(name);
        }

        /// <summary>
        /// Each command opens the panel with its content and its destination, and asks the choices of the run that concern them. The map view
        /// shows what it showed. The default view is there again when the user closes the panel.
        /// </summary>
        /// <param name="command">The command.</param>
        /// <param name="content">Its content.</param>
        /// <param name="destination">The identifier of its destination.</param>
        /// <param name="questions">The steps that the panel asks.</param>
        [TestCaseSource(nameof(Commands))]
        public void CommandAsksTheChoicesOfItsRun(PrintAndExportStart command, PrintContent content, string destination, string questions)
        {
            // The last run of the user had another content and another destination.
            Remember(openEvent.CreateRequest("pdf-file", MapPresentation.ProcessTones, content: (content == PrintContent.Descriptions) ? PrintContent.Courses : PrintContent.Descriptions));

            openEvent.OpenPanel(command);
            Assert.That((Panel.Recipe.Content, Panel.Recipe.Destination, Panel.IsShown, Panel.IsAsking), Is.EqualTo((content, destination, true, true)));
            Assert.That(string.Join(" ", Panel.ShownSteps.Cast<RecipeStepViewModel>().Select(step => step.Step)), Is.EqualTo(questions));
            Assert.That((Panel.SelectedStep, Panel.Steps.Any(step => step.HasMoved)), Is.EqualTo(((RecipePanelStepViewModel)Panel.ContentStep, false)));
            Assert.That((Panel.HasNameRow, Panel.HasAskChoice), Is.EqualTo((false, false)), "the recipe has no name and no next time");
            Assert.That(Panel.RecipeName.ToString(), Is.EqualTo("PrintAndExport_content_" + content + " · " + Destinations.Single(option => option.IsSelected).Name));
            Assert.That(Window.RunName.ToString(), Is.EqualTo((destination == "printer") ? "Recipe_withDots(Recipe_print)" : "Recipe_withDots(Recipe_export)"));
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(MapPresentation.Display));

            Panel.HideCommand.Execute(null);
            Assert.That((Window.HasRecipe, Panel.IsShown, Panel.IsAsking), Is.EqualTo((false, false, false)));
        }

        /// <summary>The images are of the kind that can have the look of the map view: those of the depth-reduced TIFF, or the others.</summary>
        [Test]
        public void ImagesAreOfTheKindOfTheLook()
        {
            foreach ((string id, string route) in new[] { (Recipe.ScreenedLaserPrintingId, "separated-tiff-file"), (Recipe.PlatePrintingId, "image-file") }) {
                Select(id);
                openEvent.OpenPanel(PrintAndExportStart.CourseImages);
                Assert.That((Panel.Recipe.Route, Panel.SelectedStep), Is.EqualTo((route, (RecipePanelStepViewModel)Panel.ContentStep)));
            }
        }

        /// <summary>
        /// The depth-reduced TIFF is for the device whose dots the map view shows, also when the selected recipe draws no map, and not for the
        /// device of the last TIFF.
        /// </summary>
        [Test]
        public void TiffIsForTheDeviceOfTheMapView()
        {
            string kirjuri = DeviceProfiles.Write(new DeviceProfile("Kirjuri", 600, 600, Colorant.ProcessColorants));
            foreach (string device in new[] { kirjuri, DeviceProfiles.BrotherMfcL9550CdwId }) {
                openEvent.SelectRecipeOf(MapPresentation.ScreenedLaserPrinting, device);
                Window.SelectRecipeCommand.Execute(new Recipe { Name = "Waypoints", Destination = "file:gpx", Route = "gpx-file" });
                openEvent.OpenPanel(PrintAndExportStart.CourseImages);
                PrintAndExportRequest request = Panel.CreateRequest();
                Assert.That((request.Route, request.RouteSettings.TargetDevice, Panel.DestinationTab.TargetDevice.Device?.Id), Is.EqualTo(("separated-tiff-file", device, device)));
                Assert.That(Shown.Drawing.ScreenedView!.TargetDevice, Is.EqualTo(DeviceProfiles.Find(device)));
                Remember(request);
            }
        }

        /// <summary>
        /// When the destination of a command cannot have the look that the map view shows, the panel opens in the step of the destinations, with
        /// one that can have it, and tells why the others cannot. The control descriptions have no look.
        /// </summary>
        [Test]
        public void DestinationThatCannotHaveTheLookIsAsked()
        {
            Select(Recipe.ScreenedLaserPrintingId);
            foreach (PrintAndExportStart command in new[] { PrintAndExportStart.CoursePdf, PrintAndExportStart.PrintCourses }) {
                openEvent.OpenPanel(command);
                Assert.That((Panel.Recipe.Route, Panel.SelectedStep), Is.EqualTo(("separated-tiff-file", (RecipePanelStepViewModel)Step(RecipeStep.Destination))));
                Assert.That(Shown.Drawing.Presentation, Is.EqualTo(MapPresentation.ScreenedLaserPrinting));
                PrintAndExportOption[] options = Panel.DestinationTab.Printers.Concat(Panel.DestinationTab.PageFiles).ToArray();
                Assert.That(options.Where(option => option.IsAvailable).Select(option => option.Name.Key), Is.EqualTo(new[] { "PrintAndExport_destination_SeparatedTiff" }));
                Assert.That(options.Where(option => !option.IsAvailable).Select(option => option.Obstacle), Is.All.EqualTo(TextReference.Literal(MiscText.RouteTakesNoReducedPresentation)));
                Assert.That(Panel.DestinationTab.DataFiles.Select(option => option.IsAvailable), Is.All.True, "the course data has no look");
                Assert.That((Panel.DestinationTab.CanChangePrinter, Panel.DestinationTab.AsksPrinterLater), Is.EqualTo((false, false)));
            }

            openEvent.OpenPanel(PrintAndExportStart.PrintDescriptions);
            Assert.That((Panel.Recipe.Destination, Panel.SelectedStep, Panel.DestinationTab.AsksPrinterLater), Is.EqualTo(("printer", (RecipePanelStepViewModel)Panel.ContentStep, true)));
        }

        /// <summary>On a platform that has no printing, the commands that print open the panel with a PDF.</summary>
        [Test]
        public async Task PrintWithoutAPrinterGoesIntoAPdf()
        {
            openEvent.Dispose();
            openEvent = await OpenEvent.OpenAsync();
            Assert.That(openEvent.OpenPanel(PrintAndExportStart.PrintCourses).Recipe.Destination, Is.EqualTo("file:pdf"));
        }

        /// <summary>
        /// The command Print and Export does what the button of the toolbar does: it runs the selected recipe, or asks its questions. With the
        /// default view, it begins a new recipe.
        /// </summary>
        [Test]
        public async Task CommandWithoutAContentRunsTheSelectedRecipe()
        {
            await Window.PrintAndExportCommand.ExecuteAsync(null);
            Assert.That((Panel.IsShown, Panel.IsAsking, Panel.ShowsAllSteps, Panel.RecipeName.Key), Is.EqualTo((true, false, true, "Recipe_unnamed")));

            Select(Recipe.ProcessTonesId);
            await Window.PrintAndExportCommand.ExecuteAsync(null);
            Assert.That((Panel.IsShown, Panel.IsAsking, Panel.ShowsAllSteps, Panel.RecipeName), Is.EqualTo((true, true, false, TextReference.Literal(MiscText.ProcessTonesRecipeName))));

            Window.SelectRecipeCommand.Execute(new Recipe { Name = "Waypoints", Destination = "file:gpx", Route = "gpx-file" });
            await Window.PrintAndExportCommand.ExecuteAsync(null);
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] { "GRC.gpx" }));
        }

        // ===== What is selected after a command =====

        /// <summary>
        /// The courses go out in the look that the map view shows. After the run, and when the user closes the panel, uses another command or
        /// changes the look for the run, the main window has the recipe that was selected before the command, with its changes. The recipe of the
        /// command is not among the recipes.
        /// </summary>
        [Test]
        public async Task SelectedRecipeIsThereAgainAfterTheCommand()
        {
            openEvent.OpenPanel(PrintAndExportStart.Kml);
            await Panel.RunCommand.ExecuteAsync(null);
            Assert.That(openEvent.ListWrittenFiles(), Is.Not.Empty.And.All.EndsWith(".kml"));
            Assert.That((Window.HasRecipe, Panel.IsShown), Is.EqualTo((false, false)));

            Edit(Recipe.PlatePrintingId);
            Choose(Panel.ColorantsStep, PresentationColorants.Rgb);
            MapPresentation look = MapPresentation.PlatePrinting with { Colorants = PresentationColorants.Rgb };
            openEvent.OpenPanel(PrintAndExportStart.CoursePdf);
            Assert.That(Panel.CreateRequest().Presentation, Is.EqualTo(look));
            openEvent.OpenPanel(PrintAndExportStart.Gpx);
            await Panel.RunCommand.ExecuteAsync(null);
            Assert.That(File.Exists(Path.Combine(openEvent.Folder, "GRC.gpx")), Is.True);
            AssertSelectedAgain();

            openEvent.OpenPanel(PrintAndExportStart.CourseSvg);
            Panel.ToggleAllStepsCommand.Execute(null);
            Choose(Panel.MediumStep, PresentationMedium.Display);
            Assert.That(Shown.Drawing.Presentation.Medium, Is.EqualTo(PresentationMedium.Display));
            Panel.HideCommand.Execute(null);
            AssertSelectedAgain();

            openEvent.OpenPanel(PrintAndExportStart.PrintPunchCards);
            await Window.RunRecipeCommand.ExecuteAsync(null);
            AssertSelectedAgain();

            openEvent.OpenPanel(PrintAndExportStart.CoursePdf);
            Select(Recipe.ProcessTonesId);
            Assert.That(Window.SelectedName, Is.EqualTo(TextReference.Literal(MiscText.ProcessTonesRecipeName)));

            void AssertSelectedAgain()
            {
                Assert.That((Panel.IsShown, Panel.Recipe.Id, IsChanged), Is.EqualTo((false, Recipe.PlatePrintingId, true)));
                Assert.That(Shown.Drawing.Presentation, Is.EqualTo(look));
                Window.UpdateStateOnIdle();
                Assert.That(Window.RecipeMenu.Count(entry => entry.Command == Window.SelectRecipeCommand), Is.EqualTo(4), "the default view and the preset recipes");
                Assert.That(OpenEvent.Recipes.All.Select(recipe => recipe.Look), Is.EqualTo(new[] { MapPresentation.PlatePrinting, MapPresentation.ProcessTones, MapPresentation.ScreenedLaserPrinting }));
            }
        }

        /// <summary>A command does nothing while a run goes on.</summary>
        [Test]
        public async Task CommandWaitsForTheRun()
        {
            openEvent.OpenPanel(PrintAndExportStart.PrintPunchCards);
            TaskCompletionSource answer = new TaskCompletionSource();
            openEvent.Printing!.Answer = answer.Task;
            Task run = Panel.RunCommand.ExecuteAsync(null);
            openEvent.OpenPanel(PrintAndExportStart.CoursePdf);
            Assert.That((Panel.IsRunning, Panel.Recipe.Content), Is.EqualTo((true, PrintContent.PunchCards)));
            answer.SetResult();
            await run;
            Assert.That((Panel.IsRunning, Window.HasRecipe, openEvent.Printing.Jobs.Count), Is.EqualTo((false, false, 1)));
        }

        // ===== What the next command begins with =====

        /// <summary>The next command has the last choices of its route. After the application restarts, it has them too, but the courses are again all the courses.</summary>
        [Test]
        public async Task LastChoicesSurviveARestart()
        {
            openEvent.OpenPanel(PrintAndExportStart.CourseSvg);
            Panel.ContentStep.HasSelectedCourses = true;
            Panel.ContentStep.SelectCourses(new[] { openEvent.FindCourse("Course 1") }, new Dictionary<Id<Course>, VariationChoices>());
            Panel.FilesTab.FileNamePrefix = "p";
            Panel.FormatTab.SvgIsCompressed = true;
            await Panel.RunCommand.ExecuteAsync(null);
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] { "p-Course 1.svgz" }));

            openEvent.OpenPanel(PrintAndExportStart.CourseSvg);
            Assert.That(Panel.CreateRequest().Courses.CourseIds, Is.EqualTo(new[] { openEvent.FindCourse("Course 1") }), "the event stays open");
            Panel.HideCommand.Execute(null);

            openEvent.RestartUserSettings();
            await OpenTheEventAgainAsync();
            openEvent.OpenPanel(PrintAndExportStart.CourseSvg);
            Assert.That((Panel.FilesTab.FileNamePrefix, Panel.FormatTab.SvgIsCompressed, Panel.ContentStep.HasAllCourses, Panel.CreateRequest().Courses.CourseCount), Is.EqualTo(("p", true, true, 4)));
        }

        /// <summary>
        /// The user divides a large print area into pages, turns a wide page and puts the map exchanges on one map, on each route that draws the
        /// courses. The command has the same choices after a restart. The page of an image and that of the TIFF are the print area itself.
        /// </summary>
        /// <param name="destination">The destination of the route.</param>
        [Test]
        public void CommandHasTheLastChoicesOfThePages([Values("printer", "file:pdf", "file:svg", "file:image", "file:separated-tiff")] string destination)
        {
            bool isImage = destination is "file:image" or "file:separated-tiff";
            PrintAndExportStart command = destination switch { "printer" => PrintAndExportStart.PrintCourses, "file:pdf" => PrintAndExportStart.CoursePdf, "file:svg" => PrintAndExportStart.CourseSvg, _ => PrintAndExportStart.CourseImages };
            Select((destination == "file:separated-tiff") ? Recipe.ScreenedLaserPrintingId : Recipe.ProcessTonesId);
            openEvent.OpenPanel(command);
            Assert.That((Panel.Recipe.Destination, Panel.PageTab.HasPrintAreaChoice, Panel.PageTab.HasTurnChoice, Panel.PageTab.HasPaperChoice), Is.EqualTo((destination, !isImage, true, false)));
            AssertPages(new CoursePageChoices(), isImage ? "PrintAndExport_pageOfPrintArea" : "PrintCourses_comboBoxMultiPage_Items");

            if (!isImage)
                Panel.PageTab.PrintAreaIndex = 1;
            Panel.PageTab.TurnsWidePage = true;
            Panel.ContentStep.HasMapExchangesOnOneMap = true;
            CoursePageChoices chosen = new CoursePageChoices { HasMapExchangesOnOneMap = true, CropsLargePrintArea = isImage, TurnsWidePage = true };
            string summary = isImage ? "PrintAndExport_turnedPage" : "PrintCourses_comboBoxMultiPage_Items1 PrintAndExport_turnedPage";
            AssertPages(chosen, summary);

            Remember(Panel.CreateRequest());
            Panel.HideCommand.Execute(null);
            openEvent.RestartUserSettings();
            openEvent.OpenPanel(command);
            AssertPages(chosen, summary);

            // The class of the route gets the choices, and the step tells them.
            void AssertPages(CoursePageChoices expected, string expectedSummary)
            {
                object settings = openEvent.CreateRunner().CreateExecutor(Panel.CreateRequest()).ClassSettings;
                Assert.That(settings.GetType().GetField("PageChoices")!.GetValue(settings), Is.EqualTo(expected));
                Assert.That((Panel.PageTab.PrintAreaIndex, Panel.PageTab.TurnsWidePage, Panel.ContentStep.HasMapExchangesOnOneMap), Is.EqualTo((expected.CropsLargePrintArea ? 0 : 1, expected.TurnsWidePage, expected.HasMapExchangesOnOneMap)));
                Assert.That(string.Join(" ", Step(RecipeStep.Page).Summary.Select(text => text.Key)), Is.EqualTo(expectedSummary));
            }
        }

        /// <summary>The name of the file belongs to the open event, so another event that the application opens does not have it.</summary>
        [Test]
        public async Task FileNameBelongsToTheEvent()
        {
            openEvent.OpenPanel(PrintAndExportStart.IofXml);
            Assert.That(Panel.FilesTab.FileName, Is.EqualTo("GRC"));
            Panel.FilesTab.FileName = "other";
            await Panel.RunCommand.ExecuteAsync(null);
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] { "other.xml" }));
            Assert.That(openEvent.OpenPanel(PrintAndExportStart.IofXml).FilesTab.FileName, Is.EqualTo("other"));
            Panel.HideCommand.Execute(null);

            await OpenTheEventAgainAsync();
            Assert.That(openEvent.OpenPanel(PrintAndExportStart.IofXml).FilesTab.FileName, Is.EqualTo("GRC"));
        }

        /// <summary>The courses of a command are kept without those that the event does not have any more, and all the courses stay all the courses.</summary>
        [Test]
        public async Task CoursesFollowTheEvent()
        {
            EventDB eventDB = openEvent.Controller.GetEventDB();
            Id<Course> course = openEvent.FindCourse("Course 1"), otherCourse = openEvent.FindCourse("Course 2");
            openEvent.OpenPanel(PrintAndExportStart.Gpx);
            Panel.ContentStep.HasSelectedCourses = true;
            Panel.ContentStep.SelectCourses(new[] { course, otherCourse }, new Dictionary<Id<Course>, VariationChoices>());
            await Panel.RunCommand.ExecuteAsync(null);
            openEvent.OpenPanel(PrintAndExportStart.Kml);
            await Panel.RunCommand.ExecuteAsync(null);

            UndoMgr undoMgr = openEvent.Controller.GetUndoMgr();
            undoMgr.BeginCommand(1, "delete");
            ChangeEvent.DeleteCourse(eventDB, course);
            Id<Course> newCourse = ChangeEvent.CreateCourse(eventDB, CourseKind.Normal, "New", ControlLabelKind.Sequence, 0, "", 10000, -1, null, DescriptionKind.Symbols, 0, false, false);
            undoMgr.EndCommand(1);

            Assert.That(openEvent.OpenPanel(PrintAndExportStart.Gpx).CreateRequest().Courses.CourseIds, Is.EqualTo(new[] { Id<Course>.None, otherCourse }));
            CourseSelection courses = openEvent.OpenPanel(PrintAndExportStart.Kml).CreateRequest().Courses;
            Assert.That(courses.CourseIds, Does.Contain(newCourse).And.Not.Contain(course));
            Assert.That(courses.IsAllCourses, Is.True);
        }

        // ===== Helpers =====

        // Writes the last choices of a request into the user settings, as after its run.
        private static void Remember(PrintAndExportRequest request)
        {
            PrintAndExportMemory memory = PrintAndExportMemory.ReadFrom(UserSettings.Current);
            memory.Remember(request);
            memory.WriteTo(UserSettings.Current);
            UserSettings.Current.Save();
        }

        // Opens the same event again, as another event.
        private async Task OpenTheEventAgainAsync()
        {
            Assert.That(await openEvent.Controller.LoadNewFile(Path.Combine(openEvent.Folder, "GRC.ppen")), Is.True);
            Window.UpdateStateOnIdle();
        }
    }
}
