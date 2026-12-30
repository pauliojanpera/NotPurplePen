// OutputFolderTabView.axaml.cs
//
// The view of the choice of the folder of the files in the step Destination of the recipe panel. The folder picker of the operating system
// needs the window, so the view opens it.

using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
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
        private ScrollViewer? scrollViewerOfPath;

        /// <summary>
        /// Initializes the view and its components.
        /// </summary>
        public OutputFolderTabView()
        {
            InitializeComponent();
            folderPathTextBox.TemplateApplied += FolderPathTextBox_TemplateApplied;
        }

        /// <inheritdoc/>
        protected override void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);
            TellWhetherPathIsCut();
        }

        // Follows the width of the path and that of the field, which its template has in a scroll viewer.
        private void FolderPathTextBox_TemplateApplied(object? sender, TemplateAppliedEventArgs e)
        {
            scrollViewerOfPath = e.NameScope.Get<ScrollViewer>("PART_ScrollViewer");
            scrollViewerOfPath.PropertyChanged += (_, change) => {
                if (change.Property == ScrollViewer.ExtentProperty || change.Property == ScrollViewer.ViewportProperty)
                    TellWhetherPathIsCut();
            };
        }

        private void TellWhetherPathIsCut()
        {
            if (DataContext is OutputFolderTabViewModel tab && scrollViewerOfPath != null)
                tab.IsPathCut = scrollViewerOfPath.Extent.Width > scrollViewerOfPath.Viewport.Width;
        }

        /// <summary>
        /// Takes the path when the user presses Enter.
        /// </summary>
        private void FolderPathTextBox_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
                TakePath();
        }

        /// <summary>
        /// Takes the path when the user leaves the field.
        /// </summary>
        private void FolderPathTextBox_LostFocus(object? sender, RoutedEventArgs e)
        {
            TakePath();
        }

        // Gives the path of the field to the view model, and shows the path that comes of it.
        private void TakePath()
        {
            BindingExpressionBase? binding = BindingOperations.GetBindingExpressionBase(folderPathTextBox, TextBox.TextProperty);
            binding?.UpdateSource();
            binding?.UpdateTarget();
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
            if (folders.Count > 0 && folders[0].TryGetLocalPath() is string path)
                tab.FolderPath = path;
        }
    }
}
