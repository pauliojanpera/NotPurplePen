// PrintJobTabView.axaml.cs
//
// The view of the print job in the step Job and Files of the recipe panel.

using Avalonia.Controls;

namespace AvPurplePen.Views
{
    /// <summary>
    /// The view of the print job in the step Job and Files of the recipe panel. Binds to PrintJobTabViewModel.
    /// </summary>
    public partial class PrintJobTabView : UserControl
    {
        /// <summary>
        /// Initializes the view and its components.
        /// </summary>
        public PrintJobTabView()
        {
            InitializeComponent();
        }
    }
}
