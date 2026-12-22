// FailedOutputsDialog.axaml.cs
//
// Code-behind of the dialog that tells which outputs of a preset did not succeed.

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace AvPurplePen.Views
{
    /// <summary>
    /// The dialog that tells which outputs of a preset did not succeed, and why. The caller must set DataContext to a
    /// <see cref="PurplePen.ViewModels.FailedOutputsDialogViewModel"/> before showing.
    /// </summary>
    public partial class FailedOutputsDialog : Window
    {
        /// <summary>
        /// Initializes the dialog and its components.
        /// </summary>
        public FailedOutputsDialog()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Closes the dialog.
        /// </summary>
        private void OkButton_Click(object? sender, RoutedEventArgs e)
        {
            Close(true);
        }
    }
}
