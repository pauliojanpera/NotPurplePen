// PrintDestinationTabViewModel.cs
//
// The choices of the step Destination of the recipe panel: the printer or files, with the folder of the files, and the device that prints the
// output.

using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The places to which the content can go, with the folder of the files below the files, and the device.
    /// </summary>
    public partial class PrintDestinationTabViewModel : PrintAndExportTabViewModel
    {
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
            Printers = choices.Destinations.Where(destination => destination.Kind == PrintDestinationKind.Printer)
                .Select(printer => CreateOption(printer, () => AsksPrinterLater ? ReferToText("asksPrinterLater") : null)).ToArray();
            DestinationQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.Destination, DescribeDestination);
            Folder = new OutputFolderTabViewModel(choices);
            File = CreateOption(PrintDestination.File, () => TextReference.Line(Choices.FindFormats(PrintDestination.File).Select(RecipeNames.OfFormat)), () => ShowPart(Folder, DestinationQuestion.IsShown));
            TargetDevice = new TargetDeviceTabViewModel(choices);
            Questions = Folder.Questions.Concat(TargetDevice.Questions).Prepend(DestinationQuestion).ToArray();
        }

        /// <summary>Where the content goes.</summary>
        public RecipeQuestionViewModel DestinationQuestion { get; }

        /// <summary>The printer of the operating system, or none when the platform has no printing.</summary>
        public IReadOnlyList<PrintAndExportOption> Printers { get; }

        /// <summary>The files, with the formats in which the other choices let the content go into them.</summary>
        public PrintAndExportOption File { get; }

        /// <summary>The choice of the folder of the files.</summary>
        public OutputFolderTabViewModel Folder { get; }

        /// <summary>The choice of the folder when the application asks it without the destination, or null.</summary>
        public PrintAndExportTabViewModel? FolderWithoutDestination => ShowPart(Folder, !DestinationQuestion.IsShown);

        /// <summary>The target device.</summary>
        public TargetDeviceTabViewModel TargetDevice { get; }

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
            ChangePrinterCommand.NotifyCanExecuteChanged();
            Folder.ShowRoute();
            TargetDevice.ShowRoute();
            base.ShowRoute();
        }

        /// <inheritdoc/>
        internal override void ShowQuestions()
        {
            base.ShowQuestions();
            Folder.ShowQuestions();
            TargetDevice.ShowQuestions();
            foreach (PrintAndExportOption option in Printers.Append(File))
                option.Refresh();
            OnPropertyChanged(nameof(FolderWithoutDestination));
        }

        private PrintAndExportOption CreateOption(PrintDestination destination, Func<TextReference?> describe, Func<PrintAndExportTabViewModel?>? findPart = null)
        {
            return Choices.CreateOption(RecipeQuestion.Destination, destination.Id, RecipeNames.OfDestination(destination), describe, findPart);
        }

        private TextReference DescribeDestination()
        {
            bool hasPrinterName = Choices.Route.Destination.Kind == PrintDestinationKind.Printer && PrinterName.Length > 0;
            return hasPrinterName ? TextReference.Literal(PrinterName) : RecipeNames.OfDestination(Choices.Route.Destination);
        }
    }
}
