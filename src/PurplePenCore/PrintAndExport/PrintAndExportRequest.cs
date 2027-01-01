using System;
using System.Collections.Generic;

namespace PurplePen
{
    // A request to print or export a content of the open event. The route follows from the content, the connection and the format, and
    // PrintAndExportRunner runs the request on it.
    public sealed class PrintAndExportRequest
    {
        public PrintContent Content { get; set; }
        public ContentSettings ContentSettings { get; set; } = new ContentSettings();
        public CourseSelection Courses { get; set; }

        // The presentation, or null on a route that does not draw one (PrintRoute.DrawsPresentation). It has the courses and the map that the content has.
        public MapPresentation Presentation { get; set; }

        // The device on which the output is seen. The output is the same for all the devices that the route takes, and the preview follows the device.
        public PresentationDevice PresentationDevice { get; set; }
        public DeviceConnection Connection { get; set; }
        public PrintFormat Format { get; set; }
        public RouteSettings RouteSettings { get; set; } = new RouteSettings();

        // May the request overwrite files? If not, a request that would do so ends with their names and writes nothing.
        public bool CanOverwriteFiles { get; set; }

        // Does the user interface of the controller show the progress of a route that tells it?
        public bool ShowsProgress { get; set; }
    }

    // How a request ended.
    public enum PrintAndExportStatus { Completed, FilesExist, Failed }

    // The result of a request.
    public sealed class PrintAndExportResult
    {
        private PrintAndExportResult(PrintAndExportStatus status, IReadOnlyList<string> files, Exception error)
        {
            Status = status;
            Files = files;
            Error = error;
        }

        public PrintAndExportStatus Status { get; }

        // The files that the request wrote, or with FilesExist the files that it would overwrite.
        public IReadOnlyList<string> Files { get; }

        // Why the request failed, or null.
        public Exception Error { get; }

        // Did the user cancel the request? The exports that show their progress end then with an error that tells it.
        public bool IsCancelled {
            get { return Error?.Message == MiscText.CancelledByUser; }
        }

        public static PrintAndExportResult Completed(IReadOnlyList<string> files)
        {
            return new PrintAndExportResult(PrintAndExportStatus.Completed, files, null);
        }

        public static PrintAndExportResult FilesExist(IReadOnlyList<string> files)
        {
            return new PrintAndExportResult(PrintAndExportStatus.FilesExist, files, null);
        }

        public static PrintAndExportResult Failed(Exception error)
        {
            return new PrintAndExportResult(PrintAndExportStatus.Failed, Array.Empty<string>(), error);
        }
    }

    // Something that the check of a request found: an obstacle, with which the request fails, or a note on its result.
    public sealed class PrintAndExportFinding
    {
        public PrintAndExportFinding(string message, bool isObstacle)
        {
            Message = message;
            IsObstacle = isObstacle;
        }

        public string Message { get; }
        public bool IsObstacle { get; }

        // The question of a recipe whose answer is the cause, or null when the check does not tell it. It tells it of each obstacle.
        public RecipeQuestion? Question { get; init; }

        // Does the user take the obstacle away by the identification of the map colors?
        public bool IsOfMapColorIdentification {
            get { return Question == RecipeQuestion.MapColors; }
        }
    }
}
