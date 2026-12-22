// TargetDeviceSettingsViewModelTests.cs
//
// Tests the section Target Device of the settings window: the devices that it shows, and what OK writes into the files of
// the device profiles and into the user settings.

using System.IO;
using System.Linq;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Tests TargetDeviceSettingsViewModel. Each test has user settings of its own, beside which the device profiles are:
    /// Office, a file whose name is not that of its device, and Kirjuri, which prints only black.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class TargetDeviceSettingsViewModelTests
    {
        private static readonly DeviceProfile office = new DeviceProfile("Office", 720, 360, Colorant.ProcessColorants);
        private static readonly DeviceProfile kirjuri = new DeviceProfile("Kirjuri", 600, 600, new[] { Colorant.Black });

        private UserSettingsOfTest settings = null!;

        /// <summary>Makes the user settings of the test and its device profiles.</summary>
        [SetUp]
        public void Initialize()
        {
            settings = new UserSettingsOfTest();
            DeviceProfiles.Write(office, "first printer.json");
            DeviceProfiles.Write(kirjuri);
        }

        /// <summary>Puts the user settings of the other tests back.</summary>
        [TearDown]
        public void CleanUp()
        {
            settings.Dispose();
        }

        /// <summary>
        /// The section shows the default device first and then those of the user by name, with the target device selected. Each
        /// device can have the resolution that a device profile has.
        /// </summary>
        [Test]
        public void SectionShowsTheDevicesAndTheTargetDevice()
        {
            Assert.That(CreateSection().SelectedDevice?.Name, Is.EqualTo(DeviceProfile.Default.Name), "no target device in the settings");

            UserSettings.Current.TargetDeviceProfile = "first printer.json";
            TargetDeviceSettingsViewModel section = CreateSection();
            Assert.That(section.Devices.Select(device => device.Name), Is.EqualTo(new[] { DeviceProfile.Default.Name, "Kirjuri", "Office" }));
            Assert.That(section.SelectedDevice, Is.SameAs(section.Devices[2]));
            Assert.That(section.SelectedDevice!.Resolution, Is.EqualTo(new DeviceResolution(720, 360)));
            Assert.That(section.Resolutions, Does.Contain(new DeviceResolution(720, 360)).And.Contain(new DeviceResolution(1200, 600)));

            UserSettings.Current.TargetDeviceProfile = "removed.json";
            Assert.That(CreateSection().SelectedDevice?.Name, Is.EqualTo(DeviceProfile.Default.Name), "a file that does not exist");
        }

        /// <summary>The user cannot edit or remove the default device, and it gets no file.</summary>
        [Test]
        public void DefaultDeviceHasNoFile()
        {
            TargetDeviceSettingsViewModel section = CreateSection();
            Assert.That(section.SelectedDevice!.IsEditable, Is.False);
            Assert.That(section.RemoveDeviceCommand.CanExecute(null), Is.False);

            section.WriteTo(UserSettings.Current);
            Assert.That(UserSettings.Current.TargetDeviceProfile, Is.Null);
            Assert.That(DeviceProfiles.ReadAll().Keys, Is.EquivalentTo(new[] { "first printer.json", "Kirjuri.json" }));
        }

        /// <summary>
        /// A device that the user adds starts with the resolution and the colorants of the selected one, and becomes the target
        /// device. OK writes its device profile into a file of its own.
        /// </summary>
        [Test]
        public void AddedDeviceIsTheTargetDevice()
        {
            TargetDeviceSettingsViewModel section = CreateSection();
            section.SelectedDevice = section.Devices[1];
            section.AddDeviceCommand.Execute(null);
            Assert.That(section.SelectedDevice, Is.SameAs(section.Devices[3]));
            Assert.That(section.SelectedDevice!.ToProfile(), Is.EqualTo(new DeviceProfile(MiscText.NewDevice, 600, 600, new[] { Colorant.Black })));

            section.SelectedDevice.Name = " Laser ";
            section.SelectedDevice.Resolution = new DeviceResolution(2400, 600);
            Assert.That(DeviceProfiles.ReadAll(), Has.Count.EqualTo(2), "before OK");
            section.WriteTo(UserSettings.Current);
            Assert.That(UserSettings.Current.TargetDeviceProfile, Is.EqualTo("Laser.json"));
            Assert.That(DeviceProfiles.ReadTargetDevice(), Is.EqualTo(new DeviceProfile("Laser", 2400, 600, new[] { Colorant.Black })));
            Assert.That(DeviceProfiles.ReadAll(), Has.Count.EqualTo(3));
        }

        /// <summary>
        /// A device that the user edits keeps its file and its colorants, and a device whose name the user cleared its name. The
        /// files of the other devices stay as they are.
        /// </summary>
        [Test]
        public void EditedDeviceKeepsItsFileAndItsColorants()
        {
            string otherFile = Path.Combine(DeviceProfiles.Folder, "first printer.json");
            File.WriteAllText(otherFile, File.ReadAllText(otherFile).Replace("{", "{ \"margins\": 4.2, "));
            string otherContent = File.ReadAllText(otherFile);

            TargetDeviceSettingsViewModel section = CreateSection();
            section.SelectedDevice = section.Devices[1];
            section.SelectedDevice.Name = "";
            section.SelectedDevice.Resolution = new DeviceResolution(1200, 1200);
            section.WriteTo(UserSettings.Current);
            Assert.That(UserSettings.Current.TargetDeviceProfile, Is.EqualTo("Kirjuri.json"));
            Assert.That(DeviceProfiles.ReadTargetDevice(), Is.EqualTo(new DeviceProfile("Kirjuri", 1200, 1200, new[] { Colorant.Black })));

            section = CreateSection();
            section.SelectedDevice!.Name = "Map printer";
            section.WriteTo(UserSettings.Current);
            Assert.That(UserSettings.Current.TargetDeviceProfile, Is.EqualTo("Kirjuri.json"));
            Assert.That(DeviceProfiles.ReadTargetDevice(), Is.EqualTo(new DeviceProfile("Map printer", 1200, 1200, new[] { Colorant.Black })));
            Assert.That(File.ReadAllText(otherFile), Is.EqualTo(otherContent));
        }

        /// <summary>A device that the user removes gives its place to the one before it. OK deletes its file.</summary>
        [Test]
        public void RemovedDeviceLosesItsFile()
        {
            UserSettings.Current.TargetDeviceProfile = "first printer.json";
            TargetDeviceSettingsViewModel section = CreateSection();
            section.RemoveDeviceCommand.Execute(null);
            Assert.That(section.Devices, Has.Count.EqualTo(2));
            Assert.That(section.SelectedDevice, Is.SameAs(section.Devices[1]));
            Assert.That(DeviceProfiles.ReadAll(), Has.Count.EqualTo(2), "before OK");

            section.WriteTo(UserSettings.Current);
            Assert.That(DeviceProfiles.ReadAll().Keys, Is.EqualTo(new[] { "Kirjuri.json" }));
            Assert.That(DeviceProfiles.ReadTargetDevice(), Is.EqualTo(kirjuri));
        }

        // Create the section as the settings window does.
        private static TargetDeviceSettingsViewModel CreateSection()
        {
            return new SettingsDialogViewModel(new SymbolDB(Util.GetFileInAppDirectory("symbols.xml"))).Sections.OfType<TargetDeviceSettingsViewModel>().Single();
        }
    }
}
