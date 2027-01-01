// RecipeQuestionTests.cs
//
// Tests of the questions of the recipe panel and of their flags, which tell whether the application asks them each time.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Presses the flags of the questions as the user does, runs the recipe, and reads which questions the panel then has.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class RecipeQuestionTests : RecipePanelTestBase
    {
        /// <summary>Each content with each of its formats.</summary>
        public static IEnumerable<object[]> ContentsAndFormats => RouteCase.All.Select(route => (route.Start.Content, route.Format)).Distinct().Select(route => new object[] { route.Content, route.Format });

        /// <summary>The panel has each question once, in its step.</summary>
        [Test]
        public void EachQuestionIsInItsStep()
        {
            foreach (RecipeStepViewModel step in Panel.Steps)
                Assert.That(step.Questions.Select(question => question.Question), Is.EqualTo(RecipeSteps.QuestionsOf(step.Step)), step.Step.ToString());
        }

        /// <summary>
        /// The user presses the flag of each question in turn, in a recipe that has decided all its questions and in one that asks them all, and runs the
        /// recipe. The panel then has exactly the questions with a question mark. The flag of a main question takes the others of its group along, and that
        /// of another question changes alone. The next press makes the recipe as it was.
        /// </summary>
        /// <param name="content">The content of the recipe.</param>
        /// <param name="format">Its format.</param>
        [TestCaseSource(nameof(ContentsAndFormats))]
        public async Task PanelAsksTheQuestionsWithAQuestionMark(PrintContent content, PrintFormat format)
        {
            foreach (bool isAskedAtFirst in new[] { false, true }) {
                // The confirmation keeps a recipe that asks nothing from running at once.
                SelectRecipe(content, format, isAskedAtFirst ? RecipeSteps.AllQuestions : Array.Empty<RecipeQuestion>(), asksConfirmation: true);
                Panel.EditCommand.Execute(null);
                RecipeQuestionViewModel[] all = Panel.Steps.SelectMany(step => step.Questions).Where(question => question.IsConcerned).ToArray();
                foreach (RecipeQuestionViewModel question in all) {
                    question.IsAsked = !isAskedAtFirst;
                    IEnumerable<RecipeQuestion> changed = question.IsMain ? RecipeSteps.GroupOf(question.Question) : new[] { question.Question };
                    Assert.That(RecipeSteps.AllQuestions.Where(other => Panel.Recipe.Asks(other) != isAskedAtFirst), Is.EqualTo(changed), question.Question.ToString());
                    await AssertRunAsksTheQuestionMarksAsync(question.Question.ToString());

                    question.IsAsked = isAskedAtFirst;
                    Assert.That(IsChanged, Is.False, question.Question.ToString());
                    await AssertRunAsksTheQuestionMarksAsync(question.Question + " again");
                }
            }

            async Task AssertRunAsksTheQuestionMarksAsync(string message)
            {
                RecipeQuestion[] marked = Panel.Steps.SelectMany(step => step.Questions).Where(question => question.State == RecipeQuestionState.Asked).Select(question => question.Question).ToArray();
                Assert.That(Panel.Steps.Where(step => step.IsAsked).Select(step => step.Step), Is.EqualTo(marked.Select(RecipeSteps.StepOf).Distinct()), message);
                await Window.RunRecipeCommand.ExecuteAsync(null);
                Assert.That((Panel.IsAsking, Panel.ShowsAllSteps, Panel.ShownSteps.Last()), Is.EqualTo((true, false, (RecipePanelStepViewModel)Panel.ConfirmationStep)), message);
                Assert.That(ShownQuestions, Is.EqualTo(marked), message);
                Panel.EditCommand.Execute(null);
            }
        }

        /// <summary>
        /// The flag of a question that refines another one follows that of the main question until the user presses its own. The next press of the main
        /// question takes all of them along. The saved flags are the same after the application restarts.
        /// </summary>
        [Test]
        public void FlagFollowsTheMainQuestionUntilTheUserPressesIt()
        {
            SelectRecipe(PrintContent.CoursesAndMap, PrintFormat.Pdf, Array.Empty<RecipeQuestion>());
            Panel.EditCommand.Execute(null);
            AssertFlags("Content+ (Courses+) (CourseDrawing+)");
            Press(RecipeQuestion.Courses, "Content+ Courses? (CourseDrawing+)");
            Press(RecipeQuestion.Content, "Content? (Courses?) (CourseDrawing?)");
            Press(RecipeQuestion.CourseDrawing, "Content? (Courses?) CourseDrawing+");
            Panel.SaveCommand.Execute(null);

            openEvent.RestartUserSettings();
            RecipePanelViewModel restarted = new RecipePanelViewModel(openEvent.Controller, openEvent.Printing, openEvent.CreateRunner(), OpenEvent.Recipes, () => null);
            restarted.Selection.Select(Saved("user:" + Name));
            restarted.EditCommand.Execute(null);
            Assert.That(DescribeFlags(restarted.ContentStep), Is.EqualTo("Content? (Courses?) CourseDrawing+"));
            Assert.That(restarted.Recipe.AskedQuestions, Is.EqualTo(RecipeSteps.QuestionsOf(RecipeStep.Content).Except(new[] { RecipeQuestion.CourseDrawing })));

            Press(RecipeQuestion.Content, "Content+ (Courses+) (CourseDrawing+)");
            Panel.ContentStep.HasSelectedCourses = true;
            AssertFlags("Content+ Courses! (CourseDrawing+)");
            Press(RecipeQuestion.Content, "Content? Courses! (CourseDrawing?)");

            void Press(RecipeQuestion question, string flags)
            {
                Question(question).IsAsked = !Question(question).IsAsked;
                AssertFlags(flags);
            }

            void AssertFlags(string flags) => Assert.That(DescribeFlags(Panel.ContentStep), Is.EqualTo(flags));

        }

        /// <summary>
        /// The step Destination has two main questions, each with its flag: the presentation device, and the connection to it. The flag of the model follows
        /// that of the device, and those of the files follow that of the connection.
        /// </summary>
        [Test]
        public void DeviceAndConnectionHaveFlagsOfTheirOwn()
        {
            SelectRecipe(PrintContent.CoursesAndMap, PrintFormat.Pdf, Array.Empty<RecipeQuestion>());
            Panel.EditCommand.Execute(null);
            Assert.That(DescribeFlags(Step(RecipeStep.Destination)), Is.EqualTo("PresentationDevice+ (TargetDevice+) Connection+ (Folder+) (FileDivision+) (FileNames+)"));
            Press(RecipeQuestion.Connection, "PresentationDevice+ (TargetDevice+) Connection? (Folder?) (FileDivision?) (FileNames?)");
            Press(RecipeQuestion.TargetDevice, "PresentationDevice+ TargetDevice? Connection? (Folder?) (FileDivision?) (FileNames?)");
            Press(RecipeQuestion.FileDivision, "PresentationDevice+ TargetDevice? Connection? (Folder?) FileDivision+ (FileNames?)");
            Press(RecipeQuestion.PresentationDevice, "PresentationDevice? (TargetDevice?) Connection? (Folder?) FileDivision+ (FileNames?)");
            Press(RecipeQuestion.Connection, "PresentationDevice? (TargetDevice?) Connection+ (Folder+) (FileDivision+) (FileNames+)");

            void Press(RecipeQuestion question, string flags)
            {
                Question(question).IsAsked = !Question(question).IsAsked;
                Assert.That(DescribeFlags(Step(RecipeStep.Destination)), Is.EqualTo(flags));
            }
        }

        // Describes the flags of a step: + for a decided question, ? for an asked one and ! for an answer of the event. A flag that follows that of a
        // main question is in parentheses.
        private static string DescribeFlags(RecipeStepViewModel step)
        {
            return string.Join(" ", step.Questions.Where(question => question.IsShown).Select(question => {
                string flag = question.Question + (!question.CanChangeFlag ? "!" : question.IsAsked ? "?" : "+");
                return question.FollowsMainQuestion ? "(" + flag + ")" : flag;
            }));
        }

        /// <summary>
        /// A recipe that has decided its content asks only the courses. The list of the steps tells what it asks before what it has decided, and the
        /// answer is no change of the recipe.
        /// </summary>
        [Test]
        public async Task ContentIsDecidedAndOnlyTheCoursesAreAsked()
        {
            SelectRecipe(PrintContent.CoursesAndMap, PrintFormat.Svg, Array.Empty<RecipeQuestion>());
            Panel.EditCommand.Execute(null);
            Panel.ContentStep.MapPart.IsIncluded = false;
            Panel.ContentStep.CoursesQuestion.IsAsked = true;
            Panel.SaveCommand.Execute(null);
            Assert.That(Panel.ContentStep.Summary.Select(text => text.ToString()), Is.EqualTo(new[] { "Recipe_questionsAreAsked(RecipeQuestion_Courses)", "PrintAndExport_content_Courses" }));
            Assert.That(Panel.Steps.Where(step => step.IsConcerned).Select(step => step.IsAsked), Is.EqualTo(Panel.Steps.Where(step => step.IsConcerned).Select(step => step == Panel.ContentStep)));

            await Window.RunRecipeCommand.ExecuteAsync(null);
            Assert.That((Panel.ShownSteps.Single(), Panel.ContentStep.ContentQuestion.IsShown, Panel.ContentStep.CourseDrawingQuestion.IsShown), Is.EqualTo(((RecipePanelStepViewModel)Panel.ContentStep, false, false)));
            Assert.That(ShownQuestions, Is.EqualTo(new[] { RecipeQuestion.Courses }));
            Assert.That(Panel.ContentStep.Summary, Is.EqualTo(new[] { Panel.ContentStep.AllCoursesChoice }));
            Panel.ContentStep.HasSelectedCourses = true;
            Panel.ContentStep.SelectCourses(new[] { openEvent.FindCourse("Course 1") }, new Dictionary<Id<Course>, VariationChoices>());
            await Panel.RunCommand.ExecuteAsync(null);
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] { "Course 1.svg" }));
            Assert.That((Panel.IsShown, IsChanged), Is.EqualTo((false, false)));
        }

        /// <summary>
        /// The user decides a question during a run with its flag. It stays in sight, the run goes on with the answer, and the decision is a change of the
        /// recipe, which the user can save. The next run does not ask the question.
        /// </summary>
        [Test]
        public async Task QuestionThatTheUserDecidesDuringARunStaysInSight()
        {
            RecipeQuestion[] asked = { RecipeQuestion.Folder, RecipeQuestion.WaypointPrefix };
            SelectRecipe(PrintContent.Courses, PrintFormat.Gpx, asked);
            await Window.RunRecipeCommand.ExecuteAsync(null);
            Assert.That(ShownQuestions, Is.EqualTo(asked));
            Panel.FormatTab.FormatSettings.WaypointPrefix = "W";
            Assert.That((Panel.HasNameRow, IsChanged), Is.EqualTo((false, false)), "an answer changes nothing");
            Panel.FormatTab.FormatSettings.WaypointPrefixQuestion.IsAsked = false;
            Assert.That((Panel.HasNameRow, IsChanged, Panel.Recipe.Asks(RecipeQuestion.WaypointPrefix)), Is.EqualTo((true, true, false)));
            Assert.That(ShownQuestions, Is.EqualTo(asked));
            Panel.SaveCommand.Execute(null);
            Assert.That(ShownQuestions, Is.EqualTo(asked));
            await Panel.RunCommand.ExecuteAsync(null);
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] { "GRC.gpx" }));

            await Window.RunRecipeCommand.ExecuteAsync(null);
            Assert.That(ShownQuestions, Is.EqualTo(new[] { RecipeQuestion.Folder }));
            Assert.That(Saved("user:" + Name).RouteSettings.WaypointPrefix, Is.EqualTo("W"));
        }

        /// <summary>
        /// The tip of a flag tells what its symbol means and what a press does, and its name tells the question. When the other choices leave one answer,
        /// the question tells why the application does not ask it.
        /// </summary>
        [Test]
        public void FlagTellsWhatItMeans()
        {
            SelectRecipe(PrintContent.CoursesAndMap, PrintFormat.Raster, Array.Empty<RecipeQuestion>());
            Panel.EditCommand.Execute(null);
            RecipeQuestionViewModel courses = Panel.ContentStep.CoursesQuestion, format = Panel.FormatTab.FormatQuestion;
            Assert.That(courses.FlagName.ToString(), Is.EqualTo("Recipe_flag(RecipeQuestion_Courses)"));
            Assert.That((courses.State, courses.FlagTip.Key, courses.Note), Is.EqualTo((RecipeQuestionState.Decided, "Recipe_flag_Decided", (TextReference?)null)));
            courses.IsAsked = true;
            Assert.That((courses.State, courses.FlagTip.Key, courses.Note), Is.EqualTo((RecipeQuestionState.Asked, "Recipe_flag_Asked", (TextReference?)null)));
            format.IsAsked = true;
            Assert.That((format.State, format.IsAsked, format.FlagTip.Key, format.Note!.Key), Is.EqualTo((RecipeQuestionState.Follows, true, "Recipe_flag_Follows", "Recipe_questionFollows")), "the printer has one format");
        }
    }
}
