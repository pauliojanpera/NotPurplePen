// OpenEvent.cs
//
// An event that the tests of the print and export dialog have open: a copy of a test file in a folder of its own, with the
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

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// An open event. The test answers the dialogs (Answer), and reads what the stand-in printer printed (Printing) and the files
    /// that the dialog wrote. The user settings are in the folder of the event, and Dispose gives the other tests theirs back.
    /// </summary>
    internal sealed class OpenEvent : IDisposable, IServiceProvider, IDialogService, IApplicationIdleService, IEventDispatcherService
    {
        private static readonly string[] eventFiles = { "GRC.ppen", "GRC-Jan2017.ocd" };

        private readonly UserSettings? otherSettings = UserSettings.Current;
        private readonly string otherSettingsPath = UserSettings.SettingsPath;
        private readonly ITextMetrics otherTextMetrics;
        private readonly Dictionary<Type, object> services;

        // printing: the printing of the platform, or null for a platform that has none.
        private OpenEvent(StandInPrinting? printing)
        {
            Printing = printing;
            Folder = Path.Combine(Path.GetTempPath(), "PurplePenViewModels.Tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Folder);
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

        /// <summary>The folder of the event.</summary>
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
            InitializeUserSettings(Path.Combine(Folder, "settings.json"));
        }

        /// <summary>Deletes the files and the folders that the tests have written beside the event.</summary>
        public void DeleteWrittenFiles()
        {
            foreach (string file in Directory.GetFiles(Folder).Where(file => !eventFiles.Contains(Path.GetFileName(file))))
                File.Delete(file);
            foreach (string folder in Directory.GetDirectories(Folder))
                Directory.Delete(folder, true);
        }

        /// <summary>Creates the core of the prints and the exports for the event.</summary>
        public PrintAndExportRunner CreateRunner()
        {
            return new PrintAndExportRunner(Controller, new SymbolDB(Util.GetFileInAppDirectory("symbols.xml")), Printing);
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
            Directory.Delete(Folder, true);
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
