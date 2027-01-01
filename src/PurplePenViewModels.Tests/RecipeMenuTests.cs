// RecipeMenuTests.cs
//
// Tests of the selected recipe in the main window: the menu and the button of the toolbar, and the submenu Presentation of the View menu.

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
    /// Tests that the map view shows the look of the recipe that the user selects, that the application starts in the default view, and
    /// that the bits of a look whose dots NotPurplePen makes follow the event and the target device. The view model of the main window
    /// drives a controller on an event without a map, and the tests update the view model as the application does when it is idle.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class RecipeMenuTests
    {
        private static readonly string[] presetIds = { Recipe.PlatePrintingId, Recipe.ProcessTonesId, Recipe.ScreenedLaserPrintingId };
        private static readonly Recipe eveningMap = new Recipe {
            Name = "Evening map", Look = MapPresentation.ProcessTones, Content = PrintContent.Courses, Connection = DeviceConnection.File, Format = PrintFormat.Png,
        };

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
            await StartAsync();
        }

        /// <summary>Puts the user settings of the other tests back.</summary>
        [TearDown]
        public void CleanUp()
        {
            controller.Dispose();
            settings.Dispose();
        }

        /// <summary>
        /// The application starts in the default view. The map view shows the look of the recipe that the user selects in the menu, and the next
        /// start is in the default view again.
        /// </summary>
        [Test]
        public async Task MapViewShowsTheLookOfTheSelectedRecipe()
        {
            AssertSelected("Default View", MapPresentation.Display);
            Save(eveningMap);
            await RestartAsync();
            AssertSelected("Default View", MapPresentation.Display);

            (string Name, MapPresentation Look)[] recipes = {
                ("Export for Plate Printing...", MapPresentation.PlatePrinting), ("Export in Process Tones...", MapPresentation.ProcessTones),
                ("Export Screened...", MapPresentation.ScreenedLaserPrinting), ("Evening map", eveningMap.Look), ("Default View", MapPresentation.Display),
            };
            foreach ((string name, MapPresentation look) in recipes) {
                Select(name);
                AssertSelected(name, look);
            }

            Select("Evening map");
            await RestartAsync();
            AssertSelected("Default View", MapPresentation.Display);
        }

        /// <summary>
        /// The menu has the default view, the preset recipes and those of the user with their decisions, and then the commands of the selected
        /// one. The user deletes only recipes of the user, and restores only preset recipes.
        /// </summary>
        [Test]
        public async Task MenuHasTheRecipesAndTheirCommands()
        {
            Assert.That(DescribeMenu(), Is.EqualTo(new[] {
                "* Default View: Recipe_defaultViewDescription",
                "Recipe_presetRecipes",
                "Export for Plate Printing...: PrintAndExport_device_PrintingPress · Recipe_Paper · Recipe_NumbersOfMap · Recipe_SpotColors",
                "Export in Process Tones...: Recipe_Paper · Recipe_NumbersOfMap · Recipe_Cmyk",
                "Export Screened...: Recipe_Paper · Recipe_NumbersOfMap · Recipe_Cmyk · Recipe_notPurplePenRasterizes",
                "-", "(Recipe_editMenu)", "Recipe_newMenu",
            }));

            Save(eveningMap);
            await RestartAsync();
            Select("Evening map");
            Assert.That(DescribeMenu().Skip(5), Is.EqualTo(new[] {
                "Recipe_recipesOfTheUser", "* Evening map: PrintAndExport_content_Courses · PrintAndExport_device_Printer · PrintAndExport_format_Png · Recipe_Paper · Recipe_NumbersOfMap · Recipe_Cmyk",
                "-", "Recipe_editMenu", "Recipe_newMenu", "Recipe_renameMenu", "Recipe_deleteMenu",
            }));

            viewModel.RecipePanel.EditCommand.Execute(null);
            viewModel.RecipePanel.ContentStep.HasControlDescriptions = false;
            Select("Export for Plate Printing...");
            Assert.That(DescribeMenu().Skip(5), Is.EqualTo(new[] {
                "Recipe_recipesOfTheUser", "Evening map: PrintAndExport_content_Courses · PrintAndExport_device_Printer · PrintAndExport_format_Png · Recipe_Paper · Recipe_NumbersOfMap · Recipe_Cmyk [Recipe_isChanged]",
                "-", "Recipe_editMenu", "Recipe_newMenu", "(Recipe_restoreButton)",
            }));

            viewModel.NewRecipeCommand.Execute(null);
            Assert.That(DescribeMenu().Skip(7), Is.EqualTo(new[] {
                "* Recipe_withDots(Recipe_unnamed): Recipe_isAskedEachTime [Recipe_isNotSaved]", "-", "Recipe_editMenu", "Recipe_newMenu", "(Recipe_renameMenu)", "(Recipe_deleteMenu)",
            }));
        }

        /// <summary>
        /// The submenu Presentation of the View menu selects the default view or a preset recipe for its look. Its item is checked while the
        /// recipe has no changes.
        /// </summary>
        [Test]
        public void ViewMenuSelectsAPresetRecipeForItsLook()
        {
            AssertChecked(null);
            foreach ((string id, MapPresentation look) in presetIds.Zip(new[] { MapPresentation.PlatePrinting, MapPresentation.ProcessTones, MapPresentation.ScreenedLaserPrinting })) {
                viewModel.SelectPresetRecipeCommand.Execute(id);
                Assert.That(viewModel.MapDisplay!.Drawing.Presentation, Is.EqualTo(look));
                AssertChecked(id);
            }

            viewModel.RecipePanel.EditCommand.Execute(null);
            viewModel.RecipePanel.ContentStep.HasControlDescriptions = false;
            viewModel.RecipePanel.AsksConfirmation = true;
            AssertChecked("");
            viewModel.SelectPresetRecipeCommand.Execute(null);
            AssertSelected("Default View", MapPresentation.Display);
            AssertChecked(null);
        }

        /// <summary>The status bar tells the look of the map, with what the map lacks. The default view has nothing to run and no page.</summary>
        [Test]
        public void StatusBarTellsTheLook()
        {
            Assert.That(viewModel.LookDescription.Select(text => text.Key), Is.EqualTo(new[] { "Recipe_Display", "Recipe_NumbersOfMap", "Recipe_Rgb" }));
            Assert.That((viewModel.HasRecipe, viewModel.RunRecipeCommand.CanExecute(null), viewModel.ShowPageCommand.CanExecute(null)), Is.EqualTo((false, false, false)));

            Select("Export Screened...");
            Assert.That(viewModel.LookDescription.Select(text => text.Key), Is.EqualTo(new[] { "Recipe_Paper", "Recipe_NumbersOfMap", "Recipe_Cmyk", "Recipe_notPurplePenRasterizes" }));
            Assert.That((viewModel.HasRecipe, viewModel.RunRecipeCommand.CanExecute(null)), Is.EqualTo((true, true)));

            viewModel.SelectRecipeCommand.Execute(eveningMap with { Look = MapPresentation.ProcessTones with { MapColors = PresentationMapColors.IofColors, HasControlDescriptions = false } });
            Assert.That(viewModel.LookDescription.Select(text => text.Key),
                        Is.EqualTo(new[] { "Recipe_Paper", "Recipe_IofColors", "ShadeTable_pms", "Recipe_Cmyk", "Recipe_noMap", "Recipe_noControlDescriptions" }));
        }

        /// <summary>The names in the toolbar and in the menu follow the language of the user interface.</summary>
        [Test]
        public void NamesFollowTheLanguage()
        {
            Select("Export in Process Tones...");
            viewModel.RecipePanel.EditCommand.Execute(null);
            System.Globalization.CultureInfo english = System.Globalization.CultureInfo.CurrentUICulture;
            try {
                System.Globalization.CultureInfo.CurrentUICulture = new System.Globalization.CultureInfo("fi");
                viewModel.UpdateStateOnIdle();
                Assert.That((RunName, viewModel.RecipePanel.Name), Is.EqualTo(("Vie prosessisävyinä...", "Vie prosessisävyinä")));
                Assert.That(DescribeMenu().First(), Does.StartWith("Oletusnäkymä"));
            }
            finally {
                System.Globalization.CultureInfo.CurrentUICulture = english;
            }
            viewModel.UpdateStateOnIdle();
            Assert.That((RunName, viewModel.RecipePanel.Name), Is.EqualTo(("Export in Process Tones...", "Export in Process Tones")));
        }

        /// <summary>The intensity and the quality of the map do not apply to bits, and the control descriptions can be added only when the map shows them.</summary>
        [Test]
        public void LookTakesCommandsAway()
        {
            foreach (string id in presetIds) {
                viewModel.SelectPresetRecipeCommand.Execute(id);
                viewModel.UpdateStateOnIdle();
                Assert.That(viewModel.IsMapScreened, Is.EqualTo(id == Recipe.ScreenedLaserPrintingId), id);
                Assert.That(viewModel.AddDescriptionsCommand.CanExecute(null), Is.True, id);
            }

            viewModel.RecipePanel.EditCommand.Execute(null);
            viewModel.RecipePanel.ContentStep.HasControlDescriptions = false;
            viewModel.UpdateStateOnIdle();
            Assert.That(viewModel.AddDescriptionsCommand.CanExecute(null), Is.False);
            viewModel.RecipePanel.ContentStep.HasControlDescriptions = true;
            viewModel.UpdateStateOnIdle();
            Assert.That(viewModel.AddDescriptionsCommand.CanExecute(null), Is.True);
        }

        /// <summary>
        /// The screened view has the target device of the recipe, and the print area and the scale of the active course, and it follows the
        /// changes of the event.
        /// </summary>
        [Test]
        public async Task ScreenedViewFollowsTheEvent()
        {
            DeviceProfile device = await AddRecipeWithDeviceAsync();
            Select("Kirjuri");
            RectangleF page = controller.GetCurrentPrintAreaRectangle(PrintAreaKind.OnePart);
            Assert.That(page.Width, Is.EqualTo(827 * 0.254F * 10000 / 15000).Within(0.01));
            Assert.That(ShownBits, Is.EqualTo(new ScreenedView(device, page, 10000F / 15000F)));

            controller.ChangeAllControlsProperties(5000, DescriptionKind.Symbols);
            viewModel.UpdateStateOnIdle();
            RectangleF changedPage = controller.GetCurrentPrintAreaRectangle(PrintAreaKind.OnePart);
            Assert.That(changedPage.Width, Is.EqualTo(page.Width / 2).Within(0.01));
            Assert.That(ShownBits, Is.EqualTo(new ScreenedView(device, changedPage, 5000F / 15000F)));

            Select("Export for Plate Printing...");
            Assert.That(ShownBits, Is.Null);
        }

        /// <summary>
        /// A screened map follows the changes that the user makes to the target device of the recipe in the settings window. A map that is not
        /// screened stays as it is.
        /// </summary>
        [Test]
        public async Task ScreenedMapFollowsTheDeviceInTheSettingsWindow()
        {
            DeviceProfile device = await AddRecipeWithDeviceAsync();
            await SetResolutionAsync(new DeviceResolution(1200, 1200));
            AssertSelected("Default View", MapPresentation.Display);

            Select("Kirjuri");
            Assert.That(ShownBits!.TargetDevice, Is.EqualTo(new DeviceProfile(device.Name, 1200, 1200, device.Colorants)));
            await SetResolutionAsync(new DeviceResolution(600, 1200));
            Assert.That(ShownBits!.TargetDevice, Is.EqualTo(new DeviceProfile(device.Name, 600, 1200, device.Colorants)));
            AssertSelected("Kirjuri", MapPresentation.ScreenedLaserPrinting);

            // Gives the device of the user a resolution in the settings window.
            async Task SetResolutionAsync(DeviceResolution resolution)
            {
                dialogs.Answer = dialog => {
                    ((SettingsDialogViewModel)dialog).Sections.OfType<TargetDeviceSettingsViewModel>().Single().SelectedDevice!.Resolution = resolution;
                    return true;
                };
                await viewModel.ShowSettingsDialogCommand.ExecuteAsync(null);
            }
        }

        // Add a device of the user and a recipe that is named after it and has it as the target device, and start the application again.
        private async Task<DeviceProfile> AddRecipeWithDeviceAsync()
        {
            DeviceProfile device = new DeviceProfile("Kirjuri", 600, 600, Colorant.ProcessColorants);
            Save(new Recipe {
                Name = device.Name, Look = MapPresentation.ScreenedLaserPrinting, Connection = DeviceConnection.File, Format = PrintFormat.SeparatedTiff,
                RouteSettings = new RouteSettings { TargetDevice = DeviceProfiles.Write(device) },
            });
            await RestartAsync();
            return device;
        }

        // The bits that the map view shows, or null.
        private ScreenedView? ShownBits => viewModel.MapDisplay!.Drawing.ScreenedView;

        // The text of the button that runs the recipe, or of the menu in the default view.
        private string RunName => ToText(viewModel.RunName);

        // A text whose names are literal, with the dots that tell that the application asks something.
        private static string ToText(TextReference text)
        {
            return (text.Key == "Recipe_withDots" && ((TextReference)text.Arguments[0]).Key == null) ? text.Arguments[0] + "..." : text.ToString();
        }

        // The entries of the menu: "*" before the selected one, the mark of one with changes in brackets, and a command that the user cannot run in
        // parentheses.
        private string[] DescribeMenu()
        {
            viewModel.UpdateStateOnIdle();
            return viewModel.RecipeMenu.Select(entry => {
                string text = entry.IsLine ? "-" : (entry.IsSelected ? "* " : "") + ToText(entry.Name) + (entry.IsSelectable ? ": " + string.Join(" · ", entry.Description) : "") + ((entry.Mark != null) ? " [" + entry.Mark + "]" : "");
                return (entry.HasCommand && !entry.Command!.CanExecute(entry.Parameter)) ? "(" + text + ")" : text;
            }).ToArray();
        }

        // Start the application on a new event without a map.
        private async Task StartAsync()
        {
            viewModel = new MainWindowViewModel();
            controller = new Controller(viewModel);
            Assert.That(await controller.InitialNewEvent(new Controller.CreateEventInfo {
                title = "Recipes",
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

        // Start the application again, which reads the user settings from their file.
        private async Task RestartAsync()
        {
            UserSettings.Current.Save();
            controller.Dispose();
            settings.Read();
            await StartAsync();
        }

        // Save a recipe into the user settings, which the application reads when it starts.
        private static void Save(Recipe recipe)
        {
            Recipes recipes = Recipes.ReadFrom(UserSettings.Current);
            recipes.Save(recipe);
            recipes.WriteTo(UserSettings.Current);
        }

        // Select an entry of the menu.
        // name: its name.
        private void Select(string name)
        {
            viewModel.UpdateStateOnIdle();
            RecipeMenuEntry entry = viewModel.RecipeMenu.Single(candidate => ToText(candidate.Name) == name);
            entry.Command!.Execute(entry.Parameter);
            viewModel.UpdateStateOnIdle();
        }

        // Check that a recipe or the default view is the only entry that is selected, that the button has its name, and that the map view shows its look.
        // name: the name with its dots.
        // look: the look.
        private void AssertSelected(string name, MapPresentation look)
        {
            viewModel.UpdateStateOnIdle();
            Assert.That(viewModel.RecipeMenu.Where(entry => entry.IsSelected).Select(entry => ToText(entry.Name)), Is.EqualTo(new[] { name }));
            Assert.That(RunName, Is.EqualTo(name));
            Assert.That(viewModel.MapDisplay!.Drawing.Presentation, Is.EqualTo(look));
        }

        // Check which item of the submenu Presentation is checked after an update. A click changes the check mark of its item itself, which the
        // update sets right.
        // id: the identifier of the preset recipe, null for the default view, or an empty text for none.
        private void AssertChecked(string? id)
        {
            viewModel.DefaultViewChecked = viewModel.PlatePrintingChecked = viewModel.ProcessTonesChecked = viewModel.ScreenedLaserPrintingChecked = true;
            viewModel.UpdateStateOnIdle();
            Assert.That((viewModel.DefaultViewChecked, viewModel.PlatePrintingChecked, viewModel.ProcessTonesChecked, viewModel.ScreenedLaserPrintingChecked),
                        Is.EqualTo((id == null, id == presetIds[0], id == presetIds[1], id == presetIds[2])));
        }
    }
}
