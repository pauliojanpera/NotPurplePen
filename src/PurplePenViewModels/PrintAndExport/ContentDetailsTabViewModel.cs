// ContentDetailsTabViewModel.cs
//
// What refines the selected content in the step Content of the recipe panel: the courses and the map, which the content can have or lack, and the
// questions of the courses, of the control descriptions and of the punch cards.

using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The courses or the map as a part of the content. The user includes each of them or leaves it out. At least one of them is always there.
    /// </summary>
    public sealed class ContentPart : ObservableObject
    {
        private readonly Func<bool> isIncluded;
        private readonly Action change;
        private readonly Func<TextReference?> describeObstacle;

        /// <summary>
        /// Creates the part.
        /// </summary>
        /// <param name="name">Its name.</param>
        /// <param name="isIncluded">Tells whether the content has the part.</param>
        /// <param name="change">Includes the part that the content lacks, or leaves out the one that it has.</param>
        /// <param name="describeObstacle">Tells why the user cannot do that, or gives null when the user can.</param>
        internal ContentPart(TextReference name, Func<bool> isIncluded, Action change, Func<TextReference?> describeObstacle)
        {
            Name = name;
            this.isIncluded = isIncluded;
            this.change = change;
            this.describeObstacle = describeObstacle;
        }

        /// <summary>The name of the part.</summary>
        public TextReference Name { get; }

        /// <summary>Whether the content has the part. Setting another value changes the content when the user can do it.</summary>
        public bool IsIncluded
        {
            get => isIncluded();
            set {
                if (value != IsIncluded && CanChange)
                    change();
            }
        }

        /// <summary>Why the user cannot include the part or leave it out, or null when the user can.</summary>
        public TextReference? Obstacle => describeObstacle();

        /// <summary>Whether the user can include the part, or leave it out.</summary>
        public bool CanChange => Obstacle == null;

        /// <summary>
        /// Shows the part again, after the choices changed.
        /// </summary>
        internal void Refresh()
        {
            OnPropertyChanged(string.Empty);
        }
    }

    /// <summary>
    /// The part of the step Content that is below the selected content. The step has the choices (RecipeContentStepViewModel).
    /// </summary>
    public sealed class ContentDetailsTabViewModel : PrintAndExportTabViewModel
    {
        /// <summary>
        /// Creates the choices of an empty panel, for the designer.
        /// </summary>
        public ContentDetailsTabViewModel() : this(new RecipePanelViewModel())
        {
        }

        private ContentDetailsTabViewModel(RecipePanelViewModel choices) : this(choices, choices.ContentStep)
        {
        }

        /// <summary>
        /// Creates the part.
        /// </summary>
        /// <param name="choices">The panel.</param>
        /// <param name="step">The step.</param>
        internal ContentDetailsTabViewModel(RecipePanelViewModel choices, RecipeContentStepViewModel step) : base(choices)
        {
            Step = step;
            Questions = step.Questions.Where(question => question.Question != RecipeQuestion.Content).ToArray();
        }

        /// <summary>The step.</summary>
        public RecipeContentStepViewModel Step { get; }

        /// <inheritdoc/>
        public override bool IsShown => Step.HasParts || base.IsShown;
    }
}
