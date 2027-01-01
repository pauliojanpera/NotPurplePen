using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PurplePen
{
    // The recipes: the preset recipes of the application, and those of the user. The user settings keep the recipes of the user, and the
    // preset recipes that the user has changed. Each is read by itself, and one that cannot be read stays in the settings as it is.
    public sealed class Recipes
    {
        // The questions that the preset recipes ask at the run: all but those of the steps of the look.
        private static readonly RecipeQuestion[] askedQuestionsOfPresets =
            new[] { RecipeStep.Content, RecipeStep.Destination, RecipeStep.Format, RecipeStep.Page }.SelectMany(RecipeSteps.QuestionsOf).ToArray();

        // The preset recipes as the application has them. The one for plate printing has decided its device.
        private static readonly Recipe[] presets = {
            CreatePreset(Recipe.PlatePrintingId, MapPresentation.PlatePrinting, PresentationDevice.PrintingPress, PrintFormat.Pdf).Ask(RecipeQuestion.PresentationDevice, false),
            CreatePreset(Recipe.ProcessTonesId, MapPresentation.ProcessTones, PresentationDevice.Printer, PrintFormat.Pdf),
            CreatePreset(Recipe.ScreenedLaserPrintingId, MapPresentation.ScreenedLaserPrinting, PresentationDevice.Printer, PrintFormat.SeparatedTiff),
        };

        // What the user settings have, each with the recipe that it is, or null for one that cannot be read.
        private readonly List<(JsonNode Node, Recipe Recipe)> saved = new List<(JsonNode Node, Recipe Recipe)>();

        private Recipes(JsonNode settings)
        {
            if (settings is JsonArray nodes)
                saved.AddRange(nodes.Select(node => (node?.DeepClone(), Read(node))));
        }

        // Read the recipes from user settings.
        // userSettings: the user settings.
        public static Recipes ReadFrom(UserSettings userSettings)
        {
            return new Recipes(userSettings.Recipes);
        }

        // Write the recipes into user settings.
        // userSettings: the user settings.
        public void WriteTo(UserSettings userSettings)
        {
            userSettings.Recipes = new JsonArray(saved.Select(entry => entry.Node?.DeepClone()).ToArray());
        }

        // All the recipes: first the preset recipes, and then those of the user in the order in which they were saved.
        public IReadOnlyList<Recipe> All {
            get {
                Recipe[] recipes = saved.Select(entry => entry.Recipe).Where(recipe => recipe != null).ToArray();
                return presets.Select(preset => recipes.FirstOrDefault(recipe => recipe.Key == preset.Key) ?? preset)
                    .Concat(recipes.Where(recipe => recipe.Id == null).DistinctBy(recipe => recipe.Key)).ToArray();
            }
        }

        // The recipe that has a key (Recipe.Key), or null.
        // key: the key.
        public Recipe Find(string key)
        {
            return All.FirstOrDefault(recipe => recipe.Key == key);
        }

        // The recipe that has a name, or null. Lower and upper case are the same.
        // name: the name.
        public Recipe FindByName(string name)
        {
            return All.FirstOrDefault(recipe => string.Equals(recipe.DisplayName, name.Trim(), StringComparison.CurrentCultureIgnoreCase));
        }

        // The preset recipe that has an identifier.
        // id: the identifier.
        public Recipe FindPreset(string id)
        {
            return Find(new Recipe { Id = id }.Key);
        }

        // The preset recipe as the application has it, or null for a recipe of the user.
        // recipe: the recipe.
        public Recipe FindOriginal(Recipe recipe)
        {
            return Array.Find(presets, preset => preset.Key == recipe.Key);
        }

        // Save a recipe, in place of the one that has the same name or identifier.
        // recipe: the recipe.
        // former: the recipe as it was saved, when the user has given it another name, or null.
        public void Save(Recipe recipe, Recipe former = null)
        {
            JsonNode node = JsonSerializer.SerializeToNode(recipe, PrintAndExportJson.Options);
            string key = (former ?? recipe).Key;
            int index = saved.FindIndex(entry => entry.Recipe?.Key == key);
            if (index >= 0)
                saved[index] = (node, Read(node));
            else
                saved.Add((node, Read(node)));
        }

        // Delete a recipe of the user, or make a preset recipe again as the application has it.
        // recipe: the recipe.
        public void Delete(Recipe recipe)
        {
            saved.RemoveAll(entry => entry.Recipe?.Key == recipe.Key);
        }

        private static Recipe Read(JsonNode node)
        {
            try {
                Recipe recipe = node.Deserialize<Recipe>(PrintAndExportJson.Options);
                return (recipe?.IsComplete() == true) ? recipe : null;
            }
            catch (JsonException) {
                return null;
            }
        }

        // Creates a preset recipe, which exports the course maps.
        // id: the identifier of the recipe.
        // look: the look.
        // device: the device on which the maps are seen.
        // format: the format of the files that it suggests.
        private static Recipe CreatePreset(string id, MapPresentation look, PresentationDevice device, PrintFormat format)
        {
            return new Recipe { Id = id, Look = look, PresentationDevice = device, Connection = DeviceConnection.File, Format = format, AskedQuestions = askedQuestionsOfPresets };
        }
    }
}
