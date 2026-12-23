// ColorDefinitionsDialog.axaml.cs
//
// Code-behind for the color definition dialog. All state is data-bound to ColorDefinitionsDialogViewModel; this file
// only handles the OK and Cancel buttons.

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace AvPurplePen.Views
{
    /// <summary>
    /// The color definition dialog: the depth reduction methods of the process colorants and of the palette colors of
    /// the map. The caller sets DataContext to a <see cref="PurplePen.ViewModels.ColorDefinitionsDialogViewModel"/>
    /// before showing, and reads its methods after the dialog returns true.
    /// </summary>
    public partial class ColorDefinitionsDialog : Window
    {
        public ColorDefinitionsDialog()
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
