// ExportFilesTabView.axaml.cs
//
// The view of the files in the step Job and Files of the recipe panel. The platform's folder picker needs the window, so the view opens it.

using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using PurplePen.ViewModels;

namespace AvPurplePen.Views
{
    /// <summary>
    /// The view of the files in the step Job and Files of the recipe panel. Binds to ExportFilesTabViewModel.
    /// </summary>
    public partial class ExportFilesTabView : UserControl
    {
        /// <summary>
        /// Initializes the view and its components.
        /// </summary>
        public ExportFilesTabView()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Opens the folder picker of the platform, and gives the selected folder to the view model.
        /// </summary>
        private async void SelectFolderButton_Click(object? sender, RoutedEventArgs e)
        {
            if (DataContext is not ExportFilesTabViewModel tab || TopLevel.GetTopLevel(this)?.StorageProvider is not IStorageProvider storage)
                return;

            IReadOnlyList<IStorageFolder> folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions {
                Title = UIText.PrintAndExport_folderPicker,
                AllowMultiple = false,
                SuggestedStartLocation = string.IsNullOrEmpty(tab.OtherFolder) ? null : await storage.TryGetFolderFromPathAsync(tab.OtherFolder),
            });
            if (folders.Count > 0)
                tab.OtherFolder = folders[0].Path.LocalPath;
        }
    }
}
