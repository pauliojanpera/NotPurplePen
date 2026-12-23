// PrintDepthReductionTabViewModel.cs
//
// The tab Depth Reduction of the print and export dialog: the raster of a route on which NotPurplePen reduces the depth of the
// colors.

using System.Collections.Generic;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The tab of the depth reduction, which shows the raster of the route.
    /// </summary>
    public partial class PrintDepthReductionTabViewModel : PrintAndExportTabViewModel
    {
        /// <summary>
        /// Creates the tab of an empty dialog, for the designer.
        /// </summary>
        public PrintDepthReductionTabViewModel() : this(new PrintAndExportDialogViewModel())
        {
        }

        /// <summary>
        /// Creates the tab.
        /// </summary>
        /// <param name="dialog">The dialog.</param>
        internal PrintDepthReductionTabViewModel(PrintAndExportDialogViewModel dialog) : base(dialog, "depthReductionTab")
        {
        }

        /// <inheritdoc/>
        public override bool HasChoices => Template.Handoff == PrintHandoff.ReducedRaster;

        /// <summary>The samples to an inch of the raster.</summary>
        public TextReference Samples
        {
            get {
                RouteEffects effects = Dialog.Route.FindEffects(Settings);
                return ReferToText("samples", effects.SamplesPerInch.Width, effects.SamplesPerInch.Height);
            }
        }

        /// <inheritdoc/>
        protected override IEnumerable<TextReference> DescribeChoices()
        {
            yield return Samples;
        }
    }
}
