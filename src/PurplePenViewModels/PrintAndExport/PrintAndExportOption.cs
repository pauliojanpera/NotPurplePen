// PrintAndExportOption.cs
//
// One of the contents, the destinations or the routes that a tab of the print and export dialog shows.

using CommunityToolkit.Mvvm.ComponentModel;
using System;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// An option among options that exclude each other. It holds no state: the dialog tells whether it is selected, and selects it.
    /// </summary>
    public class PrintAndExportOption : ObservableObject
    {
        private readonly Func<bool> isSelected;
        private readonly Action select;

        /// <summary>
        /// Creates an option.
        /// </summary>
        /// <param name="name">Its name.</param>
        /// <param name="description">What it does, or null for an option that needs no description.</param>
        /// <param name="isSelected">Tells whether the dialog has selected the option.</param>
        /// <param name="select">Selects the option.</param>
        public PrintAndExportOption(TextReference name, TextReference? description, Func<bool> isSelected, Action select)
        {
            Name = name;
            Description = description;
            this.isSelected = isSelected;
            this.select = select;
        }

        /// <summary>The name of the option.</summary>
        public TextReference Name { get; }

        /// <summary>What the option does, or null.</summary>
        public TextReference? Description { get; }

        /// <summary>Whether the option is selected. Setting true selects it, and another option takes the selection away.</summary>
        public bool IsSelected
        {
            get => isSelected();
            set {
                if (value && !isSelected())
                    select();
            }
        }

        /// <summary>
        /// Shows whether the option is selected, after the selection changed.
        /// </summary>
        public virtual void Refresh()
        {
            OnPropertyChanged(nameof(IsSelected));
        }
    }
}
