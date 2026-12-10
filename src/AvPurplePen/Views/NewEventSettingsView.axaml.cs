// NewEventSettingsView.axaml.cs
//
// The view of the section New Events of the settings window. The settings window finds it by the name of its view
// model, NewEventSettingsViewModel (ViewLocator).

using Avalonia.Controls;

namespace AvPurplePen.Views
{
    /// <summary>
    /// The view of the section New Events of the settings window. Binds to NewEventSettingsViewModel.
    /// </summary>
    public partial class NewEventSettingsView : UserControl
    {
        /// <summary>
        /// Initializes the view and its components.
        /// </summary>
        public NewEventSettingsView()
        {
            InitializeComponent();
        }
    }
}
