// EndProductMenuTests.cs
//
// Tests the submenu End Product of the View menu.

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
    /// Tests that the submenu has the end products, that the map view shows the one that the user selects, also at the next start,
    /// and that the bits of an end product whose dots NotPurplePen makes follow the event and the target device. The view model of
    /// the main window drives a controller on an event without a map, and the tests update the view model as the application does
    /// when it is idle.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class EndProductMenuTests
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
        /// The first start shows the display. A selected end product is shown and is the only one that is checked, and the next start
        /// shows it.
        /// </summary>
        [Test]
        public async Task MapViewShowsTheSelectedEndProductAlsoAtTheNextStart()
        {
            MapPresentation[] ofTheApplication = {
                MapPresentation.Display, MapPresentation.PlatePrinting, MapPresentation.ScreenedLaserPrinting, MapPresentation.PublishedImage, MapPresentation.PublishedPdf
            };
            Assert.That(viewModel.EndProducts.Select(item => item.Presentation), Is.EqualTo(ofTheApplication));
            Assert.That(viewModel.EndProducts.Select(item => item.Name.Key), Is.EqualTo(ofTheApplication.Select(presentation => "EndProduct_" + presentation.Id)));
            AssertShown(MapPresentation.Display);

            MapPresentations presentations = MapPresentations.ReadFrom(UserSettings.Current);
            presentations.Save(eveningMap);
            presentations.WriteTo(UserSettings.Current);
            await RestartAsync();
            AssertShown(MapPresentation.Display);
            Assert.That(viewModel.EndProducts.Select(item => item.Presentation), Is.EqualTo(ofTheApplication.Append(eveningMap)));
            Assert.That(viewModel.EndProducts.Last().Name, Is.EqualTo(TextReference.Literal("Evening map")));

            foreach (MapPresentation presentation in viewModel.EndProducts.Select(item => item.Presentation).ToArray()) {
                viewModel.EndProducts.Single(item => item.Presentation == presentation).SelectCommand.Execute(presentation);
                AssertShown(presentation);
                await RestartAsync();
                AssertShown(presentation);
            }
        }

        /// <summary>The intensity and the quality of the map do not apply to bits, and the control descriptions can be added only when the map shows them.</summary>
        [Test]
        public void EndProductTakesCommandsAway()
        {
            foreach (EndProductItem item in viewModel.EndProducts.ToArray()) {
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
        /// The screened view has the target device of the user settings, the print area and the scale of the active course, and
        /// the methods of the event, and it follows the changes of the event.
        /// </summary>
        [Test]
        public void ScreenedViewFollowsTheEvent()
        {
            DeviceProfile device = new DeviceProfile("Kirjuri", 600, 600, Colorant.ProcessColorants);
            UserSettings.Current.TargetDeviceProfile = DeviceProfiles.Write(device);
            Select(MapPresentation.ScreenedLaserPrinting);
            RectangleF page = controller.GetCurrentPrintAreaRectangle(PrintAreaKind.OnePart);
            Assert.That(page.Width, Is.EqualTo(827 * 0.254F * 10000 / 15000).Within(0.01));
            Assert.That(ShownBits, Is.EqualTo(new ScreenedView(device, page, 10000F / 15000F, false, DepthReductionMethods.None)));

            DepthReductionMethods methods = new DepthReductionMethods(new PaletteColorMethod[0], new Dictionary<Colorant, DepthReductionMethod> {
                { Colorant.Black, ThresholdMethod.AmScreen("Lines", 85, 45, SpotFunction.Euclidean) }
            });
            controller.SetDepthReductionMethods(methods);
            controller.ChangeAllControlsProperties(5000, DescriptionKind.Symbols);
            viewModel.UpdateStateOnIdle();
            RectangleF changedPage = controller.GetCurrentPrintAreaRectangle(PrintAreaKind.OnePart);
            Assert.That(changedPage.Width, Is.EqualTo(page.Width / 2).Within(0.01));
            Assert.That(ShownBits, Is.EqualTo(new ScreenedView(device, changedPage, 5000F / 15000F, false, methods)));

            Select(MapPresentation.PlatePrinting);
            Assert.That(ShownBits, Is.Null);
        }

        /// <summary>The bits are those of a page that is turned to portrait when the end product turns a wide page and the page is wide.</summary>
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
                title = "End products",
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

        // Select an end product in the submenu.
        private void Select(MapPresentation presentation)
        {
            viewModel.SelectEndProductCommand.Execute(presentation);
            viewModel.UpdateStateOnIdle();
        }

        // Check that the map view shows an end product, and that its item is the only one that is checked, after an update. A click
        // changes the check mark of its item itself, which the update sets right.
        private void AssertShown(MapPresentation presentation)
        {
            foreach (EndProductItem item in viewModel.EndProducts)
                item.IsSelected = !item.IsSelected;
            viewModel.UpdateStateOnIdle();
            Assert.That(viewModel.MapDisplay!.Drawing.Presentation, Is.EqualTo(presentation));
            Assert.That(viewModel.EndProducts.Where(item => item.IsSelected).Select(item => item.Presentation), Is.EqualTo(new[] { presentation }));
        }
    }
}
