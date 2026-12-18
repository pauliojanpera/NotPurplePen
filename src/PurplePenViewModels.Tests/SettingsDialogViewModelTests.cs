// SettingsDialogViewModelTests.cs
//
// Tests that the settings window shows the settings that a new event takes its defaults from, and that OK writes them
// into the user settings file and Cancel leaves the file as it is.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Tests the settings window (SettingsDialogViewModel) and its section New Events (NewEventSettingsViewModel). Each
    /// test has user settings of its own, in a settings file in a folder of its own, and puts the user settings of the
    /// other tests back when it ends. A stand-in dialog service answers the window.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class SettingsDialogViewModelTests
    {
        private string folder = "";
        private string settingsPath = "";
        private UserSettings? otherSettings;
        private string? otherSettingsPath;
        private SymbolDB symbolDB = null!;
        private StandInDialogService dialogs = null!;

        /// <summary>
        /// Makes the user settings of the test from its settings file, which does not exist yet.
        /// </summary>
        [SetUp]
        public void Initialize()
        {
            folder = Path.Combine(Path.GetTempPath(), "PurplePenViewModels.Tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            settingsPath = Path.Combine(folder, "NotPurplePenSettings.json");

            otherSettings = UserSettings.Current;
            otherSettingsPath = UserSettings.SettingsPath;
            InitializeUserSettings(settingsPath);

            symbolDB = new SymbolDB(Util.GetFileInAppDirectory("symbols.xml"));
            dialogs = new StandInDialogService();
            Services.RegisterServiceProvider(new StandInServices(dialogs));
        }

        /// <summary>
        /// Puts the user settings of the other tests back, and deletes the folder of the test.
        /// </summary>
        [TearDown]
        public void CleanUp()
        {
            if (otherSettingsPath != null)
                InitializeUserSettings(otherSettingsPath);
            UserSettings.Current = otherSettings!;
            Directory.Delete(folder, true);
        }

        /// <summary>The section shows the standards and the language of the description of the user settings.</summary>
        [Test]
        public void SectionShowsTheSettings()
        {
            UserSettings.Current.DefaultDescriptionLanguage = "de";
            UserSettings.Current.NewEventMapStandard = "Spr2019";
            UserSettings.Current.NewEventDescriptionStandard = "2004";

            NewEventSettingsViewModel section = NewEventSection(new SettingsDialogViewModel(symbolDB));

            Assert.That(section.SelectedLanguage?.LangId, Is.EqualTo("de"));
            Assert.That(section.IsMapSprint2019, Is.True, "the map standard");
            Assert.That(section.IsMap2000 || section.IsMap2017, Is.False, "the other map standards");
            Assert.That(section.IsDescriptions2004, Is.True, "the description standard");
            Assert.That(section.IsDescriptions2018, Is.False, "the other description standard");
            Assert.That(section.Languages.Select(language => language.LangId),
                        Is.EquivalentTo(symbolDB.AllLanguages.Select(language => language.LangId)), "the languages");
        }

        /// <summary>A standard that the section does not know shows as the oldest one, as in the New Event wizard.</summary>
        [Test]
        public void UnknownStandardsShowAsTheOldestOnes()
        {
            UserSettings.Current.NewEventMapStandard = "1990";
            UserSettings.Current.NewEventDescriptionStandard = "";

            NewEventSettingsViewModel section = NewEventSection(new SettingsDialogViewModel(symbolDB));

            Assert.That(section.MapStandard, Is.EqualTo(NewEventSettingsViewModel.Map2000));
            Assert.That(section.DescriptionStandard, Is.EqualTo(NewEventSettingsViewModel.Descriptions2004));
        }

        /// <summary>
        /// Without a language of the descriptions in the settings, the section shows the language of the user interface
        /// up to its dash, which the symbol database has.
        /// </summary>
        [Test, SetUICulture("fi-FI")]
        public void WithoutLanguageSectionShowsTheLanguageOfTheUserInterface()
        {
            UserSettings.Current.DefaultDescriptionLanguage = null;

            Assert.That(NewEventSection(new SettingsDialogViewModel(symbolDB)).SelectedLanguage?.LangId, Is.EqualTo("fi"));
        }

        /// <summary>
        /// Without a language of the descriptions in the settings, and with a language of the user interface that the
        /// symbol database does not have, the section shows English.
        /// </summary>
        [Test, SetUICulture("ko-KR")]
        public void WithoutLanguageSectionShowsEnglishForALanguageThatTheSymbolsDoNotHave()
        {
            UserSettings.Current.DefaultDescriptionLanguage = null;

            Assert.That(NewEventSection(new SettingsDialogViewModel(symbolDB)).SelectedLanguage?.LangId, Is.EqualTo("en"));
        }

        /// <summary>
        /// Writing the sections and saving changes the three settings, and the settings read from the file have the
        /// new values.
        /// </summary>
        [Test]
        public void WritingAndSavingChangesTheThreeSettings()
        {
            UserSettings.Current.DefaultDescriptionLanguage = "de";
            UserSettings.Current.NewEventMapStandard = "2017";
            UserSettings.Current.NewEventDescriptionStandard = "2018";

            SettingsDialogViewModel dialog = new SettingsDialogViewModel(symbolDB);
            ChooseOtherValues(NewEventSection(dialog));
            dialog.WriteTo(UserSettings.Current);
            UserSettings.Current.Save();

            InitializeUserSettings(settingsPath);
            Assert.That(UserSettings.Current.DefaultDescriptionLanguage, Is.EqualTo("sv"));
            Assert.That(UserSettings.Current.NewEventMapStandard, Is.EqualTo("Spr2019"));
            Assert.That(UserSettings.Current.NewEventDescriptionStandard, Is.EqualTo("2004"));
        }

        /// <summary>
        /// OK saves the values of the window into the settings file. Then the New Event wizard selects those standards
        /// first, and a new event gets that language.
        /// </summary>
        [Test]
        public async Task OkSavesTheSettingsThatANewEventTakes()
        {
            dialogs.Answer = dialog => {
                ChooseOtherValues(NewEventSection((SettingsDialogViewModel)dialog));
                return true;
            };

            Assert.That(await SettingsDialogViewModel.ShowAndSaveAsync(), Is.True);

            InitializeUserSettings(settingsPath);
            Assert.That(UserSettings.Current.DefaultDescriptionLanguage, Is.EqualTo("sv"));
            Assert.That(UserSettings.Current.NewEventMapStandard, Is.EqualTo("Spr2019"));
            Assert.That(UserSettings.Current.NewEventDescriptionStandard, Is.EqualTo("2004"));

            NewEventWizardViewModel wizard = new NewEventWizardViewModel();
            Assert.That(wizard.IsMapSpr2019, Is.True, "the map standard of the wizard");
            Assert.That(wizard.IsDescriptions2004, Is.True, "the description standard of the wizard");
            Assert.That(Controller.ChooseDefaultDescriptionLanguage(symbolDB), Is.EqualTo("sv"), "the language of a new event");
        }

        /// <summary>Cancel leaves the settings file as it is.</summary>
        [Test]
        public async Task CancelLeavesTheSettingsFile()
        {
            UserSettings.Current.Save();
            string savedFile = File.ReadAllText(settingsPath);
            dialogs.Answer = dialog => {
                ChooseOtherValues(NewEventSection((SettingsDialogViewModel)dialog));
                return false;
            };

            Assert.That(await SettingsDialogViewModel.ShowAndSaveAsync(), Is.False);

            Assert.That(File.ReadAllText(settingsPath), Is.EqualTo(savedFile));
        }

        /// <summary>
        /// A language that the user does not change stays out of the settings: without a language in the settings, a
        /// new event keeps taking the language of the user interface.
        /// </summary>
        [Test, SetUICulture("fi-FI")]
        public void LanguageThatTheUserDoesNotChangeStaysOutOfTheSettings()
        {
            UserSettings.Current.DefaultDescriptionLanguage = null;

            new SettingsDialogViewModel(symbolDB).WriteTo(UserSettings.Current);

            Assert.That(UserSettings.Current.DefaultDescriptionLanguage, Is.Null);
        }

        /// <summary>
        /// A settings file that an earlier version wrote loads as before, the window shows its values, and OK keeps
        /// the other settings of the file.
        /// </summary>
        [Test]
        public async Task FileOfAnEarlierVersionLoadsAsBefore()
        {
            File.WriteAllText(settingsPath, "{\n" +
                "  \"UILanguage\": \"fi\",\n" +
                "  \"LastLoadedFile\": \"C:\\\\Events\\\\Iltarastit.ppen\",\n" +
                "  \"MapIntensity\": 0.5,\n" +
                "  \"MapHighQuality\": false,\n" +
                "  \"ShowPopupInfo\": true,\n" +
                "  \"ClientId\": \"6f1c4b0e-2f4a-4a8e-9a39-1d2b3c4d5e6f\",\n" +
                "  \"ViewAllControls\": true,\n" +
                "  \"ShowPrintArea\": false,\n" +
                "  \"DefaultDescriptionLanguage\": \"de\",\n" +
                "  \"NewEventMapStandard\": \"2000\",\n" +
                "  \"NewEventDescriptionStandard\": \"2004\",\n" +
                "  \"LiveloxSettings\": null,\n" +
                "  \"PublishTargetFolder\": null\n" +
                "}\n");
            InitializeUserSettings(settingsPath);

            NewEventSettingsViewModel shown = NewEventSection(new SettingsDialogViewModel(symbolDB));
            Assert.That(shown.SelectedLanguage?.LangId, Is.EqualTo("de"));
            Assert.That(shown.IsMap2000, Is.True, "the map standard");
            Assert.That(shown.IsDescriptions2004, Is.True, "the description standard");

            dialogs.Answer = dialog => {
                NewEventSection((SettingsDialogViewModel)dialog).IsMap2017 = true;
                return true;
            };
            Assert.That(await SettingsDialogViewModel.ShowAndSaveAsync(), Is.True);

            InitializeUserSettings(settingsPath);
            Assert.That(UserSettings.Current.NewEventMapStandard, Is.EqualTo("2017"));
            Assert.That(UserSettings.Current.UILanguage, Is.EqualTo("fi"));
            Assert.That(UserSettings.Current.LastLoadedFile, Is.EqualTo("C:\\Events\\Iltarastit.ppen"));
            Assert.That(UserSettings.Current.MapIntensity, Is.EqualTo(0.5F));
            Assert.That(UserSettings.Current.MapHighQuality, Is.False);
            Assert.That(UserSettings.Current.ClientId, Is.EqualTo(new Guid("6f1c4b0e-2f4a-4a8e-9a39-1d2b3c4d5e6f")));
            Assert.That(UserSettings.Current.ViewAllControls, Is.True);
            Assert.That(UserSettings.Current.ShowPrintArea, Is.False);
            Assert.That(UserSettings.Current.DefaultDescriptionLanguage, Is.EqualTo("de"));
            Assert.That(UserSettings.Current.NewEventDescriptionStandard, Is.EqualTo("2004"));
        }

        // Read the user settings from a settings file, as the application does when it starts.
        // path: the settings file, which need not exist.
        private static void InitializeUserSettings(string path)
        {
            UserSettings.Current = null!;
            UserSettings.Initialize(path);
        }

        // The section New Events of a settings window.
        // dialog: the settings window.
        private static NewEventSettingsViewModel NewEventSection(SettingsDialogViewModel dialog)
        {
            return dialog.Sections.OfType<NewEventSettingsViewModel>().Single();
        }

        // Choose values of the section New Events that differ from the defaults of the settings: Swedish, the sprint map
        // standard of 2019 and the description standard of 2004.
        // section: the section.
        private static void ChooseOtherValues(NewEventSettingsViewModel section)
        {
            section.SelectedLanguage = section.Languages.Single(language => language.LangId == "sv");
            section.IsMapSprint2019 = true;
            section.IsDescriptions2004 = true;
        }

        // The services that the window asks for: the dialog service.
        private sealed class StandInServices : IServiceProvider
        {
            private readonly Dictionary<Type, object> services;

            // Create the services.
            // dialogs: the dialog service.
            public StandInServices(IDialogService dialogs)
            {
                services = new Dictionary<Type, object> { { typeof(IDialogService), dialogs } };
            }

            // Get a service, or null when there is no stand-in for it.
            // serviceType: the type of the service.
            public object? GetService(Type serviceType)
            {
                return services.TryGetValue(serviceType, out object? service) ? service : null;
            }
        }

        // A dialog service that answers each dialog with the test's function, without showing it.
        private sealed class StandInDialogService : IDialogService
        {
            // How a dialog is answered: the function may change the dialog's view model, and returns whether the
            // dialog is confirmed. Without one, every dialog is cancelled.
            public Func<object, bool>? Answer;

            // Answer a dialog.
            // viewModel: the dialog's view model.
            public Task<bool> ShowDialogAsync<TViewModel>(TViewModel viewModel) where TViewModel : class
            {
                return Task.FromResult(Answer != null && Answer(viewModel));
            }

            // Not used by the settings window.
            // viewModel, disableOwner: not used.
            public INonModalDialog<TViewModel> ShowOwnedDialog<TViewModel>(TViewModel viewModel, bool disableOwner) where TViewModel : class
            {
                throw new NotSupportedException();
            }
        }
    }
}
