using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Map_SkiaStd;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using TestingUtils;

namespace Map_Svg.Tests
{
    // Exports events through the application's SVG export, as its command does: the controller loads an event, and
    // CourseSvg writes its files into a folder of their own, by default a file for each course part. The services the application's core draws and
    // measures with are the Skia ones the application registers, with the subsets of the faces the documents embed.
    internal static class CourseExport
    {
        private static readonly object servicesLock = new object();
        private static bool servicesRegistered;

        // Register the services the application's core draws and measures with, once in a run.
        // addServices: adds the services that the tests of a project need besides, or null.
        public static void RegisterServices(Action<IServiceCollection> addServices = null)
        {
            lock (servicesLock) {
                if (servicesRegistered)
                    return;
                ServiceCollection services = new ServiceCollection();
                services.AddSingleton<IGraphicsBitmapLoader, SkiaBitmapGraphicsLoader>();
                services.AddSingleton<IBitmapGraphicsTargetProvider, SkiaBitmapGraphicsTargetProvider>();
                services.AddSingleton<IFontLoader>(SkiaFontLoader.Instance);
                services.AddSingleton<ITextMetrics, Skia_TextMetrics>();
                services.AddSingleton<IFileLoaderProvider, SkiaFileLoaderProvider>();
                services.AddSingleton<IFontSubsetProvider, SkiaFontSubsetProvider>();
                if (addServices != null)
                    addServices(services);
                Services.RegisterServiceProvider(services.BuildServiceProvider());
                servicesRegistered = true;
            }
        }

        // Load an event and export courses of it as SVG files into a folder of their own, and return the folder.
        // eventFile: the event's file, among the application's test files.
        // name: the name of the folder within this run's.
        // mapType: the kind of map the event is drawn on, which must load, or MapType.None for an event without one.
        // courseIds: the courses to export, Id<Course>.None for the page of all controls; none for every course of the
        //            event, in the order the event sorts them, after its page of all controls.
        public static Task<string> ExportAsync(string eventFile, string name, MapType mapType, params Id<Course>[] courseIds)
        {
            return ExportAsync(eventFile, name, mapType, false, courseIds);
        }

        // Load an event and export courses of it as SVG files into a folder of their own, and return the folder.
        // eventFile: the event's file, among the application's test files.
        // name: the name of the folder within this run's.
        // mapType: the kind of map the event is drawn on, which must load, or MapType.None for an event without one.
        // lowerPurpleLayer: whether to draw the course in upper and lower purple, the lower above the map's layer that
        //                   the application chooses by default, whatever the event's appearance says, so that each page
        //                   draws the map in two parts with the course's lower layer between them.
        // courseIds: the courses to export, Id<Course>.None for the page of all controls; none for every course of the
        //            event, in the order the event sorts them, after its page of all controls.
        // fileCreation: which pages go in each file.
        // drawAreaPatternsAndDashesAsSeparateShapes: whether every area pattern is drawn as separate shapes, element by element,
        // and every dashed line dash by dash, rather than as a pattern fill and a dash pattern.
        // compress: whether the files are written gzip-compressed, as .svgz.
        public static async Task<string> ExportAsync(string eventFile, string name, MapType mapType, bool lowerPurpleLayer, Id<Course>[] courseIds,
                                                     CoursePdfSettings.PdfFileCreation fileCreation = CoursePdfSettings.PdfFileCreation.FilePerCoursePart,
                                                     bool drawAreaPatternsAndDashesAsSeparateShapes = false, bool compress = false)
        {
            return Export(await LoadAsync(eventFile, mapType, lowerPurpleLayer), name, courseIds, fileCreation, drawAreaPatternsAndDashesAsSeparateShapes, compress)
                .outputDirectory;
        }

        // Load an event as the application loads it, with its map.
        // eventFile: the event's file, among the application's test files.
        // mapType: the kind of map the event is drawn on, which must load, or MapType.None for an event without one.
        // lowerPurpleLayer: whether to draw the course in upper and lower purple, the lower above the map's layer that
        //                   the application chooses by default, whatever the event's appearance says, so that each page
        //                   draws the map in two parts with the course's lower layer between them.
        public static async Task<LoadedEvent> LoadAsync(string eventFile, MapType mapType, bool lowerPurpleLayer)
        {
            RegisterServices();
            RecordingUserInterface ui = new RecordingUserInterface();
            Controller controller = new Controller(ui);
            Assert.IsTrue(await controller.LoadInitialFile(ApplicationTestFile(eventFile), false), "loads: " + string.Join(" ", ui.Messages));
            Assert.AreEqual(mapType, controller.MapDisplay.MapType, "the map loads: " + controller.MapFileName + " " + string.Join(" ", ui.Messages));
            if (lowerPurpleLayer) {
                CourseAppearance appearance = (CourseAppearance)controller.GetCourseAppearance().Clone();
                appearance.purpleColorBlend = PurpleColorBlend.UpperLowerPurple;
                appearance.mapLayerForLowerPurple = controller.GetDefaultLowerPurpleLayer();
                controller.SetCourseAppearance(appearance);
            }
            if (controller.LowerPurpleMapLayer != null)
                controller.MapDisplay.LowerPurpleMapLayer = controller.LowerPurpleMapLayer;
            return new LoadedEvent(controller, ui.SymbolDB, ui.Messages);
        }

