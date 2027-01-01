// PrintAndExportCommandTests.cs
//
// Tests of the commands of the File menu that print and export.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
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

        /// <summary>The commands, with the content and the format of each, and the questions of the panel, step by step. The format tells the connection.</summary>
        public static readonly TestCaseData[] Commands = {
            Command(nameof(PrintAndExportStart.PrintCourses), PrintContent.CoursesAndMap, PrintFormat.Raster, "Courses CourseDrawing, Copies Pauses, LargePrintArea WidePage"),
            Command(nameof(PrintAndExportStart.PrintDescriptions), PrintContent.Descriptions, PrintFormat.Raster, "Courses DescriptionCopies DescriptionAppearance, Paper"),
            Command(nameof(PrintAndExportStart.PrintPunchCards), PrintContent.PunchCards, PrintFormat.Raster, "Courses PunchCardCopies PunchCardAppearance, Paper"),
            Command(nameof(PrintAndExportStart.CoursePdf), PrintContent.CoursesAndMap, PrintFormat.Pdf, "Courses CourseDrawing, Folder FileDivision FileNames, MapContent, LargePrintArea WidePage"),
            Command(nameof(PrintAndExportStart.DescriptionPdf), PrintContent.Descriptions, PrintFormat.Pdf, "Courses DescriptionCopies DescriptionAppearance, Folder FileNames, Paper"),
            Command(nameof(PrintAndExportStart.PunchCardPdf), PrintContent.PunchCards, PrintFormat.Pdf, "Courses PunchCardCopies PunchCardAppearance, Folder FileNames, Paper"),
            Command(nameof(PrintAndExportStart.CourseSvg), PrintContent.CoursesAndMap, PrintFormat.Svg, "Courses CourseDrawing, Folder FileDivision FileNames, SvgBitmaps SvgCompression SvgPatterns SvgUnionForm MapContent, LargePrintArea WidePage"),
            Command(nameof(PrintAndExportStart.CourseImages), PrintContent.CoursesAndMap, PrintFormat.Png, "Courses CourseDrawing, Folder FileNames, Format ImageResolution WorldFile, WidePage"),
            Command(nameof(PrintAndExportStart.CourseMapFiles), PrintContent.CoursesAndMap, PrintFormat.MapFile, "Courses, Folder FileNames, MapFileVersion"),
            Command(nameof(PrintAndExportStart.IofXml), PrintContent.Courses, PrintFormat.IofXml, "Folder FileNames, XmlVersion"),
            Command(nameof(PrintAndExportStart.Gpx), PrintContent.Courses, PrintFormat.Gpx, "Courses, Folder FileNames, WaypointPrefix"),
            Command(nameof(PrintAndExportStart.Kml), PrintContent.Courses, PrintFormat.Kml, "Courses, Folder FileDivision FileNames"),
            Command(nameof(PrintAndExportStart.RouteGadget), PrintContent.CoursesAndMap, PrintFormat.RouteGadget, "Folder FileNames, XmlVersion"),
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
        /// Each command opens the panel with its content, its connection and its format, and asks only what it does not tell: the content, the device and
        /// the connection are not among the questions, and the format is one when the command has several. The map view shows what it showed. The default
        /// view is there again when the user closes the panel.
        /// </summary>
        /// <param name="command">The command.</param>
        /// <param name="content">Its content.</param>
        /// <param name="format">Its format.</param>
        /// <param name="questions">The questions of the panel, step by step.</param>
        [TestCaseSource(nameof(Commands))]
        public void CommandAsksWhatItDoesNotTell(PrintAndExportStart command, PrintContent content, PrintFormat format, string questions)
        {
            // The last run of the user had another content and another connection.
            Remember(openEvent.CreateRequest(PrintFormat.Pdf, MapPresentation.ProcessTones, content: (content == PrintContent.Descriptions) ? PrintContent.CoursesAndMap : PrintContent.Descriptions));

            openEvent.OpenPanel(command);
            Assert.That((Panel.Recipe.Content, Panel.Recipe.Connection, Panel.Recipe.Format, Panel.IsShown, Panel.IsAsking), Is.EqualTo((content, RecipePanelOptions.ConnectionOf(format), format, true, true)));
            Assert.That((Panel.Find(content.FindAlternatives()[0]).IsSelected, Panel.Find(RecipePanelOptions.ConnectionOf(format)).IsSelected, Panel.Find(format).IsSelected), Is.EqualTo((true, true, true)));
            Assert.That(string.Join(", ", ShownQuestions.GroupBy(RecipeSteps.StepOf).Select(ofStep => string.Join(" ", ofStep))), Is.EqualTo(questions));
            Assert.That((Panel.ShownSteps.Count, Panel.SelectedStep, Panel.Steps.Any(step => step.HasMoved)), Is.EqualTo((questions.Split(", ").Length, Panel.ShownSteps[0], false)));
            Assert.That((Panel.HasNameRow, ShownQuestions.Any(question => Question(question).HasFlag)), Is.EqualTo((false, false)), "the recipe has no name and no next time");
            Assert.That(Panel.RecipeName.ToString(), Is.EqualTo("PrintAndExport_content_" + content + " · PrintAndExport_" + ((format == PrintFormat.Raster) ? "device_Printer" : "format_" + format)));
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
                Window.SelectRecipeCommand.Execute(new Recipe { Name = "Waypoints", Content = PrintContent.Courses, PresentationDevice = PresentationDevice.None, Connection = DeviceConnection.File, Format = PrintFormat.Gpx });
                openEvent.OpenPanel(PrintAndExportStart.CourseImages);
                PrintAndExportRequest request = Panel.CreateRequest();
                Assert.That((request.Format, request.RouteSettings.TargetDevice, Panel.DestinationTab.TargetDevice.Device?.Id), Is.EqualTo((PrintFormat.SeparatedTiff, device, device)));
                Assert.That(Shown.Drawing.ScreenedView!.TargetDevice, Is.EqualTo(DeviceProfiles.Find(device)));
                Remember(request);
            }
        }

        /// <summary>
        /// When the connection or the format of a command cannot have the look that the map view shows, the panel opens with the first question that has
        /// another answer, and tells which part of the look prevents the other formats of pages and of images. The control descriptions have no look.
        /// </summary>
        [Test]
        public void ValueThatCannotHaveTheLookIsAsked()
        {
            Select(Recipe.ScreenedLaserPrintingId);
            foreach ((PrintAndExportStart command, RecipeQuestion[] moved) in new[] { (PrintAndExportStart.CoursePdf, new[] { RecipeQuestion.Format }), (PrintAndExportStart.CourseSvg, new[] { RecipeQuestion.Format }), (PrintAndExportStart.PrintCourses, new[] { RecipeQuestion.Connection, RecipeQuestion.Format }) }) {
                openEvent.OpenPanel(command);
                Assert.That((Panel.Recipe.Connection, Panel.Recipe.Format, Panel.SelectedStep), Is.EqualTo((DeviceConnection.File, PrintFormat.SeparatedTiff, (RecipePanelStepViewModel)Step(RecipeSteps.StepOf(moved[0])))));
                Assert.That(ShownQuestions.Intersect(new[] { RecipeQuestion.Content, RecipeQuestion.PresentationDevice, RecipeQuestion.Connection, RecipeQuestion.Format }), Is.EqualTo(moved));
                Assert.That(Shown.Drawing.Presentation, Is.EqualTo(MapPresentation.ScreenedLaserPrinting));
                PrintAndExportOption[] options = (moved.Contains(RecipeQuestion.Connection) ? Panel.DestinationTab.Connections : Enumerable.Empty<PrintAndExportOption>()).Concat(Panel.FormatTab.Groups.Take(2).SelectMany(group => group.Options)).ToArray();
                Assert.That(options.Where(option => option.IsAvailable).Select(option => option.IsSelected), Is.All.True);
                Assert.That(options.Where(option => !option.IsAvailable).Select(option => UserInterfaceTexts.InEnglish(option.Obstacle)), Is.Not.Empty.And.All.EqualTo("The rasterizer is decided: NotPurplePen."));
            }

            openEvent.OpenPanel(PrintAndExportStart.PrintDescriptions);
            Assert.That((Panel.Recipe.Connection, Panel.SelectedStep, Panel.Steps.Any(step => step.HasMoved)), Is.EqualTo((DeviceConnection.Direct, (RecipePanelStepViewModel)Panel.ContentStep, false)));
        }

        /// <summary>
        /// Each command has the look that the map view shows, in a format that can have it, and the device of the recipe whose look that is. Without such a recipe,
        /// or when the format is not for its device, the device is the first one that takes the look.
        /// </summary>
        /// <param name="id">The identifier of the preset recipe that is selected, or null for the default view.</param>
        /// <param name="outputs">The device and the format of each command that draws the course maps.</param>
        [TestCase(null, "PrintCourses: Printer Raster, CoursePdf: Display Pdf, CourseSvg: Display Svg, CourseImages: Display Png")]
        [TestCase(Recipe.PlatePrintingId, "PrintCourses: Printer Raster, CoursePdf: PrintingPress Pdf, CourseSvg: PrintingPress Pdf, CourseImages: PrintingPress Png")]
        [TestCase(Recipe.ProcessTonesId, "PrintCourses: Printer Raster, CoursePdf: Printer Pdf, CourseSvg: Printer Svg, CourseImages: Printer Png")]
        [TestCase(Recipe.ScreenedLaserPrintingId, "PrintCourses: Printer SeparatedTiff, CoursePdf: Printer SeparatedTiff, CourseSvg: Printer SeparatedTiff, CourseImages: Printer SeparatedTiff")]
        public void CommandHasTheLookOfTheMapViewAndItsDevice(string? id, string outputs)
        {
            if (id != null)
                Select(id);
            MapPresentation look = OpenEvent.FindLook(id ?? "display");
            List<string> found = new List<string>();
            foreach (TestCaseData command in Commands) {
                PrintAndExportStart start = (PrintAndExportStart)command.Arguments[0]!;
                openEvent.OpenPanel(start);
                PrintContent content = (PrintContent)command.Arguments[1]!;
                MapPresentation ofRecipe = (Panel.Recipe.Format == PrintFormat.RouteGadget) ? MapPresentation.Display : look with { HasMap = content != PrintContent.Courses };
                Assert.That((Panel.Recipe.Content, Panel.Recipe.Look, Shown.Drawing.Presentation), Is.EqualTo((content, ofRecipe, look)));
                if (Panel.Route.DrawsPresentation)
                    found.Add(typeof(PrintAndExportStart).GetProperties(BindingFlags.Public | BindingFlags.Static).Single(property => ReferenceEquals(property.GetValue(null), start)).Name + ": " + Panel.Recipe.PresentationDevice + " " + Panel.Recipe.Format);
                else
                    Assert.That((Panel.Recipe.PresentationDevice == PresentationDevice.None, Panel.Recipe.Format), Is.EqualTo((Panel.Route.Group == FormatGroup.OtherProgram, (PrintFormat)command.Arguments[2]!)));
            }
            Assert.That(string.Join(", ", found), Is.EqualTo(outputs));
        }

        /// <summary>
        /// A command that draws the courses takes the map when the map view shows it, and always the courses. The map view shows the courses of a recipe of data
        /// with the map, as the data changes nothing in it. An OCAD file has its link to the map, and RouteGadget its image of the map, with each look.
        /// </summary>
        /// <param name="shown">The content of the recipe whose look the map view shows.</param>
        /// <param name="drawn">The content of the commands that draw the courses.</param>
        [TestCase(PrintContent.CoursesAndMap, PrintContent.CoursesAndMap)]
        [TestCase(PrintContent.Courses, PrintContent.Courses)]
        [TestCase(PrintContent.Map, PrintContent.CoursesAndMap)]
        public void CommandTakesTheMapThatTheMapViewShows(PrintContent shown, PrintContent drawn)
        {
            SelectRecipe(shown, PrintFormat.Pdf, Array.Empty<RecipeQuestion>());
            foreach (TestCaseData command in Commands) {
                openEvent.OpenPanel((PrintAndExportStart)command.Arguments[0]!);
                Assert.That(Panel.Recipe.Content, Is.EqualTo(Panel.Route.DrawsPresentation ? drawn : (PrintContent)command.Arguments[1]!), command.TestName);
                Assert.That((Shown.Drawing.Presentation.HasCourses, Shown.Drawing.Presentation.HasMap), Is.EqualTo(Panel.Route.DrawsPresentation ? (true, drawn.HasMap()) : (shown.HasCourses(), shown.HasMap())));
            }
        }

        /// <summary>On a platform that has no printing, the commands that print open the panel with a PDF.</summary>
        [Test]
        public async Task PrintWithoutAPrinterGoesIntoAPdf()
        {
            openEvent.Dispose();
            openEvent = await OpenEvent.OpenAsync();
            Recipe recipe = openEvent.OpenPanel(PrintAndExportStart.PrintCourses).Recipe;
            Assert.That((recipe.Content, recipe.Connection, recipe.Format), Is.EqualTo((PrintContent.CoursesAndMap, DeviceConnection.File, PrintFormat.Pdf)));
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

            Window.SelectRecipeCommand.Execute(new Recipe { Name = "Waypoints", Content = PrintContent.Courses, PresentationDevice = PresentationDevice.None, Connection = DeviceConnection.File, Format = PrintFormat.Gpx });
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
            Panel.Find(PresentationDevice.Display).Select();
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
            Panel.DestinationTab.Files.FileNamePrefix = "p";
            Panel.FormatTab.FormatSettings.SvgIsCompressed = true;
            await Panel.RunCommand.ExecuteAsync(null);
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] { "p-Course 1.svgz" }));

            openEvent.OpenPanel(PrintAndExportStart.CourseSvg);
            Assert.That(Panel.CreateRequest().Courses.CourseIds, Is.EqualTo(new[] { openEvent.FindCourse("Course 1") }), "the event stays open");
            Panel.HideCommand.Execute(null);

            openEvent.RestartUserSettings();
            await OpenTheEventAgainAsync();
            openEvent.OpenPanel(PrintAndExportStart.CourseSvg);
            Assert.That((Panel.DestinationTab.Files.FileNamePrefix, Panel.FormatTab.FormatSettings.SvgIsCompressed, Panel.ContentStep.HasAllCourses, Panel.CreateRequest().Courses.CourseCount), Is.EqualTo(("p", true, true, 4)));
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
            Assert.That(Panel.DestinationTab.Files.FileName, Is.EqualTo("GRC"));
            Panel.DestinationTab.Files.FileName = "other";
            await Panel.RunCommand.ExecuteAsync(null);
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] { "other.xml" }));
            Assert.That(openEvent.OpenPanel(PrintAndExportStart.IofXml).DestinationTab.Files.FileName, Is.EqualTo("other"));
            Panel.HideCommand.Execute(null);

            await OpenTheEventAgainAsync();
            Assert.That(openEvent.OpenPanel(PrintAndExportStart.IofXml).DestinationTab.Files.FileName, Is.EqualTo("GRC"));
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
