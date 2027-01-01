// RecipePanelViewModel.cs
//
// The panel beside the map that has the steps of the selected recipe as tabs, with the questions of one step at a time, and the name of the
// recipe with the commands that save it. The map view and the button that runs the recipe follow each choice. The other part of the class,
// RecipePanelViewModel_Run.cs, has the questions before a run and the run.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PurplePen.MapModel;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The view model of the recipe panel. The selected recipe (RecipeSelection) has the choices, and the steps show and change them. The
    /// open event has the courses and the name of the file (PrintAndExportEventChoices).
    /// </summary>
    public partial class RecipePanelViewModel : ViewModelBase
    {
        private readonly RecipeSelection selection;
        private readonly PrintAndExportRunner runner;
        private readonly Func<PrintAndExportEventChoices?> getEventChoices;

        // The settings of the route as the parts of the steps began to change them.
        private RouteSettings loadedSettings = new RouteSettings();
        private PrintRoute shownRoute;
        private bool isTabChanging;         // Is the change of the recipe that of a part of a step, which shows it already?

        /// <summary>
        /// Creates a panel without an event, for the designer.
        /// </summary>
        public RecipePanelViewModel() : this(null, null, new PrintAndExportRunner(null, null, null), Recipes.ReadFrom(new UserSettings()), () => null)
        {
        }

        /// <summary>
        /// Creates the panel, which is hidden at first.
        /// </summary>
        /// <param name="controller">The controller, which has the open event.</param>
        /// <param name="documentPrinting">The printing of the platform, or null when it has none.</param>
        /// <param name="runner">The prints and the exports of the open event.</param>
        /// <param name="recipes">The recipes.</param>
        /// <param name="getEventChoices">Gives the choices that belong to the open event.</param>
        public RecipePanelViewModel(Controller? controller, IDocumentPrinting? documentPrinting, PrintAndExportRunner runner, Recipes recipes, Func<PrintAndExportEventChoices?> getEventChoices)
        {
            Controller = controller;
            DocumentPrinting = documentPrinting;
            this.runner = runner;
            this.getEventChoices = getEventChoices;
            selection = new RecipeSelection(recipes, runner, recipe => getEventChoices()?.FindQuestions(recipe) ?? Enumerable.Empty<RecipeQuestion>());
            Recipe = selection.Steps.Adapt(recipes.All[0]);
            shownRoute = Route;

            Steps = new RecipeStepViewModel[] {
                ContentStep = new RecipeContentStepViewModel(this),
                MediumStep = new RecipeOptionsStepViewModel(this, RecipeStep.Medium, Enum.GetValues<PresentationMedium>(), PresentationMedium.Paper, PresentationMedium.Display),
                MapColorsStep = new RecipeMapColorsStepViewModel(this),
                ColorantsStep = new RecipeColorantsStepViewModel(this),
                RasterizingStep = new RecipeOptionsStepViewModel(this, RecipeStep.Rasterizing, Enum.GetValues<PresentationRasterizer>(), PresentationRasterizer.Device, PresentationRasterizer.NotPurplePen),
                DepthReductionStep = new RecipeDepthReductionStepViewModel(this),
                new RecipeTabsStepViewModel(this, RecipeStep.Destination, DestinationTab = new PrintDestinationTabViewModel(this)),
                new RecipeTabsStepViewModel(this, RecipeStep.Format, FormatTab = new PrintFormatTabViewModel(this)),
                new RecipeTabsStepViewModel(this, RecipeStep.Page, PageTab = new PrintPageTabViewModel(this)),
            }.OrderBy(step => step.Step).ToArray();
            ConfirmationStep = new RecipeConfirmationStepViewModel(this);
            ShownSteps = new ObservableCollection<RecipePanelStepViewModel>(Steps);
            selectedStep = Steps[0];
            selectedStep.IsSelected = true;
            tabs = Steps.OfType<RecipeTabsStepViewModel>().SelectMany(step => step.Tabs).ToArray();

            selection.Changed += ShowRecipe;
        }

        /// <summary>The controller, or null in the designer.</summary>
        public Controller? Controller { get; }

        // Is an event open? The controller has none before the application has opened one.
        private bool HasEvent => Controller?.FileName != null;

        /// <summary>Whether the event has a map.</summary>
        internal bool HasMap => runner.HasMap;

        /// <summary>Whether the map of the event lets a large print area be divided into pages.</summary>
        internal bool CanDividePrintAreas => runner.CanDividePrintAreas;

        /// <summary>The printing of the platform, or null when it has none.</summary>
        public IDocumentPrinting? DocumentPrinting { get; }

        /// <summary>What the main window has selected.</summary>
        internal RecipeSelection Selection => selection;

        // ===== What the main window gives =====

        /// <summary>Shows the dialog in which the user identifies the palette colors of the map.</summary>
        public Func<Task> IdentifyMapColorsAsync { get; init; } = () => Task.CompletedTask;

        /// <summary>Shows the settings window, in which the user edits the devices that print the output.</summary>
        public Func<Task> EditDevicesAsync { get; init; } = () => Task.CompletedTask;

        /// <summary>
        /// The palette colors that the symbols of the map use, each with the answer that the user has confirmed, or null for one that is not
        /// identified.
        /// </summary>
        [ObservableProperty]
        private IReadOnlyList<KeyValuePair<PaletteColorKey, MapColorAnswer?>> mapColors = Array.Empty<KeyValuePair<PaletteColorKey, MapColorAnswer?>>();

        partial void OnMapColorsChanged(IReadOnlyList<KeyValuePair<PaletteColorKey, MapColorAnswer?>> value)
        {
            if (IsShown) {
                ShowFindings();
                ListSteps();
            }
        }

        // ===== The recipe =====

        /// <summary>The selected recipe with its changes. With the default view, it is the recipe that was selected last, and the panel is hidden.</summary>
        public Recipe Recipe { get; private set; }

        /// <summary>
        /// The name of the recipe, or that it has none. That of a command of the menu has the content, and the printer or the format of the files, in
        /// place of a name.
        /// </summary>
        public TextReference RecipeName {
            get {
                if (Recipe.IsForOneRun)
                    return TextReference.Line(new[] { RecipeNames.OfContent(Recipe.Content), RecipeNames.OfOutput(Route) });
                return (Recipe.DisplayName != null) ? TextReference.Literal(Recipe.DisplayName) : RecipeNames.Of("unnamed");
            }
        }

        /// <summary>The help topic of the content and the format, or null when there is none.</summary>
        public string? HelpTopic => (Recipe.Content, Recipe.Format) switch {
            (PrintContent.Descriptions, PrintFormat.Raster) => "FilePrintDescriptions.htm",
            (PrintContent.Descriptions, _) => "FileCreatePdfDescriptions.htm",
            (PrintContent.PunchCards, PrintFormat.Raster) => "FilePrintPunchCards.htm",
            (PrintContent.PunchCards, _) => "FileCreatePdfPunchCards.htm",
            (_, PrintFormat.Raster) => "FilePrintCourses.htm",
            (_, PrintFormat.Pdf) => "FileCreatePdfCourses.htm",
            (_, PrintFormat.MapFile) => "FileCreateOcadFiles.htm",
            (_, PrintFormat.Gpx) => "GpsCreateGpxFile.htm",
            (_, PrintFormat.Kml) => "FileCreateKmlFiles.htm",
            (_, PrintFormat.RouteGadget) => "FileCreateRouteGadget.htm",
            _ => Route.MakesImages ? "FileCreateImageFiles.htm" : null,
        };

        /// <summary>
        /// What the application does with a step at the run.
        /// </summary>
        /// <param name="step">The step.</param>
        internal RecipeQuestionState GetState(RecipeStep step)
        {
            return selection.Steps.GetState(Recipe, step);
        }

        /// <summary>
        /// What the application does with a question at the run.
        /// </summary>
        /// <param name="question">The question.</param>
        internal RecipeQuestionState GetState(RecipeQuestion question)
        {
            return selection.Steps.GetState(Recipe, question);
        }

        /// <summary>
        /// Finds the main question whose answer a question refines.
        /// </summary>
        /// <param name="question">The question.</param>
        /// <returns>The main question, which can be the question itself, or null when neither concerns the recipe.</returns>
        internal RecipeQuestion? FindMainQuestion(RecipeQuestion question)
        {
            return selection.Steps.FindMainQuestion(Recipe, question);
        }

        /// <summary>
        /// Whether the user has not answered a question in a new recipe yet. The questions before a run show the answers with which it runs.
        /// </summary>
        /// <param name="question">The question.</param>
        internal bool IsUntouched(RecipeQuestion question)
        {
            return !IsAsking && selection.IsUntouched(question);
        }

        /// <summary>
        /// Creates the option that gives a question a value as its answer. When the recipe cannot have the value, the option tells why.
        /// </summary>
        /// <param name="question">The question.</param>
        /// <param name="value">The value (Recipe.GetValue).</param>
        /// <param name="name">The name of the value.</param>
        /// <param name="describe">Tells what the value does, or null for a value that needs no description.</param>
        /// <param name="findPart">Finds the part of the step whose questions refine the value while it is selected, or null for a value that nothing refines.</param>
        /// <param name="aside">Tells in a few words what the value is, or null for a name that tells it.</param>
        internal PrintAndExportOption CreateOption(RecipeQuestion question, object value, TextReference name, Func<TextReference?>? describe = null, Func<PrintAndExportTabViewModel?>? findPart = null, TextReference? aside = null)
        {
            return new PrintAndExportOption("RecipeQuestion" + question, name, () => Equals(Recipe.GetValue(question), value) && !IsUntouched(question), () => Choose(question, Recipe.WithValue(question, value)), describe,
                                            () => DescribeObstacle(question, value), findPart) { Aside = aside };
        }

        /// <summary>
        /// Tells why the recipe cannot have a value as the answer to a question, or gives null when it can.
        /// </summary>
        /// <param name="question">The question.</param>
        /// <param name="value">The value (Recipe.GetValue).</param>
        internal TextReference? DescribeObstacle(RecipeQuestion question, object value)
        {
            return (FindValue(question, value) is RecipeQuestionValue found) ? RecipeNames.OfObstacle(found, Recipe) : null;
        }

        /// <summary>
        /// Tells with which answers to the questions before it a value is available, as a part of a sentence, or gives null when they do not prevent it.
        /// </summary>
        /// <param name="question">The question.</param>
        /// <param name="value">The value (Recipe.GetValue).</param>
        internal TextReference? DescribeCondition(RecipeQuestion question, object value)
        {
            return (FindValue(question, value) is RecipeQuestionValue found) ? RecipeNames.OfCondition(found, Recipe) : null;
        }

        /// <summary>
        /// Tells whether a value is among those of a question, also one that the recipe cannot have now.
        /// </summary>
        /// <param name="question">The question.</param>
        /// <param name="value">The value (Recipe.GetValue).</param>
        internal bool HasValue(RecipeQuestion question, object value)
        {
            return FindValue(question, value) != null;
        }

        private RecipeQuestionValue? FindValue(RecipeQuestion question, object value)
        {
            return selection.Steps.FindValues(Recipe, question).FirstOrDefault(candidate => Equals(candidate.Value, value));
        }

        /// <summary>
        /// Makes a choice, or answers a question before a run, and marks the steps whose values did not go with it.
        /// </summary>
        /// <param name="question">The question to which the choice is the answer.</param>
        /// <param name="chosen">The recipe with the choice.</param>
        /// <param name="belongsToEvent">Whether the answer belongs to the event, so that it decides nothing in the recipe.</param>
        internal void Choose(RecipeQuestion question, Recipe chosen, bool belongsToEvent = false)
        {
            RecipeStep[] movedSteps = selection.Choose(question, chosen, isAnswer: IsAsking || belongsToEvent).Select(RecipeSteps.StepOf).ToArray();
            foreach (RecipeStepViewModel other in Steps.Where(other => other != SelectedStep && movedSteps.Contains(other.Step)))
                other.HasMoved = true;
        }

        /// <summary>
        /// Tells whether the application asks a question each time. A question that the user decides stays among the questions of the run.
        /// </summary>
        /// <param name="question">The question.</param>
        /// <param name="isAsked">Whether it asks the question.</param>
        internal void Ask(RecipeQuestion question, bool isAsked)
        {
            if (!isAsked) {
                RecipeQuestion[] decided = selection.Steps.FindFollowers(Recipe, question).Append(question).ToArray();
                questionsKeptInSight.UnionWith(Steps.SelectMany(step => step.Questions).Where(IsAmongQuestions).Select(among => among.Question).Intersect(decided));
            }
            selection.Ask(question, isAsked);
        }

        /// <summary>Whether the application always asks for a confirmation before the run.</summary>
        public bool AsksConfirmation
        {
            get => Recipe.AsksConfirmation;
            set {
                if (value != AsksConfirmation)
                    selection.AskConfirmation(value);
            }
        }

        // ===== The courses, which belong to the event =====

        // The courses that the user has selected for the recipe, or null for all the courses.
        private CourseSelection? SelectedCourses => getEventChoices()?.FindCourses(Recipe);

        /// <summary>Whether the user has selected the courses. If not, all the courses go out.</summary>
        internal bool HasSelectedCourses => SelectedCourses != null;

        /// <summary>The courses that go out.</summary>
        internal CourseSelection Courses
        {
            get {
                if (!HasEvent)
                    return new CourseSelection(Array.Empty<Id<Course>>(), isAllCourses: true);
                return SelectedCourses?.WithAllControls(Recipe.HasAllControls) ?? CourseSelection.AllOf(Controller!.GetEventDB(), Recipe.HasAllControls);
            }
        }

        /// <summary>
        /// Selects the courses for the recipe. Single courses belong to the event.
        /// </summary>
        /// <param name="courses">The courses, or null for all the courses.</param>
        internal void SelectCourses(CourseSelection? courses)
        {
            getEventChoices()?.Remember(Recipe, courses?.WithAllControls(false));
            Choose(RecipeQuestion.Courses, Recipe.WithValue(RecipeQuestion.Courses, (courses != null) ? CourseRange.SelectedCourses : CourseRange.AllCourses), belongsToEvent: courses != null);
        }

        /// <summary>
        /// Makes the request of the recipe, with the courses and the name of the file of the event.
        /// </summary>
        public PrintAndExportRequest CreateRequest()
        {
            PrintAndExportRequest request = Recipe.CreateRequest(Courses);
            request.RouteSettings.FileName = getEventChoices()?.FindFileName(Recipe);
            request.ShowsProgress = true;
            return request;
        }

        // ===== The steps =====

        // The parts of the steps.
        private readonly PrintAndExportTabViewModel[] tabs;

        /// <summary>The steps of the recipe in their order.</summary>
        public IReadOnlyList<RecipeStepViewModel> Steps { get; }

        /// <summary>The step whose choices the panel shows, or the confirmation.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(SelectedRecipeStep))]
        private RecipePanelStepViewModel selectedStep;

        partial void OnSelectedStepChanged(RecipePanelStepViewModel? oldValue, RecipePanelStepViewModel newValue)
        {
            if (oldValue != null)
                oldValue.IsSelected = false;
            if (newValue != null) {
                newValue.IsSelected = true;
                newValue.HasMoved = false;
            }
            ShowPlaceOfStep();
            DestinationTab.Files.ShowFiles();
        }

        /// <summary>The step whose choices the panel shows, or null at the confirmation.</summary>
        public RecipeStepViewModel? SelectedRecipeStep => SelectedStep as RecipeStepViewModel;

        /// <summary>The content.</summary>
        public RecipeContentStepViewModel ContentStep { get; }

        /// <summary>The medium.</summary>
        public RecipeOptionsStepViewModel MediumStep { get; }

        /// <summary>The map colors.</summary>
        public RecipeMapColorsStepViewModel MapColorsStep { get; }

        /// <summary>The colorants.</summary>
        public RecipeColorantsStepViewModel ColorantsStep { get; }

        /// <summary>Who makes the dots.</summary>
        public RecipeOptionsStepViewModel RasterizingStep { get; }

        /// <summary>The depth reduction methods.</summary>
        public RecipeDepthReductionStepViewModel DepthReductionStep { get; }

        /// <summary>The presentation device, and the connection to it with the print job or the files.</summary>
        public PrintDestinationTabViewModel DestinationTab { get; }

        /// <summary>The formats, with the settings of the selected one.</summary>
        public PrintFormatTabViewModel FormatTab { get; }

        /// <summary>The choices of the page.</summary>
        public PrintPageTabViewModel PageTab { get; }

        // ===== The choices that the parts of the steps show =====

        /// <summary>The route.</summary>
        public PrintRoute Route => selection.Steps.FindRoute(Recipe);

        /// <summary>The settings of the route for the open event, which a part changes in place before it calls Update.</summary>
        public RouteSettings Settings { get; private set; } = new RouteSettings();

        /// <summary>The folders of the open event. Without an event, as in the designer, the current folder is in their place.</summary>
        internal EventFolders Folders => HasEvent ? runner.Folders : new EventFolders("Event", null);

        /// <summary>The connections, in the order in which the user sees them.</summary>
        internal IReadOnlyList<DeviceConnection> Connections => runner.Connections;

        /// <summary>
        /// Finds the routes of the content by each connection in each format. Those of the courses and of the map are together.
        /// </summary>
        internal IReadOnlyList<PrintRoute> FindRoutes()
        {
            return runner.FindRoutes(Recipe.Content.FindAlternatives().ToArray());
        }

        /// <summary>
        /// Takes the choices that a part of a step has changed.
        /// </summary>
        /// <param name="tab">The part.</param>
        internal void Update(PrintAndExportTabViewModel tab)
        {
            // The settings that a part changes at a time belong to one question.
            RouteSettings changed = Settings, former = loadedSettings;
            isTabChanging = true;
            try {
                foreach (RecipeQuestion question in RecipeSteps.AllQuestions.Where(question => !Recipe.HaveSameSettings(changed, former, question)))
                    Choose(question, Recipe with { RouteSettings = changed.TakeUnchangedFrom(former, Recipe.RouteSettings) }, belongsToEvent: changed.FileName != former.FileName && RememberFileName(changed.FileName));
            }
            finally {
                isTabChanging = false;
            }
        }

        // Remembers the name of the file with the event. The default name and an empty one are no names of the user.
        // fileName: the name in the field.
        // returns: whether the user has written a name.
        private bool RememberFileName(string fileName)
        {
            bool isWritten = !string.IsNullOrWhiteSpace(fileName) && fileName != CreateDefaultSettings().FileName;
            getEventChoices()?.Remember(Recipe, isWritten ? fileName : null);
            return isWritten;
        }

        /// <summary>
        /// Shows another printer, which the user has selected. The recipe does not have the printer.
        /// </summary>
        internal void FollowPrinter()
        {
            ShowSteps(isShownByTab: false);
        }

        /// <summary>
        /// Tells whether the user sees the choices of a step.
        /// </summary>
        /// <param name="step">The step.</param>
        internal bool IsStepShown(RecipeStep step)
        {
            return IsShown && SelectedRecipeStep?.Step == step;
        }

        /// <summary>
        /// Creates the default settings of the route for the open event.
        /// </summary>
        internal RouteSettings CreateDefaultSettings()
        {
            return CompleteSettings(new RouteSettings());
        }

        /// <summary>
        /// Finds the files that the request writes, or none when something prevents them.
        /// </summary>
        internal IReadOnlyList<string> FindFiles()
        {
            return (HasEvent && !hasObstacle) ? runner.FindFiles(CreateRequest()) : Array.Empty<string>();
        }

        // The settings of the route for the open event.
        // settings: the settings of the recipe.
        private RouteSettings CompleteSettings(RouteSettings settings)
        {
            return HasEvent ? runner.CompleteSettings(Route, settings) : settings;
        }

        // ===== The panel =====

        /// <summary>Whether the panel shows.</summary>
        [ObservableProperty]
        private bool isShown;

        partial void OnIsShownChanged(bool value)
        {
            if (value) {
                ShowSteps(isShownByTab: false);
                return;
            }

            hiddenQuestions = IsAsking ? (SelectedStep, ShowsAllSteps, questionsKeptInSight.ToArray()) : null;
            IsAsking = false;
            failure = null;
            KeepRecipes();
            selection.EndOneRun();
        }

        // Shows the panel.
        // isAsking: whether it asks the user before a run.
        // showsAllSteps: whether it shows all the steps, and not only the questions.
        // step: the step with which it opens, or null for the first one.
        // keptInSight: the questions that are among those of the run although the application does not ask them.
        private void Open(bool isAsking, bool showsAllSteps, RecipePanelStepViewModel? step, params RecipeQuestion[] keptInSight)
        {
            (IsAsking, ShowsAllSteps) = (isAsking, showsAllSteps);
            questionsKeptInSight.Clear();
            questionsKeptInSight.UnionWith(keptInSight);
            if (IsShown)
                ShowSteps(isShownByTab: false);
            else
                IsShown = true;
            SelectedStep = (step != null && ShownSteps.Contains(step)) ? step : ShownSteps[0];
        }

        /// <summary>What the route does to the pages.</summary>
        [ObservableProperty]
        private IReadOnlyList<TextReference> effects = Array.Empty<TextReference>();

        /// <summary>
        /// Shows all the steps of the selected recipe, in which the user changes it.
        /// </summary>
        [RelayCommand(CanExecute = nameof(HasRecipe))]
        private void Edit()
        {
            hiddenQuestions = null;
            Open(isAsking: false, showsAllSteps: true, SelectedStep);
        }

        private bool HasRecipe => selection.Recipe != null;

        /// <summary>
        /// Hides the panel. The recipe keeps its changes and its answers.
        /// </summary>
        [RelayCommand]
        private void Hide()
        {
            IsShown = false;
        }

        private string? shownKey;               // The key of the recipe that the panel shows, or null for the default view.
        private string shownName = "";          // The name of the recipe. The field of the name follows it until the user edits the field.
        private (EventDB, long)? shownEvent;    // The state of the event that the panel shows.
        private EventDB? followedEvent;         // The event whose courses and file names the recipes have.
        private bool isGettingAnotherName;      // Does the recipe get another name, so that the panel goes on with it?

        // Shows the selected recipe, after something in it has changed or another one is selected. The panel is hidden when another recipe
        // is selected.
        private void ShowRecipe()
        {
            bool isOther = selection.Recipe?.Key != shownKey && !isGettingAnotherName;
            if (isGettingAnotherName)
                getEventChoices()?.Copy(Recipe, selection.Recipe!);
            shownKey = selection.Recipe?.Key;
            Recipe = selection.Recipe ?? Recipe;
            failure = null;
            if (isOther) {
                IsShown = false;
                hiddenQuestions = null;
                Notice = null;
                ShowsAllSteps = true;
                ListSteps();
                SelectedStep = Steps[0];
                foreach (RecipeStepViewModel step in Steps)
                    step.HasMoved = false;
            }
            if (IsShown)
                ShowSteps(isShownByTab: isTabChanging && Route == shownRoute);

            EditCommand.NotifyCanExecuteChanged();
            OnPropertyChanged(nameof(AsksConfirmation));
            ShowNames(isOther || isGettingAnotherName);
        }

        // Shows the values of the recipe in the steps, and what the route does. The panel shows them only while the user sees it.
        // isShownByTab: whether the tab in which the user has made a choice shows it already.
        private void ShowSteps(bool isShownByTab)
        {
            shownEvent = FindEventState();
            shownRoute = Route;
            RouteSettings settings = Recipe.RouteSettings;
            settings.FileName = getEventChoices()?.FindFileName(Recipe);
            Settings = CompleteSettings(settings);
            loadedSettings = Settings.Clone();

            if (!isShownByTab) {
                foreach (PrintAndExportTabViewModel tab in tabs)
                    tab.ShowRoute();
            }
            foreach (RecipeStepViewModel step in Steps)
                step.Refresh();
            ConfirmationStep.Refresh();
            ShowFindings();
            ListSteps();
            DestinationTab.Files.ShowFiles();
            Effects = RequestDialogs.DescribeEffects(Route, Settings, Route.DrawsPresentation ? Recipe.Look : null).ToArray();
            OnPropertyChanged(nameof(HelpTopic));
            OnPropertyChanged(nameof(RecipeName));
        }

        /// <summary>
        /// Shows the name of the recipe and of the devices, after another recipe is selected, or after the name of the recipe or the language of the
        /// user interface changed.
        /// </summary>
        /// <param name="replacesEdits">Whether the name replaces the one that the user has written into the field.</param>
        internal void ShowNames(bool replacesEdits = false)
        {
            string newName = Recipe.DisplayName ?? "";
            if (replacesEdits || Name == shownName)
                Name = newName;
            shownName = newName;
            OnPropertyChanged(nameof(RecipeName));
            DestinationTab.TargetDevice.ShowRoute();
            ShowSaving();
        }

        /// <summary>
        /// Shows the courses of the event, and the settings of the route for it, after the event may have changed.
        /// </summary>
        internal void ShowEvent()
        {
            if (followedEvent != Controller?.GetEventDB()) {
                followedEvent = Controller?.GetEventDB();
                selection.FollowEvent();
            }
            if (IsShown && shownEvent != FindEventState())
                ShowSteps(isShownByTab: false);
        }

        // The event and the number of its last change, or null without an event.
        private (EventDB, long)? FindEventState()
        {
            return (Controller?.GetEventDB() is EventDB eventDB) ? (eventDB, eventDB.ChangeNum) : null;
        }

        // ===== The name and the saving =====

        /// <summary>Whether the panel has the name and the commands that save: always with all the steps, and with the questions when the user has changed the recipe.</summary>
        public bool HasNameRow => ShowsAllSteps || (selection.IsChanged && !Recipe.IsForOneRun);

        /// <summary>The name in the field of the panel, by which Save saves the recipe.</summary>
        [ObservableProperty]
        private string name = "";

        partial void OnNameChanged(string value)
        {
            ShowSaving();
        }

        // The recipe that has the name in the field, or null.
        private Recipe? RecipeOfName => selection.Recipes.FindByName(Name);

        // Can a recipe have the name in the field? The default view has a name of its own.
        private bool IsNamePossible => Name.Trim().Length > 0 && !string.Equals(Name.Trim(), MiscText.DefaultViewName, StringComparison.CurrentCultureIgnoreCase);

        /// <summary>What the button that saves does with the name in the field: it saves the recipe, makes a new one or replaces another one.</summary>
        public TextReference SaveName
        {
            get {
                if (RecipeOfName is Recipe target && target.Key != Recipe.Key)
                    return RecipeNames.Of("replaceButton");
                return RecipeNames.Of((IsNamePossible && RecipeOfName == null && selection.SavedRecipe != null) ? "saveAsNewButton" : "saveButton");
            }
        }

        /// <summary>
        /// Saves the recipe by the name in the field.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanSave))]
        private void Save()
        {
            GiveName(() => selection.Save(Name));
        }

        private bool CanSave => HasRecipe && IsNamePossible && (RecipeOfName?.Key != Recipe.Key || selection.IsChanged);

        /// <summary>Whether the user can give the recipe the name in the field: it is a recipe of the user without changes, and no recipe has the name.</summary>
        public bool CanRename => HasRecipe && Recipe.Id == null && selection.SavedRecipe != null && !selection.IsChanged && IsNamePossible && RecipeOfName == null;

        /// <summary>
        /// Gives the recipe the name in the field.
        /// </summary>
        [RelayCommand]
        private void Rename()
        {
            if (CanRename)
                GiveName(() => selection.Rename(Name));
        }

        // Saves the recipe by another name. The panel stays as it is, with the choices that belong to the event.
        // save: saves the recipe.
        private void GiveName(Action save)
        {
            Recipe? former = selection.SavedRecipe;
            isGettingAnotherName = true;
            try {
                save();
            }
            finally {
                isGettingAnotherName = false;
            }
            if (former != null && former.Key != Recipe.Key)
                getEventChoices()?.ForgetChanges(former);
            KeepRecipes();
        }

        /// <summary>Whether the panel has the button that takes the changes back. It gives way to the button that renames, and to the one that restores a preset recipe when it does the same.</summary>
        public bool HasRevertButton => HasRecipe && selection.SavedRecipe != null && !CanRename && (Recipe.Id == null || selection.HasSavedChanges);

        /// <summary>
        /// Takes the changes of the recipe and of the name in the field back.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanRevert))]
        private void Revert()
        {
            getEventChoices()?.ForgetChanges(selection.SavedRecipe!);
            selection.Revert();
            ShowNames(replacesEdits: true);
        }

        private bool CanRevert => selection.IsChanged || Name.Trim() != Recipe.DisplayName;

        /// <summary>Whether the recipe is a preset recipe, which the user can restore and not delete.</summary>
        public bool IsPreset => HasRecipe && Recipe.Id != null;

        /// <summary>The name of the button that restores a preset recipe. It has three dots when the application asks before it.</summary>
        public TextReference RestoreName => RecipeNames.Of(selection.HasSavedChanges ? "restoreMenu" : "restoreButton");

        /// <summary>
        /// Deletes the recipe of the user, or makes a preset recipe again as the application has it. The user confirms the loss of what was
        /// saved.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanDelete))]
        private async Task Delete()
        {
            if (!IsPreset || selection.HasSavedChanges) {
                MessageBoxDialogViewModel question = new MessageBoxDialogViewModel {
                    Message = string.Format(IsPreset ? MiscText.RestoreRecipeQuestion : MiscText.DeleteRecipeQuestion, Recipe.DisplayName),
                    Buttons = MessageBoxButtons.YesNo, DefaultButton = MessageBoxButton.No, Icon = MessageBoxIcon.Question,
                };
                await Services.DialogService.ShowDialogAsync(question);
                if (question.ChosenButton != MessageBoxButton.Yes)
                    return;
            }

            selection.Delete();
            ShowNames(replacesEdits: true);
            KeepRecipes();
        }

        private bool CanDelete => HasRecipe && selection.SavedRecipe != null && (!IsPreset || selection.IsChanged || selection.HasSavedChanges);

        /// <summary>Raised when the user wants to give the recipe another name, so that the view moves to the field.</summary>
        public event Action? NameEditRequested;

        /// <summary>
        /// Shows the panel for another name of the recipe of the user.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanEditName))]
        private void EditName()
        {
            Edit();
            NameEditRequested?.Invoke();
        }

        private bool CanEditName => HasRecipe && Recipe.Id == null && selection.SavedRecipe != null && !selection.IsChanged;

        // Shows what the name in the field makes possible.
        private void ShowSaving()
        {
            OnPropertyChanged(nameof(HasNameRow));
            OnPropertyChanged(nameof(SaveName));
            OnPropertyChanged(nameof(CanRename));
            OnPropertyChanged(nameof(HasRevertButton));
            OnPropertyChanged(nameof(IsPreset));
            OnPropertyChanged(nameof(RestoreName));
            SaveCommand.NotifyCanExecuteChanged();
            RevertCommand.NotifyCanExecuteChanged();
            DeleteCommand.NotifyCanExecuteChanged();
            EditNameCommand.NotifyCanExecuteChanged();
        }

        /// <summary>
        /// Writes the recipes into the user settings file, with the answers of the user.
        /// </summary>
        private void KeepRecipes()
        {
            selection.Recipes.WriteTo(UserSettings.Current);
            UserSettings.Current.Save();
        }
    }
}
