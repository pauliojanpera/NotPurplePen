// MainWindowViewModel_PrintAndExport.cs
//
// The command that opens the print and export dialog, which the commands of the File menu share.

using CommunityToolkit.Mvvm.Input;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    public partial class MainWindowViewModel
    {
        // The last choices of the print and export dialog for the open event.
        private PrintAndExportEventChoices? printAndExportEventChoices;

        /// <summary>
        /// Shows the print and export dialog.
        /// </summary>
        /// <param name="start">The content and the destination with which the dialog opens, or null for the last ones of the user.</param>
        [RelayCommand]
        private async Task PrintAndExport(PrintAndExportStart? start)
        {
            if (controller == null) { return; }

            EventDB eventDB = controller.GetEventDB();
            if (printAndExportEventChoices?.BelongTo(eventDB) != true)
                printAndExportEventChoices = new PrintAndExportEventChoices(eventDB);

            await Services.DialogService.ShowDialogAsync(new PrintAndExportDialogViewModel(
                controller, symbolDB, Services.DocumentPrinting, PrintAndExportMemory.ReadFrom(UserSettings.Current),
                PrintAndExportPresets.ReadFrom(UserSettings.Current), printAndExportEventChoices, start) {
                ConfirmMapAsync = () => CheckForNonRenderableObjects(false, true),
                CustomizeAppearanceAsync = CustomizeCourseAppearance,
                DefineColorsAsync = ColorDefinitions,
            });
        }
    }
}
