// SettingsDialog.axaml.cs
//
// Code-behind of the settings window. OK and Cancel close the window with a result that tells whether the user
// confirmed.

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace AvPurplePen.Views
{
    /// <summary>
    /// The settings window. Returns true from ShowDialog if the user clicked OK, and false otherwise.
    /// </summary>
    public partial class SettingsDialog : Window
    {
        /// <summary>
        /// Initializes the window and its components.
        /// </summary>
        public SettingsDialog()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Closes the window and returns true.
        /// </summary>
        private void OkButton_Click(object? sender, RoutedEventArgs e)
        {
            Close(true);
        }

        /// <summary>
        /// Closes the window and returns false.
        /// </summary>
        private void CancelButton_Click(object? sender, RoutedEventArgs e)
        {
            Close(false);
        }
    }
}
