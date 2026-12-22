// PrintPageTabViewModel.cs
//
// The tab Page of the print and export dialog: the paper, a large print area and the rotation.

using System.Collections.Generic;
using System.ComponentModel;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The tab of the pages. The print area of each course has the paper of its pages, so only the descriptions and the punch
    /// cards have a paper here.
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
        public override bool HasChoices => HasPrintAreaChoice || HasRotationChoice || HasPaperChoice;

        /// <summary>Whether the route can divide a large print area into pages.</summary>
        public bool HasPrintAreaChoice => Settings.CropLargePrintArea != null;

        /// <summary>Whether the map lets a large print area be divided. The pages of a PDF map have the size of the map.</summary>
        public bool IsPrintAreaChoiceEnabled => Dialog.Controller?.MapType != MapType.PDF;

        /// <summary>A print area that is larger than a page: 0 for cropped to a page, and 1 for divided into pages.</summary>
        public int PrintAreaIndex
        {
            get => (Settings.CropLargePrintArea == false) ? 1 : 0;
            set => ChangeIndex(PrintAreaIndex, value, newIndex => Settings.CropLargePrintArea = (newIndex == 0));
        }

        /// <summary>Whether the route can turn a page.</summary>
        public bool HasRotationChoice => Settings.AutoRotate != null;

        /// <summary>Whether a page that is wider than it is tall is turned to portrait.</summary>
        public bool AutoRotate
        {
            get => Settings.AutoRotate == true;
            set => ChangeChoice(AutoRotate, value, newValue => Settings.AutoRotate = newValue);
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
            if (HasRotationChoice)
                yield return ReferToText(AutoRotate ? "turnedPage" : "pageOfPrintArea");
        }
    }
}
