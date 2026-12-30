// PrintJobTabViewModel.cs
//
// The choices of the print job in the step Job and Files of the recipe panel: the copies and the pauses.

using System.Linq;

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
            Questions = new[] {
                CopiesQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.Copies, () => (Settings.Copies == 1) ? ReferToText("oneCopy") : ReferToText("copyCount", Copies)),
                PausesQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.Pauses, Enumerable.Empty<TextReference>),
            };
        }

        /// <summary>How many copies the printer makes.</summary>
        public RecipeQuestionViewModel CopiesQuestion { get; }

        /// <summary>The number of copies of each course.</summary>
        public decimal Copies
        {
            get => Settings.Copies ?? 1;
            set => ChangeChoice(Copies, value, newValue => Settings.Copies = (int)newValue);
        }

        /// <summary>The pauses of the printing.</summary>
        public RecipeQuestionViewModel PausesQuestion { get; }

        /// <summary>Whether the printing pauses after each course, or after each part of a course.</summary>
        public bool PauseAfterCourse
        {
            get => Settings.PauseAfterCourse == true;
            set => ChangeChoice(PauseAfterCourse, value, newValue => Settings.PauseAfterCourse = newValue);
        }
    }
}
