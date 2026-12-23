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
        private (object[] Source, IReadOnlyList<Colorant> Plates) keptPlates;     // The plates of the last request, and what they depend on (FindPlates).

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
        // end product that there is no longer or whose changes the route cannot follow.
        // output: the output.
        // presentations: the end products.
        public string DescribeObstacle(RouteUse output, MapPresentations presentations)
        {
            PrintRoute route = FindRoute(output);
            if (route == null)
                return string.Format(MiscText.DestinationIsMissing, output.Destination);
            if (!route.Template.DrawsPresentation)
                return null;

            MapPresentation presentation = presentations.Find(output.Presentation);
            return (presentation != null) ? route.Template.DescribeObstacle(presentation) : string.Format(MiscText.EndProductIsMissing, MapPresentation.NameOfKey(output.Presentation));
        }

        // The requests of the outputs of a preset.
        // preset: the preset.
        // courses: the courses.
        // presentations: the end products.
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
                findings.Add(new PrintAndExportFinding(obstacle, isObstacle: true));
                return findings;
            }
            if (DescribeMissingMapColorAnswers(request) is string missingAnswers)
                findings.Add(new PrintAndExportFinding(missingAnswers, isObstacle: true) { IsOfMapColorIdentification = true });
            if (route.Template.CourseChoices.HasFlag(CourseChoices.Selection) && request.Courses.CourseIds.Length == 0) {
                findings.Add(new PrintAndExportFinding(MiscText.NoCoursesSelected, isObstacle: true));
                return findings;
            }

            if (settings.Folder == OutputFolder.Other && !Directory.Exists(settings.OtherFolder)) {
                findings.Add(new PrintAndExportFinding(string.IsNullOrWhiteSpace(settings.OtherFolder) ? MiscText.NoFolderSelected
                                                                                                       : string.Format(MiscText.FolderDoesNotExist, settings.OtherFolder),
                                                       isObstacle: true));
            }
            if (Path.IsPathRooted(settings.Subfolder ?? ""))
                findings.Add(new PrintAndExportFinding(string.Format(MiscText.SubfolderIsNotRelative, settings.Subfolder), isObstacle: true));
            findings.AddRange(executor.Check());
            return findings;
        }

        // Tell how many palette colors of the map the user has not identified, when the end product of a request needs the answers, or null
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

        // The object that gives the RGB values of the colors in the output of a request, and in its print preview.
        // request: the request.
        public IColorConverter FindColorConverter(PrintAndExportRequest request)
        {
            return CreateExecutor(request).ColorConverter;
        }

        // The plates that print the pages of the output of a request, in the order in which they are printed, or none for an output without
        // spot colors. They need the layout of each page, so the runner keeps those of the last request until the end product, the courses or
        // the event changes.
        // request: the request.
        public IReadOnlyList<Colorant> FindPlates(PrintAndExportRequest request)
        {
            EventDB eventDB = controller.GetEventDB();
            object[] source = QueryEvent.EnumerateCourseDesignators(eventDB, request.Courses.CourseIds, request.Courses.VariationChoicesPerCourse, request.Presentation?.HasMapExchangesOnOneMap != true)
                .Cast<object>().Append(request.Route).Append(request.Presentation).Append(eventDB.ChangeNum).ToArray();
            if (keptPlates.Plates == null || !source.SequenceEqual(keptPlates.Source))
                keptPlates = (source, CreateExecutor(request).FindPlates());
            return keptPlates.Plates;
        }

        // Draw the pages of a request for the print preview.
        // request: the request.
        // printingTarget: the target that gets the pages.
        public PrintAndExportResult DrawPreview(PrintAndExportRequest request, IPrintingTarget printingTarget)
        {
            try {
                CreateExecutor(request).DrawPreview(printingTarget);
                return PrintAndExportResult.Completed(Array.Empty<string>());
            }
            catch (Exception e) {
                return PrintAndExportResult.Failed(e);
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
                PrintAndExportResult result = results.LastOrDefault(IsCancelled) ?? await RunAsync(request, writtenFiles);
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
                if ((route.Template.DescribeObstacle(request.Presentation) ?? DescribeMissingMapColorAnswers(request)) is string obstacle)
                    throw new InvalidOperationException(obstacle);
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

        // Did the user cancel a request? The exports that show their progress end then with an error that tells it.
        // result: the result of the request.
        private static bool IsCancelled(PrintAndExportResult result)
        {
            return result.Error?.Message == MiscText.CancelledByUser;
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
                throw new ArgumentException(string.Format("The route {0} draws an end product.", request.Route), nameof(request));
            settings = CompleteSettings(route, request.RouteSettings);
            return route.Template.CreateExecutor(new RequestContext {
                Request = request, Route = route, Settings = settings,
                Controller = controller, SymbolDB = symbolDB, DocumentPrinting = documentPrinting,
            });
        }
    }
}
