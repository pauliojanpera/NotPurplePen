// SavePresetDialogViewModel.cs
//
// ViewModel for the dialog that saves the choices of the print and export dialog as a preset.

using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// ViewModel for the dialog that asks how to save the choices of the print and export dialog: as a new preset, which needs a
    /// name of its own, or in another preset. When the dialog returns true, the caller reads IsNew, and then Name or PresetIndex.
    /// </summary>
    public partial class SavePresetDialogViewModel : ViewModelBase
    {
        private readonly Func<string, bool> isNameUsed;

        /// <summary>
        /// Creates the view model of an empty dialog, for the designer.
        /// </summary>
        public SavePresetDialogViewModel() : this(name => false, new[] { TextReference.Literal("Preset") })
        {
        }

        /// <summary>
        /// Creates the view model.
        /// </summary>
        /// <param name="isNameUsed">Tells whether a preset has a name.</param>
        /// <param name="presetNames">The names of the presets in which the choices can be saved.</param>
        public SavePresetDialogViewModel(Func<string, bool> isNameUsed, IReadOnlyList<TextReference> presetNames)
        {
            this.isNameUsed = isNameUsed;
            PresetNames = presetNames;
        }

        /// <summary>The names of the presets in which the choices can be saved.</summary>
        public IReadOnlyList<TextReference> PresetNames { get; }

        /// <summary>Whether there is a preset in which the choices can be saved.</summary>
        public bool HasPresets => PresetNames.Count > 0;

        /// <summary>Whether the choices are saved as a new preset. If not, they are added to the selected one.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasUsedName), nameof(UsedNameOpacity), nameof(CanSave))]
        private bool isNew = true;

        /// <summary>The name of the new preset.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasUsedName), nameof(UsedNameOpacity), nameof(CanSave))]
        private string name = "";

        /// <summary>The index of the preset in which the choices are saved.</summary>
        [ObservableProperty]
        private int presetIndex;

        /// <summary>Whether another preset has the name of the new one.</summary>
        public bool HasUsedName => IsNew && isNameUsed(Name.Trim());

        /// <summary>The opacity of the text that tells about the used name. The text keeps its place in the dialog.</summary>
        public double UsedNameOpacity => HasUsedName ? 1.0 : 0.0;

        /// <summary>Whether the dialog can save the choices.</summary>
        public bool CanSave => !IsNew || (Name.Trim().Length > 0 && !HasUsedName);
    }
}
