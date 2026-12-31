// PrintAndExportCommandTests.cs
//
// Tests of the commands of the File menu that print and export.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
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

        /// <summary>The commands, with the content and the format of each, and the questions of the panel, step by step. The format tells the destination.</summary>
        public static readonly TestCaseData[] Commands = {
            Command(nameof(PrintAndExportStart.PrintCourses), PrintContent.CourseMaps, PrintFormat.Raster, "Courses PartsOfMap, LargePrintArea WidePage, Copies Pauses"),
            Command(nameof(PrintAndExportStart.PrintDescriptions), PrintContent.Descriptions, PrintFormat.Raster, "Courses DescriptionCopies DescriptionAppearance, Paper"),
            Command(nameof(PrintAndExportStart.PrintPunchCards), PrintContent.PunchCards, PrintFormat.Raster, "Courses PunchCardCopies PunchCardAppearance, Paper"),
            Command(nameof(PrintAndExportStart.CoursePdf), PrintContent.CourseMaps, PrintFormat.Pdf, "Courses PartsOfMap, LargePrintArea WidePage, Folder, MapContent, FileDivision FileNames"),
            Command(nameof(PrintAndExportStart.DescriptionPdf), PrintContent.Descriptions, PrintFormat.Pdf, "Courses DescriptionCopies DescriptionAppearance, Paper, Folder, FileNames"),
            Command(nameof(PrintAndExportStart.PunchCardPdf), PrintContent.PunchCards, PrintFormat.Pdf, "Courses PunchCardCopies PunchCardAppearance, Paper, Folder, FileNames"),
            Command(nameof(PrintAndExportStart.CourseSvg), PrintContent.CourseMaps, PrintFormat.Svg, "Courses PartsOfMap, LargePrintArea WidePage, Folder, SvgBitmaps SvgCompression SvgPatterns SvgUnionForm MapContent, FileDivision FileNames"),
            Command(nameof(PrintAndExportStart.CourseImages), PrintContent.CourseMaps, PrintFormat.Png, "Courses PartsOfMap, WidePage, Folder, Format ImageResolution WorldFile, FileNames"),
            Command(nameof(PrintAndExportStart.CourseMapFiles), PrintContent.CourseData, PrintFormat.MapFile, "Courses, Folder, MapFileVersion, FileNames"),
            Command(nameof(PrintAndExportStart.IofXml), PrintContent.CourseData, PrintFormat.IofXml, "Folder, XmlVersion, FileNames"),
            Command(nameof(PrintAndExportStart.Gpx), PrintContent.CourseData, PrintFormat.Gpx, "Courses, Folder, WaypointPrefix, FileNames"),
            Command(nameof(PrintAndExportStart.Kml), PrintContent.CourseData, PrintFormat.Kml, "Courses, Folder, FileDivision FileNames"),
            Command(nameof(PrintAndExportStart.RouteGadget), PrintContent.CourseData, PrintFormat.RouteGadget, "Folder, XmlVersion, FileNames"),
        };

        private static TestCaseData Command(string name, PrintContent content, PrintFormat format, string questions)
        {
            return new TestCaseData(typeof(PrintAndExportStart).GetProperty(name)!.GetValue(null), content, format, questions).SetArgDisplayNames(name);
        }

        /// <summary>The commands above are those of the menu of the main window.</summary>
        [Test]
        public void EachCommandOfTheMenuHasACase()
        {
            string window = File.ReadAllText(Path.Combine(OpenEvent.FindSources(), "AvPurplePen", "Views", "MainWindow.axaml"));
            IEnumerable<object?> ofMenu = Regex.Matches(window, @"CommandParameter=""\{x:Static vm:PrintAndExportStart\.(\w+)\}""").Select(match => match.Groups[1].Value).Distinct().Select(name => typeof(PrintAndExportStart).GetProperty(name)!.GetValue(null));
            Assert.That(Commands.Select(command => command.Arguments[0]), Is.EquivalentTo(ofMenu));
        }

        /// <summary>
        /// Each command opens the panel with its content, its destination and its format, and asks only what it does not tell: the content and the
        /// destination are not among the questions, and the format is one when the command has several. The map view shows what it showed. The default
        /// view is there again when the user closes the panel.
        /// </summary>
        /// <param name="command">The command.</param>
        /// <param name="content">Its content.</param>
        /// <param name="format">Its format.</param>
        /// <param name="questions">The questions of the panel, step by step.</param>
        [TestCaseSource(nameof(Commands))]
        public void CommandAsksWhatItDoesNotTell(PrintAndExportStart command, PrintContent content, PrintFormat format, string questions)
        {
            // The last run of the user had another content and another destination.
            Remember(openEvent.CreateRequest(PrintFormat.Pdf, MapPresentation.ProcessTones, content: (content == PrintContent.Descriptions) ? PrintContent.CourseMaps : PrintContent.Descriptions));

            openEvent.OpenPanel(command);
            Assert.That((Panel.Recipe.Content, Panel.Recipe.Destination, Panel.Recipe.Format, Panel.IsShown, Panel.IsAsking), Is.EqualTo((content, RecipePanelOptions.DestinationOf(format).Id, format, true, true)));
            Assert.That((Panel.Find(content).IsSelected, Panel.Find(RecipePanelOptions.DestinationOf(format).Kind).IsSelected, Panel.Find(format).IsSelected), Is.EqualTo((true, true, true)));
            Assert.That(string.Join(", ", ShownQuestions.GroupBy(RecipeSteps.StepOf).Select(ofStep => string.Join(" ", ofStep))), Is.EqualTo(questions));
            Assert.That((Panel.ShownSteps.Count, Panel.SelectedStep, Panel.Steps.Any(step => step.HasMoved)), Is.EqualTo((questions.Split(", ").Length, Panel.ShownSteps[0], false)));
            Assert.That((Panel.HasNameRow, ShownQuestions.Any(question => Question(question).HasFlag)), Is.EqualTo((false, false)), "the recipe has no name and no next time");
            Assert.That(Panel.RecipeName.ToString(), Is.EqualTo("PrintAndExport_content_" + content + " · PrintAndExport_" + ((format == PrintFormat.Raster) ? "destination_Printer" : "format_" + format)));
            Assert.That(Window.RunName.ToString(), Is.EqualTo((format == PrintFormat.Raster) ? "Recipe_withDots(Recipe_print)" : "Recipe_withDots(Recipe_export)"));
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(MapPresentation.Display));

            Panel.HideCommand.Execute(null);
            Assert.That((Window.HasRecipe, Panel.IsShown, Panel.IsAsking), Is.EqualTo((false, false, false)));
        }

        /// <summary>
        /// The images have a format that can have the look of the map view: the TIFF when NotPurplePen rasterizes, and otherwise the one that the user
        /// used last, which is at first PNG.
        /// </summary>
        [Test]
        public void ImagesHaveAFormatOfTheLook()
        {
            foreach ((string id, PrintFormat format) in new[] { (Recipe.ScreenedLaserPrintingId, PrintFormat.SeparatedTiff), (Recipe.PlatePrintingId, PrintFormat.Png), (Recipe.PlatePrintingId, PrintFormat.Jpeg), (Recipe.ScreenedLaserPrintingId, PrintFormat.SeparatedTiff) }) {
                Select(id);
                openEvent.OpenPanel(PrintAndExportStart.CourseImages);
                Assert.That((Panel.Recipe.Format, Panel.SelectedStep), Is.EqualTo((format, (RecipePanelStepViewModel)Panel.ContentStep)));
                if (format == PrintFormat.Png)
                    Panel.Find(PrintFormat.Jpeg).Select();
                Remember(Panel.CreateRequest());
            }
        }

        /// <summary>
        /// The TIFF is for the device whose dots the map view shows, also when the selected recipe draws no map, and not for the device of the last
        /// TIFF.
        /// </summary>
        [Test]
        public void TiffIsForTheDeviceOfTheMapView()
        {
            string kirjuri = DeviceProfiles.Write(new DeviceProfile("Kirjuri", 600, 600, Colorant.ProcessColorants));
            foreach (string device in new[] { kirjuri, DeviceProfiles.BrotherMfcL9550CdwId }) {
                openEvent.SelectRecipeOf(MapPresentation.ScreenedLaserPrinting, device);
                Window.SelectRecipeCommand.Execute(new Recipe { Name = "Waypoints", Content = PrintContent.CourseData, Destination = PrintDestination.File.Id, Format = PrintFormat.Gpx });
                openEvent.OpenPanel(PrintAndExportStart.CourseImages);
                PrintAndExportRequest request = Panel.CreateRequest();
                Assert.That((request.Format, request.RouteSettings.TargetDevice, Panel.DestinationTab.TargetDevice.Device?.Id), Is.EqualTo((PrintFormat.SeparatedTiff, device, device)));
                Assert.That(Shown.Drawing.ScreenedView!.TargetDevice, Is.EqualTo(DeviceProfiles.Find(device)));
                Remember(request);
            }
        }

        /// <summary>
        /// When the destination or the format of a command cannot have the look that the map view shows, the panel opens with the first question that has
        /// another answer, and tells when the others are available. The control descriptions have no look.
        /// </summary>
        [Test]
        public void ValueThatCannotHaveTheLookIsAsked()
        {
            Select(Recipe.ScreenedLaserPrintingId);
            foreach ((PrintAndExportStart command, RecipeQuestion[] moved) in new[] { (PrintAndExportStart.CoursePdf, new[] { RecipeQuestion.Format }), (PrintAndExportStart.CourseSvg, new[] { RecipeQuestion.Format }), (PrintAndExportStart.PrintCourses, new[] { RecipeQuestion.Destination, RecipeQuestion.Format }) }) {
                openEvent.OpenPanel(command);
                Assert.That((Panel.Recipe.Destination, Panel.Recipe.Format, Panel.SelectedStep), Is.EqualTo(("file", PrintFormat.SeparatedTiff, (RecipePanelStepViewModel)Step(RecipeSteps.StepOf(moved[0])))));
                Assert.That(ShownQuestions.Intersect(new[] { RecipeQuestion.Content, RecipeQuestion.Destination, RecipeQuestion.Format }), Is.EqualTo(moved));
                Assert.That(Shown.Drawing.Presentation, Is.EqualTo(MapPresentation.ScreenedLaserPrinting));
                Assert.That(Panel.FindDestinations().Concat(Panel.FindFormats()).Where(option => option.IsAvailable), Is.EqualTo(new[] { Panel.DestinationTab.File, Panel.Find(PrintFormat.SeparatedTiff) }));
                Assert.That(Panel.FindDestinations().Concat(Panel.FindFormats()).Where(option => !option.IsAvailable).Select(option => UserInterfaceTexts.InEnglish(option.Obstacle)), Is.All.EqualTo("Available when the device rasterizes."));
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
            Recipe recipe = openEvent.OpenPanel(PrintAndExportStart.PrintCourses).Recipe;
            Assert.That((recipe.Content, recipe.Destination, recipe.Format), Is.EqualTo((PrintContent.CourseMaps, "file", PrintFormat.Pdf)));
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

            Window.SelectRecipeCommand.Execute(new Recipe { Name = "Waypoints", Content = PrintContent.CourseData, Destination = PrintDestination.File.Id, Format = PrintFormat.Gpx });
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
            Panel.FormatTab.FormatSettings.SvgIsCompressed = true;
            await Panel.RunCommand.ExecuteAsync(null);
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] { "p-Course 1.svgz" }));

            openEvent.OpenPanel(PrintAndExportStart.CourseSvg);
            Assert.That(Panel.CreateRequest().Courses.CourseIds, Is.EqualTo(new[] { openEvent.FindCourse("Course 1") }), "the event stays open");
            Panel.HideCommand.Execute(null);

            openEvent.RestartUserSettings();
            await OpenTheEventAgainAsync();
            openEvent.OpenPanel(PrintAndExportStart.CourseSvg);
            Assert.That((Panel.FilesTab.FileNamePrefix, Panel.FormatTab.FormatSettings.SvgIsCompressed, Panel.ContentStep.HasAllCourses, Panel.CreateRequest().Courses.CourseCount), Is.EqualTo(("p", true, true, 4)));
        }

        /// <summary>The images have the last resolution and quality of the user also after a change of the format.</summary>
        [Test]
        public void ImagesHaveTheLastResolutionInEachFormat()
        {
            openEvent.OpenPanel(PrintAndExportStart.CourseImages);
            Panel.Find(PrintFormat.Jpeg).Select();
            Panel.FormatTab.FormatSettings.ImageResolutionText = "300";
            Panel.FormatTab.FormatSettings.ImageQuality = 60;
            Remember(Panel.CreateRequest());

            openEvent.OpenPanel(PrintAndExportStart.CourseImages);
            Assert.That(Panel.Recipe.Format, Is.EqualTo(PrintFormat.Jpeg));
            Panel.Find(PrintFormat.Png).Select();
            Assert.That(Panel.FormatTab.FormatSettings.ImageResolutionText, Is.EqualTo("300"));
            Remember(Panel.CreateRequest());

            openEvent.OpenPanel(PrintAndExportStart.CourseImages);
            Assert.That(Panel.Recipe.Format, Is.EqualTo(PrintFormat.Png));
            Panel.Find(PrintFormat.Jpeg).Select();
            Assert.That((Panel.FormatTab.FormatSettings.ImageResolutionText, Panel.FormatTab.FormatSettings.ImageQuality), Is.EqualTo(("300", 60m)));
        }

        /// <summary>
        /// The user divides a large print area into pages, turns a wide page and puts the map exchanges on one map, on each route that draws the
        /// courses. The command has the same choices after a restart. An image is the print area itself.
        /// </summary>
        /// <param name="format">The format of the route.</param>
        [Test]
        public void CommandHasTheLastChoicesOfThePages([Values(PrintFormat.Raster, PrintFormat.Pdf, PrintFormat.Svg, PrintFormat.Png, PrintFormat.SeparatedTiff)] PrintFormat format)
        {
            bool isImage = format is PrintFormat.Png or PrintFormat.SeparatedTiff;
            PrintAndExportStart command = format switch { PrintFormat.Raster => PrintAndExportStart.PrintCourses, PrintFormat.Pdf => PrintAndExportStart.CoursePdf, PrintFormat.Svg => PrintAndExportStart.CourseSvg, _ => PrintAndExportStart.CourseImages };
            Select((format == PrintFormat.SeparatedTiff) ? Recipe.ScreenedLaserPrintingId : Recipe.ProcessTonesId);
            openEvent.OpenPanel(command);
            Assert.That((Panel.Recipe.Format, Panel.PageTab.LargePrintAreaQuestion.IsShown, Panel.PageTab.WidePageQuestion.IsShown, Panel.PageTab.PaperQuestion.IsShown), Is.EqualTo((format, !isImage, true, false)));
            Assert.That(Panel.PageTab.TurnName.Key, Is.EqualTo(isImage ? "PrintAndExport_turnWideImageCheckBox" : "PrintAndExport_turnWidePageCheckBox"));
            AssertPages(new CoursePageChoices(), isImage ? "PrintAndExport_imageOfPrintArea" : "PrintCourses_comboBoxMultiPage_Items");

            if (!isImage)
                Panel.PageTab.PrintAreaIndex = 1;
            Panel.PageTab.TurnsWidePage = true;
            Panel.ContentStep.HasMapExchangesOnOneMap = true;
            CoursePageChoices chosen = new CoursePageChoices { HasMapExchangesOnOneMap = true, CropsLargePrintArea = isImage, TurnsWidePage = true };
            string summary = isImage ? "PrintAndExport_turnedImage" : "PrintCourses_comboBoxMultiPage_Items1 PrintAndExport_turnedPage";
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
