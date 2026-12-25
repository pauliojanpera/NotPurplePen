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

        private protected IEnumerable<PrintAndExportOption> Destinations => Panel.DestinationTab.Printers.Concat(Panel.DestinationTab.PageFiles).Concat(Panel.DestinationTab.DataFiles);

        // A recipe of the user settings, by its key.
        private protected static Recipe Saved(string key)
        {
            return OpenEvent.Recipes.Find(key);
        }

        private protected RecipeStepViewModel Step(RecipeStep step)
        {
            return Panel.Steps.Single(candidate => candidate.Step == step);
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

        // Selects a value in a step of the look.
        private protected static void Choose(RecipeOptionsStepViewModel step, object value)
        {
            PrintAndExportOption option = step.Options.Single(candidate => candidate.Name.Key == "Recipe_" + value);
            Assert.That(option.Obstacle, Is.Null, value.ToString());
            option.IsSelected = true;
            Assert.That(option.IsSelected, Is.True, value.ToString());
        }

        private protected PrintAndExportOption Content(PrintContent content)
        {
            return Panel.ContentStep.Contents.Single(option => option.Name.Key == "PrintAndExport_content_" + content);
        }

        // The option of a destination, by the identifier of the destination.
        private protected PrintAndExportOption Destination(string id)
        {
            PrintDestination destination = openEvent.CreateRunner().FindRoutes(PrintContent.Courses).Select(route => route.Destination).First(candidate => candidate.Id == id);
            string name = (destination.Kind == PrintDestinationKind.Printer) ? "Printer" : destination.Format.ToString()!;
            return Destinations.Single(option => option.Name.Key == "PrintAndExport_destination_" + name);
        }
    }
}
