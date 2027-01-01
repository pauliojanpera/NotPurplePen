// RecipePanelTestBase.cs
//
// What the tests of the recipe panel share: the open event, and the ways in which the user selects a recipe and makes choices.

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Opens an event for each test, on a platform that prints. The answers of the test close the message boxes.
    /// </summary>
    public abstract class RecipePanelTestBase
    {
        // The name of the recipe of the user that SelectRecipe saves.
        private protected const string Name = "Evening";

        private protected OpenEvent openEvent = null!;
        private protected Queue<MessageBoxButton> answers = null!;

        /// <summary>Opens the event.</summary>
        [SetUp]
        public async Task OpenTheEvent()
        {
            openEvent = await OpenEvent.OpenAsync(new StandInPrinting(printUsingPdf: true));
            answers = new Queue<MessageBoxButton>();
            openEvent.Answer = dialog => {
                ((MessageBoxDialogViewModel)dialog).ChosenButton = answers.Dequeue();
                return Task.FromResult(true);
            };
        }

        /// <summary>Closes the event.</summary>
        [TearDown]
        public void CloseTheEvent()
        {
            openEvent.Dispose();
        }

        private protected MainWindowViewModel Window => openEvent.ViewModel;

        private protected RecipePanelViewModel Panel => Window.RecipePanel;

        // What the map view shows.
        private protected MapDisplay Shown => Window.MapDisplay!;

        // Has the selected recipe changes that are not saved? The button that saves by the name of the recipe tells it.
        private protected bool IsChanged => Window.SelectedName.Arguments.Count > 1;

        // A recipe of the user settings, by its key.
        private protected static Recipe Saved(string key)
        {
            return OpenEvent.Recipes.Find(key);
        }

        private protected RecipeStepViewModel Step(RecipeStep step)
        {
            return Panel.Steps.Single(candidate => candidate.Step == step);
        }

        // A question of the panel, with its flag.
        private protected RecipeQuestionViewModel Question(RecipeQuestion question)
        {
            return Panel.Steps.SelectMany(step => step.Questions).Single(candidate => candidate.Question == question);
        }

        // The questions that the user sees in the steps that the panel has now, when the user opens each of them.
        private protected IEnumerable<RecipeQuestion> ShownQuestions => Panel.ShownSteps.OfType<RecipeStepViewModel>().SelectMany(step => step.Questions).Where(question => question.IsShown).Select(question => question.Question);

        // Presses the flags of the main questions of a step, which the other questions of the step follow, unless they are so already.
        // isAsked: whether the application then asks the step.
        private protected void Ask(RecipeStep step, bool isAsked)
        {
            foreach (RecipeQuestionViewModel question in Step(step).Questions.Where(question => question.IsMain))
                question.IsAsked = isAsked;
        }

        // Selects a preset recipe, which hides the panel.
        private protected void Select(string id)
        {
            Window.SelectPresetRecipeCommand.Execute(id);
            Assert.That(Panel.IsShown, Is.False);
        }

        // Selects a preset recipe and shows its steps.
        private protected void Edit(string id)
        {
            Select(id);
            Panel.EditCommand.Execute(null);
            Assert.That((Panel.IsShown, Panel.SelectedStep), Is.EqualTo((true, (RecipePanelStepViewModel)Panel.ContentStep)));
        }

        // Saves a preset recipe as a recipe of the user, whose steps the panel then shows.
        private protected void SaveAs(string name, string id)
        {
            Edit(id);
            Panel.Name = name;
            Panel.SaveCommand.Execute(null);
            Assert.That(Saved("user:" + name), Is.Not.Null);
        }

        // Saves a recipe of the user and selects it. The panel is hidden. The look is that of the process tones, that of the screened laser printing for a
        // separated TIFF, or that of a display for RouteGadget.
        // content: the content.
        // format: the format, which tells the connection.
        // askedQuestions: the questions that it asks.
        // asksConfirmation: whether it asks for a confirmation.
        private protected void SelectRecipe(PrintContent content, PrintFormat format, IEnumerable<RecipeQuestion> askedQuestions, bool asksConfirmation = false)
        {
            Window.SelectRecipeCommand.Execute(null);
            Window.SelectRecipeCommand.Execute(new Recipe {
                Name = "Values", Look = (format == PrintFormat.SeparatedTiff) ? MapPresentation.ScreenedLaserPrinting : (format == PrintFormat.RouteGadget) ? MapPresentation.Display : MapPresentation.ProcessTones,
                Content = content, Connection = RecipePanelOptions.ConnectionOf(format), Format = format, AskedQuestions = askedQuestions.ToArray(), AsksConfirmation = asksConfirmation,
            }.WithDevice());
            Panel.EditCommand.Execute(null);
            Panel.Name = Name;
            Panel.SaveCommand.Execute(null);
            Panel.HideCommand.Execute(null);
            Assert.That((Panel.Recipe.Name, IsChanged, Panel.IsShown), Is.EqualTo((Name, false, false)));
        }

        // Selects a value in a step of the look.
        private protected static void Choose(RecipeOptionsStepViewModel step, object value)
        {
            step.Options.Single(candidate => candidate.Name.Key == "Recipe_" + value).Select();
        }
    }
}
