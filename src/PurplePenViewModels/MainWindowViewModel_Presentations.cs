// MainWindowViewModel_Presentations.cs
//
// The presentations that the map view shows: the submenu Presentation of the View menu, and the dialog that changes them.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PurplePen.MapModel;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    public partial class MainWindowViewModel
    {
        private readonly MapPresentations presentations = MapPresentations.ReadFrom(UserSettings.Current);

        // The dialog Presentation while it is open, or null.
        private MapPresentationDialogViewModel? presentationDialog;

        /// <summary>The presentations in the submenu Presentation of the View menu, which the view makes from this list.</summary>
        public ObservableCollection<PresentationItem> PresentationItems { get; } = new();

        /// <summary>Whether the map view shows the bits of a target device, to which the intensity and the quality of the map do not apply.</summary>
        [ObservableProperty]
        private bool isMapScreened;

        /// <summary>Whether the user can add control descriptions to a course: the map view shows them.</summary>
        [ObservableProperty, NotifyCanExecuteChangedFor(nameof(AddDescriptionsCommand))]
        private bool canAddDescriptions = true;

        /// <summary>
        /// Tells how many palette colors of the map are not identified, when the presentation uses the answers of the user, or null when
        /// there is nothing to tell. The map view shows these colors with their own numbers and with the depth reduction methods of their uses.
        /// </summary>
        [ObservableProperty]
        private TextReference? unidentifiedMapColors;

        // Update what the main window and the dialog Presentation tell of the identification of the palette colors of the map. The main
        // window calls it after a change of the event, and when the map view shows another presentation.
        private void UpdateMapColors()
        {
            bool usesAnswers = controller?.Presentation.UsesMapColorAnswers == true;
            if (controller == null || (!usesAnswers && presentationDialog == null)) {
                UnidentifiedMapColors = null;
                return;
            }

            IReadOnlyList<KeyValuePair<PaletteColorKey, MapColorAnswer?>> mapColors = controller.GetAnswersOfMapColors();
            int unidentified = mapColors.Count(color => color.Value == null);
            UnidentifiedMapColors = (usesAnswers && unidentified > 0) ? new TextReference("MainFrame_unidentifiedMapColors", unidentified) : null;
            if (presentationDialog != null)
                presentationDialog.MapColors = mapColors;
        }

        // Make the items of the submenu those of the presentations, with the selected one checked. The list changes only when the
        // presentations or their names change.
        private void UpdatePresentationItems()
        {
            IReadOnlyList<MapPresentation> all = presentations.All;
            if (!PresentationItems.Select(item => item.Presentation).SequenceEqual(all)) {
                PresentationItems.Clear();
                foreach (MapPresentation presentation in all)
                    PresentationItems.Add(new PresentationItem(presentation, SelectPresentationCommand));
            }

            string selectedKey = presentations.Selected.Key;
            foreach (PresentationItem item in PresentationItems)
                item.IsSelected = item.Presentation.Key == selectedKey;

            IsMapScreened = MapDisplay?.Drawing.ScreenedView != null;
            CanAddDescriptions = controller?.Presentation.HasControlDescriptions ?? true;
        }

        // Show a presentation in the map view. The view of one whose dots NotPurplePen makes is that of the target device of the user settings.
        private void ShowPresentation(MapPresentation presentation)
        {
            controller?.ShowPresentation(presentation, DeviceProfiles.ReadTargetDevice());
            UpdateMapColors();
        }

        /// <summary>
        /// Selects a presentation for the map view, and remembers the selection. The dialog Presentation, when it is open, goes on with
        /// it.
        /// </summary>
        /// <param name="presentation">The presentation.</param>
        [RelayCommand]
        private async Task SelectPresentation(MapPresentation presentation)
        {
            if (presentationDialog != null && !await presentationDialog.DecideOnChangesAsync())
                return;

            presentations.Selected = presentation;
            presentations.WriteTo(UserSettings.Current);
            UserSettings.Current.Save();
            if (presentationDialog != null)
                presentationDialog.OpenSelected();
            else
                ShowPresentation(presentation);
        }

        /// <summary>
        /// Shows the dialog Presentation with the selected presentation. The dialog does not block the main window.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanEditPresentation))]
        private async Task EditPresentation()
        {
            await ShowPresentationDialogAsync(new MapPresentationDialogViewModel(presentations, ShowPresentation));
        }

        private bool CanEditPresentation => presentationDialog == null;

        /// <summary>
        /// Shows the dialog Presentation with a new presentation, a copy of the selected one. An open dialog goes on with it.
        /// </summary>
        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task NewPresentation()
        {
            if (presentationDialog != null) {
                if (await presentationDialog.DecideOnChangesAsync())
                    presentationDialog.OpenCopy();
                return;
            }

            MapPresentationDialogViewModel dialogViewModel = new MapPresentationDialogViewModel(presentations, ShowPresentation);
            dialogViewModel.OpenCopy();
            await ShowPresentationDialogAsync(dialogViewModel);
        }

        // Show the dialog Presentation until the user closes it.
        private async Task ShowPresentationDialogAsync(MapPresentationDialogViewModel dialogViewModel)
        {
            presentationDialog = dialogViewModel;
            dialogViewModel.IdentifyMapColorsCommand = IdentifyMapColorsCommand;
            UpdateMapColors();
            EditPresentationCommand.NotifyCanExecuteChanged();
            INonModalDialog<MapPresentationDialogViewModel> dialog = Services.DialogService.ShowOwnedDialog(dialogViewModel, disableOwner: false);
            dialogViewModel.RequestClose = dialog.Close;

            await dialog.ClosedTask;
            presentationDialog = null;
            EditPresentationCommand.NotifyCanExecuteChanged();
        }
    }
}
