// PrintJobTabViewModel.cs
//
// The choices of the print job in the step Job and Files of the recipe panel: the copies and the pauses.

using System.Collections.Generic;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The choices of the print job of the courses. The descriptions and the punch cards have their numbers in the content.
    /// </summary>
    public partial class PrintJobTabViewModel : PrintAndExportTabViewModel
    {
        /// <summary>
        /// Creates the choices of an empty panel, for the designer.
        /// </summary>
        public PrintJobTabViewModel() : this(new RecipePanelViewModel())
        {
        }

        /// <summary>
        /// Creates the choices.
        /// </summary>
        /// <param name="choices">The panel.</param>
        internal PrintJobTabViewModel(RecipePanelViewModel choices) : base(choices)
        {
        }

        /// <inheritdoc/>
        public override bool HasChoices => Settings.Copies != null;

        /// <summary>The number of copies of each course.</summary>
        public decimal Copies
        {
            get => Settings.Copies ?? 1;
            set => ChangeChoice(Copies, value, newValue => Settings.Copies = (int)newValue);
        }

        /// <summary>Whether the printing pauses after each course, or after each part of a course.</summary>
        public bool PauseAfterCourse
        {
            get => Settings.PauseAfterCourse == true;
            set => ChangeChoice(PauseAfterCourse, value, newValue => Settings.PauseAfterCourse = newValue);
        }

        /// <inheritdoc/>
        protected override IEnumerable<TextReference> DescribeChoices()
        {
            yield return (Settings.Copies == 1) ? ReferToText("oneCopy") : ReferToText("copyCount", Copies);
        }
    }
}
