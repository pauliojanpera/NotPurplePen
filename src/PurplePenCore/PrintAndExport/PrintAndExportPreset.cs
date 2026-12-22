using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PurplePen
{
    using PurplePen.MapModel;

    // A preset of the print and export dialog: one or more outputs of a content, which the user repeats in one event after another.
    // The outputs of a run have the same courses. The courses belong to an event, so a preset only tells whether all the controls
    // are among them.
    public sealed class PrintAndExportPreset
    {
        // The identifier of the preset that publishes the courses.
        public const string PublishId = "publish";

        // The identifier of a preset of the application, whose name is a text of the user interface, or null for a preset of the user.
        public string Id { get; init; }

        // The name of a preset of the user, or null for a preset of the application.
        public string Name { get; init; }

        public bool HasAllControls { get; init; }

        // The outputs, in the order in which they run. They have the same content.
        public IReadOnlyList<RouteUse> Outputs { get; init; } = Array.Empty<RouteUse>();

        [JsonIgnore]
        public PrintContent Content {
            get { return Outputs[0].Content; }
        }

        // What tells the preset from all the other presets.
        [JsonIgnore]
        public string Key {
            get { return (Id != null) ? "application:" + Id : "user:" + Name; }
        }

        // Does the preset have what each preset has? One that another version or a person wrote may lack something.
        internal bool IsComplete()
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
        // targetFolder: the target folder, or the path to it from the folder of the event file.
        public static PrintAndExportPreset CreatePublish(string targetFolder)
        {
            bool isWholePath = Path.IsPathRooted(targetFolder);
            return new PrintAndExportPreset {
                Id = PublishId,
                HasAllControls = true,
                Outputs = new[] {
                    CreateOutput(PrintFormat.Image, "image-file", new RouteSettings {
                        ColorModel = ColorModel.RGB, AutoRotate = true, ImageFormat = BitmapCreationSettings.BitmapKind.Jpeg, ImageResolution = 600, ImageQuality = 95,
                    }),
                    CreateOutput(PrintFormat.Pdf, "pdf-file", new RouteSettings {
                        ColorModel = ColorModel.CMYK, CropLargePrintArea = true, FileDivision = CoursePdfSettings.PdfFileCreation.FilePerCourse, HasEventSubfolder = true,
                    }),
                },
            };

            RouteUse CreateOutput(PrintFormat format, string route, RouteSettings settings)
            {
                settings.Folder = isWholePath ? OutputFolder.Other : OutputFolder.EventFile;
                settings.OtherFolder = isWholePath ? targetFolder : "";
                settings.Subfolder = isWholePath ? "" : targetFolder;
                return new RouteUse { Content = PrintContent.Courses, ContentSettings = new ContentSettings(), Destination = PrintDestination.OfFiles(format).Id, Route = route, Settings = settings };
            }
        }
    }
}
