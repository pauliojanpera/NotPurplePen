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
        public EventFolders Folders { get; init; }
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

        // The courses. The map alone goes out once, as the map of all the controls: with their print area and their scale.
        protected CourseSelection Courses {
            get { return (Request.Content == PrintContent.Map) ? CourseSelection.Of(EventDB, new[] { Id<Course>.None }) : Request.Courses; }
        }

        // The division of the courses into files. The map alone is in one file, which has the name of the event.
        protected CoursePdfSettings.PdfFileCreation FileDivision {
            get { return Route.FindFileDivision(Request.Content, Settings) ?? CoursePdfSettings.PdfFileCreation.SingleFile; }
        }

        protected PrintRoute Route { get { return context.Route; } }
        protected RouteSettings Settings { get { return context.Settings; } }
        protected Controller Controller { get { return context.Controller; } }
        protected EventDB EventDB { get { return context.Controller.GetEventDB(); } }
        protected SymbolDB SymbolDB { get { return context.SymbolDB; } }
        protected IDocumentPrinting DocumentPrinting { get { return context.DocumentPrinting; } }
        protected CourseAppearance CourseAppearance { get { return context.Controller.GetCourseAppearance(); } }

        // The settings that the class of the route gets.
        internal abstract object ClassSettings { get; }

        // The files that the request writes, in the order in which it writes them.
        public virtual List<string> FindFiles()
        {
            return new List<string>();
        }

        // The files of the request that exist. The request overwrites them.
        public List<string> FindExistingFiles()
        {
            return FindFiles().FindAll(File.Exists);
        }

        // The obstacles of the request, and the notes on its result.
        public virtual IEnumerable<PrintAndExportFinding> Check()
        {
            return Enumerable.Empty<PrintAndExportFinding>();
        }

        // The target device of the settings, or null when its device profile is missing.
        protected DeviceProfile TargetDevice {
            get { return DeviceProfiles.Find(Settings.TargetDevice); }
        }

        // The device whose dots the proof has on its paper, or null when the output is not seen on what a printer prints.
        protected DeviceProfile DeviceOfProof {
            get { return (Request.PresentationDevice == PresentationDevice.Printer) ? TargetDevice ?? DeviceProfile.Default : null; }
        }

        // Gives the RGB values of the colors in the output, and in its preview.
        protected virtual IColorConverter ColorConverter {
            get { return new PresentationDrawing(Presentation, DrawingTarget.Raster).ColorConverter; }
        }

        // The preview of the request.
        public virtual RequestPreview CreatePreview()
        {
            throw new NotSupportedException("The format " + Route.Format + " has no preview.");
        }

        // The preview of a request that lays the courses out on paper. It draws the map and the courses as a view shows them, so it
        // needs no more of the event after it is made. The dots of the device are only in the preview.
        // target: what the output draws into, which tells how the preview draws.
        protected RequestPreview CreatePreviewOfPaper(DrawingTarget target)
        {
            List<PreviewPage> pages = new List<PreviewPage>();
            CoursePageLayout pageLayout = new CoursePageLayout(EventDB, SymbolDB, Controller, CourseAppearance, PageChoices);
            MapDisplay mapDisplay = Controller.MapDisplay.CloneForOutput(Presentation, target);
            DeviceProfile printer = DeviceOfProof;
            foreach (CourseDesignator designator in EnumerateCourses()) {
                MapDisplay mapDisplayOfCourse = CourseOutputPages.CloneWithCourse(EventDB, SymbolDB, mapDisplay, CourseAppearance, designator);
                foreach (CoursePage page in pageLayout.LayoutPages(new[] { designator })) {
                    MapDisplay proof = mapDisplayOfCourse.Clone();
                    proof.Drawing = PresentationDrawing.OfProof(Presentation, target, (printer != null) ? new ScreenedView(printer, page.mapRectangle, page.scaleRatio) { IsTurned = page.isTurned } : null);
                    pages.Add(new MapPreviewPage(pages.Count + 1, page.PrintedSize, designator, proof, page.PrintedRectangle, page.CreateMapToPageTransform(), PdfPrintTarget.PdfDpi));
                }
            }
            return new RequestPreview(pages, ColorConverter);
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
            throw new NotSupportedException("The format " + Route.Format + " writes no files.");
        }

        // The absolute path of the folder of the files.
        protected string OutputDirectory {
            get { return context.Folders.Find(Settings.OutputFolder); }
        }

        // Create the folder of the files when it does not exist.
        public void CreateOutputDirectory()
        {
            if (Settings.OutputFolder != null)
                Directory.CreateDirectory(OutputDirectory);
        }

        // The name of the file of a route that writes one, without its extension. An empty name gives the default of the route.
        protected string FileName {
            get {
                return Util.FilterInvalidPathChars(string.IsNullOrWhiteSpace(Settings.FileName) ? Route.CreateDefaultSettings(Controller).FileName : Settings.FileName.Trim());
            }
        }

        // The path of a file in the folder of the files, with the name of the settings.
        // extension: the extension of the file, with its period.
        protected string FilePath(string extension)
        {
            return Path.GetFullPath(Path.Combine(OutputDirectory, FileName + extension));
        }

        // The finding that the map has no position in the world, which a GPS format needs, or none.
        protected IEnumerable<PrintAndExportFinding> CheckGeoreference()
        {
            if (!Controller.CanExportGpxOrKml(out string message))
                yield return new PrintAndExportFinding(message, isObstacle: true) { Question = RecipeQuestion.Format };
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
