// PrintDepthReductionTabViewModel.cs
//
// The tab Depth Reduction of the print and export dialog: the raster of a route on which NotPurplePen reduces the depth of the
// colors, and the methods that the event gives for it.

using System.Collections.Generic;
using System.Linq;
using PurplePen.MapModel;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The tab of the depth reduction. The methods belong to the event, so the tab shows them, and the dialog of the color
    /// definitions changes them.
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

        /// <summary>The process colorants and the palette colors to which the event gives a method of their own.</summary>
        public TextReference ColorsWithMethod
        {
            get {
                DepthReductionMethods methods = Dialog.Controller?.GetDepthReductionMethods() ?? DepthReductionMethods.None;
                IEnumerable<string> colors = methods.MethodsOfProcessColorants.Select(pair => "CMYK".Substring(Colorant.ProcessColorants.IndexOf(pair.Key), 1))
                    .Concat(methods.MethodsOfPaletteColors.Select(method => method.Name));
                return methods.IsEmpty ? ReferToText("noColorsWithMethod") : ReferToText("colorsWithMethod", string.Join(", ", colors));
            }
        }

        /// <inheritdoc/>
        protected override IEnumerable<TextReference> DescribeChoices()
        {
            yield return Samples;
        }
    }
}
