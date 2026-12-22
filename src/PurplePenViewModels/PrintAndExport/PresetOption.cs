// PresetOption.cs
//
// One of the presets among the destinations of the print and export dialog.

using System;
using System.Collections.Generic;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// A preset as an option. It holds no state, as the other options: the dialog tells whether the user has changed the preset.
    /// </summary>
    public sealed class PresetOption : PrintAndExportOption
    {
        private readonly Func<TextReference> nameOutputs;
        private readonly Func<bool> isChanged;

        /// <summary>
        /// Creates an option.
        /// </summary>
        /// <param name="preset">The preset.</param>
        /// <param name="name">Its name.</param>
        /// <param name="nameOutputs">Names its outputs in one line, with the changes of the user.</param>
        /// <param name="isAvailable">Whether its outputs have routes here.</param>
        /// <param name="isChanged">Tells whether the user has changed the preset and has not saved the changes.</param>
        /// <param name="isSelected">Tells whether the dialog has selected the preset.</param>
        /// <param name="select">Selects the preset.</param>
        public PresetOption(PrintAndExportPreset preset, TextReference name, Func<TextReference> nameOutputs, bool isAvailable, Func<bool> isChanged, Func<bool> isSelected, Action select)
            : base(name, null, isSelected, select)
        {
            Preset = preset;
            IsAvailable = isAvailable;
            this.nameOutputs = nameOutputs;
            this.isChanged = isChanged;
        }

        /// <summary>The preset.</summary>
        public PrintAndExportPreset Preset { get; }

        /// <summary>Whether the user can select the preset.</summary>
        public bool IsAvailable { get; }

        /// <summary>Whether the user has changed the preset and has not saved the changes.</summary>
        public bool IsChanged => isChanged();

        /// <summary>The names of the outputs in one line, with the changes of the user.</summary>
        public TextReference OutputNames => nameOutputs();

        /// <summary>The outputs, from which the user selects the one that the tabs show. Only a selected preset with several outputs has them here.</summary>
        public IReadOnlyList<PrintAndExportOption> Outputs { get; private set; } = Array.Empty<PrintAndExportOption>();

        /// <summary>Whether the user selects an output here.</summary>
        public bool HasOutputs => Outputs.Count > 0;

        /// <summary>
        /// Shows the outputs.
        /// </summary>
        /// <param name="outputs">The outputs, or none.</param>
        internal void ShowOutputs(IReadOnlyList<PrintAndExportOption> outputs)
        {
            if (Outputs == outputs)
                return;

            Outputs = outputs;
            OnPropertyChanged(nameof(Outputs));
            OnPropertyChanged(nameof(HasOutputs));
        }

        /// <inheritdoc/>
        public override void Refresh()
        {
            base.Refresh();
            OnPropertyChanged(nameof(IsChanged));
            OnPropertyChanged(nameof(OutputNames));
        }
    }
}
