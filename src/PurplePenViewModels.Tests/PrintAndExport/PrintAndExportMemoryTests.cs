// PrintAndExportMemoryTests.cs
//
// Tests of the last choices of the print and export dialog in the user settings.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Tests that the memory survives the file of the user settings, and which use of a route it finds.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class PrintAndExportMemoryTests
    {
        private OpenEvent openEvent = null!;
        private PrintAndExportRunner runner = null!;

        /// <summary>Opens the event, which the default settings of the routes need.</summary>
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

        /// <summary>The settings of each route and the choices of the contents are the same after a restart.</summary>
        [Test]
        public void MemorySurvivesARestart()
        {
            PrintRoute[] routes = runner.FindRoutes(Enum.GetValues<PrintContent>()).ToArray();
            ContentSettings contentSettings = new ContentSettings {
                DescriptionLayout = CorePrintingCountKind.DescriptionCount, DescriptionCount = 7, DescriptionLineSize = 5.5F, DescriptionKind = DescriptionKind.SymbolsAndText,
                PunchBoxSize = 17.5F,
            };

            PrintAndExportMemory memory = new PrintAndExportMemory();
            foreach (PrintRoute route in routes)
                memory.Remember(CreateRequest(route, runner.CompleteSettings(route, new RouteSettings()), contentSettings));
            memory = SaveAndRestart(memory);

            Assert.That(Describe(memory.ContentSettings), Is.EqualTo(Describe(contentSettings)));
            foreach (PrintRoute route in routes) {
                RouteSettings expected = runner.CompleteSettings(route, new RouteSettings());
                expected.Copies = null;
                expected.FileName = null;
                Assert.That(Describe(memory.FindSettings(route)), Is.EqualTo(Describe(expected)), route.Contents[0] + " " + route.Format);
            }
        }

        /// <summary>The file of the settings names the formats of the map files and the values of the enumerations by identifiers.</summary>
        [Test]
        public void SettingsFileHasIdentifiers()
        {
            PrintAndExportMemory memory = new PrintAndExportMemory();
            PrintRoute route = FindRoute(PrintContent.CoursesAndMap, PrintFormat.MapFile);
            memory.Remember(CreateRequest(route, new RouteSettings { MapFileFormat = new MapFileFormat(MapFileFormatKind.OpenMapper, OpenMapperSubKind.XMap, 9), OutputFolder = new OutputFolder(BaseFolder.MapFile, "../Print") }));
            Assert.That(SaveAndRestart(memory).FindSettings(route).MapFileFormat, Is.EqualTo(new MapFileFormat(MapFileFormatKind.OpenMapper, OpenMapperSubKind.XMap, 9)));

            JsonNode use = UserSettings.Current.PrintAndExportMemory["Uses"]![0]!;
            Assert.That(use["Content"]!.GetValue<string>(), Is.EqualTo("courses-and-map"));
            Assert.That(use["Connection"]!.GetValue<string>(), Is.EqualTo("file"));
            Assert.That(use["Format"]!.GetValue<string>(), Is.EqualTo("map-file"));
            Assert.That(use["Settings"]!["MapFileFormat"]!.GetValue<string>(), Is.EqualTo("xmap-9"));
            Assert.That(use["Settings"]!["OutputFolder"]!.ToJsonString(), Is.EqualTo("""{"BaseFolder":"map-file","Path":"../Print"}"""));
            Assert.That(use["Settings"]!["XmlVersion"], Is.Null);
        }

        /// <summary>The numbers of copies are not remembered.</summary>
        [Test]
        public void CopiesAreNotRemembered()
        {
            PrintAndExportMemory memory = new PrintAndExportMemory();
            PrintRoute route = FindRoute(PrintContent.CoursesAndMap, PrintFormat.Raster);
            PrintAndExportRequest request = CreateRequest(route, new RouteSettings { Copies = 4 }, new ContentSettings { PunchCardCopies = 4 });
            memory.Remember(request);

            Assert.That(memory.FindSettings(route).Copies, Is.Null);
            Assert.That(memory.ContentSettings.PunchCardCopies, Is.EqualTo(1));
            Assert.That(request.RouteSettings.Copies, Is.EqualTo(4), "the request does not change");
            Assert.That(request.ContentSettings.PunchCardCopies, Is.EqualTo(4));
        }

        /// <summary>The last route among some is the one that was used last, and each route has one use.</summary>
        [Test]
        public void LastUsedRouteIsFound()
        {
            PrintAndExportMemory memory = new PrintAndExportMemory();
            PrintRoute pdf = FindRoute(PrintContent.CoursesAndMap, PrintFormat.Pdf), svg = FindRoute(PrintContent.CoursesAndMap, PrintFormat.Svg), descriptions = FindRoute(PrintContent.Descriptions, PrintFormat.Pdf);
            Assert.That(memory.FindLastUsed(new[] { pdf, svg }), Is.Null);

            memory.Remember(CreateRequest(pdf, new RouteSettings { FileNamePrefix = "first" }));
            memory.Remember(CreateRequest(svg, new RouteSettings()));
            memory.Remember(CreateRequest(descriptions, new RouteSettings()));
            Assert.That(memory.FindLastUsed(new[] { pdf, svg }), Is.EqualTo(svg));

            memory.Remember(CreateRequest(pdf, new RouteSettings { FileNamePrefix = "second" }));
            Assert.That(memory.FindLastUsed(new[] { pdf, svg }), Is.EqualTo(pdf));
            Assert.That(memory.FindLastUsed(new[] { svg, descriptions }), Is.EqualTo(descriptions));
            Assert.That(memory.FindSettings(pdf).FileNamePrefix, Is.EqualTo("second"));
            Assert.That(memory.Uses, Has.Count.EqualTo(3));
        }

        /// <summary>PNG, JPEG and GIF have the settings of the one that was used last. The TIFF, whose resolution is that of its device, has its own.</summary>
        [Test]
        public void ImagesHaveTheirSettingsTogether()
        {
            PrintAndExportMemory memory = new PrintAndExportMemory();
            PrintRoute[] images = new[] { PrintFormat.Png, PrintFormat.Jpeg, PrintFormat.Gif }.Select(format => FindRoute(PrintContent.CoursesAndMap, format)).ToArray();
            memory.Remember(CreateRequest(images[0], new RouteSettings { ImageResolution = 100 }));
            memory.Remember(CreateRequest(images[1], new RouteSettings { ImageResolution = 300, ImageQuality = 60 }));
            Assert.That(images.Select(image => memory.FindSettings(image).ImageResolution), Is.All.EqualTo(300F));
            Assert.That(memory.FindLastUsed(images), Is.EqualTo(images[1]));
            Assert.That(memory.FindSettings(FindRoute(PrintContent.CoursesAndMap, PrintFormat.SeparatedTiff)), Is.Null);

            memory.Remember(CreateRequest(images[0], new RouteSettings { ImageResolution = 150 }));
            Assert.That((memory.FindSettings(images[1]).ImageResolution, memory.FindSettings(images[1]).ImageQuality), Is.EqualTo((150F, 60)), "the quality of the last JPEG");
        }

        /// <summary>User settings with a memory that cannot be read give an empty memory, and keep the other settings.</summary>
        /// <param name="memory">The memory in the file.</param>
        [TestCase("\"text\"")]
        [TestCase("{ \"Uses\": [ { \"Content\": \"stickers\", \"Connection\": \"file\" } ] }")]
        [TestCase("{ \"Uses\": [ { \"Content\": \"course-maps\", \"Destination\": \"file\", \"Format\": \"pdf\" } ] }")]
        [TestCase("{ \"Uses\": [ { \"Content\": \"course-data\", \"Connection\": \"file\", \"Settings\": { \"MapFileFormat\": \"ocad\" } } ] }")]
        [TestCase("null")]
        public void UnreadableMemoryIsEmpty(string memory)
        {
            UserSettings.Current.LiveloxSettings = "livelox";
            UserSettings.Current.PrintAndExportMemory = JsonNode.Parse(memory);
            UserSettings.Current.Save();
            openEvent.RestartUserSettings();

            Assert.That(PrintAndExportMemory.ReadFrom(UserSettings.Current).Uses, Is.Empty);
            Assert.That(UserSettings.Current.LiveloxSettings, Is.EqualTo("livelox"));
        }

        private PrintRoute FindRoute(PrintContent content, PrintFormat format)
        {
            return runner.FindRoutes(content).Single(route => route.Format == format);
        }

        private static PrintAndExportRequest CreateRequest(PrintRoute route, RouteSettings settings, ContentSettings? contentSettings = null)
        {
            return new PrintAndExportRequest {
                Content = route.Contents[0], ContentSettings = contentSettings ?? new ContentSettings(),
                PresentationDevice = RecipePanelOptions.DeviceOf(route.Contents[0], route.Format, null), Connection = route.Connection, Format = route.Format, RouteSettings = settings,
            };
        }

        // Writes a memory into the file of the user settings, and reads it as the application does after a restart.
        private PrintAndExportMemory SaveAndRestart(PrintAndExportMemory memory)
        {
            memory.WriteTo(UserSettings.Current);
            UserSettings.Current.Save();
            openEvent.RestartUserSettings();
            return PrintAndExportMemory.ReadFrom(UserSettings.Current);
        }

        // Describes settings by their properties.
        private static IEnumerable<string> Describe(object settings)
        {
            return settings.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(property => property.Name + " = " + DescribeValue(property.GetValue(settings))).ToArray();

            string DescribeValue(object? value) => value switch {
                PrintingPaperSizeWithMargins paper => string.Join(" ", paper.PaperSize.Name, paper.PaperSize.SizeInHundreths, paper.MarginSize.LeftInHundreths, paper.MarginSize.TopInHundreths, paper.MarginSize.RightInHundreths, paper.MarginSize.BottomInHundreths),
                MapFileFormat format => string.Join(" ", format.kind, format.subKind, format.version),
                _ => value?.ToString() ?? "null",
            };
        }
    }
}
