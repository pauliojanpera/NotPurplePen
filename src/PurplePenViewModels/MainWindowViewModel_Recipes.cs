// MainWindowViewModel_Recipes.cs
//
// The selected recipe in the main window: the button and the menu of the toolbar that run and select a recipe, the panel that changes
// it, the submenu Presentation of the View menu, and the look that the map view shows and the status bar tells.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PurplePen.MapModel;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    public partial class MainWindowViewModel
    {
        // The prints and the exports of the open event.
        private PrintAndExportRunner printAndExportRunner = new PrintAndExportRunner(null, null, null);

        // The language of the names of the recipes that the toolbar shows, or null when the recipes have changed after it.
        private string? languageOfRecipeNames;

        /// <summary>The panel of the selected recipe.</summary>
        [ObservableProperty]
        private RecipePanelViewModel recipePanel = new RecipePanelViewModel();

        // What is selected: a recipe with its changes, or the default view.
        private RecipeSelection RecipeSelection => RecipePanel.Selection;

        /// <summary>Whether a recipe is selected. If not, the default view is.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(RunRecipeCommand))]
        private bool hasRecipe;

        /// <summary>
        /// The text of the button that runs the recipe: its name, or what it does when it has changes or no name. Three dots tell that the
        /// application asks something before the run. With the default view, it is the name of the view.
        /// </summary>
        [ObservableProperty]
        private TextReference runName = TextReference.Literal("");

        /// <summary>The name of the recipe, with a mark when it has changes, or the name of the default view.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(RunTip))]
        private TextReference selectedName = TextReference.Literal("");

        /// <summary>The tip of the button that runs the recipe: the name of the recipe, or that a press hides the questions.</summary>
        public TextReference RunTip => RecipePanel.IsAsking ? RecipeNames.Of("hideChoices") : SelectedName;

        /// <summary>The entries of the menu that selects a recipe.</summary>
        [ObservableProperty]
        private IReadOnlyList<RecipeMenuEntry> recipeMenu = Array.Empty<RecipeMenuEntry>();

        // Which items of the submenu Presentation are checked. A click changes the check mark of its item itself, and the update sets it right.

        /// <summary>Whether the default view is selected.</summary>
        [ObservableProperty]
        private bool defaultViewChecked;

        /// <summary>Whether the recipe for plate printing is selected and has no changes.</summary>
        [ObservableProperty]
        private bool platePrintingChecked;

        /// <summary>Whether the recipe in process tones is selected and has no changes.</summary>
        [ObservableProperty]
        private bool processTonesChecked;

        /// <summary>Whether the screened recipe is selected and has no changes.</summary>
        [ObservableProperty]
        private bool screenedLaserPrintingChecked;

        /// <summary>What the map view shows, as the status bar tells it.</summary>
        [ObservableProperty]
        private IReadOnlyList<TextReference> lookDescription = Array.Empty<TextReference>();

        /// <summary>Whether the map view shows the bits of a target device, to which the intensity and the quality of the map do not apply.</summary>
        [ObservableProperty]
        private bool isMapScreened;

        /// <summary>Whether the user can add control descriptions to a course: the map view shows them.</summary>
        [ObservableProperty, NotifyCanExecuteChangedFor(nameof(AddDescriptionsCommand))]
        private bool canAddDescriptions = true;

        /// <summary>
        /// Tells how many palette colors of the map are not identified, when the look uses the answers of the user, or null when there is
        /// nothing to tell. The map view shows these colors with their own numbers and with the depth reduction methods of their uses.
        /// </summary>
        [ObservableProperty]
        private TextReference? unidentifiedMapColors;

        // Make the panel for the event of the controller. The default view is selected at first.
        private void InitializeRecipes()
        {
            printAndExportRunner = new PrintAndExportRunner(controller, symbolDB, Services.DocumentPrinting);
            RecipePanel = new RecipePanelViewModel(controller, Services.DocumentPrinting, printAndExportRunner, Recipes.ReadFrom(UserSettings.Current), FindEventChoices) {
                ConfirmMapAsync = () => CheckForNonRenderableObjects(false, true), IdentifyMapColorsAsync = IdentifyMapColors, EditDevicesAsync = ShowSettingsDialog,
            };
            RecipePanel.PropertyChanged += RecipePanel_PropertyChanged;
            RecipeSelection.Changed += ShowRecipe;
            ShowRecipe();
        }

        private void RecipePanel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(RecipePanelViewModel.IsShown))
                UpdateMapColors();
            else if (e.PropertyName == nameof(RecipePanelViewModel.IsAsking))
                OnPropertyChanged(nameof(RunTip));
            else if (e.PropertyName == nameof(RecipePanelViewModel.IsRunning))
                RunRecipeCommand.NotifyCanExecuteChanged();
        }

        // Show the selected recipe, or the default view, in the map view, in the status bar and in the toolbar.
        private void ShowRecipe()
        {
            HasRecipe = RecipeSelection.Recipe != null;
            NameRecipe();
            ShowPageCommand.NotifyCanExecuteChanged();
            languageOfRecipeNames = null;

            LookDescription = RecipeNames.DescribeLook(RecipeSelection.Look).ToArray();
            if (controller != null && (controller.Presentation != RecipeSelection.Look || controller.MapDisplay.Drawing.ScreenedView?.TargetDevice.Equals(RecipeSelection.TargetDevice) == false))
                ShowPresentation(RecipeSelection.Look);
        }

        // Name the selected recipe, or the default view, in the toolbar.
        private void NameRecipe()
        {
            if (RecipeSelection.Recipe is not Recipe recipe) {
                RunName = SelectedName = TextReference.Literal(MiscText.DefaultViewName);
                return;
            }

            bool isNamed = recipe.DisplayName != null, isChanged = RecipeSelection.IsChanged;
            TextReference name = isNamed ? TextReference.Literal(recipe.DisplayName) : RecipeNames.Of("unnamed");
            SelectedName = (isNamed && isChanged) ? TextReference.Line(new[] { name, RecipeNames.Of("isChanged") }) : name;
            RunName = RecipeNames.WithDots(isChanged ? RecipeNames.OfAction(recipe, RecipeSelection.Steps) : name, recipe, RecipeSelection.Steps);
        }

        // Update the menus of the recipes. The main window calls it when it is idle, and the entries change only when the recipes or the
        // language of the user interface have changed.
        private void UpdateRecipeMenus()
        {
            string language = CultureInfo.CurrentUICulture.Name;
            if (language != languageOfRecipeNames) {
                if (languageOfRecipeNames != null)
                    RecipePanel.ShowNames();
                languageOfRecipeNames = language;
                NameRecipe();
                RecipeMenu = CreateRecipeMenu().ToArray();
            }

            DefaultViewChecked = !HasRecipe;
            PlatePrintingChecked = IsUnchangedPreset(Recipe.PlatePrintingId);
            ProcessTonesChecked = IsUnchangedPreset(Recipe.ProcessTonesId);
            ScreenedLaserPrintingChecked = IsUnchangedPreset(Recipe.ScreenedLaserPrintingId);

            IsMapScreened = MapDisplay?.Drawing.ScreenedView != null;
            CanAddDescriptions = controller?.Presentation.HasControlDescriptions ?? true;
        }

        // Is a preset recipe selected, without changes?
        // id: the identifier of the recipe.
        private bool IsUnchangedPreset(string id)
        {
            return RecipeSelection.Recipe?.Id == id && !RecipeSelection.IsChanged;
        }

        private IEnumerable<RecipeMenuEntry> CreateRecipeMenu()
        {
            yield return RecipeMenuEntry.Selecting(TextReference.Literal(MiscText.DefaultViewName), new[] { RecipeNames.Of("defaultViewDescription") }, null, !HasRecipe, SelectRecipeCommand, null);

            yield return RecipeMenuEntry.Heading(RecipeNames.Of("presetRecipes"));
            foreach (Recipe recipe in RecipeSelection.Recipes.All.Where(recipe => recipe.Id != null))
                yield return CreateEntry(recipe);

            Recipe[] ofTheUser = RecipeSelection.Recipes.All.Where(recipe => recipe.Id == null).ToArray();
            if (RecipeSelection.NewRecipe != null)
                ofTheUser = ofTheUser.Append(RecipeSelection.NewRecipe).ToArray();
            if (ofTheUser.Length > 0)
                yield return RecipeMenuEntry.Heading(RecipeNames.Of("recipesOfTheUser"));
            foreach (Recipe recipe in ofTheUser)
                yield return CreateEntry(recipe);

            yield return RecipeMenuEntry.Line();
            yield return RecipeMenuEntry.Of(RecipeNames.Of("editMenu"), RecipePanel.EditCommand);
            yield return RecipeMenuEntry.Of(RecipeNames.Of("newMenu"), NewRecipeCommand);
            if (RecipePanel.IsPreset)
                yield return RecipeMenuEntry.Of(RecipePanel.RestoreName, RecipePanel.DeleteCommand);
            else if (HasRecipe) {
                yield return RecipeMenuEntry.Of(RecipeNames.Of("renameMenu"), RecipePanel.EditNameCommand);
                yield return RecipeMenuEntry.Of(RecipeNames.Of("deleteMenu"), RecipePanel.DeleteCommand);
            }
        }

        // Make the entry of a recipe, which tells the decisions that it has with its changes.
        // saved: the recipe as it is saved, or the new one.
        private RecipeMenuEntry CreateEntry(Recipe saved)
        {
            RecipeSteps steps = RecipeSelection.Steps;
            Recipe recipe = RecipeSelection.FindWithChanges(saved);
            TextReference name = (recipe.DisplayName != null) ? TextReference.Literal(recipe.DisplayName) : RecipeNames.Of("unnamed");
            TextReference? mark = !RecipeSelection.HasChanges(recipe) ? null : RecipeNames.Of((recipe.DisplayName != null) ? "isChanged" : "isNotSaved");
            return RecipeMenuEntry.Selecting(RecipeNames.WithDots(name, recipe, steps), RecipeNames.DescribeDecisions(recipe, steps).DefaultIfEmpty(RecipeNames.Of("isAskedEachTime")), mark,
                                             RecipeSelection.Recipe?.Key == recipe.Key, SelectRecipeCommand, saved);
        }

        // Update what the main window and the recipe panel tell of the palette colors of the map. The main window calls it after a change of
        // the event, and when the map view shows another look or the user opens the panel.
        private void UpdateMapColors()
        {
            bool usesAnswers = controller?.Presentation.UsesMapColorAnswers == true;
            if (controller == null || (!usesAnswers && !RecipePanel.IsShown)) {
                UnidentifiedMapColors = null;
                return;
            }

            IReadOnlyList<KeyValuePair<PaletteColorKey, MapColorAnswer?>> mapColors = controller.GetAnswersOfMapColors();
            int unidentified = mapColors.Count(color => color.Value == null);
            UnidentifiedMapColors = (usesAnswers && unidentified > 0) ? new TextReference("MainFrame_unidentifiedMapColors", unidentified) : null;
            RecipePanel.MapColors = mapColors;
        }

        // Show a presentation in the map view. The view of one whose dots NotPurplePen makes is that of the target device of the recipe.
        private void ShowPresentation(MapPresentation presentation)
        {
            controller?.ShowPresentation(presentation, RecipeSelection.TargetDevice);
            UpdateMapColors();
        }

        /// <summary>
        /// Selects a recipe with the changes that it has, or the default view.
        /// </summary>
        /// <param name="recipe">The recipe, or null for the default view.</param>
        [RelayCommand]
        private void SelectRecipe(Recipe? recipe)
        {
            RecipeSelection.Select(recipe);
        }

        /// <summary>
        /// Selects a preset recipe for its look, or the default view.
        /// </summary>
        /// <param name="id">The identifier of the recipe, or null for the default view.</param>
        [RelayCommand]
        private void SelectPresetRecipe(string? id)
        {
            RecipeSelection.Select((id != null) ? RecipeSelection.Recipes.FindPreset(id) : null);
        }

        /// <summary>
        /// Selects a new recipe, which asks each step until the user decides it, and shows its steps.
        /// </summary>
        [RelayCommand]
        private void NewRecipe()
        {
            RecipeSelection.SelectNew(RecipeSelection.Recipes.FindPreset(Recipe.ProcessTonesId), PrintAndExportMemory.ReadFrom(UserSettings.Current));
            RecipePanel.EditCommand.Execute(null);
        }

        /// <summary>
        /// Runs the selected recipe, or shows in the panel what the application asks before the run or what prevents it. The next press hides
        /// the questions.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanRunRecipe))]
        private async Task RunRecipe()
        {
            await RecipePanel.RunOrAskAsync();
        }

        private bool CanRunRecipe => HasRecipe && !RecipePanel.IsRunning;

        /// <summary>
        /// Shows the pages of the open course as they go out with the selected recipe, or what prevents it.
        /// </summary>
        [RelayCommand(CanExecute = nameof(HasPage))]
        private async Task ShowPage()
        {
            if (controller == null || RecipeSelection.CreateRequest(FindOpenCourse(controller)) is not PrintAndExportRequest request)
                return;

            PrintAndExportFinding? obstacle = printAndExportRunner.Check(request).FirstOrDefault(finding => finding.IsObstacle);
            if (obstacle != null)
                await ErrorMessage(obstacle.Message);
            else
                await RequestDialogs.ShowPreviewAsync(printAndExportRunner, controller, request);
        }

        private bool HasPage => RecipeSelection.Recipe is Recipe recipe && RecipeSelection.Steps.FindRoute(recipe).Template.HasPreview;

        // The course that is open in the main window, or all the controls, with the variation that is open.
        // controller: the controller.
        private static CourseSelection FindOpenCourse(Controller controller)
        {
            CourseDesignator openCourse = controller.CurrentCourseDesignator;
            Dictionary<Id<Course>, VariationChoices> variations = new Dictionary<Id<Course>, VariationChoices>();
            if (openCourse.IsVariation) {
                variations.Add(openCourse.CourseId, new VariationChoices {
                    Kind = VariationChoices.VariationChoicesKind.ChosenVariations, ChosenVariations = new List<string> { openCourse.VariationInfo.CodeString },
                });
            }
            return CourseSelection.Of(controller.GetEventDB(), new[] { openCourse.CourseId }, variations);
        }
    }
}
