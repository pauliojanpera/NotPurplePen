// RecipeContentStepViewModel.cs
//
// The step of the content of a recipe: the courses, and what the map has beside them.

using System;
using System.Collections.Generic;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The courses that go out, all of them or those that the user selects for the open event, and the content of the map. A recipe can
    /// decide to take all the courses, but single courses belong to the event, so they are always asked.
    /// </summary>
    public sealed class RecipeContentStepViewModel : RecipeStepViewModel
    {
        /// <summary>
        /// Creates the step.
        /// </summary>
        /// <param name="panel">The panel.</param>
        internal RecipeContentStepViewModel(RecipePanelViewModel panel) : base(panel, RecipeStep.Content)
        {
        }

        // ===== The courses =====

        /// <summary>The event, or null in the designer.</summary>
        public EventDB? EventDB => Panel.Controller?.GetEventDB();

        /// <summary>The courses that go out.</summary>
        public CourseSelection Courses => Panel.Courses;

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
            set => Change(HasAllControls, value, Recipe with { HasAllControls = value });
        }

        /// <inheritdoc/>
        public override bool CanDecide => HasAllCourses;

        // ===== What the map has beside the courses =====

        /// <summary>Whether the map has the base map.</summary>
        public bool HasBaseMap
        {
            get => Recipe.Look.HasBaseMap;
            set => Change(HasBaseMap, value, Recipe with { Look = Recipe.Look with { HasBaseMap = value } });
        }

        /// <summary>Whether the map has the control descriptions that the courses place on it.</summary>
        public bool HasControlDescriptions
        {
            get => Recipe.Look.HasControlDescriptions;
            set => Change(HasControlDescriptions, value, Recipe with { Look = Recipe.Look with { HasControlDescriptions = value } });
        }

        /// <summary>Whether the event has a course with several maps.</summary>
        public bool HasMapExchangeChoice => Panel.Controller?.AnyMultipart() == true;

        /// <summary>Whether the parts of a course with map exchanges are on one map.</summary>
        public bool HasMapExchangesOnOneMap
        {
            get => Recipe.ContentSettings.HasMapExchangesOnOneMap;
            set {
                ContentSettings settings = Recipe.ContentSettings;
                settings.HasMapExchangesOnOneMap = value;
                Change(HasMapExchangesOnOneMap, value, Recipe with { ContentSettings = settings });
            }
        }

        // Makes a choice when the view gives another value than the present one.
        // oldValue: the present value.
        // newValue: the value of the view.
        // chosen: the recipe with the value of the view.
        private void Change(bool oldValue, bool newValue, Recipe chosen)
        {
            if (newValue != oldValue)
                Choose(chosen);
        }

        /// <inheritdoc/>
        protected override IEnumerable<TextReference> DescribeValues()
        {
            int courseCount = Courses.CourseCount;
            if (HasAllCourses)
                yield return AllCoursesChoice;
            else if (courseCount == 1)
                yield return new TextReference("PrintAndExport_oneCourse");
            else
                yield return new TextReference("PrintAndExport_courseCount", courseCount);
            if (HasAllControls)
                yield return new TextReference("MiscText_AllControls");
            foreach (TextReference text in RecipeNames.DescribeMissingContent(Recipe.Look))
                yield return text;
            if (HasMapExchangeChoice && HasMapExchangesOnOneMap)
                yield return RecipeNames.Of("mapExchangesOnOneMap");
        }

        /// <inheritdoc/>
        internal override void Refresh()
        {
            base.Refresh();
            OnPropertyChanged(string.Empty);
        }
    }
}
