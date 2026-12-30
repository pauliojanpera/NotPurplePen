// RecipeQuestionViewTests.cs
//
// Tests of the questions in the view of the recipe panel: their flags with the keyboard, for a screen reader and as symbols.

using System.Globalization;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using AvPurplePen.Views;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;
using PurplePen.ViewModels;

namespace AvPurplePen.Tests
{
    /// <summary>
    /// Shows the recipe panel in a window with the styles of the application, and uses the flags as the user does.
    /// </summary>
    [TestFixture]
    public class RecipeQuestionViewTests
    {
        private HeadlessUnitTestSession session = null!;

        /// <summary>Starts the application.</summary>
        [OneTimeSetUp]
        public void StartTheApplication()
        {
            session = HeadlessUnitTestSession.StartNew(typeof(TestApplication), AvaloniaTestIsolationLevel.PerAssembly);
        }

        /// <summary>Ends the application.</summary>
        [OneTimeTearDown]
        public void EndTheApplication()
        {
            session.Dispose();
        }

        /// <summary>
        /// The user goes to the flag of the courses with Tab, and changes it with Space and with Enter. The focus stays at the flag. A screen reader reads
        /// the name of the question, whether the application asks it, and what the symbol means and a press does.
        /// </summary>
        /// <param name="language">The language of the user interface.</param>
        /// <param name="name">The name of the flag.</param>
        /// <param name="decided">What the flag tells while the recipe has decided the question.</param>
        /// <param name="asked">What it tells while the application asks the question.</param>
        [TestCase("en", "courses: asked every time", "Decided. Press to ask this every time.", "Asked every time. Press to keep the answer in the recipe.")]
        [TestCase("fi", "radat: kysytään joka kerta", "Päätetty. Paina, jos tämä pitää kysyä joka kerta.", "Kysytään joka kerta. Paina, jos kaavan pitää muistaa vastaus.")]
        public Task FlagChangesWithTheKeyboard(string language, string name, string decided, string asked)
        {
            return RunAsync(language, (panel, window) => {
                ToggleButton flag = FindFlag(window, RecipeQuestion.Courses);
                AssertFlag(isAsked: false);
                PressUntil(window, PhysicalKey.Tab, flag);
                foreach ((PhysicalKey key, bool isAsked) in new[] { (PhysicalKey.Space, true), (PhysicalKey.Space, false), (PhysicalKey.Enter, true), (PhysicalKey.Enter, false) }) {
                    Press(window, key);
                    AssertFlag(isAsked);
                    Assert.That(FindFocus(window), Is.SameAs(flag));
                }

                void AssertFlag(bool isAsked)
                {
                    AutomationPeer peer = ControlAutomationPeer.CreatePeerForElement(flag);
                    Assert.That((panel.Recipe.Asks(RecipeQuestion.Courses), panel.ContentStep.CoursesQuestion.State), Is.EqualTo((isAsked, isAsked ? RecipeQuestionState.Asked : RecipeQuestionState.Decided)));
                    Assert.That((peer.GetName(), peer.GetHelpText(), peer.GetProvider<IToggleProvider>()!.ToggleState), Is.EqualTo((name, isAsked ? asked : decided, isAsked ? ToggleState.On : ToggleState.Off)));
                }
            });
        }

        /// <summary>
        /// Each question that the panel shows has its choices with their values. The choices of a question are those of the step around it, and not of the
        /// question.
        /// </summary>
        [Test]
        public Task QuestionsHaveTheirChoices()
        {
            return RunAsync("en", (panel, window) => {
                List<RecipeQuestion> shown = new List<RecipeQuestion>();
                foreach (RecipePanelStepViewModel step in panel.ShownSteps) {
                    panel.SelectedStep = step;
                    window.UpdateLayout();
                    foreach (RecipeQuestionView view in window.GetVisualDescendants().OfType<RecipeQuestionView>().Where(view => view.IsEffectivelyVisible)) {
                        shown.Add(view.Question!.Question);
                        Assert.That(((Control)view.Content!).DataContext, Is.SameAs(view.DataContext).And.Not.SameAs(view.Question), view.Question.Question.ToString());
                    }
                    if (step == panel.ContentStep) {
                        Assert.That(window.GetVisualDescendants().OfType<PrintAndExportOptionView>().Count(), Is.EqualTo(panel.ContentStep.Contents.Count));
                        Assert.That(new[] { "allCoursesRadioButton", "allControlsCheckBox", "baseMapCheckBox" }.Select(name => window.GetVisualDescendants().OfType<ToggleButton>().Single(button => button.Name == name).IsChecked), Is.EqualTo(new bool?[] { true, false, true }));
                    }
                }
                Assert.That(shown, Is.EqualTo(panel.Steps.SelectMany(step => step.Questions).Where(question => question.IsShown).Select(question => question.Question)));
            });
        }

