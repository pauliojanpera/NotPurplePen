// TargetDeviceSettingsView.axaml.cs
//
// The view of the section Target Device of the settings window. The settings window finds it by the name of its view
// model, TargetDeviceSettingsViewModel (ViewLocator).

using Avalonia.Controls;
using Avalonia.Interactivity;
using PurplePen.ViewModels;

namespace AvPurplePen.Views
{
    /// <summary>
    /// The view of the section Target Device of the settings window. Binds to TargetDeviceSettingsViewModel.
    /// </summary>
    public partial class TargetDeviceSettingsView : UserControl
    {
        /// <summary>
        /// Initializes the view and its components.
        /// </summary>
        public TargetDeviceSettingsView()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Adds a device and selects its name, which the user types over.
        /// </summary>
        private void AddButton_Click(object? sender, RoutedEventArgs e)
        {
            if (DataContext is TargetDeviceSettingsViewModel viewModel) {
                viewModel.AddDeviceCommand.Execute(null);
                nameTextBox.Focus();
                nameTextBox.SelectAll();
            }
        }
    }
}
