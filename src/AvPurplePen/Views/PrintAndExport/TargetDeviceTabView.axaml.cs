// TargetDeviceTabView.axaml.cs
//
// The view of the choice of the target device in the step Destination of the recipe panel.

using Avalonia.Controls;

namespace AvPurplePen.Views
{
    /// <summary>
    /// The view of the choice of the target device. Binds to TargetDeviceTabViewModel.
    /// </summary>
    public partial class TargetDeviceTabView : UserControl
    {
        /// <summary>
        /// Initializes the view and its components.
        /// </summary>
        public TargetDeviceTabView()
        {
            InitializeComponent();
        }
    }
}
