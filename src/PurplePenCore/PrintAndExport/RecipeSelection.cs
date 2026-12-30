using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen
{
    // What the main window has selected: a recipe with the changes that the user has not saved, or the default view, which shows the map as
    // on a display and makes nothing. The changes of each recipe, and a new recipe that has no name yet, stay until the application
    // closes. An answer to a step that a recipe asks is no change: the recipe keeps it for the next run. A command of the menu selects a
    // recipe of its own for one run.
    public sealed class RecipeSelection
    {
        private readonly PrintAndExportRunner runner;

        // The recipes that have changes, the new recipe and that of a command, by their keys.
        private readonly Dictionary<string, Recipe> unsavedRecipes = new Dictionary<string, Recipe>();

        // The steps of the new recipe and of that of a command, by the key of the recipe, that have no other values than the ones it began with,
        // and those whose settings the user has not chosen. The latter suggest the last choices of the user.
        private readonly Dictionary<string, (HashSet<RecipeStep> OfValues, HashSet<RecipeStep> OfSettings)> untouchedSteps = new();
        private PrintAndExportMemory memory = new PrintAndExportMemory();

        // What was selected before the recipe of a command, or null for the default view.
        private Recipe selectedBeforeOneRun;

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

        // The recipe whose look the map view shows, or null for that of the default view. It stays the same while the selected recipe draws no map.
        public Recipe ShownRecipe { get; private set; }

        // The presentation that the map view shows.
        public MapPresentation Look {
            get { return ShownRecipe?.Look ?? MapPresentation.Display; }
        }

        // The device whose dots the map view shows when NotPurplePen makes those of the presentation.
        public DeviceProfile TargetDevice {
            get { return DeviceProfiles.Find(ShownRecipe?.RouteSettings.TargetDevice) ?? DeviceProfile.Default; }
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
            if (Recipe?.IsForOneRun == true)
                unsavedRecipes.Remove(Recipe.Key);
            SetRecipe((recipe == null) ? null : FindWithChanges(recipe));
            Changed?.Invoke();
        }

        private void SetRecipe(Recipe recipe)
        {
            Recipe = recipe;
            if (recipe == null || Steps.Concerns(recipe, RecipeStep.Medium))
                ShownRecipe = recipe;
        }

        // Take the changes that the user has made to the device profiles. A recipe whose target device there is no more asks its destination.
        public void FollowDeviceProfiles()
        {
            foreach (string key in unsavedRecipes.Keys.ToArray())
                unsavedRecipes[key] = Steps.Adapt(unsavedRecipes[key]);
            SetRecipe((Recipe != null) ? Steps.Adapt(Recipe) : null);
            Changed?.Invoke();
        }

        // Select a new recipe, in place of the former new one. It asks all its steps, and a choice of the user decides its step.
        // values: the recipe whose values it suggests.
        // memory: the last choices of the user, whose settings it suggests for each route.
        public void SelectNew(Recipe values, PrintAndExportMemory memory)
        {
            Begin(values with { Id = null, Name = null, RouteSettings = new RouteSettings(), AskedSteps = RecipeSteps.All, AsksConfirmation = false }, memory);
        }

        // Select the recipe of a command of the menu for one run. A destination or a format that cannot have the look becomes another one,
        // which the recipe then asks.
        // recipe: the recipe, which asks what the user chooses at the run.
        // memory: the last choices of the user, whose settings it suggests for each route.
        public void SelectForOneRun(Recipe recipe, PrintAndExportMemory memory)
        {
            EndOneRun();
            selectedBeforeOneRun = Recipe;
            Begin(recipe with { IsForOneRun = true }, memory);
        }

        // Select what was selected before the recipe of a command, when such a recipe is selected.
        public void EndOneRun()
        {
            if (Recipe?.IsForOneRun == true)
                Select(selectedBeforeOneRun);
        }

        // Select a recipe that is not saved, with the last choices of the user where the recipe has no settings of its own.
        private void Begin(Recipe recipe, PrintAndExportMemory memory)
        {
            this.memory = memory;
            untouchedSteps[recipe.Key] = (RecipeSteps.All.ToHashSet(), RecipeSteps.All.Where(step => recipe.HasSettingsOf(new Recipe(), step)).ToHashSet());
            Show(SuggestLastSettings(Steps.Adapt(recipe with { ContentSettings = memory.ContentSettings })));
        }

        // A recipe that is not saved with the settings of the last use of its route, in the steps whose settings the user has not chosen. A
        // target device that there is no more is not suggested.
        // recipe: the recipe.
        private Recipe SuggestLastSettings(Recipe recipe)
        {
            RouteSettings last = memory.FindSettings(Steps.FindRoute(recipe))?.Clone() ?? new RouteSettings();
            if (DeviceProfiles.Find(last.TargetDevice) == null)
                last.TargetDevice = null;
            Recipe withLast = recipe with { RouteSettings = last };
            return FindUntouchedSteps(recipe).OfSettings.Aggregate(recipe, (suggested, step) => suggested.WithValuesOf(withLast, step));
        }

        // The untouched steps, which the choices of the user change. A recipe that the application did not begin has none.
        // recipe: a recipe that is not saved.
        private (HashSet<RecipeStep> OfValues, HashSet<RecipeStep> OfSettings) FindUntouchedSteps(Recipe recipe)
        {
            return untouchedSteps.GetValueOrDefault(recipe.Key, (new HashSet<RecipeStep>(), new HashSet<RecipeStep>()));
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
                (HashSet<RecipeStep> ofValues, HashSet<RecipeStep> ofSettings) = FindUntouchedSteps(Recipe);
                ofValues.ExceptWith(change.MovedSteps.Append(step));
                if (!chosen.HasSettingsOf(Recipe, step))
                    ofSettings.Remove(step);
                changed = SuggestLastSettings(isAnswer ? changed : changed.Ask(step, false));
            }
            Show(changed);
            return change.MovedSteps;
        }

        // Has nobody chosen a value in a step yet? Only a new recipe has such steps.
        // step: the step.
        public bool IsUntouched(RecipeStep step)
        {
            return Recipe != null && SavedRecipe == null && FindUntouchedSteps(Recipe).OfValues.Contains(step);
        }

        // Tell whether the application asks a step of the selected recipe at the run.
        // step: the step.
        // isAsked: whether it asks the step.
        public void Ask(RecipeStep step, bool isAsked)
        {
            if (SavedRecipe == null)
                FindUntouchedSteps(Recipe).OfValues.Remove(step);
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
            SetRecipe(recipe);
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
            Recipe target = Recipes.FindByName(name);
            Recipe saved = CreateSavedRecipe() with { Id = target?.Id, Name = (target != null) ? target.Name : name.Trim(), IsForOneRun = false };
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
