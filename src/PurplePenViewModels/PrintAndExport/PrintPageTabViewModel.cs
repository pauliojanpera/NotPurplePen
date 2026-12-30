// PrintPageTabViewModel.cs
//
// The choices of the step Page of the recipe panel: how the courses go onto the pages, and the paper of the control descriptions and of
// the punch cards.

using System.Collections.Generic;
using System.ComponentModel;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The choices of the pages. The courses have what becomes of a large print area and of a wide page, as the print area of each course has
    /// the paper of its pages. The control descriptions and the punch cards have a paper.
    /// </summary>
    public partial class PrintPageTabViewModel : PrintAndExportTabViewModel
    {
        private bool isShowingPaper;

        /// <summary>
        /// Creates the choices of an empty panel, for the designer.
        /// </summary>
        public PrintPageTabViewModel() : this(new RecipePanelViewModel())
        {
        }

        /// <summary>
        /// Creates the choices.
        /// </summary>
        /// <param name="choices">The panel.</param>
        internal PrintPageTabViewModel(RecipePanelViewModel choices) : base(choices)
        {
            Questions = new[] {
                PaperQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.Paper, DescribePaper),
                LargePrintAreaQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.LargePrintArea, () => ReferToItem("PrintCourses_comboBoxMultiPage", PrintAreaIndex)),
                WidePageQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.WidePage, DescribeTurn),
            };
            Paper.PropertyChanged += Paper_PropertyChanged;
        }

        // ===== The pages and the images of the courses =====

        /// <summary>What becomes of a print area that is larger than a page. An image is the print area itself.</summary>
        public RecipeQuestionViewModel LargePrintAreaQuestion { get; }

        /// <summary>Whether the map lets a large print area be divided.</summary>
        public bool IsPrintAreaChoiceEnabled => Choices.CanDividePrintAreas;

        /// <summary>What becomes of a print area that is larger than a page: 0 when it is cropped to one, and 1 when it is divided into several.</summary>
        public int PrintAreaIndex
        {
            get => (Settings.CropsLargePrintArea == false && IsPrintAreaChoiceEnabled) ? 1 : 0;
            set => ChangeIndex(PrintAreaIndex, value, newIndex => Settings.CropsLargePrintArea = (newIndex == 0));
        }

        /// <summary>What becomes of a page or an image that is wider than it is tall.</summary>
        public RecipeQuestionViewModel WidePageQuestion { get; }

        /// <summary>The name of the choice that turns a page or an image.</summary>
        public TextReference TurnName => ReferToText(Template.MakesImages ? "turnWideImageCheckBox" : "turnWidePageCheckBox");

        /// <summary>Whether a page or an image that is wider than it is tall is turned to portrait.</summary>
        public bool TurnsWidePage
        {
            get => Settings.TurnsWidePage == true;
            set => ChangeChoice(TurnsWidePage, value, newValue => Settings.TurnsWidePage = newValue);
        }

        private TextReference? DescribeTurn()
        {
            if (TurnsWidePage)
                return ReferToText(Template.MakesImages ? "turnedImage" : "turnedPage");
            return Template.MakesImages ? ReferToText("imageOfPrintArea") : null;
        }

        // ===== The paper of the control descriptions and of the punch cards =====

        /// <summary>The paper.</summary>
        public RecipeQuestionViewModel PaperQuestion { get; }

        // Does the route take a paper?
        private bool HasPaper => Settings.Paper != null;

        /// <summary>The paper and the margins, in the parts that the paper size control shows.</summary>
        public PageSetupDialogViewModel Paper { get; } = new PageSetupDialogViewModel();

        /// <inheritdoc/>
        internal override void ShowRoute()
        {
            if (HasPaper) {
                isShowingPaper = true;
                Paper.PaperSizeWithMargins = Settings.Paper;
                isShowingPaper = false;
            }
            base.ShowRoute();
        }

        private void Paper_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (HasPaper && !isShowingPaper) {
                Settings.Paper = Paper.PaperSizeWithMargins;
                Choices.Update(this);
            }
        }

        private IEnumerable<TextReference> DescribePaper()
        {
            yield return TextReference.Literal(Settings.Paper.PaperSize.Name);
            yield return TextReference.Literal(Settings.Paper.PaperSize.Landscape ? MiscText.Landscape : MiscText.Portrait);
        }
    }
}
