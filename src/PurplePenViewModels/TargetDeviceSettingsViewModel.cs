// TargetDeviceSettingsViewModel.cs
//
// The section Target Device of the settings window: the target device of the screened view, and the device profiles that
// the user defines.

using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// A resolution of a device, in samples to an inch across and down.
    /// </summary>
    public sealed record DeviceResolution(int SamplesPerInchAcross, int SamplesPerInchDown)
    {
        /// <summary>The resolution as the settings window shows it, for example "1200 × 600".</summary>
        public override string ToString() => $"{SamplesPerInchAcross} × {SamplesPerInchDown}";
    }

    /// <summary>
    /// A device of the section Target Device. The section edits the name and the resolution of its device profile, and
    /// keeps the colorants.
    /// </summary>
    public partial class TargetDeviceItem : ObservableObject
    {
        private readonly DeviceProfile profile;

        /// <summary>
        /// Creates a device.
        /// </summary>
        /// <param name="profile">The device profile.</param>
        /// <param name="fileName">The name of its file, or null for a device without a file.</param>
        /// <param name="isEditable">Whether the user can edit and remove the device.</param>
        public TargetDeviceItem(DeviceProfile profile, string? fileName, bool isEditable)
        {
            this.profile = profile;
            FileName = fileName;
            IsEditable = isEditable;
            name = profile.Name;
            resolution = new DeviceResolution(profile.SamplesPerInchAcross, profile.SamplesPerInchDown);
        }

        /// <summary>The name of the file of the device profile, or null for a device without a file.</summary>
        public string? FileName { get; private set; }

        /// <summary>Whether the user can edit and remove the device: the default device has no file.</summary>
        public bool IsEditable { get; }

        /// <summary>The name of the device.</summary>
        [ObservableProperty]
        private string name;

        /// <summary>The resolution of the device.</summary>
        [ObservableProperty]
        private DeviceResolution? resolution;

        /// <summary>
        /// Makes the device profile with the values of the section. A device whose name the user cleared keeps the name
        /// that it had.
        /// </summary>
        public DeviceProfile ToProfile()
        {
            return new DeviceProfile(string.IsNullOrWhiteSpace(Name) ? profile.Name : Name.Trim(),
                                     Resolution?.SamplesPerInchAcross ?? profile.SamplesPerInchAcross, Resolution?.SamplesPerInchDown ?? profile.SamplesPerInchDown,
                                     profile.Colorants);
        }

        /// <summary>
        /// Writes the device profile into its file, when the device is new or the user edited it.
        /// </summary>
        public void Save()
        {
            DeviceProfile edited = ToProfile();
            if (IsEditable && (FileName == null || !edited.Equals(profile)))
                FileName = DeviceProfiles.Write(edited, FileName);
        }
    }

    /// <summary>
    /// The section Target Device of the settings window. It selects the target device (UserSettings.TargetDeviceProfile)
    /// among the default device and the devices that the user defines, and edits those. Their device profiles are files of
    /// their own (DeviceProfiles), which the section changes when it is written.
    /// </summary>
    public partial class TargetDeviceSettingsViewModel : SettingsSectionViewModel
    {
        // The resolutions of laser printers that the section offers for each device.
        private static readonly DeviceResolution[] resolutionsOfLaserPrinters = {
            new(600, 600), new(1200, 600), new(1200, 1200), new(2400, 600), new(2400, 1200), new(4800, 600)
        };

        // The files of the devices that the user removed.
        private readonly List<string> removedFiles = new List<string>();

        /// <summary>The devices: the default device first, and then those of the user by name.</summary>
        public ObservableCollection<TargetDeviceItem> Devices { get; } = new();

        /// <summary>The resolutions that a device can have: those of laser printers, and those of the device profiles.</summary>
        public IReadOnlyList<DeviceResolution> Resolutions { get; }

        /// <summary>The target device.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(RemoveDeviceCommand))]
        private TargetDeviceItem? selectedDevice;

        /// <summary>
        /// Creates the section with the default device only, for the designer.
        /// </summary>
        public TargetDeviceSettingsViewModel() : this(new Dictionary<string, DeviceProfile>(), null)
        {
        }

        /// <summary>
        /// Creates the section.
        /// </summary>
        /// <param name="profiles">The device profiles of the user, by the names of their files.</param>
        /// <param name="targetDevice">The name of the file of the target device, or null for the default device. A file
        /// that is not among the device profiles gives the default device.</param>
        public TargetDeviceSettingsViewModel(IReadOnlyDictionary<string, DeviceProfile> profiles, string? targetDevice)
        {
            Devices.Add(new TargetDeviceItem(DeviceProfile.Default, null, false));
            foreach (KeyValuePair<string, DeviceProfile> profile in profiles.OrderBy(profile => profile.Value.Name, StringComparer.CurrentCultureIgnoreCase))
                Devices.Add(new TargetDeviceItem(profile.Value, profile.Key, true));
            SelectedDevice = Devices.FirstOrDefault(device => device.FileName == targetDevice) ?? Devices[0];

            Resolutions = resolutionsOfLaserPrinters.Concat(Devices.Select(device => device.Resolution!)).Distinct()
                .OrderBy(resolution => resolution.SamplesPerInchAcross).ThenBy(resolution => resolution.SamplesPerInchDown).ToList();
        }

        /// <inheritdoc/>
        public override string TitleKey => "SettingsDialog_targetDeviceSection_Text";

        /// <summary>
        /// Adds a device with the resolution and the colorants of the selected one, and selects it.
        /// </summary>
        [RelayCommand]
        private void AddDevice()
        {
            DeviceProfile selected = SelectedDevice?.ToProfile() ?? DeviceProfile.Default;
            Devices.Add(new TargetDeviceItem(new DeviceProfile(MiscText.NewDevice, selected.SamplesPerInchAcross, selected.SamplesPerInchDown, selected.Colorants), null, true));
            SelectedDevice = Devices[^1];
        }

        /// <summary>
        /// Removes the selected device, and selects the one before it.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanRemoveDevice))]
        private void RemoveDevice()
        {
            if (SelectedDevice == null) { return; }

            if (SelectedDevice.FileName != null)
                removedFiles.Add(SelectedDevice.FileName);
            int index = Devices.IndexOf(SelectedDevice);
            SelectedDevice = Devices[index - 1];
            Devices.RemoveAt(index);
        }

        private bool CanRemoveDevice => SelectedDevice?.IsEditable ?? false;

        /// <summary>
        /// Writes the device profiles that the user changed, deletes those that the user removed, and writes the target
        /// device into the user settings.
        /// </summary>
        /// <param name="settings">The user settings.</param>
        public override void WriteTo(UserSettings settings)
        {
            foreach (string fileName in removedFiles)
                DeviceProfiles.Delete(fileName);
            foreach (TargetDeviceItem device in Devices)
                device.Save();
            settings.TargetDeviceProfile = SelectedDevice?.FileName;
        }
    }
}
