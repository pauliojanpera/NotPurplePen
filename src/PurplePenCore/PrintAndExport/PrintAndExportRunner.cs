using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace PurplePen
{
    using PurplePen.Graphics2D;
    using PurplePen.MapModel;

    // Prints and exports the open event of a controller: finds the routes of a content, and checks, previews and runs a request
    // with the classes that print and export. It shows nothing. An error comes back in the result.
    public sealed class PrintAndExportRunner
    {
        private readonly Controller controller;
        private readonly SymbolDB symbolDB;
        private readonly IDocumentPrinting documentPrinting;

        // controller: the controller, which has the open event.
        // symbolDB: the symbols of the control descriptions.
        // documentPrinting: the printing of the platform, or null when it has none.
        public PrintAndExportRunner(Controller controller, SymbolDB symbolDB, IDocumentPrinting documentPrinting)
        {
            this.controller = controller;
            this.symbolDB = symbolDB;
            this.documentPrinting = documentPrinting;
        }

        // The connections, in the order in which the user sees them.
        public IReadOnlyList<DeviceConnection> Connections {
            get { return (documentPrinting != null) ? new[] { DeviceConnection.Direct, DeviceConnection.File } : new[] { DeviceConnection.File }; }
        }

        // The routes of some contents by each connection in each format, in the order in which the user sees them.
        // contents: the contents.
        public IReadOnlyList<PrintRoute> FindRoutes(params PrintContent[] contents)
        {
            return PrintRoute.All.Where(route => route.Contents.Intersect(contents).Any() && Connections.Contains(route.Connection)).ToArray();
        }

        // Has the event a map?
        public bool HasMap {
            get { return controller == null || controller.MapType != MapType.None; }
        }

        // The settings with which a request runs on a route: the given settings, with the defaults of the route where they lack one,
        // and as the format and the map of the event require. A setting that the route does not take is null.
        // route: the route.
        // settings: the settings.
        public RouteSettings CompleteSettings(PrintRoute route, RouteSettings settings)
        {
            RouteSettings completed = settings.CompleteFrom(route.CreateDefaultSettings(controller));
            if (completed.FileDivision != null)
                completed.FileDivision = route.FindFileDivision(route.Contents[0], completed);

            // A map file has the map of the event as its template, so it is of the same program as that map.
            MapDisplay mapDisplay = controller.MapDisplay;
            if (completed.MapFileFormat is MapFileFormat format && mapDisplay.MapType == MapType.OCAD && format.kind != mapDisplay.MapVersion.kind)
                completed.MapFileFormat = mapDisplay.MapVersion;

            return completed;
        }

        // Does a route take settings that belong to a question of a recipe, for the open event?
        // route: the route.
        // question: the question.
        public bool TakesSettings(PrintRoute route, RecipeQuestion question)
        {
            RouteSettings defaults = route.CreateDefaultSettings(controller);
            return Recipe.FindSettings(question).Any(setting => setting.GetValue(defaults) != null);
        }

        // Can a print area that is larger than a page be divided into pages? The pages of a PDF map have the size of the map.
        public bool CanDividePrintAreas {
            get { return controller?.MapType != MapType.PDF; }
        }

        // Check a request before it runs.
        // request: the request.
        public IReadOnlyList<PrintAndExportFinding> Check(PrintAndExportRequest request)
        {
            List<PrintAndExportFinding> findings = new List<PrintAndExportFinding>();
            RequestExecutor executor = CreateExecutor(request, out PrintRoute route, out RouteSettings settings);
            if (!route.Takes(request.PresentationDevice, request.Presentation)) {
                findings.Add(new PrintAndExportFinding(MiscText.FormatCannotHaveTheLook, isObstacle: true) { Question = RecipeQuestion.Format });
                return findings;
            }
            if (NeedsMissingMap(request, route)) {
                findings.Add(new PrintAndExportFinding(MiscText.EventHasNoMap, isObstacle: true) { Question = RecipeQuestion.Content });
                return findings;
            }
            if (DescribeMissingMapColorAnswers(request) is string missingAnswers)
                findings.Add(new PrintAndExportFinding(missingAnswers, isObstacle: true) { Question = RecipeQuestion.MapColors });
            if (route.TakesSelectedCourses(request.Content) && request.Courses.CourseIds.Length == 0) {
                findings.Add(new PrintAndExportFinding(MiscText.NoCoursesSelected, isObstacle: true) { Question = RecipeQuestion.Courses });
                return findings;
            }

            if (DescribeObstacleOfFolder(settings.OutputFolder) is string folderObstacle)
                findings.Add(new PrintAndExportFinding(folderObstacle, isObstacle: true) { Question = RecipeQuestion.Folder });
            findings.AddRange(executor.Check());
            return findings;
        }

        // Throw an exception when a request cannot be drawn: its format cannot have the presentation, the event has no map for it, or palette colors
        // of the map are not identified.
        // request: the request.
        // route: its route.
        private void ThrowIfItCannotBeDrawn(PrintAndExportRequest request, PrintRoute route)
        {
            string obstacle = !route.Takes(request.PresentationDevice, request.Presentation) ? MiscText.FormatCannotHaveTheLook
                : NeedsMissingMap(request, route) ? MiscText.EventHasNoMap : DescribeMissingMapColorAnswers(request);
            if (obstacle != null)
                throw new InvalidOperationException(obstacle);
        }

        // Does a request need a map although the event has none? The courses go out without it on a route that takes them alone.
        // request: the request.
        // route: its route.
        private bool NeedsMissingMap(PrintAndExportRequest request, PrintRoute route)
        {
            return !HasMap && request.Content.HasMap() && !(request.Content.HasCourses() && route.Contents.Contains(PrintContent.Courses));
        }

        // Tell how many palette colors of the map the user has not identified, when the presentation of a request needs the answers, or null
        // when none is missing.
        // request: the request.
        private string DescribeMissingMapColorAnswers(PrintAndExportRequest request)
        {
            if (request.Presentation?.NeedsMapColorAnswers != true)
                return null;
            int missingCount = controller.GetAnswersOfMapColors().Count(color => color.Value == null);
            return (missingCount > 0) ? string.Format(MiscText.MapColorsAreNotIdentified, missingCount) : null;
        }

        // The folders of the open event, from which the paths of the files start.
        public EventFolders Folders {
            get { return new EventFolders(controller.FileName, controller.MapFileName); }
        }

        // Tell what prevents the files from going into a folder, or null when nothing does. The run creates a folder that does not exist.
        // folder: the folder, or null for a request that writes no files.
        private string DescribeObstacleOfFolder(OutputFolder folder)
        {
            if (folder == null)
                return null;

            // A network path is absolute when it has the server and the share. The search for a server can take seconds, also while the user writes its name.
            string path = Folders.Find(folder), drive = Path.GetPathRoot(path);
            if (path == null || (drive.StartsWith(@"\\") && drive.Split('\\', StringSplitOptions.RemoveEmptyEntries).Length < 2))
                return (folder.Path.Length == 0) ? MiscText.NoFolderSelected : string.Format(MiscText.FolderPathIsNotAbsolute, Folders.Find(BaseFolder.EventFile));
            return Directory.Exists(drive) ? null : string.Format(MiscText.DriveIsNotAvailable, drive);
        }

        // The files that a request writes, in the order in which it writes them.
        // request: the request, whose check has no obstacle.
        public IReadOnlyList<string> FindFiles(PrintAndExportRequest request)
        {
            return CreateExecutor(request).FindFiles();
        }

        // Create the preview of a request, whose route has one (PrintRoute.HasPreview). An error comes back in the preview, also that of a
        // request that cannot be drawn. What prevents only its files does not prevent the preview.
        // request: the request.
        public RequestPreview CreatePreview(PrintAndExportRequest request)
        {
            try {
                RequestExecutor executor = CreateExecutor(request, out PrintRoute route, out _);
                ThrowIfItCannotBeDrawn(request, route);
                return executor.CreatePreview();
            }
            catch (Exception e) {
                return new RequestPreview(e);
            }
        }

        // Run a request, which creates the folder of its files. One that would overwrite files and may not
        // (PrintAndExportRequest.CanOverwriteFiles) writes nothing, and the result has these files.
        // request: the request.
        public async Task<PrintAndExportResult> RunAsync(PrintAndExportRequest request)
        {
            try {
                RequestExecutor executor = CreateExecutor(request, out PrintRoute route, out RouteSettings settings);
                ThrowIfItCannotBeDrawn(request, route);
                if (DescribeObstacleOfFolder(settings.OutputFolder) is string folderObstacle)
                    throw new InvalidOperationException(folderObstacle);
                if (!request.CanOverwriteFiles && executor.FindExistingFiles() is { Count: > 0 } existingFiles)
                    return PrintAndExportResult.FilesExist(existingFiles);

                executor.CreateOutputDirectory();
                await executor.RunAsync();

                // The request has written each file that it would now overwrite.
                return PrintAndExportResult.Completed(executor.FindExistingFiles());
            }
            catch (Exception e) {
                return PrintAndExportResult.Failed(e);
            }
        }

        // The executor of a request.
        // request: the request.
        internal RequestExecutor CreateExecutor(PrintAndExportRequest request)
        {
            return CreateExecutor(request, out _, out _);
        }

        // The executor of a request, with its route and with the settings with which it runs.
        private RequestExecutor CreateExecutor(PrintAndExportRequest request, out PrintRoute route, out RouteSettings settings)
        {
            route = FindRoutes(request.Content).FirstOrDefault(candidate => candidate == PrintRoute.Find(request.Content, request.Connection, request.Format))
                    ?? throw new ArgumentException(string.Format("There is no route of {0} by {1} as {2}.", request.Content, request.Connection, request.Format), nameof(request));
            if (route.DrawsPresentation && request.Presentation == null)
                throw new ArgumentException(string.Format("The route of {0} draws a presentation.", request.Content), nameof(request));
            settings = CompleteSettings(route, request.RouteSettings);
            return route.CreateExecutor(new RequestContext {
                Request = request, Route = route, Settings = settings,
                Controller = controller, Folders = Folders, SymbolDB = symbolDB, DocumentPrinting = documentPrinting,
            });
        }
    }
}
