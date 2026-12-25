using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace PurplePen
{
    using PurplePen.Graphics2D;
    using PurplePen.MapModel;

    // What the executor of a request needs: the request, its route, and the open event.
    internal sealed class RequestContext
    {
        public PrintAndExportRequest Request { get; init; }
        public PrintRoute Route { get; init; }
        public RouteSettings Settings { get; init; }            // The settings of the request, complete for the route.
        public Controller Controller { get; init; }
        public SymbolDB SymbolDB { get; init; }
        public IDocumentPrinting DocumentPrinting { get; init; }
    }

    // Runs a request with the class that prints or exports its content on its route. An executor shows nothing: it throws an
    // exception when it fails.
    internal abstract class RequestExecutor
    {
        private readonly RequestContext context;

        protected RequestExecutor(RequestContext context)
        {
            this.context = context;
        }

        protected PrintAndExportRequest Request { get { return context.Request; } }
        protected ContentSettings ContentSettings { get { return context.Request.ContentSettings; } }

        // The presentation of a route that draws one, and how the courses go onto its pages. The pages of a PDF map always have the size
        // of the map, so they are not divided.
        protected MapPresentation Presentation { get { return context.Request.Presentation; } }
        protected CoursePageChoices PageChoices {
            get {
                return new CoursePageChoices {
                    HasMapExchangesOnOneMap = ContentSettings.HasMapExchangesOnOneMap,
                    CropsLargePrintArea = Settings.CropsLargePrintArea != false || Controller.MapType == MapType.PDF,
                    TurnsWidePage = Settings.TurnsWidePage == true,
                };
            }
        }

        protected CourseSelection Courses { get { return context.Request.Courses; } }
        protected PrintRoute Route { get { return context.Route; } }
        protected RouteSettings Settings { get { return context.Settings; } }
        protected Controller Controller { get { return context.Controller; } }
        protected EventDB EventDB { get { return context.Controller.GetEventDB(); } }
        protected SymbolDB SymbolDB { get { return context.SymbolDB; } }
        protected IDocumentPrinting DocumentPrinting { get { return context.DocumentPrinting; } }
        protected CourseAppearance CourseAppearance { get { return context.Controller.GetCourseAppearance(); } }

        // The settings that the class of the route gets.
        internal abstract object ClassSettings { get; }

        // The files that the request would overwrite.
        public virtual List<string> FindExistingFiles()
        {
            return new List<string>();
        }

        // The obstacles of the request, and the notes on its result.
        public virtual IEnumerable<PrintAndExportFinding> Check()
        {
            return Enumerable.Empty<PrintAndExportFinding>();
        }

        // Gives the RGB values of the colors in the output, and in its preview.
        protected virtual IColorConverter ColorConverter {
            get { return new PresentationDrawing(Presentation, DrawingTarget.Raster).ColorConverter; }
        }

        // The preview of the request.
        public virtual RequestPreview CreatePreview()
        {
            throw new NotSupportedException("The route " + Route.Id + " has no preview.");
        }

        // The preview of a request that lays the courses out on paper. It draws the map and the courses as a view shows them, so it
        // needs no more of the event after it is made.
        // target: what the output draws into, which tells how the preview draws.
        protected RequestPreview CreatePreviewOfPaper(DrawingTarget target)
        {
            List<PreviewPage> pages = new List<PreviewPage>();
            CoursePageLayout pageLayout = new CoursePageLayout(EventDB, SymbolDB, Controller, CourseAppearance, PageChoices);
            foreach (CourseDesignator designator in EnumerateCourses()) {
                MapDisplay mapDisplay = CreateMapDisplay(designator, target);
                foreach (CoursePage page in pageLayout.LayoutPages(new[] { designator }))
                    pages.Add(new MapPreviewPage(pages.Count + 1, page.PrintedSize, designator, mapDisplay, page.PrintedRectangle, page.CreateMapToPageTransform()));
            }
            return new RequestPreview(pages, ColorConverter);
        }

        // Create a map display that draws the map and a course in the presentation of the request.
        // designator: the course, or the part of it.
        // target: what the map display draws into.
        private MapDisplay CreateMapDisplay(CourseDesignator designator, DrawingTarget target)
        {
            MapDisplay mapDisplay = Controller.MapDisplay.CloneForOutput(Presentation, target);
            mapDisplay.SetCourse(CourseOutputPages.CreateCourseLayout(EventDB, SymbolDB, mapDisplay, CourseAppearance, designator, Presentation.HasControlDescriptions));
            mapDisplay.SetPrintArea(null);
            return mapDisplay;
        }

        // Print the content, or write its files.
        public virtual Task RunAsync()
        {
            WriteFiles();
            return Task.CompletedTask;
        }

        // Write the files of the request.
        protected virtual void WriteFiles()
        {
            throw new NotSupportedException("The route " + Route.Id + " writes no files.");
        }

        // The folder that the user selects. An event without a map file has the folder of the event file in place of that of the map file.
        private string SelectedFolder {
            get {
                switch (Settings.Folder) {
                    case OutputFolder.MapFile: return Path.GetDirectoryName(Controller.MapFileName ?? Controller.FileName);
                    case OutputFolder.Other: return Settings.OtherFolder;
                    default: return Path.GetDirectoryName(Controller.FileName);
                }
            }
        }

        // The folder of the files: the selected folder, or a subfolder of it.
        public string OutputDirectory {
            get {
                string subfolder = Path.Combine(Settings.Subfolder, Settings.HasEventSubfolder.Value ? NameEventSubfolder(Controller.FileName) : "");
                return (subfolder.Length > 0) ? Path.GetFullPath(Path.Combine(SelectedFolder, subfolder)) : SelectedFolder;
            }
        }

        // The name of the subfolder of an event: the name of its file, without the extension and without a suffix " (...)".
        // eventFile: the event file.
        internal static string NameEventSubfolder(string eventFile)
        {
            string name = Path.GetFileNameWithoutExtension(eventFile);
            int suffix = name.LastIndexOf(" (", StringComparison.Ordinal);
            return (suffix > 0) ? name.Substring(0, suffix) : name;
        }

        // Create the subfolder of the files in the selected folder, which has to exist.
        public void CreateSubfolder()
        {
            if (Route.Destination.Kind == PrintDestinationKind.File && Directory.Exists(SelectedFolder))
                Directory.CreateDirectory(OutputDirectory);
        }

        // The name of the file of a route that writes one, without its extension. An empty name gives the default of the route.
        protected string FileName {
            get {
                return string.IsNullOrWhiteSpace(Settings.FileName) ? Route.Template.CreateDefaultSettings(Controller).FileName
                                                                     : Util.FilterInvalidPathChars(Settings.FileName.Trim());
            }
        }

        // The path of a file in the folder of the files, with the name of the settings.
        // extension: the extension of the file, with its period.
        protected string FilePath(string extension)
        {
            return Path.GetFullPath(Path.Combine(OutputDirectory, FileName + extension));
        }

        // The files among some that exist.
        // paths: the files.
        protected static List<string> SelectExisting(params string[] paths)
        {
            return paths.Where(File.Exists).ToList();
        }

        // The finding that the map has no position in the world, which a GPS format needs, or none.
        protected IEnumerable<PrintAndExportFinding> CheckGeoreference()
        {
            if (!Controller.CanExportGpxOrKml(out string message))
                yield return new PrintAndExportFinding(message, isObstacle: true);
        }

        // The finding that the pages of some courses crop their print areas, which are larger than a page, or none.
        protected IEnumerable<PrintAndExportFinding> CheckCroppedPrintAreas()
        {
            if (!PageChoices.CropsLargePrintArea)
                yield break;

            CoursePageLayout uncroppedLayout = new CoursePageLayout(EventDB, SymbolDB, Controller, CourseAppearance, PageChoices with { CropsLargePrintArea = false });
            string[] croppedCourses = (from designator in EnumeratePrintAreas()
                                       let printArea = Controller.GetCurrentPrintArea(designator)
                                       where !printArea.autoPrintArea && !printArea.restrictToPageSize
                                       let pages = uncroppedLayout.LayoutPages(new[] { designator })
                                       where pages.Count > 1
                                       select pages[0].description).ToArray();
            if (croppedCourses.Length > 0)
                yield return new PrintAndExportFinding(string.Format(MiscText.PrintAreaIsCropped, string.Join(", ", croppedCourses)), isObstacle: false);
        }

        // The courses with their variations, or the parts of them, in the order in which their pages go out.
        private IEnumerable<CourseDesignator> EnumerateCourses()
        {
            return QueryEvent.EnumerateCourseDesignators(EventDB, Courses.CourseIds, Courses.VariationChoicesPerCourse, !ContentSettings.HasMapExchangesOnOneMap);
        }

        // The courses, or the parts of courses, whose print areas the request uses. The variations of a course share its print area.
        protected IEnumerable<CourseDesignator> EnumeratePrintAreas()
        {
            return (from designator in EnumerateCourses()
                    group designator by (designator.CourseId, designator.AllParts ? -1 : designator.Part) into variations
                    select variations.First());
        }
    }

    // An executor whose class gets settings of a type.
    internal abstract class RequestExecutor<TSettings> : RequestExecutor
    {
        protected RequestExecutor(RequestContext context) : base(context)
        {
        }

        internal sealed override object ClassSettings {
            get { return CreateClassSettings(); }
        }

        // The settings for the class of the route, from the request.
        protected abstract TSettings CreateClassSettings();
    }
}
