// ContentDetailsTabView.axaml.cs
//
// The view of what refines the selected content in the step Content of the recipe panel. The selection of the course selector is not bindable, so the
// view takes it to the view model and back.

using System;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Threading;
using PurplePen;
using PurplePen.ViewModels;

namespace AvPurplePen.Views
{
    /// <summary>
    /// What refines the selected content in the step Content of the recipe panel. Binds to ContentDetailsTabViewModel.
    /// </summary>
    public partial class ContentDetailsTabView : UserControl
    {
        private RecipeContentStepViewModel? step;
        private bool isShowingCourses;      // Does the view show the courses of the view model in the selector?
        private bool isUpdatePending;

        /// <summary>
        /// Initializes the view and its components.
        /// </summary>
        public ContentDetailsTabView()
        {
            InitializeComponent();
            courseSelector.Nodes.CollectionChanged += Nodes_CollectionChanged;
            courseSelector.VariationChoicesChanged += GiveCourses;
        }

        /// <inheritdoc/>
        protected override void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);
            if (step != null)
                step.PropertyChanged -= Step_PropertyChanged;

            step = (DataContext as ContentDetailsTabViewModel)?.Step;
            if (step != null) {
                step.PropertyChanged += Step_PropertyChanged;
                ShowCourses();
            }
        }

        // The view model tells of all its properties at once.
        private void Step_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (string.IsNullOrEmpty(e.PropertyName))
                ShowCourses();
        }

        // Shows the courses of the view model in the selector.
        private void ShowCourses()
        {
            if (step?.EventDB == null || isUpdatePending)
                return;

            CourseSelection courses = step.Courses;
            isShowingCourses = true;
            try {
                courseSelector.EventDB = step.EventDB;
                if (!courseSelector.SelectedCourses.ToHashSet().SetEquals(courses.CourseIds.Where(id => id.IsNotNone)))
                    courseSelector.SelectedCourses = courses.CourseIds.Where(id => id.IsNotNone).ToArray();
                courseSelector.VariationChoicesPerCourse = courses.VariationChoicesPerCourse;
            }
            finally {
                isShowingCourses = false;
            }
        }

        // Gives the courses of the selector to the view model.
        private void GiveCourses()
        {
            step?.SelectCourses(courseSelector.SelectedCourses, courseSelector.VariationChoicesPerCourse);
        }

        private void Nodes_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            foreach (CourseSelectorNode node in e.NewItems?.OfType<CourseSelectorNode>() ?? Enumerable.Empty<CourseSelectorNode>())
                node.PropertyChanged += Node_PropertyChanged;
        }

        // Gives the courses once after the selection has changed, as the buttons All and None change each course.
        private void Node_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(CourseSelectorNode.IsChecked) || isShowingCourses || isUpdatePending)
                return;

            isUpdatePending = true;
            Dispatcher.UIThread.Post(() => {
                isUpdatePending = false;
                GiveCourses();
            });
        }
    }
}
