// CrashDialogViewModel.cs
//
// ViewModel for the dialog shown when an unhandled exception occurs.
//
// NOTE ON PLACEMENT: ViewModels normally live in the PurplePenViewModels project
// (namespace PurplePen.ViewModels), because DialogService resolves a View from a
// ViewModel by string-replacing that namespace. This one deliberately lives in
// AvPurplePen instead, for two reasons:
//
//   1. The crash dialog is never shown through DialogService. DialogService throws when
//      there is no main window (exactly the case a crash handler has to survive), is
//      annotated [RequiresUnreferencedCode], and resolves Views by reflection through the
//      DI container -- which may itself be the thing that just failed. CrashHandler
//      therefore constructs the View directly.
//   2. Keeping the whole crash-handling feature in one project makes it self-contained.
//
// AvPurplePen already references CommunityToolkit.Mvvm, so the [ObservableProperty]
// source generators work here exactly as they do in PurplePenViewModels.

using CommunityToolkit.Mvvm.ComponentModel;
using PurplePen;
using PurplePen.ViewModels;
using System;
using System.Runtime.InteropServices;

namespace AvPurplePen.ViewModels
{
    /// <summary>
    /// What the user chose to do in the crash dialog.
    /// </summary>
    public enum CrashDialogResult
    {
        /// <summary>
        /// Keep running. This is also what closing the dialog with the window's close button
        /// does, and the default, so any path that dismisses the dialog without an explicit
        /// choice keeps the application running.
        /// </summary>
        Continue,

        /// <summary>Restart Purple Pen, restoring any unsaved work.</summary>
        Restart,
    }

    /// <summary>
    /// ViewModel for the crash dialog. Holds the state the dialog displays, and what the
    /// user chose.
    /// </summary>
    public partial class CrashDialogViewModel : ViewModelBase
    {
        /// <summary>
        /// Whether the application can actually keep running. False for exceptions caught
        /// outside the Avalonia dispatcher (a background thread, or a failure during
        /// startup), where the process is going to terminate no matter what the user picks.
        /// The dialog hides the "Continue Working" button and shows different explanatory
        /// text when this is false, rather than offering a button that can't do what it says.
        /// </summary>
        [ObservableProperty]
        private bool canContinue = true;

        /// <summary>
        /// Whether a recovery snapshot of unsaved work was successfully written, so the
        /// dialog can tell the user their work will come back if they restart.
        /// </summary>
        [ObservableProperty]
        private bool hasRecoverableChanges;

        /// <summary>
        /// The text that the error details dialog shows: the application and what it runs on,
        /// and then the full text of the exception.
        /// </summary>
        public string ExceptionText { get; } = "";

        /// <summary>
        /// What the user chose. Read by the crash handler after the dialog closes. Defaults
        /// to Continue so that dismissing the dialog any other way (the window close button,
        /// or the dialog being destroyed) does not exit.
        /// </summary>
        public CrashDialogResult Result { get; set; } = CrashDialogResult.Continue;

        /// <summary>
        /// Parameterless constructor, required so the Avalonia designer can instantiate the
        /// ViewModel for the View's Design.DataContext.
        /// </summary>
        public CrashDialogViewModel()
        {
        }

        /// <summary>
        /// Creates the ViewModel for a real crash.
        /// </summary>
        /// <param name="exception">The unhandled exception that occurred.</param>
        /// <param name="canContinue">
        /// Whether the application can keep running; false for fatal crashes, which hides
        /// the "Continue Working" button.
        /// </param>
        /// <param name="hasRecoverableChanges">
        /// Whether a recovery snapshot of the user's unsaved work was written successfully.
        /// </param>
        public CrashDialogViewModel(Exception exception, bool canContinue, bool hasRecoverableChanges)
        {
            // ToString() includes the message, the stack trace, and the whole chain of inner
            // exceptions. Captured once here, because reading it later could itself throw if
            // a custom exception type has a misbehaving ToString.
            try {
                ExceptionText = DescribeApplication() + exception;
            }
            catch (Exception e) {
                ExceptionText = "Exception.ToString() failed: " + e.Message;
            }

            CanContinue = canContinue;
            HasRecoverableChanges = hasRecoverableChanges;
        }

        /// <summary>
        /// Describes the application and what it runs on, for whoever reads the copied details.
        /// </summary>
        /// <returns>
        /// One line each for the version, the operating system and the runtime, and an empty line.
        /// </returns>
        private static string DescribeApplication()
        {
            return string.Join(Environment.NewLine,
                               MiscText.AppTitle + " " + VersionNumber.Current,
                               RuntimeInformation.OSDescription + " (" + RuntimeInformation.RuntimeIdentifier + ")",
                               RuntimeInformation.FrameworkDescription,
                               "", "");
        }
    }
}
