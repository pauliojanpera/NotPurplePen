using System.Collections.Generic;
using System.Linq;

namespace PurplePen
{
    // The presentations that the map view shows: those of the application, and those of the user (SavedItems).
    public sealed class MapPresentations : SavedItems<MapPresentation>
    {
        private string selectedKey;

        private MapPresentations(UserSettings userSettings) : base(userSettings.MapPresentations)
        {
            selectedKey = userSettings.SelectedMapPresentation;
        }

        // Read the presentations from user settings.
        // userSettings: the user settings.
        public static MapPresentations ReadFrom(UserSettings userSettings)
        {
            return new MapPresentations(userSettings);
        }

        // Write the presentations into user settings, with the one that the user selected.
        // userSettings: the user settings.
        public void WriteTo(UserSettings userSettings)
        {
            userSettings.MapPresentations = ToJson();
            userSettings.SelectedMapPresentation = selectedKey;
        }

        // The presentation that the user selected last. Before the first choice, and when there is no longer such a presentation, it is
        // the display. The selection of a presentation that there is no longer changes nothing.
        public MapPresentation Selected {
            get { return Find(selectedKey) ?? All[0]; }
            set { selectedKey = Find(value.Key)?.Key ?? selectedKey; }
        }

        // The presentation that has a key (MapPresentation.Key), or null.
        // key: the key.
        public MapPresentation Find(string key)
        {
            return All.FirstOrDefault(presentation => presentation.Key == key);
        }

        protected override IEnumerable<MapPresentation> CreateApplicationItems()
        {
            return new[] {
                MapPresentation.Display, MapPresentation.PlatePrinting, MapPresentation.ScreenedLaserPrinting, MapPresentation.PublishedImage, MapPresentation.PublishedPdf
            };
        }
    }
}
