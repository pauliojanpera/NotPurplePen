// MainWindowViewModel_PrintAndExport.cs
//
// The command that the items of the File menu that print and export share.

using CommunityToolkit.Mvvm.Input;
using System.Linq;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    public partial class MainWindowViewModel
    {
        // The questions that the recipe of a command of the menu asks: those whose answers do not show in the map view, except for the content, the
        // destination and the format, which the command tells.
        private static readonly RecipeQuestion[] askedQuestionsOfCommands = new[] { RecipeStep.Content, RecipeStep.Page, RecipeStep.Destination, RecipeStep.Format, RecipeStep.JobAndFiles }
            .SelectMany(RecipeSteps.QuestionsOf).Except(new[] { RecipeQuestion.Content, RecipeQuestion.Destination, RecipeQuestion.TargetDevice, RecipeQuestion.Format }).ToArray();

        // The last choices of the prints and the exports for the open event.
        private PrintAndExportEventChoices? printAndExportEventChoices;

        // Find the last choices for the open event, or null when there is no event.
        private PrintAndExportEventChoices? FindEventChoices()
        {
            if (controller?.GetEventDB() is EventDB eventDB && printAndExportEventChoices?.BelongTo(eventDB) != true)
                printAndExportEventChoices = new PrintAndExportEventChoices(eventDB);
            return printAndExportEventChoices;
        }

        /// <summary>
        /// Asks the choices of a print or an export in the recipe panel, and runs it once. The course maps go out in the look that the map view shows.
        /// </summary>
        /// <param name="start">The content and the format, or null to run the selected recipe. In the default view, that begins a new recipe.</param>
        [RelayCommand]
        private async Task PrintAndExport(PrintAndExportStart? start)
        {
            if (controller == null || RecipePanel.IsRunning)
                return;

            if (start != null)
                RecipePanel.AskForOneRun(CreateRecipe(start));
            else if (HasRecipe)
                await RunRecipe();
            else
                NewRecipe();
        }

        // Make the recipe of a command, on the route that the user used last among those of the command that can have the look of the map view. Its
        // device is that of the recipe whose look the map view shows.
        // start: the content and the format.
        private Recipe CreateRecipe(PrintAndExportStart start)
        {
            PrintRoute[] routes = printAndExportRunner.FindRoutes(start.Content).ToArray(), ofStart = start.SelectRoutes(routes).DefaultIfEmpty(routes[0]).ToArray();
            PrintRoute[] possible = ofStart.Where(candidate => candidate.Template.CanDraw(RecipeSelection.Look)).DefaultIfEmpty(ofStart[0]).ToArray();
            PrintRoute route = PrintAndExportMemory.ReadFrom(UserSettings.Current).FindLastUsed(possible) ?? possible[0];
            return new Recipe {
                Content = start.Content, HasAllControls = route.Template.CourseChoices.HasFlag(CourseChoices.AllControlsAtFirst), Look = RecipeSelection.Look,
                Destination = route.Destination.Id, Format = route.Format, RouteSettings = new RouteSettings { TargetDevice = RecipeSelection.ShownRecipe?.RouteSettings.TargetDevice ?? DeviceProfiles.DefaultId },
                AskedQuestions = (ofStart.Length > 1) ? askedQuestionsOfCommands.Append(RecipeQuestion.Format).ToArray() : askedQuestionsOfCommands,
            };
        }
    }
}
