using System;
using System.Collections.Generic;

namespace PurplePen
{
    // A request to print or export a content of the open event. It names its destination and its route by their identifiers
    // (PrintDestination.Id, RouteTemplate.Id), and PrintAndExportRunner runs it.
    public sealed class PrintAndExportRequest
    {
        public PrintContent Content { get; set; }
        public ContentSettings ContentSettings { get; set; } = new ContentSettings();
        public CourseSelection Courses { get; set; }

        // The presentation, or null on a route that does not draw one (RouteTemplate.DrawsPresentation).
        public MapPresentation Presentation { get; set; }

        public string Destination { get; set; }
        public string Route { get; set; }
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

        // Does the user take the obstacle away by the identification of the map colors?
        public bool IsOfMapColorIdentification { get; init; }
    }
}
