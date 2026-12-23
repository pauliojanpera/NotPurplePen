// MapColorAnswerChoice.cs
//
// The choice of an IOF color, or of another answer of the map color identification.

using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using PurplePen.MapModel;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The choice of an answer: one of a list, or an IOF color of the percentages that the user gives to the base colors.
    /// </summary>
    public class MapColorAnswerChoice : ObservableObject
    {
        /// <summary>The options of an IOF color: the IOF colors in the order of the IOF, and percentages.</summary>
        public static readonly IReadOnlyList<MapColorAnswerOption> IofColors =
            MapColorAnswerOption.Standard.Where(option => option.Answer?.IofColor is not null || option.Input == MapColorAnswerInput.Percentages).ToArray();

        private MapColorAnswerOption? selectedOption;

        /// <summary>
        /// Makes a choice.
        /// </summary>
        /// <param name="options">The options.</param>
        /// <param name="answer">The answer that is selected at first, which can be another one than the options have, or null.</param>
        public MapColorAnswerChoice(IReadOnlyList<MapColorAnswerOption> options, MapColorAnswer? answer)
        {
            selectedOption = (answer != null) ? options.FirstOrDefault(option => option.IsOptionOf(answer)) ?? new MapColorAnswerOption(answer) : null;
            Options = (selectedOption == null || options.Contains(selectedOption)) ? options : options.Prepend(selectedOption).ToArray();
            foreach (BaseColorPercentage percentage in Percentages)
                percentage.PropertyChanged += (sender, e) => OnAnswerChanged();
        }

        /// <summary>The options: those of the choice, and the first answer when it was not one of them.</summary>
        public IReadOnlyList<MapColorAnswerOption> Options { get; }

        /// <summary>The option that is selected, or null.</summary>
        public MapColorAnswerOption? SelectedOption
        {
            get => selectedOption;
            set {
                MapColorAnswerOption? previous = selectedOption;
                if (value == null || value == previous)
                    return;
                selectedOption = value;
                if (HasPercentages) {
                    foreach (BaseColorPercentage percentage in Percentages)
                        percentage.Percentage = previous?.Answer?.IofColor?.Parts.FirstOrDefault(part => part.BaseColor == percentage.BaseColor).Percentage ?? 0;
                }
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasPercentages));
                OnAnswerChanged();
            }
        }

        /// <summary>Whether the user gives the percentages of the base colors.</summary>
        public bool HasPercentages => selectedOption?.Input == MapColorAnswerInput.Percentages;

        /// <summary>The percentages of the base colors, for an IOF color that is not one of the options.</summary>
        public IReadOnlyList<BaseColorPercentage> Percentages { get; } = Colorant.IofBaseColors.Select(baseColor => new BaseColorPercentage(baseColor)).ToArray();

        /// <summary>The answer, or null when no option is selected, and when no base color has a percentage.</summary>
        public virtual MapColorAnswer? Answer
        {
            get {
                if (!HasPercentages)
                    return selectedOption?.Answer;
                IofColorPart[] parts = Percentages.Where(percentage => percentage.Percentage > 0).Select(percentage => new IofColorPart(percentage.BaseColor, percentage.Percentage)).ToArray();
                return (parts.Length > 0) ? new MapColorAnswer(new IofColor(parts)) : null;
            }
        }

        /// <summary>Tells the view that the user has given another answer.</summary>
        protected virtual void OnAnswerChanged()
        {
            OnPropertyChanged(nameof(Answer));
        }
    }
}
