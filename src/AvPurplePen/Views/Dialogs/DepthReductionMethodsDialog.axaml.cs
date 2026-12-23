// DepthReductionMethodsDialog.axaml.cs
//
// Code-behind for the dialog of the depth reduction methods. All state is data-bound to
// DepthReductionMethodsDialogViewModel; this file only handles the OK and Cancel buttons.

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace AvPurplePen.Views
{
    /// <summary>
    /// The dialog of the depth reduction methods of the points, the lines and the areas and of the process colorants. The
    /// caller sets DataContext to a <see cref="PurplePen.ViewModels.DepthReductionMethodsDialogViewModel"/> before showing,
    /// and reads its methods after the dialog returns true.
    /// </summary>
    public partial class DepthReductionMethodsDialog : Window
    {
        public DepthReductionMethodsDialog()
        {
            InitializeComponent();
        }

        /// <summary>Closes with OK; the ViewModel holds the methods.</summary>
        private void OkButton_Click(object? sender, RoutedEventArgs e)
        {
            Close(true);
        }

        /// <summary>Cancels and closes the dialog.</summary>
        private void CancelButton_Click(object? sender, RoutedEventArgs e)
        {
            Close(false);
        }
    }
}
