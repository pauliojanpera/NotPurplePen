using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen
{
    // What the main window has selected: a recipe with the changes that the user has not saved, or the default view, which shows the map as
    // on a display and makes nothing. The changes of each recipe, and a new recipe that has no name yet, stay until the application
    // closes. An answer to a question that a recipe asks is no change: the recipe keeps it for the next run. A command of the menu selects a
    // recipe of its own for one run.
    public sealed class RecipeSelection
    {
        private readonly PrintAndExportRunner runner;
        private readonly Func<Recipe, IEnumerable<RecipeQuestion>> findQuestionsOfEvent;

        // The selected recipe, or null for the default view. Its questions of the event are those of the last look (Recipe).
        private Recipe selected;

        // The recipes that have changes, the new recipe and that of a command, by their keys.
        private readonly Dictionary<string, Recipe> unsavedRecipes = new Dictionary<string, Recipe>();

        // What the user has not touched in the new recipe and in that of a command, by the key of the recipe.
        private readonly Dictionary<string, UntouchedQuestions> untouchedQuestions = new Dictionary<string, UntouchedQuestions>();
        private PrintAndExportMemory memory = new PrintAndExportMemory();

        // What was selected before the recipe of a command, or null for the default view.
        private Recipe selectedBeforeOneRun;

        // Creates the selection, which is at first the default view.
        // recipes: the recipes as they are saved.
        // runner: the prints and the exports of the open event.
        // findQuestionsOfEvent: finds the questions of a recipe whose answers belong to the open event (Recipe.QuestionsOfEvent), or null when there are none.
        public RecipeSelection(Recipes recipes, PrintAndExportRunner runner, Func<Recipe, IEnumerable<RecipeQuestion>> findQuestionsOfEvent = null)
        {
            Recipes = recipes;
            this.runner = runner;
            this.findQuestionsOfEvent = findQuestionsOfEvent ?? (recipe => Enumerable.Empty<RecipeQuestion>());
            Steps = new RecipeSteps(runner);
        }

        // Raised after the selected recipe, something in it or the saved recipes have changed.
        public event Action Changed;

        // The recipes as they are saved.
        public Recipes Recipes { get; }

        // The questions of the recipes in their steps, and how their answers limit each other.
        public RecipeSteps Steps { get; }

        // The selected recipe with its changes, or null for the default view. It is the same object while nothing in it changes.
        public Recipe Recipe {
            get {
                selected = (selected != null) ? InEvent(selected) : null;
                return selected;
            }
        }

        // The selected recipe as it is saved, or null for the default view and for a new recipe.
        public Recipe SavedRecipe {
            get { return (selected != null && Recipes.Find(selected.Key) is Recipe saved) ? Steps.Adapt(saved) : null; }
        }

        // The new recipe, which the user has not saved, or null when there is none.
        public Recipe NewRecipe {
            get { return unsavedRecipes.GetValueOrDefault(new Recipe().Key); }
        }

        // Has the selected recipe changes that the user has not saved? A new recipe has.
        public bool IsChanged {
            get { return selected != null && HasChanges(selected); }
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
            return InEvent(unsavedRecipes.GetValueOrDefault(recipe.Key) ?? Steps.Adapt(recipe));
        }

        // The recipe in the open event: with the questions whose answers belong to the event now, and without the map when the event has none.
        private Recipe InEvent(Recipe recipe)
        {
            Recipe inEvent = recipe.WithMapOfEvent(runner.HasMap);
            RecipeQuestion[] questions = findQuestionsOfEvent(inEvent).ToArray();
            return questions.SequenceEqual(inEvent.QuestionsOfEvent) ? inEvent : inEvent with { QuestionsOfEvent = questions };
        }

        // ===== The selection =====

        // Select a recipe, with the changes that it has.
        // recipe: the recipe, or null for the default view.
        public void Select(Recipe recipe)
        {
            if (selected?.IsForOneRun == true)
                unsavedRecipes.Remove(selected.Key);
            SetRecipe((recipe == null) ? null : FindWithChanges(recipe));
            Changed?.Invoke();
        }

        private void SetRecipe(Recipe recipe)
        {
            selected = recipe;
            if (recipe == null || Steps.Concerns(recipe, RecipeQuestion.Medium))
                ShownRecipe = recipe;
        }

        // Take the changes that the user has made to the device profiles. A recipe whose target device there is no more asks the device.
        public void FollowDeviceProfiles()
        {
            foreach (string key in unsavedRecipes.Keys.ToArray())
                unsavedRecipes[key] = Steps.Adapt(unsavedRecipes[key]);
            SetRecipe((selected != null) ? Steps.Adapt(selected) : null);
            Changed?.Invoke();
        }

        // Follow the open event, after it is another one. A change that was an answer of the former event has gone with it.
        public void FollowEvent()
        {
            foreach (Recipe recipe in unsavedRecipes.Values.ToArray()) {
                if (Recipes.Find(recipe.Key) is Recipe saved && DecideTheSame(InEvent(recipe), Steps.Adapt(saved)))
                    unsavedRecipes.Remove(recipe.Key);
            }
            Changed?.Invoke();
        }

        // Select a new recipe, in place of the former new one. It asks all its questions, and a choice of the user decides its question.
        // values: the recipe whose values it suggests.
        // memory: the last choices of the user, whose settings it suggests for each route.
        public void SelectNew(Recipe values, PrintAndExportMemory memory)
        {
            Begin(values with { Id = null, Name = null, RouteSettings = new RouteSettings(), AskedQuestions = RecipeSteps.AllQuestions, AsksConfirmation = false }, memory);
        }

        // Select the recipe of a command of the menu for one run. A connection or a format that cannot have the look becomes another one, which the
        // recipe then asks.
        // recipe: the recipe, which asks what the user chooses at the run.
        // memory: the last choices of the user, whose settings it suggests for each route.
        public void SelectForOneRun(Recipe recipe, PrintAndExportMemory memory)
        {
            EndOneRun();
            selectedBeforeOneRun = selected;
            Begin(recipe with { IsForOneRun = true }, memory, keepsLook: true);
        }

        // Select what was selected before the recipe of a command, when such a recipe is selected.
        public void EndOneRun()
        {
            if (selected?.IsForOneRun == true)
                Select(selectedBeforeOneRun);
        }

        // Select a recipe that is not saved, with the last choices of the user where the recipe has no settings of its own.
        // recipe: the recipe.
        // memory: the last choices of the user.
        // keepsLook: whether the look stays when it does not go with the connection or the format.
        private void Begin(Recipe recipe, PrintAndExportMemory memory, bool keepsLook = false)
        {
            this.memory = memory;
            untouchedQuestions[recipe.Key] = new UntouchedQuestions(recipe);
            Show(SuggestLastSettings(Steps.Adapt(recipe with { ContentSettings = memory.ContentSettings }, keepsLook)));
        }

        // A recipe that is not saved with the settings of the last use of its route, in the questions whose settings the user has not chosen. A
        // target device that there is no more is not suggested.
        // recipe: the recipe.
        private Recipe SuggestLastSettings(Recipe recipe)
        {
            RouteSettings last = memory.FindSettings(Steps.FindRoute(recipe))?.Clone() ?? new RouteSettings();
            if (DeviceProfiles.Find(last.TargetDevice) == null)
                last.TargetDevice = null;
            Recipe withLast = recipe with { RouteSettings = last };
            return FindUntouchedQuestions(recipe).OfSettings.Aggregate(recipe, (suggested, question) => suggested.WithAnswerOf(withLast, question));
        }

        // The untouched questions, which the choices of the user change. A recipe that the application did not begin has none.
        // recipe: a recipe that is not saved.
        private UntouchedQuestions FindUntouchedQuestions(Recipe recipe)
        {
            return untouchedQuestions.GetValueOrDefault(recipe.Key) ?? new UntouchedQuestions();
        }

        // The questions of a recipe that is not saved that the user has not touched in some way.
        private sealed class UntouchedQuestions
        {
            // Creates those of a recipe that the user has touched.
            public UntouchedQuestions()
            {
            }

            // Creates those of a recipe that the application begins.
            // recipe: the recipe.
            public UntouchedQuestions(Recipe recipe)
            {
                OfValues.UnionWith(RecipeSteps.AllQuestions);
                OfFlags.UnionWith(RecipeSteps.AllQuestions);
                OfSettings.UnionWith(RecipeSteps.AllQuestions.Where(question => recipe.HasSettingsOf(new Recipe(), question)));
            }

            // Those that have no other answers than the ones the recipe began with.
            public HashSet<RecipeQuestion> OfValues { get; } = new HashSet<RecipeQuestion>();

            // Those whose settings the user has not chosen. They suggest the last choices of the user.
            public HashSet<RecipeQuestion> OfSettings { get; } = new HashSet<RecipeQuestion>();

            // Those of which the user has not told whether the application asks them. The first answer decides them.
            public HashSet<RecipeQuestion> OfFlags { get; } = new HashSet<RecipeQuestion>();
        }

        // ===== The changes =====

        // Make a choice in the selected recipe. In a new recipe, the choice decides its question, unless it is an answer or the user has told
        // whether the application asks the question.
        // question: the question to which the choice is the answer.
        // chosen: the recipe with the choice.
        // isAnswer: whether the choice answers a question before a run.
        // returns: the questions whose values did not go with the choice, and which now have other ones.
        public IReadOnlyList<RecipeQuestion> Choose(RecipeQuestion question, Recipe chosen, bool isAnswer = false)
        {
            RecipeChange change = Steps.Choose(Recipe, question, chosen);
            Recipe changed = change.Recipe;
            if (SavedRecipe == null) {
                UntouchedQuestions untouched = FindUntouchedQuestions(Recipe);
                untouched.OfValues.ExceptWith(change.MovedQuestions.Append(question));
                if (!chosen.HasSettingsOf(Recipe, question))
                    untouched.OfSettings.Remove(question);
                bool isDecided = !isAnswer && changed.Asks(question) && untouched.OfFlags.Contains(question);
                changed = SuggestLastSettings(isDecided ? Steps.Ask(changed, question, false) : changed);
            }
            Show(changed);
            return change.MovedQuestions;
        }

        // Has nobody answered a question yet? Only a new recipe has such questions.
        // question: the question.
        public bool IsUntouched(RecipeQuestion question)
        {
            return selected != null && SavedRecipe == null && FindUntouchedQuestions(selected).OfValues.Contains(question);
        }

        // Tell whether the application asks a question of the selected recipe at the run. The questions that refine the answer to a main question
        // follow it.
        // question: the question.
        // isAsked: whether it asks the question.
        public void Ask(RecipeQuestion question, bool isAsked)
        {
            if (SavedRecipe == null) {
                RecipeQuestion[] touched = Steps.FindFollowers(Recipe, question).Append(question).ToArray();
                FindUntouchedQuestions(Recipe).OfValues.ExceptWith(touched);
                FindUntouchedQuestions(Recipe).OfFlags.ExceptWith(touched);
            }
            Show(Steps.Ask(Recipe, question, isAsked));
        }

        // Tell whether the application always asks for a confirmation before the run of the selected recipe.
        // asksConfirmation: whether it asks.
        public void AskConfirmation(bool asksConfirmation)
        {
            Show(selected with { AsksConfirmation = asksConfirmation });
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
            if (SavedRecipe is Recipe saved && DecideTheSame(Recipe, saved)) {
                unsavedRecipes.Remove(recipe.Key);
                KeepAnswers();
            }
            else {
                unsavedRecipes[recipe.Key] = recipe;
            }
            Changed?.Invoke();
        }

        // Have two recipes decided the same values, and do they ask the same questions? The answers do not count.
        // recipe: the recipe, with the questions of the event.
        // other: the other recipe, as it is saved.
        private bool DecideTheSame(Recipe recipe, Recipe other)
        {
            Recipe asking = recipe.WithoutEvent(), withAnswers = asking.AskedQuestions.Aggregate(other, (answered, question) => answered.WithAnswerOf(asking, question));
            return WithDefaultSettings(asking) == WithDefaultSettings(withAnswers);
        }

        // Keep the answers to the questions that the recipe asks, as it suggests them at the next run.
        private void KeepAnswers()
        {
            Recipe saved = Recipes.Find(selected.Key), answers = selected.WithoutEvent(), answered = saved.AskedQuestions.Aggregate(saved, (kept, question) => kept.WithAnswerOf(answers, question));
            if (answered != saved)
                Recipes.Save(answered);
        }

        // The recipe with the defaults of the routes for the settings that it lacks.
        // recipe: the recipe.
        private Recipe WithDefaultSettings(Recipe recipe)
        {
            RouteSettings settings = recipe.RouteSettings;
            foreach (PrintRoute route in runner.FindRoutes(Enum.GetValues<PrintContent>())) {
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
            unsavedRecipes.Remove(selected.Key);
            unsavedRecipes.Remove(saved.Key);
            Recipes.Save(saved);
            Select(saved);
        }

        // The selected recipe as the user saves it. A question that the user has not changed is as it was saved, also when its answer is a
        // destination that there is not here. A setting that the recipe lacks is the default that the user saw.
        private Recipe CreateSavedRecipe()
        {
            Recipe shown = Recipe.WithoutEvent(), recipe = shown;
            if (SavedRecipe is Recipe adapted) {
                recipe = RecipeSteps.AllQuestions.Where(question => shown.WithQuestionOf(adapted, question) != shown)
                    .Aggregate(Recipes.Find(shown.Key), (changed, question) => changed.WithQuestionOf(shown, question)) with { AsksConfirmation = shown.AsksConfirmation };
            }
            RouteSettings settings = runner.CompleteSettings(Steps.FindRoute(shown), recipe.RouteSettings);
            return recipe with { RouteSettings = settings.TakeUnchangedFrom(settings, recipe.RouteSettings) };
        }

        // Give the selected recipe of the user another name. Its changes stay.
        // name: the name.
        public void Rename(string name)
        {
            Recipe former = Recipes.Find(selected.Key), renamed = former with { Name = name.Trim() };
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
            string key = selected.Key;
            Recipes.Delete(selected);
            unsavedRecipes.Remove(key);
            Select(Recipes.Find(key));
        }

        // ===== The request =====

        // Creates the request that the selected recipe makes, or null for the default view.
        // courses: the courses of the request.
        public PrintAndExportRequest CreateRequest(CourseSelection courses)
        {
            return selected?.CreateRequest(courses);
        }
    }
}
