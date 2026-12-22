// ScreenedViewMenuTests.cs
//
// Tests the choice Screened Laser Printing of the View menu, beside Palette Color Order and Plate Printing.

using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Tests that the choices of the View menu tell and change how the map display draws, and that the screened view follows
    /// the event and the target device. The view model of the main window drives a controller on an event without a map, and
    /// the tests update the view model as the application does when it is idle.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class ScreenedViewMenuTests
    {
        private UserSettingsOfTest settings = null!;
        private StandInDialogService dialogs = null!;
        private MainWindowViewModel viewModel = null!;
        private Controller controller = null!;

        /// <summary>Creates the event, at 1:10000 on a map scale of 1:15000.</summary>
        [SetUp]
        public async Task Initialize()
        {
            settings = new UserSettingsOfTest();
            dialogs = new StandInDialogService();
            Services.RegisterServiceProvider(new StandInServices(dialogs));
            viewModel = new MainWindowViewModel();
            controller = new Controller(viewModel);
            Assert.That(await controller.InitialNewEvent(new Controller.CreateEventInfo {
                title = "Screened view",
                eventFileName = Path.Combine(settings.Folder, "event.ppen"),
                mapType = MapType.None,
                scale = 15000,
                allControlsPrintScale = 10000,
                firstCode = 31,
                descriptionStandard = "2018",
                mapStandard = "2017",
                blend = PurpleColorBlend.Blend,
                printArea = new PrintArea { autoPrintArea = true, restrictToPageSize = true, pageWidth = 827, pageHeight = 1169 },
            }), Is.True);
            viewModel.UpdateStateOnIdle();
        }

        /// <summary>Puts the user settings of the other tests back.</summary>
        [TearDown]
        public void CleanUp()
        {
            controller.Dispose();
            settings.Dispose();
        }

        /// <summary>One of the three choices is checked: that of the drawing of the map display.</summary>
        [Test]
        public void OneChoiceIsChecked()
        {
            AssertChecked(paletteColorOrder: false, screened: false, plates: true);

            viewModel.ShowScreenedViewCommand.Execute(null);
            AssertChecked(paletteColorOrder: false, screened: true, plates: false);
            Assert.That(viewModel.MapDisplay!.ScreenedView, Is.Not.Null);

            viewModel.SetPaletteColorOrderCommand.Execute(null);
            AssertChecked(paletteColorOrder: true, screened: false, plates: false);
            Assert.That(viewModel.MapDisplay.ScreenedView, Is.Null);

            viewModel.ShowScreenedViewCommand.Execute(null);
            AssertChecked(paletteColorOrder: false, screened: true, plates: false);

            viewModel.SetColorantsCommand.Execute(null);
            AssertChecked(paletteColorOrder: false, screened: false, plates: true);
            Assert.That(viewModel.MapDisplay.ScreenedView, Is.Null);
        }

        /// <summary>
        /// The screened view has the target device of the user settings, the print area and the scale of the active course, and
        /// the methods of the event, and it follows the changes of the event.
        /// </summary>
        [Test]
        public void ScreenedViewFollowsTheEvent()
        {
            DeviceProfile device = new DeviceProfile("Kirjuri", 600, 600, Colorant.ProcessColorants);
            UserSettings.Current.TargetDeviceProfile = DeviceProfiles.Write(device);
            viewModel.ShowScreenedViewCommand.Execute(null);
            RectangleF page = controller.GetCurrentPrintAreaRectangle(PrintAreaKind.OnePart);
            Assert.That(page.Width, Is.EqualTo(827 * 0.254F * 10000 / 15000).Within(0.01));
            Assert.That(viewModel.MapDisplay!.ScreenedView, Is.EqualTo(new ScreenedView(device, page, 10000F / 15000F, DepthReductionMethods.None)));

            DepthReductionMethods methods = new DepthReductionMethods(new PaletteColorMethod[0], new Dictionary<Colorant, DepthReductionMethod> {
                { Colorant.Black, ThresholdMethod.AmScreen("Lines", 85, 45, SpotFunction.Euclidean) }
            });
            controller.SetDepthReductionMethods(methods);
            controller.ChangeAllControlsProperties(5000, DescriptionKind.Symbols);
            viewModel.UpdateStateOnIdle();
            RectangleF changedPage = controller.GetCurrentPrintAreaRectangle(PrintAreaKind.OnePart);
            Assert.That(changedPage.Width, Is.EqualTo(page.Width / 2).Within(0.01));
            Assert.That(viewModel.MapDisplay.ScreenedView, Is.EqualTo(new ScreenedView(device, changedPage, 5000F / 15000F, methods)));
        }

        /// <summary>
        /// The settings window changes the target device of a screened map, and leaves a map that is not screened as it is.
        /// </summary>
        [Test]
        public async Task SettingsWindowChangesTheTargetDeviceOfAScreenedMap()
        {
            dialogs.Answer = dialog => {
                TargetDeviceSettingsViewModel section = ((SettingsDialogViewModel)dialog).Sections.OfType<TargetDeviceSettingsViewModel>().Single();
                section.AddDeviceCommand.Execute(null);
                section.SelectedDevice!.Name = "Kirjuri";
                return true;
            };
            await viewModel.ShowSettingsDialogCommand.ExecuteAsync(null);
            Assert.That(viewModel.MapDisplay!.ScreenedView, Is.Null);

            viewModel.ShowScreenedViewCommand.Execute(null);
            Assert.That(viewModel.MapDisplay.ScreenedView!.TargetDevice.Name, Is.EqualTo("Kirjuri"));
            dialogs.Answer = dialog => {
                TargetDeviceSettingsViewModel section = ((SettingsDialogViewModel)dialog).Sections.OfType<TargetDeviceSettingsViewModel>().Single();
                section.SelectedDevice = section.Devices[0];
                return true;
            };
            await viewModel.ShowSettingsDialogCommand.ExecuteAsync(null);
            Assert.That(viewModel.MapDisplay.ScreenedView!.TargetDevice, Is.EqualTo(DeviceProfile.Default));
        }

        // Check which of the three choices is checked, after an update. A click changes the check mark of its item itself,
        // which the update sets right.
        private void AssertChecked(bool paletteColorOrder, bool screened, bool plates)
        {
            viewModel.PaletteColorOrderChecked = viewModel.ScreenedViewChecked = viewModel.ColorantsRenderingMode = false;
            viewModel.UpdateStateOnIdle();
            Assert.That((viewModel.PaletteColorOrderChecked, viewModel.ScreenedViewChecked, viewModel.ColorantsRenderingMode), Is.EqualTo((paletteColorOrder, screened, plates)));
        }
    }
}
