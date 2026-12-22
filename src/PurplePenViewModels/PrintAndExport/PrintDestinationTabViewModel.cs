// PrintDestinationTabViewModel.cs
//
// The tab Destination of the print and export dialog: the printer, the files with pages and the files with course data.

using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The tab of the destinations that take the content.
    /// </summary>
    public partial class PrintDestinationTabViewModel : PrintAndExportTabViewModel
    {
        private PrintContent? contentOfOptions;     // The content whose destinations the options are.

        /// <summary>
        /// Creates the tab of an empty dialog, for the designer.
        /// </summary>
        public PrintDestinationTabViewModel() : this(new PrintAndExportDialogViewModel())
        {
        }

        /// <summary>
        /// Creates the tab.
        /// </summary>
        /// <param name="dialog">The dialog.</param>
        internal PrintDestinationTabViewModel(PrintAndExportDialogViewModel dialog) : base(dialog, "destinationTab")
        {
        }

        /// <summary>The printer of the operating system, or none when the platform has no printing.</summary>
        public IReadOnlyList<PrintAndExportOption> Printers { get; private set; } = Array.Empty<PrintAndExportOption>();

        /// <summary>The files with pages.</summary>
        public IReadOnlyList<PrintAndExportOption> PageFiles { get; private set; } = Array.Empty<PrintAndExportOption>();

        /// <summary>The files with course data.</summary>
        public IReadOnlyList<PrintAndExportOption> DataFiles { get; private set; } = Array.Empty<PrintAndExportOption>();

        /// <summary>Whether NotPurplePen selects the printer. If not, the operating system asks for it.</summary>
        public bool CanChangePrinter => Dialog.DocumentPrinting?.CanChangePrinter == true;

        /// <summary>Whether the operating system asks for the printer when the request runs.</summary>
        public bool AsksPrinterLater => Dialog.DocumentPrinting?.CanChangePrinter == false;

        /// <summary>The name of the printer that NotPurplePen has selected.</summary>
        public string PrinterName => CanChangePrinter ? Dialog.DocumentPrinting!.CurrentPrinterName ?? "" : "";

        /// <summary>
        /// Shows the dialog of the operating system that selects the printer and its settings.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanChangePrinter))]
        private async Task ChangePrinter()
        {
            if (await Dialog.DocumentPrinting!.ChangePrinterDialogAsync()) {
                OnPropertyChanged(nameof(PrinterName));
                Dialog.Update();
            }
        }

        /// <inheritdoc/>
        internal override void ShowRoute()
        {
            if (contentOfOptions != Dialog.Content) {
                contentOfOptions = Dialog.Content;
                IReadOnlyList<PrintRoute> routes = Dialog.FindRoutes();
                Printers = CreateOptions(routes.Where(route => route.Destination.Kind == PrintDestinationKind.Printer));
                PageFiles = CreateOptions(routes.Where(route => route.Destination.Kind == PrintDestinationKind.File && route.Template.Handoff != PrintHandoff.Data));
                DataFiles = CreateOptions(routes.Where(route => route.Template.Handoff == PrintHandoff.Data));
            }
            foreach (PrintAndExportOption option in Printers.Concat(PageFiles).Concat(DataFiles))
                option.Refresh();
            base.ShowRoute();
        }

        // The destinations of some routes as options.
        // routes: the routes.
        private PrintAndExportOption[] CreateOptions(IEnumerable<PrintRoute> routes)
        {
            return routes.Select(route => route.Destination).Distinct().Select(destination =>
                new PrintAndExportOption(NameDestination(destination), null, () => Dialog.Route.Destination == destination, () => Dialog.SelectDestination(destination))).ToArray();
        }

        private static TextReference NameDestination(PrintDestination destination)
        {
            return ReferToText("destination_" + ((destination.Kind == PrintDestinationKind.Printer) ? "Printer" : destination.Format));
        }

        /// <inheritdoc/>
        protected override IEnumerable<TextReference> DescribeChoices()
        {
            bool hasPrinterName = Dialog.Route.Destination.Kind == PrintDestinationKind.Printer && PrinterName.Length > 0;
            yield return hasPrinterName ? TextReference.Literal(PrinterName) : NameDestination(Dialog.Route.Destination);
        }
    }
}
