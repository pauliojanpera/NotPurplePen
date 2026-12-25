// TargetDeviceTabViewModel.cs
//
// The choice of the target device below the depth-reduced TIFF, among the destinations: the printer for which NotPurplePen makes the dots.

using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// A device in the list of the target devices.
    /// </summary>
    /// <param name="FileName">The file of its device profile, or empty for the default device.</param>
    /// <param name="Name">The name that the list shows.</param>
    public sealed record TargetDeviceOption(string FileName, string Name)
    {
        /// <summary>The name.</summary>
        public override string ToString() => Name;
    }

    /// <summary>
    /// The devices for which NotPurplePen can make the dots: the default device, and those that the user has added in the settings window. The
    /// destination that takes the dots shows them (PrintAndExportOption.Details).
    /// </summary>
    public partial class TargetDeviceTabViewModel : PrintAndExportTabViewModel
    {
        /// <summary>
        /// Creates the choice of an empty recipe panel, for the designer.
        /// </summary>
        public TargetDeviceTabViewModel() : this(new RecipePanelViewModel())
        {
        }

        /// <summary>
        /// Creates the choice.
        /// </summary>
        /// <param name="choices">The panel.</param>
        internal TargetDeviceTabViewModel(RecipePanelViewModel choices) : base(choices)
        {
        }

        /// <inheritdoc/>
        internal override RecipeStep Step => RecipeStep.Destination;

        /// <inheritdoc/>
        public override bool HasChoices => Settings.TargetDevice != null;

        /// <summary>The devices: the default device first, and then those of the user by name.</summary>
        public ObservableCollection<TargetDeviceOption> Devices { get; } = new() { new TargetDeviceOption("", DeviceProfile.Default.Name) };

        /// <summary>
        /// The target device, or null when there is no such device. The view has no selected item while the list changes, so setting null changes
        /// nothing.
        /// </summary>
        public TargetDeviceOption? Device
        {
            get => Devices.FirstOrDefault(device => device.FileName == Settings.TargetDevice);
            set {
                if (value != null)
                    ChangeChoice(Device, value, device => Settings.TargetDevice = device!.FileName);
            }
        }

        /// <summary>
        /// Shows the settings window, in which the user adds, changes and removes the devices.
        /// </summary>
        [RelayCommand]
        private async Task EditDevices()
        {
            await Choices.EditDevicesAsync();
        }

        /// <inheritdoc/>
        internal override void ShowRoute()
        {
            if (HasChoices)
                ListDevices();
            base.ShowRoute();
        }

        // Lists the devices of the user after the default device. The list stays the same object, with which the view finds the selected item again.
        private void ListDevices()
        {
            TargetDeviceOption[] devices = DeviceProfiles.ReadAll().Select(device => new TargetDeviceOption(device.Key, device.Value.Name))
                .OrderBy(device => device.Name, StringComparer.CurrentCultureIgnoreCase).Prepend(Devices[0]).ToArray();
            if (devices.SequenceEqual(Devices))
                return;

            Devices.Clear();
            foreach (TargetDeviceOption device in devices)
                Devices.Add(device);
        }

        /// <inheritdoc/>
        protected override IEnumerable<TextReference> DescribeChoices()
        {
            if (Device != null && Device != Devices[0])
                yield return TextReference.Literal(Device.Name);
        }
    }
}
