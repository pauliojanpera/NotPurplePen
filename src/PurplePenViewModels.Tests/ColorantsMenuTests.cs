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
        private static readonly string[] displayColorants = { "Red", "Green", "Blue" };

        private OpenEvent openEvent = null!;
        private MainWindowViewModel viewModel = null!;

        /// <summary>Opens the event, whose map has only process colorants, and changes its map to one that has spot colorants.</summary>
        [SetUp]
        public async Task Initialize()
        {
            openEvent = await OpenEvent.OpenAsync();
            viewModel = openEvent.ViewModel;
            viewModel.UpdateStateOnIdle();
            Assert.That(viewModel.Colorants.Select(item => item.Name), Is.EqualTo(processColorants.Concat(displayColorants)), "the first map");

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

        /// <summary>
        /// The submenu has the process colorants first, then the spot colorants of the map that the event has now, and then the
        /// colorants of the display.
        /// </summary>
        [Test]
        public void SubmenuHasTheColorantsOfTheMap()
        {
            string[] names = viewModel.Colorants.Select(item => item.Name).ToArray();
            Assert.That(names.Take(4), Is.EqualTo(processColorants));
            Assert.That(names.Skip(4).SkipLast(3), Is.EquivalentTo(new[] { "PURPLE", "BLACK", "GREEN", "BLUE", "BROWN", "YELLOW" }));
            Assert.That(names.TakeLast(3), Is.EqualTo(displayColorants));
            Assert.That(viewModel.Colorants.Where(item => item.IsSpotColorant), Is.EqualTo(viewModel.Colorants.Skip(4).SkipLast(3)));
        }

        /// <summary>
        /// The submenu has the colorants of the presentation: red, green and blue in RGB, the process colorants in CMYK, each
        /// colorant of print in spot colors, and the process colorants of the target device when NotPurplePen makes the dots.
        /// </summary>
        [Test]
        public void SubmenuHasTheColorantsInTheDrawing()
        {
            string[] ofPrint = viewModel.Colorants.SkipLast(3).Select(item => item.Name).ToArray();
            AssertInSubmenu(MapPresentation.Display, displayColorants);
            AssertInSubmenu(MapPresentation.PlatePrinting, ofPrint);
            AssertInSubmenu(MapPresentation.ProcessTones, processColorants);
            AssertInSubmenu(MapPresentation.ScreenedLaserPrinting, processColorants);

            openEvent.SelectRecipeOf(MapPresentation.ScreenedLaserPrinting, DeviceProfiles.Write(new DeviceProfile("Mustavalko", 600, 600, new[] { Colorant.Black })));
            AssertIsInSubmenu("Black");
        }

        /// <summary>
        /// A check box hides its colorant from the map display and shows it again. The choice is the same in each view, and that
        /// of a colorant stays while the submenu does not have it.
        /// </summary>
        [Test]
        public void CheckBoxHidesItsColorantInEachView()
        {
            ColorantVisibility cyan = viewModel.Colorants[0], spotColorant = viewModel.Colorants[4], red = viewModel.Colorants[^3];
            cyan.IsShown = spotColorant.IsShown = red.IsShown = false;
            Assert.That(viewModel.MapDisplay!.HiddenColorants, Is.EquivalentTo(new[] { cyan.Colorant, spotColorant.Colorant, Colorant.Red }));

            Select(MapPresentation.ScreenedLaserPrinting);
            Assert.That(viewModel.MapDisplay.HiddenColorants, Is.EquivalentTo(new[] { cyan.Colorant, spotColorant.Colorant, Colorant.Red }));
            Assert.That(viewModel.Colorants.Where(item => !item.IsShown), Is.EqualTo(new[] { cyan, spotColorant, red }));

            cyan.IsShown = true;
            Select(MapPresentation.Display);
            red.IsShown = true;
            Select(MapPresentation.PlatePrinting);
            Assert.That(viewModel.MapDisplay.HiddenColorants, Is.EqualTo(new[] { spotColorant.Colorant }));
            Assert.That(viewModel.Colorants.Where(item => !item.IsShown), Is.EqualTo(new[] { spotColorant }));
        }

        // Check which colorants the submenu has when the map view shows a presentation.
        private void AssertInSubmenu(MapPresentation presentation, params string[] names)
        {
            Select(presentation);
            AssertIsInSubmenu(names);
        }

        // Check which colorants the submenu shows of the selected recipe.
        // names: the names of the colorants.
        private void AssertIsInSubmenu(params string[] names)
        {
            Assert.That(viewModel.Colorants.Where(item => item.IsInDrawing).Select(item => item.Name), Is.EqualTo(names), viewModel.MapDisplay!.Drawing.Presentation.ToString());
        }

        // Select a recipe that has the look of a presentation.
        private void Select(MapPresentation presentation)
        {
            openEvent.SelectRecipeOf(presentation);
        }
    }
}
