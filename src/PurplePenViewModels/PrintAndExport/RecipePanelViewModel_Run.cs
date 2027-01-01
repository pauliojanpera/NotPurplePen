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

        // The questions that are among those of the run although the application does not ask them: those whose answers prevent the run or made it
        // fail, those whose values in a command of the menu do not go with the look, and those that the user has decided while the panel asks them.
        private readonly HashSet<RecipeQuestion> questionsKeptInSight = new HashSet<RecipeQuestion>();

        // Where the user was when the questions were hidden, or null when the panel begins with the first question.
        private (RecipePanelStepViewModel Step, bool ShowsAllSteps, RecipeQuestion[] KeptInSight)? hiddenQuestions;

        /// <summary>The confirmation, which is after the questions of a recipe that asks for it.</summary>
        public RecipeConfirmationStepViewModel ConfirmationStep { get; }

        /// <summary>The steps that the user can open, in their order: all the steps, or those that have a question of the run.</summary>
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
            questionsKeptInSight.Clear();
            questionsKeptInSight.UnionWith(questionsWithObstacles);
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
            IEnumerable<RecipePanelStepViewModel> steps = Steps.Where(step => showsAllSteps || step.Questions.Any(IsAmongQuestions));
            return (IsAsking && Recipe.AsksConfirmation) ? steps.Append(ConfirmationStep) : steps;
        }

        // Is a question among those of the run?
        private bool IsAmongQuestions(RecipeQuestionViewModel question)
        {
            return question.State == RecipeQuestionState.Asked || (question.IsConcerned && questionsKeptInSight.Contains(question.Question));
        }

        /// <summary>
        /// Whether the panel shows a question in its step. Among all the steps, the questions that refine the answer to a main question of a new
        /// recipe come with the answer.
        /// </summary>
        /// <param name="question">The question.</param>
        internal bool IsShowing(RecipeQuestionViewModel question)
        {
            if (!ShowsAllSteps)
                return IsAmongQuestions(question);
            return question.IsConcerned && (question.IsMain || !IsWaitingForAnswer(FindMainQuestion(question.Question)));
        }

        // Has nobody answered a main question in a new recipe yet whose answer limits other questions, although it can have several?
        // question: the main question, or null.
        private bool IsWaitingForAnswer(RecipeQuestion? question)
        {
            return question is RecipeQuestion main && Recipe.GetValue(main) != null && IsUntouched(main) && GetState(main) == RecipeQuestionState.Asked;
        }

        // Brings the list of the steps and their questions up to date. When the selected step leaves it, the next one is selected.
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
            foreach (RecipeStepViewModel step in Steps)
                step.ShowQuestions();

            OnPropertyChanged(nameof(CanShowQuestions));
            OnPropertyChanged(nameof(ShowStepsName));
            OnPropertyChanged(nameof(HasNameRow));
            ShowPlaceOfStep();
        }

        /// <summary>Whether the questions have their flags. A recipe for one run has no next time, unless the user saves it.</summary>
        public bool HasFlags => ShowsAllSteps || !Recipe.IsForOneRun;

        // Shows what is beside the selected step.
        private void ShowPlaceOfStep()
        {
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

        // The questions whose answers prevent the run.
        private RecipeQuestion[] questionsWithObstacles = Array.Empty<RecipeQuestion>();

        /// <summary>
        /// Whether the answer to a question prevents the run.
        /// </summary>
        /// <param name="question">The question.</param>
        internal bool HasObstacle(RecipeQuestion question)
        {
            return questionsWithObstacles.Contains(question);
        }

        /// <summary>What prevents the run, or what the user may want to know of its result. After a failed run, the first one tells why it failed.</summary>
        [ObservableProperty]
        private IReadOnlyList<OutputFinding> findings = Array.Empty<OutputFinding>();

        // Checks the request, and shows what the check found. A question whose answer prevents the run is among those of the run.
        private void ShowFindings()
        {
            IReadOnlyList<PrintAndExportFinding> found = HasEvent ? runner.Check(CreateRequest()) : Array.Empty<PrintAndExportFinding>();
            hasObstacle = found.Any(finding => finding.IsObstacle);
            questionsWithObstacles = found.Where(finding => finding.IsObstacle).Select(finding => finding.Question).OfType<RecipeQuestion>().ToArray();
            questionsKeptInSight.UnionWith(questionsWithObstacles);
            foreach (RecipeStepViewModel step in Steps) {
                PrintAndExportFinding? obstacle = found.FirstOrDefault(finding => finding.IsObstacle && step.Questions.Any(question => question.Question == finding.Question));
                step.Obstacle = (obstacle != null) ? TextReference.Literal(obstacle.Message) : null;
            }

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

        /// <summary>What the button of the panel does. Three dots tell that the confirmation comes first.</summary>
        public TextReference RunName => NeedsConfirmation ? RecipeNames.Of("withDots", RecipeNames.OfAction(Route.Connection)) : RecipeNames.OfAction(Route.Connection);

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
                Open(isAsking: true, hiddenQuestions?.ShowsAllSteps == true, hiddenQuestions?.Step, hiddenQuestions?.KeptInSight ?? Array.Empty<RecipeQuestion>());
            else
                await RunRecipeAsync();
        }

        /// <summary>
        /// Asks the choices of a command of the menu before one run. After the run, or when the user hides the panel, what is selected now is
        /// selected again.
        /// </summary>
        /// <param name="recipe">The recipe of the command, with its content, its device, its connection, its format and its look, and with the questions that it asks.</param>
        internal void AskForOneRun(Recipe recipe)
        {
            IsShown = false;
            recipe = recipe with { IsForOneRun = true };
            selection.SelectForOneRun(getEventChoices()?.Begin(recipe) ?? recipe, PrintAndExportMemory.ReadFrom(UserSettings.Current));

            // The panel opens with the first question whose value does not go with the look, and tells why. The number of the files follows from the format.
            Recipe adapted = Recipe.WithoutEvent();
            RecipeQuestion[] moved = RecipeSteps.AllQuestions.Where(question => question != RecipeQuestion.FileDivision && !Equals(adapted.GetValue(question), recipe.GetValue(question))).ToArray();
            Open(isAsking: true, showsAllSteps: false, Steps.FirstOrDefault(step => step.Questions.Any(question => moved.Contains(question.Question))), moved);
        }

        // Runs the recipe. After a completed run, the panel is hidden, and the main window tells what came of the run. After a failed one, the
        // panel tells the reason. A hidden panel opens for it with the question of the printer or of the folder. When the user cancels the run, the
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
                        ShowSteps(isShownByTab: false);     // The run may have made the folder and some of the files.
                    else
                        Open(isAsking: true, showsAllSteps: false, step: null, (route.Connection == DeviceConnection.Direct) ? RecipeQuestion.Connection : RecipeQuestion.Folder);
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
            if (request.Connection == DeviceConnection.Direct) {
                TextReference content = RecipeNames.OfContent(request.Content);
                return RecipeNames.Of("isSentForPrinting", (request.Content == PrintContent.Map) ? content : TextReference.Line(new[] { content, RecipeNames.OfCourseCount(request.Courses.CourseCount) }));
            }
            return (result.Files.Count == 1) ? RecipeNames.Of("fileIsWritten", result.Files[0])
                                             : RecipeNames.Of("filesAreWritten", result.Files.Count, Path.GetDirectoryName(result.Files.FirstOrDefault()) ?? "");
        }
    }
}
