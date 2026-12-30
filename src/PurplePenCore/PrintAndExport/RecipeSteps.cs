using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen
{
    // How the steps of a recipe limit each other. The rules are those of the presentations (MapPresentation.IsPossible) and of the routes
    // (RouteTemplate.CanDraw), and this class tries the combinations of the values with them. A step limits the steps after it. A step that
    // is asked is limited also by the decided steps after it, as an answer changes no decided value.
    public sealed class RecipeSteps
    {
        // The steps in the order in which one is found that prevents a value. The first ones prevent the most values.
        private static readonly RecipeStep[] preventingSteps = {
            RecipeStep.Content, RecipeStep.Destination, RecipeStep.Rasterizing, RecipeStep.Medium, RecipeStep.MapColors, RecipeStep.Colorants, RecipeStep.Format,
        };

        private readonly PrintAndExportRunner runner;

        // The combinations of the values that a recipe can have, in the order of the values.
        private readonly Combination[] combinations;

        // runner: the prints and the exports, which have the routes.
        public RecipeSteps(PrintAndExportRunner runner)
        {
            this.runner = runner;
            combinations = (from content in Enum.GetValues<PrintContent>()
                            from medium in Enum.GetValues<PresentationMedium>()
                            from mapColors in Enum.GetValues<PresentationMapColors>()
                            from colorants in Enum.GetValues<PresentationColorants>()
                            from rasterizer in Enum.GetValues<PresentationRasterizer>()
                            let look = new MapPresentation { Medium = medium, MapColors = mapColors, Colorants = colorants, Rasterizer = rasterizer }
                            where look.IsPossible
                            from route in runner.FindRoutes(content)
                            where route.Template.CanDraw(look)
                            select new Combination(new Recipe { Content = content, Look = look, Destination = route.Destination.Id, Format = route.Format }, route)).ToArray();
        }

        // The steps in their order.
        public static IReadOnlyList<RecipeStep> All { get; } = Enum.GetValues<RecipeStep>();

        // The route of a recipe, or null when there is no such route here.
        // recipe: the recipe.
        public PrintRoute FindRoute(Recipe recipe)
        {
            return Array.Find(combinations, combination => combination.Route.IsOf(recipe.Content, recipe.Destination, recipe.Format))?.Route;
        }

        // Has a step to do with the content and the destination of a recipe?
        // recipe: the recipe, whose route there is here.
        // step: the step.
        public bool Concerns(Recipe recipe, RecipeStep step)
        {
            switch (step) {
                case RecipeStep.Content:
                case RecipeStep.Destination:
                case RecipeStep.Format:
                    return true;
                case RecipeStep.Page:
                    return recipe.Content != PrintContent.CourseData;
                case RecipeStep.JobAndFiles:
                    // The control descriptions and the punch cards have their numbers in the content.
                    return recipe.Content == PrintContent.CourseMaps || FindRoute(recipe).Destination.Kind == PrintDestinationKind.File;
                case RecipeStep.DepthReduction:
                    return recipe.Content == PrintContent.CourseMaps && recipe.Look.Rasterizer == PresentationRasterizer.NotPurplePen;
                default:
                    return recipe.Content == PrintContent.CourseMaps;
            }
        }

        // What the application does with a step of a recipe at the run.
        // recipe: the recipe, whose route there is here.
        // step: the step.
        public RecipeStepState GetState(Recipe recipe, RecipeStep step)
        {
            if (!Concerns(recipe, step))
                return RecipeStepState.NotConcerned;
            if (!recipe.Asks(step))
                return RecipeStepState.Decided;

            // Nothing limits the courses, the depth reduction methods and the settings of the route.
            bool hasOtherChoices = step == RecipeStep.Content || step == RecipeStep.DepthReduction || runner.TakesSettings(FindRoute(recipe), step);
            return (hasOtherChoices || HasSeveralValues(recipe, step)) ? RecipeStepState.Asked : RecipeStepState.Follows;
        }

        // Do the other steps leave a step several values?
        // recipe: the recipe, whose route there is here.
        // step: a step whose value limits other steps (Recipe.GetValue).
        public bool HasSeveralValues(Recipe recipe, RecipeStep step)
        {
            return FindValues(recipe, step).Count(value => value.IsPossible) > 1;
        }

        // The values that a step can have in a recipe, in the order in which the user sees them, each with the step that prevents it. The
        // formats are those of the content at the destination.
        // recipe: the recipe, whose route there is here.
        // step: a step whose value limits other steps (Recipe.GetValue).
        public IReadOnlyList<RecipeStepValue> FindValues(Recipe recipe, RecipeStep step)
        {
            Combination[] all = (step == RecipeStep.Format) ? Select(Select(combinations, RecipeStep.Content, recipe), RecipeStep.Destination, recipe) : combinations;
            RecipeStep[] limitingSteps = preventingSteps.Intersect(FindLimitingSteps(recipe, step)).ToArray();
            return all.Select(combination => combination.Recipe).DistinctBy(candidate => candidate.GetValue(step))
                .Select(candidate => new RecipeStepValue(candidate.GetValue(step), FindPreventingStep(Select(all, step, candidate), limitingSteps, recipe))).ToArray();
        }

        // The formats in which the content of a recipe can go to a destination, as the steps that limit the destination leave them.
        // recipe: the recipe, whose route there is here.
        // destination: the destination.
        public IReadOnlyList<PrintFormat> FindFormats(Recipe recipe, PrintDestination destination)
        {
            Recipe atDestination = recipe.WithValue(RecipeStep.Destination, destination.Id);
            return FindLimitingSteps(recipe, RecipeStep.Destination).Append(RecipeStep.Destination).Aggregate(combinations, (left, step) => Select(left, step, atDestination))
                .Select(combination => combination.Route.Format).Distinct().ToArray();
        }

        // Find the step that prevents a value: the first one after which no combination is left. Returns null when the recipe can have the value.
        // withValue: the combinations that have the value.
        // limitingSteps: the steps that limit that of the value.
        // recipe: the recipe, which has their values.
        private static RecipeStep? FindPreventingStep(Combination[] withValue, IEnumerable<RecipeStep> limitingSteps, Recipe recipe)
        {
            foreach (RecipeStep step in limitingSteps) {
                withValue = Select(withValue, step, recipe);
                if (withValue.Length == 0)
                    return step;
            }
            return null;
        }

        // The recipe after a choice of the user. A value that does not go with the choice becomes the first possible one of its step. The
        // steps that limit the step keep their values.
        // recipe: the recipe before the choice, whose route there is here.
        // step: the step in which the user makes the choice.
        // chosen: the recipe with the choice.
        public RecipeChange Choose(Recipe recipe, RecipeStep step, Recipe chosen)
        {
            return Settle(chosen, FindLimitingSteps(recipe, step).Append(step).Union(All));
        }

        // The recipe as it can run here. A destination or a format that there is not here becomes the first possible one, and the application
        // asks it at the run. So does a target device that there is not here, which becomes the default device.
        // recipe: the recipe.
        public Recipe Adapt(Recipe recipe)
        {
            RecipeChange change = Settle(recipe, All);
            Recipe adapted = change.MovedSteps.Aggregate(change.Recipe, (moved, step) => moved.Ask(step, true));
            RouteSettings settings = adapted.RouteSettings;
            if (DeviceProfiles.Find(settings.TargetDevice) != null)
                return adapted;

            settings.TargetDevice = DeviceProfiles.DefaultId;
            adapted = adapted with { RouteSettings = settings };
            return (FindRoute(adapted).Template.Handoff == PrintHandoff.ReducedRaster) ? adapted.Ask(RecipeStep.Destination, true) : adapted;
        }

        // Make the values of a recipe go together. Each step in turn keeps its value when it goes with those of the steps before it, and has
        // otherwise the first possible one.
        // recipe: the recipe.
        // steps: all the steps, first those that keep their values.
        private RecipeChange Settle(Recipe recipe, IEnumerable<RecipeStep> steps)
        {
            Combination[] left = combinations;
            foreach (RecipeStep step in steps) {
                Combination[] withValue = Select(left, step, recipe);
                left = (withValue.Length > 0) ? withValue : Select(left, step, left[0].Recipe);
            }

            Recipe values = left[0].Recipe;
            return new RecipeChange(All.Aggregate(recipe, (settled, step) => settled.WithValue(step, values.GetValue(step))),
                                    All.Where(step => !Equals(values.GetValue(step), recipe.GetValue(step))).ToArray());
        }

        // The steps whose values limit those of a step. The choices that have nothing to do with the content and the destination limit only each other.
        // recipe: the recipe.
        // step: the step.
        private IEnumerable<RecipeStep> FindLimitingSteps(Recipe recipe, RecipeStep step)
        {
            bool isConcerned = Concerns(recipe, step);
            return All.Where(other => other != step && ((recipe.Asks(step) && !recipe.Asks(other)) || (other < step && Concerns(recipe, other) == isConcerned)));
        }

        // Select the combinations in which a step has the same value as in a recipe.
        private static Combination[] Select(Combination[] combinations, RecipeStep step, Recipe recipe)
        {
            object value = recipe.GetValue(step);
            return combinations.Where(combination => Equals(combination.Recipe.GetValue(step), value)).ToArray();
        }

        // A look on a route, as the recipe that has their values.
        private sealed record Combination(Recipe Recipe, PrintRoute Route);
    }

    // What comes of a choice of the user in a recipe.
    public sealed class RecipeChange
    {
        internal RecipeChange(Recipe recipe, IReadOnlyList<RecipeStep> movedSteps)
        {
            Recipe = recipe;
            MovedSteps = movedSteps;
        }

        public Recipe Recipe { get; }

        // The steps whose values did not go with the choice, and which now have other ones.
        public IReadOnlyList<RecipeStep> MovedSteps { get; }
    }
}
