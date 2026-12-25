using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen
{
    // The recipes: the preset recipes of the application, and those of the user (SavedItems).
    public sealed class Recipes : SavedItems<Recipe>
    {
        // The steps that the preset recipes ask at the run: all but those of the look.
        private static readonly RecipeStep[] askedStepsOfPresets = { RecipeStep.Content, RecipeStep.Page, RecipeStep.Destination, RecipeStep.Route, RecipeStep.JobAndFiles };

        private Recipes(UserSettings userSettings) : base(userSettings.Recipes)
        {
        }

        // Read the recipes from user settings.
        // userSettings: the user settings.
        public static Recipes ReadFrom(UserSettings userSettings)
        {
            return new Recipes(userSettings);
        }

        // Write the recipes into user settings.
        // userSettings: the user settings.
        public void WriteTo(UserSettings userSettings)
        {
            userSettings.Recipes = ToJson();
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
            return CreateApplicationItems().FirstOrDefault(original => original.Key == recipe.Key);
        }

        protected override IEnumerable<Recipe> CreateApplicationItems()
        {
            yield return CreatePreset(Recipe.PlatePrintingId, MapPresentation.PlatePrinting, PrintFormat.Pdf, "pdf-file");
            yield return CreatePreset(Recipe.ProcessTonesId, MapPresentation.ProcessTones, PrintFormat.Pdf, "pdf-file");
            yield return CreatePreset(Recipe.ScreenedLaserPrintingId, MapPresentation.ScreenedLaserPrinting, PrintFormat.SeparatedTiff, "separated-tiff-file");
        }

        // Creates a preset recipe, which exports the courses.
        // id: the identifier of the recipe.
        // look: the presentation whose look it has.
        // format: the format of the files that it suggests.
        // route: the identifier of the route that it suggests.
        private static Recipe CreatePreset(string id, MapPresentation look, PrintFormat format, string route)
        {
            return new Recipe { Id = id, Look = look, Destination = PrintDestination.OfFiles(format).Id, Route = route, AskedSteps = askedStepsOfPresets };
        }
    }
}
