using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen
{
    // How the steps of a recipe limit each other. The rules are those of the presentations (MapPresentation.DescribeObstacle) and of the
    // routes (RouteTemplate.DescribeObstacle), and this class tries the combinations of the values with them. A step limits the steps
    // after it. A step that is asked is limited also by the decided steps after it, as an answer changes no decided value.
    public sealed class RecipeSteps
    {
        // The combinations of the values of the steps, in the order of the values.
        private readonly Combination[] combinations;

        // runner: the prints and the exports, which have the routes.
        public RecipeSteps(PrintAndExportRunner runner)
        {
            combinations = (from content in Enum.GetValues<PrintContent>()
                            from medium in Enum.GetValues<PresentationMedium>()
                            from mapColors in Enum.GetValues<PresentationMapColors>()
                            from colorants in Enum.GetValues<PresentationColorants>()
                            from rasterizer in Enum.GetValues<PresentationRasterizer>()
                            let look = new MapPresentation { Medium = medium, MapColors = mapColors, Colorants = colorants, Rasterizer = rasterizer }
                            from route in runner.FindRoutes(content)
                            select new Combination(new Recipe { Content = content, Look = look, Destination = route.Destination.Id, Route = route.Id }, route)).ToArray();
        }

        // The steps in their order.
        public static IReadOnlyList<RecipeStep> All { get; } = Enum.GetValues<RecipeStep>();

        // The route of a recipe, or null when there is no such route here.
        // recipe: the recipe.
        public PrintRoute FindRoute(Recipe recipe)
        {
            return combinations.FirstOrDefault(combination => combination.Route.IsNamed(recipe.Content, recipe.Destination, recipe.Route))?.Route;
        }

        // Has a step to do with the content and the destination of a recipe?
        // recipe: the recipe, whose route there is here.
        // step: the step.
        public bool Concerns(Recipe recipe, RecipeStep step)
        {
            RouteTemplate template = FindRoute(recipe).Template;
            switch (step) {
                case RecipeStep.Content:
                case RecipeStep.Destination:
                    return true;
                case RecipeStep.Page:
                case RecipeStep.Route:
                    return template.Handoff != PrintHandoff.Data;
                case RecipeStep.JobAndFiles:
                    // The control descriptions and the punch cards have their numbers in the content.
                    return template.DestinationKind == PrintDestinationKind.File || template.Content == PrintContent.Courses;
                case RecipeStep.DepthReduction:
                    return template.DrawsPresentation && recipe.Look.Rasterizer == PresentationRasterizer.NotPurplePen;
                default:
                    return template.DrawsPresentation;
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

            // The content has choices that nothing limits beside its value.
            bool hasOneValue = step != RecipeStep.Content && recipe.GetValue(step) != null && FindValues(recipe, step).Count(value => value.Obstacle == null) == 1;
            return hasOneValue ? RecipeStepState.Follows : RecipeStepState.Asked;
        }

        // The values that a step can have in a recipe, in the order in which the user sees them, with why the recipe cannot have some of them.
        // The destinations are those that take the content, and the routes those to the destination.
        // recipe: the recipe, whose route there is here.
        // step: a step whose value limits other steps (Recipe.GetValue).
        public IReadOnlyList<RecipeStepValue> FindValues(Recipe recipe, RecipeStep step)
        {
            Combination[] all = combinations;
            bool isOfRoute = step == RecipeStep.Destination || step == RecipeStep.Route;
            if (isOfRoute)
                all = Select(all, RecipeStep.Content, recipe);
            if (step == RecipeStep.Route)
                all = Select(all, RecipeStep.Destination, recipe);
            Combination[] limited = FindLimitingSteps(recipe, step).Aggregate(all, (left, limiting) => Select(left, limiting, recipe));

            return all.Select(combination => combination.Recipe).DistinctBy(candidate => candidate.GetValue(step)).Select(candidate => {
                object value = candidate.GetValue(step);
                Combination[] withValue = Select(limited, step, candidate);
                if (withValue.Any(combination => combination.IsPossible))
                    return new RecipeStepValue(value, null, null);
                if (withValue.Length == 0)
                    return new RecipeStepValue(value, MiscText.DestinationDoesNotTakeContent, null);

                // The steps that are free have their first values in the first combination, and these go with the most others.
                Combination tried = withValue[0];
                return new RecipeStepValue(value, tried.DescribeObstacle(), (!isOfRoute && tried.Recipe.Look.IsPossible) ? tried.Route.Destination : null);
            }).ToArray();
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

        // The recipe as it can run here. A destination or a route that there is not here becomes the first possible one, and the application
        // asks it at the run. So does a target device that there is not here, which becomes the default device.
        // recipe: the recipe.
        public Recipe Adapt(Recipe recipe)
        {
            RecipeChange change = Settle(recipe, All);
            Recipe adapted = change.MovedSteps.Aggregate(change.Recipe, (moved, step) => moved.Ask(step, true));
            RouteSettings settings = adapted.RouteSettings;
            if (DeviceProfiles.Find(settings.TargetDevice) != null)
                return adapted;

            settings.TargetDevice = "";
            adapted = adapted with { RouteSettings = settings };
            return TakesTargetDevice(adapted) ? adapted.Ask(RecipeStep.Destination, true) : adapted;
        }

        // Does the route of a recipe take the target device (RouteSettings.TargetDevice)?
        // recipe: the recipe, whose route there is here.
        public bool TakesTargetDevice(Recipe recipe)
        {
            return FindRoute(recipe).Template.Handoff == PrintHandoff.ReducedRaster;
        }

        // Make the values of a recipe go together. Each step in turn keeps its value when it goes with those of the steps before it, and has
        // otherwise the first possible one.
        // recipe: the recipe.
        // steps: all the steps, first those that keep their values.
        private RecipeChange Settle(Recipe recipe, IEnumerable<RecipeStep> steps)
        {
            Combination[] left = combinations.Where(combination => combination.IsPossible).ToArray();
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
        private sealed class Combination
        {
            public Combination(Recipe recipe, PrintRoute route)
            {
                Recipe = recipe;
                Route = route;
                IsPossible = DescribeObstacle() == null;
            }

            public Recipe Recipe { get; }
            public PrintRoute Route { get; }
            public bool IsPossible { get; }

            // Why there is no such combination, or null when there is.
            public string DescribeObstacle()
            {
                return Recipe.Look.DescribeObstacle() ?? Route.Template.DescribeObstacle(Recipe.Look);
            }
        }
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
