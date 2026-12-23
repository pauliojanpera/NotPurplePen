// MainWindowViewModel_EndProducts.cs
//
// The end products that the map view shows: the submenu End Product of the View menu, and the dialog that changes them.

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

        // The dialog End Product while it is open, or null.
        private MapPresentationDialogViewModel? endProductDialog;

        /// <summary>The end products in the submenu End Product of the View menu, which the view makes from this list.</summary>
        public ObservableCollection<EndProductItem> EndProducts { get; } = new();

        /// <summary>Whether the map view shows the bits of a target device, to which the intensity and the quality of the map do not apply.</summary>
        [ObservableProperty]
        private bool isMapScreened;

        /// <summary>Whether the user can add control descriptions to a course: the map view shows them.</summary>
        [ObservableProperty, NotifyCanExecuteChangedFor(nameof(AddDescriptionsCommand))]
        private bool canAddDescriptions = true;

        /// <summary>
        /// Tells how many palette colors of the map are not identified, when the end product uses the answers of the user, or null when
        /// there is nothing to tell. The map view shows these colors with their own numbers and with the depth reduction methods of their uses.
        /// </summary>
        [ObservableProperty]
        private TextReference? unidentifiedMapColors;

        // Update what the main window and the dialog End Product tell of the identification of the palette colors of the map. The main
        // window calls it after a change of the event, and when the map view shows another end product.
        private void UpdateMapColors()
        {
            bool usesAnswers = controller?.Presentation.UsesMapColorAnswers == true;
            if (controller == null || (!usesAnswers && endProductDialog == null)) {
                UnidentifiedMapColors = null;
                return;
            }

            IReadOnlyList<KeyValuePair<PaletteColorKey, MapColorAnswer?>> mapColors = controller.GetAnswersOfMapColors();
            int unidentified = mapColors.Count(color => color.Value == null);
            UnidentifiedMapColors = (usesAnswers && unidentified > 0) ? new TextReference("MainFrame_unidentifiedMapColors", unidentified) : null;
            if (endProductDialog != null)
                endProductDialog.MapColors = mapColors;
        }

        // Make the items of the submenu those of the end products, with the selected one checked. The list changes only when the end
        // products or their names change.
        private void UpdateEndProducts()
        {
            IReadOnlyList<MapPresentation> all = presentations.All;
            if (!EndProducts.Select(item => item.Presentation).SequenceEqual(all)) {
                EndProducts.Clear();
                foreach (MapPresentation presentation in all)
                    EndProducts.Add(new EndProductItem(presentation, SelectEndProductCommand));
            }

            string selectedKey = presentations.Selected.Key;
            foreach (EndProductItem item in EndProducts)
                item.IsSelected = item.Presentation.Key == selectedKey;

            IsMapScreened = MapDisplay?.Drawing.ScreenedView != null;
            CanAddDescriptions = controller?.Presentation.HasControlDescriptions ?? true;
        }

        // Show an end product in the map view. The view of one whose dots NotPurplePen makes is that of the target device of the user settings.
        private void ShowPresentation(MapPresentation presentation)
        {
            controller?.ShowPresentation(presentation, DeviceProfiles.ReadTargetDevice());
            UpdateMapColors();
        }

        /// <summary>
        /// Selects an end product for the map view, and remembers the selection. The dialog End Product, when it is open, goes on with
        /// it.
        /// </summary>
        /// <param name="presentation">The end product.</param>
        [RelayCommand]
        private async Task SelectEndProduct(MapPresentation presentation)
        {
            if (endProductDialog != null && !await endProductDialog.DecideOnChangesAsync())
                return;

            presentations.Selected = presentation;
            presentations.WriteTo(UserSettings.Current);
            UserSettings.Current.Save();
            if (endProductDialog != null)
                endProductDialog.OpenSelected();
            else
                ShowPresentation(presentation);
        }

        /// <summary>
        /// Shows the dialog End Product with the selected end product. The dialog does not block the main window.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanEditEndProduct))]
        private async Task EditEndProduct()
        {
            await ShowEndProductDialogAsync(new MapPresentationDialogViewModel(presentations, ShowPresentation));
        }

        private bool CanEditEndProduct => endProductDialog == null;

        /// <summary>
        /// Shows the dialog End Product with a new end product, a copy of the selected one. An open dialog goes on with it.
        /// </summary>
        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task NewEndProduct()
        {
            if (endProductDialog != null) {
                if (await endProductDialog.DecideOnChangesAsync())
                    endProductDialog.OpenCopy();
                return;
            }

            MapPresentationDialogViewModel dialogViewModel = new MapPresentationDialogViewModel(presentations, ShowPresentation);
            dialogViewModel.OpenCopy();
            await ShowEndProductDialogAsync(dialogViewModel);
        }

        // Show the dialog End Product until the user closes it.
        private async Task ShowEndProductDialogAsync(MapPresentationDialogViewModel dialogViewModel)
        {
            endProductDialog = dialogViewModel;
            dialogViewModel.IdentifyMapColorsCommand = IdentifyMapColorsCommand;
            UpdateMapColors();
            EditEndProductCommand.NotifyCanExecuteChanged();
            INonModalDialog<MapPresentationDialogViewModel> dialog = Services.DialogService.ShowOwnedDialog(dialogViewModel, disableOwner: false);
            dialogViewModel.RequestClose = dialog.Close;

            await dialog.ClosedTask;
            endProductDialog = null;
            EditEndProductCommand.NotifyCanExecuteChanged();
        }
    }
}