        /// <summary>
        /// Tab goes through a question as the user reads it: from the heading to the flag at its right and then to the choices below them, and from a
        /// control without a heading to the flag at its right.
        /// </summary>
        [Test]
        public Task TabGoesThroughAQuestionInItsOrder()
        {
            return RunAsync("en", (panel, window) => {
                PressUntil(window, PhysicalKey.Tab, FindFlag(window, RecipeQuestion.PartsOfMap));
                Press(window, PhysicalKey.Tab);
                Assert.That(FindFocus(window)?.Name, Is.EqualTo("baseMapCheckBox"));

                panel.SelectedStep = panel.Steps.Single(step => step.Step == RecipeStep.Format);
                window.UpdateLayout();
                CheckBox mapContent = window.GetVisualDescendants().OfType<CheckBox>().Single(checkBox => checkBox.Name == "mapContentCheckBox");
                PressUntil(window, PhysicalKey.Tab, mapContent);
                Press(window, PhysicalKey.Tab);
                Assert.That(FindFocus(window), Is.SameAs(FindFlag(window, RecipeQuestion.MapContent)));
            });
        }

        /// <summary>
        /// A flag that follows that of the main question is pale, and clear under the pointer. One that differs from it is clear, and so is that of the main
        /// question.
        /// </summary>
        [Test]
        public Task FlagThatFollowsTheMainQuestionIsPale()
        {
            return RunAsync("en", (panel, window) => {
                AssertPale(false, true, true);
                panel.ContentStep.CoursesQuestion.IsAsked = true;
                AssertPale(false, false, true);
                panel.ContentStep.ContentQuestion.IsAsked = true;
                AssertPale(false, true, true);

                ToggleButton flag = FindFlag(window, RecipeQuestion.Courses);
                window.MouseMove(flag.TranslatePoint(flag.Bounds.Center - flag.Bounds.Position, window)!.Value);
                AssertPale(false, false, true);

                void AssertPale(params bool[] arePale)
                {
                    window.UpdateLayout();
                    Assert.That(new[] { RecipeQuestion.Content, RecipeQuestion.Courses, RecipeQuestion.PartsOfMap }.Select(question => FindSymbol(window, question).Opacity < 1), Is.EqualTo(arePale));
                }
            });
        }

        /// <summary>The user cannot change the flag of single courses, which belong to the event. Its symbol is clear, and its tip tells why.</summary>
        [Test]
        public Task FlagOfAnAnswerOfTheEventTellsWhyItIsFixed()
        {
            return RunAsync("en", (panel, window) => {
                panel.ContentStep.HasSelectedCourses = true;
                window.UpdateLayout();
                ToggleButton flag = FindFlag(window, RecipeQuestion.Courses);
                Assert.That((flag.IsChecked, flag.IsEffectivelyEnabled, ToolTip.GetShowOnDisabled(flag), FindSymbol(window, RecipeQuestion.Courses).Opacity), Is.EqualTo(((bool?)true, false, true, 1.0)));
                Assert.That(ToolTip.GetTip(flag), Is.EqualTo("Single courses belong to the event and not to the recipe, so they are always asked."));
                Assert.That(new[] { RecipeQuestion.Content, RecipeQuestion.PartsOfMap }.Select(question => FindFlag(window, question).IsEffectivelyEnabled), Is.All.True);
            });
        }

        // ===== Helpers =====

        // Shows the panel with all the steps of a recipe that has decided all its questions, and runs a test.
        // language: the language of the user interface.
        // test: the test.
        private Task RunAsync(string language, Action<RecipePanelViewModel, Window> test)
        {
            return session.Dispatch(() => {
                CultureInfo.CurrentUICulture = new CultureInfo(language);
                LocalizedStringManager.Instance.NotifyLanguageChanged();
                PrintAndExportEventChoices eventChoices = new PrintAndExportEventChoices(new EventDB(new UndoMgr(5)));
                RecipePanelViewModel panel = new RecipePanelViewModel(null, null, new PrintAndExportRunner(null, null, null), Recipes.ReadFrom(new UserSettings()), () => eventChoices);
                panel.Selection.Select(new Recipe { Name = "Maps", Look = MapPresentation.ProcessTones, Destination = PrintDestination.File.Id, Format = PrintFormat.Pdf });
                panel.EditCommand.Execute(null);
                Window window = new Window { Width = 620, Height = 1000, Content = new RecipePanel { DataContext = panel } };
                window.Show();
                try {
                    test(panel, window);
                }
                finally {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        // Finds the flag of a question that the user sees.
        private static ToggleButton FindFlag(Window window, RecipeQuestion question)
        {
            return window.GetVisualDescendants().OfType<RecipeQuestionView>().Single(view => view.Question?.Question == question && view.IsEffectivelyVisible)
                .GetVisualDescendants().OfType<ToggleButton>().Single(button => button.Name == "PART_Flag");
        }

        // Finds the symbol of the flag of a question.
        private static ContentPresenter FindSymbol(Window window, RecipeQuestion question)
        {
            return FindFlag(window, question).GetVisualDescendants().OfType<ContentPresenter>().First();
        }

        private static Control? FindFocus(Window window)
        {
            return window.FocusManager!.GetFocusedElement() as Control;
        }

        // Presses a key and lets it go.
        private static void Press(Window window, PhysicalKey key)
        {
            window.KeyPressQwerty(key, RawInputModifiers.None);
            window.KeyReleaseQwerty(key, RawInputModifiers.None);
        }

        // Presses a key until a control has the focus.
        private static void PressUntil(Window window, PhysicalKey key, Control target)
        {
            for (int presses = 0; FindFocus(window) != target; ++presses) {
                Assert.That(presses, Is.LessThan(100), key + " does not go to " + target.Name);
                Press(window, key);
            }
        }
    }
}
