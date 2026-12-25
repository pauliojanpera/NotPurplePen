// RecipePanel.axaml.cs
//
// Code-behind of the recipe panel: moves to the name of the recipe when the user wants to change it, shows the choices of another step
// from their top, and takes a double click on the button that runs as one press.

using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using AvPurplePen.Controls;
using PurplePen.ViewModels;

namespace AvPurplePen.Views
{
    /// <summary>
    /// The panel of the selected recipe in the main window. Binds to RecipePanelViewModel.
    /// </summary>
    public partial class RecipePanel : UserControl
    {
        private RecipePanelViewModel? panel;

        /// <summary>
        /// Initializes the panel and its components.
        /// </summary>
        public RecipePanel()
        {
            InitializeComponent();
            DoubleClicks.TakeAsOnePress(runButton);
        }

        /// <inheritdoc/>
        protected override void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);
            if (panel != null) {
                panel.NameEditRequested -= EditName;
                panel.PropertyChanged -= Panel_PropertyChanged;
            }

            panel = DataContext as RecipePanelViewModel;
            if (panel != null) {
                panel.NameEditRequested += EditName;
                panel.PropertyChanged += Panel_PropertyChanged;
            }
        }

        // Moves to the field of the name, after the panel has opened.
        private void EditName()
        {
            Dispatcher.UIThread.Post(() => {
                nameTextBox.Focus();
                nameTextBox.SelectAll();
            }, DispatcherPriority.Loaded);
        }

        private void Panel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(RecipePanelViewModel.SelectedStep))
                stepScrollViewer.Offset = new Vector(0, 0);
        }
    }
}
