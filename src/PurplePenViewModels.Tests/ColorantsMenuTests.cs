// ColorantsMenuTests.cs
//
// Tests the check boxes of the submenu Colorants of the View menu.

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
    /// Tests which colorants the submenu has in each view, and that a check box shows and hides its colorant. The view model of
    /// the main window drives a controller on an event whose map has spot colorants, and the tests update the view model as the
    /// application does when it is idle.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class ColorantsMenuTests
    {
        private static readonly string[] processColorants = { "Cyan", "Magenta", "Yellow", "Black" };

        private OpenEvent openEvent = null!;
        private MainWindowViewModel viewModel = null!;

        /// <summary>Opens the event, whose map has only process colorants, and changes its map to one that has spot colorants.</summary>
        [SetUp]
        public async Task Initialize()
        {
            openEvent = await OpenEvent.OpenAsync();
            viewModel = openEvent.ViewModel;
            Assert.That(viewModel.Colorants.Select(item => item.Name), Is.EqualTo(processColorants), "the first map");

            string map = Path.Combine(OpenEvent.FindSources(), "MapModel", "TestFiles", "openmapper", "newpointedends.omap");
            openEvent.Controller.ChangeMapFile(MapType.OCAD, map, 10000, 0);
            viewModel.UpdateStateOnIdle();
        }

        /// <summary>Closes the event.</summary>
        [TearDown]
        public void CleanUp()
        {
            openEvent.Dispose();
        }

        /// <summary>The submenu has the process colorants first, and then the spot colorants of the map that the event has now.</summary>
        [Test]
        public void SubmenuHasTheColorantsOfTheMap()
        {
            Assert.That(viewModel.Colorants.Take(4).Select(item => item.Name), Is.EqualTo(processColorants));
            Assert.That(viewModel.Colorants.Skip(4).Select(item => item.Name), Is.EquivalentTo(new[] { "PURPLE", "BLACK", "GREEN", "BLUE", "BROWN", "YELLOW" }));
            Assert.That(viewModel.Colorants.Select(item => item.IsProcessColorant), Is.EqualTo(viewModel.Colorants.Select((item, index) => index < 4)));
        }

        /// <summary>
        /// The submenu has the colorants that the drawing has: each colorant in Plate Printing, the process colorants of the
        /// target device in Screened Laser Printing, and none in Palette Color Order.
        /// </summary>
        [Test]
        public void SubmenuHasTheColorantsInTheDrawing()
        {
            string[] all = viewModel.Colorants.Select(item => item.Name).ToArray();
            AssertInSubmenu("Plate Printing", all);

            viewModel.ShowScreenedViewCommand.Execute(null);
            AssertInSubmenu("Screened Laser Printing", processColorants);

            UserSettings.Current.TargetDeviceProfile = DeviceProfiles.Write(new DeviceProfile("Mustavalko", 600, 600, new[] { Colorant.Black }));
            viewModel.ShowScreenedViewCommand.Execute(null);
            AssertInSubmenu("Screened Laser Printing on a device with black", "Black");

            viewModel.SetPaletteColorOrderCommand.Execute(null);
            AssertInSubmenu("Palette Color Order");

            viewModel.SetColorantsCommand.Execute(null);
            AssertInSubmenu("Plate Printing again", all);
        }

        /// <summary>
        /// A check box hides its colorant from the map display and shows it again. The choice is the same in each view, and that
        /// of a spot colorant stays while the submenu does not have it.
        /// </summary>
        [Test]
        public void CheckBoxHidesItsColorantInEachView()
        {
            ColorantVisibility cyan = viewModel.Colorants[0], spotColorant = viewModel.Colorants[4];
            cyan.IsShown = spotColorant.IsShown = false;
            Assert.That(viewModel.MapDisplay!.HiddenColorants, Is.EquivalentTo(new[] { cyan.Colorant, spotColorant.Colorant }));

            viewModel.ShowScreenedViewCommand.Execute(null);
            viewModel.UpdateStateOnIdle();
            Assert.That(viewModel.MapDisplay.HiddenColorants, Is.EquivalentTo(new[] { cyan.Colorant, spotColorant.Colorant }));
            Assert.That(viewModel.Colorants.Where(item => !item.IsShown), Is.EqualTo(new[] { cyan, spotColorant }));

            cyan.IsShown = true;
            viewModel.SetColorantsCommand.Execute(null);
            viewModel.UpdateStateOnIdle();
            Assert.That(viewModel.MapDisplay.HiddenColorants, Is.EqualTo(new[] { spotColorant.Colorant }));
            Assert.That(viewModel.Colorants.Where(item => !item.IsShown), Is.EqualTo(new[] { spotColorant }));
        }

        // Check which colorants the submenu has, after an update.
        private void AssertInSubmenu(string view, params string[] names)
        {
            viewModel.UpdateStateOnIdle();
            Assert.That(viewModel.Colorants.Where(item => item.IsInDrawing).Select(item => item.Name), Is.EqualTo(names), view);
        }
    }
}
