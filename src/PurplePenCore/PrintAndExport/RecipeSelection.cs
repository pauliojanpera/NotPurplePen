using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen
{
    // What the main window has selected: a recipe with the changes that the user has not saved, or the default view, which shows the map as
    // on a display and makes nothing. The changes of each recipe, and a new recipe that has no name yet, stay until the application
    // closes. An answer to a step that a recipe asks is no change: the recipe keeps it for the next run.
    public sealed class RecipeSelection
    {
        private readonly Recipes recipes;
        private readonly PrintAndExportRunner runner;

        // The recipes that have changes, and the new recipe, by their keys.
        private readonly Dictionary<string, Recipe> unsavedRecipes = new Dictionary<string, Recipe>();

        // Creates the selection, which is at first the default view.
        // recipes: the recipes as they are saved.
        // runner: the prints and the exports of the open event.
        public RecipeSelection(Recipes recipes, PrintAndExportRunner runner)
        {
            this.recipes = recipes;
            this.runner = runner;
            Steps = new RecipeSteps(runner);
        }

        // Raised after the selected recipe or something in it has changed.
        public event Action Changed;

        // How the steps of the recipes limit each other.
        public RecipeSteps Steps { get; }

        // The selected recipe with its changes, or null for the default view.
        public Recipe Recipe { get; private set; }

        // The selected recipe as it is saved, or null for the default view and for a new recipe.
        public Recipe SavedRecipe {
            get { return (Recipe != null && recipes.Find(Recipe.Key) is Recipe saved) ? Steps.Adapt(saved) : null; }
        }

        // The new recipe, which the user has not saved, or null when there is none.
        public Recipe NewRecipe {
            get { return unsavedRecipes.GetValueOrDefault(new Recipe().Key); }
        }

        // Has the selected recipe changes that the user has not saved? A new recipe has.
        public bool IsChanged {
            get { return Recipe != null && HasChanges(Recipe); }
        }

        // The presentation that the map view shows.
        public MapPresentation Look {
            get { return Recipe?.Look ?? MapPresentation.Display; }
        }

        // Has a recipe changes that the user has not saved?
        // recipe: the recipe.
        public bool HasChanges(Recipe recipe)
        {
            return unsavedRecipes.ContainsKey(recipe.Key);
        }

        // Select a recipe, with the changes that it has.
        // recipe: the recipe, or null for the default view.
        public void Select(Recipe recipe)
        {
            Recipe = (recipe == null) ? null : unsavedRecipes.GetValueOrDefault(recipe.Key) ?? Steps.Adapt(recipe);
            Changed?.Invoke();
        }

        // Select a new recipe, in place of the former new one. It asks all its steps, and a choice of the user decides its step.
        // values: the recipe whose values it suggests.
        public void SelectNew(Recipe values)
        {
            Show(Steps.Adapt(values with { Id = null, Name = null, AskedSteps = RecipeSteps.All, AsksConfirmation = false }));
        }

        // Make a choice in a step of the selected recipe.
        // step: the step.
        // chosen: the recipe with the choice.
        // returns: the steps whose values did not go with the choice, and which now have other ones.
        public IReadOnlyList<RecipeStep> Choose(RecipeStep step, Recipe chosen)
        {
            RecipeChange change = Steps.Choose(Recipe, step, chosen);
            Show((SavedRecipe == null) ? change.Recipe.Ask(step, false) : change.Recipe);
            return change.MovedSteps;
        }

        // Tell whether the application asks a step of the selected recipe at the run.
        // step: the step.
        // isAsked: whether it asks the step.
        public void Ask(RecipeStep step, bool isAsked)
        {
            Show(Recipe.Ask(step, isAsked));
        }

        // Tell whether the application always asks for a confirmation before the run of the selected recipe.
        // asksConfirmation: whether it asks.
        public void AskConfirmation(bool asksConfirmation)
        {
            Show(Recipe with { AsksConfirmation = asksConfirmation });
        }

        // Take the changes of the selected recipe back. It has a saved one.
        public void Revert()
        {
            Show(SavedRecipe);
        }

        // Creates the request that the selected recipe makes, or null for the default view.
        // courses: the courses of the request.
        public PrintAndExportRequest CreateRequest(CourseSelection courses)
        {
            return Recipe?.CreateRequest(courses);
        }

        // Show a recipe, and keep its changes, or its answers when it has no changes.
        // recipe: the recipe.
        private void Show(Recipe recipe)
        {
            Recipe = recipe;
            if (SavedRecipe is Recipe saved && DecidesAsSaved(saved)) {
                unsavedRecipes.Remove(recipe.Key);
                KeepAnswers();
            }
            else {
                unsavedRecipes[recipe.Key] = recipe;
            }
            Changed?.Invoke();
        }

        // Has the selected recipe decided the same values as it is saved with, and does it ask the same steps?
        // saved: the recipe as it is saved.
        private bool DecidesAsSaved(Recipe saved)
        {
            Recipe withAnswers = Recipe.AskedSteps.Aggregate(saved, (answered, step) => answered.WithValuesOf(Recipe, step));
            return WithDefaultSettings(Recipe) == WithDefaultSettings(withAnswers);
        }

        // Keep the values of the steps that the recipe asks, as it suggests them at the next run.
        private void KeepAnswers()
        {
            Recipe saved = recipes.Find(Recipe.Key), answered = saved.AskedSteps.Aggregate(saved, (kept, step) => kept.WithValuesOf(Recipe, step));
            if (answered != saved)
                recipes.Save(answered);
        }

        // The recipe with the defaults of the routes for the settings that it lacks. The routes that take a setting have the same default for it.
        // recipe: the recipe.
        private Recipe WithDefaultSettings(Recipe recipe)
        {
            RouteSettings settings = recipe.RouteSettings;
            foreach (PrintRoute route in Enum.GetValues<PrintContent>().SelectMany(runner.FindRoutes)) {
                RouteSettings defaults = runner.CompleteSettings(route, new RouteSettings());
                settings = defaults.TakeUnchangedFrom(defaults, settings);
            }
            return recipe with { RouteSettings = settings };
        }
    }
}
