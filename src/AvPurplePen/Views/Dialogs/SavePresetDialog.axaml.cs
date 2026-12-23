// SavePresetDialog.axaml.cs
//
// Code-behind of the dialog that saves the choices of the print and export dialog as a preset.

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace AvPurplePen.Views
{
    /// <summary>
    /// The dialog that asks how to save the choices of the print and export dialog. The caller must set DataContext to a
    /// <see cref="PurplePen.ViewModels.SavePresetDialogViewModel"/> before showing.
    /// </summary>
    public partial class SavePresetDialog : Window
    {
        /// <summary>
        /// Initializes the dialog and its components.
        /// </summary>
        public SavePresetDialog()
        {
            InitializeComponent();
            Opened += (sender, e) => nameTextBox.Focus();
        }

        /// <summary>
        /// Accepts the choice and closes the dialog with a true result.
        /// </summary>
        private void OkButton_Click(object? sender, RoutedEventArgs e)
        {
            Close(true);
        }

        /// <summary>
        /// Cancels and closes the dialog with a false result.
        /// </summary>
        private void CancelButton_Click(object? sender, RoutedEventArgs e)
        {
            Close(false);
        }
    }
}
