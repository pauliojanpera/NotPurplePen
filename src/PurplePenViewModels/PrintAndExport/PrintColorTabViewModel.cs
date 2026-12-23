// PrintColorTabViewModel.cs
//
// The tab Color of the print and export dialog: the colors of the pages, and the colors that the event gives.

using System.Collections.Generic;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The tab of the colors of a route that draws the courses. The overprint effect and the depth reduction methods belong to the
    /// event, so the tab shows them, and their own dialogs change them.
    /// </summary>
    public partial class PrintColorTabViewModel : PrintAndExportTabViewModel
    {
        /// <summary>
        /// Creates the tab of an empty dialog, for the designer.
        /// </summary>
        public PrintColorTabViewModel() : this(new PrintAndExportDialogViewModel())
        {
        }

        /// <summary>
        /// Creates the tab.
        /// </summary>
        /// <param name="dialog">The dialog.</param>
        internal PrintColorTabViewModel(PrintAndExportDialogViewModel dialog) : base(dialog, "colorTab")
        {
        }

        /// <inheritdoc/>
        public override bool HasChoices => Dialog.Content == PrintContent.Courses && Template.Handoff != PrintHandoff.Data;

        /// <summary>Whether the route takes a color model.</summary>
        public bool HasColorModelChoice => Settings.ColorModel != null;

        /// <summary>The color model: 0 for RGB, and 1 for CMYK.</summary>
        public int ColorModelIndex
        {
            get => (int)(Settings.ColorModel ?? ColorModel.CMYK);
            set => ChangeIndex(ColorModelIndex, value, newIndex => Settings.ColorModel = (ColorModel)newIndex);
        }

        /// <summary>Whether the route gives the process colorants as they are. If not, it takes a color model or gives the colors of the paper in RGB.</summary>
        private bool HasProcessColorants => Dialog.Route.FindEffects(Settings).Colors == PageColors.Cmyk;

        /// <summary>The colors of the pages of a route that takes no color model.</summary>
        public TextReference PageColorInfo => ReferToText(HasProcessColorants ? "cmykInfo" : "paperColorInfo");

        /// <summary>Whether the event has an overprint effect. It applies to the palette colors of the map.</summary>
        public bool HasOverprintEffect => Dialog.Controller?.MapType == MapType.OCAD;

        /// <summary>The overprint effect of the event.</summary>
        public TextReference OverprintEffect => ReferToItem("CourseAppearanceDialog_comboBoxOverprintMode", (int)(Dialog.Controller?.GetCourseAppearance().overprintMode ?? default));

        /// <summary>Whether the depth reduction methods of the event have an effect on the route.</summary>
        public TextReference MethodEffect => ReferToText((Template.Handoff == PrintHandoff.ReducedRaster) ? "methodsApply" : "methodsDoNotApply");

        /// <inheritdoc/>
        protected override IEnumerable<TextReference> DescribeChoices()
        {
            yield return (HasColorModelChoice || HasProcessColorants) ? ReferToItem("CreatePdfCourses_comboBoxColorModel", ColorModelIndex) : ReferToText("paperColors");
        }
    }
}
