// OpenEvent.cs
//
// An event that the tests of the print and export dialog have open: a copy of a test file in a folder of its own, with the
// main window's view model and a controller, the graphics library of the application, and stand-ins for the dialogs, the
// printer and the writer of PDF files.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Map_SkiaStd;
using NUnit.Framework;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using PurplePen.ViewModels;
using SkiaSharp;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// An open event. The test answers the dialogs (Answer), and reads what the stand-in printer printed (Printing) and the files
    /// that the dialog wrote. The user settings are in the folder of the event, and Dispose gives the other tests theirs back.
    /// </summary>
    internal sealed class OpenEvent : IDisposable, IServiceProvider, IDialogService, IApplicationIdleService, IEventDispatcherService
    {
        private const string SettingsFile = "settings.json";
        private static readonly string[] eventFiles = { "GRC.ppen", "GRC-Jan2017.ocd" }, userFiles = { SettingsFile, "MapColorIdentifications.json" };

        private readonly string rootFolder = Path.Combine(Path.GetTempPath(), "PurplePenViewModels.Tests-" + Guid.NewGuid().ToString("N"));
        private readonly UserSettings? otherSettings = UserSettings.Current;
        private readonly string otherSettingsPath = UserSettings.SettingsPath;
        private readonly ITextMetrics otherTextMetrics;
        private readonly Dictionary<Type, object> services;

        // printing: the printing of the platform, or null for a platform that has none.
        private OpenEvent(StandInPrinting? printing)
        {
            Printing = printing;
            Folder = Directory.CreateDirectory(Path.Combine(rootFolder, "Event")).FullName;
            services = new Dictionary<Type, object> {
                { typeof(IDialogService), this },
                { typeof(IApplicationIdleService), this },
                { typeof(IEventDispatcherService), this },
                { typeof(IGraphicsBitmapLoader), new SkiaBitmapGraphicsLoader() },
                { typeof(IBitmapGraphicsTargetProvider), new SkiaBitmapGraphicsTargetProvider() },
                { typeof(IFontLoader), SkiaFontLoader.Instance },
                { typeof(ITextMetrics), new Skia_TextMetrics() },
                { typeof(IPathGeometry), new Skia_PathGeometry() },
                { typeof(IFontSubsetProvider), new SkiaFontSubsetProvider() },
                { typeof(IFileLoaderProvider), new SkiaFileLoaderProvider() },
            };
            Services.RegisterServiceProvider(this);
            otherTextMetrics = MapUtil.TextMetricsProvider;
            MapUtil.TextMetricsProvider = Services.TextMetricsProvider;
            RestartUserSettings();
            ViewModel = new MainWindowViewModel();
            Controller = new Controller(ViewModel);
        }

        /// <summary>
        /// Opens a copy of the event of the test files that has two plain courses, one with a map exchange and one with
        /// variations, on an OCAD map with real world coordinates.
        /// </summary>
        /// <param name="printing">The printing of the platform, or null for a platform that has none.</param>
        public static async Task<OpenEvent> OpenAsync(StandInPrinting? printing = null)
        {
            OpenEvent openEvent = new OpenEvent(printing);
            try {
                foreach (string file in eventFiles)
                    File.Copy(Path.Combine(FindSources(), "TestFiles", "bitmapcreate", file), Path.Combine(openEvent.Folder, file));

                Assert.That(await openEvent.Controller.LoadInitialFile(Path.Combine(openEvent.Folder, "GRC.ppen"), false), Is.True);
                Assert.That(openEvent.Messages, Is.Empty);
                Assert.That(openEvent.Controller.MapDisplay.MapType, Is.EqualTo(MapType.OCAD));
                openEvent.ViewModel.UpdateStateOnIdle();
                return openEvent;
            }
            catch {
                openEvent.Dispose();
                throw;
            }
        }

        /// <summary>The folder of the event. The folder above it belongs to the test too, for the files that go there.</summary>
        public string Folder { get; }

        /// <summary>The printing of the platform, or null.</summary>
        public StandInPrinting? Printing { get; set; }

        /// <summary>The writer of PDF files, at first the stand-in.</summary>
        public IPdfWriter PdfWriter { get; set; } = new StandInPdfWriter();

        /// <summary>The view model of the main window.</summary>
        public MainWindowViewModel ViewModel { get; }

        /// <summary>The controller, which the view model drives.</summary>
        public Controller Controller { get; }

        /// <summary>Answers a dialog: may change its view model, and returns whether the user accepts it. Without an answer, the user cancels.</summary>
        public Func<object, Task<bool>>? Answer { get; set; }

        /// <summary>The messages of the dialogs that only tell something.</summary>
        public List<string> Messages { get; } = new List<string>();

        /// <summary>The view models of the dialogs that do not wait for the user, in the order in which they were shown.</summary>
        public List<object> OwnedDialogs { get; } = new List<object>();

        /// <summary>The end products of the user settings.</summary>
        public static MapPresentations Presentations => MapPresentations.ReadFrom(UserSettings.Current);

        /// <summary>The presets of the user settings.</summary>
        public static PrintAndExportPresets Presets => PrintAndExportPresets.ReadFrom(UserSettings.Current);

        /// <summary>Saves an end product into the user settings.</summary>
        /// <param name="presentation">The end product.</param>
        public static void Save(MapPresentation presentation)
        {
            MapPresentations presentations = Presentations;
            presentations.Save(presentation);
            presentations.WriteTo(UserSettings.Current);
        }

        /// <summary>Shows an end product in the map view, for the target device of the user settings.</summary>
        /// <param name="presentation">The end product.</param>
        public void Show(MapPresentation presentation)
        {
            Controller.ShowPresentation(presentation, DeviceProfiles.ReadTargetDevice());
        }

        /// <summary>
        /// Identifies each palette color of the map, as the user who confirms the suggestions. One without a suggestion is an own color.
        /// </summary>
        public void IdentifyMapColors()
        {
            Controller.SetMapColorIdentification(new MapColorIdentification(Controller.GetMapColorsToIdentify().Select(color => KeyValuePair.Create(color.Key, color.Suggestion?.Answer ?? MapColorAnswer.OwnColor))));
        }

        /// <summary>
        /// Changes the map of the event, gives the answers for its palette colors, and gives Course 1 a square page without margins on it.
        /// </summary>
        /// <param name="path">The path of the map.</param>
        /// <param name="identification">The answers.</param>
        /// <param name="sideInHundredths">The side of the page, in hundredths of an inch.</param>
        public void OpenMap(string path, MapColorIdentification identification, int sideInHundredths = 600)
        {
            Controller.ChangeMapFile(MapType.OCAD, path, 10000, 0);
            Controller.SetMapColorIdentification(identification);

            CourseDesignator course = new CourseDesignator(FindCourse("Course 1"));
            RectangleF area = Controller.GetCurrentPrintAreaRectangle(course);
            float side = sideInHundredths * 0.254F;
            Controller.GetUndoMgr().BeginCommand(1, "Set the page");
            ChangeEvent.ChangePrintArea(Controller.GetEventDB(), course, false,
                new PrintArea(false, true, new RectangleF(area.Left + (area.Width - side) / 2, area.Top + (area.Height - side) / 2, side, side)) { pageWidth = sideInHundredths, pageHeight = sideInHundredths, pageMargins = 0, pageLandscape = false });
            Controller.GetUndoMgr().EndCommand(1);
        }

        /// <summary>
        /// Selects an end product in the submenu End Product, and returns the map display of the map view, which draws it at full intensity, in
        /// high quality and without the outline of the print area.
        /// </summary>
        /// <param name="presentation">The end product.</param>
        public MapDisplay ShowWholeMap(MapPresentation presentation)
        {
            ViewModel.SelectEndProductCommand.Execute(presentation);
            ViewModel.UpdateStateOnIdle();
            MapDisplay shown = ViewModel.MapDisplay!;
            shown.MapIntensity = 1;
            shown.AntiAlias = true;
            shown.SetPrintArea(null);
            return shown;
        }

        /// <summary>
        /// Opens the print and export dialog with the end products, the last choices and the presets of the user settings. It takes the end
        /// product that the map view shows.
        /// </summary>
        /// <param name="start">The start, or null for the last use.</param>
        /// <param name="eventChoices">The last choices for the event, or null for none.</param>
        /// <param name="confirmMapAsync">Answers the question about the objects of the map that are not drawn, or null for no question.</param>
        public PrintAndExportDialogViewModel OpenDialog(PrintAndExportStart? start, PrintAndExportEventChoices? eventChoices = null, Func<Task<bool>>? confirmMapAsync = null)
        {
            return new PrintAndExportDialogViewModel(Controller, new SymbolDB(Util.GetFileInAppDirectory("symbols.xml")), Printing, Presentations,
                                                     PrintAndExportMemory.ReadFrom(UserSettings.Current), Presets, eventChoices, start) {
                ConfirmMapAsync = confirmMapAsync,
                IdentifyMapColorsAsync = () => ViewModel.IdentifyMapColorsCommand.ExecuteAsync(null),
            };
        }

        /// <summary>Finds a course by its name.</summary>
        /// <param name="name">The name.</param>
        public Id<Course> FindCourse(string name)
        {
            EventDB eventDB = Controller.GetEventDB();
            return eventDB.AllCourseIds.Single(id => eventDB.GetCourse(id).name == name);
        }

        /// <summary>Reads the user settings from their file again, as the application does when it starts.</summary>
        public void RestartUserSettings()
        {
            InitializeUserSettings(Path.Combine(Folder, SettingsFile));
        }

        /// <summary>Deletes the files and the folders that the tests have written beside the event, and beside its folder.</summary>
        public void DeleteWrittenFiles()
        {
            foreach (string file in Directory.GetFiles(Folder).Where(file => !eventFiles.Contains(Path.GetFileName(file))))
                File.Delete(file);
            foreach (string folder in Directory.GetDirectories(Folder).Concat(Directory.GetDirectories(rootFolder).Where(folder => folder != Folder)))
                Directory.Delete(folder, true);
        }

        /// <summary>
        /// Lists the files that the tests have written beside the event and beside its folder, by their paths from the folder of the event. The
        /// user settings and the memory of the map colors are not among them.
        /// </summary>
        public string[] ListWrittenFiles()
        {
            return Directory.GetFiles(rootFolder, "*", SearchOption.AllDirectories).Select(file => Path.GetRelativePath(Folder, file).Replace('\\', '/'))
                .Where(file => !eventFiles.Contains(file) && !userFiles.Contains(file)).Order(StringComparer.Ordinal).ToArray();
        }

        /// <summary>Creates the core of the prints and the exports for the event.</summary>
        public PrintAndExportRunner CreateRunner()
        {
            return new PrintAndExportRunner(Controller, new SymbolDB(Util.GetFileInAppDirectory("symbols.xml")), Printing);
        }

        /// <summary>Creates a request of one course.</summary>
        /// <param name="route">The identifier of the route.</param>
        /// <param name="presentation">The end product, which a route that draws none leaves out.</param>
        /// <param name="settings">The settings of the route that are not its defaults, or null.</param>
        /// <param name="course">The name of the course.</param>
        /// <param name="content">The content.</param>
        public PrintAndExportRequest CreateRequest(string route, MapPresentation presentation, RouteSettings? settings = null, string course = "Course 1", PrintContent content = PrintContent.Courses)
        {
            PrintRoute printRoute = CreateRunner().FindRoutes(content).Single(candidate => candidate.Id == route);
            return new PrintAndExportRequest {
                Content = content,
                Courses = CourseSelection.Of(Controller.GetEventDB(), new[] { FindCourse(course) }),
                Presentation = printRoute.Template.DrawsPresentation ? presentation : null,
                Destination = printRoute.Destination.Id,
                Route = route,
                RouteSettings = settings ?? new RouteSettings(),
                CanOverwriteFiles = true,
            };
        }

        /// <summary>Runs a request, which completes, and returns its files.</summary>
        /// <param name="request">The request.</param>
        public async Task<IReadOnlyList<string>> RunAsync(PrintAndExportRequest request)
        {
            PrintAndExportResult result = await CreateRunner().RunAsync(request);
            Assert.That(result.Error, Is.Null);
            return result.Files;
        }

        /// <summary>Draws the only page of the preview of a request, as the preview dialog shows it, and returns its pixels.</summary>
        /// <param name="request">The request.</param>
        public SKColor[] DrawPreview(PrintAndExportRequest request)
        {
            using RecordingPrintTarget recording = new RecordingPrintTarget();
            PrintAndExportRunner runner = CreateRunner();
            Assert.That(runner.DrawPreview(request, recording).Error, Is.Null);
            return OutputColors.DrawPreview(recording, runner.FindColorConverter(request));
        }

        /// <summary>Finds the folder of the sources, which has the folders of the projects and of the test files.</summary>
        public static string FindSources()
        {
            DirectoryInfo? folder = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, "TestFiles")))
                folder = folder.Parent;
            return folder?.FullName ?? throw new DirectoryNotFoundException("The sources are not above the folder of the tests.");
        }

        /// <summary>Closes the event, and deletes its folder.</summary>
        public void Dispose()
        {
            Controller.Dispose();
            MapUtil.TextMetricsProvider = otherTextMetrics;
            if (otherSettingsPath != null)
                InitializeUserSettings(otherSettingsPath);
            UserSettings.Current = otherSettings!;
            Directory.Delete(rootFolder, true);
        }

        private static void InitializeUserSettings(string path)
        {
            UserSettings.Current = null!;
            UserSettings.Initialize(path);
        }

        // ===== The services =====

        object? IServiceProvider.GetService(Type serviceType)
        {
            if (serviceType == typeof(IDocumentPrinting))
                return Printing;
            return (serviceType == typeof(IPdfWriter)) ? PdfWriter : services.GetValueOrDefault(serviceType);
        }

        Task<bool> IDialogService.ShowDialogAsync<TViewModel>(TViewModel viewModel)
        {
            if (viewModel is MessageBoxDialogViewModel message)
                Messages.Add(message.Message);
            return Answer?.Invoke(viewModel) ?? Task.FromResult(false);
        }

        INonModalDialog<TViewModel> IDialogService.ShowOwnedDialog<TViewModel>(TViewModel viewModel, bool disableOwner)
        {
            OwnedDialogs.Add(viewModel);
            return new OwnedDialog<TViewModel>(viewModel);
        }

        // The test updates the view model itself.
        void IApplicationIdleService.QueueIdleEvent()
        {
        }

        void IEventDispatcherService.PostMessage(Action action)
        {
            action();
        }

        void IEventDispatcherService.ProcessPendingMessages()
        {
        }

        // A dialog that is open until it is closed, as the one of the progress.
        private sealed class OwnedDialog<TViewModel> : INonModalDialog<TViewModel> where TViewModel : class
        {
            private readonly TaskCompletionSource closed = new TaskCompletionSource();

            public OwnedDialog(TViewModel viewModel)
            {
                ViewModel = viewModel;
            }

            public TViewModel ViewModel { get; }
            public Task ClosedTask => closed.Task;
            public bool ClosedProgrammatically { get; private set; }

            public void Close()
            {
                ClosedProgrammatically = closed.TrySetResult() || ClosedProgrammatically;
            }
        }
    }
}
