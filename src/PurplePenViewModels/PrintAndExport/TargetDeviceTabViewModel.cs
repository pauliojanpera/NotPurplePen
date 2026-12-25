// TargetDeviceTabViewModel.cs
//
// The choice of the target device in the step Destination of the recipe panel: the printer for which NotPurplePen makes the dots.

using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The devices for which NotPurplePen can make the dots: the default device, and those that the user has added in the settings window. The
    /// destination that takes the dots shows them (PrintAndExportOption.Details).
    /// </summary>
    public partial class TargetDeviceTabViewModel : PrintAndExportTabViewModel
    {
        // The files of the device profiles in the order of the names. The default device has none.
        private string[] files = { "" };

        /// <summary>
        /// Creates the choice of an empty panel, for the designer.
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

        /// <summary>The names of the devices: the default device first, and then those of the user.</summary>
        public IReadOnlyList<string> Devices { get; private set; } = new[] { DeviceProfile.Default.Name };

        /// <summary>The index of the target device among the devices.</summary>
        public int DeviceIndex
        {
            get => Array.IndexOf(files, Settings.TargetDevice);
            set => ChangeIndex(DeviceIndex, value, index => Settings.TargetDevice = files[index]);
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
            if (HasChoices) {
                KeyValuePair<string, DeviceProfile>[] ofTheUser = DeviceProfiles.ReadAll().OrderBy(device => device.Value.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
                files = ofTheUser.Select(device => device.Key).Prepend("").ToArray();
                Devices = ofTheUser.Select(device => device.Value.Name).Prepend(DeviceProfile.Default.Name).ToArray();
            }
            base.ShowRoute();
        }

        /// <inheritdoc/>
        protected override IEnumerable<TextReference> DescribeChoices()
        {
            if (DeviceIndex > 0)
                yield return TextReference.Literal(Devices[DeviceIndex]);
        }
    }
}
