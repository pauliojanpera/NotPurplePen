// RequestDialogs.cs
//
// What the user sees of a request apart from its choices: what its route does, the questions of its run, and that it failed.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// Runs a request with the questions of the run, and describes a failure and what a route does.
    /// </summary>
    internal static class RequestDialogs
    {
        /// <summary>
        /// Runs a request. The user accepts a map whose objects are not all drawn, and the files that the request overwrites.
        /// </summary>
        /// <param name="runner">The prints and the exports of the open event.</param>
        /// <param name="request">The request.</param>
        /// <param name="confirmMapAsync">Asks the user about a map whose objects are not all drawn.</param>
        /// <returns>The result, or null when the user did not accept the run.</returns>
        public static async Task<PrintAndExportResult?> RunAsync(PrintAndExportRunner runner, PrintAndExportRequest request, Func<Task<bool>> confirmMapAsync)
        {
            if (request.Presentation?.HasBaseMap == true && !await confirmMapAsync())
                return null;

            PrintAndExportResult result = await runner.RunAsync(request);
            if (result.Status != PrintAndExportStatus.FilesExist)
                return result;

            if (!await Services.DialogService.ShowDialogAsync(new OverwritingFilesDialogViewModel { Filenames = result.Files.ToList() }))
                return null;
            request.CanOverwriteFiles = true;
            return await runner.RunAsync(request);
        }

        /// <summary>
        /// Tells that a request failed. The reason comes after it.
        /// </summary>
        /// <param name="controller">The controller, which has the event.</param>
        /// <param name="request">The request.</param>
        public static string DescribeFailure(Controller controller, PrintAndExportRequest request)
        {
            return (request.Destination == PrintDestination.Printer.Id) ? string.Format(MiscText.CannotPrint, QueryEvent.GetEventTitle(controller.GetEventDB(), " "))
                                                                        : MiscText.CannotExport;
        }

        /// <summary>
        /// Tells who draws the pages, who reduces the depth of their colors, in which colors, and how finely.
        /// </summary>
        /// <param name="route">The route.</param>
        /// <param name="settings">Its settings.</param>
        /// <param name="presentation">The presentation, or null on a route that does not draw one.</param>
        /// <param name="targetDevice">The device for which NotPurplePen makes the dots.</param>
        public static IEnumerable<TextReference> DescribeEffects(PrintRoute route, RouteSettings settings, MapPresentation? presentation, DeviceProfile targetDevice)
        {
            RouteEffects effects = route.FindEffects(settings, presentation, targetDevice);
            if (effects.Handoff == PrintHandoff.Data) {
                yield return new TextReference("PrintAndExport_effect_Data");
                yield break;
            }

            yield return new TextReference((effects.Handoff == PrintHandoff.Vector) ? "PrintAndExport_effect_ReaderDraws" : "PrintAndExport_effect_ApplicationDraws");
            if (effects.Handoff == PrintHandoff.ReducedRaster)
                yield return new TextReference("PrintAndExport_effect_MethodsApply");
            else if (effects.Handoff == PrintHandoff.Raster && route.Destination.Kind == PrintDestinationKind.Printer)
                yield return new TextReference("PrintAndExport_effect_DriverReducesDepth");
            yield return new TextReference("PrintAndExport_effect_" + effects.Colors);
            if (!effects.SamplesPerInch.IsEmpty)
                yield return new TextReference("PrintAndExport_samples", effects.SamplesPerInch.Width, effects.SamplesPerInch.Height);
        }
    }
}
