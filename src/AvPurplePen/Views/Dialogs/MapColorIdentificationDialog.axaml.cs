// MapColorIdentificationDialog.axaml.cs
//
// Code-behind for the dialog Map Color Identification. All state is data-bound to MapColorIdentificationDialogViewModel;
// this file only handles the OK and Cancel buttons.

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace AvPurplePen.Views
{
    /// <summary>
    /// The dialog Map Color Identification: which IOF color each palette color of the maps is. The caller sets DataContext to a
    /// <see cref="PurplePen.ViewModels.MapColorIdentificationDialogViewModel"/> before showing, and reads its identification
    /// after the dialog returns true.
    /// </summary>
    public partial class MapColorIdentificationDialog : Window
    {
        public MapColorIdentificationDialog()
        {
            InitializeComponent();
        }

        /// <summary>Closes with OK; the ViewModel holds the answers.</summary>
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
