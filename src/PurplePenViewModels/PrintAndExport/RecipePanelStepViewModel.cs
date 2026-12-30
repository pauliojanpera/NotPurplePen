// RecipePanelStepViewModel.cs
//
// The base class of what the recipe panel (RecipePanelViewModel) lists: the steps of the recipe, and the confirmation.

using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// A tab of the recipe panel: its name, what the application does with it at the run, its present values in short, and what the user
    /// needs to know of it.
    /// </summary>
    public abstract partial class RecipePanelStepViewModel : ViewModelBase
    {
        /// <summary>
        /// Creates a tab.
        /// </summary>
        /// <param name="panel">The panel.</param>
        protected RecipePanelStepViewModel(RecipePanelViewModel panel)
        {
            Panel = panel;
        }

        /// <summary>The panel, which has the recipe.</summary>
        public RecipePanelViewModel Panel { get; }

        /// <summary>The name.</summary>
        public abstract TextReference Title { get; }

        /// <summary>What the application does with the step at the run: whether it asks a question of the step.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(StateName), nameof(IsDecided), nameof(IsAsked), nameof(IsFollowing), nameof(IsConcerned), nameof(Note))]
        private RecipeQuestionState state;

        /// <summary>The name of the state.</summary>
        public TextReference StateName => new TextReference("RecipeQuestionState_" + State);

        /// <summary>Whether the recipe has decided the step.</summary>
        public bool IsDecided => State == RecipeQuestionState.Decided;

        /// <summary>Whether the application asks a question of the step.</summary>
        public bool IsAsked => State == RecipeQuestionState.Asked;

        /// <summary>Whether the other choices leave the step one answer.</summary>
        public bool IsFollowing => State == RecipeQuestionState.Follows;

        /// <summary>Whether the step has to do with the content and the destination.</summary>
        public bool IsConcerned => State != RecipeQuestionState.NotConcerned;

        /// <summary>Why the user has nothing to choose in the step, or null when the user has.</summary>
        public virtual TextReference? Note => null;

        /// <summary>The present values of the step in short, which the panel shows below its name.</summary>
        [ObservableProperty]
        private IReadOnlyList<TextReference> summary = Array.Empty<TextReference>();

        /// <summary>Whether a choice in another step has changed the values of the step since the user saw it.</summary>
        [ObservableProperty]
        private bool hasMoved;

        /// <summary>What prevents the run because of the values of the step, or null when nothing does.</summary>
        [ObservableProperty]
        private TextReference? obstacle;

        /// <summary>Whether the panel shows the choices of the step.</summary>
        [ObservableProperty]
        private bool isSelected;

        /// <summary>
        /// Takes the recipe, after something in it or another recipe was selected.
        /// </summary>
        internal abstract void Refresh();
    }
}
