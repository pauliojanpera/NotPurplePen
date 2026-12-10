// SettingsSectionViewModel.cs
//
// The base class of the sections of the settings window (SettingsDialogViewModel).

namespace PurplePen.ViewModels
{
    /// <summary>
    /// A section of the settings window. The window shows each section below its title, and finds the view of the
    /// section by the name of its view model (ViewLocator), so a new section is a new view model and a new view. A view
    /// model holds no localized text, so the title of a section is the key of a text of the view.
    /// </summary>
    public abstract class SettingsSectionViewModel : ViewModelBase
    {
        /// <summary>
        /// The key of the title of the section among the texts of the user interface (UIText).
        /// </summary>
        public abstract string TitleKey { get; }

        /// <summary>
        /// Writes the values of the section into the user settings.
        /// </summary>
        /// <param name="settings">The user settings.</param>
        public abstract void WriteTo(UserSettings settings);
    }
}
