// PrintAndExportPresetTests.cs
//
// Tests of the presets in the user settings, and of the requests of a preset, without the dialog.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Tests that the presets survive the file of the user settings, each by itself, and what their requests are.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class PrintAndExportPresetTests
    {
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

        /// <summary>Forgets the presets and the files of the other tests.</summary>
        [SetUp]
        public void Initialize()
        {
            openEvent.DeleteWrittenFiles();
            openEvent.RestartUserSettings();
        }

        /// <summary>The presets of the user are the same after a restart, in the order in which the user saved them, and each content has its own.</summary>
        [Test]
        public void PresetsSurviveARestart()
        {
            PrintAndExportPreset maps = CreatePreset("Race day", CreateUse("separated-tiff-file"), CreateUse("iof-xml-file"));
            PrintAndExportPreset web = CreatePreset("2. Web", CreateUse("image-file", new RouteSettings { ImageFormat = BitmapCreationSettings.BitmapKind.Png, ImageResolution = 72 }));
            PrintAndExportPreset descriptions = CreatePreset("Descriptions", CreateUse("pdf-file", content: PrintContent.Descriptions));
            PrintAndExportPresets presets = SaveAndRestart(maps, web, descriptions);

            IReadOnlyList<PrintAndExportPreset> ofCourses = presets.FindPresets(PrintContent.Courses);
            Assert.That(ofCourses.Select(preset => preset.Key), Is.EqualTo(new[] { "application:publish", "user:Race day", "user:2. Web" }));
            Assert.That(ofCourses[1].HasSameOutputs(maps) && ofCourses[2].HasSameOutputs(web), Is.True);
            Assert.That(ofCourses[2].HasSameOutputs(maps), Is.False);
            Assert.That(presets.FindPresets(PrintContent.Descriptions).Select(preset => preset.Name), Is.EqualTo(new[] { "Descriptions" }));
            Assert.That(presets.FindPresets(PrintContent.PunchCards), Is.Empty);

            presets.Save(CreatePreset("Race day", CreateUse("pdf-file")));
            presets.Delete(web);
            Assert.That(presets.FindPresets(PrintContent.Courses).Select(preset => preset.Key), Is.EqualTo(new[] { "application:publish", "user:Race day" }));
            Assert.That(presets.FindPresets(PrintContent.Courses)[1].Outputs.Single().Route, Is.EqualTo("pdf-file"));
        }

        /// <summary>The file of the settings names the content, the destinations, the routes and the values by identifiers.</summary>
        [Test]
        public void SettingsFileHasIdentifiers()
        {
            SaveAndRestart(CreatePreset("Web", CreateUse("image-file", new RouteSettings { ImageFormat = BitmapCreationSettings.BitmapKind.Png, Folder = OutputFolder.MapFile })));
            JsonNode output = UserSettings.Current.PresentationPresets[0]!["Outputs"]![0]!;
            Assert.That(output["Content"]!.GetValue<string>(), Is.EqualTo("courses"));
            Assert.That(output["Destination"]!.GetValue<string>(), Is.EqualTo("file:image"));
            Assert.That(output["Route"]!.GetValue<string>(), Is.EqualTo("image-file"));
            Assert.That(output["Settings"]!["ImageFormat"]!.GetValue<string>(), Is.EqualTo("png"));
            Assert.That(output["Settings"]!["Folder"]!.GetValue<string>(), Is.EqualTo("map-file"));
            Assert.That(output["Settings"]!["Copies"], Is.Null);
        }

        /// <summary>A preset that cannot be read stays in the file as it is when another preset is saved, and the others can be used.</summary>
        /// <param name="unreadable">The preset in the file.</param>
        [TestCase("\"text\"")]
        [TestCase("null")]
        [TestCase("{ \"Name\": \"Stickers\", \"Outputs\": [ { \"Content\": \"stickers\", \"Destination\": \"printer\", \"Route\": \"label\", \"Settings\": { \"Labels\": 3 } } ] }")]
        [TestCase("{ \"Name\": \"No outputs\", \"Outputs\": [] }")]
        [TestCase("{ \"Outputs\": [ { \"Content\": \"courses\", \"Destination\": \"file:pdf\", \"Route\": \"pdf-file\", \"Settings\": {} } ] }")]
        [TestCase("{ \"Name\": \"Two contents\", \"Outputs\": [ { \"Content\": \"courses\", \"Destination\": \"file:pdf\", \"Route\": \"pdf-file\", \"Settings\": {} }, { \"Content\": \"descriptions\", \"Destination\": \"file:pdf\", \"Route\": \"pdf-file\", \"Settings\": {} } ] }")]
        [TestCase("{ \"Name\": \"New format\", \"Outputs\": [ { \"Content\": \"courses\", \"Destination\": \"file:map-file\", \"Route\": \"map-file\", \"Settings\": { \"MapFileFormat\": \"ocad\" } } ] }")]
        public void UnreadablePresetStaysInTheSettings(string unreadable)
        {
            PrintAndExportPreset readable = CreatePreset("Readable", CreateUse("pdf-file"));
            SaveAndRestart(readable);
            ((JsonArray)UserSettings.Current.PresentationPresets).Insert(0, JsonNode.Parse(unreadable));

            PrintAndExportPresets presets = SaveAndRestart(CreatePreset("Later", CreateUse("svg-file")));
            Assert.That(presets.FindPresets(PrintContent.Courses).Select(preset => preset.Key), Is.EqualTo(new[] { "application:publish", "user:Readable", "user:Later" }));
            Assert.That(JsonNode.DeepEquals(UserSettings.Current.PresentationPresets[0], JsonNode.Parse(unreadable)), Is.True);
        }

        /// <summary>A setting that another version wrote and this one does not know stays in the file while the user does not save that preset.</summary>
        [Test]
        public void UnknownSettingStaysInTheSettings()
        {
            SaveAndRestart(CreatePreset("Newer", CreateUse("pdf-file")));
            UserSettings.Current.PresentationPresets[0]!["Outputs"]![0]!["Settings"]!["Rendering"] = "plate";
            SaveAndRestart(CreatePreset("Later", CreateUse("svg-file")));
            Assert.That(UserSettings.Current.PresentationPresets[0]!["Outputs"]![0]!["Settings"]!["Rendering"]!.GetValue<string>(), Is.EqualTo("plate"));
        }

        /// <summary>The preset that publishes the courses goes to the folder Print/System beside the folder of the event, and each of its outputs has a presentation of the application.</summary>
        [Test]
        public void PublishingIsThePresetOfTheApplication()
        {
            PrintAndExportPreset publishing = OpenEvent.Presets.FindPresets(PrintContent.Courses).Single();
            Assert.That((publishing.Key, publishing.DisplayName, publishing.HasAllControls), Is.EqualTo(("application:publish", MiscText.PublishingPresetName, true)));
            Assert.That(publishing.Outputs.Select(output => (output.Route, output.Presentation)), Is.EqualTo(new[] { ("image-file", "application:plate-printing"), ("pdf-file", "application:process-tones") }));
            Assert.That(publishing.Outputs.Select(output => output.Settings.TurnsWidePage), Is.EqualTo(new bool?[] { true, null }), "the images are turned to portrait");
            Assert.That(publishing.Outputs.Select(output => (output.Settings.Folder, output.Settings.Subfolder)), Is.All.EqualTo(((OutputFolder?)OutputFolder.EventFile, Path.Combine("..", "Print", "System"))));
            Assert.That(runner.CreateRequests(publishing, SelectCourse("Course 1"), OpenEvent.Presentations).Select(request => request.Presentation), Is.EqualTo(new[] { MapPresentation.PlatePrinting, MapPresentation.ProcessTones }));
        }

        /// <summary>
        /// A preset cannot be made when its destination is not here, when its presentation is not there any more, and when its route cannot draw
        /// the presentation as the user has changed it.
        /// </summary>
        [Test]
        public void ObstacleOfAPresetTellsWhyItCannotBeMade()
        {
            MapPresentation eveningMap = new MapPresentation { Name = "Evening map", Colorants = PresentationColorants.Cmyk };
            RouteUse use = CreateUse("pdf-file", presentation: eveningMap);
            Assert.That(runner.DescribeObstacle(use, OpenEvent.Presentations), Is.EqualTo(string.Format(MiscText.PresentationIsMissing, "Evening map")));
            OpenEvent.Save(eveningMap);
            Assert.That(runner.DescribeObstacle(use, OpenEvent.Presentations), Is.Null);
            OpenEvent.Save(eveningMap with { Rasterizer = PresentationRasterizer.NotPurplePen });
            Assert.That(runner.DescribeObstacle(use, OpenEvent.Presentations), Is.EqualTo(MiscText.RouteTakesNoReducedPresentation));
            Assert.That(runner.DescribeObstacle(CreateUse("separated-tiff-file", presentation: eveningMap), OpenEvent.Presentations), Is.Null);
            Assert.That(runner.DescribeObstacle(CreateUse("gpx-file"), OpenEvent.Presentations), Is.Null);
            use.Destination = "queue:maps";
            Assert.That(runner.DescribeObstacle(use, OpenEvent.Presentations), Is.EqualTo(string.Format(MiscText.DestinationIsMissing, "queue:maps")));
        }

        /// <summary>An output whose route there is no more goes on the first route to its destination, with its settings.</summary>
        [Test]
        public async Task OutputWithoutItsRouteTakesTheFirstRouteToItsDestination()
        {
            RouteUse use = CreateUse("pdf-file", new RouteSettings { FileNamePrefix = "p" });
            use.Route = "old-route";
            PrintAndExportPreset preset = SaveAndRestart(CreatePreset("Old", use)).FindPresets(PrintContent.Courses)[1];

            Assert.That(runner.FindRoute(preset.Outputs[0]).Id, Is.EqualTo("pdf-file"));
            PrintAndExportResult result = (await runner.RunAsync(runner.CreateRequests(preset, SelectCourse("Course 1"), OpenEvent.Presentations))).Single();
            Assert.That(result.Error, Is.Null);
            Assert.That(result.Files.Select(Path.GetFileName), Is.EqualTo(new[] { "p-Course 1.pdf" }));

            use.Destination = "file:old";
            Assert.That(runner.FindRoute(use), Is.Null);
        }

        /// <summary>
        /// A preset runs from the core: its outputs have the same courses, each has its presentation as it is saved, and a file has the name that
        /// the open event gives.
        /// </summary>
        [Test]
        public async Task PresetRunsWithTheCoursesOfTheEvent()
        {
            RouteUse image = CreateUse("image-file", new RouteSettings { ImageResolution = 40, Subfolder = "web" }, presentation: MapPresentation.PlatePrinting);
            PrintAndExportPreset preset = SaveAndRestart(CreatePreset("Race day", CreateUse("pdf-file", new RouteSettings { HasEventSubfolder = true }), image, CreateUse("iof-xml-file"))).FindPresets(PrintContent.Courses)[1];
            MapPresentation withoutTheMap = MapPresentation.PlatePrinting with { HasBaseMap = false };
            OpenEvent.Save(withoutTheMap);
            IReadOnlyList<PrintAndExportRequest> requests = runner.CreateRequests(preset, SelectCourse("Course 1"), OpenEvent.Presentations);
            Assert.That(requests.Select(request => request.Presentation), Is.EqualTo(new[] { MapPresentation.ProcessTones, withoutTheMap, null }));

            IReadOnlyList<PrintAndExportResult> results = await runner.RunAsync(requests);
            Assert.That(results.Select(result => result.Error), Has.All.Null);
            Assert.That(results.SelectMany(result => result.Files), Is.EqualTo(new[] { "GRC/Course 1.pdf", "web/Course 1.png", "GRC.xml" }.Select(file => Path.GetFullPath(Path.Combine(openEvent.Folder, file)))));
        }

        // ===== Helpers =====

        // Creates a use of a route.
        // route: the identifier of the route.
        // settings: the settings that are not the defaults of the route.
        // presentation: the presentation, or null for ProcessTones, which a route that draws none leaves out.
        private RouteUse CreateUse(string route, RouteSettings? settings = null, PrintContent content = PrintContent.Courses, MapPresentation? presentation = null)
        {
            PrintRoute printRoute = runner.FindRoutes(content).Single(candidate => candidate.Id == route);
            return RouteUse.Of(new PrintAndExportRequest {
                Content = content, Presentation = printRoute.Template.DrawsPresentation ? presentation ?? MapPresentation.ProcessTones : null,
                Destination = printRoute.Destination.Id, Route = route, RouteSettings = runner.CompleteSettings(printRoute, settings ?? new RouteSettings()),
            });
        }

        private static PrintAndExportPreset CreatePreset(string name, params RouteUse[] outputs)
        {
            return new PrintAndExportPreset { Name = name, Outputs = outputs };
        }

        private CourseSelection SelectCourse(string name)
        {
            return CourseSelection.Of(openEvent.Controller.GetEventDB(), new[] { openEvent.FindCourse(name) });
        }

        // Saves presets into the file of the user settings, and reads the presets as the application does after a restart.
        private PrintAndExportPresets SaveAndRestart(params PrintAndExportPreset[] newPresets)
        {
            PrintAndExportPresets presets = OpenEvent.Presets;
            foreach (PrintAndExportPreset preset in newPresets)
                presets.Save(preset);
            presets.WriteTo(UserSettings.Current);
            UserSettings.Current.Save();
            openEvent.RestartUserSettings();
            return OpenEvent.Presets;
        }
    }
}
