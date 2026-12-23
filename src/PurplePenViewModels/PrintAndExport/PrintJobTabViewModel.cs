// PrintJobTabViewModel.cs
//
// The tab Job of the print and export dialog: the copies and the pauses of a print job.

using System.Collections.Generic;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The tab of the print job of the courses. The descriptions and the punch cards have their numbers in the content.
    /// </summary>
    public partial class PrintJobTabViewModel : PrintAndExportTabViewModel
    {
        /// <summary>
        /// Creates the tab of an empty dialog, for the designer.
        /// </summary>
        public PrintJobTabViewModel() : this(new PrintAndExportDialogViewModel())
        {
        }

        /// <summary>
        /// Creates the tab.
        /// </summary>
        /// <param name="dialog">The dialog.</param>
        internal PrintJobTabViewModel(PrintAndExportDialogViewModel dialog) : base(dialog, "jobTab")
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
