// PresentationItem.cs
//
// A presentation in the submenu Presentation of the View menu.

using CommunityToolkit.Mvvm.ComponentModel;
using System.Windows.Input;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// A presentation in the submenu Presentation of the View menu, of which the user selects one for the map view
    /// (<see cref="MainWindowViewModel.PresentationItems"/>).
    /// </summary>
    public partial class PresentationItem : ObservableObject
    {
        /// <summary>
        /// Creates an item.
        /// </summary>
        /// <param name="presentation">The presentation.</param>
        /// <param name="selectCommand">The command that selects a presentation, which is its parameter.</param>
        public PresentationItem(MapPresentation presentation, ICommand selectCommand)
        {
            Presentation = presentation;
            SelectCommand = selectCommand;
        }

        /// <summary>The presentation, which is the parameter of the command.</summary>
        public MapPresentation Presentation { get; }

        /// <summary>The name of the presentation.</summary>
        public TextReference Name => MapPresentationDialogViewModel.NameOf(Presentation);

        /// <summary>The command that selects the presentation.</summary>
        public ICommand SelectCommand { get; }

        /// <summary>Whether the presentation is selected. The menu sets it too when the user selects the item, and the main window then tells which one is selected.</summary>
        [ObservableProperty]
        private bool isSelected;
    }
}
