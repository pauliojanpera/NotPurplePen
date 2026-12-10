using CommunityToolkit.Mvvm.ComponentModel;
using PurplePen.MapModel;
using System;

namespace PurplePen.ViewModels
{
    // An ink of the palette stack of the map display, with whether the rendering mode Inks shows it: a check box below
    // Inks in the View menu (MainWindowViewModel.Inks).
    public partial class InkVisibility : ObservableObject
    {
        private readonly Action<InkVisibility> shownChanged;
        private bool isQuiet;

        // Make the visibility of an ink, which is shown.
        // ink: the ink.
        // shownChanged: called when the user shows or hides the ink, with this visibility.
        public InkVisibility(Ink ink, Action<InkVisibility> shownChanged)
        {
            Ink = ink;
            this.shownChanged = shownChanged;
            isShown = true;
        }

        // The ink.
        public Ink Ink { get; }

        // Whether the ink is a process ink, whose name the view translates.
        public bool IsProcessInk => Ink.IsProcessInk;

        // The name of the ink.
        public string Name => Ink.Name;

        // Whether the rendering mode Inks shows the ink.
        [ObservableProperty]
        private bool isShown;

        // Set whether the ink is shown, as the map display shows it, without calling the handler of a change.
        // shown: whether the ink is shown.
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
