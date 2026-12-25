// RequestDialogs.cs
//
// What the user sees of a request apart from its choices: what its route does, its print preview, and why it failed.

using System.Collections.Generic;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// Shows the preview and the error of a request, and describes what its route does.
    /// </summary>
    internal static class RequestDialogs
    {
        /// <summary>
        /// Shows the pages of a request in the print preview, in the colors of its output, or why they cannot be drawn.
        /// </summary>
        /// <param name="runner">The prints and the exports of the open event.</param>
        /// <param name="controller">The controller, which has the event.</param>
        /// <param name="request">The request, whose route has a preview.</param>
        public static async Task ShowPreviewAsync(PrintAndExportRunner runner, Controller controller, PrintAndExportRequest request)
        {
            // The resolution of a PDF stands for that of a printer too.
            using RecordingPrintTarget printTarget = new RecordingPrintTarget(PdfPrintTarget.PdfDpi);
            PrintAndExportResult result = runner.DrawPreview(request, printTarget);
            if (result.Status == PrintAndExportStatus.Failed)
                await ShowErrorAsync(controller, request, result);
            else
                await Services.DialogService.ShowDialogAsync(new PrintPreviewDialogViewModel { PrintTarget = printTarget, ColorConverter = runner.FindColorConverter(request) });
        }

        /// <summary>
        /// Shows why a request failed.
        /// </summary>
        /// <param name="controller">The controller, which has the event.</param>
        /// <param name="request">The request.</param>
        /// <param name="result">The result of the request.</param>
        public static async Task ShowErrorAsync(Controller controller, PrintAndExportRequest request, PrintAndExportResult result)
        {
            string message = (request.Destination == PrintDestination.Printer.Id) ? string.Format(MiscText.CannotPrint, QueryEvent.GetEventTitle(controller.GetEventDB(), " "))
                                                                                  : MiscText.CannotExport;
            await Services.DialogService.ShowDialogAsync(new MessageBoxDialogViewModel {
                Message = message + "\r\n\r\n" + result.Error.Message,
                Buttons = MessageBoxButtons.Ok,
                DefaultButton = MessageBoxButton.Ok,
                Icon = MessageBoxIcon.Error,
            });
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
