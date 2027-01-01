// OpenEvent.cs
//
// An event that the tests of the prints and the exports have open: a copy of a test file in a folder of its own, with the
// main window's view model and a controller, the graphics library of the application, and stand-ins for the dialogs, the
// printer and the writer of PDF files.

using System;
using System.Collections.Generic;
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
    /// that the run wrote. The user settings are in the folder of the event, and Dispose gives the other tests theirs back.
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

        /// <summary>Whether the user closes a dialog that does not wait for the user, as with Cancel in the dialog of the progress.</summary>
        public bool UserClosesOwnedDialogs { get; set; }

        /// <summary>The recipes of the user settings.</summary>
        public static Recipes Recipes => Recipes.ReadFrom(UserSettings.Current);

        /// <summary>Finds the look of a preset recipe, or that of the default view.</summary>
        /// <param name="id">The identifier of the recipe, or "display".</param>
        public static MapPresentation FindLook(string id)
        {
            return (id == "display") ? MapPresentation.Display : Recipes.FindPreset(id).Look;
        }

        /// <summary>Shows a presentation in the map view, for the default device.</summary>
        /// <param name="presentation">The presentation.</param>
        public void Show(MapPresentation presentation)
        {
            Controller.ShowPresentation(presentation, DeviceProfile.Default);
        }

        /// <summary>Selects a recipe that has a look in the main window, which then shows the look. It makes files in the first format that takes the look.</summary>
        /// <param name="look">The look.</param>
        /// <param name="targetDevice">The file of the target device, or null for the default device.</param>
        public void SelectRecipeOf(MapPresentation look, string? targetDevice = null)
        {
            ViewModel.SelectRecipeCommand.Execute(new Recipe {
                Name = "Look", Look = look, Content = ContentOf(look), Connection = DeviceConnection.File, Format = (look.Rasterizer == PresentationRasterizer.NotPurplePen) ? PrintFormat.SeparatedTiff : PrintFormat.Pdf,
                RouteSettings = new RouteSettings { TargetDevice = targetDevice },
            }.WithDevice());
            ViewModel.UpdateStateOnIdle();
        }

        /// <summary>
        /// Opens the settings window with the button of the step Destination of the recipe panel, edits the devices there and accepts the window.
        /// </summary>
        /// <param name="edit">Edits the devices.</param>
        public async Task EditDevicesAsync(Action<TargetDeviceSettingsViewModel> edit)
        {
            Answer = dialog => {
                edit(((SettingsDialogViewModel)dialog).Sections.OfType<TargetDeviceSettingsViewModel>().Single());
                return Task.FromResult(true);
            };
            await ViewModel.RecipePanel.DestinationTab.TargetDevice.EditDevicesCommand.ExecuteAsync(null);
        }

        /// <summary>
        /// Identifies each palette color of the map, as the user who confirms the suggestions. One without a suggestion is an own color.
        /// </summary>
        public void IdentifyMapColors()
        {
            Controller.SetMapColorIdentification(new MapColorIdentification(Controller.GetMapColorsToIdentify().Select(color => KeyValuePair.Create(color.Key, color.Suggestion?.Answer ?? MapColorAnswer.OwnColor))));
        }

        /// <summary>Opens the recipe panel by a command of the File menu that prints or exports.</summary>
        /// <param name="start">The content and the formats of the command.</param>
        public RecipePanelViewModel OpenPanel(PrintAndExportStart start)
        {
            ViewModel.PrintAndExportCommand.Execute(start);
            return ViewModel.RecipePanel;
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

        /// <summary>The content of a look: the courses, the map or both.</summary>
        /// <param name="look">The look.</param>
        public static PrintContent ContentOf(MapPresentation look)
        {
            return PrintContentParts.Find(look.HasCourses, look.HasMap)!.Value;
        }

        /// <summary>Creates a request of one course.</summary>
        /// <param name="format">The format.</param>
        /// <param name="presentation">The presentation, which a route that draws none leaves out.</param>
        /// <param name="settings">The settings of the route that are not its defaults, or null.</param>
        /// <param name="course">The name of the course.</param>
        /// <param name="content">The content, or null for that of the presentation.</param>
        /// <param name="contentSettings">The settings of the content that are not its defaults, or null.</param>
        /// <param name="device">The presentation device, or null for the first one that goes with the other values.</param>
        public PrintAndExportRequest CreateRequest(PrintFormat format, MapPresentation presentation, RouteSettings? settings = null, string course = "Course 1", PrintContent? content = null, ContentSettings? contentSettings = null,
                                                   PresentationDevice? device = null)
        {
            DeviceConnection connection = RecipePanelOptions.ConnectionOf(format);
            PrintContent contentOfRequest = content ?? ContentOf(presentation);
            return new PrintAndExportRequest {
                Content = contentOfRequest,
                ContentSettings = contentSettings ?? new ContentSettings(),
                Courses = CourseSelection.Of(Controller.GetEventDB(), new[] { FindCourse(course) }),
                Presentation = PrintRoute.Find(contentOfRequest, connection, format).DrawsPresentation ? presentation : null,
                PresentationDevice = device ?? RecipePanelOptions.DeviceOf(contentOfRequest, format, presentation),
                Connection = connection,
                Format = format,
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

        /// <summary>Draws the only page of the preview of a request, as the page view shows it, and returns its pixels.</summary>
        /// <param name="request">The request.</param>
        public SKColor[] DrawPreview(PrintAndExportRequest request)
        {
            using RequestPreview preview = CreateRunner().CreatePreview(request);
            Assert.That(preview.Error, Is.Null);
            return OutputColors.DrawPreview(preview);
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
            return new OwnedDialog<TViewModel>(viewModel, UserClosesOwnedDialogs);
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

            public OwnedDialog(TViewModel viewModel, bool isClosedByUser)
            {
                ViewModel = viewModel;
                if (isClosedByUser)
                    closed.SetResult();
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
