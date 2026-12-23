using CommunityToolkit.Mvvm.ComponentModel;
using PurplePen.MapModel;
using System;

namespace PurplePen.ViewModels
{
    // A colorant that a drawing of the map display can have, with whether the map display shows it: a check box of the
    // submenu Colorants of the View menu (MainWindowViewModel.Colorants).
    public partial class ColorantVisibility : ObservableObject
    {
        private readonly Action<ColorantVisibility> shownChanged;
        private bool isQuiet;

        // Make the visibility of a colorant, which is shown.
        // colorant: the colorant.
        // shownChanged: called when the user shows or hides the colorant, with this visibility.
        public ColorantVisibility(Colorant colorant, Action<ColorantVisibility> shownChanged)
        {
            Colorant = colorant;
            this.shownChanged = shownChanged;
            isShown = true;
            isInDrawing = true;
        }

        // The colorant.
        public Colorant Colorant { get; }

        // Whether the colorant is a spot colorant, whose name its map gives. The view translates the names of the others.
        public bool IsSpotColorant => Colorant.IsSpotColorant;

        // The name of the colorant.
        public string Name => Colorant.Name;

        // Whether the map display shows the colorant.
        [ObservableProperty]
        private bool isShown;

        // Whether the drawing of the map display has the colorant (MapDisplay.IsInDrawing). The submenu has the check boxes
        // of these colorants only.
        [ObservableProperty]
        private bool isInDrawing;

        // Set whether the colorant is shown, as the map display shows it, without calling the handler of a change.
        // shown: whether the colorant is shown.
        public void SetShownAsTheMapDisplay(bool shown)
        {
            isQuiet = true;
            try {
                IsShown = shown;
            }
            finally {
                isQuiet = false;
            }
        }

        partial void OnIsShownChanged(bool value)
        {
            if (!isQuiet && shownChanged != null)
                shownChanged(this);
        }
    }
}
