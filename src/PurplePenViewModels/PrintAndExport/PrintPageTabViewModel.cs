// PrintPageTabViewModel.cs
//
// The tab Page of the print and export dialog: the paper of the control descriptions and of the punch cards.

using System.Collections.Generic;
using System.ComponentModel;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The tab of the paper. The print area of each course has the paper of its pages, and the presentation tells the other choices of
    /// the page, so the courses have no such tab.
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
        public override bool HasChoices => Settings.Paper != null;

        /// <summary>The paper and the margins, in the parts that the paper size control shows.</summary>
        public PageSetupDialogViewModel Paper { get; } = new PageSetupDialogViewModel();

        /// <inheritdoc/>
        internal override void ShowRoute()
        {
            if (HasChoices) {
                isShowingPaper = true;
                Paper.PaperSizeWithMargins = Settings.Paper;
                isShowingPaper = false;
            }
            base.ShowRoute();
        }

        private void Paper_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (HasChoices && !isShowingPaper) {
                Settings.Paper = Paper.PaperSizeWithMargins;
                Dialog.Update();
            }
        }

        /// <inheritdoc/>
        protected override IEnumerable<TextReference> DescribeChoices()
        {
            yield return TextReference.Literal(Settings.Paper.PaperSize.Name);
            yield return TextReference.Literal(Settings.Paper.PaperSize.Landscape ? MiscText.Landscape : MiscText.Portrait);
        }
    }
}
