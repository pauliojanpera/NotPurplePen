using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen
{
    // The questions of a recipe in their steps, and how their answers limit each other. The rules are those of the presentations
    // (MapPresentation.IsPossible) and of the routes (RouteTemplate.CanDraw and CourseChoices), and this class tries the combinations of the
    // values with them. An answer limits those to the questions after it. A question that is asked is limited also by the decided ones after it,
    // as an answer changes no decided value.
    public sealed class RecipeSteps
    {
        // The questions whose answers limit each other, in their order (Recipe.GetValue).
        private static readonly RecipeQuestion[] limitingQuestions = {
            RecipeQuestion.Content, RecipeQuestion.Courses, RecipeQuestion.Medium, RecipeQuestion.MapColors, RecipeQuestion.Colorants, RecipeQuestion.Rasterizing, RecipeQuestion.Destination, RecipeQuestion.Format,
        };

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
                            from courses in Enum.GetValues<CourseRange>()
                            where courses == CourseRange.AllCourses || route.Template.TakesSelectedCourses
                            let recipe = new Recipe { Content = content, Look = look, Destination = route.Destination.Id, Format = route.Format }.WithValue(RecipeQuestion.Courses, courses)
                            select new Combination(limitingQuestions.ToDictionary(question => question, recipe.GetValue), route)).ToArray();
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
                case RecipeQuestion.Courses:
                case RecipeQuestion.Destination:
                case RecipeQuestion.Format:
                    return true;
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

            // Nothing limits the answers to the other questions, but the pages of some maps cannot be divided.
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

        // The values that the answer to a question can have, in the order in which the user sees them, each with its conditions: the other answers
        // of the nearest combination that has it. The formats are those of the content at the destination.
        // recipe: the recipe, whose route there is here.
        // question: a question whose answer limits others (Recipe.GetValue).
        public IReadOnlyList<RecipeQuestionValue> FindValues(Recipe recipe, RecipeQuestion question)
        {
            IEnumerable<Combination> all = (question == RecipeQuestion.Format) ? Keep(combinations, recipe, RecipeQuestion.Content, RecipeQuestion.Destination) : combinations;
            RecipeQuestion[] limiting = FindLimitingQuestions(recipe, question).ToArray();
            return all.GroupBy(combination => combination.Answers[question]).Select(withValue => {
                (RecipeQuestion[] changed, Combination[] nearest) = FindNearest(withValue, recipe, limiting);
                return new RecipeQuestionValue(withValue.Key, changed.Select(other =>
                    new RecipeCondition(other, nearest.Select(combination => combination.Answers[other]).Distinct().ToArray(), IsOfLaterQuestion: other > question)).ToArray());
            }).ToArray();
        }

        // The formats in which the content of a recipe can go to a destination, as the answers that limit the destination leave them.
        // recipe: the recipe, whose route there is here.
        // destination: the destination.
        public IReadOnlyList<PrintFormat> FindFormats(Recipe recipe, PrintDestination destination)
        {
            Recipe atDestination = recipe.WithValue(RecipeQuestion.Destination, destination.Id);
            return Keep(combinations, atDestination, FindLimitingQuestions(recipe, RecipeQuestion.Destination).Append(RecipeQuestion.Destination).ToArray())
                .Select(combination => combination.Route.Format).Distinct().ToArray();
        }

        // The recipe after a choice of the user. As few of the other answers as possible change with the choice, and those that limit it stay as
        // they are. A choice that they do not allow is not made.
        // recipe: the recipe before the choice, whose route there is here.
        // question: the question to which the choice is an answer.
        // chosen: the recipe with the choice.
        public RecipeChange Choose(Recipe recipe, RecipeQuestion question, Recipe chosen)
        {
            Combination[] withChoice = Keep(combinations, chosen, FindLimitingQuestions(recipe, question).Append(question).ToArray());
            return (withChoice.Length > 0) ? MoveToNearest(chosen, withChoice) : new RecipeChange(recipe, Array.Empty<RecipeQuestion>());
        }

        // The recipe as it can run here. Each answer in turn stays when it goes with those before it. A destination or a format that there is not
        // here becomes the nearest possible one, and the application asks it and the questions after it at the run. A target device that there is
        // not here becomes the default device, which the application asks too.
        // recipe: the recipe.
        public Recipe Adapt(Recipe recipe)
        {
            Combination[] left = combinations;
            foreach (RecipeQuestion question in limitingQuestions) {
                Combination[] withAnswer = Keep(left, recipe, question);
                left = (withAnswer.Length > 0) ? withAnswer : left;
            }

            RecipeChange change = MoveToNearest(recipe, left);
            Recipe adapted = limitingQuestions.SkipWhile(question => !change.MovedQuestions.Contains(question)).Aggregate(change.Recipe, (moved, question) => Ask(moved, question, true));
            RouteSettings settings = adapted.RouteSettings;
            if (DeviceProfiles.Find(settings.TargetDevice) != null)
                return adapted;

            settings.TargetDevice = DeviceProfiles.DefaultId;
            adapted = adapted with { RouteSettings = settings };
            return Concerns(adapted, RecipeQuestion.TargetDevice) ? adapted.Ask(RecipeQuestion.TargetDevice, true) : adapted;
        }

        // The questions whose answers limit that to a question. The choices that have nothing to do with the content and the destination limit only
        // each other. The courses that the user selects are always an answer at the run, whether or not the recipe has decided to take all of them.
        // recipe: the recipe.
        // question: the question.
        private IEnumerable<RecipeQuestion> FindLimitingQuestions(Recipe recipe, RecipeQuestion question)
        {
            bool isConcerned = Concerns(recipe, question), isAnswered = recipe.Asks(question) || question == RecipeQuestion.Courses;
            return limitingQuestions.Where(other => other != question && ((isAnswered && !recipe.Asks(other)) || (other < question && Concerns(recipe, other) == isConcerned)));
        }

        // The combinations that have the same answers to some questions as a recipe. A question whose answer limits nothing leaves them all.
        private static Combination[] Keep(Combination[] combinations, Recipe recipe, params RecipeQuestion[] questions)
        {
            return questions.Intersect(limitingQuestions).Aggregate(combinations, (left, question) => {
                object value = recipe.GetValue(question);
                return left.Where(combination => combination.Answers[question].Equals(value)).ToArray();
            });
        }

        // The recipe with the answers of the nearest combination.
        // recipe: the recipe.
        // candidates: the combinations among which it is, of which there is at least one.
        private static RecipeChange MoveToNearest(Recipe recipe, IEnumerable<Combination> candidates)
        {
            (RecipeQuestion[] changed, Combination[] nearest) = FindNearest(candidates, recipe, limitingQuestions);
            return new RecipeChange(changed.Aggregate(recipe, (moved, question) => moved.WithValue(question, nearest[0].Answers[question])), changed);
        }

        // Find the combinations that are the nearest to a recipe: those in which the fewest questions have another answer (Weigh).
        // candidates: the combinations among which they are, of which there is at least one.
        // recipe: the recipe.
        // questions: the questions whose answers count.
        // returns: the questions that have another answer, and the combinations in which these questions have one, in their order.
        private static (RecipeQuestion[] Changed, Combination[] Nearest) FindNearest(IEnumerable<Combination> candidates, Recipe recipe, IEnumerable<RecipeQuestion> questions)
        {
            (RecipeQuestion Question, object Value)[] answers = questions.Select(question => (question, recipe.GetValue(question))).ToArray();
            (RecipeQuestion[] Changed, Combination Combination)[] all = candidates.Select(candidate =>
                (answers.Where(answer => !candidate.Answers[answer.Question].Equals(answer.Value)).Select(answer => answer.Question).ToArray(), candidate)).ToArray();
            RecipeQuestion[] fewest = all.Select(one => one.Changed).MinBy(Weigh);
            return (fewest, all.Where(one => one.Changed.SequenceEqual(fewest)).Select(one => one.Combination).ToArray());
        }

        // How much the changes of the answers to some questions weigh: first whether the content is among them, then how many they are, then how many
        // of them are to main questions, and at last how early the questions are, as an answer limits those after it.
        // changed: the questions, in their order.
        private static (bool, int, int, int) Weigh(RecipeQuestion[] changed)
        {
            return (changed.Contains(RecipeQuestion.Content), changed.Length, changed.Count(question => question == GroupOf(question).First()),
                    changed.Sum(question => 1 << limitingQuestions.Length - Array.IndexOf(limitingQuestions, question)));
        }

        // A look on a route with all the courses or with selected ones: answers that go together, by their questions.
        private sealed record Combination(IReadOnlyDictionary<RecipeQuestion, object> Answers, PrintRoute Route);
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

        // The questions whose answers did not go with the choice, and which now have other ones.
        public IReadOnlyList<RecipeQuestion> MovedQuestions { get; }
    }
}
