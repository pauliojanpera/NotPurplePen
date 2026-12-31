// RecipeContentStepViewModel.cs
//
// The step of the content of a recipe: the course maps with what the map has beside the courses, the course data, the control descriptions or
// the punch cards.

using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The content that goes out, with its courses and its settings. The courses are all of them or those that the user selects for the open
    /// event. A recipe can decide to take all the courses, but single courses belong to the event, so the application always asks them.
    /// </summary>
    public sealed partial class RecipeContentStepViewModel : RecipeStepViewModel
    {
        /// <summary>
        /// Creates the step.
        /// </summary>
        /// <param name="panel">The panel.</param>
        internal RecipeContentStepViewModel(RecipePanelViewModel panel) : base(panel, RecipeStep.Content)
        {
            Contents = PrintAndExportOption.List(Enum.GetValues<PrintContent>().Select(content =>
                Panel.CreateOption(RecipeQuestion.Content, content, RecipeNames.OfContent(content), () => RecipeNames.DescribeContent(content))));
            SelectedCoursesOption = new PrintAndExportOption("RecipeCourses", RecipeNames.Of("selectedCourses"), () => HasSelectedCourses, () => HasSelectedCourses = true,
                                                             describeObstacle: () => Panel.DescribeObstacle(RecipeQuestion.Courses, CourseRange.SelectedCourses));
            Questions = new[] {
                ContentQuestion = new RecipeQuestionViewModel(panel, RecipeQuestion.Content, () => RecipeNames.OfContent(Recipe.Content)),
                CoursesQuestion = new RecipeQuestionViewModel(panel, RecipeQuestion.Courses, DescribeCourses),
                PartsOfMapQuestion = new RecipeQuestionViewModel(panel, RecipeQuestion.PartsOfMap, DescribePartsOfMap),
                DescriptionCopiesQuestion = new RecipeQuestionViewModel(panel, RecipeQuestion.DescriptionCopies, Enumerable.Empty<TextReference>),
                DescriptionAppearanceQuestion = new RecipeQuestionViewModel(panel, RecipeQuestion.DescriptionAppearance, Enumerable.Empty<TextReference>),
                PunchCardCopiesQuestion = new RecipeQuestionViewModel(panel, RecipeQuestion.PunchCardCopies, Enumerable.Empty<TextReference>),
                PunchCardAppearanceQuestion = new RecipeQuestionViewModel(panel, RecipeQuestion.PunchCardAppearance, Enumerable.Empty<TextReference>),
            };
        }

        // ===== The content =====

        /// <summary>What goes out.</summary>
        public RecipeQuestionViewModel ContentQuestion { get; }

        /// <summary>The contents.</summary>
        public IReadOnlyList<PrintAndExportOption> Contents { get; }

        private RouteTemplate Template => Panel.Route.Template;

        private ContentSettings Settings => Recipe.ContentSettings;

        // ===== The courses =====

        /// <summary>Which courses go out.</summary>
        public RecipeQuestionViewModel CoursesQuestion { get; }

        /// <summary>The event, or null in the designer.</summary>
        public EventDB? EventDB => Panel.Controller?.GetEventDB();

        /// <summary>The courses that go out.</summary>
        public CourseSelection Courses => Panel.Courses;

        /// <summary>Whether the route takes some of the variations of a course.</summary>
        public bool HasVariationSelection => Template.CourseChoices.HasFlag(CourseChoices.Variations);

        /// <summary>Whether all the courses go out. Setting true selects them.</summary>
        public bool HasAllCourses
        {
            get => !Panel.HasSelectedCourses;
            set {
                if (value && !HasAllCourses)
                    Panel.SelectCourses(null);
            }
        }

        /// <summary>The choice of all the courses, with their number.</summary>
        public TextReference AllCoursesChoice => RecipeNames.Of("allCourses", EventDB?.AllCourseIds.Count ?? 0);

        /// <summary>Whether the user selects the courses. Setting true starts with the courses that went out before, when the recipe can have selected ones.</summary>
        public bool HasSelectedCourses
        {
            get => Panel.HasSelectedCourses;
            set {
                if (value && !HasSelectedCourses && SelectedCoursesOption.IsAvailable)
                    Panel.SelectCourses(Courses);
            }
        }

        /// <summary>The choice of the courses that the user selects.</summary>
        public PrintAndExportOption SelectedCoursesOption { get; }

        /// <summary>
        /// Selects the courses, after the user has changed the selection or the variations.
        /// </summary>
        /// <param name="courseIds">The courses.</param>
        /// <param name="variationChoicesPerCourse">The variations of each course.</param>
        public void SelectCourses(Id<Course>[] courseIds, Dictionary<Id<Course>, VariationChoices> variationChoicesPerCourse)
        {
            if (EventDB != null && HasSelectedCourses)
                Panel.SelectCourses(CourseSelection.Of(EventDB, courseIds, variationChoicesPerCourse));
        }

        /// <summary>Whether the user selects all the controls apart from the courses. A route that takes the whole event always has them.</summary>
        public bool HasAllControlsChoice => Template.TakesSelectedCourses;

        /// <summary>Whether all the controls go out too, as a course of their own.</summary>
        public bool HasAllControls
        {
            get => Recipe.HasAllControls;
            set => Change(RecipeQuestion.Courses, HasAllControls, value, () => Recipe with { HasAllControls = value });
        }

        private IEnumerable<TextReference> DescribeCourses()
        {
            yield return HasAllCourses ? AllCoursesChoice : RecipeNames.OfCourseCount(Courses.CourseCount);
            if (HasAllControlsChoice && HasAllControls)
                yield return new TextReference("MiscText_AllControls");
        }

        // ===== What the map has beside the courses =====

        /// <summary>What the map has beside the courses.</summary>
        public RecipeQuestionViewModel PartsOfMapQuestion { get; }

        /// <summary>Whether the map has the base map.</summary>
        public bool HasBaseMap
        {
            get => Recipe.Look.HasBaseMap;
            set => Change(RecipeQuestion.PartsOfMap, HasBaseMap, value, () => Recipe with { Look = Recipe.Look with { HasBaseMap = value } });
        }

        /// <summary>Whether the map has the control descriptions that the courses place on it.</summary>
        public bool HasControlDescriptions
        {
            get => Recipe.Look.HasControlDescriptions;
            set => Change(RecipeQuestion.PartsOfMap, HasControlDescriptions, value, () => Recipe with { Look = Recipe.Look with { HasControlDescriptions = value } });
        }

        /// <summary>Whether the event has a course with several maps, which the route draws.</summary>
        public bool HasMapExchangeChoice => Template.DrawsPresentation && Panel.Controller?.AnyMultipart() == true;

        /// <summary>Whether the parts of a course with map exchanges are on one map.</summary>
        public bool HasMapExchangesOnOneMap
        {
            get => Settings.HasMapExchangesOnOneMap;
            set => ChangeSetting(RecipeQuestion.PartsOfMap, HasMapExchangesOnOneMap, value, settings => settings.HasMapExchangesOnOneMap = value);
        }

        private IEnumerable<TextReference> DescribePartsOfMap()
        {
            foreach (TextReference text in RecipeNames.DescribeMissingContent(Recipe.Look))
                yield return text;
            if (HasMapExchangeChoice && HasMapExchangesOnOneMap)
                yield return RecipeNames.Of("mapExchangesOnOneMap");
        }

        // ===== The control descriptions =====

        /// <summary>The number of the control descriptions.</summary>
        public RecipeQuestionViewModel DescriptionCopiesQuestion { get; }

        /// <summary>The layout of the descriptions, an index of CorePrintingCountKind.</summary>
        public int DescriptionLayoutIndex
        {
            get => (int)Settings.DescriptionLayout;
            set => ChangeIndex(RecipeQuestion.DescriptionCopies, DescriptionLayoutIndex, value, settings => settings.DescriptionLayout = (CorePrintingCountKind)value);
        }

        /// <summary>Whether the layout takes the number of descriptions for each course.</summary>
        public bool IsDescriptionCountEnabled => Settings.DescriptionLayout == CorePrintingCountKind.DescriptionCount;

        /// <summary>The least number of descriptions for each course.</summary>
        public decimal DescriptionCount
        {
            get => Settings.DescriptionCount;
            set => ChangeSetting(RecipeQuestion.DescriptionCopies, DescriptionCount, value, settings => settings.DescriptionCount = (int)value);
        }

        /// <summary>The kind and the size of the control descriptions.</summary>
        public RecipeQuestionViewModel DescriptionAppearanceQuestion { get; }

        /// <summary>The kind of the descriptions: 0 for the kind of each course, and then an index of DescriptionKind + 1.</summary>
        public int DescriptionKindIndex
        {
            get => (Settings.DescriptionKind is DescriptionKind kind) ? (int)kind + 1 : 0;
            set => ChangeIndex(RecipeQuestion.DescriptionAppearance, DescriptionKindIndex, value, settings => settings.DescriptionKind = (value == 0) ? null : (DescriptionKind)(value - 1));
        }

        /// <summary>The height of a line of the descriptions, in millimeters.</summary>
        public decimal DescriptionLineSize
        {
            get => (decimal)Settings.DescriptionLineSize;
            set => ChangeSetting(RecipeQuestion.DescriptionAppearance, DescriptionLineSize, value, settings => settings.DescriptionLineSize = (float)value);
        }

        // ===== The punch cards =====

        /// <summary>The number of the punch cards.</summary>
        public RecipeQuestionViewModel PunchCardCopiesQuestion { get; }

        /// <summary>The number of copies of the punch cards.</summary>
        public decimal PunchCardCopies
        {
            get => Settings.PunchCardCopies;
            set => ChangeSetting(RecipeQuestion.PunchCardCopies, PunchCardCopies, value, settings => settings.PunchCardCopies = (int)value);
        }

        /// <summary>The size and the layout of the punch cards.</summary>
        public RecipeQuestionViewModel PunchCardAppearanceQuestion { get; }

        /// <summary>The size of a box of a punch card, in millimeters.</summary>
        public decimal PunchBoxSize
        {
            get => (decimal)Settings.PunchBoxSize;
            set => ChangeSetting(RecipeQuestion.PunchCardAppearance, PunchBoxSize, value, settings => settings.PunchBoxSize = (float)value);
        }

        /// <summary>
        /// Shows the dialog of the layout of the punch cards, which changes the event.
        /// </summary>
        [RelayCommand]
        private async Task ShowPunchCardLayout()
        {
            if (Panel.Controller == null)
                return;

            PunchcardFormat format = Panel.Controller.GetPunchcardFormat();
            PunchCardLayoutDialogViewModel layout = new PunchCardLayoutDialogViewModel { PunchcardFormat = format };
            if (await Services.DialogService.ShowDialogAsync(layout) && !layout.PunchcardFormat.Equals(format))
                Panel.Controller.SetPunchcardFormat(layout.PunchcardFormat);
        }

        // ===== The changes =====

        // Makes a choice when the view gives another value than the present one.
        // question: the question to which the value is the answer.
        // oldValue: the present value.
        // newValue: the value of the view.
        // choose: makes the recipe with the value of the view.
        private void Change<T>(RecipeQuestion question, T oldValue, T newValue, Func<Recipe> choose)
        {
            if (!EqualityComparer<T>.Default.Equals(oldValue, newValue))
                Choose(question, choose());
        }

        // Changes a setting of the content when the view gives another value than the present one.
        // change: changes the settings.
        private void ChangeSetting<T>(RecipeQuestion question, T oldValue, T newValue, Action<ContentSettings> change)
        {
            Change(question, oldValue, newValue, () => {
                ContentSettings settings = Settings;
                change(settings);
                return Recipe with { ContentSettings = settings };
            });
        }

        // Changes a setting by the index of an item of a list. The view has no selected item while it loads, which changes nothing.
        private void ChangeIndex(RecipeQuestion question, int oldIndex, int newIndex, Action<ContentSettings> change)
        {
            if (newIndex >= 0)
                ChangeSetting(question, oldIndex, newIndex, change);
        }

        /// <inheritdoc/>
        internal override void ShowQuestions()
        {
            base.ShowQuestions();
            foreach (PrintAndExportOption option in Contents.Append(SelectedCoursesOption))
                option.Refresh();
            OnPropertyChanged(string.Empty);
        }
    }
}
