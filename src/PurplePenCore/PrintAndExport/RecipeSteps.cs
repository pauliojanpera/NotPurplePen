using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen
{
    // The questions of a recipe in their steps, and how their answers limit each other. The rules are those of the presentations
    // (MapPresentation.IsPossible) and of the routes (RouteTemplate.CanDraw), and this class tries the combinations of the values with them.
    // The answer to a main question limits the main questions of the steps after it. A question that is asked is limited also by the decided
    // ones after it, as an answer changes no decided value.
    public sealed class RecipeSteps
    {
        // The questions in the order in which one is found that prevents a value. The first ones prevent the most values.
        private static readonly RecipeQuestion[] preventingQuestions = {
            RecipeQuestion.Content, RecipeQuestion.Destination, RecipeQuestion.Rasterizing, RecipeQuestion.Medium, RecipeQuestion.MapColors, RecipeQuestion.Colorants, RecipeQuestion.Format,
        };

        // The same questions in their order: those whose answers limit each other (Recipe.GetValue).
        private static readonly RecipeQuestion[] limitingQuestions = preventingQuestions.Order().ToArray();

        // The questions that begin another group in their step.
        private static readonly RecipeQuestion[] beginningsOfGroups = { RecipeQuestion.TargetDevice };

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

        // The questions in their order.
        public static IReadOnlyList<RecipeQuestion> AllQuestions { get; } = Enum.GetValues<RecipeQuestion>();

        // The step to which a question belongs.
        // question: the question.
        public static RecipeStep StepOf(RecipeQuestion question)
        {
            return question switch {
                < RecipeQuestion.Medium => RecipeStep.Content,
                RecipeQuestion.Medium => RecipeStep.Medium,
                RecipeQuestion.MapColors or RecipeQuestion.Shades => RecipeStep.MapColors,
                RecipeQuestion.Colorants => RecipeStep.Colorants,
                RecipeQuestion.Rasterizing => RecipeStep.Rasterizing,
                RecipeQuestion.DepthReduction => RecipeStep.DepthReduction,
                < RecipeQuestion.Destination => RecipeStep.Page,
                < RecipeQuestion.Format => RecipeStep.Destination,
                < RecipeQuestion.Copies => RecipeStep.Format,
                _ => RecipeStep.JobAndFiles,
            };
        }

        // The questions of a step, in their order.
        // step: the step.
        public static IEnumerable<RecipeQuestion> QuestionsOf(RecipeStep step)
        {
            return AllQuestions.Where(question => StepOf(question) == step);
        }

        // The questions of the group of a question, in their order.
        // question: the question.
        public static IEnumerable<RecipeQuestion> GroupOf(RecipeQuestion question)
        {
            static int CountBeginnings(RecipeQuestion upTo) => beginningsOfGroups.Count(beginning => beginning <= upTo);
            return QuestionsOf(StepOf(question)).Where(other => CountBeginnings(other) == CountBeginnings(question));
        }

        // The route of a recipe, or null when there is no such route here.
        // recipe: the recipe.
        public PrintRoute FindRoute(Recipe recipe)
        {
            return Array.Find(combinations, combination => combination.Route.IsOf(recipe.Content, recipe.Destination, recipe.Format))?.Route;
        }

        // Has a question to do with the content, the destination and the format of a recipe?
        // recipe: the recipe, whose route there is here.
        // question: the question.
        public bool Concerns(Recipe recipe, RecipeQuestion question)
        {
            switch (question) {
                case RecipeQuestion.Content:
                case RecipeQuestion.Destination:
                case RecipeQuestion.Format:
                    return true;
                case RecipeQuestion.Courses:
                    return FindRoute(recipe).Template.CourseChoices.HasFlag(CourseChoices.Selection);
                case RecipeQuestion.DescriptionCopies:
                case RecipeQuestion.DescriptionAppearance:
                    return recipe.Content == PrintContent.Descriptions;
                case RecipeQuestion.PunchCardCopies:
                case RecipeQuestion.PunchCardAppearance:
                    return recipe.Content == PrintContent.PunchCards;
                case RecipeQuestion.PartsOfMap:
                case RecipeQuestion.Medium:
                case RecipeQuestion.MapColors:
                case RecipeQuestion.Colorants:
                case RecipeQuestion.Rasterizing:
                    return recipe.Content == PrintContent.CourseMaps;
                case RecipeQuestion.Shades:
                    return recipe.Content == PrintContent.CourseMaps && recipe.Look.MapColors == PresentationMapColors.IofColors;
                case RecipeQuestion.DepthReduction:
                    return recipe.Content == PrintContent.CourseMaps && recipe.Look.Rasterizer == PresentationRasterizer.NotPurplePen;
                case RecipeQuestion.TargetDevice:
                    return recipe.Content == PrintContent.CourseMaps && recipe.Look.HasTargetDevice;
                default:
                    return runner.TakesSettings(FindRoute(recipe), question);
            }
        }

        // The main question whose answer a question refines in a recipe, or the question itself when it is a main question. Returns null when the
        // group of the question does not concern the recipe.
        // recipe: the recipe, whose route there is here.
        // question: the question.
        public RecipeQuestion? FindMainQuestion(Recipe recipe, RecipeQuestion question)
        {
            return GroupOf(question).Where(other => Concerns(recipe, other)).Select(other => (RecipeQuestion?)other).FirstOrDefault();
        }

        // The recipe after the user has told whether the application asks a question at the run. The questions that refine the answer to a main
        // question follow it.
        // recipe: the recipe, whose route there is here.
        // question: the question.
        // isAsked: whether the application asks the question.
        public Recipe Ask(Recipe recipe, RecipeQuestion question, bool isAsked)
        {
            return FindFollowers(recipe, question).Aggregate(recipe.Ask(question, isAsked), (asking, follower) => asking.Ask(follower, isAsked));
        }

        // The questions that follow a question when the user tells whether the application asks it: the others of its group for a main question.
        // recipe: the recipe, whose route there is here.
        // question: the question.
        public IEnumerable<RecipeQuestion> FindFollowers(Recipe recipe, RecipeQuestion question)
        {
            return (question == FindMainQuestion(recipe, question)) ? GroupOf(question).Where(other => other != question) : Enumerable.Empty<RecipeQuestion>();
        }

        // What the application does with a question of a recipe at the run.
        // recipe: the recipe, whose route there is here.
        // question: the question.
        public RecipeQuestionState GetState(Recipe recipe, RecipeQuestion question)
        {
            if (!Concerns(recipe, question))
                return RecipeQuestionState.NotConcerned;
            if (!recipe.Asks(question))
                return RecipeQuestionState.Decided;

            // Nothing limits the answers to the refining questions, but the pages of some maps cannot be divided.
            bool hasSeveralAnswers = (question == RecipeQuestion.LargePrintArea) ? runner.CanDividePrintAreas : (recipe.GetValue(question) == null || HasSeveralValues(recipe, question));
            return hasSeveralAnswers ? RecipeQuestionState.Asked : RecipeQuestionState.Follows;
        }

        // What the application does with a step of a recipe at the run: the first of the states of its questions.
        // recipe: the recipe, whose route there is here.
        // step: the step.
        public RecipeQuestionState GetState(Recipe recipe, RecipeStep step)
        {
            return QuestionsOf(step).Min(question => GetState(recipe, question));
        }

        // Do the other answers leave a question several values?
        // recipe: the recipe, whose route there is here.
        // question: a question whose answer limits others (Recipe.GetValue).
        public bool HasSeveralValues(Recipe recipe, RecipeQuestion question)
        {
            return FindValues(recipe, question).Count(value => value.IsPossible) > 1;
        }

        // The values that the answer to a question can have in a recipe, in the order in which the user sees them, each with the question that
        // prevents it. The formats are those of the content at the destination.
        // recipe: the recipe, whose route there is here.
        // question: a question whose answer limits others (Recipe.GetValue).
        public IReadOnlyList<RecipeQuestionValue> FindValues(Recipe recipe, RecipeQuestion question)
        {
            Combination[] all = (question == RecipeQuestion.Format) ? Select(Select(combinations, RecipeQuestion.Content, recipe), RecipeQuestion.Destination, recipe) : combinations;
            RecipeQuestion[] limiting = preventingQuestions.Intersect(FindLimitingQuestions(recipe, question)).ToArray();
            return all.Select(combination => combination.Recipe).DistinctBy(candidate => candidate.GetValue(question))
                .Select(candidate => new RecipeQuestionValue(candidate.GetValue(question), FindPreventingQuestion(Select(all, question, candidate), limiting, recipe))).ToArray();
        }

        // The formats in which the content of a recipe can go to a destination, as the answers that limit the destination leave them.
        // recipe: the recipe, whose route there is here.
        // destination: the destination.
        public IReadOnlyList<PrintFormat> FindFormats(Recipe recipe, PrintDestination destination)
        {
            Recipe atDestination = recipe.WithValue(RecipeQuestion.Destination, destination.Id);
            return FindLimitingQuestions(recipe, RecipeQuestion.Destination).Append(RecipeQuestion.Destination).Aggregate(combinations, (left, question) => Select(left, question, atDestination))
                .Select(combination => combination.Route.Format).Distinct().ToArray();
        }

        // Find the question that prevents a value: the first one after which no combination is left. Returns null when the recipe can have the value.
        // withValue: the combinations that have the value.
        // limiting: the questions that limit that of the value.
        // recipe: the recipe, which has their answers.
        private static RecipeQuestion? FindPreventingQuestion(Combination[] withValue, IEnumerable<RecipeQuestion> limiting, Recipe recipe)
        {
            foreach (RecipeQuestion question in limiting) {
                withValue = Select(withValue, question, recipe);
                if (withValue.Length == 0)
                    return question;
            }
            return null;
        }

        // The recipe after a choice of the user. A value that does not go with the choice becomes the first possible one of its question. The
        // questions that limit the one of the choice keep their values.
        // recipe: the recipe before the choice, whose route there is here.
        // question: the question to which the choice is an answer.
        // chosen: the recipe with the choice.
        public RecipeChange Choose(Recipe recipe, RecipeQuestion question, Recipe chosen)
        {
            return Settle(chosen, FindLimitingQuestions(recipe, question).Append(question).Union(limitingQuestions));
        }

        // The recipe as it can run here. A destination or a format that there is not here becomes the first possible one, and the application
        // asks it at the run. So does a target device that there is not here, which becomes the default device.
        // recipe: the recipe.
        public Recipe Adapt(Recipe recipe)
        {
            RecipeChange change = Settle(recipe, limitingQuestions);
            Recipe adapted = change.MovedQuestions.Aggregate(change.Recipe, (moved, question) => Ask(moved, question, true));
            RouteSettings settings = adapted.RouteSettings;
            if (DeviceProfiles.Find(settings.TargetDevice) != null)
                return adapted;

            settings.TargetDevice = DeviceProfiles.DefaultId;
            adapted = adapted with { RouteSettings = settings };
            return Concerns(adapted, RecipeQuestion.TargetDevice) ? adapted.Ask(RecipeQuestion.TargetDevice, true) : adapted;
        }

        // Make the values of a recipe go together. Each question in turn keeps its value when it goes with those of the questions before it, and
        // has otherwise the first possible one.
        // recipe: the recipe.
        // questions: all the questions that limit each other, first those that keep their values.
        private RecipeChange Settle(Recipe recipe, IEnumerable<RecipeQuestion> questions)
        {
            Combination[] left = combinations;
            foreach (RecipeQuestion question in questions) {
                Combination[] withValue = Select(left, question, recipe);
                left = (withValue.Length > 0) ? withValue : Select(left, question, left[0].Recipe);
            }

            Recipe values = left[0].Recipe;
            return new RecipeChange(limitingQuestions.Aggregate(recipe, (settled, question) => settled.WithValue(question, values.GetValue(question))),
                                    limitingQuestions.Where(question => !Equals(values.GetValue(question), recipe.GetValue(question))).ToArray());
        }

        // The questions whose answers limit that to a question. The choices that have nothing to do with the content and the destination limit only
        // each other.
        // recipe: the recipe.
        // question: the question.
        private IEnumerable<RecipeQuestion> FindLimitingQuestions(Recipe recipe, RecipeQuestion question)
        {
            bool isConcerned = Concerns(recipe, question);
            return limitingQuestions.Where(other => other != question && ((recipe.Asks(question) && !recipe.Asks(other)) || (other < question && Concerns(recipe, other) == isConcerned)));
        }

        // Select the combinations in which a question has the same value as in a recipe.
        private static Combination[] Select(Combination[] combinations, RecipeQuestion question, Recipe recipe)
        {
            object value = recipe.GetValue(question);
            return combinations.Where(combination => Equals(combination.Recipe.GetValue(question), value)).ToArray();
        }

        // A look on a route, as the recipe that has their values.
        private sealed record Combination(Recipe Recipe, PrintRoute Route);
    }

    // What comes of a choice of the user in a recipe.
    public sealed class RecipeChange
    {
        internal RecipeChange(Recipe recipe, IReadOnlyList<RecipeQuestion> movedQuestions)
        {
            Recipe = recipe;
            MovedQuestions = movedQuestions;
        }

        public Recipe Recipe { get; }

        // The questions whose values did not go with the choice, and which now have other ones.
        public IReadOnlyList<RecipeQuestion> MovedQuestions { get; }
    }
}
