// RecipeTargetDeviceTests.cs
//
// Tests of the target device of a recipe, which the user selects in the step Destination of the recipe panel.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Selects the device for which NotPurplePen makes the dots, and adds and removes devices in the settings window. PresentationExportTests has
    /// the dots and the TIFFs of two devices.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class RecipeTargetDeviceTests : RecipePanelTestBase
    {
        private static readonly DeviceProfile kirjuri = new DeviceProfile("Kirjuri", 600, 600, Colorant.ProcessColorants);
        private static readonly DeviceProfile office = new DeviceProfile("Office", 1200, 1200, Colorant.ProcessColorants);

        private RecipeStepViewModel DestinationStep => Step(RecipeStep.Destination);

        private TargetDeviceTabViewModel Choice => Panel.DestinationTab.TargetDevice;

        // The device whose dots the map view shows.
        private DeviceProfile ShownDevice => Shown.Drawing.ScreenedView!.TargetDevice;

        /// <summary>
        /// The depth-reduced TIFF has the devices below it while it is selected: the default device first, and then those of the user by name.
        /// The step names a device that is not the default one, and the map view shows its dots. The recipe keeps its device while the printer
        /// makes the dots. The preset recipe asks its destination, so the device is an answer, which it suggests at the next run.
        /// </summary>
        [Test]
        public void TiffHasTheDevicesBelowIt()
        {
            DeviceProfiles.Write(office);
            DeviceProfiles.Write(kirjuri);
            Edit(Recipe.ScreenedLaserPrintingId);
            PrintAndExportOption tiff = Destination("file:separated-tiff");
            Assert.That(Destinations.Where(option => option.Details != null), Is.EqualTo(new[] { tiff }));
            Assert.That((tiff.Details, tiff.HasShownDetails, Choice.HasChoices, Choice.DeviceIndex), Is.EqualTo(((ViewModelBase?)Choice, true, true, 0)));
            Assert.That(Choice.Devices, Is.EqualTo(new[] { DeviceProfile.Default.Name, "Kirjuri", "Office" }));
            Assert.That(DestinationStep.Summary, Is.EqualTo(new[] { tiff.Name }));

            Choice.DeviceIndex = 1;
            Choice.DeviceIndex = -1;    // The list has no selected item while the view loads.
            Assert.That((Choice.DeviceIndex, ShownDevice, Panel.CreateRequest().RouteSettings.TargetDevice), Is.EqualTo((1, kirjuri, "Kirjuri.json")));
            Assert.That(DestinationStep.Summary, Is.EqualTo(new[] { tiff.Name, TextReference.Literal("Kirjuri") }));

            Choose(Panel.RasterizingStep, PresentationRasterizer.Device);
            Assert.That((tiff.HasShownDetails, Choice.HasChoices, DestinationStep.Summary.Count), Is.EqualTo((false, false, 1)));
            Choose(Panel.RasterizingStep, PresentationRasterizer.NotPurplePen);
            Assert.That((tiff.HasShownDetails, Choice.DeviceIndex, ShownDevice), Is.EqualTo((true, 1, kirjuri)));

            Panel.HideCommand.Execute(null);
            Assert.That((IsChanged, Saved(Panel.Recipe.Key).RouteSettings.TargetDevice), Is.EqualTo((false, "Kirjuri.json")));
        }

        /// <summary>The button of the step opens the settings window, and the step then has the device that the user has added there.</summary>
        [Test]
        public async Task StepHasTheDeviceThatTheUserAddsInTheSettingsWindow()
        {
            Edit(Recipe.ScreenedLaserPrintingId);
            Assert.That(Choice.Devices, Is.EqualTo(new[] { DeviceProfile.Default.Name }));
            await EditDevicesAsync(section => {
                section.AddDeviceCommand.Execute(null);
                section.SelectedDevice!.Name = "Kirjuri";
            });
            Assert.That(Choice.Devices, Is.EqualTo(new[] { DeviceProfile.Default.Name, "Kirjuri" }));
            Assert.That((Choice.DeviceIndex, ShownDevice, IsChanged), Is.EqualTo((0, DeviceProfile.Default, false)));
        }

        /// <summary>
        /// A recipe whose device the user removes has the default device, whose dots the map view shows, and asks its destination at the run. That
        /// is no change, as with a destination that there is no more.
        /// </summary>
        [Test]
        public async Task RecipeAsksItsDestinationWithoutItsDevice()
        {
            DeviceProfiles.Write(kirjuri);
            SaveAs("Kirjuri", Recipe.ScreenedLaserPrintingId);
            Choice.DeviceIndex = 1;
            foreach (RecipeStepViewModel step in Panel.Steps.Where(step => step.IsAsked).ToArray())
                step.AsksEachTime = false;
            Panel.SaveCommand.Execute(null);
            Assert.That((DestinationStep.IsDecided, ShownDevice, Window.RunName.ToString()), Is.EqualTo((true, kirjuri, "Kirjuri")));
            Choice.DeviceIndex = 0;
            Assert.That(IsChanged, Is.True, "the recipe has decided its device");
            Panel.RevertCommand.Execute(null);

            await EditDevicesAsync(section => section.RemoveDeviceCommand.Execute(null));
            Assert.That((DestinationStep.IsAsked, Choice.Devices.Count, Choice.DeviceIndex, ShownDevice), Is.EqualTo((true, 1, 0, DeviceProfile.Default)));
            Assert.That((IsChanged, Saved("user:Kirjuri").RouteSettings.TargetDevice, Window.RunName.ToString()), Is.EqualTo((false, "Kirjuri.json", "Recipe_withDots(Kirjuri)")));

            Panel.HideCommand.Execute(null);
            await Window.RunRecipeCommand.ExecuteAsync(null);
            Assert.That((Panel.IsAsking, Panel.SelectedStep), Is.EqualTo((true, (RecipePanelStepViewModel)DestinationStep)));
            Assert.That(Panel.ShownSteps, Is.EqualTo(new[] { DestinationStep }));
            Assert.That(openEvent.ListWrittenFiles(), Is.Empty);
        }

        /// <summary>
        /// A new recipe suggests the device of the last run until the user selects one. A device that there is no more is not suggested.
        /// </summary>
        [Test]
        public async Task NewRecipeSuggestsTheLastDevice()
        {
            string fileName = DeviceProfiles.Write(kirjuri);
            Edit(Recipe.ScreenedLaserPrintingId);
            Choice.DeviceIndex = 1;
            Panel.ContentStep.HasSelectedCourses = true;
            Panel.ContentStep.SelectCourses(new[] { openEvent.FindCourse("Course 1") }, new Dictionary<Id<Course>, VariationChoices>());
            await Window.RunRecipeCommand.ExecuteAsync(null);
            await Panel.RunCommand.ExecuteAsync(null);
            Assert.That(Panel.IsShown, Is.False, "the recipe has run");

            StartScreenedRecipe();
            Assert.That((Choice.DeviceIndex, ShownDevice), Is.EqualTo((1, kirjuri)));
            Choice.DeviceIndex = 0;
            Choose(Panel.RasterizingStep, PresentationRasterizer.Device);
            Choose(Panel.RasterizingStep, PresentationRasterizer.NotPurplePen);
            Assert.That((Choice.DeviceIndex, ShownDevice), Is.EqualTo((0, DeviceProfile.Default)), "the user has selected the default device");

            DeviceProfiles.Delete(fileName);
            StartScreenedRecipe();
            Assert.That((Choice.DeviceIndex, ShownDevice, Panel.Findings.Any(finding => finding.IsObstacle)), Is.EqualTo((0, DeviceProfile.Default, false)));

            // Starts a new recipe with the values of one whose dots the printer makes, and lets NotPurplePen make them.
            void StartScreenedRecipe()
            {
                Select(Recipe.ProcessTonesId);
                Window.NewRecipeCommand.Execute(null);
                Choose(Panel.RasterizingStep, PresentationRasterizer.NotPurplePen);
            }
        }

        // Opens the settings window with the button of the step, edits the devices there and accepts the window.
        // edit: edits the devices.
        private async Task EditDevicesAsync(Action<TargetDeviceSettingsViewModel> edit)
        {
            openEvent.Answer = dialog => {
                edit(((SettingsDialogViewModel)dialog).Sections.OfType<TargetDeviceSettingsViewModel>().Single());
                return Task.FromResult(true);
            };
            await Choice.EditDevicesCommand.ExecuteAsync(null);
        }
    }
}
