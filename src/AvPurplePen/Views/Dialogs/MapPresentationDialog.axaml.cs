// MapPresentationDialog.axaml.cs
//
// Code-behind for the dialog Presentation. All state is data-bound to MapPresentationDialogViewModel; this file places the
// window and closes it, when the user has decided on the changes.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using PurplePen.ViewModels;
using System;

namespace AvPurplePen.Views
{
    /// <summary>
    /// The dialog Presentation. The caller sets the DataContext to a <see cref="MapPresentationDialogViewModel"/> and shows the
    /// dialog via <c>IDialogService.ShowOwnedDialog(vm, disableOwner: false)</c>, so that the map stays usable.
    /// </summary>
    public partial class MapPresentationDialog : Window
    {
        private bool isDecided;     // Whether the user has decided on the changes, so that the window can close.

        public MapPresentationDialog()
        {
            InitializeComponent();
            Opened += MapPresentationDialog_Opened;
            Closing += MapPresentationDialog_Closing;
        }

        /// <summary>Places the dialog near the owner.</summary>
        private void MapPresentationDialog_Opened(object? sender, EventArgs e)
        {
            if (Owner is Window owner)
                Position = new PixelPoint(owner.Position.X + 10, owner.Position.Y + 100);
        }

        private void CloseButton_Click(object? sender, RoutedEventArgs e)
        {
            Close();
        }

        /// <summary>
        /// Asks about the changes that are not saved before the user closes the window, which stays open while it is blocked. The main
        /// window closes it without a question.
        /// </summary>
        private async void MapPresentationDialog_Closing(object? sender, WindowClosingEventArgs e)
        {
            if (isDecided || e.CloseReason != WindowCloseReason.WindowClosing || DataContext is not MapPresentationDialogViewModel viewModel || (!viewModel.IsChanged && !viewModel.IsBlocked))
                return;

            e.Cancel = true;
            if (viewModel.IsBlocked)
                return;
            isDecided = await viewModel.DecideOnChangesAsync();
            if (isDecided)
                Close();
        }
    }
}
