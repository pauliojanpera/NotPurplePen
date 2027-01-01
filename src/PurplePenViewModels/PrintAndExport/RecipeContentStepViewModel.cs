// RecipeContentStepViewModel.cs
//
// The step of the content of a recipe: the courses and the map, each with or without the other, the control descriptions or the punch cards.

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
            CoursesPart = CreatePart(PrintContent.Courses);
            MapPart = CreatePart(PrintContent.Map);
            SelectedCoursesOption = new PrintAndExportOption("RecipeCourses", RecipeNames.Of("selectedCourses"), () => HasSelectedCourses, () => HasSelectedCourses = true,
                                                             describeObstacle: () => Panel.DescribeObstacle(RecipeQuestion.Courses, CourseRange.SelectedCourses));
            Questions = new[] {
                ContentQuestion = new RecipeQuestionViewModel(panel, RecipeQuestion.Content, () => RecipeNames.OfContent(Recipe.Content)),
                CoursesQuestion = new RecipeQuestionViewModel(panel, RecipeQuestion.Courses, DescribeCourses, () => !HasParts),
                CourseDrawingQuestion = new RecipeQuestionViewModel(panel, RecipeQuestion.CourseDrawing, DescribeCourseDrawing, () => !HasParts),
                DescriptionCopiesQuestion = new RecipeQuestionViewModel(panel, RecipeQuestion.DescriptionCopies, Enumerable.Empty<TextReference>),
                DescriptionAppearanceQuestion = new RecipeQuestionViewModel(panel, RecipeQuestion.DescriptionAppearance, Enumerable.Empty<TextReference>),
                PunchCardCopiesQuestion = new RecipeQuestionViewModel(panel, RecipeQuestion.PunchCardCopies, Enumerable.Empty<TextReference>),
                PunchCardAppearanceQuestion = new RecipeQuestionViewModel(panel, RecipeQuestion.PunchCardAppearance, Enumerable.Empty<TextReference>),
            };
            Details = new ContentDetailsTabViewModel(panel, this);
            Contents = PrintAndExportOption.List(new[] { PrintContent.CoursesAndMap, PrintContent.Descriptions, PrintContent.PunchCards }.Select(CreateOption));
        }

        // ===== The content =====

        /// <summary>What goes out.</summary>
        public RecipeQuestionViewModel ContentQuestion { get; }

        /// <summary>The contents. The courses and the map are one of them, whose parts are below it.</summary>
        public IReadOnlyList<PrintAndExportOption> Contents { get; }

        // Creates the option of a content. That of the courses and the map is selected also while the content has only one of them.
        private PrintAndExportOption CreateOption(PrintContent content)
        {
            bool IsSelected() => content.FindAlternatives().Contains(Recipe.Content) && !Panel.IsUntouched(RecipeQuestion.Content);
            return new PrintAndExportOption("RecipeContent", RecipeNames.OfContent(content), IsSelected, () => Choose(RecipeQuestion.Content, Recipe.WithValue(RecipeQuestion.Content, content)),
                                            describeObstacle: () => IsSelected() ? null : Panel.DescribeObstacle(RecipeQuestion.Content, content), findPart: () => (ContentQuestion.IsShown && Details.IsShown) ? Details : null);
        }

        /// <summary>What refines the selected content.</summary>
        public ContentDetailsTabViewModel Details { get; }

        /// <summary>What refines the content when the application asks it without the content, or null.</summary>
        public ContentDetailsTabViewModel? DetailsAlone => (!ContentQuestion.IsShown && Details.IsShown) ? Details : null;

        // ===== The courses and the map =====

        /// <summary>Whether the user sees the courses and the map as parts of the content, each of which the content can lack.</summary>
        public bool HasParts => ContentQuestion.IsShown && Recipe.Content.HasCoursesOrMap() && !Panel.IsUntouched(RecipeQuestion.Content);

        /// <summary>Whether the courses go out.</summary>
        public ContentPart CoursesPart { get; }

        /// <summary>Whether the map goes out.</summary>
        public ContentPart MapPart { get; }

        // Creates the courses or the map as a part of the content.
        // part: the content that has the part alone.
        private ContentPart CreatePart(PrintContent part)
        {
            bool IsIncluded() => part.HasMap() ? Recipe.Content.HasMap() : Recipe.Content.HasCourses();
            return new ContentPart(RecipeNames.OfContent(part), IsIncluded, () => Choose(RecipeQuestion.Content, Recipe.WithValue(RecipeQuestion.Content, FindContentAfterChange(part))), () => {
                if (part.HasMap() && !IsIncluded() && !Panel.HasMap)
                    return TextReference.Literal(MiscText.EventHasNoMap);
                return (FindContentAfterChange(part) is PrintContent changed) ? Panel.DescribeObstacle(RecipeQuestion.Content, changed) : RecipeNames.Of("coursesOrMapIsNecessary");
            });
        }

        // The content after the user has included a part or left it out, or null when no part is left.
        private PrintContent? FindContentAfterChange(PrintContent part)
        {
            return PrintContentParts.Find(Recipe.Content.HasCourses() != part.HasCourses(), Recipe.Content.HasMap() != part.HasMap());
        }

        private PrintRoute Route => Panel.Route;

        private ContentSettings Settings => Recipe.ContentSettings;

        // ===== The courses =====

        /// <summary>Which courses go out.</summary>
        public RecipeQuestionViewModel CoursesQuestion { get; }

        /// <summary>The event, or null in the designer.</summary>
        public EventDB? EventDB => Panel.Controller?.GetEventDB();

        /// <summary>The courses that go out.</summary>
        public CourseSelection Courses => Panel.Courses;

        /// <summary>Whether the route takes some of the variations of a course.</summary>
        public bool HasVariationSelection => Route.CourseChoices.HasFlag(CourseChoices.Variations);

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
        public bool HasAllControlsChoice => Route.TakesSelectedCourses(Recipe.Content);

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

        // ===== The drawing of the courses =====

        /// <summary>What the drawing of the courses has.</summary>
        public RecipeQuestionViewModel CourseDrawingQuestion { get; }

        /// <summary>Whether the drawing has the control descriptions that the courses place on the map.</summary>
        public bool HasControlDescriptions
        {
            get => Recipe.Look.HasControlDescriptions;
            set => Change(RecipeQuestion.CourseDrawing, HasControlDescriptions, value, () => Recipe with { Look = Recipe.Look with { HasControlDescriptions = value } });
        }

        /// <summary>Whether the event has a course with several maps, which the route draws.</summary>
        public bool HasMapExchangeChoice => Route.DrawsPresentation && Panel.Controller?.AnyMultipart() == true;

        /// <summary>Whether the parts of a course with map exchanges are on one map.</summary>
        public bool HasMapExchangesOnOneMap
        {
            get => Settings.HasMapExchangesOnOneMap;
            set => ChangeSetting(RecipeQuestion.CourseDrawing, HasMapExchangesOnOneMap, value, settings => settings.HasMapExchangesOnOneMap = value);
        }

        private IEnumerable<TextReference> DescribeCourseDrawing()
        {
            if (!HasControlDescriptions)
                yield return RecipeNames.Of("noControlDescriptions");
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
            Details.ShowQuestions();
            foreach (PrintAndExportOption option in Contents.Append(SelectedCoursesOption))
                option.Refresh();
            CoursesPart.Refresh();
            MapPart.Refresh();
            OnPropertyChanged(string.Empty);
        }
    }
}
