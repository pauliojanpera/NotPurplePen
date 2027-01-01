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

        /// <summary>A recipe on each route with each of its contents is the same after a restart, and makes the same request.</summary>
        [Test]
        public void RecipeOfEachRouteSurvivesARestart()
        {
            CourseSelection courses = CourseSelection.Of(openEvent.Controller.GetEventDB(), new[] { openEvent.FindCourse("Course 1") });
            (PrintRoute Route, PrintContent Content)[] routes = runner.FindRoutes(Enum.GetValues<PrintContent>()).SelectMany(route => route.Contents.Select(content => (route, content))).ToArray();
            Recipe[] saved = routes.Select(route => CreateRecipe(route.Route) with { Name = route.Content + " " + route.Route.Format, Content = route.Content }).ToArray();
            Recipes read = SaveAndRestart(saved);

            Assert.That(read.All.Select(recipe => recipe.Key), Is.EqualTo(keysOfPresets.Concat(saved.Select(recipe => recipe.Key))));
            foreach (((PrintRoute route, PrintContent content), Recipe before) in routes.Zip(saved)) {
                Recipe after = read.Find(before.Key);
                Assert.That(after, Is.EqualTo(before), before.Name);
                PrintAndExportRequest request = after.CreateRequest(courses);
                Assert.That((request.Content, request.Connection, request.Format), Is.EqualTo((content, route.Connection, route.Format)));
                Assert.That(request.Presentation, Is.EqualTo(route.DrawsPresentation ? before.Look : null), before.Name);
                Assert.That((after.Look.HasCourses, after.Look.HasMap), Is.EqualTo((content != PrintContent.Map, content != PrintContent.Courses)), before.Name);
                Assert.That(SettingsDescription.Of(openEvent, request), Is.EqualTo(SettingsDescription.Of(openEvent, before.CreateRequest(courses))), before.Name);
                Assert.That(SettingsDescription.Of(request.RouteSettings), Is.EqualTo(SettingsDescription.Of(before.RouteSettings)), before.Name);
            }
        }

        /// <summary>The file of the settings names the choices by identifiers, and has nothing of an event.</summary>
        [Test]
        public void SettingsFileHasIdentifiers()
        {
            Recipe recipe = new Recipe {
                Name = "Web", Look = MapPresentation.ScreenedLaserPrinting, Connection = DeviceConnection.File, Format = PrintFormat.SeparatedTiff,
                RouteSettings = new RouteSettings { OutputFolder = new OutputFolder(BaseFolder.MapFile, "../Print"), FileName = "Iltarastit" },
                AskedQuestions = new[] { RecipeQuestion.FileNames, RecipeQuestion.MapColors, RecipeQuestion.MapColors },
            };
            SaveAndRestart(recipe);

            JsonNode node = UserSettings.Current.Recipes[0]!;
            Assert.That(node["Name"]!.GetValue<string>(), Is.EqualTo("Web"));
            Assert.That(node["Id"], Is.Null);
            Assert.That(node["Content"]!.GetValue<string>(), Is.EqualTo("courses-and-map"));
            Assert.That((node["Look"]!["HasCourses"], node["Look"]!["HasMap"]), Is.EqualTo(((JsonNode?)null, (JsonNode?)null)), "the content tells them");
            Assert.That(node["Look"]!["Rasterizer"]!.GetValue<string>(), Is.EqualTo("not-purple-pen"));
            Assert.That(node["Look"]!["MapColors"]!.GetValue<string>(), Is.EqualTo("numbers-of-map"));
            Assert.That(node["Look"]!["ShadeTableId"]!.GetValue<string>(), Is.EqualTo("pms"));
            Assert.That(node["Look"]!["Colorants"]!.GetValue<string>(), Is.EqualTo("cmyk"));
            Assert.That(node["PresentationDevice"]!.GetValue<string>(), Is.EqualTo("printer"));
            Assert.That(node["Connection"]!.GetValue<string>(), Is.EqualTo("file"));
            Assert.That(node["Format"]!.GetValue<string>(), Is.EqualTo("separated-tiff"));
            Assert.That(node["RouteSettings"]!["OutputFolder"]!.ToJsonString(), Is.EqualTo("""{"BaseFolder":"map-file","Path":"../Print"}"""));
            Assert.That(node["RouteSettings"]!["FileName"], Is.Null, "the name of the file belongs to an event");
            Assert.That(node["AskedQuestions"]!.AsArray().Select(question => question!.GetValue<string>()), Is.EqualTo(new[] { "file-names", "map-colors" }));
        }

        /// <summary>A preset recipe that the user changes survives a restart, and can be made again as the application has it.</summary>
        [Test]
        public void PresetRecipeCanBeChangedAndRestored()
        {
            Recipe original = OpenEvent.Recipes.Find("application:plate-printing");
            Recipe changed = original.WithValue(RecipeQuestion.Colorants, PresentationColorants.Cmyk).Ask(RecipeQuestion.WidePage, false) with { AsksConfirmation = true };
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
        [TestCase("{ \"PresentationDevice\": null }")]
        [TestCase("{ \"PresentationDevice\": \"watch\" }")]
        [TestCase("{ \"Connection\": null }")]
        [TestCase("{ \"Connection\": \"queue\" }")]
        [TestCase("{ \"Format\": null }")]
        [TestCase("{ \"Format\": \"parchment\" }")]
        [TestCase("{ \"RouteSettings\": null }")]
        [TestCase("{ \"RouteSettings\": { \"MapFileFormat\": \"ocad\" } }")]
        [TestCase("{ \"ContentSettings\": null }")]
        [TestCase("{ \"AskedQuestions\": null }")]
        [TestCase("{ \"AskedQuestions\": [ \"folding\" ] }")]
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
            Recipe readable = CreateRecipe(runner.FindRoutes(PrintContent.CoursesAndMap).Single(route => route.Format == PrintFormat.Pdf));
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
            Recipe recipe = CreateRecipe(runner.FindRoutes(PrintContent.CoursesAndMap)[0]);
            SaveAndRestart(recipe);
            UserSettings.Current.Recipes[0]!["RouteSettings"]!["Folding"] = "half";
            SaveAndRestart(recipe with { Name = "Later" });
            Assert.That(UserSettings.Current.Recipes[0]!["RouteSettings"]!["Folding"]!.GetValue<string>(), Is.EqualTo("half"));
        }

        /// <summary>
        /// The file of the settings of an earlier version has presets, presentations and the preset of the last run, recipes that tell the steps that they
        /// ask, and not the questions, and recipes that tell a destination, and not the device and the connection. The application does not read them. The
        /// recipes and the last choices beside them are there.
        /// </summary>
        [Test]
        public void SettingsOfAnEarlierVersionAreIgnored()
        {
            Recipe recipe = CreateRecipe(runner.FindRoutes(PrintContent.Courses).Single(route => route.Format == PrintFormat.Gpx));
            PrintAndExportMemory memory = new PrintAndExportMemory();
            memory.Remember(recipe.CreateRequest(null));
            memory.WriteTo(UserSettings.Current);
            SaveAndRestart(recipe);

            JsonNode settings = JsonNode.Parse(File.ReadAllText(UserSettings.SettingsPath))!;
            settings["PresentationPresets"] = new JsonArray(JsonNode.Parse("{ \"Id\": \"publish\", \"Outputs\": [] }"));
            settings["MapPresentations"] = new JsonArray(JsonNode.Parse("{ \"Name\": \"Evening map\", \"Colorants\": \"cmyk\" }"));
            settings["PrintAndExportMemory"]!["LastPreset"] = "application:publish";
            JsonNode asksSteps = settings["Recipes"]![0]!.DeepClone();
            (asksSteps["Name"], asksSteps["AskedSteps"]) = ("Asks its steps", new JsonArray("content"));
            asksSteps.AsObject().Remove("AskedQuestions");
            settings["Recipes"]!.AsArray().Add(asksSteps);
            foreach (string member in new[] { "PresentationDevice", "Connection" }) {
                JsonNode hasDestination = settings["Recipes"]![0]!.DeepClone();
                (hasDestination["Name"], hasDestination["Destination"]) = ("Has no " + member, "file");
                hasDestination.AsObject().Remove(member);
                settings["Recipes"]!.AsArray().Add(hasDestination);
            }
            File.WriteAllText(UserSettings.SettingsPath, settings.ToJsonString());
            openEvent.RestartUserSettings();

            Assert.That(OpenEvent.Recipes.All.Select(read => read.Key), Is.EqualTo(keysOfPresets.Append(recipe.Key)));
            Assert.That(PrintAndExportMemory.ReadFrom(UserSettings.Current).Uses.Select(use => use.Format), Is.EqualTo(new[] { PrintFormat.Gpx }));
        }

        /// <summary>A recipe does not change when the settings that it was made of, or those that it gives, change.</summary>
        [Test]
        public void RecipeDoesNotChange()
        {
            RouteSettings settings = new RouteSettings { Copies = 2 };
            ContentSettings contentSettings = new ContentSettings { DescriptionCount = 2 };
            Recipe recipe = new Recipe { Name = "Evening", Connection = DeviceConnection.Direct, Format = PrintFormat.Raster, RouteSettings = settings, ContentSettings = contentSettings };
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
                Name = "Evening", Look = MapPresentation.ScreenedLaserPrinting with { DepthReductionMethods = methods }, Connection = DeviceConnection.File, Format = PrintFormat.SeparatedTiff,
                RouteSettings = new RouteSettings { TargetDevice = DeviceProfiles.DefaultId },
            };
            Assert.That(recipe.Look, Is.EqualTo(MapPresentation.ScreenedLaserPrinting with { DepthReductionMethods = methods }));

            Recipe byDevice = SaveAndRestart(recipe.WithValue(RecipeQuestion.Rasterizing, PresentationRasterizer.Device)).Find(recipe.Key);
            Assert.That(byDevice.Look, Is.EqualTo(MapPresentation.ProcessTones));
            Assert.That(byDevice.Look.IsPossible, Is.True);
            Assert.That(byDevice.WithValue(RecipeQuestion.Rasterizing, PresentationRasterizer.NotPurplePen), Is.EqualTo(recipe));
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

            Assert.That((ofRecipe.Content, ofRecipe.Connection, ofRecipe.Format), Is.EqualTo((ofCommand.Content, ofCommand.Connection, ofCommand.Format)));
            Assert.That(ofRecipe.Presentation, Is.EqualTo(ofCommand.Presentation));
            Assert.That(SettingsDescription.Of(openEvent, ofRecipe), Is.EqualTo(SettingsDescription.Of(openEvent, ofCommand)));
        }

        // ===== Helpers =====

        // Creates a recipe of the user on a route, with other values than the defaults.
        // route: the route.
        private Recipe CreateRecipe(PrintRoute route)
        {
            RouteSettings settings = runner.CompleteSettings(route, new RouteSettings {
                TurnsWidePage = true, CropsLargePrintArea = false, Copies = 3, OutputFolder = new OutputFolder(BaseFolder.MapFile, "../Print"), FileNamePrefix = "p",
                ImageResolution = 150, ImageQuality = 60, SvgBitmaps = SvgBitmapHandling.LeftOut, MapContent = false, XmlVersion = 2, WaypointPrefix = "W",
                MapFileFormat = new MapFileFormat(MapFileFormatKind.OCAD, 9), Paper = PanelChoices.Paper,
            });
            return new Recipe {
                Name = route.Contents[0] + " " + route.Format,
                Look = (route.Handoff == PrintHandoff.ReducedRaster) ? MapPresentation.ScreenedLaserPrinting with { DepthReductionMethods = methods, HasControlDescriptions = false }
                                                                              : MapPresentation.ProcessTones with { MapColors = PresentationMapColors.IofColors, ShadeTableId = "iof-2024", HasControlDescriptions = false },
                Content = route.Contents[0],
                ContentSettings = new ContentSettings { HasMapExchangesOnOneMap = true, DescriptionLayout = CorePrintingCountKind.DescriptionCount, DescriptionCount = 7, DescriptionKind = DescriptionKind.SymbolsAndText, PunchCardCopies = 2 },
                HasAllControls = true, Connection = route.Connection, Format = route.Format, RouteSettings = settings,
                AskedQuestions = new[] { RecipeQuestion.Courses, RecipeQuestion.FileNames }, AsksConfirmation = true,
            }.WithDevice();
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
