using System.Collections.Generic;

namespace PurplePen
{
    // The presentations that the presets of the print and export dialog name: those of the application, and those that the user has saved
    // (SavedItems). The recipes have their own looks.
    public sealed class MapPresentations : SavedItems<MapPresentation>
    {
        private MapPresentations(UserSettings userSettings) : base(userSettings.MapPresentations)
        {
        }

        // Read the presentations from user settings.
        // userSettings: the user settings.
        public static MapPresentations ReadFrom(UserSettings userSettings)
        {
            return new MapPresentations(userSettings);
        }

        // Write the presentations into user settings.
        // userSettings: the user settings.
        public void WriteTo(UserSettings userSettings)
        {
            userSettings.MapPresentations = ToJson();
        }

        protected override IEnumerable<MapPresentation> CreateApplicationItems()
        {
            return new[] {
                MapPresentation.Display, MapPresentation.PlatePrinting, MapPresentation.ProcessTones, MapPresentation.ScreenedLaserPrinting
            };
        }
    }
}
