// MapPresentationsTests.cs
//
// Tests of the presentations in the user settings.

using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Tests that the presentations survive the file of the user settings, each by itself, with the one that the user selected.
    /// </summary>
    [TestFixture]
    public class MapPresentationsTests
    {
        private static readonly string[] keysOfTheApplication = {
            "application:display", "application:plate-printing", "application:process-tones", "application:screened-laser-printing"
        };

        private static readonly MapPresentation eveningMap = MapPresentation.ProcessTones with { Id = null, Name = "Evening map", HasBaseMap = false };

        // A presentation with an AM screen for the lines, an array of thresholds for the areas, and screens of their own for two IOF colors.
        private static readonly MapPresentation mapWithMethods = MapPresentation.ScreenedLaserPrinting with {
            Id = null, Name = "Map with methods", DepthReductionMethods = new DepthReductionMethods(new Dictionary<InkUse, DepthReductionMethod> {
                { InkUse.Lines, ThresholdMethod.AmScreen("Fine", 150, 45, SpotFunction.Euclidean) }, { InkUse.Areas, new ThresholdMethod("Noise", 3, 2, new byte[] { 1, 100, 50, 200, 255, 150 }) },
            }, null, new Dictionary<IofColorUse, DepthReductionMethod> {
                { new IofColorUse(IofColor.FromName("Brown 100%"), InkUse.Lines), ThresholdMethod.AmScreen("Finer", 200, 45, SpotFunction.Euclidean) },
                { new IofColorUse(IofColor.FromName("Yellow 50% + Green 20%"), InkUse.Areas), ThresholdMethod.AmScreen("Coarse", 75, 45, SpotFunction.Euclidean) },
            })
        };

        /// <summary>The first start shows the display, and the next start the presentation that the user selected last.</summary>
        [Test]
        public void SelectedPresentationSurvivesARestart()
        {
            MapPresentations presentations = MapPresentations.ReadFrom(new UserSettings());
            Assert.That(presentations.All.Select(presentation => presentation.Key), Is.EqualTo(keysOfTheApplication));
            Assert.That(presentations.Selected, Is.SameAs(MapPresentation.Display));

            presentations.Selected = MapPresentation.PlatePrinting;
            Assert.That(Restart(presentations).Selected, Is.EqualTo(MapPresentation.PlatePrinting));

            presentations.Save(eveningMap);
            presentations.Selected = eveningMap;
            presentations = Restart(presentations);
            Assert.That(presentations.Selected, Is.EqualTo(eveningMap));

            presentations.Delete(eveningMap);
            Assert.That(presentations.Selected, Is.EqualTo(MapPresentation.Display), "the presentation that the user selected is deleted");

            presentations.Selected = MapPresentation.PlatePrinting;
            presentations.Selected = eveningMap;
            Assert.That(presentations.Selected, Is.EqualTo(MapPresentation.PlatePrinting), "there is no longer such a presentation");
        }

        /// <summary>
        /// The user adds a presentation and changes one of the application. Both survive a restart, and the one of the application can be
        /// made again as the application has it.
        /// </summary>
        [Test]
        public void PresentationsOfTheUserAndChangedOnesSurviveARestart()
        {
            MapPresentation changed = MapPresentation.PlatePrinting with { MapColors = PresentationMapColors.IofColors, ShadeTableId = "iof-2024", Colorants = PresentationColorants.Cmyk };
            MapPresentations presentations = MapPresentations.ReadFrom(new UserSettings());
            presentations.Save(eveningMap);
            presentations.Save(changed);
            presentations.Save(mapWithMethods);
            presentations = Restart(presentations);

            Assert.That(presentations.All.Select(presentation => presentation.Key), Is.EqualTo(keysOfTheApplication.Append("user:Evening map").Append("user:Map with methods")));
            Assert.That(presentations.All[1], Is.EqualTo(changed));
            Assert.That(presentations.All.Where(presentations.IsSaved), Is.EqualTo(new[] { changed, eveningMap, mapWithMethods }));

            presentations.Delete(changed);
            Assert.That(Restart(presentations).All[1], Is.EqualTo(MapPresentation.PlatePrinting));
        }

        /// <summary>The file of the settings names the choices by identifiers.</summary>
        [Test]
        public void SettingsFileHasIdentifiers()
        {
            UserSettings settings = new UserSettings();
            MapPresentations presentations = MapPresentations.ReadFrom(settings);
            presentations.Save(MapPresentation.ScreenedLaserPrinting with { HasBaseMap = false });
            presentations.WriteTo(settings);

            JsonNode node = settings.MapPresentations[0]!;
            Assert.That(node["Id"]!.GetValue<string>(), Is.EqualTo("screened-laser-printing"));
            Assert.That(node["Name"], Is.Null);
            Assert.That(node["Medium"]!.GetValue<string>(), Is.EqualTo("paper"));
            Assert.That(node["MapColors"]!.GetValue<string>(), Is.EqualTo("numbers-of-map"));
            Assert.That(node["ShadeTableId"]!.GetValue<string>(), Is.EqualTo("pms"));
            Assert.That(node["Colorants"]!.GetValue<string>(), Is.EqualTo("cmyk"));
            Assert.That(node["Rasterizer"]!.GetValue<string>(), Is.EqualTo("not-purple-pen"));
        }

        /// <summary>A presentation that cannot be read, or that there is no such combination of, stays in the file as it is, and the others can be used.</summary>
        /// <param name="unreadable">The presentation in the file.</param>
        [TestCase("\"text\"")]
        [TestCase("null")]
        [TestCase("{ \"Medium\": \"paper\" }")]
        [TestCase("{ \"Name\": \"Tablet\", \"Medium\": \"e-ink\" }")]
        [TestCase("{ \"Name\": \"Display in CMYK\", \"Medium\": \"display\", \"Colorants\": \"cmyk\" }")]
        [TestCase("{ \"Name\": \"Screened spot colors\", \"Colorants\": \"spot-colors\", \"Rasterizer\": \"not-purple-pen\" }")]
        [TestCase("{ \"Name\": \"Without an object of methods\", \"Colorants\": \"cmyk\", \"Rasterizer\": \"not-purple-pen\", \"DepthReductionMethods\": null }")]
        [TestCase("{ \"Name\": \"Without a frequency\", \"Colorants\": \"cmyk\", \"Rasterizer\": \"not-purple-pen\", \"DepthReductionMethods\": { \"Uses\": { \"lines\": { \"Name\": \"Fine\" } } } }")]
        [TestCase("{ \"Name\": \"Methods of the device\", \"Colorants\": \"cmyk\", \"DepthReductionMethods\": { \"Uses\": { \"lines\": { \"Name\": \"Fine\", \"Frequency\": 150 } } } }")]
        [TestCase("{ \"Name\": \"Spot colors of the IOF\", \"MapColors\": \"iof-colors\", \"Colorants\": \"spot-colors\" }")]
        [TestCase("{ \"Name\": \"Measured\", \"MapColors\": \"iof-colors\", \"ShadeTableId\": \"iof-2030\" }")]
        public void UnreadablePresentationStaysInTheSettings(string unreadable)
        {
            UserSettings settings = new UserSettings { MapPresentations = new JsonArray(JsonNode.Parse(unreadable)) };
            MapPresentations presentations = MapPresentations.ReadFrom(settings);
            presentations.Save(eveningMap);
            presentations.WriteTo(settings);

            Assert.That(presentations.All.Select(presentation => presentation.Key), Is.EqualTo(keysOfTheApplication.Append("user:Evening map")));
            Assert.That(JsonNode.DeepEquals(settings.MapPresentations[0], JsonNode.Parse(unreadable)), Is.True);
        }

        /// <summary>
        /// A presentation that has choices of the pages, which an earlier version saved in it, is read without them. One of the application that
        /// there is no longer does not show, and the display takes its place in the map view.
        /// </summary>
        [Test]
        public void PresentationOfAnEarlierVersionIsReadWithoutTheChoicesOfThePages()
        {
            const string pages = "\"HasMapExchangesOnOneMap\": true, \"CropsLargePrintArea\": false, \"TurnsWidePage\": true";
            UserSettings settings = new UserSettings {
                MapPresentations = new JsonArray(JsonNode.Parse("{ \"Name\": \"Evening map\", \"Colorants\": \"cmyk\", \"HasBaseMap\": false, " + pages + " }"),
                                                 JsonNode.Parse("{ \"Id\": \"published-pdf\", \"Colorants\": \"cmyk\", " + pages + " }")),
                SelectedMapPresentation = "application:published-pdf",
            };
            MapPresentations presentations = MapPresentations.ReadFrom(settings);

            Assert.That(presentations.All.Select(presentation => presentation.Key), Is.EqualTo(keysOfTheApplication.Append("user:Evening map")));
            Assert.That(presentations.All.Last(), Is.EqualTo(eveningMap));
            Assert.That(presentations.Selected, Is.EqualTo(MapPresentation.Display));
        }

        // The presentations after a restart, which reads the user settings from their file.
        // presentations: the presentations before it.
        private static MapPresentations Restart(MapPresentations presentations)
        {
            JsonSerializerOptions options = new JsonSerializerOptions { IncludeFields = true };
            UserSettings settings = new UserSettings();
            presentations.WriteTo(settings);
            return MapPresentations.ReadFrom(JsonSerializer.Deserialize<UserSettings>(JsonSerializer.Serialize(settings, options), options)!);
        }
    }
}
