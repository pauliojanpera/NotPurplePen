// PrintDestinationTabViewModel.cs
//
// The choices of the step Destination of the recipe panel: the presentation device, and the connection to it.

using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The presentation devices, with the model of the printer below the printer, and the connections, with the print job below the direct one and the
    /// files below the other.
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
            DeviceQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.PresentationDevice, () => RecipeNames.OfDevice(Choices.Recipe.PresentationDevice));
            TargetDevice = new TargetDeviceTabViewModel(choices);
            Devices = PrintAndExportOption.List(Enum.GetValues<PresentationDevice>().Select(device => Choices.CreateOption(
                RecipeQuestion.PresentationDevice, device, RecipeNames.OfDevice(device), findPart: () => ShowPart(TargetDevice, DeviceQuestion.IsShown), aside: RecipeNames.DescribeDevice(device))));

            Job = new PrintJobTabViewModel(choices, () => ConnectionQuestion!.IsShown);
            Files = new ExportFilesTabViewModel(choices);
            ConnectionQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.Connection, DescribeConnection);
            Connections = PrintAndExportOption.List(choices.Connections.Select(connection => Choices.CreateOption(
                RecipeQuestion.Connection, connection, RecipeNames.OfConnection(connection), findPart: () => ShowPart(FindPartOf(connection), ConnectionQuestion.IsShown))));
            Questions = TargetDevice.Questions.Prepend(DeviceQuestion).Append(ConnectionQuestion).Concat(Job.Questions).Concat(Files.Questions).ToArray();
        }

        // ===== The device =====

        /// <summary>On which device the output is seen.</summary>
        public RecipeQuestionViewModel DeviceQuestion { get; }

        /// <summary>The presentation devices, and that there is none.</summary>
        public IReadOnlyList<PrintAndExportOption> Devices { get; }

        /// <summary>The model of the printer.</summary>
        public TargetDeviceTabViewModel TargetDevice { get; }

        /// <summary>The model when the application asks it without the presentation device, or null.</summary>
        public PrintAndExportTabViewModel? TargetDeviceAlone => ShowPart(TargetDevice, !DeviceQuestion.IsShown);

        // ===== The connection =====

        /// <summary>How the output goes to the device.</summary>
        public RecipeQuestionViewModel ConnectionQuestion { get; }

        /// <summary>The connections. A platform without printing has only the files.</summary>
        public IReadOnlyList<PrintAndExportOption> Connections { get; }

        /// <summary>The print job of a direct connection.</summary>
        public PrintJobTabViewModel Job { get; }

        /// <summary>The files.</summary>
        public ExportFilesTabViewModel Files { get; }

        /// <summary>The print job or the files when the application asks something of them without the connection, or null.</summary>
        public PrintAndExportTabViewModel? PartOfConnectionAlone => ShowPart(FindPartOf(Choices.Recipe.Connection), !ConnectionQuestion.IsShown);

        private PrintAndExportTabViewModel FindPartOf(DeviceConnection connection)
        {
            return (connection == DeviceConnection.Direct) ? Job : Files;
        }

        private TextReference DescribeConnection()
        {
            bool hasPrinterName = Choices.Recipe.Connection == DeviceConnection.Direct && Job.PrinterName.Length > 0;
            return hasPrinterName ? TextReference.Literal(Job.PrinterName) : RecipeNames.DescribeConnection(Choices.Recipe.Connection);
        }

        /// <inheritdoc/>
        internal override void ShowRoute()
        {
            TargetDevice.ShowRoute();
            Job.ShowRoute();
            Files.ShowRoute();
            base.ShowRoute();
        }

        /// <inheritdoc/>
        internal override void ShowQuestions()
        {
            base.ShowQuestions();
            TargetDevice.ShowQuestions();
            Job.ShowQuestions();
            Files.ShowQuestions();
            foreach (PrintAndExportOption option in Devices.Concat(Connections))
                option.Refresh();
            OnPropertyChanged(nameof(TargetDeviceAlone));
            OnPropertyChanged(nameof(PartOfConnectionAlone));
        }
    }
}
