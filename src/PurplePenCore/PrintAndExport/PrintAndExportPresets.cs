using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PurplePen
{
    // The presets of the print and export dialog: those of the application, and those of the user. The user settings keep the presets
    // of the user, and those of the application that the user has changed. Each is read by itself, and one that cannot be read stays
    // in the settings as it is.
    public sealed class PrintAndExportPresets
    {
        private readonly List<JsonNode> savedNodes;

        private PrintAndExportPresets(IEnumerable<JsonNode> savedNodes)
        {
            this.savedNodes = savedNodes.ToList();
        }

        // Read the presets from user settings.
        // userSettings: the user settings.
        public static PrintAndExportPresets ReadFrom(UserSettings userSettings)
        {
            PrintAndExportPresets presets = new PrintAndExportPresets((userSettings.PrintAndExportPresets as JsonArray)?.Select(Copy) ?? Enumerable.Empty<JsonNode>());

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
            userSettings.PrintAndExportPresets = new JsonArray(savedNodes.Select(Copy).ToArray());
            userSettings.PublishTargetFolder = null;
        }

        // The presets of a content: first those of the application, and then those of the user in the order in which they were saved.
        // content: the content.
        public IReadOnlyList<PrintAndExportPreset> FindPresets(PrintContent content)
        {
            PrintAndExportPreset[] saved = savedNodes.Select(Read).Where(preset => preset != null).ToArray();
            return CreateApplicationPresets().Select(original => saved.FirstOrDefault(preset => preset.Key == original.Key) ?? original)
                .Concat(saved.Where(preset => preset.Id == null).DistinctBy(preset => preset.Key))
                .Where(preset => preset.Content == content).ToArray();
        }

        // Do the user settings have a preset? If not, a preset of the application is as the application has it.
        // preset: the preset.
        public bool IsSaved(PrintAndExportPreset preset)
        {
            return savedNodes.Any(node => Read(node)?.Key == preset.Key);
        }

        // Save a preset, in place of the one that has the same name or identifier.
        // preset: the preset.
        public void Save(PrintAndExportPreset preset)
        {
            JsonNode node = JsonSerializer.SerializeToNode(preset, PrintAndExportJson.Options);
            int index = savedNodes.FindIndex(saved => Read(saved)?.Key == preset.Key);
            if (index >= 0)
                savedNodes[index] = node;
            else
                savedNodes.Add(node);
        }

        // Delete a preset of the user, or make a preset of the application again as the application has it.
        // preset: the preset.
        public void Delete(PrintAndExportPreset preset)
        {
            savedNodes.RemoveAll(node => Read(node)?.Key == preset.Key);
        }

        // The presets of the application, as it has them.
        private static IEnumerable<PrintAndExportPreset> CreateApplicationPresets()
        {
            yield return PrintAndExportPreset.CreatePublish(MiscText.DefaultPublishPath.Replace('/', Path.DirectorySeparatorChar));
        }

        private static PrintAndExportPreset Read(JsonNode node)
        {
            try {
                PrintAndExportPreset preset = node.Deserialize<PrintAndExportPreset>(PrintAndExportJson.Options);
                return (preset?.IsComplete() == true) ? preset : null;
            }
            catch (JsonException) {
                return null;
            }
        }

        private static JsonNode Copy(JsonNode node)
        {
            return node?.DeepClone();
        }
    }
}
