// MainWindowViewModel_PrintAndExport.cs
//
// The command that the items of the File menu that print and export share.

using CommunityToolkit.Mvvm.Input;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    public partial class MainWindowViewModel
    {
        // The questions that the recipe of a command of the menu asks: those whose answers do not show in the map view, except for the content, the
        // device, the connection and the format, which the command and the map view tell.
        private static readonly RecipeQuestion[] askedQuestionsOfCommands = new[] { RecipeStep.Content, RecipeStep.Destination, RecipeStep.Format, RecipeStep.Page }.SelectMany(RecipeSteps.QuestionsOf)
            .Except(new[] { RecipeQuestion.Content, RecipeQuestion.PresentationDevice, RecipeQuestion.TargetDevice, RecipeQuestion.Connection, RecipeQuestion.Format }).ToArray();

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
        /// Asks the choices of a print or an export in the recipe panel, and runs it once. The courses and the map go out in the look that the map view shows.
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
        // device is that of the recipe whose look the map view shows, unless the route takes the look only for others. It is then the first of them. The
        // courses go out without the map when the map view does not show it. The files for RouteGadget do not have the look, and go with that of a display.
        // start: the content and the format.
        private Recipe CreateRecipe(PrintAndExportStart start)
        {
            MapPresentation FindLook(PrintRoute route) => (route.TakesPresentation && !route.DrawsPresentation) ? MapPresentation.Display : RecipeSelection.Look;
            PresentationDevice[] FindDevices(PrintRoute route) => Enum.GetValues<PresentationDevice>().Where(device => route.Takes(device, FindLook(route))).ToArray();

            PrintRoute[] routes = printAndExportRunner.FindRoutes(start.Content).ToArray(), ofStart = start.SelectRoutes(routes).DefaultIfEmpty(routes[0]).ToArray();
            PrintRoute[] possible = ofStart.Where(candidate => FindDevices(candidate).Length > 0).DefaultIfEmpty(ofStart[0]).ToArray();
            PrintRoute route = PrintAndExportMemory.ReadFrom(UserSettings.Current).FindLastUsed(possible) ?? possible[0];
            PresentationDevice? shownDevice = RecipeSelection.ShownRecipe?.PresentationDevice;
            return new Recipe {
                Content = (route.DrawsPresentation && !RecipeSelection.Look.HasMap) ? PrintContent.Courses : start.Content, HasAllControls = route.CourseChoices.HasFlag(CourseChoices.AllControlsAtFirst), Look = FindLook(route),
                PresentationDevice = FindDevices(route).OrderByDescending(device => device == shownDevice).FirstOrDefault(shownDevice ?? PresentationDevice.Printer),
                Connection = route.Connection, Format = route.Format, RouteSettings = new RouteSettings { TargetDevice = RecipeSelection.ShownRecipe?.RouteSettings.TargetDevice ?? DeviceProfiles.DefaultId },
                AskedQuestions = (ofStart.Length > 1) ? askedQuestionsOfCommands.Append(RecipeQuestion.Format).ToArray() : askedQuestionsOfCommands,
            };
        }
    }
}
