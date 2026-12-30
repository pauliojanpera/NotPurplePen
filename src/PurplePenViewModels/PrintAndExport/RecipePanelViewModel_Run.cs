// RecipePanelViewModel_Run.cs
//
// The run of the selected recipe: the questions that the recipe panel asks before it, what prevents it, and what comes of it.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    public partial class RecipePanelViewModel
    {
        /// <summary>Asks the user about a map whose objects are not all drawn. The run goes on when the user accepts it.</summary>
        public Func<Task<bool>> ConfirmMapAsync { get; init; } = () => Task.FromResult(true);

        // ===== The steps that the panel shows =====

        // The decided steps that are among the questions: those that prevent the run or made it fail, and those that the user has decided
        // while the panel asks them.
        private readonly HashSet<RecipeStepViewModel> decidedStepsAmongQuestions = new HashSet<RecipeStepViewModel>();

        // Where the user was when the questions were hidden, or null when the panel begins with the first question.
        private (RecipePanelStepViewModel Step, bool ShowsAllSteps)? hiddenQuestions;

        /// <summary>The confirmation, which is after the questions of a recipe that asks for it.</summary>
        public RecipeConfirmationStepViewModel ConfirmationStep { get; }

        /// <summary>The steps that the user can open, in their order: all the steps, or the questions.</summary>
        public ObservableCollection<RecipePanelStepViewModel> ShownSteps { get; }

        /// <summary>Whether the panel asks the user before a run, so that it has the button that runs. If not, the user changes the recipe.</summary>
        [ObservableProperty]
        private bool isAsking;

        /// <summary>Whether the panel shows all the steps, and not only the questions.</summary>
        [ObservableProperty]
        private bool showsAllSteps;

        /// <summary>Whether the panel can change between all the steps and the questions.</summary>
        public bool CanShowQuestions => IsAsking && FindShownSteps(showsAllSteps: false).Any();

        /// <summary>What the button does that shows all the steps, or only the questions.</summary>
        public TextReference ShowStepsName => RecipeNames.Of(ShowsAllSteps ? "showQuestionsButton" : "showAllStepsButton");

        /// <summary>
        /// Shows all the steps, or only the questions.
        /// </summary>
        [RelayCommand]
        private void ToggleAllSteps()
        {
            ShowsAllSteps = !ShowsAllSteps;
            decidedStepsAmongQuestions.RemoveWhere(step => step.Obstacle == null);
            ListSteps();
        }

        /// <summary>Whether the steps are in a column beside the choices. The user can hide the column of several questions, and one question has none.</summary>
        public bool HasStepColumn => ShowsAllSteps || (CanHideStepColumn && UserSettings.Current?.ShowsRecipeSteps != false);

        /// <summary>Whether the user can hide the column of the steps, and show it again.</summary>
        public bool CanHideStepColumn => !ShowsAllSteps && ShownSteps.Count > 1;

        /// <summary>What the button does that hides or shows the column.</summary>
        public TextReference StepColumnName => RecipeNames.Of(HasStepColumn ? "hideSteps" : "showSteps");

        /// <summary>
        /// Hides the column of the steps, or shows it again. The user settings remember it.
        /// </summary>
        [RelayCommand]
        private void ToggleStepColumn()
        {
            UserSettings.Current.ShowsRecipeSteps = !UserSettings.Current.ShowsRecipeSteps;
            UserSettings.Current.Save();
            ShowPlaceOfStep();
        }

        /// <summary>Whether a step that has choices is after the selected one.</summary>
        public bool HasNextStep => FindStepBeside(1) != null;

        /// <summary>
        /// Opens the next step that has choices.
        /// </summary>
        [RelayCommand]
        private void Next()
        {
            SelectedStep = FindStepBeside(1) ?? SelectedStep;
        }

        private bool HasPreviousStep => FindStepBeside(-1) != null;

        /// <summary>
        /// Opens the step before the selected one.
        /// </summary>
        [RelayCommand(CanExecute = nameof(HasPreviousStep))]
        private void Back()
        {
            SelectedStep = FindStepBeside(-1) ?? SelectedStep;
        }

        // The nearest step that has choices after the selected one or before it, or null.
        // direction: 1 for the steps after it, or -1 for those before it.
        private RecipePanelStepViewModel? FindStepBeside(int direction)
        {
            int selected = ShownSteps.IndexOf(SelectedStep);
            IEnumerable<RecipePanelStepViewModel> beside = (direction > 0) ? ShownSteps.Skip(selected + 1) : ShownSteps.Take(selected).Reverse();
            return beside.FirstOrDefault(step => step.IsConcerned);
        }

        // The steps that the panel has now.
        // showsAllSteps: whether it shows all the steps.
        private IEnumerable<RecipePanelStepViewModel> FindShownSteps(bool showsAllSteps)
        {
            IEnumerable<RecipePanelStepViewModel> steps = Steps.Where(step => showsAllSteps || step.IsAsked || (step.IsConcerned && decidedStepsAmongQuestions.Contains(step)));
            return (IsAsking && Recipe.AsksConfirmation) ? steps.Append(ConfirmationStep) : steps;
        }

        // Brings the list of the steps up to date. When the selected step leaves it, the next one is selected.
        private void ListSteps()
        {
            RecipePanelStepViewModel[] steps = FindShownSteps(ShowsAllSteps).ToArray();
            if (steps.Length == 0) {
                ShowsAllSteps = true;
                steps = Steps.ToArray();
            }

            // The view keeps its selection while other steps come and go.
            RecipePanelStepViewModel[] order = Steps.Append<RecipePanelStepViewModel>(ConfirmationStep).ToArray();
            int FindPlace(RecipePanelStepViewModel step) => Array.IndexOf(order, step);
            foreach (RecipePanelStepViewModel step in steps.Except(ShownSteps).ToArray())
                ShownSteps.Insert(ShownSteps.Count(shown => FindPlace(shown) < FindPlace(step)), step);
            if (!steps.Contains(SelectedStep))
                SelectedStep = steps.FirstOrDefault(step => FindPlace(step) > FindPlace(SelectedStep)) ?? steps.Last();
            foreach (RecipePanelStepViewModel step in ShownSteps.Except(steps).ToArray())
                ShownSteps.Remove(step);

            OnPropertyChanged(nameof(CanShowQuestions));
            OnPropertyChanged(nameof(ShowStepsName));
            OnPropertyChanged(nameof(HasNameRow));
            ShowPlaceOfStep();
        }

        /// <summary>Whether the user tells if the application asks the selected step each time. A recipe for one run has no next time, unless the user saves it.</summary>
        public bool HasAskChoice => SelectedRecipeStep?.IsConcerned == true && (ShowsAllSteps || !Recipe.IsForOneRun);

        // Shows what is beside the selected step.
        private void ShowPlaceOfStep()
        {
            OnPropertyChanged(nameof(HasAskChoice));
            OnPropertyChanged(nameof(HasStepColumn));
            OnPropertyChanged(nameof(CanHideStepColumn));
            OnPropertyChanged(nameof(StepColumnName));
            OnPropertyChanged(nameof(HasNextStep));
            OnPropertyChanged(nameof(RunName));
            BackCommand.NotifyCanExecuteChanged();
        }

        // ===== What prevents the run =====

        // Why the last run failed, or null after the user has changed something.
        private string? failure;

        // Does something prevent the run?
        private bool hasObstacle;

        /// <summary>What prevents the run, or what the user may want to know of its result. After a failed run, the first one tells why it failed.</summary>
        [ObservableProperty]
        private IReadOnlyList<OutputFinding> findings = Array.Empty<OutputFinding>();

        // Checks the request, and shows what the check found. A step that prevents the run is among the questions.
        private void ShowFindings()
        {
            IReadOnlyList<PrintAndExportFinding> found = HasEvent ? runner.Check(CreateRequest()) : Array.Empty<PrintAndExportFinding>();
            hasObstacle = found.Any(finding => finding.IsObstacle);
            foreach (RecipeStepViewModel step in Steps) {
                PrintAndExportFinding? obstacle = found.FirstOrDefault(finding => finding.IsObstacle && finding.Step == step.Step);
                step.Obstacle = (obstacle != null) ? TextReference.Literal(obstacle.Message) : null;
            }
            decidedStepsAmongQuestions.UnionWith(Steps.Where(step => step.Obstacle != null));

            IEnumerable<OutputFinding> shown = found.Select(finding => new OutputFinding(TextReference.Literal(finding.Message), finding.IsObstacle, finding.IsOfMapColorIdentification));
            Findings = ((failure != null) ? shown.Prepend(new OutputFinding(TextReference.Literal(failure), IsObstacle: true, IsOfMapColorIdentification: false)) : shown).ToArray();
            RunCommand.NotifyCanExecuteChanged();
        }

        // ===== The run =====

        /// <summary>Whether a run goes on. Meanwhile, the user can change nothing in the panel.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(RunCommand))]
        private bool isRunning;

        /// <summary>What came of the last run, or null. The main window tells it for a short time.</summary>
        [ObservableProperty]
        private TextReference? notice;

        // Does the user have to see the confirmation before the run?
        private bool NeedsConfirmation => Recipe.AsksConfirmation && SelectedStep != ConfirmationStep;

        /// <summary>What the button of the panel does to the destination. Three dots tell that the confirmation comes first.</summary>
        public TextReference RunName => NeedsConfirmation ? RecipeNames.Of("withDots", RecipeNames.OfAction(Route.Destination)) : RecipeNames.OfAction(Route.Destination);

        /// <summary>
        /// Runs the recipe with the present answers, or opens the confirmation that the recipe asks for.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanRun))]
        private async Task Run()
        {
            if (NeedsConfirmation)
                SelectedStep = ConfirmationStep;
            else
                await RunRecipeAsync();
        }

        private bool CanRun => HasEvent && IsAsking && !hasObstacle && !IsRunning;

        /// <summary>
        /// Runs the recipe when the application asks nothing and nothing prevents the run. Otherwise, asks the user, from where the user was
        /// when the questions were hidden. Questions that show already are hidden.
        /// </summary>
        internal async Task RunOrAskAsync()
        {
            if (IsAsking)
                IsShown = false;
            else if (RecipeNames.AsksSomething(Recipe, selection.Steps) || runner.Check(CreateRequest()).Any(finding => finding.IsObstacle))
                Open(isAsking: true, hiddenQuestions?.ShowsAllSteps == true, hiddenQuestions?.Step);
            else
                await RunRecipeAsync();
        }

        /// <summary>
        /// Asks the choices of a command of the menu before one run. After the run, or when the user hides the panel, what is selected now is
        /// selected again.
        /// </summary>
        /// <param name="recipe">The recipe of the command, with its content, its look, its destination and its format, and with the steps that it asks.</param>
        internal void AskForOneRun(Recipe recipe)
        {
            IsShown = false;
            recipe = recipe with { IsForOneRun = true };
            selection.SelectForOneRun(getEventChoices()?.Begin(recipe) ?? recipe, PrintAndExportMemory.ReadFrom(UserSettings.Current));

            // The panel opens in the step whose value did not go with the look.
            Open(isAsking: true, showsAllSteps: false, Steps.FirstOrDefault(step => !Equals(Recipe.GetValue(step.Step), recipe.GetValue(step.Step))));
        }

        // Runs the recipe. After a completed run, the panel is hidden, and the main window tells what came of the run. After a failed one, the
        // panel tells the reason. A hidden panel opens for it in the step that has the printer or the files. When the user cancels the run, the
        // panel stays as it was.
        private async Task RunRecipeAsync()
        {
            PrintRoute route = Route;
            PrintAndExportRequest request = CreateRequest();
            Notice = null;
            failure = null;
            if (IsShown)
                ShowFindings();
            IsRunning = true;
            try {
                PrintAndExportResult? result = await RequestDialogs.RunAsync(runner, request, ConfirmMapAsync);
                if (result == null)
                    return;

                Remember(route, request);
                if (result.Status == PrintAndExportStatus.Completed) {
                    IsShown = false;
                    hiddenQuestions = null;
                    Notice = DescribeResult(request, result);
                }
                else if (!result.IsCancelled) {
                    failure = RequestDialogs.DescribeFailure(Controller!, request) + " " + result.Error.Message;
                    if (IsShown)
                        ShowFindings();
                    else
                        Open(isAsking: true, showsAllSteps: false, Steps.Single(step => step.Step == ((route.Destination.Kind == PrintDestinationKind.Printer) ? RecipeStep.Destination : RecipeStep.JobAndFiles)));
                }
            }
            finally {
                IsRunning = false;
            }
        }

        // Remembers the choices of a request for a new recipe and for the next command of the menu: the settings of the route in the user
        // settings, and the courses and the name of the file with the event. The recipe has the answers already.
        // route: the route.
        // request: the request that ran on it.
        private void Remember(PrintRoute route, PrintAndExportRequest request)
        {
            getEventChoices()?.Remember(request);
            request.RouteSettings = runner.CompleteSettings(route, request.RouteSettings);
            PrintAndExportMemory memory = PrintAndExportMemory.ReadFrom(UserSettings.Current);
            memory.Remember(request);
            memory.WriteTo(UserSettings.Current);
            UserSettings.Current.Save();
        }

        // Tells what came of a completed request: the file, the number of the files with their folder, or what went to the printer.
        private static TextReference DescribeResult(PrintAndExportRequest request, PrintAndExportResult result)
        {
            if (request.Destination == PrintDestination.Printer.Id) {
                return RecipeNames.Of("isSentForPrinting", TextReference.Line(new[] { RecipeNames.OfContent(request.Content), RecipeNames.OfCourseCount(request.Courses.CourseCount) }));
            }
            return (result.Files.Count == 1) ? RecipeNames.Of("fileIsWritten", result.Files[0])
                                             : RecipeNames.Of("filesAreWritten", result.Files.Count, Path.GetDirectoryName(result.Files.FirstOrDefault()) ?? "");
        }
    }
}
