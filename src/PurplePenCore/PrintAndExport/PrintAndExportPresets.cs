using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PurplePen
{
    // The presets of the print and export dialog: those of the application, and those of the user (SavedItems).
    public sealed class PrintAndExportPresets : SavedItems<PrintAndExportPreset>
    {
        private PrintAndExportPresets(UserSettings userSettings) : base(userSettings.EndProductPresets)
        {
        }

        // Read the presets from user settings.
        // userSettings: the user settings.
        public static PrintAndExportPresets ReadFrom(UserSettings userSettings)
        {
            return new PrintAndExportPresets(userSettings);
        }

        // Write the presets into user settings.
        // userSettings: the user settings.
        public void WriteTo(UserSettings userSettings)
        {
            userSettings.EndProductPresets = ToJson();
        }

        // The presets of a content.
        // content: the content.
        public IReadOnlyList<PrintAndExportPreset> FindPresets(PrintContent content)
        {
            return All.Where(preset => preset.Content == content).ToArray();
        }

        // The presets that have an output of an end product.
        // presentation: the end product.
        public IReadOnlyList<PrintAndExportPreset> FindPresetsOf(MapPresentation presentation)
        {
            return All.Where(preset => preset.Outputs.Any(output => output.Presentation == presentation.Key)).ToArray();
        }

        // Make the outputs of an end product name it by its new key, when the user gives it another name.
        // former: the end product with its former name.
        // renamed: the end product.
        public void RenamePresentation(MapPresentation former, MapPresentation renamed)
        {
            foreach (PrintAndExportPreset preset in FindPresetsOf(former)) {
                foreach (RouteUse output in preset.Outputs.Where(output => output.Presentation == former.Key))
                    output.Presentation = renamed.Key;
                Save(preset);
            }
        }

        protected override IEnumerable<PrintAndExportPreset> CreateApplicationItems()
        {
            yield return PrintAndExportPreset.CreatePublish(MiscText.DefaultPublishPath.Replace('/', Path.DirectorySeparatorChar));
        }
    }
}
