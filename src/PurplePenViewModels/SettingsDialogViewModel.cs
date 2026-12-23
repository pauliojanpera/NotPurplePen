// SettingsDialogViewModel.cs
//
// The settings window: the sections of the user settings, which OK writes into the user settings and saves.

using System.Collections.ObjectModel;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The view model of the settings window. The window shows its sections one below the other. OK writes each
    /// section into the user settings (UserSettings.Current) and saves them, and Cancel leaves them as they are.
    /// </summary>
    public class SettingsDialogViewModel : ViewModelBase
    {
        /// <summary>The sections of the window, in the order in which the window shows them.</summary>
        public ObservableCollection<SettingsSectionViewModel> Sections { get; } = new();

        /// <summary>
        /// Creates the window with sections that do not read the user settings, for the designer.
        /// </summary>
        public SettingsDialogViewModel()
        {
            Sections.Add(new NewEventSettingsViewModel());
            Sections.Add(new TargetDeviceSettingsViewModel());
        }

        /// <summary>
        /// Creates the window with its sections, which read the user settings.
        /// </summary>
        /// <param name="symbolDB">The symbol database, which has the languages of the descriptions.</param>
        public SettingsDialogViewModel(SymbolDB symbolDB)
        {
            Sections.Add(new NewEventSettingsViewModel(symbolDB));
            Sections.Add(new TargetDeviceSettingsViewModel(DeviceProfiles.ReadAll(), UserSettings.Current.TargetDeviceProfile));
        }

        /// <summary>
        /// Writes the values of each section into the user settings.
        /// </summary>
        /// <param name="settings">The user settings.</param>
        public void WriteTo(UserSettings settings)
        {
            foreach (SettingsSectionViewModel section in Sections)
                section.WriteTo(settings);
        }

        /// <summary>
        /// Shows the settings window. On OK, writes its sections into the user settings (UserSettings.Current) and
        /// saves them. The window needs no event: it reads the symbol database from the file symbols.xml, as the
        /// Controller does.
        /// </summary>
        /// <returns>True if the user clicked OK.</returns>
        public static async Task<bool> ShowAndSaveAsync()
        {
            SettingsDialogViewModel viewModel = new SettingsDialogViewModel(new SymbolDB(Util.GetFileInAppDirectory("symbols.xml")));
            if (!await Services.DialogService.ShowDialogAsync(viewModel))
                return false;

            viewModel.WriteTo(UserSettings.Current);
            UserSettings.Current.Save();
            return true;
        }
    }
}
