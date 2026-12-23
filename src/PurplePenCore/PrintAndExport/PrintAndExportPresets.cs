using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PurplePen
{
    // The presets of the print and export dialog: those of the application, and those of the user (SavedItems).
    public sealed class PrintAndExportPresets : SavedItems<PrintAndExportPreset>
    {
        private PrintAndExportPresets(UserSettings userSettings) : base(userSettings.PrintAndExportPresets)
        {
        }

        // Read the presets from user settings.
        // userSettings: the user settings.
        public static PrintAndExportPresets ReadFrom(UserSettings userSettings)
        {
            PrintAndExportPresets presets = new PrintAndExportPresets(userSettings);

            // The dialog that published the courses kept only its target folder.
            if (userSettings.PublishTargetFolder != null) {
                PrintAndExportPreset publish = PrintAndExportPreset.CreatePublish(userSettings.PublishTargetFolder);
                if (!presets.IsSaved(publish))
                    presets.Save(publish);
            }
            return presets;
        }

        // Write the presets into user settings.
        // userSettings: the user settings.
        public void WriteTo(UserSettings userSettings)
        {
            userSettings.PrintAndExportPresets = ToJson();
            userSettings.PublishTargetFolder = null;
        }

        // The presets of a content.
        // content: the content.
        public IReadOnlyList<PrintAndExportPreset> FindPresets(PrintContent content)
        {
            return All.Where(preset => preset.Content == content).ToArray();
        }

        protected override IEnumerable<PrintAndExportPreset> CreateApplicationItems()
        {
            yield return PrintAndExportPreset.CreatePublish(MiscText.DefaultPublishPath.Replace('/', Path.DirectorySeparatorChar));
        }
    }
}
