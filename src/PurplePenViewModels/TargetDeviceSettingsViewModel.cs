// TargetDeviceSettingsViewModel.cs
//
// The section Target Device of the settings window: the printers for which NotPurplePen can make the dots.

using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PurplePen.MapModel;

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
    /// The spread of a process colorant on the paper of a device, in micrometers.
    /// </summary>
    public partial class ColorantSpreadItem : ObservableObject
    {
        private ColorantSpread given;

        /// <summary>
        /// Creates the spread of a colorant.
        /// </summary>
        /// <param name="colorant">The process colorant.</param>
        /// <param name="spread">The spread.</param>
        public ColorantSpreadItem(Colorant colorant, ColorantSpread spread)
        {
            Colorant = colorant;
            Spread = spread;
        }

        /// <summary>The process colorant.</summary>
        public Colorant Colorant { get; }

        /// <summary>The name of the colorant.</summary>
        public TextReference Name => new TextReference("MainFrame_" + Colorant.Name.ToLowerInvariant() + "ColorantMenu_Text");

        /// <summary>The most that the user can give.</summary>
        public decimal Maximum => (decimal)DevicePaper.MaxSpread;

        /// <summary>How far a vertical edge moves, or null while the field is empty.</summary>
        [ObservableProperty]
        private decimal? across;

        /// <summary>How far a horizontal edge moves, or null while the field is empty.</summary>
        [ObservableProperty]
        private decimal? down;

        /// <summary>The spread. An empty field is 0. The user edits the edges, and the rest stays as it was given.</summary>
        public ColorantSpread Spread
        {
            get => given with { Across = (float)(Across ?? 0), Down = (float)(Down ?? 0) };
            set
            {
                given = value;
                (Across, Down) = ((decimal)value.Across, (decimal)value.Down);
            }
        }
    }

    /// <summary>
    /// A device of the section Target Device. The section edits the name, the resolution and the spread of its device profile, and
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
            isMeasured = profile.IsMeasured;
            paperName = profile.Paper.Name;
            Spreads = profile.Colorants.Select(colorant => new ColorantSpreadItem(colorant, profile.Paper.GetSpread(colorant))).ToList();
        }

        /// <summary>The name of the file of the device profile, or null for a device without a file.</summary>
        public string? FileName { get; private set; }

        /// <summary>Whether the user can edit and remove the device: those of the application have no file.</summary>
        public bool IsEditable { get; }

        /// <summary>The name of the device.</summary>
        [ObservableProperty]
        private string name;

        /// <summary>The resolution of the device.</summary>
        [ObservableProperty]
        private DeviceResolution? resolution;

        /// <summary>Whether the spread of the device is measured. If not, the device has that of the generic laser printer on plain paper.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanEditSpread))]
        private bool isMeasured;

        /// <summary>Whether the user can edit the paper and the spread.</summary>
        public bool CanEditSpread => IsEditable && IsMeasured;

        /// <summary>The name of the paper on which the spread was measured.</summary>
        [ObservableProperty]
        private string paperName;

        /// <summary>The spread of each colorant of the device on the paper.</summary>
        public IReadOnlyList<ColorantSpreadItem> Spreads { get; }

        partial void OnIsMeasuredChanged(bool value)
        {
            if (value)
                return;
            PaperName = DevicePaper.Plain.Name;
            foreach (ColorantSpreadItem item in Spreads)
                item.Spread = DevicePaper.Plain.GetSpread(item.Colorant);
        }

        /// <summary>
        /// Makes the device profile with the values of the section. A device whose name the user cleared keeps the name
        /// that it had, and a paper without a name is plain paper.
        /// </summary>
        public DeviceProfile ToProfile()
        {
            DevicePaper? paper = !IsMeasured ? null : new DevicePaper(string.IsNullOrWhiteSpace(PaperName) ? DevicePaper.Plain.Name : PaperName.Trim(),
                                                                      Spreads.ToDictionary(item => item.Colorant, item => item.Spread));
            return new DeviceProfile(string.IsNullOrWhiteSpace(Name) ? profile.Name : Name.Trim(),
                                     Resolution?.SamplesPerInchAcross ?? profile.SamplesPerInchAcross, Resolution?.SamplesPerInchDown ?? profile.SamplesPerInchDown,
                                     profile.Colorants, paper);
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
    /// The section Target Device of the settings window. It edits the devices that the user defines. Their device profiles are files of
    /// their own (DeviceProfiles), which the section changes when it is written. A recipe selects its device itself
    /// (RouteSettings.TargetDevice).
    /// </summary>
    public partial class TargetDeviceSettingsViewModel : SettingsSectionViewModel
    {
        // The resolutions of laser printers that the section offers for each device.
        private static readonly DeviceResolution[] resolutionsOfLaserPrinters = {
            new(600, 600), new(1200, 600), new(1200, 1200), new(2400, 600), new(2400, 1200), new(4800, 600)
        };

        // The files of the devices that the user removed.
        private readonly List<string> removedFiles = new List<string>();

        /// <summary>The devices: those of the application, the default device first, and then those of the user by name.</summary>
        public ObservableCollection<TargetDeviceItem> Devices { get; } = new();

        /// <summary>The resolutions that a device can have: those of laser printers, and those of the device profiles.</summary>
        public IReadOnlyList<DeviceResolution> Resolutions { get; }

        /// <summary>The device that the section shows.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(RemoveDeviceCommand))]
        private TargetDeviceItem? selectedDevice;

        /// <summary>
        /// Creates the section with the devices of the application only, for the designer.
        /// </summary>
        public TargetDeviceSettingsViewModel() : this(new Dictionary<string, DeviceProfile>())
        {
        }

        /// <summary>
        /// Creates the section.
        /// </summary>
        /// <param name="profiles">The device profiles of the user, by the names of their files.</param>
        public TargetDeviceSettingsViewModel(IReadOnlyDictionary<string, DeviceProfile> profiles)
        {
            foreach (KeyValuePair<string, DeviceProfile> device in DeviceProfiles.OfApplication)
                Devices.Add(new TargetDeviceItem(device.Value, null, false));
            foreach (KeyValuePair<string, DeviceProfile> profile in profiles.OrderBy(profile => profile.Value.Name, StringComparer.CurrentCultureIgnoreCase))
                Devices.Add(new TargetDeviceItem(profile.Value, profile.Key, true));
            SelectedDevice = Devices.FirstOrDefault(device => device.IsEditable) ?? Devices[0];

            Resolutions = resolutionsOfLaserPrinters.Concat(Devices.Select(device => device.Resolution!)).Distinct()
                .OrderBy(resolution => resolution.SamplesPerInchAcross).ThenBy(resolution => resolution.SamplesPerInchDown).ToList();
        }

        /// <inheritdoc/>
        public override string TitleKey => "SettingsDialog_targetDeviceSection_Text";

        /// <summary>
        /// Adds a device with the resolution and the colorants of the selected one, and selects it. Its spread is not measured.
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
        /// Writes the device profiles that the user changed, and deletes those that the user removed.
        /// </summary>
        /// <param name="settings">The user settings, which have nothing of the devices.</param>
        public override void WriteTo(UserSettings settings)
        {
            foreach (string fileName in removedFiles)
                DeviceProfiles.Delete(fileName);
            foreach (TargetDeviceItem device in Devices)
                device.Save();
        }
    }
}
