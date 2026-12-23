// MapColorIdentificationDialogViewModelTests.cs
//
// Tests of the dialog Map Color Identification (MapColorIdentificationDialogViewModel) and of its rows (MapColorRow): the answers
// and the suggestions that it shows, what the user confirms, the percentages of the base colors, and the command that shows it.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using NUnit.Framework;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Shows palette colors in the dialog, and answers the question which IOF color each is.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class MapColorIdentificationDialogViewModelTests
    {
        private static readonly PaletteColorKey contour = new PaletteColorKey("PMS471_Ruskea", 1), road = new PaletteColorKey("Tien täyttö", 2),
            mixture = new PaletteColorKey("Yellow 50%/Green 20%", 3), club = new PaletteColorKey("Seuran sininen", 4), other = new PaletteColorKey("Of another map", 5);

        // The dialog of the plan (/id/148): a suggestion, a confirmed answer, a suggestion that is none of the IOF colors of the list, and
        // a palette color without a suggestion.
        private static MapColorIdentificationDialogViewModel OpenDialog()
        {
            MapColorIdentificationDialogViewModel dialog = new MapColorIdentificationDialogViewModel();
            dialog.SetColors(new[] {
                CreateColor(contour, "Brown 100%", "101", "102"), CreateColor(road, "Brown 30%", "502"), CreateColor(mixture, "Yellow 50% + Green 20%"), CreateColor(club, null),
            }, new MapColorIdentification(new Dictionary<PaletteColorKey, MapColorAnswer> { { road, Answer("Brown 50%") }, { other, MapColorAnswer.OwnColor } }));
            return dialog;
        }

        private static MapColorToIdentify CreateColor(PaletteColorKey key, string? suggestion, params string[] symbolNumbers)
        {
            return new MapColorToIdentify(key, Color.Orange, symbolNumbers, (suggestion != null) ? new MapColorSuggestion(Answer(suggestion), MapColorSuggestionSource.Name) : null);
        }

        private static MapColorAnswer Answer(string iofColor)
        {
            return new MapColorAnswer(IofColor.FromName(iofColor));
        }

        /// <summary>
        /// A row shows the confirmed answer before the suggestion, and tells which it is. The answers that are not in the list of the IOF
        /// are in the list of their row. The identification has only what is confirmed, and the answers that no row shows.
        /// </summary>
        [Test]
        public void RowsShowTheConfirmedAnswersAndTheSuggestions()
        {
            MapColorIdentificationDialogViewModel dialog = OpenDialog();
            Assert.That(dialog.Rows.Select(row => $"{row.Name} | {row.SymbolNumbers} | {row.SelectedOption?.Name} | {row.State}"), Is.EqualTo(new[] {
                "PMS471_Ruskea | 101, 102 | IofColor_Part(IofColor_Brown, 100) | MapColorIdentificationDialog_suggested_Text",
                "Tien täyttö | 502 | IofColor_Part(IofColor_Brown, 50) | MapColorIdentificationDialog_confirmed_Text",
                "Yellow 50%/Green 20% | – | IofColor_Mixture(IofColor_Part(IofColor_Yellow, 50), IofColor_Part(IofColor_Green, 20)) | MapColorIdentificationDialog_suggested_Text",
                "Seuran sininen | – |  | ",
            }));
            Assert.That(dialog.Rows.Select(row => row.Options.Count), Is.EqualTo(new[] { 28, 28, 29, 28 }));
            Assert.That(dialog.Rows.All(row => row.SelectedOption == null || row.Options.Contains(row.SelectedOption)));
            Assert.That(dialog.Rows[0].DisplayColor, Is.EqualTo(Color.Orange));
            Assert.That(dialog.Identification, Is.EqualTo(new MapColorIdentification(new Dictionary<PaletteColorKey, MapColorAnswer> { { road, Answer("Brown 50%") }, { other, MapColorAnswer.OwnColor } })));
        }

        /// <summary>The options are an own color without and with an RGB value, the 25 IOF colors in the order of the IOF, and percentages.</summary>
        [Test]
        public void OptionsAreInTheOrderOfTheIof()
        {
            IReadOnlyList<MapColorAnswerOption> options = OpenDialog().Rows[0].Options;
            Assert.That(options[0].Answer, Is.EqualTo(MapColorAnswer.OwnColor));
            Assert.That(options[1].Input, Is.EqualTo(MapColorAnswerInput.OwnShade));
            Assert.That(options.Skip(2).Take(25).Select(option => option.Answer!.IofColor), Is.EqualTo(IofColor.StandardColors));
            Assert.That(options[27].Input, Is.EqualTo(MapColorAnswerInput.Percentages));
        }

        /// <summary>
        /// The user can give an own color its shade as an RGB value, which begins from the palette color as the map view shows it. A row
        /// whose answer has a shade shows it, also when the answer is a suggestion from the memory.
        /// </summary>
        [Test]
        public void OwnColorCanHaveAShade()
        {
            MapColorRow row = OpenDialog().Rows[0];
            Assert.That(row.HasOwnShade, Is.False);
            row.SelectedOption = row.Options.Single(option => option.Input == MapColorAnswerInput.OwnShade);
            Assert.That(row.HasOwnShade, Is.True);
            Assert.That(row.Answer, Is.EqualTo(new MapColorAnswer(Color.Orange)));
            Assert.That(row.IsConfirmed, Is.True);

            (row.Red, row.Green, row.Blue) = (26, 153, 51);
            Assert.That(row.OwnShade, Is.EqualTo(Color.FromArgb(26, 153, 51)));
            Assert.That(row.Answer!.ToString(), Is.EqualTo("own color 1A9933"));

            MapColorIdentificationDialogViewModel again = new MapColorIdentificationDialogViewModel();
            again.SetColors(new[] { new MapColorToIdentify(contour, Color.Orange, new[] { "101" }, null) }, new MapColorIdentification(new[] { KeyValuePair.Create(contour, row.Answer!) }));
            MapColorRow confirmed = again.Rows.Single();
            Assert.That((confirmed.HasOwnShade, confirmed.IsConfirmed, confirmed.OwnShade), Is.EqualTo((true, true, Color.FromArgb(26, 153, 51))));
            Assert.That(again.Identification.GetAnswer(contour), Is.EqualTo(row.Answer));

            again.SetColors(new[] { new MapColorToIdentify(contour, Color.Orange, new[] { "101" }, new MapColorSuggestion(row.Answer!, MapColorSuggestionSource.Memory)) }, MapColorIdentification.None);
            MapColorRow suggested = again.Rows.Single();
            Assert.That((suggested.HasOwnShade, suggested.IsConfirmed, suggested.OwnShade), Is.EqualTo((true, false, Color.FromArgb(26, 153, 51))));
        }

        /// <summary>The button confirms the suggestions of all the rows, and is not available without a suggestion.</summary>
        [Test]
        public void ConfirmSuggestionsConfirmsAllAtOnce()
        {
            MapColorIdentificationDialogViewModel dialog = OpenDialog();
            int changes = 0;
            dialog.ConfirmSuggestionsCommand.CanExecuteChanged += (sender, e) => ++changes;
            Assert.That(dialog.ConfirmSuggestionsCommand.CanExecute(null), Is.True);

            dialog.ConfirmSuggestionsCommand.Execute(null);
            Assert.That(dialog.ConfirmSuggestionsCommand.CanExecute(null), Is.False);
            Assert.That(changes, Is.GreaterThan(0));
            Assert.That(dialog.Rows.Select(row => row.IsConfirmed), Is.EqualTo(new[] { true, true, true, false }));
            Assert.That(dialog.Identification, Is.EqualTo(new MapColorIdentification(new Dictionary<PaletteColorKey, MapColorAnswer> {
                { contour, Answer("Brown 100%") }, { road, Answer("Brown 50%") }, { mixture, Answer("Yellow 50% + Green 20%") }, { other, MapColorAnswer.OwnColor } })));

            dialog.Rows[1].IsConfirmed = false;
            Assert.That(dialog.ConfirmSuggestionsCommand.CanExecute(null), Is.True);
            Assert.That(dialog.Identification.GetAnswer(road), Is.Null);
        }

        /// <summary>An answer that the user selects is confirmed. Several palette colors can be the same IOF color.</summary>
        [Test]
        public void SelectedAnswerIsConfirmed()
        {
            MapColorIdentificationDialogViewModel dialog = OpenDialog();
            foreach (MapColorRow row in dialog.Rows.Skip(2)) {
                row.SelectedOption = row.Options.Single(option => Answer("Brown 50%").Equals(option.Answer));
                Assert.That(row.IsConfirmed, Is.True);
            }
            dialog.Rows[0].SelectedOption = dialog.Rows[0].Options[0];
            Assert.That(dialog.Identification.Answers.Select(answer => answer.Key.Name + ": " + answer.Value),
                Is.EqualTo(new[] { "PMS471_Ruskea: own color", "Tien täyttö: Brown 50%", "Yellow 50%/Green 20%: Brown 50%", "Seuran sininen: Brown 50%", "Of another map: own color" }));

            dialog.Rows[0].SelectedOption = null;
            Assert.That(dialog.Rows[0].Answer, Is.EqualTo(MapColorAnswer.OwnColor), "a list that is closed selects nothing");
        }

        /// <summary>
        /// The percentages begin from the answer that the row had. Without a percentage, the row has no answer, and it is not white.
        /// </summary>
        [Test]
        public void PercentagesMakeAnIofColor()
        {
            MapColorIdentificationDialogViewModel dialog = OpenDialog();
            MapColorRow row = dialog.Rows[2];
            row.SelectedOption = row.Options.Last();
            Assert.That(row.HasPercentages, Is.True);
            Assert.That(row.Answer, Is.EqualTo(Answer("Yellow 50% + Green 20%")));
            Assert.That(row.IsConfirmed, Is.True);

            BaseColorPercentage FindPercentage(string baseColor) => row.Percentages.Single(percentage => percentage.BaseColor.Name == baseColor);
            FindPercentage("Green").Percentage = 0;
            FindPercentage("Green for Ski-O").Percentage = 35;
            Assert.That(dialog.Identification.GetAnswer(mixture), Is.EqualTo(Answer("Yellow 50% + Green for Ski-O 35%")));

            FindPercentage("Yellow").Percentage = 0;
            FindPercentage("Green for Ski-O").Percentage = 0;
            Assert.That(row.HasAnswer, Is.False);
            Assert.That(row.State, Is.Null);
            Assert.That(dialog.Identification.GetAnswer(mixture), Is.Null);

            row.SelectedOption = row.Options[0];
            Assert.That(row.HasPercentages, Is.False);
        }

        /// <summary>Each text that the dialog names is in English and in Finnish.</summary>
        [Test]
        public void TextsAreInEnglishAndInFinnish()
        {
            MapColorIdentificationDialogViewModel dialog = OpenDialog();
            IEnumerable<TextReference> texts = dialog.Rows.SelectMany(row => row.Options.Select(option => option.Name).Concat(row.Percentages.Select(percentage => percentage.Name)).Append(row.State ?? row.Options[0].Name));
            string[] keys = texts.SelectMany(ListKeys).Distinct().ToArray();
            Assert.That(keys, Has.Length.EqualTo(9 + 3 + 2 + 3 + 2), "the base colors, the mixtures with a name, a part and a mixture, the three other options, and the two states");
            foreach (string file in new[] { "UIText.resx", "UIText.fi.resx" }) {
                HashSet<string> names = XDocument.Load(Path.Combine(OpenEvent.FindSources(), "AvPurplePen", file)).Root!.Elements("data").Select(data => data.Attribute("name")!.Value).ToHashSet();
                Assert.That(keys.Where(key => !names.Contains(key)), Is.Empty, file);
            }
        }

        private static IEnumerable<string> ListKeys(TextReference text)
        {
            return text.Arguments.OfType<TextReference>().SelectMany(ListKeys).Prepend(text.Key!);
        }

        /// <summary>
        /// The command shows the dialog, and OK gives the confirmed answers to the event. Cancel changes nothing. Without a map that has
        /// palette colors, the command is not available.
        /// </summary>
        [Test]
        public async Task CommandShowsTheDialogForAMapWithPaletteColors()
        {
            using OpenEvent openEvent = await OpenEvent.OpenAsync();
            Assert.That(openEvent.ViewModel.IdentifyMapColorsCommand.CanExecute(null), Is.True);
            bool isAccepted = false;
            openEvent.Answer = viewModel => {
                MapColorIdentificationDialogViewModel dialog = (MapColorIdentificationDialogViewModel)viewModel;
                Assert.That(dialog.Rows, Has.Count.EqualTo(35));
                dialog.ConfirmSuggestionsCommand.Execute(null);
                return Task.FromResult(isAccepted);
            };
            await openEvent.ViewModel.IdentifyMapColorsCommand.ExecuteAsync(null);
            Assert.That(openEvent.Controller.GetMapColorIdentification().IsEmpty, Is.True, "Cancel");

            isAccepted = true;
            await openEvent.ViewModel.IdentifyMapColorsCommand.ExecuteAsync(null);
            Assert.That(openEvent.Controller.GetMapColorIdentification().GetAnswer(new PaletteColorKey("Brown", 4)), Is.EqualTo(Answer("Brown 100%")));

            openEvent.Controller.ChangeMapFile(MapType.Bitmap, Path.Combine(OpenEvent.FindSources(), "MapModel", "TestFiles", "bitmaps", "Waterfall.png"), 10000, 100);
            openEvent.ViewModel.UpdateStateOnIdle();
            Assert.That(openEvent.ViewModel.IdentifyMapColorsCommand.CanExecute(null), Is.False, "an image");
        }
    }
}
