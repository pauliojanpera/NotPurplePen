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
            Paper.PropertyChanged += Paper_PropertyChanged;
        }

        /// <inheritdoc/>
        internal override RecipeStep Step => RecipeStep.Page;

        /// <inheritdoc/>
        public override bool HasChoices => HasPrintAreaChoice || HasTurnChoice || HasPaperChoice;

        /// <summary>Whether the route can divide a large print area into pages. The page of an image is the print area itself.</summary>
        public bool HasPrintAreaChoice => Settings.CropsLargePrintArea != null;

        /// <summary>Whether the map lets a large print area be divided. The pages of a PDF map have the size of the map.</summary>
        public bool IsPrintAreaChoiceEnabled => Choices.Controller?.MapType != MapType.PDF;

        /// <summary>What becomes of a print area that is larger than a page: 0 when it is cropped to one, and 1 when it is divided into several.</summary>
        public int PrintAreaIndex
        {
            get => (Settings.CropsLargePrintArea == false && IsPrintAreaChoiceEnabled) ? 1 : 0;
            set => ChangeIndex(PrintAreaIndex, value, newIndex => Settings.CropsLargePrintArea = (newIndex == 0));
        }

        /// <summary>Whether the route can turn a page or an image.</summary>
        public bool HasTurnChoice => Settings.TurnsWidePage != null;

        /// <summary>The name of the choice that turns a page or an image.</summary>
        public TextReference TurnName => ReferToText(Template.MakesImages ? "turnWideImageCheckBox" : "turnWidePageCheckBox");

        /// <summary>Whether a page or an image that is wider than it is tall is turned to portrait.</summary>
        public bool TurnsWidePage
        {
            get => Settings.TurnsWidePage == true;
            set => ChangeChoice(TurnsWidePage, value, newValue => Settings.TurnsWidePage = newValue);
        }

        /// <summary>Whether the route takes a paper.</summary>
        public bool HasPaperChoice => Settings.Paper != null;

        /// <summary>The paper and the margins, in the parts that the paper size control shows.</summary>
        public PageSetupDialogViewModel Paper { get; } = new PageSetupDialogViewModel();

        /// <inheritdoc/>
        internal override void ShowRoute()
        {
            if (HasPaperChoice) {
                isShowingPaper = true;
                Paper.PaperSizeWithMargins = Settings.Paper;
                isShowingPaper = false;
            }
            base.ShowRoute();
        }

        private void Paper_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (HasPaperChoice && !isShowingPaper) {
                Settings.Paper = Paper.PaperSizeWithMargins;
                Choices.Update(this);
            }
        }

        /// <inheritdoc/>
        protected override IEnumerable<TextReference> DescribeChoices()
        {
            if (HasPaperChoice) {
                yield return TextReference.Literal(Settings.Paper.PaperSize.Name);
                yield return TextReference.Literal(Settings.Paper.PaperSize.Landscape ? MiscText.Landscape : MiscText.Portrait);
            }
            if (HasPrintAreaChoice)
                yield return ReferToItem("PrintCourses_comboBoxMultiPage", PrintAreaIndex);
            if (TurnsWidePage)
                yield return ReferToText(Template.MakesImages ? "turnedImage" : "turnedPage");
            else if (Template.MakesImages)
                yield return ReferToText("imageOfPrintArea");
        }
    }
}
