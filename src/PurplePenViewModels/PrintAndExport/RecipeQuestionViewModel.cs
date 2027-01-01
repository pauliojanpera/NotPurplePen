// RecipeQuestionViewModel.cs
//
// A question of a step of the recipe panel (RecipePanelViewModel), with its flag.

using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// A question of the selected recipe, with its flag: whether the recipe has decided the answer, or the application asks it at each run. The
    /// step or the part of a step that has the question has its choices.
    /// </summary>
    public sealed class RecipeQuestionViewModel : ViewModelBase
    {
        private readonly RecipePanelViewModel panel;
        private readonly Func<IEnumerable<TextReference>> describeAnswer;
        private readonly Func<bool> needsHeading;

        /// <summary>
        /// Creates a question.
        /// </summary>
        /// <param name="panel">The panel, which has the recipe.</param>
        /// <param name="question">The question.</param>
        /// <param name="describeAnswer">Describes the present answer in short.</param>
        /// <param name="needsHeading">Tells whether the question needs its heading while it refines the answer to a main question, or null for one that always does.</param>
        internal RecipeQuestionViewModel(RecipePanelViewModel panel, RecipeQuestion question, Func<IEnumerable<TextReference>> describeAnswer, Func<bool>? needsHeading = null)
        {
            this.panel = panel;
            this.describeAnswer = describeAnswer;
            this.needsHeading = needsHeading ?? (() => true);
            Question = question;
        }

        /// <summary>
        /// Creates a question whose answer has one text.
        /// </summary>
        /// <param name="panel">The panel, which has the recipe.</param>
        /// <param name="question">The question.</param>
        /// <param name="describeAnswer">Describes the present answer in short, or gives null for one that needs no text.</param>
        internal RecipeQuestionViewModel(RecipePanelViewModel panel, RecipeQuestion question, Func<TextReference?> describeAnswer)
            : this(panel, question, () => new[] { describeAnswer() }.OfType<TextReference>())
        {
        }

        /// <summary>The question.</summary>
        public RecipeQuestion Question { get; }

        /// <summary>What the application does with the question at the run.</summary>
        public RecipeQuestionState State { get; private set; } = RecipeQuestionState.NotConcerned;

        /// <summary>Whether the question has to do with the content, the presentation device, the connection and the format.</summary>
        public bool IsConcerned => State != RecipeQuestionState.NotConcerned;

        /// <summary>Whether the question is a main question of its step. If not, it refines the answer to one.</summary>
        public bool IsMain { get; private set; }

        /// <summary>Whether nobody has answered the question in a new recipe yet, so that no answer shows as chosen.</summary>
        public bool IsUntouched => panel.IsUntouched(Question);

        /// <summary>Whether the user sees the question.</summary>
        public bool IsShown => panel.IsShowing(this);

        /// <summary>The heading: the name of a main question, or that of several choices that refine the answer to one. A single control has none.</summary>
        public TextReference? Title => IsMain ? RecipeNames.OfMainQuestion(Question, panel.Route.Connection) : needsHeading() ? RecipeNames.OfHeading(Question) : null;

        /// <summary>Why the application does not ask the question although the recipe leaves it open, or null.</summary>
        public TextReference? Note => (State == RecipeQuestionState.Follows) ? RecipeNames.Of("questionFollows") : null;

        /// <summary>
        /// Describes the present answer in short.
        /// </summary>
        internal IEnumerable<TextReference> DescribeAnswer()
        {
            return describeAnswer();
        }

        // ===== The flag =====

        /// <summary>Whether the user sees the flag. A recipe for one run has no next time, unless the user saves it.</summary>
        public bool HasFlag => panel.HasFlags;

        /// <summary>The flag: whether the application asks the question at each run. If not, the recipe has decided it.</summary>
        public bool IsAsked
        {
            get => panel.Recipe.Asks(Question);
            set {
                if (value != IsAsked && CanChangeFlag)
                    panel.Ask(Question, value);
            }
        }

        /// <summary>Whether the user can change the flag. An answer that belongs to the event is always asked.</summary>
        public bool CanChangeFlag => !panel.Recipe.QuestionsOfEvent.Contains(Question);

        /// <summary>Whether the flag is that of the main question, which it follows.</summary>
        public bool FollowsMainQuestion { get; private set; }

        /// <summary>The name of the flag for a screen reader, which also tells whether the flag is on.</summary>
        public TextReference FlagName => RecipeNames.Of("flag", RecipeNames.OfQuestion(Question));

        /// <summary>What the symbol of the flag means and what a press does, or why the user cannot change the flag.</summary>
        public TextReference FlagTip => RecipeNames.Of("flag_" + (CanChangeFlag ? State.ToString() : Question.ToString()));

        /// <summary>
        /// Takes the question of the recipe, after something in it or another recipe was selected. ShowChanges then tells it to the view.
        /// </summary>
        internal void Refresh()
        {
            RecipeQuestion? mainQuestion = panel.FindMainQuestion(Question);
            State = panel.GetState(Question);
            IsMain = Question == mainQuestion;
            FollowsMainQuestion = mainQuestion != null && !IsMain && CanChangeFlag && IsAsked == panel.Recipe.Asks(mainQuestion.Value);
        }

        /// <summary>
        /// Shows the question and its flag.
        /// </summary>
        internal void ShowChanges()
        {
            OnPropertyChanged(string.Empty);
        }
    }
}
