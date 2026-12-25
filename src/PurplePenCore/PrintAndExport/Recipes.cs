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

        // The preset recipes, each with the identifier of the presentation whose look it has.
        protected override IEnumerable<Recipe> CreateApplicationItems()
        {
            yield return CreatePreset(MapPresentation.PlatePrinting, PrintFormat.Pdf, "pdf-file");
            yield return CreatePreset(MapPresentation.ProcessTones, PrintFormat.Pdf, "pdf-file");
            yield return CreatePreset(MapPresentation.ScreenedLaserPrinting, PrintFormat.SeparatedTiff, "separated-tiff-file");
        }

        // Creates a preset recipe, which exports the courses.
        // look: the presentation whose look it has.
        // format: the format of the files that it suggests.
        // route: the identifier of the route that it suggests.
        private static Recipe CreatePreset(MapPresentation look, PrintFormat format, string route)
        {
            return new Recipe { Id = look.Id, Look = look, Destination = PrintDestination.OfFiles(format).Id, Route = route, AskedSteps = askedStepsOfPresets };
        }
    }
}
