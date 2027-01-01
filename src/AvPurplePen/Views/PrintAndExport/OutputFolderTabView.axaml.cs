// OutputFolderTabView.axaml.cs
//
// The view of the choice of the folder of the files in the step Destination of the recipe panel. The folder picker of the operating system
// needs the window, so the view opens it.

using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using PurplePen.ViewModels;

namespace AvPurplePen.Views
{
    /// <summary>
    /// The view of the choice of the folder of the files. Binds to OutputFolderTabViewModel.
    /// </summary>
    public partial class OutputFolderTabView : UserControl
    {
        /// <summary>
        /// Initializes the view and its components.
        /// </summary>
        public OutputFolderTabView()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Settles the path when the user presses Enter.
        /// </summary>
        private void FolderPathTextBox_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
                (DataContext as OutputFolderTabViewModel)?.SettlePath();
        }

        /// <summary>
        /// Settles the path when the user leaves the field.
        /// </summary>
        private void FolderPathTextBox_LostFocus(object? sender, RoutedEventArgs e)
        {
            (DataContext as OutputFolderTabViewModel)?.SettlePath();
        }

        /// <summary>
        /// Opens the folder picker of the operating system, and gives the selected folder to the view model.
        /// </summary>
        private async void SelectFolderButton_Click(object? sender, RoutedEventArgs e)
        {
            if (DataContext is not OutputFolderTabViewModel tab || TopLevel.GetTopLevel(this)?.StorageProvider is not IStorageProvider storage)
                return;

            IReadOnlyList<IStorageFolder> folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions {
                Title = UIText.PrintAndExport_folderPicker,
                AllowMultiple = false,
                SuggestedStartLocation = (tab.FindFolderToOpen() is string folder) ? await storage.TryGetFolderFromPathAsync(folder) : null,
            });
            if (folders.Count > 0 && folders[0].TryGetLocalPath() is string path) {
                tab.FolderPath = path;
                tab.SettlePath();
            }
        }
    }
}