        // Export courses of a loaded event as SVG files into a folder of their own, and return the settings exported
        // with, whose output directory is the folder.
        // loadedEvent: the event.
        // name: the name of the folder within this run's.
        // courseIds: the courses to export, Id<Course>.None for the page of all controls; none for every course of the
        //            event, in the order the event sorts them, after its page of all controls.
        // fileCreation: which pages go in each file.
        // drawAreaPatternsAndDashesAsSeparateShapes: whether every area pattern is drawn as separate shapes, element by element,
        // and every dashed line dash by dash, rather than as a pattern fill and a dash pattern.
        // compress: whether the files are written gzip-compressed, as .svgz.
        // turnsWidePage: whether a page that is wider than it is tall is turned to portrait.
        public static CourseSvgSettings Export(LoadedEvent loadedEvent, string name, Id<Course>[] courseIds,
                                               CoursePdfSettings.PdfFileCreation fileCreation = CoursePdfSettings.PdfFileCreation.FilePerCoursePart,
                                               bool drawAreaPatternsAndDashesAsSeparateShapes = false, bool compress = false, bool turnsWidePage = false)
        {
            string directory = Path.Combine(Path.GetTempPath(), "svg-export-tests-" + Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture), name);
            if (Directory.Exists(directory))
                Directory.Delete(directory, true);
            Directory.CreateDirectory(directory);

            if (courseIds.Length == 0)
                courseIds = new Id<Course>[] { Id<Course>.None }.Concat(QueryEvent.SortedCourseIds(loadedEvent.Controller.GetEventDB(), true)).ToArray();

            CourseSvgSettings settings = new CourseSvgSettings {
                outputDirectory = directory, CourseIds = courseIds, AllCourses = false, ShowProgressDialog = false, Presentation = MapPresentation.ProcessTones,
                PageChoices = new CoursePageChoices { CropsLargePrintArea = false, TurnsWidePage = turnsWidePage },
                FileCreation = fileCreation, DrawAreaPatternsAndDashesAsSeparateShapes = drawAreaPatternsAndDashesAsSeparateShapes, Compress = compress,
            };
            Controller controller = loadedEvent.Controller;
            new CourseSvg(controller.GetEventDB(), loadedEvent.SymbolDB, controller, controller.MapDisplay, settings, controller.GetCourseAppearance()).CreateSvgs();
            return settings;
        }

        // The names of the SVG files in a folder, in ordinal order.
        // directory: the folder.
        public static string[] SvgFilesIn(string directory)
        {
            return Directory.GetFiles(directory, "*.svg").Select(Path.GetFileName).OrderBy(file => file, StringComparer.Ordinal).ToArray();
        }

        // The path of one of the application's test files, in src/TestFiles, beside the folder of MapModel's own, which
        // TestUtil finds.
        // name: the file's path within the folder, its parts separated by slashes.
        public static string ApplicationTestFile(string name)
        {
            string mapModelFolder = Path.GetDirectoryName(TestUtil.GetTestFileDirectory());
            return Path.GetFullPath(Path.Combine(mapModelFolder, "..", "TestFiles", name.Replace('/', Path.DirectorySeparatorChar)));
        }

        // An event a controller has loaded, with what exporting and drawing its pages needs besides the controller.
        internal sealed class LoadedEvent
        {
            // The controller that loaded the event.
            public readonly Controller Controller;

            // The controller's symbols of the control descriptions.
            public readonly SymbolDB SymbolDB;

            // The messages the controller has shown.
            public readonly List<string> Messages;

            // Create a loaded event.
            // controller: the controller that loaded the event.
            // symbolDB: the controller's symbols of the control descriptions.
            // messages: the messages the controller shows, as it shows them.
            public LoadedEvent(Controller controller, SymbolDB symbolDB, List<string> messages)
            {
                Controller = controller;
                SymbolDB = symbolDB;
                Messages = messages;
            }
        }

        // The user interface of a controller the tests drive, which records every message and answers every question
        // with its default.
        private sealed class RecordingUserInterface : IUserInterface
        {
            // The messages shown.
            public readonly List<string> Messages = new List<string>();

            // The controller's symbols of the control descriptions, which it hands its user interface.
            public SymbolDB SymbolDB { get; private set; }

            public void Initialize(Controller controller, SymbolDB symbolDB) { SymbolDB = symbolDB; }
            public void QueueIdleEvent() { }
            public void PostDelayedAction(Action action) { action(); }
            public bool GetCurrentLocation(out PointF location, out float pixelSize) { location = PointF.Empty; pixelSize = 0.1F; return false; }
            public Task ErrorMessage(string message) { Messages.Add(message); return Task.CompletedTask; }
            public Task WarningMessage(string message) { Messages.Add(message); return Task.CompletedTask; }
            public Task InfoMessage(string message) { Messages.Add(message); return Task.CompletedTask; }
            public Task<bool> OKCancelMessage(string message, bool okDefault) { Messages.Add(message); return Task.FromResult(okDefault); }
            public Task<bool> YesNoQuestion(string message, bool yesDefault) { Messages.Add(message); return Task.FromResult(yesDefault); }
            public Task<YesNoCancel> YesNoCancelQuestion(string message, bool yesDefault) { Messages.Add(message); return Task.FromResult(yesDefault ? YesNoCancel.Yes : YesNoCancel.No); }
            public Task<YesNoCancel> MovingSharedControl(string controlCode, string otherCourses) { return Task.FromResult(YesNoCancel.Cancel); }
            public Task<bool> FindMissingMapFile(string missingMapFile) { Messages.Add("missing map " + missingMapFile); return Task.FromResult(false); }
            public void ShowTopologyView() { }
            public void ShowProgressDialog(bool knownDuration, Action onCancelPressed = null) { }
            public bool UpdateProgressDialog(string info, double fractionDone) { return false; }
            public void EndProgressDialog() { }
        }
    }
}
