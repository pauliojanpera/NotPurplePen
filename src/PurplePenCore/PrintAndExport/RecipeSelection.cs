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
        private readonly PrintAndExportRunner runner;

        // The recipes that have changes, and the new recipe, by their keys.
        private readonly Dictionary<string, Recipe> unsavedRecipes = new Dictionary<string, Recipe>();

        // The steps of the new recipe that have no other values than the ones it began with, and the last choices of the user, which it
        // suggests.
        private readonly HashSet<RecipeStep> untouchedSteps = new HashSet<RecipeStep>();
        private PrintAndExportMemory memoryOfNewRecipe = new PrintAndExportMemory();

        // Creates the selection, which is at first the default view.
        // recipes: the recipes as they are saved.
        // runner: the prints and the exports of the open event.
        public RecipeSelection(Recipes recipes, PrintAndExportRunner runner)
        {
            Recipes = recipes;
            this.runner = runner;
            Steps = new RecipeSteps(runner);
        }

        // Raised after the selected recipe, something in it or the saved recipes have changed.
        public event Action Changed;

        // The recipes as they are saved.
        public Recipes Recipes { get; }

        // How the steps of the recipes limit each other.
        public RecipeSteps Steps { get; }

        // The selected recipe with its changes, or null for the default view.
        public Recipe Recipe { get; private set; }

        // The selected recipe as it is saved, or null for the default view and for a new recipe.
        public Recipe SavedRecipe {
            get { return (Recipe != null && Recipes.Find(Recipe.Key) is Recipe saved) ? Steps.Adapt(saved) : null; }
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

        // A recipe with the changes that the user has not saved, as it can run here.
        // recipe: the recipe as it is saved, or the new one.
        public Recipe FindWithChanges(Recipe recipe)
        {
            return unsavedRecipes.GetValueOrDefault(recipe.Key) ?? Steps.Adapt(recipe);
        }

        // ===== The selection =====

        // Select a recipe, with the changes that it has.
        // recipe: the recipe, or null for the default view.
        public void Select(Recipe recipe)
        {
            Recipe = (recipe == null) ? null : FindWithChanges(recipe);
            Changed?.Invoke();
        }

        // Select a new recipe, in place of the former new one. It asks all its steps, and a choice of the user decides its step.
        // values: the recipe whose values it suggests.
        // memory: the last choices of the user, whose settings it suggests for each route.
        public void SelectNew(Recipe values, PrintAndExportMemory memory)
        {
            untouchedSteps.UnionWith(RecipeSteps.All);
            memoryOfNewRecipe = memory;
            Show(SuggestLastSettings(Steps.Adapt(values with {
                Id = null, Name = null, ContentSettings = memory.ContentSettings, AskedSteps = RecipeSteps.All, AsksConfirmation = false,
            })));
        }

        // The new recipe with the settings of the last use of its route, in the steps in which the user has chosen nothing yet.
        // recipe: the new recipe.
        private Recipe SuggestLastSettings(Recipe recipe)
        {
            Recipe withLast = recipe with { RouteSettings = memoryOfNewRecipe.FindSettings(Steps.FindRoute(recipe)) ?? new RouteSettings() };
            return untouchedSteps.Intersect(new[] { RecipeStep.Page, RecipeStep.JobAndFiles }).Aggregate(recipe, (suggested, step) => suggested.WithValuesOf(withLast, step));
        }

        // ===== The changes =====

        // Make a choice in a step of the selected recipe. In a new recipe, the choice decides the step, unless it is an answer.
        // step: the step.
        // chosen: the recipe with the choice.
        // isAnswer: whether the choice answers a question before a run.
        // returns: the steps whose values did not go with the choice, and which now have other ones.
        public IReadOnlyList<RecipeStep> Choose(RecipeStep step, Recipe chosen, bool isAnswer = false)
        {
            RecipeChange change = Steps.Choose(Recipe, step, chosen);
            Recipe changed = change.Recipe;
            if (SavedRecipe == null) {
                untouchedSteps.ExceptWith(change.MovedSteps.Append(step));
                changed = SuggestLastSettings(isAnswer ? changed : changed.Ask(step, false));
            }
            Show(changed);
            return change.MovedSteps;
        }

        // Has nobody chosen a value in a step yet? Only a new recipe has such steps.
        // step: the step.
        public bool IsUntouched(RecipeStep step)
        {
            return Recipe != null && SavedRecipe == null && untouchedSteps.Contains(step);
        }

        // Tell whether the application asks a step of the selected recipe at the run.
        // step: the step.
        // isAsked: whether it asks the step.
        public void Ask(RecipeStep step, bool isAsked)
        {
            if (SavedRecipe == null)
                untouchedSteps.Remove(step);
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

        // Show a recipe, and keep its changes, or its answers when it has no changes.
        // recipe: the recipe.
        private void Show(Recipe recipe)
        {
            Recipe = recipe;
            if (SavedRecipe is Recipe saved && DecideTheSame(recipe, saved)) {
                unsavedRecipes.Remove(recipe.Key);
                KeepAnswers();
            }
            else {
                unsavedRecipes[recipe.Key] = recipe;
            }
            Changed?.Invoke();
        }

        // Have two recipes decided the same values, and do they ask the same steps? The answers do not count.
        private bool DecideTheSame(Recipe recipe, Recipe other)
        {
            Recipe withAnswers = recipe.AskedSteps.Aggregate(other, (answered, step) => answered.WithValuesOf(recipe, step));
            return WithDefaultSettings(recipe) == WithDefaultSettings(withAnswers);
        }

        // Keep the values of the steps that the recipe asks, as it suggests them at the next run.
        private void KeepAnswers()
        {
            Recipe saved = Recipes.Find(Recipe.Key), answered = saved.AskedSteps.Aggregate(saved, (kept, step) => kept.WithValuesOf(Recipe, step));
            if (answered != saved)
                Recipes.Save(answered);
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

        // ===== The saved recipes =====

        // Save the selected recipe by a name, in place of the recipe that has the name, or as a new recipe of the user. The recipe that was
        // selected has no changes after it.
        // name: the name.
        public void Save(string name)
        {
            Recipe target = Recipes.FindByName(name), saved = CreateSavedRecipe() with { Id = target?.Id, Name = (target != null) ? target.Name : name.Trim() };
            unsavedRecipes.Remove(Recipe.Key);
            unsavedRecipes.Remove(saved.Key);
            Recipes.Save(saved);
            Select(saved);
        }

        // The selected recipe as the user saves it. A step that the user has not changed is as it was saved, also when it names a destination
        // that there is not here. A setting that the recipe lacks is the default that the user saw.
        private Recipe CreateSavedRecipe()
        {
            Recipe recipe = Recipe;
            if (SavedRecipe is Recipe adapted) {
                recipe = RecipeSteps.All.Where(step => Recipe.WithStepOf(adapted, step) != Recipe).Aggregate(Recipes.Find(Recipe.Key), (changed, step) => changed.WithStepOf(Recipe, step))
                    with { AsksConfirmation = Recipe.AsksConfirmation };
            }
            RouteSettings shown = runner.CompleteSettings(Steps.FindRoute(Recipe), recipe.RouteSettings);
            return recipe with { RouteSettings = shown.TakeUnchangedFrom(shown, recipe.RouteSettings) };
        }

        // Give the selected recipe of the user another name. Its changes stay.
        // name: the name.
        public void Rename(string name)
        {
            Recipe former = Recipes.Find(Recipe.Key), renamed = former with { Name = name.Trim() };
            Recipes.Save(renamed, former);
            if (unsavedRecipes.Remove(former.Key, out Recipe changed))
                unsavedRecipes[renamed.Key] = changed with { Name = renamed.Name };
            Select(renamed);
        }

        // Has the user saved changes of the selected recipe, which is a preset recipe? The answers do not count.
        public bool HasSavedChanges {
            get { return SavedRecipe is Recipe saved && Recipes.FindOriginal(saved) is Recipe original && !DecideTheSame(saved, Steps.Adapt(original)); }
        }

        // Delete the selected recipe of the user, after which the default view is selected, or make a preset recipe again as the application has it.
        public void Delete()
        {
            string key = Recipe.Key;
            Recipes.Delete(Recipe);
            unsavedRecipes.Remove(key);
            Select(Recipes.Find(key));
        }

        // ===== The request =====

        // Creates the request that the selected recipe makes, or null for the default view.
        // courses: the courses of the request.
        public PrintAndExportRequest CreateRequest(CourseSelection courses)
        {
            return Recipe?.CreateRequest(courses);
        }
    }
}
