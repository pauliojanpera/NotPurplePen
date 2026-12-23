// NewEventSettingsViewModel.cs
//
// The section New Events of the settings window: the settings that a new event and the New Event wizard take their
// defaults from.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The section New Events of the settings window. Its values are the language of the textual control descriptions
    /// of new events (UserSettings.DefaultDescriptionLanguage), one of the languages of the symbol database, and the map
    /// standard and the description standard that the New Event wizard selects first (UserSettings.NewEventMapStandard
    /// and UserSettings.NewEventDescriptionStandard).
    /// </summary>
    public partial class NewEventSettingsViewModel : SettingsSectionViewModel
    {
        /// <summary>The values of the map standards in the user settings.</summary>
        public const string Map2000 = "2000", Map2017 = "2017", MapSprint2019 = "Spr2019";

        /// <summary>The values of the description standards in the user settings.</summary>
        public const string Descriptions2004 = "2004", Descriptions2018 = "2018";

        // The language that the section showed first: the one that a new event gets. The section writes the language
        // only when the user selects another one, so that a setting without a language keeps following the language of
        // the user interface.
        private readonly string? firstLanguageId;

        /// <summary>The languages of the descriptions, sorted by name.</summary>
        public ObservableCollection<SymbolLanguageItem> Languages { get; } = new();

        /// <summary>The selected language of the descriptions.</summary>
        [ObservableProperty]
        private SymbolLanguageItem? selectedLanguage;

        /// <summary>The selected map standard: Map2000, Map2017 or MapSprint2019.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsMap2000), nameof(IsMap2017), nameof(IsMapSprint2019))]
        private string mapStandard = Map2017;

        /// <summary>The selected description standard: Descriptions2004 or Descriptions2018.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsDescriptions2004), nameof(IsDescriptions2018))]
        private string descriptionStandard = Descriptions2018;

        // The radio buttons of the standards. Checking a button selects its standard; a button that is unchecked
        // changes nothing, because its group checks another one.
        public bool IsMap2000 { get => MapStandard == Map2000; set { if (value) MapStandard = Map2000; } }
        public bool IsMap2017 { get => MapStandard == Map2017; set { if (value) MapStandard = Map2017; } }
        public bool IsMapSprint2019 { get => MapStandard == MapSprint2019; set { if (value) MapStandard = MapSprint2019; } }
        public bool IsDescriptions2004 { get => DescriptionStandard == Descriptions2004; set { if (value) DescriptionStandard = Descriptions2004; } }
        public bool IsDescriptions2018 { get => DescriptionStandard == Descriptions2018; set { if (value) DescriptionStandard = Descriptions2018; } }

        /// <summary>
        /// Creates the section without languages and with the newest standards, for the designer.
        /// </summary>
        public NewEventSettingsViewModel()
        {
        }

        /// <summary>
        /// Creates the section with the values that a new event gets: the standards of the user settings
        /// (UserSettings.Current), and the language that Controller.ChooseDefaultDescriptionLanguage chooses. A map
        /// standard that the section does not know is 2000, and a description standard that it does not know is 2004,
        /// as in the New Event wizard.
        /// </summary>
        /// <param name="symbolDB">The symbol database, which has the languages of the descriptions.</param>
        public NewEventSettingsViewModel(SymbolDB symbolDB)
        {
            List<SymbolLanguage> languages = new List<SymbolLanguage>(symbolDB.AllLanguages);
            languages.Sort((lang1, lang2) => string.Compare(lang1.Name, lang2.Name, StringComparison.CurrentCultureIgnoreCase));
            foreach (SymbolLanguage language in languages)
                Languages.Add(new SymbolLanguageItem(language.Name, language.LangId));

            firstLanguageId = Controller.ChooseDefaultDescriptionLanguage(symbolDB);
            SelectedLanguage = Languages.FirstOrDefault(item => item.LangId == firstLanguageId);

            string settingOfMap = UserSettings.Current.NewEventMapStandard;
            MapStandard = (settingOfMap == Map2017 || settingOfMap == MapSprint2019) ? settingOfMap : Map2000;
            DescriptionStandard = (UserSettings.Current.NewEventDescriptionStandard == Descriptions2018) ? Descriptions2018 : Descriptions2004;
        }

        /// <inheritdoc/>
        public override string TitleKey => "SettingsDialog_newEventsSection_Text";

        /// <summary>
        /// Writes the standards, and the language if the user selected another one, into the user settings.
        /// </summary>
        /// <param name="settings">The user settings.</param>
        public override void WriteTo(UserSettings settings)
        {
            if (SelectedLanguage != null && SelectedLanguage.LangId != firstLanguageId)
                settings.DefaultDescriptionLanguage = SelectedLanguage.LangId;
            settings.NewEventMapStandard = MapStandard;
            settings.NewEventDescriptionStandard = DescriptionStandard;
        }
    }
}
