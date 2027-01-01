using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen
{
    // The questions of a recipe in their steps, and how their answers limit each other. The rules are those of the presentations
    // (MapPresentation.IsPossible) and of the routes (PrintRoute.Takes and TakesSelectedCourses), and this class tries the combinations of the values
    // with them. An answer limits those to the questions after it. A question that is asked is limited also by the decided ones after it, as an answer
    // changes no decided value. The number of the files limits nothing, and the format limits it (PrintRoute.FileDivisions).
    public sealed class RecipeSteps
    {
        // The questions whose answers limit each other, in their order (Recipe.GetValue).
        private static readonly RecipeQuestion[] limitingQuestions = {
            RecipeQuestion.Content, RecipeQuestion.Courses, RecipeQuestion.PresentationDevice, RecipeQuestion.Connection, RecipeQuestion.Format,
            RecipeQuestion.Medium, RecipeQuestion.MapColors, RecipeQuestion.Colorants, RecipeQuestion.Rasterizing,
        };

        // The questions that begin another group in their step.
        private static readonly RecipeQuestion[] beginningsOfGroups = { RecipeQuestion.Connection };

        private readonly PrintAndExportRunner runner;

        // The combinations of the answers that a recipe can have, in the order in which the user sees the answers.
        private readonly Combination[] combinations;

        // runner: the prints and the exports, which have the routes.
        public RecipeSteps(PrintAndExportRunner runner)
        {
            this.runner = runner;
            MapPresentation[] looks = (from medium in Enum.GetValues<PresentationMedium>()
                                       from mapColors in Enum.GetValues<PresentationMapColors>()
                                       from colorants in Enum.GetValues<PresentationColorants>()
                                       from rasterizer in Enum.GetValues<PresentationRasterizer>()
                                       let look = new MapPresentation { Medium = medium, MapColors = mapColors, Colorants = colorants, Rasterizer = rasterizer }
                                       where look.IsPossible
                                       select look).ToArray();
            combinations = (from content in Enum.GetValues<PrintContent>()
                            from courses in Enum.GetValues<CourseRange>()
                            from device in Enum.GetValues<PresentationDevice>()
                            from route in runner.FindRoutes(content)
                            where courses == CourseRange.AllCourses || route.TakesSelectedCourses
                            from look in route.DrawsPresentation ? looks : new MapPresentation[] { null }
                            where route.Takes(device, look)
                            select new Combination(content, courses, device, route.Connection, route.Format, look?.Medium, look?.MapColors, look?.Colorants, look?.Rasterizer)).ToArray();
        }

        // The steps in their order.
        public static IReadOnlyList<RecipeStep> All { get; } = Enum.GetValues<RecipeStep>();

        // The questions in their order.
        public static IReadOnlyList<RecipeQuestion> AllQuestions { get; } = Enum.GetValues<RecipeQuestion>();

        // How much a change of the answer to each limiting question weighs because it is a main question, and because of its place.
        private static readonly (int AsMainQuestion, int ByPlace)[] weights =
            limitingQuestions.Select((question, i) => ((question == GroupOf(question).First()) ? 1 : 0, 1 << limitingQuestions.Length - i)).ToArray();

        // The step to which a question belongs.
        // question: the question.
        public static RecipeStep StepOf(RecipeQuestion question)
        {
            return question switch {
                < RecipeQuestion.PresentationDevice => RecipeStep.Content,
                < RecipeQuestion.Format => RecipeStep.Destination,
                < RecipeQuestion.Medium => RecipeStep.Format,
                RecipeQuestion.Medium => RecipeStep.Medium,
                RecipeQuestion.MapColors or RecipeQuestion.Shades => RecipeStep.MapColors,
                RecipeQuestion.Colorants => RecipeStep.Colorants,
                RecipeQuestion.Rasterizing => RecipeStep.Rasterizing,
                RecipeQuestion.DepthReduction => RecipeStep.DepthReduction,
                _ => RecipeStep.Page,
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
            PrintRoute route = PrintRoute.Find(recipe.Content, recipe.Connection, recipe.Format);
            return (route != null && runner.Connections.Contains(route.Connection)) ? route : null;
        }

        // Has a question to do with the content, the presentation device, the connection and the format of a recipe?
        // recipe: the recipe, whose route there is here.
        // question: the question.
        public bool Concerns(Recipe recipe, RecipeQuestion question)
        {
            switch (question) {
                case RecipeQuestion.Content:
                case RecipeQuestion.Courses:
                case RecipeQuestion.PresentationDevice:
                case RecipeQuestion.Connection:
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
                    return recipe.Content == PrintContent.CourseMaps && recipe.PresentationDevice == PresentationDevice.Printer;
                case RecipeQuestion.FileDivision:
                    return FindRoute(recipe).FileDivisions.Count > 0;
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
        // of the nearest combination that has it. The formats, and the numbers of the files, are those of the content by the connection. A question that
        // does not concern the recipe has no values.
        // recipe: the recipe, whose route there is here.
        // question: a question that has a value (Recipe.GetValue).
        public IReadOnlyList<RecipeQuestionValue> FindValues(Recipe recipe, RecipeQuestion question)
        {
            if (!Concerns(recipe, question))
                return Array.Empty<RecipeQuestionValue>();
            if (question == RecipeQuestion.FileDivision)
                return FindFileDivisions(recipe);

            IEnumerable<Combination> all = (question == RecipeQuestion.Format) ? Keep(combinations, recipe, RecipeQuestion.Content, RecipeQuestion.Connection) : combinations;
            RecipeQuestion[] limiting = FindLimitingQuestions(recipe, question).ToArray();
            return all.Where(combination => combination.GetAnswer(question) != null).GroupBy(combination => combination.GetAnswer(question)).Select(withValue => {
                Recipe withContent = (question == RecipeQuestion.PresentationDevice) ? WithContentOfDevice(recipe, recipe.WithValue(question, withValue.Key)) : recipe;
                (RecipeQuestion[] changed, Combination[] nearest) = FindNearest(withValue, recipe, withContent, limiting);
                bool hasContentOfDevice = changed.Contains(RecipeQuestion.PresentationDevice) && IsContentOfDevice(recipe);
                return new RecipeQuestionValue(withValue.Key, changed.Where(other => other != RecipeQuestion.Content || !hasContentOfDevice).Select(other =>
                    new RecipeCondition(other, nearest.Select(combination => combination.GetAnswer(other)).Distinct().ToArray(), IsOfLaterQuestion: other > question)).ToArray());
            }).ToArray();
        }

        // The numbers of the files that the formats of the content allow. The condition of each is that the format is one that allows it.
        // recipe: the recipe, whose courses go into files.
        private IReadOnlyList<RecipeQuestionValue> FindFileDivisions(Recipe recipe)
        {
            PrintRoute[] routes = Keep(combinations, recipe, limitingQuestions.Where(other => other < RecipeQuestion.FileDivision).ToArray())
                .Select(combination => combination.GetAnswer(RecipeQuestion.Format)).Distinct().Select(format => PrintRoute.Find(recipe.Content, recipe.Connection, (PrintFormat)format)).ToArray();
            return PrintRoute.AllFileDivisions.Select(division => (division, formats: routes.Where(route => route.FileDivisions.Contains(division)).Select(route => (object)route.Format).ToArray()))
                .Where(allowed => allowed.formats.Length > 0)
                .Select(allowed => new RecipeQuestionValue(allowed.division, allowed.formats.Contains(recipe.Format) ? Array.Empty<RecipeCondition>()
                                                                                 : new[] { new RecipeCondition(RecipeQuestion.Format, allowed.formats, IsOfLaterQuestion: false) })).ToArray();
        }

        // The recipe after a choice of the user. As few of the other answers as possible change with the choice, and those that limit it stay as
        // they are. A choice that they do not allow is not made, nor that of a look for a content that has none.
        // recipe: the recipe before the choice, whose route there is here.
        // question: the question to which the choice is an answer.
        // chosen: the recipe with the choice.
        public RecipeChange Choose(Recipe recipe, RecipeQuestion question, Recipe chosen)
        {
            Recipe withContent = (question == RecipeQuestion.PresentationDevice) ? WithContentOfDevice(recipe, chosen) : chosen;
            Combination[] withChoice = Keep(combinations, withContent, FindLimitingQuestions(recipe, question).Append(question).ToArray());
            if (withChoice.Length == 0 || (limitingQuestions.Contains(question) && !Concerns(recipe, question)))
                return new RecipeChange(recipe, Array.Empty<RecipeQuestion>());

            Recipe moved = MoveToNearest(recipe, withContent, withChoice);
            return new RecipeChange(moved, AllQuestions.Where(other => other != question && !Equals(moved.GetValue(other), recipe.GetValue(other)) && Concerns(moved, other)).ToArray());
        }

        // Does a choice of the device tell the content of a recipe? The courses go to a presentation device as maps and to another program as data, so the
        // choice changes the one into the other, unless the application asks the device of a content that the recipe has decided.
        // recipe: the recipe before the choice.
        private static bool IsContentOfDevice(Recipe recipe)
        {
            return recipe.Content is PrintContent.CourseMaps or PrintContent.CourseData && (!recipe.Asks(RecipeQuestion.PresentationDevice) || recipe.Asks(RecipeQuestion.Content));
        }

        // The recipe with the content that goes with a choice of the device.
        // recipe: the recipe before the choice.
        // chosen: the recipe with the choice.
        private static Recipe WithContentOfDevice(Recipe recipe, Recipe chosen)
        {
            if (!IsContentOfDevice(recipe))
                return chosen;
            return chosen.WithValue(RecipeQuestion.Content, (chosen.PresentationDevice == PresentationDevice.None) ? PrintContent.CourseData : PrintContent.CourseMaps);
        }

        // The recipe as it can run here. Each answer in turn stays when it goes with those before it. The others become the nearest possible ones, and the
        // application asks them at the run, and the format with them. A target device that there is not here becomes the default device, which the
        // application asks too.
        // recipe: the recipe.
        // keepsLook: whether the look stays when it does not go with the connection or the format. If not, it gives way to them.
        public Recipe Adapt(Recipe recipe, bool keepsLook = false)
        {
            Combination[] left = combinations;
            foreach (RecipeQuestion question in limitingQuestions.OrderBy(question => keepsLook && question < RecipeQuestion.Medium && question > RecipeQuestion.Courses)) {
                Combination[] withAnswer = Keep(left, recipe, question);
                left = (withAnswer.Length > 0) ? withAnswer : left;
            }

            Recipe adapted = MoveToNearest(recipe, recipe, left);
            RecipeQuestion[] movedQuestions = limitingQuestions.Where(question => !adapted.GetValue(question).Equals(recipe.GetValue(question))).ToArray();
            if (movedQuestions.Length > 0)
                adapted = movedQuestions.Append(RecipeQuestion.Format).Aggregate(adapted, (asking, question) => Ask(asking, question, true));
            RouteSettings settings = adapted.RouteSettings;
            if (DeviceProfiles.Find(settings.TargetDevice) != null)
                return adapted;

            settings.TargetDevice = DeviceProfiles.DefaultId;
            adapted = adapted with { RouteSettings = settings };
            return Concerns(adapted, RecipeQuestion.TargetDevice) ? adapted.Ask(RecipeQuestion.TargetDevice, true) : adapted;
        }

        // The questions whose answers limit that to a question. The courses that the user selects are always an answer at the run, whether or not the
        // recipe has decided to take all of them.
        // recipe: the recipe.
        // question: the question.
        private static IEnumerable<RecipeQuestion> FindLimitingQuestions(Recipe recipe, RecipeQuestion question)
        {
            bool isAnswered = recipe.Asks(question) || question == RecipeQuestion.Courses;
            return limitingQuestions.Where(other => other != question && (other < question || (isAnswered && !recipe.Asks(other))));
        }

        // The combinations that can have the same answers to some questions as a recipe. A question that has no value leaves them all.
        private static Combination[] Keep(Combination[] combinations, Recipe recipe, params RecipeQuestion[] questions)
        {
            return questions.Intersect(limitingQuestions).Aggregate(combinations, (left, question) => {
                object value = recipe.GetValue(question);
                return left.Where(combination => combination.GoesWith(question, value)).ToArray();
            });
        }

        // The recipe with the answers of the nearest combination.
        // before: the recipe before the change, which tells what concerned it.
        // recipe: the recipe.
        // candidates: the combinations among which it is, of which there is at least one.
        private Recipe MoveToNearest(Recipe before, Recipe recipe, IEnumerable<Combination> candidates)
        {
            Combination nearest = FindNearest(candidates, before, recipe, limitingQuestions).Nearest[0];
            return limitingQuestions.Aggregate(recipe, (moved, question) => nearest.GoesWith(question, moved.GetValue(question)) ? moved : moved.WithValue(question, nearest.GetAnswer(question)));
        }

        // Find the combinations that are the nearest to a recipe: those in which the fewest questions have another answer. First the content stays. Then as
        // few as possible of the answers that concerned the recipe change, and rather those that refine the answers to main questions. Then as few as possible
        // of the others change, and at last the later ones rather than the earlier ones, as an answer limits those after it.
        // candidates: the combinations among which they are, of which there is at least one.
        // before: the recipe before the change, which tells what concerned it.
        // recipe: the recipe.
        // questions: the questions whose answers count.
        // returns: the questions that have another answer, and the combinations in which these questions have one, in their order.
        private (RecipeQuestion[] Changed, Combination[] Nearest) FindNearest(IEnumerable<Combination> candidates, Recipe before, Recipe recipe, IReadOnlyCollection<RecipeQuestion> questions)
        {
            (int Index, object Value, bool IsConcerned)[] answers = questions.Select(question => (Array.IndexOf(limitingQuestions, question), recipe.GetValue(question), Concerns(before, question))).ToArray();
            (bool, int, int, int, int) Weigh(Combination candidate)
            {
                (bool Content, int Concerned, int Main, int All, int ByPlace) weight = default;
                foreach ((int index, object value, bool isConcerned) in answers) {
                    if (candidate.GoesWith(index, value))
                        continue;
                    weight.Content |= index == 0;
                    weight.All += 1;
                    weight.ByPlace += weights[index].ByPlace;
                    if (isConcerned) {
                        weight.Concerned += 1;
                        weight.Main += weights[index].AsMainQuestion;
                    }
                }
                return weight;
            }

            // The places tell which questions have another answer, so the nearest combinations have the same weight.
            Combination[] nearest = candidates.GroupBy(Weigh).MinBy(alike => alike.Key).ToArray();
            return (answers.Where(answer => !nearest[0].GoesWith(answer.Index, answer.Value)).Select(answer => limitingQuestions[answer.Index]).ToArray(), nearest);
        }

        // Answers that go together.
        private sealed class Combination
        {
            private readonly object[] answers;

            // answers: the answers, in the order of the limiting questions. That to a question which has nothing to do with the others is null.
            public Combination(params object[] answers)
            {
                this.answers = answers;
            }

            public object GetAnswer(RecipeQuestion question)
            {
                return answers[Array.IndexOf(limitingQuestions, question)];
            }

            // Can a value be the answer to a question?
            // question: the question.
            // value: the value.
            public bool GoesWith(RecipeQuestion question, object value)
            {
                return GoesWith(Array.IndexOf(limitingQuestions, question), value);
            }

            // index: the index of the question among the limiting ones.
            public bool GoesWith(int index, object value)
            {
                return answers[index] == null || answers[index].Equals(value);
            }
        }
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
