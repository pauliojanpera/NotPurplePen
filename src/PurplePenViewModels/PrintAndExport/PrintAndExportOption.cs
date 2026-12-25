// PrintAndExportOption.cs
//
// One of the values that a step of the recipe panel shows.

using CommunityToolkit.Mvvm.ComponentModel;
using System;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// An option among options that exclude each other. It holds no state: what has the choices tells whether it is selected, and selects it.
    /// </summary>
    public class PrintAndExportOption : ObservableObject
    {
        private readonly Func<bool> isSelected;
        private readonly Action select;
        private readonly Func<TextReference?> describeObstacle;

        /// <summary>
        /// Creates an option.
        /// </summary>
        /// <param name="name">Its name.</param>
        /// <param name="description">What it does, or null for an option that needs no description.</param>
        /// <param name="isSelected">Tells whether the option is selected.</param>
        /// <param name="select">Selects the option.</param>
        /// <param name="describeObstacle">Tells why the user cannot select the option, or gives null when the user can.</param>
        public PrintAndExportOption(TextReference name, TextReference? description, Func<bool> isSelected, Action select, Func<TextReference?>? describeObstacle = null)
        {
            Name = name;
            Description = description;
            this.isSelected = isSelected;
            this.select = select;
            this.describeObstacle = describeObstacle ?? (() => null);
        }

        /// <summary>The name of the option.</summary>
        public TextReference Name { get; }

        /// <summary>What the option does, or null.</summary>
        public TextReference? Description { get; }

        /// <summary>The further choices of the option, which show below it while it is selected, or null.</summary>
        public ViewModelBase? Details { get; init; }

        /// <summary>Whether the view shows the further choices.</summary>
        public bool HasShownDetails => Details != null && IsSelected;

        /// <summary>Why the user cannot select the option, or null when the user can.</summary>
        public TextReference? Obstacle => describeObstacle();

        /// <summary>Whether the user can select the option.</summary>
        public bool IsAvailable => Obstacle == null;

        /// <summary>Whether the view shows what the option does. The obstacle comes in place of it.</summary>
        public bool HasShownDescription => Description != null && IsAvailable;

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
        /// Shows whether the option is selected, and whether the user can select it, after the choices changed.
        /// </summary>
        public virtual void Refresh()
        {
            OnPropertyChanged(nameof(IsAvailable));
            OnPropertyChanged(nameof(HasShownDescription));
            OnPropertyChanged(nameof(HasShownDetails));
            OnPropertyChanged(nameof(Obstacle));
            OnPropertyChanged(nameof(IsSelected));
        }
    }
}
