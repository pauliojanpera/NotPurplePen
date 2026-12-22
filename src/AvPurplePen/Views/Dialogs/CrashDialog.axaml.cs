// CrashDialog.axaml.cs
//
// Code-behind for the crash dialog. Most of the dialog is data-bound; the code here
// handles the two things that can't be: recording which button was pressed, and opening the
// nested error-details dialog.
//
// The dialog is shown directly by CrashHandler rather than through DialogService, and the
// result is read from the ViewModel's Result property rather than from the window's dialog
// result -- CrashHandler may have to show this window without an owner (if the crash
// happened before any window existed), and an ownerless window has no dialog result.

using Avalonia.Controls;
using Avalonia.Interactivity;
using AvPurplePen.ViewModels;
using System;

namespace AvPurplePen.Views
{
    /// <summary>
    /// The dialog shown when an unhandled exception occurs. The caller must set DataContext
    /// to a <see cref="CrashDialogViewModel"/> before showing.
    /// </summary>
    public partial class CrashDialog : Window
    {
        /// <summary>
        /// Initializes the dialog and its components.
        /// </summary>
        public CrashDialog()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Continues without restarting.
        /// </summary>
        private void ContinueButton_Click(object? sender, RoutedEventArgs e)
        {
            CloseWith(CrashDialogResult.Continue);
        }

        /// <summary>
        /// Restarts Purple Pen.
        /// </summary>
        private void RestartButton_Click(object? sender, RoutedEventArgs e)
        {
            CloseWith(CrashDialogResult.Restart);
        }

        /// <summary>
        /// Records what the user chose, for the crash handler to read, and closes the dialog.
        /// </summary>
        /// <param name="result">What the user chose.</param>
        private void CloseWith(CrashDialogResult result)
        {
            if (DataContext is CrashDialogViewModel vm)
                vm.Result = result;

            Close();
        }

        /// <summary>
        /// Shows the raw exception text in a nested modal dialog. This works while the crash
        /// handler is blocked on its nested dispatcher frame, because that frame keeps
        /// pumping the message queue.
        /// </summary>
        private async void ViewDetailsButton_Click(object? sender, RoutedEventArgs e)
        {
            if (DataContext is not CrashDialogViewModel vm)
                return;

            try {
                ErrorDetailsDialog details = new ErrorDetailsDialog {
                    DataContext = new ErrorDetailsDialogViewModel { ExceptionText = vm.ExceptionText }
                };

                await details.ShowDialog(this);
            }
            catch (Exception) {
                // The application is already in an unknown state. Failing to show the details
                // is not worth throwing a second exception out of the crash dialog over -- the
                // user can still continue or restart.
            }
        }
    }
}
