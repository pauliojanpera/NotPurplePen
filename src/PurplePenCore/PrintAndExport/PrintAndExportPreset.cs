using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PurplePen
{
    // A preset of the print and export dialog: one or more outputs of a content, which the user repeats in one event after another.
    // An output names its presentation, and several can name the same one. The outputs of a run have the same courses. The courses
    // belong to an event, so a preset only tells whether all the controls are among them.
    public sealed class PrintAndExportPreset : ISavedItem
    {
        // The identifier of the preset that publishes the courses.
        public const string PublishId = "publish";

        public string Id { get; init; }
        public string Name { get; init; }

        public bool HasAllControls { get; init; }

        // The outputs, in the order in which they run. They have the same content.
        public IReadOnlyList<RouteUse> Outputs { get; init; } = Array.Empty<RouteUse>();

        [JsonIgnore]
        public PrintContent Content {
            get { return Outputs[0].Content; }
        }

        // The name that the user sees. The application has one preset, that of publishing.
        [JsonIgnore]
        public string DisplayName {
            get { return Name ?? MiscText.PublishingPresetName; }
        }

        [JsonIgnore]
        public string Key {
            get { return (Id != null) ? "application:" + Id : "user:" + Name; }
        }

        public bool IsComplete()
        {
            return (Id == null) != (Name == null) && Outputs?.Count > 0
                   && Outputs.All(output => output?.Settings != null && output.Destination != null && output.Route != null && output.Content == Outputs[0].Content);
        }

        // Does another preset give the same outputs?
        // other: the preset.
        public bool HasSameOutputs(PrintAndExportPreset other)
        {
            return HasAllControls == other.HasAllControls && DescribeOutputs(this) == DescribeOutputs(other);
        }

        private static string DescribeOutputs(PrintAndExportPreset preset)
        {
            return JsonSerializer.Serialize(preset.Outputs, PrintAndExportJson.Options);
        }

        // The preset that publishes the courses: a JPEG file of each course in the target folder, and a PDF file of each course in a
        // subfolder that has the name of the event.
        // targetFolder: the path to the target folder from the folder of the event file.
        public static PrintAndExportPreset CreatePublish(string targetFolder)
        {
            return new PrintAndExportPreset {
                Id = PublishId,
                HasAllControls = true,
                Outputs = new[] {
                    CreateOutput(MapPresentation.PlatePrinting, PrintFormat.Image, "image-file", new RouteSettings {
                        TurnsWidePage = true, ImageFormat = BitmapCreationSettings.BitmapKind.Jpeg, ImageResolution = 600, ImageQuality = 95,
                    }),
                    CreateOutput(MapPresentation.ProcessTones, PrintFormat.Pdf, "pdf-file", new RouteSettings {
                        FileDivision = CoursePdfSettings.PdfFileCreation.FilePerCourse, HasEventSubfolder = true,
                    }),
                },
            };

            RouteUse CreateOutput(MapPresentation presentation, PrintFormat format, string route, RouteSettings settings)
            {
                settings.Folder = OutputFolder.EventFile;
                settings.Subfolder = targetFolder;
                return new RouteUse {
                    Content = PrintContent.Courses, ContentSettings = new ContentSettings(), Presentation = presentation.Key,
                    Destination = PrintDestination.OfFiles(format).Id, Route = route, Settings = settings,
                };
            }
        }
    }
}
