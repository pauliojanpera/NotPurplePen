// PrintContentTabView.axaml.cs
//
// The view of the tab What of the print and export dialog. The selection of the course selector is not bindable, so the view
// takes it to the view model and back.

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
    /// The view of the tab What of the print and export dialog. Binds to PrintContentTabViewModel.
    /// </summary>
    public partial class PrintContentTabView : UserControl
    {
        private PrintContentTabViewModel? tab;
        private CourseSelection? shownCourses;      // The courses that the view last showed or gave.
        private bool isUpdatePending;

        /// <summary>
        /// Initializes the view and its components.
        /// </summary>
        public PrintContentTabView()
        {
            InitializeComponent();
            courseSelector.Nodes.CollectionChanged += Nodes_CollectionChanged;
        }

        /// <inheritdoc/>
        protected override void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);
            if (tab != null) {
                tab.ReadingCourses -= ReadCourses;
                tab.PropertyChanged -= Tab_PropertyChanged;
            }

            tab = DataContext as PrintContentTabViewModel;
            if (tab != null) {
                tab.ReadingCourses += ReadCourses;
                tab.PropertyChanged += Tab_PropertyChanged;
                courseSelector.EventDB = tab.EventDB;
                ShowCourses();
            }
        }

        // Gives the courses of the selector to the view model.
        private void ReadCourses()
        {
            if (tab?.EventDB == null)
                return;

            tab.SelectCourses(courseSelector.SelectedCourses, courseSelector.VariationChoicesPerCourse);
            shownCourses = tab.Courses;
        }

        // Shows the courses of the view model in the selector.
        private void ShowCourses()
        {
            if (tab == null || tab.Courses == shownCourses)
                return;

            shownCourses = tab.Courses;
            courseSelector.SelectedCourses = shownCourses.CourseIds;
            courseSelector.VariationChoicesPerCourse = shownCourses.VariationChoicesPerCourse;
        }

        // Another content has other courses. The view model tells of all its properties at once.
        private void Tab_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (string.IsNullOrEmpty(e.PropertyName))
                ShowCourses();
        }

        private void Nodes_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            foreach (CourseSelectorNode node in e.NewItems?.OfType<CourseSelectorNode>() ?? Enumerable.Empty<CourseSelectorNode>())
                node.PropertyChanged += Node_PropertyChanged;
        }

        // Updates the dialog once after the selection has changed, as the buttons All and None change each course.
        private void Node_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(CourseSelectorNode.IsChecked) || isUpdatePending)
                return;

            isUpdatePending = true;
            Dispatcher.UIThread.Post(() => {
                isUpdatePending = false;
                tab?.Dialog.Update();
            });
        }
    }
}
