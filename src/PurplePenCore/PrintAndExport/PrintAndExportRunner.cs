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

        // The routes of a content to each destination that takes it, in the order in which the user sees them.
        // content: the content.
        public IReadOnlyList<PrintRoute> FindRoutes(PrintContent content)
        {
            IEnumerable<PrintDestination> destinations = Enum.GetValues<PrintFormat>().Select(PrintDestination.OfFiles);
            if (documentPrinting != null)
                destinations = destinations.Prepend(PrintDestination.Printer);

            return (from destination in destinations
                    from template in RouteTemplate.All
                    where template.Content == content && template.DestinationKind == destination.Kind && template.Format == destination.Format
                    select new PrintRoute(template, destination)).ToArray();
        }

        // The route of a use that the user settings keep: the route that it names, or the first one to its destination when there is no
        // such route. Without a route to the destination, null.
        // use: the use.
        public PrintRoute FindRoute(RouteUse use)
        {
            IReadOnlyList<PrintRoute> routes = FindRoutes(use.Content).Where(route => route.Destination.Id == use.Destination).ToArray();
            return routes.FirstOrDefault(use.IsOf) ?? routes.FirstOrDefault();
        }

        // Tell why an output of a preset cannot be made here, or null when it can. A preset can name a destination of another version, or an
        // presentation that there is no longer or whose changes the route cannot follow.
        // output: the output.
        // presentations: the presentations.
        public string DescribeObstacle(RouteUse output, MapPresentations presentations)
        {
            PrintRoute route = FindRoute(output);
            if (route == null)
                return string.Format(MiscText.DestinationIsMissing, output.Destination);
            if (!route.Template.DrawsPresentation)
                return null;

            MapPresentation presentation = presentations.Find(output.Presentation);
            return (presentation != null) ? route.Template.DescribeObstacle(presentation) : string.Format(MiscText.PresentationIsMissing, MapPresentation.NameOfKey(output.Presentation));
        }

        // The requests of the outputs of a preset.
        // preset: the preset.
        // courses: the courses.
        // presentations: the presentations.
        public IReadOnlyList<PrintAndExportRequest> CreateRequests(PrintAndExportPreset preset, CourseSelection courses, MapPresentations presentations)
        {
            return preset.Outputs.Select(output => {
                PrintAndExportRequest request = output.CreateRequest(courses, presentations);
                request.Route = FindRoute(output)?.Id ?? output.Route;
                return request;
            }).ToArray();
        }

        // The settings with which a request runs on a route: the given settings, with the defaults of the route where they lack one,
        // and as the map of the event requires. A setting that the route does not take is null.
        // route: the route.
        // settings: the settings.
        public RouteSettings CompleteSettings(PrintRoute route, RouteSettings settings)
        {
            RouteSettings completed = settings.CompleteFrom(route.Template.CreateDefaultSettings(controller));

            // A world file tells where a map with real world coordinates is.
            if (completed.WorldFile == true && !controller.BitmapFilesCanCreateWorldFile())
                completed.WorldFile = false;

            // A map file has the map of the event as its template, so it is of the same program as that map.
            MapDisplay mapDisplay = controller.MapDisplay;
            if (completed.MapFileFormat is MapFileFormat format && mapDisplay.MapType == MapType.OCAD && format.kind != mapDisplay.MapVersion.kind)
                completed.MapFileFormat = mapDisplay.MapVersion;

            return completed;
        }

        // Check a request before it runs.
        // request: the request.
        public IReadOnlyList<PrintAndExportFinding> Check(PrintAndExportRequest request)
        {
            List<PrintAndExportFinding> findings = new List<PrintAndExportFinding>();
            RequestExecutor executor = CreateExecutor(request, out PrintRoute route, out RouteSettings settings);
            if (route.Template.DescribeObstacle(request.Presentation) is string obstacle) {
                findings.Add(new PrintAndExportFinding(obstacle, isObstacle: true) { Step = RecipeStep.Route });
                return findings;
            }
            if (DescribeMissingMapColorAnswers(request) is string missingAnswers)
                findings.Add(new PrintAndExportFinding(missingAnswers, isObstacle: true) { Step = RecipeStep.MapColors });
            if (route.Template.CourseChoices.HasFlag(CourseChoices.Selection) && request.Courses.CourseIds.Length == 0) {
                findings.Add(new PrintAndExportFinding(MiscText.NoCoursesSelected, isObstacle: true) { Step = RecipeStep.Content });
                return findings;
            }

            if (settings.Folder == OutputFolder.Other && !Directory.Exists(settings.OtherFolder)) {
                findings.Add(new PrintAndExportFinding(string.IsNullOrWhiteSpace(settings.OtherFolder) ? MiscText.NoFolderSelected
                                                                                                       : string.Format(MiscText.FolderDoesNotExist, settings.OtherFolder),
                                                       isObstacle: true) { Step = RecipeStep.JobAndFiles });
            }
            if (Path.IsPathRooted(settings.Subfolder ?? ""))
                findings.Add(new PrintAndExportFinding(string.Format(MiscText.SubfolderIsNotRelative, settings.Subfolder), isObstacle: true) { Step = RecipeStep.JobAndFiles });
            findings.AddRange(executor.Check());
            return findings;
        }

        // Throw an exception when a request cannot be drawn: its route cannot have the presentation, or palette colors of the map are not
        // identified.
        // request: the request.
        // route: its route.
        private void ThrowIfItCannotBeDrawn(PrintAndExportRequest request, PrintRoute route)
        {
            if ((route.Template.DescribeObstacle(request.Presentation) ?? DescribeMissingMapColorAnswers(request)) is string obstacle)
                throw new InvalidOperationException(obstacle);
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

        // The name of the subfolder of the open event (RouteSettings.HasEventSubfolder).
        public string EventSubfolderName {
            get { return RequestExecutor.NameEventSubfolder(controller.FileName); }
        }

        // The folder in which a request writes its files.
        // request: the request, whose destination is files.
        public string FindOutputFolder(PrintAndExportRequest request)
        {
            return CreateExecutor(request).OutputDirectory;
        }

        // The files that a request would overwrite.
        // request: the request, whose check has no obstacle.
        public IReadOnlyList<string> FindExistingFiles(PrintAndExportRequest request)
        {
            return CreateExecutor(request).FindExistingFiles();
        }

        // Create the preview of a request, whose route has one (RouteTemplate.HasPreview). An error comes back in the preview, also that of a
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

        // Run a request.
        // request: the request.
        public async Task<PrintAndExportResult> RunAsync(PrintAndExportRequest request)
        {
            return (await RunAsync(new[] { request })).Single();
        }

        // Run requests one after another, as those of a preset, and return the result of each. When one of them would overwrite files
        // and may not, none runs, and each result has the files of its request. When a request fails, the next ones still run. When the
        // user cancels one, the next ones end in the same way.
        // requests: the requests.
        public async Task<IReadOnlyList<PrintAndExportResult>> RunAsync(IReadOnlyList<PrintAndExportRequest> requests)
        {
            PrintAndExportResult[] filesExist = requests.Select(request => PrintAndExportResult.FilesExist(request.CanOverwriteFiles ? Array.Empty<string>() : FindExistingFilesOrNone(request))).ToArray();
            if (filesExist.Any(result => result.Files.Count > 0))
                return filesExist;

            List<PrintAndExportResult> results = new List<PrintAndExportResult>();
            HashSet<string> writtenFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (PrintAndExportRequest request in requests) {
                PrintAndExportResult result = results.LastOrDefault(former => former.IsCancelled) ?? await RunAsync(request, writtenFiles);
                writtenFiles.UnionWith(result.Files);
                results.Add(result);
            }
            return results;
        }

        // Run a request.
        // request: the request.
        // writtenFiles: the files of the requests before it, which it may not overwrite.
        private async Task<PrintAndExportResult> RunAsync(PrintAndExportRequest request, IReadOnlySet<string> writtenFiles)
        {
            try {
                RequestExecutor executor = CreateExecutor(request, out PrintRoute route, out _);
                ThrowIfItCannotBeDrawn(request, route);
                if (executor.FindExistingFiles().Find(writtenFiles.Contains) is string writtenFile)
                    throw new InvalidOperationException(string.Format(MiscText.AnotherOutputHasTheFile, writtenFile));

                executor.CreateSubfolder();
                await executor.RunAsync();

                // The request has written each file that it would now overwrite.
                return PrintAndExportResult.Completed(executor.FindExistingFiles());
            }
            catch (Exception e) {
                return PrintAndExportResult.Failed(e);
            }
        }

        // The files that a request would overwrite, or none when the request cannot tell them. The run tells then why it fails.
        // request: the request.
        private IReadOnlyList<string> FindExistingFilesOrNone(PrintAndExportRequest request)
        {
            try {
                return CreateExecutor(request).FindExistingFiles();
            }
            catch (Exception) {
                return Array.Empty<string>();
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
            route = FindRoutes(request.Content).FirstOrDefault(candidate => candidate.IsNamed(request.Content, request.Destination, request.Route))
                    ?? throw new ArgumentException(string.Format("No route {0} takes {1} to {2}.", request.Route, request.Content, request.Destination), nameof(request));
            if (route.Template.DrawsPresentation && request.Presentation == null)
                throw new ArgumentException(string.Format("The route {0} draws a presentation.", request.Route), nameof(request));
            settings = CompleteSettings(route, request.RouteSettings);
            return route.Template.CreateExecutor(new RequestContext {
                Request = request, Route = route, Settings = settings,
                Controller = controller, SymbolDB = symbolDB, DocumentPrinting = documentPrinting,
            });
        }
    }
}
