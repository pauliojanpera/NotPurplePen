// RecipeTargetDeviceTests.cs
//
// Tests of the target device of a recipe, which the user selects in the step Destination of the recipe panel.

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
    /// Selects the device that prints the output, and adds and removes devices in the settings window. PresentationExportTests has the dots and the
    /// TIFFs of two devices, and ProofTests has their proofs.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class RecipeTargetDeviceTests : RecipePanelTestBase
    {
        private static readonly DeviceProfile kirjuri = new DeviceProfile("Kirjuri", 600, 600, Colorant.ProcessColorants);
        private static readonly DeviceProfile office = new DeviceProfile("Office", 1200, 1200, Colorant.ProcessColorants);

        private RecipeStepViewModel DestinationStep => Step(RecipeStep.Destination);

        private TargetDeviceTabViewModel Choice => Panel.DestinationTab.TargetDevice;

        private IEnumerable<string> DeviceNames => Choice.Devices.Select(device => device.Name);

        private string? SelectedDevice => Choice.Device?.Name;

        // The device whose dots the map view shows.
        private DeviceProfile ShownDevice => Shown.Drawing.ScreenedView!.TargetDevice;

        /// <summary>
        /// Among all the steps, the device is always in its place. It is a question of each recipe whose output a device prints on paper, as neither a file nor
        /// the printer tells its device, and the part tells whether the device changes the output or only the proof. For another recipe, it tells why no device is
        /// necessary.
        /// </summary>
        [Test]
        public void StepTellsTheDeviceInItsPlace()
        {
            Edit(Recipe.ProcessTonesId);
            AssertDevice("deviceOfFileIsNotKnown", "deviceChangesOnlyProof");
            Panel.Select(PrintContent.CourseMaps, PrintFormat.Raster);
            AssertDevice("deviceOfPrinterIsNotKnown", "deviceChangesOnlyProof");
            Choose(Panel.RasterizingStep, PresentationRasterizer.NotPurplePen);
            AssertDevice("deviceOfFileIsNotKnown", "notPurplePenRasterizesForDevice");

            Edit(Recipe.PlatePrintingId);
            AssertNoDevice("platePrintingHasNoDevice");
            Choose(Panel.MediumStep, PresentationMedium.Display);
            AssertNoDevice("outputIsSeenOnDisplay");
            foreach (PrintContent content in new[] { PrintContent.Descriptions, PrintContent.PunchCards }) {
                Panel.Select(content, PrintFormat.Pdf);
                AssertNoDevice("sheetsHaveNoMap");
            }
            Panel.Select(PrintContent.CourseData, PrintFormat.Gpx);
            AssertNoDevice("courseDataIsNotPrinted");

            Window.NewRecipeCommand.Execute(null);
            Assert.That((Choice.IsShown, Choice.DeviceQuestion.IsShown, Choice.Title, Choice.Reason, Choice.Effect), Is.EqualTo((true, false, (TextReference?)null, Text("deviceFollowsFromDestination"), (TextReference?)null)));
            Panel.DestinationTab.File.Select();
            AssertDevice("deviceOfFileIsNotKnown", "deviceChangesOnlyProof");

            void AssertDevice(string reason, string effect) =>
                Assert.That((Choice.IsShown, Choice.DeviceQuestion.IsShown, Choice.Title, Choice.Reason, Choice.Effect), Is.EqualTo((true, true, (TextReference?)null, Text(reason), Text(effect))));
            void AssertNoDevice(string reason) =>
                Assert.That((Choice.IsShown, Choice.DeviceQuestion.IsShown, Choice.Title, Choice.Reason, Choice.Effect), Is.EqualTo((true, false, Text("noDevice"), Text(reason), (TextReference?)null)));
            static TextReference Text(string name) => new TextReference("PrintAndExport_" + name);
        }

        /// <summary>
        /// The step has the devices: those of the application, and then those of the user by name. The step names a device that is not the default one, and the
        /// map view shows its dots when NotPurplePen makes them. The preset recipe asks the folder and the device, and not the destination, which is a file. So the
        /// device is an answer, which it suggests at the next run.
        /// </summary>
        [Test]
        public void StepHasTheDevices()
        {
            DeviceProfiles.Write(office);
            DeviceProfiles.Write(kirjuri);
            Edit(Recipe.ScreenedLaserPrintingId);
            TextReference file = Panel.DestinationTab.File.Name, folder = new TextReference("PrintAndExport_eventFileFolder");
            Assert.That((Choice.HasChoices, SelectedDevice), Is.EqualTo((true, DeviceProfile.Default.Name)));
            Assert.That(DeviceNames, Is.EqualTo(new[] { DeviceProfile.Default.Name, "Brother MFC-L9550CDW", "Kirjuri", "Office" }));
            TextReference asked = new TextReference("Recipe_questionsAreAsked", RecipeNames.OfQuestions(new[] { RecipeQuestion.Folder, RecipeQuestion.TargetDevice }));
            Assert.That((DestinationStep.Summary, DestinationStep.Answers), Is.EqualTo((new[] { asked, file }, new[] { file, folder })));

            SelectDevice("Kirjuri");
            Choice.Device = null;       // The list has no selected item while the view loads.
            Assert.That((SelectedDevice, ShownDevice, Panel.CreateRequest().RouteSettings.TargetDevice), Is.EqualTo(("Kirjuri", kirjuri, "Kirjuri.json")));
            Assert.That((DestinationStep.Summary, DestinationStep.Answers), Is.EqualTo((new[] { asked, file }, new[] { file, folder, TextReference.Literal("Kirjuri") })));

            Choose(Panel.RasterizingStep, PresentationRasterizer.Device);
            Assert.That((Choice.HasChoices, SelectedDevice, Shown.Drawing.ScreenedView), Is.EqualTo((true, "Kirjuri", (ScreenedView?)null)), "the map shows only what NotPurplePen makes");
            Choose(Panel.RasterizingStep, PresentationRasterizer.NotPurplePen);
            Assert.That((Choice.HasChoices, SelectedDevice, ShownDevice), Is.EqualTo((true, "Kirjuri", kirjuri)));

            Panel.HideCommand.Execute(null);
            Assert.That((IsChanged, Saved(Panel.Recipe.Key).RouteSettings.TargetDevice), Is.EqualTo((false, "Kirjuri.json")));
        }

        /// <summary>The button of the step opens the settings window, and the step then has the device that the user has added there.</summary>
        [Test]
        public async Task StepHasTheDeviceThatTheUserAddsInTheSettingsWindow()
        {
            Edit(Recipe.ScreenedLaserPrintingId);
            Assert.That(DeviceNames, Is.EqualTo(new[] { DeviceProfile.Default.Name, "Brother MFC-L9550CDW" }));
            await openEvent.EditDevicesAsync(section => {
                section.AddDeviceCommand.Execute(null);
                section.SelectedDevice!.Name = "Kirjuri";
            });
            Assert.That(DeviceNames, Is.EqualTo(new[] { DeviceProfile.Default.Name, "Brother MFC-L9550CDW", "Kirjuri" }));
            Assert.That((SelectedDevice, ShownDevice, IsChanged), Is.EqualTo((DeviceProfile.Default.Name, DeviceProfile.Default, false)));
        }

        /// <summary>
        /// A recipe whose device the user removes has the default device, whose dots the map view shows, and asks the device at the run. That is no
        /// change, as with a destination that there is no more.
        /// </summary>
        [Test]
        public async Task RecipeAsksADeviceInPlaceOfAMissingOne()
        {
            DeviceProfiles.Write(kirjuri);
            SaveAs("Kirjuri", Recipe.ScreenedLaserPrintingId);
            SelectDevice("Kirjuri");
            foreach (RecipeStepViewModel step in Panel.Steps.Where(step => step.IsAsked).ToArray())
                Ask(step.Step, false);
            Panel.SaveCommand.Execute(null);
            Assert.That((DestinationStep.IsDecided, ShownDevice, Window.RunName.ToString()), Is.EqualTo((true, kirjuri, "Kirjuri")));
            SelectDevice(DeviceProfile.Default.Name);
            Assert.That(IsChanged, Is.True, "the recipe has decided its device");
            Panel.RevertCommand.Execute(null);

            await openEvent.EditDevicesAsync(section => section.RemoveDeviceCommand.Execute(null));
            Assert.That((DestinationStep.IsAsked, Choice.Devices.Count, SelectedDevice, ShownDevice), Is.EqualTo((true, 2, DeviceProfile.Default.Name, DeviceProfile.Default)));
            Assert.That((IsChanged, Saved("user:Kirjuri").RouteSettings.TargetDevice, Window.RunName.ToString()), Is.EqualTo((false, "Kirjuri.json", "Recipe_withDots(Kirjuri)")));

            Panel.HideCommand.Execute(null);
            await Window.RunRecipeCommand.ExecuteAsync(null);
            Assert.That((Panel.IsAsking, Panel.SelectedStep), Is.EqualTo((true, (RecipePanelStepViewModel)DestinationStep)));
            Assert.That(ShownQuestions, Is.EqualTo(new[] { RecipeQuestion.TargetDevice }));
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
            SelectDevice("Kirjuri");
            Panel.ContentStep.HasSelectedCourses = true;
            Panel.ContentStep.SelectCourses(new[] { openEvent.FindCourse("Course 1") }, new Dictionary<Id<Course>, VariationChoices>());
            await Window.RunRecipeCommand.ExecuteAsync(null);
            await Panel.RunCommand.ExecuteAsync(null);
            Assert.That(Panel.IsShown, Is.False, "the recipe has run");

            StartScreenedRecipe();
            Assert.That((SelectedDevice, ShownDevice), Is.EqualTo(("Kirjuri", kirjuri)));
            SelectDevice(DeviceProfile.Default.Name);
            Choose(Panel.RasterizingStep, PresentationRasterizer.Device);
            Choose(Panel.RasterizingStep, PresentationRasterizer.NotPurplePen);
            Assert.That((SelectedDevice, ShownDevice), Is.EqualTo((DeviceProfile.Default.Name, DeviceProfile.Default)), "the user has selected the default device");

            DeviceProfiles.Delete(fileName);
            StartScreenedRecipe();
            Assert.That((SelectedDevice, ShownDevice, Panel.Findings.Any(finding => finding.IsObstacle)), Is.EqualTo((DeviceProfile.Default.Name, DeviceProfile.Default, false)));

            // Starts a new recipe with the values of one whose dots the printer makes, and lets NotPurplePen make them.
            void StartScreenedRecipe()
            {
                Select(Recipe.ProcessTonesId);
                Window.NewRecipeCommand.Execute(null);
                Choose(Panel.RasterizingStep, PresentationRasterizer.NotPurplePen);
            }
        }

        private void SelectDevice(string name)
        {
            Choice.Device = Choice.Devices.Single(device => device.Name == name);
        }
    }
}
