// PrintDestinationTabViewModel.cs
//
// The choices of the step Destination of the recipe panel: the printer, the files with pages and the files with course data.

using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The destinations that take the content.
    /// </summary>
    public partial class PrintDestinationTabViewModel : PrintAndExportTabViewModel
    {
        private PrintContent? contentOfOptions;     // The content whose destinations the options are.

        /// <summary>
        /// Creates the choices of an empty panel, for the designer.
        /// </summary>
        public PrintDestinationTabViewModel() : this(new RecipePanelViewModel())
        {
        }

        /// <summary>
        /// Creates the choices.
        /// </summary>
        /// <param name="choices">The panel.</param>
        internal PrintDestinationTabViewModel(RecipePanelViewModel choices) : base(choices)
        {
            TargetDevice = new TargetDeviceTabViewModel(choices);
        }

        /// <summary>The choice of the target device, below the depth-reduced TIFF.</summary>
        public TargetDeviceTabViewModel TargetDevice { get; }

        /// <summary>The printer of the operating system, or none when the platform has no printing.</summary>
        public IReadOnlyList<PrintAndExportOption> Printers { get; private set; } = Array.Empty<PrintAndExportOption>();

        /// <summary>The files with pages.</summary>
        public IReadOnlyList<PrintAndExportOption> PageFiles { get; private set; } = Array.Empty<PrintAndExportOption>();

        /// <summary>The files with course data.</summary>
        public IReadOnlyList<PrintAndExportOption> DataFiles { get; private set; } = Array.Empty<PrintAndExportOption>();

        // Can the user select the printer of the operating system as the destination?
        private bool IsPrinterAvailable => Printers.Any(printer => printer.IsAvailable);

        /// <summary>Whether the user selects the printer here.</summary>
        public bool CanChangePrinter => IsPrinterAvailable && Choices.DocumentPrinting?.CanChangePrinter == true;

        /// <summary>Whether the operating system asks for the printer when the request runs.</summary>
        public bool AsksPrinterLater => IsPrinterAvailable && Choices.DocumentPrinting?.CanChangePrinter == false;

        /// <summary>The name of the printer that NotPurplePen has selected.</summary>
        public string PrinterName => CanChangePrinter ? Choices.DocumentPrinting!.CurrentPrinterName ?? "" : "";

        /// <summary>
        /// Shows the dialog of the operating system that selects the printer and its settings.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanChangePrinter))]
        private async Task ChangePrinter()
        {
            if (await Choices.DocumentPrinting!.ChangePrinterDialogAsync()) {
                OnPropertyChanged(nameof(PrinterName));
                Choices.Update(this);
            }
        }

        /// <inheritdoc/>
        internal override void ShowRoute()
        {
            if (contentOfOptions != Template.Content) {
                contentOfOptions = Template.Content;
                IReadOnlyList<PrintRoute> routes = Choices.FindRoutes();
                Printers = CreateOptions(routes.Where(route => route.Destination.Kind == PrintDestinationKind.Printer));
                PageFiles = CreateOptions(routes.Where(route => route.Destination.Kind == PrintDestinationKind.File && route.Template.Handoff != PrintHandoff.Data));
                DataFiles = CreateOptions(routes.Where(route => route.Template.Handoff == PrintHandoff.Data));
            }
            foreach (PrintAndExportOption option in Printers.Concat(PageFiles).Concat(DataFiles))
                option.Refresh();
            ChangePrinterCommand.NotifyCanExecuteChanged();
            TargetDevice.ShowRoute();
            base.ShowRoute();
        }

        /// <inheritdoc/>
        internal override void ShowSummary()
        {
            TargetDevice.ShowSummary();
            base.ShowSummary();
        }

        // The destinations of some routes as options. The user cannot select a destination when the user can select none of its routes.
        // routes: the routes.
        private PrintAndExportOption[] CreateOptions(IEnumerable<PrintRoute> routes)
        {
            return routes.GroupBy(route => route.Destination).Select(ofDestination =>
                new PrintAndExportOption(RecipeNames.OfDestination(ofDestination.Key), null, () => Choices.IsSelected(ofDestination.Key), () => Choices.SelectDestination(ofDestination.Key),
                                         () => ofDestination.Select(Choices.DescribeObstacle).Aggregate((first, second) => (first == null || second == null) ? null : first)) {
                    Details = (ofDestination.Key.Format == PrintFormat.SeparatedTiff) ? TargetDevice : null,
                }).ToArray();
        }

        /// <inheritdoc/>
        protected override IEnumerable<TextReference> DescribeChoices()
        {
            foreach (TextReference targetDevice in TargetDevice.Summary)
                yield return targetDevice;
            bool hasPrinterName = Choices.Route.Destination.Kind == PrintDestinationKind.Printer && PrinterName.Length > 0;
            yield return hasPrinterName ? TextReference.Literal(PrinterName) : RecipeNames.OfDestination(Choices.Route.Destination);
        }
    }
}
