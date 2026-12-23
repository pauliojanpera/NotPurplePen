// PresentationMenuTests.cs
//
// Tests the submenu Presentation of the View menu.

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
    /// Tests that the submenu has the presentations, that the map view shows the one that the user selects, also at the next start,
    /// and that the bits of a presentation whose dots NotPurplePen makes follow the event and the target device. The view model of
    /// the main window drives a controller on an event without a map, and the tests update the view model as the application does
    /// when it is idle.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class PresentationMenuTests
    {
        private static readonly MapPresentation eveningMap = MapPresentation.PublishedPdf with { Id = null, Name = "Evening map", HasBaseMap = false };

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
            await StartAsync(isLandscape: false);
        }

        /// <summary>Puts the user settings of the other tests back.</summary>
        [TearDown]
        public void CleanUp()
        {
            controller.Dispose();
            settings.Dispose();
        }

        /// <summary>
        /// The first start shows the display. A selected presentation is shown and is the only one that is checked, and the next start
        /// shows it.
        /// </summary>
        [Test]
        public async Task MapViewShowsTheSelectedPresentationAlsoAtTheNextStart()
        {
            MapPresentation[] ofTheApplication = {
                MapPresentation.Display, MapPresentation.PlatePrinting, MapPresentation.ScreenedLaserPrinting, MapPresentation.PublishedImage, MapPresentation.PublishedPdf
            };
            Assert.That(viewModel.PresentationItems.Select(item => item.Presentation), Is.EqualTo(ofTheApplication));
            Assert.That(viewModel.PresentationItems.Select(item => item.Name.Key), Is.EqualTo(ofTheApplication.Select(presentation => "Presentation_" + presentation.Id)));
            AssertShown(MapPresentation.Display);

            MapPresentations presentations = MapPresentations.ReadFrom(UserSettings.Current);
            presentations.Save(eveningMap);
            presentations.WriteTo(UserSettings.Current);
            await RestartAsync();
            AssertShown(MapPresentation.Display);
            Assert.That(viewModel.PresentationItems.Select(item => item.Presentation), Is.EqualTo(ofTheApplication.Append(eveningMap)));
            Assert.That(viewModel.PresentationItems.Last().Name, Is.EqualTo(TextReference.Literal("Evening map")));

            foreach (MapPresentation presentation in viewModel.PresentationItems.Select(item => item.Presentation).ToArray()) {
                viewModel.PresentationItems.Single(item => item.Presentation == presentation).SelectCommand.Execute(presentation);
                AssertShown(presentation);
                await RestartAsync();
                AssertShown(presentation);
            }
        }

        /// <summary>The intensity and the quality of the map do not apply to bits, and the control descriptions can be added only when the map shows them.</summary>
        [Test]
        public void PresentationTakesCommandsAway()
        {
            foreach (PresentationItem item in viewModel.PresentationItems.ToArray()) {
                Select(item.Presentation);
                Assert.That(viewModel.IsMapScreened, Is.EqualTo(item.Presentation == MapPresentation.ScreenedLaserPrinting), item.Presentation.Id);
                Assert.That(viewModel.AddDescriptionsCommand.CanExecute(null), Is.True, item.Presentation.Id);
            }

            Select(MapPresentation.PublishedPdf with { HasControlDescriptions = false });
            Assert.That(viewModel.AddDescriptionsCommand.CanExecute(null), Is.False);
            Select(MapPresentation.PublishedPdf);
            Assert.That(viewModel.AddDescriptionsCommand.CanExecute(null), Is.True);
        }

        /// <summary>
        /// The screened view has the target device of the user settings, and the print area and the scale of the active course, and it
        /// follows the changes of the event.
        /// </summary>
        [Test]
        public void ScreenedViewFollowsTheEvent()
        {
            DeviceProfile device = new DeviceProfile("Kirjuri", 600, 600, Colorant.ProcessColorants);
            UserSettings.Current.TargetDeviceProfile = DeviceProfiles.Write(device);
            Select(MapPresentation.ScreenedLaserPrinting);
            RectangleF page = controller.GetCurrentPrintAreaRectangle(PrintAreaKind.OnePart);
            Assert.That(page.Width, Is.EqualTo(827 * 0.254F * 10000 / 15000).Within(0.01));
            Assert.That(ShownBits, Is.EqualTo(new ScreenedView(device, page, 10000F / 15000F, false)));

            controller.ChangeAllControlsProperties(5000, DescriptionKind.Symbols);
            viewModel.UpdateStateOnIdle();
            RectangleF changedPage = controller.GetCurrentPrintAreaRectangle(PrintAreaKind.OnePart);
            Assert.That(changedPage.Width, Is.EqualTo(page.Width / 2).Within(0.01));
            Assert.That(ShownBits, Is.EqualTo(new ScreenedView(device, changedPage, 5000F / 15000F, false)));

            Select(MapPresentation.PlatePrinting);
            Assert.That(ShownBits, Is.Null);
        }

        /// <summary>The bits are those of a page that is turned to portrait when the presentation turns a wide page and the page is wide.</summary>
        /// <param name="isLandscape">Whether the page is wide.</param>
        [Test]
        public async Task ScreenedViewHasTheBitsOfATurnedPage([Values] bool isLandscape)
        {
            controller.Dispose();
            await StartAsync(isLandscape);
            foreach (bool turnsWidePage in new[] { false, true }) {
                Select(MapPresentation.ScreenedLaserPrinting with { TurnsWidePage = turnsWidePage });
                Assert.That(ShownBits!.Page.Width > ShownBits.Page.Height, Is.EqualTo(isLandscape));
                Assert.That(ShownBits.IsTurned, Is.EqualTo(turnsWidePage && isLandscape));
            }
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
            AssertShown(MapPresentation.Display);

            Select(MapPresentation.ScreenedLaserPrinting);
            Assert.That(ShownBits!.TargetDevice.Name, Is.EqualTo("Kirjuri"));
            dialogs.Answer = dialog => {
                TargetDeviceSettingsViewModel section = ((SettingsDialogViewModel)dialog).Sections.OfType<TargetDeviceSettingsViewModel>().Single();
                section.SelectedDevice = section.Devices[0];
                return true;
            };
            await viewModel.ShowSettingsDialogCommand.ExecuteAsync(null);
            Assert.That(ShownBits!.TargetDevice, Is.EqualTo(DeviceProfile.Default));
        }

        // The bits that the map view shows, or null.
        private ScreenedView? ShownBits => viewModel.MapDisplay!.Drawing.ScreenedView;

        // Start the application on a new event without a map.
        // isLandscape: whether the page of the event is wide.
        private async Task StartAsync(bool isLandscape)
        {
            viewModel = new MainWindowViewModel();
            controller = new Controller(viewModel);
            Assert.That(await controller.InitialNewEvent(new Controller.CreateEventInfo {
                title = "Presentations",
                eventFileName = Path.Combine(settings.Folder, "event.ppen"),
                mapType = MapType.None,
                scale = 15000,
                allControlsPrintScale = 10000,
                firstCode = 31,
                descriptionStandard = "2018",
                mapStandard = "2017",
                blend = PurpleColorBlend.Blend,
                printArea = new PrintArea { autoPrintArea = true, restrictToPageSize = true, pageWidth = 827, pageHeight = 1169, pageLandscape = isLandscape },
            }), Is.True);
            viewModel.UpdateStateOnIdle();
        }

        // Start the application again, which reads the user settings from their file.
        private async Task RestartAsync()
        {
            UserSettings.Current.Save();
            controller.Dispose();
            settings.Read();
            await StartAsync(isLandscape: false);
        }

        // Select a presentation in the submenu.
        private void Select(MapPresentation presentation)
        {
            viewModel.SelectPresentationCommand.Execute(presentation);
            viewModel.UpdateStateOnIdle();
        }

        // Check that the map view shows a presentation, and that its item is the only one that is checked, after an update. A click
        // changes the check mark of its item itself, which the update sets right.
        private void AssertShown(MapPresentation presentation)
        {
            foreach (PresentationItem item in viewModel.PresentationItems)
                item.IsSelected = !item.IsSelected;
            viewModel.UpdateStateOnIdle();
            Assert.That(viewModel.MapDisplay!.Drawing.Presentation, Is.EqualTo(presentation));
            Assert.That(viewModel.PresentationItems.Where(item => item.IsSelected).Select(item => item.Presentation), Is.EqualTo(new[] { presentation }));
        }
    }
}
