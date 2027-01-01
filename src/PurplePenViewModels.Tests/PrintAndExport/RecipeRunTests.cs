// RecipeRunTests.cs
//
// Tests of the run of a recipe: the button of the toolbar, the questions of the recipe panel, and what comes of the run.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Selects a recipe of the user, presses the button that runs it, answers the questions as the user does, and reads the files and the
    /// print jobs.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class RecipeRunTests : RecipePanelTestBase
    {
        // ===== The button of the toolbar =====

        /// <summary>
        /// A recipe that has decided everything runs with one press, and once. A press during the run does nothing. The main window tells what
        /// came of the run.
        /// </summary>
        [Test]
        public async Task DecidedRecipeRunsOnceWithOnePress()
        {
            SelectRecipe(PrintFormat.Gpx);
            Assert.That(Window.RunName.ToString(), Is.EqualTo(Name));
            await PressAsync(Window.RunRecipeCommand);
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] { "GRC.gpx" }));
            Assert.That((Panel.IsShown, Panel.Notice), Is.EqualTo((false, new TextReference("Recipe_fileIsWritten", Path.Combine(openEvent.Folder, "GRC.gpx")))));

            SelectRecipe(PrintFormat.Raster);
            Assert.That(Panel.Notice, Is.Null);
            TaskCompletionSource answer = new TaskCompletionSource();
            openEvent.Printing!.Answer = answer.Task;
            Task run = Window.RunRecipeCommand.ExecuteAsync(null);
            Assert.That((Panel.IsShown, Panel.IsRunning, Window.RunRecipeCommand.CanExecute(null)), Is.EqualTo((false, true, false)));
            await PressAsync(Window.RunRecipeCommand);
            answer.SetResult();
            await run;
            Assert.That((Panel.IsShown, Panel.IsRunning, Window.RunRecipeCommand.CanExecute(null)), Is.EqualTo((false, false, true)));
            Assert.That(openEvent.Printing.Jobs, Has.Count.EqualTo(1));
            Assert.That(Panel.Notice!.ToString(), Is.EqualTo("Recipe_isSentForPrinting(PrintAndExport_content_PunchCards · PrintAndExport_courseCount(4))"));
        }

        /// <summary>
        /// The panel has only the questions, and at the end the confirmation, which has all the choices. The user goes to the next one with a
        /// button, opens any of them, and runs the recipe at any time. The confirmation comes before the run.
        /// </summary>
        [Test]
        public async Task PanelAsksWhatTheRecipeLeavesOpen()
        {
            SelectRecipe(PrintFormat.Gpx, asksConfirmation: true, RecipeStep.Colorants, RecipeStep.Content, RecipeStep.Destination);
            await PressAsync(Window.RunRecipeCommand);
            Assert.That((Panel.IsShown, Panel.IsAsking, Panel.ShowsAllSteps, Panel.HasNameRow), Is.EqualTo((true, true, false, false)));
            AssertQuestions(Step(RecipeStep.Content), Step(RecipeStep.Content), Step(RecipeStep.Destination), Panel.ConfirmationStep);
            Assert.That((Panel.RunName.ToString(), Panel.HasNextStep, Panel.BackCommand.CanExecute(null)), Is.EqualTo(("Recipe_withDots(Recipe_export)", true, false)));

            Panel.NextCommand.Execute(null);
            Assert.That(Panel.SelectedStep, Is.EqualTo(Step(RecipeStep.Destination)));
            Panel.NextCommand.Execute(null);
            Assert.That((Panel.SelectedStep, Panel.SelectedRecipeStep, Panel.HasNextStep), Is.EqualTo(((RecipePanelStepViewModel)Panel.ConfirmationStep, (RecipeStepViewModel?)null, false)));
            Panel.BackCommand.Execute(null);
            Panel.BackCommand.Execute(null);
            Assert.That(Panel.SelectedStep, Is.EqualTo(Step(RecipeStep.Content)));

            await PressAsync(Panel.RunCommand);
            Assert.That((Panel.SelectedStep, Panel.RunName.ToString()), Is.EqualTo(((RecipePanelStepViewModel)Panel.ConfirmationStep, "Recipe_export")));
            Assert.That(Panel.ConfirmationStep.Choices.Select(step => step.Step), Is.EqualTo(new[] { RecipeStep.Content, RecipeStep.Destination, RecipeStep.Format }), "course data has no look");
            Assert.That(openEvent.ListWrittenFiles(), Is.Empty);
            await PressAsync(Panel.RunCommand);
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] { "GRC.gpx" }));
            Assert.That((Panel.IsShown, Panel.IsAsking), Is.EqualTo((false, false)));

            // The next run begins with the first question again.
            await PressAsync(Window.RunRecipeCommand);
            Assert.That(Panel.SelectedStep, Is.EqualTo(Step(RecipeStep.Content)));
        }

        /// <summary>
        /// At the run, a preset recipe asks its content, destination, format and page, and not its look. The one for plate printing has decided its device,
        /// which gets files alone. The TIFF is the only format of its look, which leaves the connection and the format one value.
        /// </summary>
        /// <param name="id">The recipe.</param>
        /// <param name="questions">The questions, step by step.</param>
        [TestCase(Recipe.PlatePrintingId, "Content Courses PartsOfMap, Folder FileDivision FileNames, Format MapContent, LargePrintArea WidePage")]
        [TestCase(Recipe.ProcessTonesId, "Content Courses PartsOfMap, PresentationDevice TargetDevice Connection Folder FileDivision FileNames, Format MapContent, LargePrintArea WidePage")]
        [TestCase(Recipe.ScreenedLaserPrintingId, "Content Courses PartsOfMap, PresentationDevice TargetDevice Folder FileNames, WorldFile, WidePage")]
        public async Task PresetRecipeAsksAllButItsLook(string id, string questions)
        {
            Select(id);
            await PressAsync(Window.RunRecipeCommand);
            Assert.That(string.Join(", ", ShownQuestions.GroupBy(RecipeSteps.StepOf).Select(ofStep => string.Join(" ", ofStep))), Is.EqualTo(questions));
        }

        /// <summary>The confirmation alone opens the panel too, and it is the only page.</summary>
        [Test]
        public async Task ConfirmationIsAskedAlone()
        {
            SelectRecipe(PrintFormat.Gpx, asksConfirmation: true);
            await PressAsync(Window.RunRecipeCommand);
            AssertQuestions(Panel.ConfirmationStep, Panel.ConfirmationStep);
            Assert.That((Panel.HasStepColumn, Panel.CanHideStepColumn), Is.EqualTo((false, false)));
            await PressAsync(Panel.RunCommand);
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] { "GRC.gpx" }));
        }

        /// <summary>
        /// The button hides the questions, and shows them again where the user was, with the answers. The user can also close the panel. Changing
        /// the recipe or selecting another one begins the questions anew.
        /// </summary>
        [Test]
        public async Task HiddenQuestionsGoOnWhereTheUserWas()
        {
            SelectRecipe(PrintFormat.Svg, asksConfirmation: false, RecipeStep.Content, RecipeStep.Format, RecipeStep.Page);
            await PressAsync(Window.RunRecipeCommand);
            Panel.ContentStep.HasSelectedCourses = true;
            Panel.ContentStep.SelectCourses(new[] { openEvent.FindCourse("Course 1") }, new Dictionary<Id<Course>, VariationChoices>());
            Panel.NextCommand.Execute(null);
            Panel.FormatTab.FormatSettings.SvgIsCompressed = true;

            await PressAsync(Window.RunRecipeCommand);
            Assert.That((Panel.IsShown, Panel.IsAsking), Is.EqualTo((false, false)));
            await PressAsync(Window.RunRecipeCommand);
            AssertQuestions(Step(RecipeStep.Format), Step(RecipeStep.Content), Step(RecipeStep.Format), Step(RecipeStep.Page));
            Assert.That((Panel.FormatTab.FormatSettings.SvgIsCompressed, Panel.CreateRequest().Courses.CourseCount, IsChanged), Is.EqualTo((true, 1, false)));

            Panel.ToggleAllStepsCommand.Execute(null);
            Panel.SelectedStep = Panel.ColorantsStep;
            Panel.HideCommand.Execute(null);
            await PressAsync(Window.RunRecipeCommand);
            Assert.That((Panel.ShowsAllSteps, Panel.SelectedStep), Is.EqualTo((true, (RecipePanelStepViewModel)Panel.ColorantsStep)));

            Panel.EditCommand.Execute(null);
            Assert.That((Panel.IsAsking, Panel.ShowsAllSteps, Panel.RunCommand.CanExecute(null)), Is.EqualTo((false, true, false)));
            await PressAsync(Window.RunRecipeCommand);
            AssertQuestions(Step(RecipeStep.Content), Step(RecipeStep.Content), Step(RecipeStep.Format), Step(RecipeStep.Page));

            Panel.NextCommand.Execute(null);
            Select(Recipe.PlatePrintingId);
            Window.SelectRecipeCommand.Execute(Saved("user:" + Name));
            await PressAsync(Window.RunRecipeCommand);
            Assert.That(Panel.SelectedStep, Is.EqualTo(Step(RecipeStep.Content)));
        }

        /// <summary>
        /// The user can see all the steps among the questions and change a decided one, which changes the recipe. A question that the user decides, with
        /// its flag, stays in sight until the user has seen all the steps. A question that another choice answers leaves the panel.
        /// </summary>
        [Test]
        public async Task QuestionsFollowTheChoices()
        {
            SelectRecipe(PrintFormat.Pdf, asksConfirmation: false, RecipeStep.Content, RecipeStep.Colorants, RecipeStep.Format);
            await PressAsync(Window.RunRecipeCommand);
            AssertQuestions(Panel.ContentStep, Panel.ContentStep, Step(RecipeStep.Format), Panel.ColorantsStep);
            Assert.That((Panel.CanShowQuestions, Panel.ShowStepsName.Key), Is.EqualTo((true, "Recipe_showAllStepsButton")));

            Panel.ToggleAllStepsCommand.Execute(null);
            Assert.That(Panel.ShownSteps, Is.EqualTo(Panel.Steps));
            Assert.That((Panel.ShowStepsName.Key, Panel.HasNameRow, IsChanged), Is.EqualTo(("Recipe_showQuestionsButton", true, false)));
            Panel.SelectedStep = Panel.MapColorsStep;
            Panel.Find(PresentationDevice.Display).Select();
            Panel.ToggleAllStepsCommand.Execute(null);
            Assert.That(Panel.ColorantsStep.IsFollowing, Is.True);
            AssertQuestions(Step(RecipeStep.Format), Panel.ContentStep, Step(RecipeStep.Format));
            Assert.That((IsChanged, Panel.HasNameRow), Is.EqualTo((true, true)));
            Panel.RevertCommand.Execute(null);
            AssertQuestions(Step(RecipeStep.Format), Panel.ContentStep, Step(RecipeStep.Format), Panel.ColorantsStep);
            Panel.SelectedStep = Panel.ColorantsStep;

            Panel.ColorantsStep.OptionsQuestion.IsAsked = false;
            AssertQuestions(Panel.ColorantsStep, Panel.ContentStep, Step(RecipeStep.Format), Panel.ColorantsStep);
            Assert.That(Panel.ColorantsStep.IsDecided, Is.True);
            Panel.ToggleAllStepsCommand.Execute(null);
            Panel.ToggleAllStepsCommand.Execute(null);
            AssertQuestions(Step(RecipeStep.Format), Panel.ContentStep, Step(RecipeStep.Format));

            Assert.That(UserInterfaceTexts.InEnglish(Panel.Find(PrintContent.CourseData).Obstacle), Does.StartWith("The presentation device is decided: a printer."));
            Panel.Find(PrintContent.Descriptions).Select();
            AssertQuestions(Panel.ContentStep, Panel.ContentStep);
            Assert.That(Panel.RunCommand.CanExecute(null), Is.True);
            await PressAsync(Panel.RunCommand);
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] { string.Format(MiscText.DescriptionsFileName, "GRC") + ".pdf" }));
            Assert.That(IsChanged, Is.True, "a run saves no changes");
        }

        /// <summary>Several questions have a column of the steps, which the user can hide. The user settings remember it. All the steps always have the column.</summary>
        [Test]
        public async Task ColumnOfTheQuestionsCanBeHidden()
        {
            SelectRecipe(PrintFormat.Pdf, asksConfirmation: false, RecipeStep.Colorants, RecipeStep.Page);
            await PressAsync(Window.RunRecipeCommand);
            Assert.That((Panel.HasStepColumn, Panel.CanHideStepColumn, Panel.StepColumnName.Key), Is.EqualTo((true, true, "Recipe_hideSteps")));
            Panel.ToggleStepColumnCommand.Execute(null);
            Assert.That((Panel.HasStepColumn, Panel.CanHideStepColumn, Panel.StepColumnName.Key), Is.EqualTo((false, true, "Recipe_showSteps")));

            openEvent.RestartUserSettings();
            await PressAsync(Window.RunRecipeCommand);
            await PressAsync(Window.RunRecipeCommand);
            Assert.That(Panel.HasStepColumn, Is.False);
            Panel.ToggleAllStepsCommand.Execute(null);
            Assert.That((Panel.HasStepColumn, Panel.CanHideStepColumn), Is.EqualTo((true, false)));
            Panel.ToggleAllStepsCommand.Execute(null);
            Panel.ToggleStepColumnCommand.Execute(null);
            Assert.That(Panel.HasStepColumn, Is.True);
        }

        // ===== What prevents the run =====

        /// <summary>
        /// A recipe that has decided everything opens the panel with the decided question that prevents its run, and with nothing else. The step and the
        /// bottom of the panel tell the reason. The question stays there, decided, when the user has taken the obstacle away.
        /// </summary>
        [Test]
        public async Task ObstacleBringsItsDecidedQuestion()
        {
            // The map colors, which the user identifies from the panel
            SelectRecipe(PrintFormat.Pdf);
            Panel.EditCommand.Execute(null);
            Choose(Panel.MapColorsStep, PresentationMapColors.IofColors);
            Panel.SaveCommand.Execute(null);
            Panel.HideCommand.Execute(null);
            await PressAsync(Window.RunRecipeCommand);
            TextReference missingAnswers = TextReference.Literal(string.Format(MiscText.MapColorsAreNotIdentified, openEvent.Controller.GetMapColorsToIdentify().Count));
            AssertQuestions(Panel.MapColorsStep, Panel.MapColorsStep);
            AssertDecidedQuestion(RecipeQuestion.MapColors);
            Assert.That(Panel.Findings, Is.EqualTo(new[] { new OutputFinding(missingAnswers, IsObstacle: true, IsOfMapColorIdentification: true) }));
            Assert.That((Panel.MapColorsStep.Obstacle, Panel.RunCommand.CanExecute(null)), Is.EqualTo((missingAnswers, false)));
            openEvent.Answer = dialog => {
                foreach (MapColorRow row in ((MapColorIdentificationDialogViewModel)dialog).Rows)
                    row.SelectedOption = row.Options.Single(option => option.Answer?.Equals(MapColorAnswer.OwnColor) == true);
                return Task.FromResult(true);
            };
            await Panel.MapColorsStep.IdentifyMapColorsCommand.ExecuteAsync(null);
            Window.UpdateStateOnIdle();
            Assert.That((Panel.Findings.Count, Panel.MapColorsStep.Obstacle, Panel.RunCommand.CanExecute(null)), Is.EqualTo((0, (TextReference?)null, true)));
            AssertQuestions(Panel.MapColorsStep, Panel.MapColorsStep);
            AssertDecidedQuestion(RecipeQuestion.MapColors);

            // Another folder without a path
            SelectRecipe(PrintFormat.Gpx);
            Panel.EditCommand.Execute(null);
            Panel.DestinationTab.Files.Folder.BaseFolderIndex = (int)BaseFolder.Other;
            Panel.DestinationTab.Files.Folder.FolderPath = "";
            await PressAsync(Window.RunRecipeCommand);
            AssertQuestions(Step(RecipeStep.Destination), Step(RecipeStep.Destination));
            AssertDecidedQuestion(RecipeQuestion.Folder);
            Assert.That((Step(RecipeStep.Destination).Obstacle, Panel.RunCommand.CanExecute(null)), Is.EqualTo((TextReference.Literal(MiscText.NoFolderSelected), false)));
            Panel.DestinationTab.Files.Folder.FolderPath = Path.Combine(openEvent.Folder, "waypoints");
            Assert.That((Step(RecipeStep.Destination).Obstacle, Panel.RunCommand.CanExecute(null)), Is.EqualTo(((TextReference?)null, true)));
            AssertDecidedQuestion(RecipeQuestion.Folder);
            await PressAsync(Panel.RunCommand);
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] { "waypoints/GRC.gpx" }));

            // No courses
            SelectRecipe(PrintFormat.Pdf, asksConfirmation: false, RecipeStep.Content);
            await PressAsync(Window.RunRecipeCommand);
            Panel.ContentStep.HasSelectedCourses = true;
            Panel.ContentStep.SelectCourses(Array.Empty<Id<Course>>(), new Dictionary<Id<Course>, VariationChoices>());
            Assert.That((Panel.ContentStep.Obstacle, Panel.RunCommand.CanExecute(null)), Is.EqualTo((TextReference.Literal(MiscText.NoCoursesSelected), false)));

            void AssertDecidedQuestion(RecipeQuestion question)
            {
                Assert.That(ShownQuestions, Is.EqualTo(new[] { question }));
                Assert.That((Question(question).IsAsked, Question(question).State), Is.EqualTo((false, RecipeQuestionState.Decided)));
            }
        }

        // ===== The questions of the run and its end =====

        /// <summary>The application asks before it overwrites files. When the user declines, the panel stays as it was.</summary>
        [Test]
        public async Task OverwritingIsAsked()
        {
            string file = Path.Combine(openEvent.Folder, "GRC.gpx");
            File.WriteAllText(file, "old");
            IReadOnlyList<string>? asked = null;
            bool isAccepted = false;
            openEvent.Answer = dialog => {
                asked = ((OverwritingFilesDialogViewModel)dialog).Filenames;
                return Task.FromResult(isAccepted);
            };

            SelectRecipe(PrintFormat.Gpx);
            await PressAsync(Window.RunRecipeCommand);
            Assert.That(asked, Is.EqualTo(new[] { file }));
            Assert.That((File.ReadAllText(file), Panel.IsShown, Panel.IsRunning, Panel.Notice), Is.EqualTo(("old", false, false, (TextReference?)null)));

            SelectRecipe(PrintFormat.Gpx, asksConfirmation: false, RecipeStep.Content, RecipeStep.Destination);
            await PressAsync(Window.RunRecipeCommand);
            Panel.NextCommand.Execute(null);
            Assert.That(Panel.DestinationTab.Files.ExistingFiles, Is.EqualTo(new[] { "GRC.gpx" }));
            await PressAsync(Panel.RunCommand);
            Assert.That((File.ReadAllText(file), Panel.IsShown, Panel.SelectedStep, Panel.Findings.Count), Is.EqualTo(("old", true, (RecipePanelStepViewModel)Step(RecipeStep.Destination), 0)));

            isAccepted = true;
            await PressAsync(Panel.RunCommand);
            Assert.That(File.ReadAllText(file), Does.Contain("<gpx"));
            Assert.That(Panel.IsShown, Is.False);
        }

        /// <summary>
        /// After an error, the panel tells the reason and stays open, and the user can try again. A recipe that asks nothing opens the panel for the reason,
        /// with the question of the printer or of the folder.
        /// </summary>
        [Test]
        public async Task ErrorLeavesThePanelOpen()
        {
            openEvent.Printing!.Error = new IOException("no paper");
            SelectRecipe(PrintFormat.Raster);
            await PressAsync(Window.RunRecipeCommand);
            Assert.That(ShownQuestions, Is.EqualTo(new[] { RecipeQuestion.Connection }));
            AssertFailure("GRC", "no paper");
            openEvent.Printing.Error = null;
            await PressAsync(Panel.RunCommand);
            Assert.That((Panel.IsShown, Panel.Findings.Count, openEvent.Printing.Jobs.Count), Is.EqualTo((false, 0, 1)));

            string folderInTheWay = Directory.CreateDirectory(Path.Combine(openEvent.Folder, "GRC.gpx")).FullName;
            SelectRecipe(PrintFormat.Gpx);
            await PressAsync(Window.RunRecipeCommand);
            Assert.That(ShownQuestions, Is.EqualTo(new[] { RecipeQuestion.Folder }));
            AssertFailure(MiscText.CannotExport, "GRC.gpx");
            SelectRecipe(PrintFormat.Gpx, asksConfirmation: false, RecipeStep.Content);
            await PressAsync(Window.RunRecipeCommand);
            await PressAsync(Panel.RunCommand);
            AssertQuestions(Step(RecipeStep.Content), Step(RecipeStep.Content));
            AssertFailure(MiscText.CannotExport, "GRC.gpx");
            Panel.ContentStep.HasAllControls = true;
            Assert.That(Panel.Findings, Is.Empty, "the user has changed something");

            Directory.Delete(folderInTheWay);
            await PressAsync(Panel.RunCommand);
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] { "GRC.gpx" }));

            void AssertFailure(string what, string reason)
            {
                Assert.That((Panel.IsShown, Panel.IsRunning, Panel.RunCommand.CanExecute(null), Panel.Notice), Is.EqualTo((true, false, true, (TextReference?)null)));
                Assert.That(Panel.Findings, Has.Count.EqualTo(1));
                Assert.That((Panel.Findings[0].IsObstacle, Panel.Findings[0].Text.ToString().Contains(what), Panel.Findings[0].Text.ToString().Contains(reason)), Is.EqualTo((true, true, true)), Panel.Findings[0].Text.ToString());
                Assert.That(openEvent.Messages, Is.Empty);
            }
        }

        /// <summary>When the user cancels the run in the dialog of the progress, nothing more goes out, and the panel stays as it was, without an error.</summary>
        [Test]
        public async Task CancelledRunLeavesThePanelAsItWas()
        {
            openEvent.UserClosesOwnedDialogs = true;
            SelectRecipe(PrintFormat.Pdf);
            await PressAsync(Window.RunRecipeCommand);
            Assert.That(openEvent.OwnedDialogs, Has.Count.EqualTo(1));
            Assert.That((Panel.IsShown, Panel.IsRunning, Panel.Notice), Is.EqualTo((false, false, (TextReference?)null)));

            SelectRecipe(PrintFormat.Raster, asksConfirmation: false, RecipeStep.Content, RecipeStep.Page);
            await PressAsync(Window.RunRecipeCommand);
            Panel.NextCommand.Execute(null);
            await PressAsync(Panel.RunCommand);
            Assert.That((Panel.IsShown, Panel.SelectedStep, Panel.Findings.Count, Panel.Notice), Is.EqualTo((true, (RecipePanelStepViewModel)Step(RecipeStep.Page), 0, (TextReference?)null)));
            Assert.That(openEvent.Printing!.Jobs, Is.Empty);
        }

        /// <summary>The application asks about a map whose objects are not all drawn before the map goes out, and not before a file without the map.</summary>
        [Test]
        public async Task MapWithObjectsThatAreNotDrawnIsConfirmed()
        {
            string map = Path.Combine(OpenEvent.FindSources(), "MapModel", "TestFiles", "ocadimport", "nonrenderable12.ocd");
            openEvent.Controller.ChangeMapFile(MapType.OCAD, map, 10000, 0);
            int questions = 0;
            openEvent.Answer = dialog => {
                ++questions;
                Assert.That(((NonPrintableObjectsDialogViewModel)dialog).ShowCancelButton, Is.True);
                return Task.FromResult(false);
            };

            SelectRecipe(PrintFormat.Pdf);
            await PressAsync(Window.RunRecipeCommand);
            Assert.That((questions, openEvent.ListWrittenFiles().Length), Is.EqualTo((1, 0)));
            SelectRecipe(PrintFormat.IofXml);
            await PressAsync(Window.RunRecipeCommand);
            Assert.That((questions, openEvent.ListWrittenFiles().Length), Is.EqualTo((1, 1)));
        }

        // ===== What the application remembers =====

        /// <summary>
        /// The answers are the suggestions of the next run, also after the application restarts. They change no decision, and the courses and the
        /// name of the file stay with the event.
        /// </summary>
        [Test]
        public async Task AnswersAreTheSuggestionsOfTheNextRun()
        {
            SelectRecipe(PrintFormat.Gpx, asksConfirmation: false, RecipeStep.Content, RecipeStep.Format, RecipeStep.Destination);
            await PressAsync(Window.RunRecipeCommand);
            Panel.ContentStep.HasAllControls = true;
            Panel.FormatTab.FormatSettings.WaypointPrefix = "W";
            Panel.DestinationTab.Files.FileName = "waypoints";
            await PressAsync(Panel.RunCommand);
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] { "waypoints.gpx" }));
            Assert.That(IsChanged, Is.False);

            await PressAsync(Window.RunRecipeCommand);
            Assert.That((Panel.ContentStep.HasAllControls, Panel.FormatTab.FormatSettings.WaypointPrefix, Panel.DestinationTab.Files.FileName), Is.EqualTo((true, "W", "waypoints")));
            openEvent.RestartUserSettings();
            Recipe saved = Saved("user:" + Name);
            Assert.That((saved.HasAllControls, saved.RouteSettings.WaypointPrefix, saved.RouteSettings.FileName), Is.EqualTo((true, "W", (string?)null)));
            Assert.That(saved.AskedQuestions, Is.EqualTo(new[] { RecipeStep.Content, RecipeStep.Destination, RecipeStep.Format }.SelectMany(RecipeSteps.QuestionsOf)));
        }

        /// <summary>
        /// A new recipe suggests the settings of the last run on each route, until the user has made a choice in their question. In the questions before
        /// its run, the suggestions show, and an answer decides nothing.
        /// </summary>
        [Test]
        public async Task NewRecipeSuggestsTheLastSettings()
        {
            SelectRecipe(PrintFormat.Gpx);
            Panel.EditCommand.Execute(null);
            Panel.FormatTab.FormatSettings.WaypointPrefix = "W";
            Panel.DestinationTab.Files.Folder.FolderPath = "gps";
            await PressAsync(Window.RunRecipeCommand);
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] { "gps/GRC.gpx" }));

            Window.NewRecipeCommand.Execute(null);
            Assert.That((Step(RecipeStep.Destination).IsUntouched, Step(RecipeStep.Format).IsUntouched), Is.EqualTo((true, true)));
            Panel.Select(PrintContent.CourseData, PrintFormat.Gpx);
            Assert.That((Panel.FormatTab.FormatSettings.WaypointPrefix, Panel.DestinationTab.Files.Folder.FolderPath), Is.EqualTo(("W", "gps")), "the choice of the format is no choice of its settings");
            Panel.FormatTab.FormatSettings.WaypointPrefix = "X";
            Panel.Find(PrintFormat.IofXml).Select();
            Panel.Find(PrintFormat.Gpx).Select();
            Assert.That((Panel.FormatTab.FormatSettings.WaypointPrefix, Panel.DestinationTab.Files.Folder.FolderPath), Is.EqualTo(("X", "gps")), "the user has chosen the settings of the format");
            Assert.That((Step(RecipeStep.Destination).IsFollowing, Step(RecipeStep.Format).IsDecided, Panel.DestinationTab.Files.FileNamesQuestion.IsAsked), Is.EqualTo((true, true, false)), "the content leaves no device");

            Ask(RecipeStep.Content, true);
            await PressAsync(Window.RunRecipeCommand);
            foreach (bool hasAllControls in new[] { false, true }) {
                Panel.ContentStep.HasAllControls = hasAllControls;
                AssertQuestions(Panel.ContentStep, Panel.ContentStep);
                Assert.That(ShownQuestions, Is.EqualTo(new[] { RecipeQuestion.Courses }), "the decided format leaves one content");
            }
            Assert.That((Panel.ContentStep.IsAsked, Panel.ContentStep.IsUntouched), Is.EqualTo((true, false)));
        }

        // ===== The routes =====

        /// <summary>
        /// The user saves the choices of a command of the menu as a recipe, which then makes the same files, or the same print job, on each route
        /// as the command. The texts of the files that tell the time are not compared.
        /// </summary>
        /// <param name="route">The route.</param>
        [TestCaseSource(typeof(RouteCase), nameof(RouteCase.All))]
        public async Task SavedRecipeMakesWhatTheCommandMakes(RouteCase route)
        {
            PanelChoices choices = new PanelChoices(openEvent, "files", openEvent.FindCourse("Exchg"));
            route.OpenPanel(openEvent, choices);
            await PressAsync(Panel.RunCommand);
            Dictionary<string, string> filesOfCommand = ReadFiles();
            string[] jobsOfCommand = openEvent.Printing!.Jobs.ToArray();
            Assert.That(filesOfCommand.Keys.Select(Path.GetFileName).Order(StringComparer.Ordinal), Is.EqualTo(route.Files));
            Assert.That(jobsOfCommand, Has.Length.EqualTo((route.Files.Count == 0) ? 1 : 0));

            route.OpenPanel(openEvent, choices);
            Panel.ToggleAllStepsCommand.Execute(null);
            Panel.Name = Name;
            Panel.SaveCommand.Execute(null);
            Panel.HideCommand.Execute(null);
            Assert.That((Panel.Recipe.Name, Window.SelectedName.ToString(), IsChanged), Is.EqualTo((Name, Name, false)));
            Assert.That((Saved("user:" + Name).Content, Saved("user:" + Name).Format), Is.EqualTo((route.Start.Content, route.Format)));

            await PressAsync(Window.RunRecipeCommand);
            Assert.That((Panel.IsAsking, Panel.Findings.Any(finding => finding.IsObstacle)), Is.EqualTo((true, false)));
            await PressAsync(Panel.RunCommand);
            Assert.That((Panel.IsShown, Panel.Notice != null, Panel.Recipe.Name), Is.EqualTo((false, true, Name)));
            Assert.That(ReadFiles(), Is.EqualTo(filesOfCommand));
            Assert.That(openEvent.Printing.Jobs.Skip(jobsOfCommand.Length), Is.EqualTo(jobsOfCommand));

            // Reads the files in the folder, and deletes them. The bytes are characters, so that a text without its times is comparable too.
            // IOF XML of version 2 tells its time in ModifyDate.
            Dictionary<string, string> ReadFiles()
            {
                Dictionary<string, string> files = Directory.GetFiles(choices.Folder).ToDictionary(file => file, file => Regex.Replace(Encoding.Latin1.GetString(File.ReadAllBytes(file)), @"\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d[^""<]*|<ModifyDate>.*?</ModifyDate>", "time", RegexOptions.Singleline));
                foreach (string file in files.Keys)
                    File.Delete(file);
                return files;
            }
        }

        // ===== Helpers =====

        // Presses a button, which does nothing while it is disabled.
        private static async Task PressAsync(IAsyncRelayCommand command)
        {
            if (command.CanExecute(null))
                await command.ExecuteAsync(null);
        }

        // Saves a recipe of the user and selects it. The printer gets punch cards, as the rasters of the maps take a long time.
        // format: its format, which tells the content and the destination.
        // asksConfirmation: whether it asks for a confirmation.
        // askedSteps: the steps whose questions it asks.
        private void SelectRecipe(PrintFormat format, bool asksConfirmation = false, params RecipeStep[] askedSteps)
        {
            PrintContent content = format switch { PrintFormat.Raster => PrintContent.PunchCards, PrintFormat.Pdf or PrintFormat.Svg => PrintContent.CourseMaps, _ => PrintContent.CourseData };
            SelectRecipe(content, format, askedSteps.SelectMany(RecipeSteps.QuestionsOf), asksConfirmation);
        }

        // Checks the pages of the panel while it asks, and which one is open.
        private void AssertQuestions(RecipePanelStepViewModel selected, params RecipePanelStepViewModel[] steps)
        {
            Assert.That((Panel.IsShown, Panel.IsAsking), Is.EqualTo((true, true)));
            Assert.That(Panel.ShownSteps, Is.EqualTo(steps));
            Assert.That(Panel.SelectedStep, Is.EqualTo(selected));
        }
    }
}
