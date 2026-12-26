// TargetDeviceSettingsViewModelTests.cs
//
// Tests the section Target Device of the settings window: the devices that it shows, and what OK writes into the files of
// the device profiles.

using System.Collections.Generic;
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
        /// The section has the devices of the application first and then those of the user by name. It shows the first device of the user, or the
        /// default device when the user has none. Each device can have the resolution that a device profile has.
        /// </summary>
        [Test]
        public void SectionShowsTheDevices()
        {
            TargetDeviceSettingsViewModel section = CreateSection();
            Assert.That(section.Devices.Select(device => device.Name), Is.EqualTo(new[] { DeviceProfile.Default.Name, DeviceProfile.BrotherMfcL9550Cdw.Name, "Kirjuri", "Office" }));
            Assert.That(section.SelectedDevice, Is.SameAs(section.Devices[2]));
            Assert.That(section.Devices[3].Resolution, Is.EqualTo(new DeviceResolution(720, 360)));
            Assert.That(section.Resolutions, Does.Contain(new DeviceResolution(720, 360)).And.Contain(new DeviceResolution(1200, 600)));

            foreach (string fileName in DeviceProfiles.ReadAll().Keys)
                DeviceProfiles.Delete(fileName);
            section = CreateSection();
            Assert.That((section.Devices.Count, section.SelectedDevice), Is.EqualTo((2, section.Devices[0])));
            Assert.That(section.SelectedDevice!.Name, Is.EqualTo(DeviceProfile.Default.Name));
        }

        /// <summary>The user sees the devices of the application with their spread, but cannot edit or remove them, and they get no files.</summary>
        [Test]
        public void DevicesOfTheApplicationHaveNoFiles()
        {
            TargetDeviceSettingsViewModel section = CreateSection();
            foreach ((TargetDeviceItem item, DeviceProfile device) in section.Devices.Zip(new[] { DeviceProfile.Default, DeviceProfile.BrotherMfcL9550Cdw })) {
                section.SelectedDevice = item;
                Assert.That((item.IsEditable, item.CanEditSpread, section.RemoveDeviceCommand.CanExecute(null)), Is.EqualTo((false, false, false)));
                Assert.That((item.IsMeasured, item.PaperName), Is.EqualTo((device.IsMeasured, device.Paper.Name)));
                Assert.That(item.Spreads.Select(spread => (spread.Name.Key, spread.Spread)),
                            Is.EqualTo(Colorant.ProcessColorants.Select(colorant => ("MainFrame_" + colorant.Name.ToLowerInvariant() + "ColorantMenu_Text", device.Paper.GetSpread(colorant)))));
            }

            section.WriteTo(UserSettings.Current);
            Assert.That(DeviceProfiles.ReadAll().Keys, Is.EquivalentTo(new[] { "first printer.json", "Kirjuri.json" }));
        }

        /// <summary>
        /// A device that the user adds starts with the resolution and the colorants of the one that shows. OK writes its device profile into a
        /// file of its own.
        /// </summary>
        [Test]
        public void AddedDeviceGetsAFile()
        {
            TargetDeviceSettingsViewModel section = CreateSection();
            section.AddDeviceCommand.Execute(null);
            Assert.That(section.SelectedDevice, Is.SameAs(section.Devices[4]));
            Assert.That(section.SelectedDevice!.ToProfile(), Is.EqualTo(new DeviceProfile(MiscText.NewDevice, 600, 600, new[] { Colorant.Black })));

            section.SelectedDevice.Name = " Laser ";
            section.SelectedDevice.Resolution = new DeviceResolution(2400, 600);
            Assert.That(DeviceProfiles.ReadAll(), Has.Count.EqualTo(2), "before OK");
            section.WriteTo(UserSettings.Current);
            Assert.That(DeviceProfiles.Find("Laser.json"), Is.EqualTo(new DeviceProfile("Laser", 2400, 600, new[] { Colorant.Black })));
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
            section.SelectedDevice!.Name = "";
            section.SelectedDevice.Resolution = new DeviceResolution(1200, 1200);
            section.WriteTo(UserSettings.Current);
            Assert.That(DeviceProfiles.Find("Kirjuri.json"), Is.EqualTo(new DeviceProfile("Kirjuri", 1200, 1200, new[] { Colorant.Black })));

            section = CreateSection();
            section.SelectedDevice!.Name = "Map printer";
            section.WriteTo(UserSettings.Current);
            Assert.That(DeviceProfiles.Find("Kirjuri.json"), Is.EqualTo(new DeviceProfile("Map printer", 1200, 1200, new[] { Colorant.Black })));
            Assert.That(File.ReadAllText(otherFile), Is.EqualTo(otherContent));
        }

        /// <summary>
        /// The user gives a device the paper on which it was measured, and the spread of its colorants there. An empty field is 0, and a paper
        /// without a name is plain paper. A device that is not measured any more has the default values, which the section shows.
        /// </summary>
        [Test]
        public void UserGivesTheMeasuredSpread()
        {
            TargetDeviceSettingsViewModel section = CreateSection();
            TargetDeviceItem item = section.SelectedDevice!;
            ColorantSpreadItem black = item.Spreads.Single();
            Assert.That((item.IsMeasured, item.CanEditSpread, black.Colorant, black.Spread), Is.EqualTo((false, false, Colorant.Black, DevicePaper.Plain.GetSpread(Colorant.Black))));

            item.IsMeasured = true;
            Assert.That(item.CanEditSpread, Is.True);
            item.PaperName = " Paper ";
            (black.Across, black.Down) = (8.5M, null);
            section.WriteTo(UserSettings.Current);
            DevicePaper paper = new DevicePaper("Paper", new Dictionary<Colorant, ColorantSpread> { { Colorant.Black, new ColorantSpread(8.5F, 0) } });
            Assert.That(DeviceProfiles.Find("Kirjuri.json"), Is.EqualTo(new DeviceProfile("Kirjuri", 600, 600, new[] { Colorant.Black }, paper)));

            item = CreateSection().SelectedDevice!;
            Assert.That((item.IsMeasured, item.PaperName, item.Spreads.Single().Across, item.Spreads.Single().Down), Is.EqualTo((true, "Paper", 8.5M, 0M)));
            item.PaperName = "";
            Assert.That(item.ToProfile().Paper.Name, Is.EqualTo("Plain Paper"));
            Assert.That(item.ToProfile().IsMeasured, Is.True);

            item.IsMeasured = false;
            Assert.That((item.PaperName, item.Spreads.Single().Spread), Is.EqualTo(("Plain Paper", DevicePaper.Plain.GetSpread(Colorant.Black))));
            Assert.That(item.ToProfile(), Is.EqualTo(kirjuri));
        }

        /// <summary>The user edits the edges of a measured spread, and the blur and the closing of the gaps in the file stay as they are.</summary>
        [Test]
        public void EditedSpreadKeepsItsBlurAndItsGaps()
        {
            DeviceProfile MakeProfile(float across) => new DeviceProfile("Kirjuri", 600, 600, new[] { Colorant.Black },
                new DevicePaper("Paper", new Dictionary<Colorant, ColorantSpread> { { Colorant.Black, new ColorantSpread(across, 4, 21, new GapClosing(30, 300, 400)) } }));
            DeviceProfiles.Write(MakeProfile(6), "Kirjuri.json");
            TargetDeviceSettingsViewModel section = CreateSection();
            section.SelectedDevice!.Spreads.Single().Across = 9;
            section.WriteTo(UserSettings.Current);
            Assert.That(DeviceProfiles.Find("Kirjuri.json"), Is.EqualTo(MakeProfile(9)));
        }

        /// <summary>A device that the user removes gives its place to the one before it. OK deletes its file.</summary>
        [Test]
        public void RemovedDeviceLosesItsFile()
        {
            TargetDeviceSettingsViewModel section = CreateSection();
            section.SelectedDevice = section.Devices[3];
            section.RemoveDeviceCommand.Execute(null);
            Assert.That(section.Devices, Has.Count.EqualTo(3));
            Assert.That(section.SelectedDevice, Is.SameAs(section.Devices[2]));
            Assert.That(DeviceProfiles.ReadAll(), Has.Count.EqualTo(2), "before OK");

            section.WriteTo(UserSettings.Current);
            Assert.That(DeviceProfiles.ReadAll(), Is.EquivalentTo(new Dictionary<string, DeviceProfile> { { "Kirjuri.json", kirjuri } }));
        }

        // Create the section as the settings window does.
        private static TargetDeviceSettingsViewModel CreateSection()
        {
            return new SettingsDialogViewModel(new SymbolDB(Util.GetFileInAppDirectory("symbols.xml"))).Sections.OfType<TargetDeviceSettingsViewModel>().Single();
        }
    }
}
