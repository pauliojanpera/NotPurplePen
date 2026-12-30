// RecipeTabsStepViewModel.cs
//
// The steps of a recipe that have several parts, or that show the settings of the route: the page, the destination, the format, and the job
// and the files.

using System.Collections.Generic;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// A step that shows its parts one below the other: those that have a question that the user sees.
    /// </summary>
    public sealed class RecipeTabsStepViewModel : RecipeStepViewModel
    {
        /// <summary>
        /// Creates the step.
        /// </summary>
        /// <param name="panel">The panel.</param>
        /// <param name="step">The step.</param>
        /// <param name="tabs">The parts.</param>
        internal RecipeTabsStepViewModel(RecipePanelViewModel panel, RecipeStep step, params PrintAndExportTabViewModel[] tabs) : base(panel, step)
        {
            Tabs = tabs;
            Questions = tabs.SelectMany(tab => tab.Questions).ToArray();
        }

        /// <summary>The parts, also those that have no choices on the route.</summary>
        public IReadOnlyList<PrintAndExportTabViewModel> Tabs { get; }

        /// <inheritdoc/>
        internal override void ShowQuestions()
        {
            base.ShowQuestions();
            foreach (PrintAndExportTabViewModel tab in Tabs)
                tab.ShowQuestions();
        }
    }
}
