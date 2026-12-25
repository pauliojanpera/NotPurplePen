// RecipeStepViewModel.cs
//
// The base class of the steps of the recipe panel (RecipePanelViewModel).

using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// A step of the selected recipe as a tab of the recipe panel: what the application does with it at the run, its present values in
    /// short, and the choices that the user makes in it. The recipe has the values, so a step holds none of its own.
    /// </summary>
    public abstract partial class RecipeStepViewModel : ViewModelBase
    {
        /// <summary>
        /// Creates a step.
        /// </summary>
        /// <param name="panel">The panel.</param>
        /// <param name="step">The step.</param>
        protected RecipeStepViewModel(RecipePanelViewModel panel, RecipeStep step)
        {
            Panel = panel;
            Step = step;
        }

        /// <summary>The panel, which has the recipe.</summary>
        public RecipePanelViewModel Panel { get; }

        /// <summary>The step.</summary>
        public RecipeStep Step { get; }

        /// <summary>The name of the step.</summary>
        public TextReference Title => RecipeNames.OfStep(Step);

        /// <summary>The selected recipe.</summary>
        protected Recipe Recipe => Panel.Recipe;

        /// <summary>What the application does with the step at the run.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(StateName), nameof(IsDecided), nameof(IsAsked), nameof(IsFollowing), nameof(IsConcerned), nameof(Note))]
        private RecipeStepState state;

        /// <summary>The name of the state.</summary>
        public TextReference StateName => new TextReference("RecipeStepState_" + State);

        /// <summary>Whether the recipe has decided the step.</summary>
        public bool IsDecided => State == RecipeStepState.Decided;

        /// <summary>Whether the application asks the step.</summary>
        public bool IsAsked => State == RecipeStepState.Asked;

        /// <summary>Whether the other steps leave the step one value.</summary>
        public bool IsFollowing => State == RecipeStepState.Follows;

        /// <summary>Whether the step has to do with the content and the destination.</summary>
        public bool IsConcerned => State != RecipeStepState.NotConcerned;

        /// <summary>Why the user has nothing to choose in the step, or null when the user has.</summary>
        public virtual TextReference? Note => State switch {
            RecipeStepState.NotConcerned => RecipeNames.Of("stepIsNotConcerned"),
            RecipeStepState.Follows => RecipeNames.Of("stepFollows"),
            _ => null,
        };

        /// <summary>The present values of the step in short, which the panel shows below its name.</summary>
        [ObservableProperty]
        private IReadOnlyList<TextReference> summary = Array.Empty<TextReference>();

        /// <summary>Whether a choice in another step has changed the values of the step since the user saw it.</summary>
        [ObservableProperty]
        private bool hasMoved;

        /// <summary>Whether the user has chosen nothing in the step of a new recipe yet, so that no value shows as chosen.</summary>
        public bool IsUntouched => Panel.IsUntouched(Step);

        /// <summary>Whether the application asks the step each time. A step that is not asked is decided.</summary>
        public bool AsksEachTime
        {
            get => Recipe.Asks(Step);
            set {
                if (value != AsksEachTime)
                    Panel.Ask(Step, value);
            }
        }

        /// <summary>Whether the recipe can decide the step.</summary>
        public virtual bool CanDecide => true;

        /// <summary>
        /// Describes the present values of the step.
        /// </summary>
        protected abstract IEnumerable<TextReference> DescribeValues();

        /// <summary>
        /// Shows the values of the recipe, after something in it or another recipe was selected.
        /// </summary>
        internal virtual void Refresh()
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
