// PrintAndExportOptionView.axaml.cs
//
// The view of one of the values that a step of the recipe panel shows.

using Avalonia.Controls;

namespace AvPurplePen.Views
{
    /// <summary>
    /// The view of an option of the recipe panel. Binds to PrintAndExportOption.
    /// </summary>
    public partial class PrintAndExportOptionView : UserControl
    {
        /// <summary>
        /// Initializes the view and its components.
        /// </summary>
        public PrintAndExportOptionView()
        {
            InitializeComponent();
        }
    }
}
