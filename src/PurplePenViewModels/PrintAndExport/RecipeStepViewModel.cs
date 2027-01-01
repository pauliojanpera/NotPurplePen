// RecipeStepViewModel.cs
//
// The base class of the steps of the recipe in the recipe panel (RecipePanelViewModel).

using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// A step of the selected recipe as a tab of the recipe panel, with its questions and the choices that the user makes in them. The recipe has
    /// the answers, so a step holds none of its own.
    /// </summary>
    public abstract class RecipeStepViewModel : RecipePanelStepViewModel
    {
        /// <summary>
        /// Creates a step.
        /// </summary>
        /// <param name="panel">The panel.</param>
        /// <param name="step">The step.</param>
        protected RecipeStepViewModel(RecipePanelViewModel panel, RecipeStep step) : base(panel)
        {
            Step = step;
        }

        /// <summary>The step.</summary>
        public RecipeStep Step { get; }

        /// <summary>The questions, in the order in which the user sees them.</summary>
        public IReadOnlyList<RecipeQuestionViewModel> Questions { get; protected init; } = Array.Empty<RecipeQuestionViewModel>();

        /// <inheritdoc/>
        public override TextReference Title => RecipeNames.OfStep(Step);

        /// <summary>The selected recipe.</summary>
        protected Recipe Recipe => Panel.Recipe;

        /// <inheritdoc/>
        public override TextReference? Note {
            get {
                if (IsConcerned)
                    return null;
                if (!Recipe.Content.HasCoursesOrMap())
                    return RecipeNames.Of("sheetsHaveNoMap");
                return RecipeNames.Of((Recipe.PresentationDevice == PresentationDevice.None) ? "nothingIsDrawn" : "imageOfRouteGadget");
            }
        }

        /// <summary>Whether nobody has answered the questions of the step in a new recipe yet.</summary>
        public bool IsUntouched => Questions.All(question => question.IsUntouched);

        /// <summary>The present answers to all the questions of the step in short.</summary>
        public IEnumerable<TextReference> Answers => DescribeAnswers(Questions.Where(question => question.IsConcerned));

        /// <inheritdoc/>
        internal override void Refresh()
        {
            foreach (RecipeQuestionViewModel question in Questions)
                question.Refresh();
            State = Panel.GetState(Step);
        }

        /// <summary>
        /// Shows the questions that the panel has now, and tells the step in short.
        /// </summary>
        internal virtual void ShowQuestions()
        {
            foreach (RecipeQuestionViewModel question in Questions)
                question.ShowChanges();
            TextReference[] newSummary = Summarize().ToArray();
            if (!newSummary.SequenceEqual(Summary))
                Summary = newSummary;
            OnPropertyChanged(nameof(IsUntouched));
            OnPropertyChanged(nameof(Answers));
        }

        // Tells the answers to the questions that the user sees. Among all the choices, a step of which the application asks a part begins with what
        // it asks, and the decided answers are after it.
        private IEnumerable<TextReference> Summarize()
        {
            if (!IsConcerned)
                return new[] { RecipeNames.Of("doesNotApply") };
            if (IsUntouched && IsAsked)
                return new[] { RecipeNames.Of("isAskedEachTime") };

            RecipeQuestionViewModel[] shown = Questions.Where(question => question.IsShown).ToArray(), asked = shown.Where(question => question.State == RecipeQuestionState.Asked).ToArray();
            if (!Panel.ShowsAllSteps || asked.Length == 0 || asked.Length == shown.Length)
                return DescribeAnswers(shown);
            return DescribeAnswers(shown.Except(asked)).Prepend(RecipeNames.Of("questionsAreAsked", RecipeNames.OfQuestions(asked.Select(question => question.Question))));
        }

        private static IEnumerable<TextReference> DescribeAnswers(IEnumerable<RecipeQuestionViewModel> questions)
        {
            return questions.SelectMany(question => question.DescribeAnswer());
        }

        /// <summary>
        /// Makes a choice in the step.
        /// </summary>
        /// <param name="question">The question to which the choice is the answer.</param>
        /// <param name="chosen">The recipe with the choice.</param>
        protected void Choose(RecipeQuestion question, Recipe chosen)
        {
            Panel.Choose(question, chosen);
        }
    }
}
