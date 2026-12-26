// RecipeTests.cs
//
// Tests of the recipes in the user settings, and of the requests that they make.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Tests that the recipes survive the file of the user settings, each by itself, and that they make the requests of the commands of the
    /// File menu.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class RecipeTests
    {
        private static readonly string[] keysOfPresets = { "application:plate-printing", "application:process-tones", "application:screened-laser-printing" };
        private static readonly DepthReductionMethods methods = new DepthReductionMethods(new Dictionary<InkUse, DepthReductionMethod> {
            { InkUse.Points, ModelBasedErrorDiffusion.Instance }, { InkUse.Lines, ThresholdMethod.AmScreen("Fine", 150, 45, SpotFunction.Euclidean) },
            { InkUse.Areas, new ThresholdMethod("Noise", 3, 2, new byte[] { 1, 100, 50, 200, 255, 150 }) },
        }, Colorant.ProcessColorants.ToDictionary(colorant => colorant, colorant => (DepthReductionMethod)ModelBasedErrorDiffusion.Instance), new Dictionary<IofColorUse, DepthReductionMethod> {
            { new IofColorUse(IofColor.Purple, InkUse.Lines), ModelBasedErrorDiffusion.Instance },
            { new IofColorUse(IofColor.FromName("Brown 100%"), InkUse.Lines), ThresholdMethod.AmScreen("Finer", 200, 45, SpotFunction.Euclidean) },
            { new IofColorUse(IofColor.FromName("Yellow 50% + Green 20%"), InkUse.Areas), ThresholdMethod.AmScreen("Coarse", 75, 45, SpotFunction.Euclidean) },
        });

        private OpenEvent openEvent = null!;
        private PrintAndExportRunner runner = null!;

        /// <summary>Opens the event.</summary>
        [OneTimeSetUp]
        public async Task OpenTheEvent()
        {
            openEvent = await OpenEvent.OpenAsync(new StandInPrinting(printUsingPdf: true));
            runner = openEvent.CreateRunner();
        }

        /// <summary>Closes the event.</summary>
        [OneTimeTearDown]
        public void CloseTheEvent()
        {
            openEvent.Dispose();
        }

        /// <summary>Forgets the recipes of the other tests.</summary>
        [SetUp]
        public void Initialize()
        {
            openEvent.DeleteWrittenFiles();
            openEvent.RestartUserSettings();
        }

        /// <summary>A recipe on each route is the same after a restart, and makes the same request.</summary>
        [Test]
        public void RecipeOfEachRouteSurvivesARestart()
        {
            CourseSelection courses = CourseSelection.Of(openEvent.Controller.GetEventDB(), new[] { openEvent.FindCourse("Course 1") });
            PrintRoute[] routes = Enum.GetValues<PrintContent>().SelectMany(runner.FindRoutes).ToArray();
            Recipe[] saved = routes.Select(CreateRecipe).ToArray();
            Recipes read = SaveAndRestart(saved);

            Assert.That(read.All.Select(recipe => recipe.Key), Is.EqualTo(keysOfPresets.Concat(saved.Select(recipe => recipe.Key))));
            foreach ((PrintRoute route, Recipe before) in routes.Zip(saved)) {
                Recipe after = read.Find(before.Key);
                Assert.That(after, Is.EqualTo(before), before.Name);
                PrintAndExportRequest request = after.CreateRequest(courses);
                Assert.That((request.Content, request.Destination, request.Route), Is.EqualTo((route.Template.Content, route.Destination.Id, route.Id)));
                Assert.That(request.Presentation, Is.EqualTo(route.Template.DrawsPresentation ? before.Look : null), before.Name);
                Assert.That(SettingsDescription.Of(openEvent, request), Is.EqualTo(SettingsDescription.Of(openEvent, before.CreateRequest(courses))), before.Name);
                Assert.That(SettingsDescription.Of(request.RouteSettings), Is.EqualTo(SettingsDescription.Of(before.RouteSettings)), before.Name);
            }
        }

        /// <summary>The file of the settings names the choices by identifiers, and has nothing of an event.</summary>
        [Test]
        public void SettingsFileHasIdentifiers()
        {
            Recipe recipe = new Recipe {
                Name = "Web", Look = MapPresentation.ScreenedLaserPrinting, Destination = "file:image", Route = "image-file",
                RouteSettings = new RouteSettings { ImageFormat = BitmapCreationSettings.BitmapKind.Jpeg, Folder = OutputFolder.MapFile, FileName = "Iltarastit" },
                AskedSteps = new[] { RecipeStep.JobAndFiles, RecipeStep.MapColors, RecipeStep.MapColors },
            };
            SaveAndRestart(recipe with { Destination = "file:separated-tiff", Route = "separated-tiff-file" });

            JsonNode node = UserSettings.Current.Recipes[0]!;
            Assert.That(node["Name"]!.GetValue<string>(), Is.EqualTo("Web"));
            Assert.That(node["Id"], Is.Null);
            Assert.That(node["Content"]!.GetValue<string>(), Is.EqualTo("courses"));
            Assert.That(node["Look"]!["Rasterizer"]!.GetValue<string>(), Is.EqualTo("not-purple-pen"));
            Assert.That(node["Look"]!["MapColors"]!.GetValue<string>(), Is.EqualTo("numbers-of-map"));
            Assert.That(node["Look"]!["ShadeTableId"]!.GetValue<string>(), Is.EqualTo("pms"));
            Assert.That(node["Look"]!["Colorants"]!.GetValue<string>(), Is.EqualTo("cmyk"));
            Assert.That(node["Destination"]!.GetValue<string>(), Is.EqualTo("file:separated-tiff"));
            Assert.That(node["RouteSettings"]!["Folder"]!.GetValue<string>(), Is.EqualTo("map-file"));
            Assert.That(node["RouteSettings"]!["FileName"], Is.Null, "the name of the file belongs to an event");
            Assert.That(node["AskedSteps"]!.AsArray().Select(step => step!.GetValue<string>()), Is.EqualTo(new[] { "map-colors", "job-and-files" }));
        }

        /// <summary>A preset recipe that the user changes survives a restart, and can be made again as the application has it.</summary>
        [Test]
        public void PresetRecipeCanBeChangedAndRestored()
        {
            Recipe original = OpenEvent.Recipes.Find("application:plate-printing");
            Recipe changed = original.WithValue(RecipeStep.Colorants, PresentationColorants.Cmyk).Ask(RecipeStep.Page, false) with { AsksConfirmation = true };
            Recipes recipes = SaveAndRestart(changed);
            Assert.That(recipes.All.Select(recipe => recipe.Key), Is.EqualTo(keysOfPresets));
            Assert.That(recipes.All[0], Is.EqualTo(changed).And.Not.EqualTo(original));

            recipes.Delete(changed);
            Assert.That(recipes.All[0], Is.EqualTo(original));
        }

        /// <summary>A recipe that cannot be read stays in the file as it is when another recipe is saved, and the others can be used.</summary>
        /// <param name="unreadable">The members of the recipe in the file that differ from those of a recipe that can be read, or something else than an object.</param>
        [TestCase("\"text\"")]
        [TestCase("null")]
        [TestCase("{ \"Name\": null }")]
        [TestCase("{ \"Name\": \" \" }")]
        [TestCase("{ \"Id\": \"plate-printing\" }")]
        [TestCase("{ \"Content\": \"stickers\" }")]
        [TestCase("{ \"Destination\": null }")]
        [TestCase("{ \"Route\": null }")]
        [TestCase("{ \"RouteSettings\": null }")]
        [TestCase("{ \"RouteSettings\": { \"MapFileFormat\": \"ocad\" } }")]
        [TestCase("{ \"ContentSettings\": null }")]
        [TestCase("{ \"AskedSteps\": null }")]
        [TestCase("{ \"AskedSteps\": [ \"folding\" ] }")]
        [TestCase("{ \"DepthReductionMethods\": null }")]
        [TestCase("{ \"DepthReductionMethods\": { \"Uses\": { \"lines\": { \"Name\": \"Without a frequency\" } } } }")]
        [TestCase("{ \"Look\": null }")]
        [TestCase("{ \"Look\": { \"DepthReductionMethods\": null } }")]
        [TestCase("{ \"Look\": { \"Medium\": \"e-ink\" } }")]
        [TestCase("{ \"Look\": { \"Colorants\": \"spot-colors\", \"Rasterizer\": \"not-purple-pen\" } }")]
        [TestCase("{ \"Look\": { \"MapColors\": \"iof-colors\", \"Colorants\": \"spot-colors\" } }")]
        [TestCase("{ \"Look\": { \"Medium\": \"display\", \"Colorants\": \"cmyk\" } }")]
        [TestCase("{ \"Look\": { \"MapColors\": \"iof-colors\", \"ShadeTableId\": \"iof-2030\" } }")]
        public void UnreadableRecipeStaysInTheSettings(string unreadable)
        {
            Recipe readable = CreateRecipe(runner.FindRoutes(PrintContent.Courses).Single(route => route.Id == "pdf-file"));
            SaveAndRestart(readable);
            JsonArray settings = UserSettings.Current.Recipes.AsArray();
            JsonNode? node = JsonNode.Parse(unreadable);
            if (node is JsonObject differences) {
                node = settings[0]!.DeepClone();
                foreach ((string member, JsonNode? value) in differences.ToArray())
                    node[member] = value?.DeepClone();
            }
            settings.Insert(0, node);

            Recipes recipes = SaveAndRestart(readable with { Name = "Later" });
            Assert.That(recipes.All.Select(recipe => recipe.Key), Is.EqualTo(keysOfPresets.Append(readable.Key).Append("user:Later")));
            Assert.That(JsonNode.DeepEquals(UserSettings.Current.Recipes[0], node), Is.True);
        }

        /// <summary>A setting that another version wrote and this one does not know stays in the file while the user does not save that recipe.</summary>
        [Test]
        public void UnknownSettingStaysInTheSettings()
        {
            Recipe recipe = CreateRecipe(runner.FindRoutes(PrintContent.Courses)[0]);
            SaveAndRestart(recipe);
            UserSettings.Current.Recipes[0]!["RouteSettings"]!["Folding"] = "half";
            SaveAndRestart(recipe with { Name = "Later" });
            Assert.That(UserSettings.Current.Recipes[0]!["RouteSettings"]!["Folding"]!.GetValue<string>(), Is.EqualTo("half"));
        }

        /// <summary>
        /// A recipe that an earlier version saved has the target device that it had then. That version wrote its default device, the printer of the
        /// print queue, as an empty text, and a still earlier one wrote no device. A recipe that asks the destination at the run, or that makes no
        /// dots, gets no device.
        /// </summary>
        [Test]
        public void RecipeOfAnEarlierVersionHasItsTargetDevice()
        {
            Recipe toTiff = new Recipe { Name = "Named", Look = MapPresentation.ScreenedLaserPrinting, Destination = "file:separated-tiff", Route = "separated-tiff-file", RouteSettings = new RouteSettings { TargetDevice = "Kirjuri.json" } };
            Recipe[] withoutDevice = {
                toTiff with { Name = "Decided", RouteSettings = new RouteSettings() }, toTiff with { Name = "Asks", RouteSettings = new RouteSettings(), AskedSteps = new[] { RecipeStep.Destination } },
                new Recipe { Name = "PDF", Look = MapPresentation.ProcessTones, Destination = "file:pdf", Route = "pdf-file" },
            };
            PrintAndExportMemory memory = new PrintAndExportMemory();
            memory.Remember(toTiff.CreateRequest(null));
            memory.WriteTo(UserSettings.Current);
            SaveAndRestart(withoutDevice.Prepend(toTiff).ToArray());
            Assert.That(ReadDevices(), Is.EqualTo(new[] { "Kirjuri.json", "brother-mfc-l9550cdw", null, null, "Kirjuri.json" }));

            string settings = File.ReadAllText(UserSettings.SettingsPath);
            Assert.That(settings, Does.Contain("Kirjuri.json"));
            File.WriteAllText(UserSettings.SettingsPath, settings.Replace("Kirjuri.json", ""));
            openEvent.RestartUserSettings();
            Assert.That(ReadDevices(), Is.EqualTo(new[] { "brother-mfc-l9550cdw", "brother-mfc-l9550cdw", null, null, "brother-mfc-l9550cdw" }));
            Assert.That(DeviceProfiles.Find("brother-mfc-l9550cdw"), Is.EqualTo(DeviceProfile.BrotherMfcL9550Cdw));

            // The devices of the recipes, and that of the last use of the route.
            static IEnumerable<string?> ReadDevices() => OpenEvent.Recipes.All.Where(recipe => recipe.Id == null).Select(recipe => recipe.RouteSettings)
                .Append(PrintAndExportMemory.ReadFrom(UserSettings.Current).Uses.Single().Settings).Select(settings => (string?)settings.TargetDevice);
        }

        /// <summary>
        /// The file of the settings of an earlier version has presets, presentations and the preset of the last run, which the application does not
        /// read. The recipes and the last choices beside them are there.
        /// </summary>
        [Test]
        public void SettingsOfAnEarlierVersionAreIgnored()
        {
            Recipe recipe = CreateRecipe(runner.FindRoutes(PrintContent.Courses).Single(route => route.Id == "gpx-file"));
            PrintAndExportMemory memory = new PrintAndExportMemory();
            memory.Remember(recipe.CreateRequest(null));
            memory.WriteTo(UserSettings.Current);
            SaveAndRestart(recipe);

            JsonNode settings = JsonNode.Parse(File.ReadAllText(UserSettings.SettingsPath))!;
            settings["PresentationPresets"] = new JsonArray(JsonNode.Parse("{ \"Id\": \"publish\", \"Outputs\": [] }"));
            settings["MapPresentations"] = new JsonArray(JsonNode.Parse("{ \"Name\": \"Evening map\", \"Colorants\": \"cmyk\" }"));
            settings["PrintAndExportMemory"]!["LastPreset"] = "application:publish";
            File.WriteAllText(UserSettings.SettingsPath, settings.ToJsonString());
            openEvent.RestartUserSettings();

            Assert.That(OpenEvent.Recipes.All.Select(read => read.Key), Is.EqualTo(keysOfPresets.Append(recipe.Key)));
            Assert.That(PrintAndExportMemory.ReadFrom(UserSettings.Current).Uses.Select(use => use.Route), Is.EqualTo(new[] { "gpx-file" }));
        }

        /// <summary>A recipe does not change when the settings that it was made of, or those that it gives, change.</summary>
        [Test]
        public void RecipeDoesNotChange()
        {
            RouteSettings settings = new RouteSettings { Copies = 2 };
            ContentSettings contentSettings = new ContentSettings { DescriptionCount = 2 };
            Recipe recipe = new Recipe { Name = "Evening", Destination = "printer", Route = "system-raster", RouteSettings = settings, ContentSettings = contentSettings };
            settings.Copies = recipe.RouteSettings.Copies = 3;
            contentSettings.DescriptionCount = recipe.ContentSettings.DescriptionCount = 3;
            recipe.CreateRequest(null).RouteSettings.Copies = 3;

            Assert.That((recipe.RouteSettings.Copies, recipe.ContentSettings.DescriptionCount), Is.EqualTo((2, 2)));
        }

        /// <summary>The look has the depth reduction methods of the recipe while NotPurplePen makes the dots, and the recipe keeps them meanwhile.</summary>
        [Test]
        public void MethodsStayWhileTheDeviceMakesTheDots()
        {
            Recipe recipe = new Recipe {
                Name = "Evening", Look = MapPresentation.ScreenedLaserPrinting with { DepthReductionMethods = methods }, Destination = "file:separated-tiff", Route = "separated-tiff-file",
                RouteSettings = new RouteSettings { TargetDevice = DeviceProfiles.DefaultId },
            };
            Assert.That(recipe.Look, Is.EqualTo(MapPresentation.ScreenedLaserPrinting with { DepthReductionMethods = methods }));

            Recipe byDevice = SaveAndRestart(recipe.WithValue(RecipeStep.Rasterizing, PresentationRasterizer.Device)).Find(recipe.Key);
            Assert.That(byDevice.Look, Is.EqualTo(MapPresentation.ProcessTones));
            Assert.That(byDevice.Look.IsPossible, Is.True);
            Assert.That(byDevice.WithValue(RecipeStep.Rasterizing, PresentationRasterizer.NotPurplePen), Is.EqualTo(recipe));
        }

        /// <summary>A preset recipe makes the request that a command of the menu makes when the map view shows its look and the user changes nothing.</summary>
        /// <param name="id">The identifier of the preset recipe.</param>
        [TestCase("plate-printing")]
        [TestCase("process-tones")]
        [TestCase("screened-laser-printing")]
        public void PresetRecipeMakesTheRequestOfTheCommand(string id)
        {
            Recipe recipe = OpenEvent.Recipes.FindPreset(id);
            openEvent.ViewModel.SelectRecipeCommand.Execute(recipe);
            PrintAndExportRequest ofCommand = openEvent.OpenPanel((id == Recipe.ScreenedLaserPrintingId) ? PrintAndExportStart.CourseImages : PrintAndExportStart.CoursePdf).CreateRequest();
            ofCommand.ShowsProgress = false;    // The user interface tells it.
            PrintAndExportRequest ofRecipe = recipe.CreateRequest(CourseSelection.AllOf(openEvent.Controller.GetEventDB(), recipe.HasAllControls));

            Assert.That((ofRecipe.Content, ofRecipe.Destination, ofRecipe.Route), Is.EqualTo((ofCommand.Content, ofCommand.Destination, ofCommand.Route)));
            Assert.That(ofRecipe.Presentation, Is.EqualTo(ofCommand.Presentation));
            Assert.That(SettingsDescription.Of(openEvent, ofRecipe), Is.EqualTo(SettingsDescription.Of(openEvent, ofCommand)));
        }

        // ===== Helpers =====

        // Creates a recipe of the user on a route, with other values than the defaults.
        // route: the route.
        private Recipe CreateRecipe(PrintRoute route)
        {
            RouteSettings settings = runner.CompleteSettings(route, new RouteSettings {
                TurnsWidePage = true, CropsLargePrintArea = false, Copies = 3, Folder = OutputFolder.MapFile, Subfolder = Path.Combine("..", "Print"), HasEventSubfolder = true, FileNamePrefix = "p",
                ImageFormat = BitmapCreationSettings.BitmapKind.Jpeg, ImageResolution = 150, SvgBitmaps = SvgBitmapHandling.LeftOut, MapContent = false, XmlVersion = 2, WaypointPrefix = "W",
                MapFileFormat = new MapFileFormat(MapFileFormatKind.OCAD, 9), Paper = PanelChoices.Paper,
            });
            return new Recipe {
                Name = route.Template.Content + " " + route.Id,
                Look = (route.Template.Handoff == PrintHandoff.ReducedRaster) ? MapPresentation.ScreenedLaserPrinting with { DepthReductionMethods = methods, HasBaseMap = false }
                                                                              : MapPresentation.ProcessTones with { MapColors = PresentationMapColors.IofColors, ShadeTableId = "iof-2024", HasControlDescriptions = false },
                Content = route.Template.Content,
                ContentSettings = new ContentSettings { HasMapExchangesOnOneMap = true, DescriptionLayout = CorePrintingCountKind.DescriptionCount, DescriptionCount = 7, DescriptionKind = DescriptionKind.SymbolsAndText, PunchCardCopies = 2 },
                HasAllControls = true, Destination = route.Destination.Id, Route = route.Id, RouteSettings = settings,
                AskedSteps = new[] { RecipeStep.Content, RecipeStep.JobAndFiles }, AsksConfirmation = true,
            };
        }

        // Saves recipes into the file of the user settings, and reads the recipes as the application does after a restart.
        private Recipes SaveAndRestart(params Recipe[] changedRecipes)
        {
            Recipes recipes = OpenEvent.Recipes;
            foreach (Recipe recipe in changedRecipes)
                recipes.Save(recipe);
            recipes.WriteTo(UserSettings.Current);
            UserSettings.Current.Save();
            openEvent.RestartUserSettings();
            return OpenEvent.Recipes;
        }
    }
}
