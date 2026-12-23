// EndProductItem.cs
//
// An end product in the submenu End Product of the View menu.

using CommunityToolkit.Mvvm.ComponentModel;
using System.Windows.Input;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// An end product in the submenu End Product of the View menu, of which the user selects one for the map view
    /// (<see cref="MainWindowViewModel.EndProducts"/>).
    /// </summary>
    public partial class EndProductItem : ObservableObject
    {
        /// <summary>
        /// Creates an item.
        /// </summary>
        /// <param name="presentation">The end product.</param>
        /// <param name="selectCommand">The command that selects an end product, which is its parameter.</param>
        public EndProductItem(MapPresentation presentation, ICommand selectCommand)
        {
            Presentation = presentation;
            SelectCommand = selectCommand;
        }

        /// <summary>The end product, which is the parameter of the command.</summary>
        public MapPresentation Presentation { get; }

        /// <summary>The name of the end product.</summary>
        public TextReference Name => MapPresentationDialogViewModel.NameOf(Presentation);

        /// <summary>The command that selects the end product.</summary>
        public ICommand SelectCommand { get; }

        /// <summary>Whether the end product is selected. The menu sets it too when the user selects the item, and the main window then tells which one is selected.</summary>
        [ObservableProperty]
        private bool isSelected;
    }
}
