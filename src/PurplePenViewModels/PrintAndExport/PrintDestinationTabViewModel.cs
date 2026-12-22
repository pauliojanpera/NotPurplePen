// PrintDestinationTabViewModel.cs
//
// The tab Destination of the print and export dialog: the presets, the printer, the files with pages and the files with course
// data.

using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The tab of the destinations that take the content, and of the presets of the content, which the user saves and deletes here.
    /// </summary>
    public partial class PrintDestinationTabViewModel : PrintAndExportTabViewModel
    {
        private PrintContent? contentOfOptions;     // The content whose destinations the options are.

        // The outputs of the selected preset, when it has several, with the names that their options have.
        private IReadOnlyList<(PrintAndExportOutput Output, TextReference Name)> namedOutputs = Array.Empty<(PrintAndExportOutput, TextReference)>();
        private IReadOnlyList<PrintAndExportOption> outputOptions = Array.Empty<PrintAndExportOption>();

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

        // ===== The presets =====

        /// <summary>The presets of the content.</summary>
        public IReadOnlyList<PresetOption> Presets { get; private set; } = Array.Empty<PresetOption>();

        /// <summary>Whether a preset is selected.</summary>
        public bool HasPreset => Dialog.SelectedPreset != null;

        /// <summary>Whether the selected preset has several outputs, so that the user can take one out.</summary>
        public bool HasSeveralOutputs => Dialog.SelectedPreset?.Outputs.Count > 1;

        /// <summary>The name of the button that deletes a preset of the user, or makes one of the application again as it was.</summary>
        public TextReference DeletePresetName => ReferToText((Dialog.SelectedPreset?.Original.Id != null) ? "restorePresetButton" : "deletePresetButton");

        /// <summary>
        /// Saves the changes of the selected preset.
        /// </summary>
        [RelayCommand(CanExecute = nameof(IsPresetChanged))]
        private void SavePresetChanges()
        {
            Dialog.SavePresetChanges();
        }

        private bool IsPresetChanged => Dialog.SelectedPreset?.IsChanged == true;

        /// <summary>
        /// Asks for a name, and saves the choices of the dialog as a preset or adds them to another preset.
        /// </summary>
        [RelayCommand]
        private async Task SaveAsPreset()
        {
            PresetOption[] otherPresets = Presets.Where(option => option.IsAvailable && !option.IsSelected).ToArray();
            SavePresetDialogViewModel choice = new SavePresetDialogViewModel(Dialog.IsPresetName, otherPresets.Select(option => option.Name).ToArray());
            if (!await Services.DialogService.ShowDialogAsync(choice))
                return;
            if (choice.IsNew)
                Dialog.SaveAsPreset(choice.Name.Trim());
            else
                Dialog.AddToPreset(otherPresets[choice.PresetIndex].Preset);
        }

        /// <summary>
        /// Takes the output that the tabs show out of the selected preset.
        /// </summary>
        [RelayCommand(CanExecute = nameof(HasSeveralOutputs))]
        private void RemoveOutput()
        {
            Dialog.RemoveOutput();
        }

        /// <summary>
        /// Deletes the selected preset of the user, or makes a preset of the application again as the application has it, after a question.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanDeletePreset))]
        private async Task DeletePreset()
        {
            string? name = Dialog.SelectedPreset!.Original.Name;
            MessageBoxDialogViewModel question = new MessageBoxDialogViewModel {
                Message = (name != null) ? string.Format(MiscText.DeletePresetQuestion, name) : MiscText.RestorePresetQuestion,
                Buttons = MessageBoxButtons.YesNo,
                DefaultButton = MessageBoxButton.No,
                Icon = MessageBoxIcon.Question,
            };
            await Services.DialogService.ShowDialogAsync(question);
            if (question.ChosenButton == MessageBoxButton.Yes)
                Dialog.DeletePreset();
        }

        private bool CanDeletePreset => HasPreset && (Dialog.SelectedPreset!.Original.Id == null || Dialog.IsPresetSaved || IsPresetChanged);

        /// <summary>
        /// Shows the presets of the content, after the user saved or deleted one.
        /// </summary>
        internal void ShowPresets()
        {
            Presets = Dialog.FindPresets().Select(preset => {
                TextReference names = TextReference.Line(preset.Outputs.Select(output => Dialog.DescribeOutput(output)));
                return new PresetOption(preset, NamePreset(preset), names, Dialog.IsAvailable(preset), () => Dialog.IsChanged(preset),
                                        () => Dialog.SelectedPreset?.Original.Key == preset.Key, () => Dialog.SelectPreset(preset));
            }).ToArray();
            OnPropertyChanged(nameof(Presets));
        }

        private static TextReference NamePreset(PrintAndExportPreset preset)
        {
            return (preset.Id != null) ? ReferToText("preset_" + preset.Id) : TextReference.Literal(preset.Name);
        }

        // Shows whether the presets are changed, and the outputs of the selected preset when it has several. The options of the outputs
        // stay the same while the outputs and their names do.
        private void RefreshPresets()
        {
            (PrintAndExportOutput Output, TextReference Name)[] newOutputs = HasSeveralOutputs ? Dialog.Outputs.Select(output => (output, NameOutput(output))).ToArray()
                                                                                               : Array.Empty<(PrintAndExportOutput, TextReference)>();
            if (!newOutputs.SequenceEqual(namedOutputs)) {
                namedOutputs = newOutputs;
                outputOptions = newOutputs.Select(named => new PrintAndExportOption(named.Name, null, () => Dialog.Output == named.Output, () => Dialog.SelectOutput(named.Output))).ToArray();
            }

            foreach (PrintAndExportOption option in outputOptions)
                option.Refresh();
            foreach (PresetOption option in Presets) {
                option.Refresh();
                option.ShowOutputs(option.IsSelected ? outputOptions : Array.Empty<PrintAndExportOption>());
            }
        }

        // Names an output with the folder of its files.
        // output: the output.
        private TextReference NameOutput(PrintAndExportOutput output)
        {
            IEnumerable<TextReference> folder = (output.Settings.Folder != null) ? ExportFilesTabViewModel.DescribeFolder(output.Settings, Dialog.EventSubfolderName) : Array.Empty<TextReference>();
            return TextReference.Line(folder.Prepend(output.Name));
        }

        /// <inheritdoc/>
        internal override void ShowSummary(bool isOpening)
        {
            base.ShowSummary(isOpening);
            RefreshPresets();
            SavePresetChangesCommand.NotifyCanExecuteChanged();
            RemoveOutputCommand.NotifyCanExecuteChanged();
            DeletePresetCommand.NotifyCanExecuteChanged();
        }

        // ===== The other destinations =====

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
                ShowPresets();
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
                new PrintAndExportOption(PrintAndExportOutput.DescribeName(destination, null), null, () => !HasPreset && Dialog.Route.Destination == destination,
                                         () => Dialog.SelectDestination(destination))).ToArray();
        }

        /// <inheritdoc/>
        protected override IEnumerable<TextReference> DescribeChoices()
        {
            if (HasPreset) {
                yield return NamePreset(Dialog.SelectedPreset!.Original);
                if (IsPresetChanged)
                    yield return ReferToText("presetIsChanged");
                yield break;
            }

            bool hasPrinterName = Dialog.Route.Destination.Kind == PrintDestinationKind.Printer && PrinterName.Length > 0;
            yield return hasPrinterName ? TextReference.Literal(PrinterName) : PrintAndExportOutput.DescribeName(Dialog.Route.Destination, null);
        }
    }
}
