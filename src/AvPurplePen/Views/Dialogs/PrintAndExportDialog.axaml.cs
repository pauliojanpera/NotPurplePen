// PrintAndExportDialog.axaml.cs
//
// Code-behind of the print and export dialog. The view model runs the request, and the dialog closes when it has run.

using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using PurplePen.ViewModels;

namespace AvPurplePen.Views
{
    /// <summary>
    /// The dialog that prints and exports. Returns true from ShowDialog when a request has run, and false otherwise. The caller
    /// must set DataContext to a <see cref="PrintAndExportDialogViewModel"/> before showing.
    /// </summary>
    public partial class PrintAndExportDialog : Window
    {
        /// <summary>
        /// Initializes the dialog and its components.
        /// </summary>
        public PrintAndExportDialog()
        {
            InitializeComponent();
        }

        /// <inheritdoc/>
        protected override void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);
            if (DataContext is PrintAndExportDialogViewModel dialog)
                dialog.Completed += () => Close(true);
        }

        /// <summary>
        /// Closes the dialog and returns false.
        /// </summary>
        private void CancelButton_Click(object? sender, RoutedEventArgs e)
        {
            Close(false);
        }
    }
}
