// RecipeSelectionTests.cs
//
// Tests of the selected recipe: its changes, its answers and its request.

using System;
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
            recipes.Save(PlatePrinting with { Id = null, Name = "Evening", AskedSteps = new[] { RecipeStep.MapColors, RecipeStep.Page } });
            selection = new RecipeSelection(recipes, runner);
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
            Assert.That(selection.Look, Is.EqualTo(MapPresentation.PlatePrinting with { Id = null }));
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
            selection.Choose(RecipeStep.Colorants, selection.Recipe.WithValue(RecipeStep.Colorants, PresentationColorants.Cmyk));
            CourseSelection courses = SelectCourse();
            PrintAndExportRequest request = selection.CreateRequest(courses);

            Assert.That(request.Courses, Is.SameAs(courses));
            Assert.That(request.Presentation, Is.EqualTo(MapPresentation.ProcessTones with { Id = null }));
            Assert.That(request.Route, Is.EqualTo("pdf-file"));
        }

        /// <summary>The changes of a recipe stay while another recipe is selected, and the saved recipe stays as it is.</summary>
        [Test]
        public void ChangesStayWhileAnotherRecipeIsSelected()
        {
            Recipe saved = Evening;
            selection.Select(saved);
            Assert.That(selection.IsChanged, Is.False);
            Choose(RecipeStep.Colorants, PresentationColorants.Cmyk);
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
            Choose(RecipeStep.Rasterizing, PresentationRasterizer.Device);
            Choose(RecipeStep.Colorants, PresentationColorants.Cmyk);
            selection.Ask(RecipeStep.Page, false);
            selection.AskConfirmation(true);
            selection.Revert();

            Assert.That(selection.Recipe, Is.EqualTo(Evening));
            Assert.That(selection.IsChanged || selection.HasChanges(Evening), Is.False);
        }

        /// <summary>Each decided value, each question and the confirmation is a change, and the same value again is none.</summary>
        [Test]
        public void SameValueAgainIsNoChange()
        {
            selection.Select(Evening);
            Assert.That(ChangesAndBack(() => Choose(RecipeStep.Medium, PresentationMedium.Display), () => Choose(RecipeStep.Medium, PresentationMedium.Paper), () => Choose(RecipeStep.Colorants, PresentationColorants.SpotColors)));
            Assert.That(ChangesAndBack(() => ChooseSettings(settings => settings.FileNamePrefix = "p"), () => ChooseSettings(settings => settings.FileNamePrefix = "")), "the default, which the saved recipe lacks");
            Assert.That(ChangesAndBack(() => selection.Choose(RecipeStep.Content, selection.Recipe with { HasAllControls = true }), () => selection.Choose(RecipeStep.Content, selection.Recipe with { HasAllControls = false })));
            Assert.That(ChangesAndBack(() => selection.Ask(RecipeStep.Destination, true), () => selection.Ask(RecipeStep.Destination, false)));
            Assert.That(ChangesAndBack(() => selection.AskConfirmation(true), () => selection.AskConfirmation(false)));

            Choose(RecipeStep.Colorants, PresentationColorants.SpotColors);
            Assert.That(selection.IsChanged, Is.False);
        }

        /// <summary>An answer to an asked step is no change. The recipe keeps it for the next run.</summary>
        [Test]
        public void AnswerIsNoChange()
        {
            selection.Select(Evening);
            selection.Choose(RecipeStep.MapColors, selection.Recipe with { Look = selection.Recipe.Look with { ShadeTableId = "iof-2024" } });
            RouteSettings settings = selection.Recipe.RouteSettings;
            settings.TurnsWidePage = true;
            selection.Choose(RecipeStep.Page, selection.Recipe with { RouteSettings = settings });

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
            Choose(RecipeStep.Colorants, PresentationColorants.Cmyk);
            Assert.That(Choose(RecipeStep.Rasterizing, PresentationRasterizer.NotPurplePen), Is.EqualTo(new[] { RecipeStep.Destination, RecipeStep.Route }));
            Assert.That(PlatePrinting, Is.EqualTo(saved));
            selection.Revert();
            Assert.That(selection.Recipe, Is.EqualTo(saved));
        }

        /// <summary>A new recipe asks all its steps. A choice of the user decides its step, and the recipe stays while another one is selected.</summary>
        [Test]
        public void ChoiceDecidesAStepOfANewRecipe()
        {
            Assert.That(selection.NewRecipe, Is.Null);
            Recipe processTones = recipes.Find("application:process-tones");
            selection.SelectNew(processTones, new PrintAndExportMemory());
            Assert.That(selection.Recipe.AskedSteps, Is.EqualTo(RecipeSteps.All));
            Assert.That((selection.Recipe.Id, selection.Recipe.Name, selection.SavedRecipe), Is.EqualTo(((string?)null, (string?)null, (Recipe?)null)));
            Assert.That(selection.IsChanged, Is.True);

            Choose(RecipeStep.MapColors, PresentationMapColors.NumbersOfMap);
            Assert.That(selection.Recipe.Asks(RecipeStep.MapColors), Is.False, "the choice of the suggested value");
            Assert.That(Choose(RecipeStep.Rasterizing, PresentationRasterizer.NotPurplePen), Is.EqualTo(new[] { RecipeStep.Destination, RecipeStep.Route }));
            Assert.That(selection.Recipe.AskedSteps, Is.EqualTo(RecipeSteps.All.Except(new[] { RecipeStep.MapColors, RecipeStep.Rasterizing })));

            Recipe unsaved = selection.Recipe;
            selection.Select(null);
            Assert.That(selection.NewRecipe, Is.EqualTo(unsaved));
            selection.Select(selection.NewRecipe);
            Assert.That(selection.Recipe, Is.EqualTo(unsaved));

            selection.SelectNew(processTones, new PrintAndExportMemory());
            Assert.That(selection.NewRecipe, Is.Not.EqualTo(unsaved), "another new recipe takes its place");
        }

        /// <summary>A recipe whose destination there is not here asks it, and that is no change. The saved recipe keeps its destination, also when the user answers.</summary>
        [Test]
        public void MissingDestinationIsNoChange()
        {
            Recipe saved = Evening with { Name = "Queue", Destination = "queue:maps", Route = "queue-pdf" };
            recipes.Save(saved);
            selection.Select(saved);
            Assert.That(selection.Recipe.Destination, Is.EqualTo("printer"));
            Assert.That(selection.Recipe.Asks(RecipeStep.Destination), Is.True);
            Assert.That(selection.IsChanged, Is.False);

            Choose(RecipeStep.Destination, "file:pdf");
            Assert.That(selection.Recipe.Destination, Is.EqualTo("file:pdf"));
            Assert.That(selection.IsChanged, Is.False);
            Assert.That(recipes.Find(saved.Key).Destination, Is.EqualTo("queue:maps"));
        }

        // ===== Helpers =====

        private CourseSelection SelectCourse()
        {
            return CourseSelection.Of(openEvent.Controller.GetEventDB(), new[] { openEvent.FindCourse("Course 1") });
        }

        // Chooses a value of a step of the selected recipe, and returns the steps that moved.
        private RecipeStep[] Choose(RecipeStep step, object value)
        {
            return selection.Choose(step, selection.Recipe.WithValue(step, value)).ToArray();
        }

        private void ChooseSettings(Action<RouteSettings> change)
        {
            RouteSettings settings = selection.Recipe.RouteSettings;
            change(settings);
            selection.Choose(RecipeStep.JobAndFiles, selection.Recipe with { RouteSettings = settings });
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
