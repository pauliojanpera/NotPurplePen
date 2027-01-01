// TargetDeviceTabViewModel.cs
//
// The model of the printer in the step Destination of the recipe panel, below the printer.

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
    /// <param name="Id">The identifier of a device of the application, or the file of the device profile of one of the user (DeviceProfiles).</param>
    /// <param name="Name">The name that the list shows.</param>
    public sealed record TargetDeviceOption(string Id, string Name)
    {
        /// <summary>The name.</summary>
        public override string ToString() => Name;
    }

    /// <summary>
    /// The target device, which is the model of the printer: one of those of the application, or of those that the user has added in the settings window.
    /// NotPurplePen does not know the model of a printer yet, so each recipe whose maps are seen on what a printer prints has the question.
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
            Questions = new[] { DeviceQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.TargetDevice, DescribeDevice) };
        }

        /// <summary>Which model the printer is.</summary>
        public RecipeQuestionViewModel DeviceQuestion { get; }

        /// <summary>What the model changes.</summary>
        public TextReference Effect => ReferToText((Choices.Recipe.Look.Rasterizer == PresentationRasterizer.NotPurplePen) ? "notPurplePenRasterizesForModel" : "modelChangesOnlyProof");

        /// <summary>The devices: those of the application, the default device first, and then those of the user by name.</summary>
        public ObservableCollection<TargetDeviceOption> Devices { get; } = new(DeviceProfiles.OfApplication.Select(CreateOption));

        /// <summary>
        /// The target device, or null when there is no such device. The view has no selected item while the list changes, so setting null changes
        /// nothing.
        /// </summary>
        public TargetDeviceOption? Device
        {
            get => Devices.FirstOrDefault(device => device.Id == Settings.TargetDevice);
            set {
                if (value != null)
                    ChangeChoice(Device, value, device => Settings.TargetDevice = device!.Id);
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
            if (Settings.TargetDevice != null)
                ListDevices();
            base.ShowRoute();
        }

        /// <inheritdoc/>
        internal override void ShowQuestions()
        {
            OnPropertyChanged(string.Empty);
        }

        private static TargetDeviceOption CreateOption(KeyValuePair<string, DeviceProfile> device)
        {
            return new TargetDeviceOption(device.Key, device.Value.Name);
        }

        // Lists the devices. The list stays the same object, with which the view finds the selected item again.
        private void ListDevices()
        {
            TargetDeviceOption[] devices = DeviceProfiles.OfApplication.Select(CreateOption)
                .Concat(DeviceProfiles.ReadAll().Select(CreateOption).OrderBy(device => device.Name, StringComparer.CurrentCultureIgnoreCase)).ToArray();
            if (devices.SequenceEqual(Devices))
                return;

            Devices.Clear();
            foreach (TargetDeviceOption device in devices)
                Devices.Add(device);
        }

        private TextReference? DescribeDevice()
        {
            return (Device != null && Device.Id != DeviceProfiles.DefaultId) ? TextReference.Literal(Device.Name) : null;
        }
    }
}
