// MainWindowViewModel_PrintAndExport.cs
//
// The command that opens the print and export dialog, which the commands of the File menu share.

using CommunityToolkit.Mvvm.Input;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    public partial class MainWindowViewModel
    {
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
        /// Shows the print and export dialog. The courses go out in the look that the map view shows.
        /// </summary>
        /// <param name="start">The content and the destination with which the dialog opens, or null for the last ones of the user.</param>
        [RelayCommand]
        private async Task PrintAndExport(PrintAndExportStart? start)
        {
            if (controller == null) { return; }

            await Services.DialogService.ShowDialogAsync(new PrintAndExportDialogViewModel(
                controller, symbolDB, Services.DocumentPrinting, MapPresentations.ReadFrom(UserSettings.Current), PrintAndExportMemory.ReadFrom(UserSettings.Current),
                PrintAndExportPresets.ReadFrom(UserSettings.Current), FindEventChoices(), start, SelectedName) {
                ConfirmMapAsync = () => CheckForNonRenderableObjects(false, true),
                IdentifyMapColorsAsync = IdentifyMapColors,
            });
        }
    }
}
