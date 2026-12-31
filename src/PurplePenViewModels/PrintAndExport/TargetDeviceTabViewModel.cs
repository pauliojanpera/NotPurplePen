// TargetDeviceTabViewModel.cs
//
// The target device in the step Destination of the recipe panel: the printer that prints the output on paper.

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
    /// The device that follows from the destination: one of those of the application, or of those that the user has added in the settings window. No
    /// destination tells its device yet, so the device is a question of each recipe whose output a device prints. Among all the steps, the part is
    /// always in its place, and tells there why another recipe has no device.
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

        /// <summary>Which device prints the output.</summary>
        public RecipeQuestionViewModel DeviceQuestion { get; }

        /// <inheritdoc/>
        public override bool IsShown => Choices.ShowsAllSteps || base.IsShown;

        /// <summary>That no device is necessary, or null for a recipe that has one.</summary>
        public TextReference? Title => DeviceQuestion.IsConcerned ? null : ReferToText("noDevice");

        /// <summary>Why the recipe asks the device, or why it has none. Null in a new recipe while the user has not selected the destination.</summary>
        public TextReference? Reason
        {
            get {
                if (DeviceQuestion.IsConcerned) {
                    return Choices.IsUntouched(RecipeQuestion.Destination) ? null
                        : ReferToText((Choices.Route.Destination.Kind == PrintDestinationKind.File) ? "deviceOfFileIsNotKnown" : "deviceOfPrinterIsNotKnown");
                }
                return ReferToText(Choices.Recipe switch {
                    { Content: PrintContent.CourseData } => "courseDataIsNotPrinted",
                    { Content: not PrintContent.CourseMaps } => "sheetsHaveNoMap",
                    { Look.Medium: PresentationMedium.Display } => "outputIsSeenOnDisplay",
                    _ => "platePrintingHasNoDevice",
                });
            }
        }

        /// <summary>What the device changes, or null while the user does not choose it.</summary>
        public TextReference? Effect
        {
            get {
                if (!DeviceQuestion.IsShown)
                    return null;
                return ReferToText((Choices.Recipe.Look.Rasterizer == PresentationRasterizer.NotPurplePen) ? "notPurplePenRasterizesForDevice" : "deviceChangesOnlyProof");
            }
        }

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
