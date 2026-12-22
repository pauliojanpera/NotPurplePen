// PrintAndExportDialogViewModel.cs
//
// The dialog that prints and exports the open event. Its tabs ask in order what, where and on which route, and then the
// settings of the route, and its bottom row tells what the route does and runs the request. The dialog is a layer over the
// core of the prints and the exports (PrintAndExportRunner), which it asks for the routes and which runs the request.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The view model of the print and export dialog. It holds the choices, and the tabs show and change them. The route decides
    /// the content and the destination, and each route has its own settings.
    /// </summary>
    public partial class PrintAndExportDialogViewModel : ViewModelBase
    {
        private readonly PrintAndExportRunner runner;
        private readonly PrintAndExportMemory memory;
        private readonly PrintAndExportEventChoices? eventChoices;

        // The choices that the user made since the dialog opened: the last route of each content, the settings of each route, and
        // the courses of each content.
        private readonly Dictionary<PrintContent, PrintRoute> routes = new();
        private readonly Dictionary<PrintRoute, RouteSettings> settings = new();
        private readonly Dictionary<PrintContent, CourseSelection> courses = new();

        /// <summary>
        /// Creates a dialog without an event, for the designer.
        /// </summary>
        public PrintAndExportDialogViewModel()
            : this(null, null, null, new PrintAndExportMemory(), null, PrintAndExportStart.CoursePdf)
        {
        }

        /// <summary>
        /// Creates the dialog of the open event.
        /// </summary>
        /// <param name="controller">The controller, which has the event.</param>
        /// <param name="symbolDB">The symbols of the control descriptions.</param>
        /// <param name="documentPrinting">The printing of the platform, or null when it has none.</param>
        /// <param name="memory">The last choices of the user.</param>
        /// <param name="eventChoices">The last choices for the event.</param>
        /// <param name="start">The content and the destination with which the dialog opens, or null for the last ones of the user.</param>
        public PrintAndExportDialogViewModel(Controller? controller, SymbolDB? symbolDB, IDocumentPrinting? documentPrinting,
                                             PrintAndExportMemory memory, PrintAndExportEventChoices? eventChoices, PrintAndExportStart? start)
        {
            Controller = controller;
            DocumentPrinting = documentPrinting;
            this.memory = memory;
            this.eventChoices = eventChoices;
            runner = new PrintAndExportRunner(controller, symbolDB, documentPrinting);
            ContentSettings = memory.ContentSettings.Clone();

            Tabs = new PrintAndExportTabViewModel[] {
                ContentTab = new PrintContentTabViewModel(this),
                DestinationTab = new PrintDestinationTabViewModel(this),
                RouteTab = new PrintRouteTabViewModel(this),
                ColorTab = new PrintColorTabViewModel(this),
                DepthReductionTab = new PrintDepthReductionTabViewModel(this),
                PageTab = new PrintPageTabViewModel(this),
                JobTab = new PrintJobTabViewModel(this),
                FilesTab = new ExportFilesTabViewModel(this),
                FormatTab = new ExportFormatTabViewModel(this),
            };

            Route = FindFirstRoute(start);
            ShowRoute(isOpening: true);
        }

        /// <summary>The controller, or null in the designer.</summary>
        public Controller? Controller { get; }

        /// <summary>The printing of the platform, or null when it has none.</summary>
        public IDocumentPrinting? DocumentPrinting { get; }

        // ===== What the opener of the dialog gives =====

        /// <summary>Asks the user whether to go on when the map has objects that are not drawn.</summary>
        public Func<Task<bool>>? ConfirmMapAsync { get; init; }

        /// <summary>Shows the dialog of the course appearance, which changes the event.</summary>
        public Func<Task>? CustomizeAppearanceAsync { get; init; }

        /// <summary>Shows the dialog of the color definitions, which changes the event.</summary>
        public Func<Task>? DefineColorsAsync { get; init; }

        // ===== The choices =====

        /// <summary>The route.</summary>
        public PrintRoute Route { get; private set; }

        /// <summary>What is printed or exported.</summary>
        public PrintContent Content => Route.Template.Content;

        /// <summary>The settings of the route.</summary>
        public RouteSettings Settings => settings[Route];

        /// <summary>The choices of the contents.</summary>
        public ContentSettings ContentSettings { get; }

        /// <summary>The courses.</summary>
        public CourseSelection Courses
        {
            get => courses[Content];
            internal set => courses[Content] = value;
        }

        // ===== The tabs =====

        /// <summary>What: the content and its choices.</summary>
        public PrintContentTabViewModel ContentTab { get; }

        /// <summary>Where: the destination.</summary>
        public PrintDestinationTabViewModel DestinationTab { get; }

        /// <summary>The route to the destination.</summary>
        public PrintRouteTabViewModel RouteTab { get; }

        /// <summary>The colors.</summary>
        public PrintColorTabViewModel ColorTab { get; }

        /// <summary>The depth reduction.</summary>
        public PrintDepthReductionTabViewModel DepthReductionTab { get; }

        /// <summary>The pages.</summary>
        public PrintPageTabViewModel PageTab { get; }

        /// <summary>The print job.</summary>
        public PrintJobTabViewModel JobTab { get; }

        /// <summary>The files.</summary>
        public ExportFilesTabViewModel FilesTab { get; }

        /// <summary>The format of the files.</summary>
        public ExportFormatTabViewModel FormatTab { get; }

        /// <summary>All the tabs in their order, also those that have no choices on the route.</summary>
        public IReadOnlyList<PrintAndExportTabViewModel> Tabs { get; }

        /// <summary>The index of the open tab.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(SelectedTab))]
        [NotifyCanExecuteChangedFor(nameof(NextCommand))]
        private int selectedTabIndex;

        /// <summary>The open tab.</summary>
        public PrintAndExportTabViewModel SelectedTab => Tabs[Math.Max(0, SelectedTabIndex)];

        partial void OnSelectedTabIndexChanged(int value)
        {
            SelectedTab.HasUnseenChange = false;
            FilesTab.ShowExistingFiles();
        }

        // ===== The bottom row =====

        /// <summary>What the route does to the pages.</summary>
        [ObservableProperty]
        private IReadOnlyList<TextReference> effects = Array.Empty<TextReference>();

        /// <summary>What the check of the request found.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(RunCommand), nameof(PreviewCommand))]
        private IReadOnlyList<PrintAndExportFinding> findings = Array.Empty<PrintAndExportFinding>();

        /// <summary>Whether the request runs. The dialog takes no choices then.</summary>
        [ObservableProperty]
        private bool isRunning;

        /// <summary>Whether the check found something with which the request would fail.</summary>
        public bool HasObstacle => Findings.Any(finding => finding.IsObstacle);

        /// <summary>The name of the button that runs the request, which names the destination.</summary>
        public TextReference RunName => new TextReference((Route.Destination.Kind == PrintDestinationKind.Printer) ? "PrintCourses_okButton_Text" : "PrintAndExport_exportButton");

        /// <summary>The help topic of the content and the destination, or null when there is none.</summary>
        public string? HelpTopic => (Content, Route.Destination.Kind, Route.Destination.Format) switch {
            (PrintContent.Descriptions, PrintDestinationKind.Printer, _) => "FilePrintDescriptions.htm",
            (PrintContent.Descriptions, _, _) => "FileCreatePdfDescriptions.htm",
            (PrintContent.PunchCards, PrintDestinationKind.Printer, _) => "FilePrintPunchCards.htm",
            (PrintContent.PunchCards, _, _) => "FileCreatePdfPunchCards.htm",
            (_, PrintDestinationKind.Printer, _) => "FilePrintCourses.htm",
            (_, _, PrintFormat.Pdf) => "FileCreatePdfCourses.htm",
            (_, _, PrintFormat.Image or PrintFormat.SeparatedTiff) => "FileCreateImageFiles.htm",
            (_, _, PrintFormat.MapFile) => "FileCreateOcadFiles.htm",
            (_, _, PrintFormat.Gpx) => "GpsCreateGpxFile.htm",
            (_, _, PrintFormat.Kml) => "FileCreateKmlFiles.htm",
            (_, _, PrintFormat.RouteGadget) => "FileCreateRouteGadget.htm",
            _ => null,
        };

        /// <summary>Raised when the request has run and the dialog closes.</summary>
        public event Action? Completed;

        // ===== The selection of the route =====

        /// <summary>
        /// Finds the routes of the content to each destination.
        /// </summary>
        internal IReadOnlyList<PrintRoute> FindRoutes()
        {
            return runner.FindRoutes(Content);
        }

        /// <summary>
        /// Selects a content, with its last route.
        /// </summary>
        /// <param name="content">The content.</param>
        public void SelectContent(PrintContent content)
        {
            SelectRoute(routes.GetValueOrDefault(content) ?? FindLastUsedOrFirst(runner.FindRoutes(content)));
        }

        /// <summary>
        /// Selects a destination of the content, with its last route.
        /// </summary>
        /// <param name="destination">The destination.</param>
        public void SelectDestination(PrintDestination destination)
        {
            SelectRoute(FindLastUsedOrFirst(FindRoutes().Where(route => route.Destination == destination).ToArray()));
        }

        /// <summary>
        /// Selects a route.
        /// </summary>
        /// <param name="route">The route.</param>
        public void SelectRoute(PrintRoute route)
        {
            ContentTab.ReadCourses();
            Route = route;
            ShowRoute(isOpening: false);
        }

        // The route with which the dialog opens: the last one of the user among the routes of the start.
        // start: the start, or null for all the routes.
        private PrintRoute FindFirstRoute(PrintAndExportStart? start)
        {
            if (start == null)
                return FindLastUsedOrFirst(Enum.GetValues<PrintContent>().SelectMany(runner.FindRoutes).ToArray());

            IReadOnlyList<PrintRoute> contentRoutes = runner.FindRoutes(start.Content);
            PrintRoute[] startRoutes = start.SelectRoutes(contentRoutes).ToArray();
            return FindLastUsedOrFirst((startRoutes.Length > 0) ? startRoutes : contentRoutes);
        }

        private PrintRoute FindLastUsedOrFirst(IReadOnlyCollection<PrintRoute> candidates)
        {
            return memory.FindLastUsed(candidates) ?? candidates.First();
        }

        // Shows the route, with its last settings, and the courses of its content.
        // isOpening: whether the dialog opens.
        private void ShowRoute(bool isOpening)
        {
            routes[Content] = Route;
            if (!settings.ContainsKey(Route))
                settings.Add(Route, FindLastSettings());
            if (!courses.ContainsKey(Content))
                courses.Add(Content, FindLastCourses());

            foreach (PrintAndExportTabViewModel tab in Tabs)
                tab.ShowRoute();
            Update(isOpening);
            NextCommand.NotifyCanExecuteChanged();
            OnPropertyChanged(string.Empty);
        }

        // The settings of the last use of the route, completed with its defaults.
        private RouteSettings FindLastSettings()
        {
            if (Controller == null)
                return new RouteSettings();

            RouteSettings lastSettings = memory.FindSettings(Route)?.Clone() ?? new RouteSettings();
            lastSettings.FileName = eventChoices?.FindFileName(Route);
            return runner.CompleteSettings(Route, lastSettings);
        }

        // The courses of the last request on the route, or all the courses.
        private CourseSelection FindLastCourses()
        {
            if (Controller == null)
                return new CourseSelection(Array.Empty<Id<Course>>(), isAllCourses: true);

            return eventChoices?.FindCourses(Route)
                   ?? CourseSelection.AllOf(Controller.GetEventDB(), Route.Template.CourseChoices.HasFlag(CourseChoices.AllControlsAtFirst));
        }

        // ===== The request =====

        /// <summary>
        /// Makes the request of the current choices.
        /// </summary>
        public PrintAndExportRequest CreateRequest()
        {
            ContentTab.ReadCourses();
            return new PrintAndExportRequest {
                Content = Content,
                ContentSettings = ContentSettings.Clone(),
                Courses = Courses,
                Destination = Route.Destination.Id,
                Route = Route.Id,
                RouteSettings = Settings.Clone(),
                ShowsProgress = true,
            };
        }

        /// <summary>
        /// Checks the request, and shows what the check found, what the route does and the summaries of the tabs, after a choice changed.
        /// </summary>
        public void Update()
        {
            Update(isOpening: false);
        }

        private void Update(bool isOpening)
        {
            if (Controller != null)
                Findings = runner.Check(CreateRequest());
            Effects = DescribeEffects().ToArray();
            foreach (PrintAndExportTabViewModel tab in Tabs)
                tab.ShowSummary(isOpening);
            FilesTab.ShowExistingFiles();
        }

        // Tells who draws the pages, who reduces the depth of their colors, in which colors, and how finely.
        private IEnumerable<TextReference> DescribeEffects()
        {
            RouteEffects effects = Route.FindEffects(Settings);
            bool isPrinter = Route.Destination.Kind == PrintDestinationKind.Printer;

            if (effects.Handoff == PrintHandoff.Data) {
                yield return new TextReference("PrintAndExport_effect_Data");
                yield break;
            }

            yield return new TextReference((effects.Handoff != PrintHandoff.Vector) ? "PrintAndExport_effect_ApplicationDraws"
                                           : isPrinter ? "PrintAndExport_effect_PrintingSystemDraws" : "PrintAndExport_effect_ReaderDraws");
            if (effects.Handoff == PrintHandoff.ReducedRaster)
                yield return new TextReference("PrintAndExport_effect_MethodsApply");
            else if (effects.Handoff == PrintHandoff.Raster && isPrinter)
                yield return new TextReference("PrintAndExport_effect_DriverReducesDepth");
            yield return new TextReference("PrintAndExport_effect_" + effects.Colors);
            if (!effects.SamplesPerInch.IsEmpty)
                yield return new TextReference("PrintAndExport_samples", effects.SamplesPerInch.Width, effects.SamplesPerInch.Height);
        }

        /// <summary>
        /// Creates the default settings of the route.
        /// </summary>
        internal RouteSettings CreateDefaultSettings()
        {
            return runner.CompleteSettings(Route, new RouteSettings());
        }

        /// <summary>The name of the folder named after the event file.</summary>
        internal string EventSubfolderName => (Controller == null) ? "" : runner.EventSubfolderName;

        /// <summary>
        /// Finds the folder in which the request writes its files.
        /// </summary>
        internal string FindOutputFolder()
        {
            return (Controller == null || Route.Destination.Kind != PrintDestinationKind.File) ? "" : runner.FindOutputFolder(CreateRequest());
        }

        /// <summary>
        /// Finds the files that the request would overwrite.
        /// </summary>
        internal IReadOnlyList<string> FindExistingFiles()
        {
            return (Controller == null || HasObstacle) ? Array.Empty<string>() : runner.FindExistingFiles(CreateRequest());
        }

        // ===== The commands =====

        /// <summary>
        /// Opens the next tab.
        /// </summary>
        [RelayCommand(CanExecute = nameof(HasNextTab))]
        private void Next()
        {
            SelectedTabIndex = FindNextTabIndex();
        }

        private bool HasNextTab => FindNextTabIndex() < Tabs.Count;

        // The index of the next tab that has choices, or the number of the tabs when the open one is the last.
        private int FindNextTabIndex()
        {
            int index = SelectedTabIndex + 1;
            while (index < Tabs.Count && !Tabs[index].HasChoices)
                ++index;
            return index;
        }

        /// <summary>
        /// Shows the pages of the request in the print preview.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanPreview))]
        private async Task PreviewAsync()
        {
            // The resolution of a PDF stands for that of a printer too.
            using RecordingPrintTarget printTarget = new RecordingPrintTarget(PdfPrintTarget.PdfDpi);
            PrintAndExportResult result = runner.DrawPreview(CreateRequest(), printTarget);
            if (result.Status == PrintAndExportStatus.Failed)
                await ShowErrorAsync(result);
            else
                await Services.DialogService.ShowDialogAsync(new PrintPreviewDialogViewModel { PrintTarget = printTarget });
        }

        private bool CanPreview => Controller != null && Route.Template.HasPreview && !HasObstacle;

        /// <summary>
        /// Runs the request, and closes the dialog. When the request fails, the dialog shows the reason and stays open.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanRun))]
        private async Task RunAsync()
        {
            PrintAndExportRequest request = CreateRequest();
            IsRunning = true;
            try {
                if (DrawsBaseMap && ConfirmMapAsync != null && !await ConfirmMapAsync())
                    return;

                PrintAndExportResult result = await runner.RunAsync(request);
                if (result.Status == PrintAndExportStatus.FilesExist) {
                    if (!await Services.DialogService.ShowDialogAsync(new OverwritingFilesDialogViewModel { Filenames = result.Files.ToList() }))
                        return;
                    request.CanOverwriteFiles = true;
                    result = await runner.RunAsync(request);
                }

                Remember(request);
                if (result.Status == PrintAndExportStatus.Failed)
                    await ShowErrorAsync(result);
                else
                    Completed?.Invoke();
            }
            finally {
                IsRunning = false;
            }
        }

        private bool CanRun => Controller != null && !HasObstacle;

        // Does the request draw the map of the event?
        private bool DrawsBaseMap => Content == PrintContent.Courses && Route.Template.Handoff != PrintHandoff.Data
                                     && (ContentSettings.BaseMap || !Route.Template.CourseChoices.HasFlag(CourseChoices.WithoutBaseMap));

        // Remembers the choices of a request, in the user settings and for the event.
        // request: the request.
        private void Remember(PrintAndExportRequest request)
        {
            eventChoices?.Remember(request);
            memory.Remember(request);
            memory.WriteTo(UserSettings.Current);
            UserSettings.Current.Save();
        }

        // Shows why a request failed.
        // result: the result of the request.
        private async Task ShowErrorAsync(PrintAndExportResult result)
        {
            string message = (Route.Destination.Kind == PrintDestinationKind.Printer) ? string.Format(MiscText.CannotPrint, QueryEvent.GetEventTitle(Controller!.GetEventDB(), " "))
                                                                                       : MiscText.CannotExport;
            await Services.DialogService.ShowDialogAsync(new MessageBoxDialogViewModel {
                Message = message + "\r\n\r\n" + result.Error.Message,
                Buttons = MessageBoxButtons.Ok,
                DefaultButton = MessageBoxButton.Ok,
                Icon = MessageBoxIcon.Error,
            });
        }

        /// <summary>
        /// Shows the dialog of the course appearance, and then the appearance that the event has.
        /// </summary>
        [RelayCommand]
        private async Task CustomizeAppearance()
        {
            await ChangeEventAsync(CustomizeAppearanceAsync);
        }

        /// <summary>
        /// Shows the dialog of the color definitions, and then the methods that the event has.
        /// </summary>
        [RelayCommand]
        private async Task DefineColors()
        {
            await ChangeEventAsync(DefineColorsAsync);
        }

        // Shows a dialog that changes the event, and then the event as it is.
        // showDialogAsync: shows the dialog.
        private async Task ChangeEventAsync(Func<Task>? showDialogAsync)
        {
            if (showDialogAsync == null)
                return;

            ContentTab.ReadCourses();
            await showDialogAsync();
            ShowRoute(isOpening: false);
        }
    }
}
