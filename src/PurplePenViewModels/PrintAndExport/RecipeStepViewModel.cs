// RecipeStepViewModel.cs
//
// The base class of the steps of the recipe in the recipe panel (RecipePanelViewModel).

using System.Collections.Generic;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// A step of the selected recipe as a tab of the recipe panel, with the choices that the user makes in it. The recipe has the values, so
    /// a step holds none of its own.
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

        /// <inheritdoc/>
        public override TextReference Title => RecipeNames.OfStep(Step);

        /// <summary>The selected recipe.</summary>
        protected Recipe Recipe => Panel.Recipe;

        /// <inheritdoc/>
        public override TextReference? Note => State switch {
            RecipeStepState.NotConcerned => RecipeNames.Of("stepIsNotConcerned"),
            RecipeStepState.Follows => RecipeNames.Of("stepFollows"),
            _ => null,
        };

        /// <summary>Whether the user has chosen nothing in the step of a new recipe yet, so that no value shows as chosen.</summary>
        public bool IsUntouched => Panel.IsUntouched(Step);

        /// <summary>Whether the application asks the step each time. A step that is not asked is decided.</summary>
        public bool AsksEachTime
        {
            get => Recipe.Asks(Step);
            set {
                if (value != AsksEachTime)
                    Panel.Ask(this, value);
            }
        }

        /// <summary>Whether the recipe can decide the step.</summary>
        public virtual bool CanDecide => true;

        /// <summary>
        /// Describes the present values of the step.
        /// </summary>
        protected abstract IEnumerable<TextReference> DescribeValues();

        /// <inheritdoc/>
        internal override void Refresh()
        {
            State = Panel.GetState(Step);
            TextReference[] newSummary = !IsConcerned ? new[] { RecipeNames.Of("doesNotApply") } : (IsUntouched && IsAsked) ? new[] { RecipeNames.Of("isAskedEachTime") } : DescribeValues().ToArray();
            if (!newSummary.SequenceEqual(Summary))
                Summary = newSummary;
            OnPropertyChanged(nameof(IsUntouched));
            OnPropertyChanged(nameof(CanDecide));
            OnPropertyChanged(nameof(AsksEachTime));
        }

        /// <summary>
        /// Makes a choice in the step.
        /// </summary>
        /// <param name="chosen">The recipe with the choice.</param>
        protected void Choose(Recipe chosen)
        {
            Panel.Choose(Step, chosen);
        }
    }
}
