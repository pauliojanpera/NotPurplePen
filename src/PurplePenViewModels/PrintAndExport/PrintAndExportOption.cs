// PrintAndExportOption.cs
//
// One of the values that a step of the recipe panel shows.

using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// An option among options that exclude each other. It holds no state: what has the choices tells whether it is selected, and selects it.
    /// </summary>
    public class PrintAndExportOption : ObservableObject
    {
        private readonly Func<bool> isSelected;
        private readonly Action select;
        private readonly Func<TextReference?> describe;
        private readonly Func<TextReference?> describeObstacle;
        private readonly Func<PrintAndExportTabViewModel?> findPart;

        // The option below this one, or null for the last one of a list.
        private PrintAndExportOption? next;

        /// <summary>
        /// Creates an option.
        /// </summary>
        /// <param name="groupName">The name of the group of the options that exclude each other.</param>
        /// <param name="name">Its name.</param>
        /// <param name="isSelected">Tells whether the option is selected.</param>
        /// <param name="select">Selects the option.</param>
        /// <param name="describe">Tells what the option does, or gives null for one that needs no description.</param>
        /// <param name="describeObstacle">Tells why the user cannot select the option, or gives null when the user can.</param>
        /// <param name="findPart">Finds the part of the step whose questions refine the option, or gives null when the user sees none of them below it.</param>
        public PrintAndExportOption(string groupName, TextReference name, Func<bool> isSelected, Action select, Func<TextReference?>? describe = null, Func<TextReference?>? describeObstacle = null,
                                    Func<PrintAndExportTabViewModel?>? findPart = null)
        {
            GroupName = groupName;
            Name = name;
            this.isSelected = isSelected;
            this.select = select;
            this.describe = describe ?? (() => null);
            this.describeObstacle = describeObstacle ?? (() => null);
            this.findPart = findPart ?? (() => null);
        }

        /// <summary>
        /// Makes a list of options, which the view shows one below the other.
        /// </summary>
        /// <param name="options">The options.</param>
        public static IReadOnlyList<PrintAndExportOption> List(IEnumerable<PrintAndExportOption> options)
        {
            PrintAndExportOption[] list = options.ToArray();
            for (int i = 1; i < list.Length; ++i)
                list[i - 1].next = list[i];
            return list;
        }

        /// <summary>The name of the group of the options that exclude each other.</summary>
        public string GroupName { get; }

        /// <summary>The name of the option.</summary>
        public TextReference Name { get; }

        /// <summary>What the option is in a few words, which the view shows beside the name, or null.</summary>
        public TextReference? Aside { get; init; }

        /// <summary>What the option does, or null.</summary>
        public TextReference? Description => describe();

        /// <summary>Why the user cannot select the option, or null when the user can.</summary>
        public TextReference? Obstacle => describeObstacle();

        /// <summary>Whether the user can select the option.</summary>
        public bool IsAvailable => Obstacle == null;

        /// <summary>Whether the view shows what the option does. The obstacle comes in place of it.</summary>
        public bool HasShownDescription => IsAvailable && Description != null;

        /// <summary>Whether the view shows the obstacle. Options one below the other with the same obstacle show it once, below the last one.</summary>
        public bool HasShownObstacle => Obstacle is TextReference obstacle && !obstacle.Equals(next?.Obstacle);

        /// <summary>Whether the option is selected. Setting true selects it, and another option takes the selection away.</summary>
        public bool IsSelected
        {
            get => isSelected();
            set {
                if (value && !isSelected())
                    select();
            }
        }

        /// <summary>The part of the step whose questions refine the option, which the view shows below it while it is selected, or null.</summary>
        public PrintAndExportTabViewModel? ShownPart => IsSelected ? findPart() : null;

        /// <summary>
        /// Shows what the option does, whether it is selected and whether the user can select it, after the choices changed.
        /// </summary>
        public virtual void Refresh()
        {
            OnPropertyChanged(nameof(IsAvailable));
            OnPropertyChanged(nameof(Description));
            OnPropertyChanged(nameof(HasShownDescription));
            OnPropertyChanged(nameof(Obstacle));
            OnPropertyChanged(nameof(HasShownObstacle));
            OnPropertyChanged(nameof(IsSelected));
            OnPropertyChanged(nameof(ShownPart));
        }
    }
}
