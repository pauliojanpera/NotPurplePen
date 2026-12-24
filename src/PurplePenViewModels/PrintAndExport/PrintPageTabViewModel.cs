// PrintPageTabViewModel.cs
//
// The tab Page of the print and export dialog: how the courses go onto the pages, and the paper of the control descriptions and of the
// punch cards.

using System.Collections.Generic;
using System.ComponentModel;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The tab of the pages. The courses have what becomes of a large print area and of a wide page, as the print area of each course has
    /// the paper of its pages. The control descriptions and the punch cards have a paper.
    /// </summary>
    public partial class PrintPageTabViewModel : PrintAndExportTabViewModel
    {
        private bool isShowingPaper;

        /// <summary>
        /// Creates the tab of an empty dialog, for the designer.
        /// </summary>
        public PrintPageTabViewModel() : this(new PrintAndExportDialogViewModel())
        {
        }

        /// <summary>
        /// Creates the tab.
        /// </summary>
        /// <param name="dialog">The dialog.</param>
        internal PrintPageTabViewModel(PrintAndExportDialogViewModel dialog) : base(dialog, "pageTab")
        {
            Paper.PropertyChanged += Paper_PropertyChanged;
        }

        /// <inheritdoc/>
        public override bool HasChoices => HasPrintAreaChoice || HasTurnChoice || HasPaperChoice;

        /// <summary>Whether the route can divide a large print area into pages. The page of an image is the print area itself.</summary>
        public bool HasPrintAreaChoice => Settings.CropsLargePrintArea != null;

        /// <summary>Whether the map lets a large print area be divided. The pages of a PDF map have the size of the map.</summary>
        public bool IsPrintAreaChoiceEnabled => Dialog.Controller?.MapType != MapType.PDF;

        /// <summary>What becomes of a print area that is larger than a page: 0 when it is cropped to one, and 1 when it is divided into several.</summary>
        public int PrintAreaIndex
        {
            get => (Settings.CropsLargePrintArea == false && IsPrintAreaChoiceEnabled) ? 1 : 0;
            set => ChangeIndex(PrintAreaIndex, value, newIndex => Settings.CropsLargePrintArea = (newIndex == 0));
        }

        /// <summary>Whether the route can turn a page.</summary>
        public bool HasTurnChoice => Settings.TurnsWidePage != null;

        /// <summary>Whether a page that is wider than it is tall is turned to portrait.</summary>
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
                Dialog.Update();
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
                yield return ReferToText("turnedPage");
            else if (HasTurnChoice && !HasPrintAreaChoice)
                yield return ReferToText("pageOfPrintArea");
        }
    }
}
