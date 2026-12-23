// PrintAndExportDialogViewModel.cs
//
// The dialog that prints and exports the open event. The courses go out as the end product that the map view shows. The tabs ask
// in order what, where and on which route, and then the settings of the route, and the bottom row tells what the route does and
// runs the request. The dialog is a layer over the core of the prints and the exports (PrintAndExportRunner), which it asks for the
// routes and which runs the request. A preset is a destination too: it has its own outputs, each with its end product, and the tabs
// show one of them.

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
    /// the content and the destination, and each route has its own settings. A preset has an output for each of its routes, with
    /// settings of its own.
    /// </summary>
    public partial class PrintAndExportDialogViewModel : ViewModelBase
    {
        private readonly PrintAndExportRunner runner;
        private readonly MapPresentations presentations;
        private readonly MapPresentation shownPresentation;     // The end product that the map view shows.
        private readonly PrintAndExportMemory memory;
        private readonly PrintAndExportPresets presets;
        private readonly PrintAndExportEventChoices? eventChoices;

        // The choices that the user made since the dialog opened: the last destination of each content, the output of each route
        // and the courses of each content without a preset, and the presets with their changes by their keys.
        private readonly Dictionary<PrintContent, (OpenPreset? Preset, PrintAndExportOutput Output)> lastDestinations = new();
        private readonly Dictionary<PrintRoute, PrintAndExportOutput> outputs = new();
        private readonly Dictionary<PrintContent, CourseSelection> courses = new();
        private readonly Dictionary<string, OpenPreset> openPresets = new();
        private readonly ContentSettings contentSettings;

        // What the check found about each output.
        private readonly Dictionary<PrintAndExportOutput, IReadOnlyList<PrintAndExportFinding>> outputFindings = new();

        /// <summary>
        /// Creates a dialog without an event, for the designer.
        /// </summary>
        public PrintAndExportDialogViewModel()
            : this(null, null, null, MapPresentations.ReadFrom(new UserSettings()), new PrintAndExportMemory(), PrintAndExportPresets.ReadFrom(new UserSettings()), null, PrintAndExportStart.CoursePdf)
        {
        }

        /// <summary>
        /// Creates the dialog of the open event.
        /// </summary>
        /// <param name="controller">The controller, which has the event.</param>
        /// <param name="symbolDB">The symbols of the control descriptions.</param>
        /// <param name="documentPrinting">The printing of the platform, or null when it has none.</param>
        /// <param name="presentations">The end products as they are saved, which the presets name.</param>
        /// <param name="memory">The last choices of the user.</param>
        /// <param name="presets">The presets.</param>
        /// <param name="eventChoices">The last choices for the event.</param>
        /// <param name="start">The content and the destination with which the dialog opens, or null for the last ones of the user.</param>
        public PrintAndExportDialogViewModel(Controller? controller, SymbolDB? symbolDB, IDocumentPrinting? documentPrinting, MapPresentations presentations, PrintAndExportMemory memory,
                                             PrintAndExportPresets presets, PrintAndExportEventChoices? eventChoices, PrintAndExportStart? start)
        {
            Controller = controller;
            DocumentPrinting = documentPrinting;
            this.presentations = presentations;
            shownPresentation = controller?.Presentation ?? presentations.Selected;
            this.memory = memory;
            this.presets = presets;
            this.eventChoices = eventChoices;
            runner = new PrintAndExportRunner(controller, symbolDB, documentPrinting);
            contentSettings = memory.ContentSettings.Clone();

            Tabs = new PrintAndExportTabViewModel[] {
                ContentTab = new PrintContentTabViewModel(this),
                DestinationTab = new PrintDestinationTabViewModel(this),
                RouteTab = new PrintRouteTabViewModel(this),
                PageTab = new PrintPageTabViewModel(this),
                JobTab = new PrintJobTabViewModel(this),
                FilesTab = new ExportFilesTabViewModel(this),
                FormatTab = new ExportFormatTabViewModel(this),
            };

            SelectedPreset = FindFirstPreset(start);
            Output = SelectedPreset?.ShownOutput ?? FindOutput(FindFirstRoute(start));
            if (HasObstacle(start))
                selectedTabIndex = Tabs.ToList().IndexOf(DestinationTab);
            ShowOutput(isOpening: true);
        }

        /// <summary>The controller, or null in the designer.</summary>
        public Controller? Controller { get; }

        /// <summary>The printing of the platform, or null when it has none.</summary>
        public IDocumentPrinting? DocumentPrinting { get; }

        // ===== What the opener of the dialog gives =====

        /// <summary>Asks the user whether to go on when the map has objects that are not drawn.</summary>
        public Func<Task<bool>>? ConfirmMapAsync { get; init; }

        /// <summary>Shows the dialog in which the user identifies the palette colors of the map.</summary>
        public Func<Task>? IdentifyMapColorsAsync { get; init; }

        // ===== The choices =====

        /// <summary>The output that the tabs show and change.</summary>
        public PrintAndExportOutput Output { get; private set; }

        /// <summary>The selected preset, or null.</summary>
        internal OpenPreset? SelectedPreset { get; private set; }

        /// <summary>The outputs that a run makes: those of the preset, or the one that the tabs show.</summary>
        public IReadOnlyList<PrintAndExportOutput> Outputs => SelectedPreset?.Outputs ?? new List<PrintAndExportOutput> { Output };

        /// <summary>The route.</summary>
        public PrintRoute Route => Output.Route;

        /// <summary>What is printed or exported.</summary>
        public PrintContent Content => Route.Template.Content;

        /// <summary>The settings of the route.</summary>
        public RouteSettings Settings => Output.Settings;

        /// <summary>The choices of the content.</summary>
        public ContentSettings ContentSettings => Output.ContentSettings;

        /// <summary>The courses. The outputs of a preset have the same ones.</summary>
        public CourseSelection Courses
        {
            get => (SelectedPreset != null) ? SelectedPreset.Courses! : courses[Content];
            internal set {
                if (SelectedPreset != null)
                    SelectedPreset.Courses = value;
                else
                    courses[Content] = value;
            }
        }

        // ===== The tabs =====

        /// <summary>What: the content and its choices.</summary>
        public PrintContentTabViewModel ContentTab { get; }

        /// <summary>Where: the destination.</summary>
        public PrintDestinationTabViewModel DestinationTab { get; }

        /// <summary>The route to the destination.</summary>
        public PrintRouteTabViewModel RouteTab { get; }

        /// <summary>The paper.</summary>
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

        /// <summary>What the check of the outputs found.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(RunCommand), nameof(PreviewCommand))]
        private IReadOnlyList<OutputFinding> findings = Array.Empty<OutputFinding>();

        /// <summary>Whether the request runs. The dialog takes no choices then.</summary>
        [ObservableProperty]
        private bool isRunning;

        /// <summary>
        /// The name of the button that runs the requests, which names what they do, and to what: they print, export or do both to a preset or
        /// to an end product. The other contents have no name.
        /// </summary>
        public TextReference RunName
        {
            get {
                TextReference action = new TextReference(Outputs.All(IsToPrinter) ? "PrintCourses_okButton_Text" : Outputs.Any(IsToPrinter) ? "PrintAndExport_Text" : "PrintAndExport_exportButton");
                if (SelectedPreset != null)
                    return new TextReference("PrintAndExport_nameOf", action, TextReference.Literal(SelectedPreset.Original.DisplayName));
                return (Output.Presentation != null) ? new TextReference("PrintAndExport_nameOf", action, MapPresentationDialogViewModel.NameOf(Output.Presentation)) : action;
            }
        }

        private static bool IsToPrinter(PrintAndExportOutput output)
        {
            return output.Route.Destination.Kind == PrintDestinationKind.Printer;
        }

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
        /// Selects a content, with its last destination.
        /// </summary>
        /// <param name="content">The content.</param>
        public void SelectContent(PrintContent content)
        {
            if (lastDestinations.TryGetValue(content, out (OpenPreset? Preset, PrintAndExportOutput Output) last))
                Select(last.Preset, last.Output);
            else
                SelectRoute(FindLastUsedOrFirst(runner.FindRoutes(content)));
        }

        /// <summary>
        /// Selects a destination of the content, with its last route that can draw the end product.
        /// </summary>
        /// <param name="destination">The destination, which has such a route.</param>
        public void SelectDestination(PrintDestination destination)
        {
            SelectRoute(FindLastUsedOrFirst(FindRoutes().Where(route => route.Destination == destination).ToArray()));
        }

        /// <summary>
        /// Selects a route. It is not one of a preset.
        /// </summary>
        /// <param name="route">The route.</param>
        public void SelectRoute(PrintRoute route)
        {
            Select(null, FindOutput(route));
        }

        /// <summary>
        /// Selects a preset, with the output that the tabs showed last of it.
        /// </summary>
        /// <param name="preset">The preset.</param>
        public void SelectPreset(PrintAndExportPreset preset)
        {
            OpenPreset openPreset = FindOpenPreset(preset);
            Select(openPreset, openPreset.ShownOutput);
        }

        /// <summary>
        /// Shows an output of the selected preset on the tabs.
        /// </summary>
        /// <param name="output">The output.</param>
        public void SelectOutput(PrintAndExportOutput output)
        {
            Select(SelectedPreset, output);
        }

        // Selects an output, of a preset or without one.
        // preset: the preset, or null.
        // output: the output.
        private void Select(OpenPreset? preset, PrintAndExportOutput output)
        {
            ContentTab.ReadCourses();
            if (SelectedPreset != null && SelectedPreset != preset)
                courses[Content] = Courses.WithAllControls(courses.TryGetValue(Content, out CourseSelection? ofContent) ? ofContent.HasAllControls : HasAllControlsAtFirst);

            bool isOtherPreset = SelectedPreset != preset;
            (SelectedPreset, Output) = (preset, output);
            if (preset != null) {
                preset.ShownOutput = output;
                if (isOtherPreset)
                    preset.Courses = courses.GetValueOrDefault(Content)?.WithAllControls(preset.HasAllControls);
            }
            ShowOutput(isOpening: false);
        }

        // The preset with which the dialog opens: that of the start, or without a start the one of the last run. Without one, null.
        // start: the start, or null for the last use.
        private OpenPreset? FindFirstPreset(PrintAndExportStart? start)
        {
            PrintAndExportPreset? preset = FindPreset(start);
            return (preset != null && DescribeObstacle(preset) == null) ? FindOpenPreset(preset) : null;
        }

        private PrintAndExportPreset? FindPreset(PrintAndExportStart? start)
        {
            string? key = (start == null) ? memory.LastPreset : null;
            return Enum.GetValues<PrintContent>().SelectMany(presets.FindPresets)
                .FirstOrDefault(candidate => (start?.PresetId != null) ? candidate.Id == start.PresetId : candidate.Key == key);
        }

        // The route with which the dialog opens: the last one of the user among the routes of the start that can draw the end product. When
        // none of them can, it is such a one among the other routes that draw it.
        // start: the start, or null for all the routes.
        private PrintRoute FindFirstRoute(PrintAndExportStart? start)
        {
            if (start == null)
                return FindLastUsedOrFirst(Enum.GetValues<PrintContent>().SelectMany(runner.FindRoutes));

            IReadOnlyList<PrintRoute> contentRoutes = runner.FindRoutes(start.Content);
            PrintRoute[] startRoutes = start.SelectRoutes(contentRoutes).ToArray();
            if (HasObstacle(start))
                return FindLastUsedOrFirst(contentRoutes.Where(route => route.Template.DrawsPresentation));
            return FindLastUsedOrFirst((startRoutes.Length > 0) ? startRoutes : contentRoutes);
        }

        // Can the dialog not open with the preset or with the destinations of a start? The tab Destination then tells why.
        // start: the start, or null for the last use, which the dialog can always follow with another route.
        private bool HasObstacle(PrintAndExportStart? start)
        {
            if (start == null)
                return false;
            if (start.PresetId != null)
                return DescribeObstacle(FindPreset(start)!) != null;
            PrintRoute[] startRoutes = start.SelectRoutes(runner.FindRoutes(start.Content)).ToArray();
            return startRoutes.Length > 0 && startRoutes.All(route => DescribeObstacle(route) != null);
        }

        // The last used route of some that can draw the end product, or the first one of them.
        // candidates: the routes, some of which can draw the end product.
        private PrintRoute FindLastUsedOrFirst(IEnumerable<PrintRoute> candidates)
        {
            PrintRoute[] available = candidates.Where(route => DescribeObstacle(route) == null).ToArray();
            return memory.FindLastUsed(available) ?? available.First();
        }

        /// <summary>
        /// Tells why the user cannot select a route: it cannot draw the end product that the map view shows. When it can, null.
        /// </summary>
        /// <param name="route">The route.</param>
        internal TextReference? DescribeObstacle(PrintRoute route)
        {
            return (route.Template.DescribeObstacle(shownPresentation) is string obstacle) ? TextReference.Literal(obstacle) : null;
        }

        // The output of a route without a preset, at first with the settings of the last use of the route.
        // route: the route.
        private PrintAndExportOutput FindOutput(PrintRoute route)
        {
            if (!outputs.TryGetValue(route, out PrintAndExportOutput? output)) {
                RouteSettings lastSettings = memory.FindSettings(route)?.Clone() ?? new RouteSettings();
                lastSettings.FileName = eventChoices?.FindFileName(route);
                output = new PrintAndExportOutput(route, shownPresentation, contentSettings, CompleteSettings(route, lastSettings));
                outputs.Add(route, output);
            }
            return output;
        }

        // A preset with the changes that the user has made since the dialog opened.
        // preset: the preset.
        private OpenPreset FindOpenPreset(PrintAndExportPreset preset)
        {
            if (!openPresets.TryGetValue(preset.Key, out OpenPreset? openPreset)) {
                openPreset = new OpenPreset(preset, use => {
                    PrintRoute route = runner.FindRoute(use);
                    RouteSettings settings = use.Settings.Clone();
                    settings.FileName = eventChoices?.FindFileName(preset, route);
                    return new PrintAndExportOutput(route, presentations.Find(use.Presentation), use.ContentSettings?.Clone() ?? new ContentSettings(), CompleteSettings(route, settings));
                });
                openPresets.Add(preset.Key, openPreset);
            }
            return openPreset;
        }

        // The settings of a route for the open event.
        // route: the route.
        // settings: the settings.
        private RouteSettings CompleteSettings(PrintRoute route, RouteSettings settings)
        {
            return (Controller == null) ? settings : runner.CompleteSettings(route, settings);
        }

        // Shows the output on the tabs, with the courses of its content.
        // isOpening: whether the dialog opens.
        private void ShowOutput(bool isOpening)
        {
            lastDestinations[Content] = (SelectedPreset, Output);
            if (SelectedPreset != null)
                SelectedPreset.Courses ??= FindLastCourses(eventChoices?.FindCourses(SelectedPreset.Original), SelectedPreset.HasAllControls).WithAllControls(SelectedPreset.HasAllControls);
            else if (!courses.ContainsKey(Content))
                courses.Add(Content, FindLastCourses(eventChoices?.FindCourses(Route), HasAllControlsAtFirst));

            foreach (PrintAndExportTabViewModel tab in Tabs)
                tab.ShowRoute();
            Update(isOpening);
            NextCommand.NotifyCanExecuteChanged();
            OnPropertyChanged(string.Empty);
        }

        // The courses of the last run for the event, or all the courses.
        // lastCourses: the courses of the last run, or null.
        // hasAllControls: whether all the controls are selected at first too.
        private CourseSelection FindLastCourses(CourseSelection? lastCourses, bool hasAllControls)
        {
            if (Controller == null)
                return new CourseSelection(Array.Empty<Id<Course>>(), isAllCourses: true);
            return lastCourses ?? CourseSelection.AllOf(Controller.GetEventDB(), hasAllControls);
        }

        private bool HasAllControlsAtFirst => Route.Template.CourseChoices.HasFlag(CourseChoices.AllControlsAtFirst);

        // ===== The presets =====

        /// <summary>
        /// Finds the presets of the content.
        /// </summary>
        internal IReadOnlyList<PrintAndExportPreset> FindPresets()
        {
            return presets.FindPresets(Content);
        }

        /// <summary>
        /// Tells why the user cannot select a preset, with the output that cannot be made here. When each can, null.
        /// </summary>
        /// <param name="preset">The preset.</param>
        internal TextReference? DescribeObstacle(PrintAndExportPreset preset)
        {
            foreach (RouteUse output in preset.Outputs) {
                if (runner.DescribeObstacle(output, presentations) is string obstacle)
                    return DescribeOutput(NameOutput(output), obstacle);
            }
            return null;
        }

        /// <summary>Whether the output that the tabs show has an end product as it is saved, or none, so that a preset can name it.</summary>
        internal bool HasSavedPresentation => Output.Presentation == null || presentations.All.Contains(Output.Presentation);

        /// <summary>
        /// Names the outputs of a preset in one line, with the changes that the user has made since the dialog opened. An output of
        /// another version may have no route here, and then it has the identifier of its destination.
        /// </summary>
        /// <param name="preset">The preset.</param>
        internal TextReference NameOutputs(PrintAndExportPreset preset)
        {
            return TextReference.Line(openPresets.TryGetValue(preset.Key, out OpenPreset? openPreset) ? openPreset.Outputs.Select(output => output.Name) : preset.Outputs.Select(NameOutput));
        }

        private TextReference NameOutput(RouteUse output)
        {
            return (runner.FindRoute(output) is PrintRoute route) ? PrintAndExportOutput.DescribeName(route.Destination, output.Settings.ImageFormat) : TextReference.Literal(output.Destination);
        }

        /// <summary>
        /// Tells whether the user has changed a preset since the dialog opened and has not saved the changes.
        /// </summary>
        /// <param name="preset">The preset.</param>
        internal bool IsChanged(PrintAndExportPreset preset)
        {
            return openPresets.TryGetValue(preset.Key, out OpenPreset? openPreset) && openPreset.IsChanged;
        }

        /// <summary>Whether the user settings have the selected preset. If not, it is a preset of the application as the application has it.</summary>
        internal bool IsPresetSaved => SelectedPreset != null && presets.IsSaved(SelectedPreset.Original);

        /// <summary>
        /// Tells whether a preset of the user has a name.
        /// </summary>
        /// <param name="name">The name.</param>
        internal bool IsPresetName(string name)
        {
            return Enum.GetValues<PrintContent>().SelectMany(presets.FindPresets).Any(preset => string.Equals(preset.Name, name, StringComparison.CurrentCultureIgnoreCase));
        }

        /// <summary>
        /// Saves the outputs as a new preset of the user, and selects it. The changes of the preset from which they are go with them.
        /// </summary>
        /// <param name="name">The name of the new preset.</param>
        internal void SaveAsPreset(string name)
        {
            PrintAndExportPreset preset = CreatePreset(null, name);
            if (SelectedPreset != null)
                openPresets.Remove(SelectedPreset.Original.Key);
            SaveAndSelect(preset);
        }

        /// <summary>
        /// Adds the outputs to another preset as it is saved, and selects it.
        /// </summary>
        /// <param name="preset">The preset.</param>
        internal void AddToPreset(PrintAndExportPreset preset)
        {
            SaveAndSelect(new PrintAndExportPreset {
                Id = preset.Id, Name = preset.Name, HasAllControls = preset.HasAllControls, Outputs = preset.Outputs.Concat(CreatePreset(null, null).Outputs).ToArray(),
            });
        }

        /// <summary>
        /// Saves the changes of the selected preset.
        /// </summary>
        internal void SavePresetChanges()
        {
            SaveAndSelect(CreatePreset(SelectedPreset!.Original.Id, SelectedPreset.Original.Name));
        }

        /// <summary>
        /// Takes the shown output out of the selected preset. The user saves it as any other change.
        /// </summary>
        internal void RemoveOutput()
        {
            int index = SelectedPreset!.Outputs.IndexOf(Output);
            SelectedPreset.Outputs.RemoveAt(index);
            SelectOutput(SelectedPreset.Outputs[Math.Min(index, SelectedPreset.Outputs.Count - 1)]);
        }

        /// <summary>
        /// Deletes the selected preset of the user, and selects the destination of its shown output. A preset of the application is
        /// then again as the application has it.
        /// </summary>
        internal void DeletePreset()
        {
            PrintAndExportPreset preset = SelectedPreset!.Original;
            presets.Delete(preset);
            WritePresets();
            openPresets.Remove(preset.Key);
            if (preset.Id == null)
                SelectRoute(Route);
            else
                SelectPreset(presets.FindPresets(preset.Content).Single(candidate => candidate.Key == preset.Key));
        }

        // Makes a preset of the outputs and of the choice of all the controls.
        // id: the identifier of the preset of the application, or null.
        // name: the name of the preset of the user, or null.
        private PrintAndExportPreset CreatePreset(string? id, string? name)
        {
            ContentTab.ReadCourses();
            return SelectedPreset?.CreatePreset(id, name)
                   ?? new PrintAndExportPreset { Id = id, Name = name, HasAllControls = Courses.HasAllControls, Outputs = new[] { RouteUse.Of(Output.CreateRequest(Courses)) } };
        }

        // Saves a preset whose last outputs are the present ones, and selects it. The tabs show the same output as before, and the names
        // of the files, which a preset does not have, stay.
        // preset: the preset.
        private void SaveAndSelect(PrintAndExportPreset preset)
        {
            presets.Save(preset);
            WritePresets();
            openPresets.Remove(preset.Key);

            OpenPreset openPreset = FindOpenPreset(preset);
            foreach ((PrintAndExportOutput output, PrintAndExportOutput source) in openPreset.Outputs.TakeLast(Outputs.Count).Zip(Outputs).ToArray()) {
                output.Settings.FileName = source.Settings.FileName;
                if (source == Output)
                    openPreset.ShownOutput = output;
            }
            Select(openPreset, openPreset.ShownOutput);
        }

        private void WritePresets()
        {
            presets.WriteTo(UserSettings.Current);
            UserSettings.Current.Save();
            DestinationTab.ShowPresets();
        }

        // ===== The request =====

        /// <summary>
        /// Makes the request of the output that the tabs show.
        /// </summary>
        public PrintAndExportRequest CreateRequest()
        {
            ContentTab.ReadCourses();
            return Output.CreateRequest(Courses);
        }

        /// <summary>
        /// Checks the outputs, and shows what the check found, what the route does and the summaries of the tabs, after a choice changed.
        /// </summary>
        public void Update()
        {
            Update(isOpening: false);
        }

        private void Update(bool isOpening)
        {
            if (Controller != null) {
                ContentTab.ReadCourses();
                foreach (PrintAndExportOutput output in Outputs)
                    outputFindings[output] = runner.Check(output.CreateRequest(Courses));
                Findings = DescribeFindings().ToList();
            }
            Effects = DescribeEffects().ToArray();
            foreach (PrintAndExportTabViewModel tab in Tabs)
                tab.ShowSummary(isOpening);
            FilesTab.ShowExistingFiles();
        }

        // Tells what the check found. What it found about only some of the outputs names them.
        private IEnumerable<OutputFinding> DescribeFindings()
        {
            foreach (PrintAndExportOutput output in Outputs) {
                foreach (PrintAndExportFinding finding in outputFindings[output]) {
                    bool isCommon = Outputs.All(other => outputFindings[other].Any(otherFinding => otherFinding.Message == finding.Message));
                    if (!isCommon || output == Outputs[0])
                        yield return new OutputFinding(isCommon ? TextReference.Literal(finding.Message) : DescribeOutput(output.Name, finding.Message), finding.IsObstacle, finding.IsOfMapColorIdentification);
                }
            }
        }

        // Tells something about an output of a preset.
        // name: the name of the output.
        // message: what is told.
        private static TextReference DescribeOutput(TextReference name, string message)
        {
            return new TextReference("PrintAndExport_nameOf", name, message);
        }

        // Tells who draws the pages, who reduces the depth of their colors, in which colors, on which plates, and how finely.
        private IEnumerable<TextReference> DescribeEffects()
        {
            RouteEffects effects = Route.FindEffects(Settings, Output.Presentation, (Controller == null) ? DeviceProfile.Default : DeviceProfiles.ReadTargetDevice());
            if (effects.Handoff == PrintHandoff.Data) {
                yield return new TextReference("PrintAndExport_effect_Data");
                yield break;
            }

            yield return new TextReference((effects.Handoff == PrintHandoff.Vector) ? "PrintAndExport_effect_ReaderDraws" : "PrintAndExport_effect_ApplicationDraws");
            if (effects.Handoff == PrintHandoff.ReducedRaster)
                yield return new TextReference("PrintAndExport_effect_MethodsApply");
            else if (effects.Handoff == PrintHandoff.Raster && Route.Destination.Kind == PrintDestinationKind.Printer)
                yield return new TextReference("PrintAndExport_effect_DriverReducesDepth");
            yield return new TextReference("PrintAndExport_effect_" + effects.Colors);
            if (effects.Colors == PageColors.SpotColors && Controller != null && runner.FindPlates(CreateRequest()) is { Count: > 0 } plates)
                yield return new TextReference("PrintAndExport_plates", plates.Count, plates.Select(ColorantVisibility.NameOf).Aggregate((names, name) => new TextReference("PrintAndExport_plateNames", names, name)));
            if (!effects.SamplesPerInch.IsEmpty)
                yield return new TextReference("PrintAndExport_samples", effects.SamplesPerInch.Width, effects.SamplesPerInch.Height);
        }

        /// <summary>
        /// Creates the default settings of the route.
        /// </summary>
        internal RouteSettings CreateDefaultSettings()
        {
            return CompleteSettings(Route, new RouteSettings());
        }

        /// <summary>The name of the folder named after the event file.</summary>
        internal string EventSubfolderName => (Controller == null) ? "" : runner.EventSubfolderName;

        /// <summary>
        /// Finds the folder in which the output that the tabs show writes its files.
        /// </summary>
        internal string FindOutputFolder()
        {
            return (Controller == null || Route.Destination.Kind != PrintDestinationKind.File) ? "" : runner.FindOutputFolder(CreateRequest());
        }

        /// <summary>
        /// Finds the files that the output that the tabs show would overwrite.
        /// </summary>
        internal IReadOnlyList<string> FindExistingFiles()
        {
            return (Controller == null || HasShownObstacle) ? Array.Empty<string>() : runner.FindExistingFiles(CreateRequest());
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
        /// Lets the user identify the palette colors of the map, and checks the outputs again.
        /// </summary>
        [RelayCommand]
        private async Task IdentifyMapColors()
        {
            if (IdentifyMapColorsAsync != null)
                await IdentifyMapColorsAsync();
            Update();
        }

        /// <summary>
        /// Shows the pages of the output that the tabs show in the print preview, in the colors of the output.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanPreview))]
        private async Task PreviewAsync()
        {
            // The resolution of a PDF stands for that of a printer too.
            using RecordingPrintTarget printTarget = new RecordingPrintTarget(PdfPrintTarget.PdfDpi);
            PrintAndExportRequest request = CreateRequest();
            PrintAndExportResult result = runner.DrawPreview(request, printTarget);
            if (result.Status == PrintAndExportStatus.Failed)
                await ShowErrorAsync(result);
            else
                await Services.DialogService.ShowDialogAsync(new PrintPreviewDialogViewModel { PrintTarget = printTarget, ColorConverter = runner.FindColorConverter(request) });
        }

        private bool CanPreview => Controller != null && Route.Template.HasPreview && !HasShownObstacle;

        // Has the output that the tabs show an obstacle?
        private bool HasShownObstacle => outputFindings.TryGetValue(Output, out IReadOnlyList<PrintAndExportFinding>? ofOutput) && ofOutput.Any(finding => finding.IsObstacle);

        /// <summary>
        /// Runs the requests of the outputs, and closes the dialog. When some of them fail, the dialog shows the reasons and stays open.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanRun))]
        private async Task RunAsync()
        {
            ContentTab.ReadCourses();
            PrintAndExportRequest[] requests = Outputs.Select(output => output.CreateRequest(Courses)).ToArray();
            IsRunning = true;
            try {
                if (Outputs.Any(DrawsBaseMap) && ConfirmMapAsync != null && !await ConfirmMapAsync())
                    return;

                IReadOnlyList<PrintAndExportResult> results = await runner.RunAsync(requests);
                if (results.Any(result => result.Status == PrintAndExportStatus.FilesExist)) {
                    if (!await Services.DialogService.ShowDialogAsync(new OverwritingFilesDialogViewModel { Filenames = results.SelectMany(result => result.Files).Distinct().ToList() }))
                        return;
                    foreach (PrintAndExportRequest request in requests)
                        request.CanOverwriteFiles = true;
                    results = await runner.RunAsync(requests);
                }

                Remember(requests);
                if (results.All(result => result.Status == PrintAndExportStatus.Completed))
                    Completed?.Invoke();
                else if (results.Count == 1)
                    await ShowErrorAsync(results[0]);
                else
                    await Services.DialogService.ShowDialogAsync(new FailedOutputsDialogViewModel {
                        Failures = Outputs.Zip(results).Where(pair => pair.Second.Error != null).Select(pair => DescribeOutput(pair.First.Name, pair.Second.Error.Message)).ToList(),
                    });
            }
            finally {
                IsRunning = false;
            }
        }

        private bool CanRun => Controller != null && !Findings.Any(finding => finding.IsObstacle);

        // Does an output draw the map of the event?
        // output: the output.
        private static bool DrawsBaseMap(PrintAndExportOutput output)
        {
            return output.Presentation?.HasBaseMap == true;
        }

        // Remembers the choices of the run, in the user settings and for the event. A preset leaves the last choices of its routes as they are.
        // requests: the requests of the run.
        private void Remember(IReadOnlyList<PrintAndExportRequest> requests)
        {
            if (SelectedPreset != null) {
                eventChoices?.Remember(SelectedPreset.Original, requests);
                memory.Remember(SelectedPreset.Original);
            }
            else {
                eventChoices?.Remember(requests[0]);
                memory.Remember(requests[0]);
            }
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
    }
}
