// RecipeSelectionTests.cs
//
// Tests of the selected recipe: its changes, its answers, its flags and its request.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Selects recipes, changes them, and takes the changes back.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class RecipeSelectionTests
    {
        private OpenEvent openEvent = null!;
        private PrintAndExportRunner runner = null!;
        private Recipes recipes = null!;
        private RecipeSelection selection = null!;
        private IEnumerable<RecipeQuestion> questionsOfEvent = null!;     // The questions whose answers belong to the event.
        private int changeCount;

        /// <summary>Opens the event.</summary>
        [OneTimeSetUp]
        public async Task OpenTheEvent()
        {
            openEvent = await OpenEvent.OpenAsync(new StandInPrinting(printUsingPdf: true));
            runner = openEvent.CreateRunner();
        }

        /// <summary>Closes the event.</summary>
        [OneTimeTearDown]
        public void CloseTheEvent()
        {
            openEvent.Dispose();
        }

        /// <summary>Starts with the preset recipes and one of the user, which asks its map colors and its page.</summary>
        [SetUp]
        public void Initialize()
        {
            recipes = Recipes.ReadFrom(new UserSettings());
            recipes.Save(PlatePrinting with { Id = null, Name = "Evening", AskedQuestions = QuestionsOf(RecipeStep.MapColors, RecipeStep.Page) });
            questionsOfEvent = Array.Empty<RecipeQuestion>();
            selection = new RecipeSelection(recipes, runner, recipe => questionsOfEvent);
            changeCount = 0;
            selection.Changed += () => ++changeCount;
        }

        private Recipe PlatePrinting => recipes.Find("application:plate-printing");

        private Recipe Evening => recipes.Find("user:Evening");

        /// <summary>The selection is at first the default view, which shows the map as on a display and makes no request.</summary>
        [Test]
        public void SelectionStartsWithTheDefaultView()
        {
            Assert.That(selection.Recipe, Is.Null);
            Assert.That(selection.Look, Is.EqualTo(MapPresentation.Display));
            Assert.That(selection.IsChanged, Is.False);
            Assert.That(selection.CreateRequest(SelectCourse()), Is.Null);

            selection.Select(PlatePrinting);
            Assert.That(selection.Look, Is.EqualTo(MapPresentation.PlatePrinting));
            Assert.That(changeCount, Is.EqualTo(1));

            selection.Select(null);
            Assert.That(selection.Look, Is.EqualTo(MapPresentation.Display));
            Assert.That(changeCount, Is.EqualTo(2));
        }

        /// <summary>The request is that of the recipe with its changes, for the courses given.</summary>
        [Test]
        public void RequestHasTheChanges()
        {
            selection.Select(Evening);
            Choose(RecipeQuestion.Colorants, PresentationColorants.Cmyk);
            CourseSelection courses = SelectCourse();
            PrintAndExportRequest request = selection.CreateRequest(courses);

            Assert.That(request.Courses, Is.SameAs(courses));
            Assert.That(request.Presentation, Is.EqualTo(MapPresentation.ProcessTones));
            Assert.That((request.Connection, request.Format), Is.EqualTo((DeviceConnection.File, PrintFormat.Pdf)));
        }

        /// <summary>The changes of a recipe stay while another recipe is selected, and the saved recipe stays as it is.</summary>
        [Test]
        public void ChangesStayWhileAnotherRecipeIsSelected()
        {
            Recipe saved = Evening;
            selection.Select(saved);
            Assert.That(selection.IsChanged, Is.False);
            Choose(RecipeQuestion.Colorants, PresentationColorants.Cmyk);
            Recipe changed = selection.Recipe;
            Assert.That(selection.IsChanged, Is.True);

            selection.Select(PlatePrinting);
            Assert.That(selection.IsChanged, Is.False);
            Assert.That(selection.HasChanges(saved), Is.True);
            Assert.That(Evening, Is.EqualTo(saved));

            selection.Select(saved);
            Assert.That(selection.Recipe, Is.EqualTo(changed));
            Assert.That(selection.IsChanged, Is.True);
        }

        /// <summary>Revert gives the saved recipe back.</summary>
        [Test]
        public void RevertGivesTheSavedRecipeBack()
        {
            selection.Select(Evening);
            Choose(RecipeQuestion.Rasterizing, PresentationRasterizer.Device);
            Choose(RecipeQuestion.Colorants, PresentationColorants.Cmyk);
            selection.Ask(RecipeQuestion.LargePrintArea, false);
            selection.AskConfirmation(true);
            selection.Revert();

            Assert.That(selection.Recipe, Is.EqualTo(Evening));
            Assert.That(selection.IsChanged || selection.HasChanges(Evening), Is.False);
        }

        /// <summary>Each decided value, each flag and the confirmation is a change, and the same value again is none.</summary>
        [Test]
        public void SameValueAgainIsNoChange()
        {
            selection.Select(Evening);
            Assert.That(ChangesAndBack(() => Choose(RecipeQuestion.PresentationDevice, PresentationDevice.Display), () => Choose(RecipeQuestion.PresentationDevice, PresentationDevice.PrintingPress), () => Choose(RecipeQuestion.Colorants, PresentationColorants.SpotColors)));
            Assert.That(ChangesAndBack(() => ChooseSettings(RecipeQuestion.FileDivision, settings => settings.FileDivision = CoursePdfSettings.PdfFileCreation.SingleFile), () => ChooseSettings(RecipeQuestion.FileDivision, settings => settings.FileDivision = CoursePdfSettings.PdfFileCreation.FilePerCourse)));
            Assert.That(ChangesAndBack(() => ChooseSettings(RecipeQuestion.FileNames, settings => settings.FileNamePrefix = "p"), () => ChooseSettings(RecipeQuestion.FileNames, settings => settings.FileNamePrefix = "")), "the default, which the saved recipe lacks");
            Assert.That(ChangesAndBack(() => selection.Choose(RecipeQuestion.Courses, selection.Recipe with { HasAllControls = true }), () => selection.Choose(RecipeQuestion.Courses, selection.Recipe with { HasAllControls = false })));
            foreach (RecipeQuestion question in RecipeSteps.AllQuestions.Except(Evening.AskedQuestions))
                Assert.That(ChangesAndBack(() => selection.Ask(question, true), () => selection.Ask(question, false)), question.ToString());
            Assert.That(ChangesAndBack(() => selection.AskConfirmation(true), () => selection.AskConfirmation(false)));

            Choose(RecipeQuestion.Colorants, PresentationColorants.SpotColors);
            Assert.That(selection.IsChanged, Is.False);
        }

        /// <summary>An answer to an asked question is no change. The recipe keeps it for the next run.</summary>
        [Test]
        public void AnswerIsNoChange()
        {
            selection.Select(Evening);
            selection.Choose(RecipeQuestion.Shades, selection.Recipe with { Look = selection.Recipe.Look with { ShadeTableId = "iof-2024" } });
            ChooseSettings(RecipeQuestion.WidePage, settings => settings.TurnsWidePage = true);

            Assert.That(selection.IsChanged, Is.False);
            Assert.That((Evening.Look.ShadeTableId, Evening.RouteSettings.TurnsWidePage), Is.EqualTo(("iof-2024", (bool?)true)));
            Assert.That(new RecipeSelection(recipes, runner).HasChanges(Evening), Is.False);
        }

        /// <summary>The answers of a changed recipe go with its changes, as they can depend on them.</summary>
        [Test]
        public void AnswersOfAChangedRecipeGoWithItsChanges()
        {
            Recipe saved = PlatePrinting;
            selection.Select(saved);
            Choose(RecipeQuestion.Colorants, PresentationColorants.Cmyk);
            Assert.That(Choose(RecipeQuestion.Format, PrintFormat.Svg), Is.Empty);
            Assert.That(PlatePrinting, Is.EqualTo(saved));
            selection.Revert();
            Assert.That(selection.Recipe, Is.EqualTo(saved));
        }

        /// <summary>
        /// A new recipe asks all its questions. A choice of the user decides its question, with the ones that refine it, and the recipe stays while
        /// another one is selected.
        /// </summary>
        [Test]
        public void ChoiceDecidesAQuestionOfANewRecipe()
        {
            Assert.That(selection.NewRecipe, Is.Null);
            Recipe processTones = recipes.Find("application:process-tones");
            selection.SelectNew(processTones, new PrintAndExportMemory());
            Assert.That(selection.Recipe.AskedQuestions, Is.EqualTo(RecipeSteps.AllQuestions));
            Assert.That((selection.Recipe.Id, selection.Recipe.Name, selection.SavedRecipe), Is.EqualTo(((string?)null, (string?)null, (Recipe?)null)));
            Assert.That(selection.IsChanged, Is.True);

            Choose(RecipeQuestion.MapColors, PresentationMapColors.NumbersOfMap);
            Assert.That(selection.Recipe.Asks(RecipeQuestion.MapColors), Is.False, "the choice of the suggested value");
            Assert.That(Choose(RecipeQuestion.Format, PrintFormat.SeparatedTiff), Is.EqualTo(new[] { RecipeQuestion.Rasterizing }));
            Assert.That(selection.Recipe.AskedQuestions, Is.EqualTo(RecipeSteps.AllQuestions.Except(QuestionsOf(RecipeStep.MapColors, RecipeStep.Format))));
            ChooseSettings(RecipeQuestion.Folder, settings => settings.OutputFolder = new OutputFolder(BaseFolder.EventFile, "maps"));
            Assert.That(QuestionsOf(RecipeStep.Destination).Where(selection.Recipe.Asks), Is.EqualTo(QuestionsOf(RecipeStep.Destination).Except(new[] { RecipeQuestion.Folder })), "a question that refines another decides itself alone");

            Recipe unsaved = selection.Recipe;
            selection.Select(null);
            Assert.That(selection.NewRecipe, Is.EqualTo(unsaved));
            selection.Select(selection.NewRecipe);
            Assert.That(selection.Recipe, Is.EqualTo(unsaved));

            selection.SelectNew(processTones, new PrintAndExportMemory());
            Assert.That(selection.NewRecipe, Is.Not.EqualTo(unsaved), "another new recipe takes its place");
        }

        /// <summary>
        /// The user has the last word on the flags of a new recipe: a choice does not decide a question whose flag the user has pressed, and neither does
        /// an answer before a run.
        /// </summary>
        [Test]
        public void FlagOfTheUserStaysInANewRecipe()
        {
            selection.SelectNew(recipes.Find("application:process-tones"), new PrintAndExportMemory());
            Assert.That((selection.IsUntouched(RecipeQuestion.Colorants), selection.IsUntouched(RecipeQuestion.Shades)), Is.EqualTo((true, true)));
            selection.Ask(RecipeQuestion.Colorants, false);
            selection.Ask(RecipeQuestion.Colorants, true);
            Choose(RecipeQuestion.Colorants, PresentationColorants.Rgb);
            Assert.That((selection.Recipe.Asks(RecipeQuestion.Colorants), selection.IsUntouched(RecipeQuestion.Colorants)), Is.EqualTo((true, false)));

            selection.Choose(RecipeQuestion.MapColors, selection.Recipe.WithValue(RecipeQuestion.MapColors, PresentationMapColors.IofColors), isAnswer: true);
            Assert.That((selection.Recipe.Asks(RecipeQuestion.MapColors), selection.IsUntouched(RecipeQuestion.MapColors), selection.IsUntouched(RecipeQuestion.Shades)), Is.EqualTo((true, false, true)));
            selection.Ask(RecipeQuestion.MapColors, false);
            Assert.That((selection.Recipe.Asks(RecipeQuestion.Shades), selection.IsUntouched(RecipeQuestion.Shades)), Is.EqualTo((false, false)), "the shades have followed the map colors");
        }

        /// <summary>
        /// A question whose answer belongs to the event is asked, also when the recipe has decided it, and that is a change. The flag of the recipe is there
        /// again when the event has no answer any more. A saved recipe asks the question.
        /// </summary>
        [Test]
        public void QuestionOfTheEventIsAsked()
        {
            selection.Select(Evening);
            GiveAnswerOfTheEvent();
            Assert.That((selection.Recipe.Asks(RecipeQuestion.Courses), selection.IsChanged, Evening.Asks(RecipeQuestion.Courses)), Is.EqualTo((true, true, false)));
            selection.Ask(RecipeQuestion.Courses, false);
            Assert.That(selection.Recipe.Asks(RecipeQuestion.Courses), Is.True, "a recipe cannot decide it");

            questionsOfEvent = Array.Empty<RecipeQuestion>();
            selection.FollowEvent();
            Assert.That((selection.Recipe, selection.IsChanged, selection.HasChanges(Evening)), Is.EqualTo((Evening, false, false)));

            GiveAnswerOfTheEvent();
            selection.Save("Evening");
            Assert.That((Evening.Asks(RecipeQuestion.Courses), Evening.AskedQuestions.Count, selection.IsChanged), Is.EqualTo((true, QuestionsOf(RecipeStep.MapColors, RecipeStep.Page).Length + 1, false)));
            questionsOfEvent = Array.Empty<RecipeQuestion>();
            selection.FollowEvent();
            Assert.That((selection.Recipe.Asks(RecipeQuestion.Courses), selection.IsChanged), Is.EqualTo((true, false)));

            void GiveAnswerOfTheEvent()
            {
                questionsOfEvent = new[] { RecipeQuestion.Courses };
                selection.Choose(RecipeQuestion.Courses, selection.Recipe, isAnswer: true);
            }
        }

        /// <summary>
        /// A recipe whose connection there is not here suggests the nearest one and asks it, and that is no change. The saved recipe keeps its connection, also
        /// when the user answers another question.
        /// </summary>
        [Test]
        public void MissingConnectionIsNoChange()
        {
            Recipe saved = Evening with { Name = "Print", PresentationDevice = PresentationDevice.Printer, Connection = DeviceConnection.Direct, Format = PrintFormat.Raster };
            recipes.Save(saved);
            openEvent.Printing = null;
            try {
                RecipeSelection withoutPrinting = new RecipeSelection(recipes, openEvent.CreateRunner());
                withoutPrinting.Select(saved);
                Assert.That((withoutPrinting.Recipe.Connection, withoutPrinting.Recipe.Format), Is.EqualTo((DeviceConnection.File, PrintFormat.Pdf)));
                Assert.That((withoutPrinting.Recipe.Asks(RecipeQuestion.Connection), withoutPrinting.Recipe.Asks(RecipeQuestion.Folder), withoutPrinting.IsChanged), Is.EqualTo((true, true, false)));

                RouteSettings settings = withoutPrinting.Recipe.RouteSettings;
                settings.TurnsWidePage = true;
                withoutPrinting.Choose(RecipeQuestion.WidePage, withoutPrinting.Recipe with { RouteSettings = settings });
                Assert.That(withoutPrinting.IsChanged, Is.False);
                Recipe kept = recipes.Find(saved.Key);
                Assert.That((kept.Connection, kept.Format, kept.RouteSettings.TurnsWidePage), Is.EqualTo((DeviceConnection.Direct, PrintFormat.Raster, (bool?)true)));
            }
            finally {
                openEvent.Printing = new StandInPrinting(printUsingPdf: true);
            }
        }

        /// <summary>
        /// The recipe has decided that all the courses go into one PDF, and the user answers PNG: the files are then one for each course, which is no change of the
        /// recipe. The decision is there for the next PDF.
        /// </summary>
        [Test]
        public void DecidedNumberOfTheFilesStaysWithAnotherFormat()
        {
            recipes.Save(Evening with { AskedQuestions = QuestionsOf(RecipeStep.Format), RouteSettings = new RouteSettings { FileDivision = CoursePdfSettings.PdfFileCreation.SingleFile } });
            selection.Select(Evening);
            foreach ((PrintFormat format, CoursePdfSettings.PdfFileCreation division) in new[] { (PrintFormat.Png, CoursePdfSettings.PdfFileCreation.FilePerCourse), (PrintFormat.Pdf, CoursePdfSettings.PdfFileCreation.SingleFile) }) {
                Assert.That(Choose(RecipeQuestion.Format, format), Is.EqualTo(new[] { RecipeQuestion.FileDivision }));
                Assert.That((selection.Recipe.GetValue(RecipeQuestion.FileDivision), selection.IsChanged, Evening.Format), Is.EqualTo((division, false, format)));
            }
        }

        // ===== Helpers =====

        private CourseSelection SelectCourse()
        {
            return CourseSelection.Of(openEvent.Controller.GetEventDB(), new[] { openEvent.FindCourse("Course 1") });
        }

        private static RecipeQuestion[] QuestionsOf(params RecipeStep[] steps)
        {
            return steps.SelectMany(RecipeSteps.QuestionsOf).ToArray();
        }

        // Chooses the answer to a question of the selected recipe, and returns the questions that moved.
        private RecipeQuestion[] Choose(RecipeQuestion question, object value)
        {
            return selection.Choose(question, selection.Recipe.WithValue(question, value)).ToArray();
        }

        // Chooses settings of the route as the answer to a question of the selected recipe.
        private void ChooseSettings(RecipeQuestion question, Action<RouteSettings> change)
        {
            RouteSettings settings = selection.Recipe.RouteSettings;
            change(settings);
            selection.Choose(question, selection.Recipe with { RouteSettings = settings });
        }

        // Tells whether the recipe is changed after an action, and as it is saved after the actions that take it back.
        private bool ChangesAndBack(Action change, params Action[] back)
        {
            change();
            bool isChanged = selection.IsChanged;
            foreach (Action action in back)
                action();
            return isChanged && !selection.IsChanged;
        }
    }
}
