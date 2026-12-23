// MapColorIdentificationDialogViewModel.cs
//
// The view model of the dialog Map Color Identification: which IOF color each palette color of the maps is. The program
// suggests an answer, and the user confirms it or gives another.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Drawing;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PurplePen.Graphics2D;
using PurplePen.MapModel;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// An answer that a row of the dialog offers: an IOF color, an own color, or the percentages that the user gives.
    /// </summary>
    public sealed class MapColorAnswerOption
    {
        /// <summary>The answers that each row offers: an own color, the IOF colors in the order of the IOF, and percentages.</summary>
        public static readonly IReadOnlyList<MapColorAnswerOption> Standard = new MapColorAnswerOption[] { new MapColorAnswerOption(MapColorAnswer.OwnColor) }
            .Concat(IofColor.StandardColors.Select(iofColor => new MapColorAnswerOption(new MapColorAnswer(iofColor)))).Append(new MapColorAnswerOption(null)).ToArray();

        /// <summary>
        /// Makes an option.
        /// </summary>
        /// <param name="answer">The answer, or null for the percentages that the user gives.</param>
        public MapColorAnswerOption(MapColorAnswer? answer)
        {
            Answer = answer;
        }

        /// <summary>The answer, or null for the percentages that the user gives.</summary>
        public MapColorAnswer? Answer { get; }

        /// <summary>The name of the option.</summary>
        public TextReference Name => Answer switch {
            null => new TextReference("MapColorIdentificationDialog_percentages_Text"),
            { IsOwnColor: true } => new TextReference("MapColorIdentificationDialog_ownColor_Text"),
            _ => NameOf(Answer.IofColor),
        };

        /// <summary>
        /// The name of a base color of the IOF.
        /// </summary>
        /// <param name="baseColor">The base color.</param>
        public static TextReference NameOf(Colorant baseColor)
        {
            return new TextReference("IofColor_" + string.Concat(baseColor.Name.Split(' ', '-').Select(word => char.ToUpperInvariant(word[0]) + word.Substring(1))));
        }

        /// <summary>
        /// The name of an IOF color: a mixture that has a name of its own, or the base colors with their percentages.
        /// </summary>
        /// <param name="iofColor">The IOF color.</param>
        private static TextReference NameOf(IofColor iofColor)
        {
            if (iofColor.Equals(IofColor.White))
                return new TextReference("IofColor_White");
            if (iofColor.Equals(IofColor.OliveGreen))
                return new TextReference("IofColor_OliveGreen");
            if (iofColor.Equals(IofColor.DarkGreen))
                return new TextReference("IofColor_DarkGreen");
            return iofColor.Parts.Select(part => new TextReference("IofColor_Part", NameOf(part.BaseColor), part.Percentage))
                .Aggregate((first, second) => new TextReference("IofColor_Mixture", first, second));
        }
    }

    /// <summary>
    /// The percentage of a base color in an IOF color that the user makes.
    /// </summary>
    public partial class BaseColorPercentage : ObservableObject
    {
        /// <summary>
        /// Makes the percentage of a base color, at first 0.
        /// </summary>
        /// <param name="baseColor">The base color.</param>
        public BaseColorPercentage(Colorant baseColor)
        {
            BaseColor = baseColor;
        }

        /// <summary>The base color.</summary>
        public Colorant BaseColor { get; }

        /// <summary>The name of the base color.</summary>
        public TextReference Name => MapColorAnswerOption.NameOf(BaseColor);

        /// <summary>The percentage, from 0, when the IOF color does not have the base color, to 100.</summary>
        [ObservableProperty]
        private int percentage;
    }

    /// <summary>
    /// A row of the dialog: a palette color, and the answer that it has. The answer is a suggestion until the user confirms it, and
    /// an answer that the user gives is confirmed.
    /// </summary>
    public partial class MapColorRow : ObservableObject
    {
        private MapColorAnswerOption? selectedOption;

        /// <summary>
        /// Makes the row of a palette color.
        /// </summary>
        /// <param name="color">The palette color, with a suggestion or without one.</param>
        /// <param name="confirmedAnswer">The answer that the user has confirmed, or null.</param>
        /// <param name="colorConverter">The conversion in which the map view shows the palette color.</param>
        public MapColorRow(MapColorToIdentify color, MapColorAnswer? confirmedAnswer, IColorConverter colorConverter)
        {
            Key = color.Key;
            DisplayColor = color.ColorValue.ToDisplayColor(colorConverter);
            SymbolNumbers = (color.SymbolNumbers.Count > 0) ? string.Join(", ", color.SymbolNumbers) : "–";

            MapColorAnswer? answer = confirmedAnswer ?? color.Suggestion?.Answer;
            MapColorAnswerOption? option = MapColorAnswerOption.Standard.FirstOrDefault(standard => answer != null && answer.Equals(standard.Answer));
            if (answer != null && option == null) {
                option = new MapColorAnswerOption(answer);
                Options = MapColorAnswerOption.Standard.Prepend(option).ToArray();
            }
            selectedOption = option;
            isConfirmed = confirmedAnswer != null;
            foreach (BaseColorPercentage percentage in Percentages)
                percentage.PropertyChanged += (sender, e) => TakeAnswer();
        }

        /// <summary>The name and the OCAD id of the palette color.</summary>
        public PaletteColorKey Key { get; }

        /// <summary>The name of the palette color.</summary>
        public string Name => Key.Name;

        /// <summary>The palette color as the map view shows it.</summary>
        public Color DisplayColor { get; }

        /// <summary>The numbers of the symbols that the palette color draws, or a dash.</summary>
        public string SymbolNumbers { get; }

        /// <summary>The answers that the row offers: the standard ones, and an answer of the row that is not one of them.</summary>
        public IReadOnlyList<MapColorAnswerOption> Options { get; } = MapColorAnswerOption.Standard;

        /// <summary>The answer that is selected, or null. An answer that the user selects is confirmed.</summary>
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
                TakeAnswer();
            }
        }

        /// <summary>Whether the user gives the percentages of the base colors.</summary>
        public bool HasPercentages => selectedOption != null && selectedOption.Answer == null;

        /// <summary>The percentages of the base colors, for an answer that is not one of the options.</summary>
        public IReadOnlyList<BaseColorPercentage> Percentages { get; } = Colorant.IofBaseColors.Select(baseColor => new BaseColorPercentage(baseColor)).ToArray();

        /// <summary>The answer, or null when no option is selected, and when no base color has a percentage.</summary>
        public MapColorAnswer? Answer
        {
            get {
                if (!HasPercentages)
                    return selectedOption?.Answer;
                IofColorPart[] parts = Percentages.Where(percentage => percentage.Percentage > 0).Select(percentage => new IofColorPart(percentage.BaseColor, percentage.Percentage)).ToArray();
                return (parts.Length > 0) ? new MapColorAnswer(new IofColor(parts)) : null;
            }
        }

        /// <summary>Whether the row has an answer.</summary>
        public bool HasAnswer => Answer != null;

        /// <summary>Whether the user has confirmed the answer. Otherwise it is only a suggestion.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(State), nameof(IsSuggested))]
        private bool isConfirmed;

        /// <summary>Whether the row has an answer that the user has not confirmed.</summary>
        public bool IsSuggested => HasAnswer && !IsConfirmed;

        /// <summary>The text that tells whether the answer is confirmed or suggested, or null without an answer.</summary>
        public TextReference? State => HasAnswer ? new TextReference(IsConfirmed ? "MapColorIdentificationDialog_confirmed_Text" : "MapColorIdentificationDialog_suggested_Text") : null;

        // Take the answer that the user has given, which is confirmed.
        private void TakeAnswer()
        {
            IsConfirmed = HasAnswer;
            OnPropertyChanged(nameof(Answer));
            OnPropertyChanged(nameof(HasAnswer));
            OnPropertyChanged(nameof(IsSuggested));
            OnPropertyChanged(nameof(State));
        }
    }

    /// <summary>
    /// The dialog Map Color Identification: the palette colors that the symbols of the background map and of its templates use, from
    /// top to bottom, and which IOF color each is. The caller fills the rows with SetColors, and reads Identification after OK.
    /// </summary>
    public partial class MapColorIdentificationDialogViewModel : ViewModelBase
    {
        // The answers of palette colors that no row shows, as those of a map that the event had before.
        private KeyValuePair<PaletteColorKey, MapColorAnswer>[] otherAnswers = Array.Empty<KeyValuePair<PaletteColorKey, MapColorAnswer>>();

        /// <summary>The rows, one for each palette color.</summary>
        public ObservableCollection<MapColorRow> Rows { get; } = new ObservableCollection<MapColorRow>();

        /// <summary>
        /// Fills the rows with the palette colors, and with the answers that the event has or else the suggestions.
        /// </summary>
        /// <param name="colors">The palette colors, from top to bottom.</param>
        /// <param name="identification">The answers of the event.</param>
        /// <param name="colorConverter">The conversion in which the map view shows the palette colors.</param>
        public void SetColors(IEnumerable<MapColorToIdentify> colors, MapColorIdentification identification, IColorConverter colorConverter)
        {
            Rows.Clear();
            foreach (MapColorToIdentify color in colors) {
                MapColorRow row = new MapColorRow(color, identification.GetAnswer(color.Key), colorConverter);
                row.PropertyChanged += (sender, e) => {
                    if (e.PropertyName == nameof(MapColorRow.IsSuggested))
                        ConfirmSuggestionsCommand.NotifyCanExecuteChanged();
                };
                Rows.Add(row);
            }
            otherAnswers = identification.Answers.Where(answer => Rows.All(row => !row.Key.Equals(answer.Key))).ToArray();
            ConfirmSuggestionsCommand.NotifyCanExecuteChanged();
        }

        /// <summary>Whether a row has an answer that the user has not confirmed.</summary>
        public bool HasSuggestions => Rows.Any(row => row.IsSuggested);

        /// <summary>
        /// Confirms the suggestions of all the rows.
        /// </summary>
        [RelayCommand(CanExecute = nameof(HasSuggestions))]
        private void ConfirmSuggestions()
        {
            foreach (MapColorRow row in Rows.Where(row => row.IsSuggested))
                row.IsConfirmed = true;
        }

        /// <summary>The answers that the user has confirmed, with those of the palette colors that no row shows.</summary>
        public MapColorIdentification Identification =>
            new MapColorIdentification(Rows.Where(row => row.HasAnswer && row.IsConfirmed).Select(row => KeyValuePair.Create(row.Key, row.Answer!)).Concat(otherAnswers));
    }
}
