// RecipeContentStepViewModel.cs
//
// The step of the content of a recipe: the courses with what the map has beside them, the control descriptions or the punch cards.

using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The content that goes out, with its courses and its settings. The courses are all of them or those that the user selects for the open
    /// event. A recipe can decide to take all the courses, but single courses belong to the event, so they are always asked.
    /// </summary>
    public sealed partial class RecipeContentStepViewModel : RecipeStepViewModel
    {
        /// <summary>
        /// Creates the step.
        /// </summary>
        /// <param name="panel">The panel.</param>
        internal RecipeContentStepViewModel(RecipePanelViewModel panel) : base(panel, RecipeStep.Content)
        {
            Contents = Enum.GetValues<PrintContent>().Select(content =>
                new PrintAndExportOption(RecipeNames.OfContent(content), null, () => Recipe.Content == content && !IsUntouched, () => Choose(Recipe.WithValue(RecipeStep.Content, content)))).ToArray();
        }

        /// <summary>The contents.</summary>
        public IReadOnlyList<PrintAndExportOption> Contents { get; }

        private RouteTemplate Template => Panel.Route.Template;

        private ContentSettings Settings => Recipe.ContentSettings;

        // ===== The courses =====

        /// <summary>The event, or null in the designer.</summary>
        public EventDB? EventDB => Panel.Controller?.GetEventDB();

        /// <summary>The courses that go out.</summary>
        public CourseSelection Courses => Panel.Courses;

        /// <summary>Whether the route takes some of the courses. If not, it takes the whole event.</summary>
        public bool HasCourseSelection => Template.CourseChoices.HasFlag(CourseChoices.Selection);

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

        /// <summary>Whether the user selects the courses. Setting true starts with the courses that went out before.</summary>
        public bool HasSelectedCourses
        {
            get => Panel.HasSelectedCourses;
            set {
                if (value && !HasSelectedCourses)
                    Panel.SelectCourses(Courses);
            }
        }

        /// <summary>Whether the user sees the selection of the courses.</summary>
        public bool ShowsCourseSelector => HasCourseSelection && HasSelectedCourses;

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

        /// <summary>Whether all the controls go out too, as a course of their own.</summary>
        public bool HasAllControls
        {
            get => Recipe.HasAllControls;
            set => Change(HasAllControls, value, () => Recipe with { HasAllControls = value });
        }

        /// <inheritdoc/>
        public override bool CanDecide => HasAllCourses;

        // ===== What the map has beside the courses =====

        /// <summary>Whether the route draws the map.</summary>
        public bool HasMap => Template.DrawsPresentation;

        /// <summary>Whether the map has the base map.</summary>
        public bool HasBaseMap
        {
            get => Recipe.Look.HasBaseMap;
            set => Change(HasBaseMap, value, () => Recipe with { Look = Recipe.Look with { HasBaseMap = value } });
        }

        /// <summary>Whether the map has the control descriptions that the courses place on it.</summary>
        public bool HasControlDescriptions
        {
            get => Recipe.Look.HasControlDescriptions;
            set => Change(HasControlDescriptions, value, () => Recipe with { Look = Recipe.Look with { HasControlDescriptions = value } });
        }

        /// <summary>Whether the event has a course with several maps, which the route draws.</summary>
        public bool HasMapExchangeChoice => HasMap && Panel.Controller?.AnyMultipart() == true;

        /// <summary>Whether the parts of a course with map exchanges are on one map.</summary>
        public bool HasMapExchangesOnOneMap
        {
            get => Settings.HasMapExchangesOnOneMap;
            set => ChangeSetting(HasMapExchangesOnOneMap, value, settings => settings.HasMapExchangesOnOneMap = value);
        }

        // ===== The control descriptions =====

        /// <summary>Whether the content is the control descriptions.</summary>
        public bool IsDescriptions => Recipe.Content == PrintContent.Descriptions;

        /// <summary>The layout of the descriptions, an index of CorePrintingCountKind.</summary>
        public int DescriptionLayoutIndex
        {
            get => (int)Settings.DescriptionLayout;
            set => ChangeIndex(DescriptionLayoutIndex, value, settings => settings.DescriptionLayout = (CorePrintingCountKind)value);
        }

        /// <summary>Whether the layout takes the number of descriptions for each course.</summary>
        public bool IsDescriptionCountEnabled => Settings.DescriptionLayout == CorePrintingCountKind.DescriptionCount;

        /// <summary>The least number of descriptions for each course.</summary>
        public decimal DescriptionCount
        {
            get => Settings.DescriptionCount;
            set => ChangeSetting(DescriptionCount, value, settings => settings.DescriptionCount = (int)value);
        }

        /// <summary>The kind of the descriptions: 0 for the kind of each course, and then an index of DescriptionKind + 1.</summary>
        public int DescriptionKindIndex
        {
            get => (Settings.DescriptionKind is DescriptionKind kind) ? (int)kind + 1 : 0;
            set => ChangeIndex(DescriptionKindIndex, value, settings => settings.DescriptionKind = (value == 0) ? null : (DescriptionKind)(value - 1));
        }

        /// <summary>The height of a line of the descriptions, in millimeters.</summary>
        public decimal DescriptionLineSize
        {
            get => (decimal)Settings.DescriptionLineSize;
            set => ChangeSetting(DescriptionLineSize, value, settings => settings.DescriptionLineSize = (float)value);
        }

        // ===== The punch cards =====

        /// <summary>Whether the content is the punch cards.</summary>
        public bool IsPunchCards => Recipe.Content == PrintContent.PunchCards;

        /// <summary>The number of copies of the punch cards.</summary>
        public decimal PunchCardCopies
        {
            get => Settings.PunchCardCopies;
            set => ChangeSetting(PunchCardCopies, value, settings => settings.PunchCardCopies = (int)value);
        }

        /// <summary>The size of a box of a punch card, in millimeters.</summary>
        public decimal PunchBoxSize
        {
            get => (decimal)Settings.PunchBoxSize;
            set => ChangeSetting(PunchBoxSize, value, settings => settings.PunchBoxSize = (float)value);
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
        // oldValue: the present value.
        // newValue: the value of the view.
        // choose: makes the recipe with the value of the view.
        private void Change<T>(T oldValue, T newValue, Func<Recipe> choose)
        {
            if (!EqualityComparer<T>.Default.Equals(oldValue, newValue))
                Choose(choose());
        }

        // Changes a setting of the content when the view gives another value than the present one.
        // change: changes the settings.
        private void ChangeSetting<T>(T oldValue, T newValue, Action<ContentSettings> change)
        {
            Change(oldValue, newValue, () => {
                ContentSettings settings = Settings;
                change(settings);
                return Recipe with { ContentSettings = settings };
            });
        }

        // Changes a setting by the index of an item of a list. The view has no selected item while it loads, which changes nothing.
        private void ChangeIndex(int oldIndex, int newIndex, Action<ContentSettings> change)
        {
            if (newIndex >= 0)
                ChangeSetting(oldIndex, newIndex, change);
        }

        /// <inheritdoc/>
        protected override IEnumerable<TextReference> DescribeValues()
        {
            if (Recipe.Content != PrintContent.Courses)
                yield return RecipeNames.OfContent(Recipe.Content);
            if (!HasCourseSelection) {
                yield return new TextReference("PrintAndExport_wholeEvent");
                yield break;
            }

            yield return HasAllCourses ? AllCoursesChoice : RecipeNames.OfCourseCount(Courses.CourseCount);
            if (HasAllControls)
                yield return new TextReference("MiscText_AllControls");
            if (HasMap) {
                foreach (TextReference text in RecipeNames.DescribeMissingContent(Recipe.Look))
                    yield return text;
            }
            if (HasMapExchangeChoice && HasMapExchangesOnOneMap)
                yield return RecipeNames.Of("mapExchangesOnOneMap");
        }

        /// <inheritdoc/>
        internal override void Refresh()
        {
            base.Refresh();
            foreach (PrintAndExportOption content in Contents)
                content.Refresh();
            OnPropertyChanged(string.Empty);
        }
    }
}
