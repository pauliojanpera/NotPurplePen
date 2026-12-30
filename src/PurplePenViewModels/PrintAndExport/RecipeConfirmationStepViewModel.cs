// RecipeConfirmationStepViewModel.cs
//
// The confirmation, which the recipe panel shows before the run of a recipe that asks for it.

using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The last tab of the questions, which shows all the choices of the recipe.
    /// </summary>
    public sealed class RecipeConfirmationStepViewModel : RecipePanelStepViewModel
    {
        /// <summary>
        /// Creates the confirmation.
        /// </summary>
        /// <param name="panel">The panel.</param>
        internal RecipeConfirmationStepViewModel(RecipePanelViewModel panel) : base(panel)
        {
            State = RecipeQuestionState.Asked;
            Summary = new[] { RecipeNames.Of("checkBeforeTheRun") };
        }

        /// <inheritdoc/>
        public override TextReference Title => RecipeNames.Of("confirmation");

        /// <summary>The steps that have to do with the content and the destination, which have the choices in short.</summary>
        public IReadOnlyList<RecipeStepViewModel> Choices { get; private set; } = Array.Empty<RecipeStepViewModel>();

        /// <inheritdoc/>
        internal override void Refresh()
        {
            Choices = Panel.Steps.Where(step => step.IsConcerned).ToArray();
            OnPropertyChanged(nameof(Choices));
        }
    }
}
