// PrintJobTabViewModel.cs
//
// The choices of the print job in the step Destination of the recipe panel, below the direct connection: the printer, the copies and the pauses.

using CommunityToolkit.Mvvm.Input;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The choices of a print job. The printer belongs to the application, and not to the recipe. The descriptions and the punch cards have their
    /// numbers in the content.
    /// </summary>
    public partial class PrintJobTabViewModel : PrintAndExportTabViewModel
    {
        private readonly Func<bool> showsConnection;

        /// <summary>
        /// Creates the choices of an empty panel, for the designer.
        /// </summary>
        public PrintJobTabViewModel() : this(new RecipePanelViewModel(), () => true)
        {
        }

        /// <summary>
        /// Creates the choices.
        /// </summary>
        /// <param name="choices">The panel.</param>
        /// <param name="showsConnection">Tells whether the user sees the question of the connection, which the printer refines.</param>
        internal PrintJobTabViewModel(RecipePanelViewModel choices, Func<bool> showsConnection) : base(choices)
        {
            this.showsConnection = showsConnection;
            Questions = new[] {
                CopiesQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.Copies, () => (Settings.Copies == 1) ? ReferToText("oneCopy") : ReferToText("copyCount", Copies)),
                PausesQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.Pauses, Enumerable.Empty<TextReference>),
            };
        }

        /// <inheritdoc/>
        public override bool IsShown => base.IsShown || showsConnection();

        // ===== The printer =====

        /// <summary>Whether the user selects the printer here.</summary>
        public bool CanChangePrinter => Choices.DocumentPrinting?.CanChangePrinter == true;

        /// <summary>Whether the operating system asks for the printer when the request runs.</summary>
        public bool AsksPrinterLater => Choices.DocumentPrinting?.CanChangePrinter == false;

        /// <summary>The name of the printer that NotPurplePen has selected.</summary>
        public string PrinterName => CanChangePrinter ? Choices.DocumentPrinting!.CurrentPrinterName ?? "" : "";

        /// <summary>
        /// Shows the dialog of the operating system that selects the printer and its settings.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanChangePrinter))]
        private async Task ChangePrinter()
        {
            if (await Choices.DocumentPrinting!.ChangePrinterDialogAsync())
                Choices.FollowPrinter();
        }

        // ===== The job =====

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
