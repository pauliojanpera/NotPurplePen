// MainWindowViewModel_Page.cs
//
// The page view of the main window: it shows the pages of the open course as they go out with the selected recipe, in place of the map. The
// pages follow the recipe, the open course and the event.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PurplePen.MapModel;
using System.Collections.Generic;
using System.ComponentModel;

namespace PurplePen.ViewModels
{
    public partial class MainWindowViewModel
    {
        // What the pages were made from: the selected recipe, the open course with its variation, the event and the map. When one of them
        // changes, the pages are made again.
        private (Recipe? Recipe, CourseDesignator? Course, long EventChangeNum, int MapLoadCount) sourceOfPages;

        // The course and the part for which the page view went to a page.
        private CourseDesignator? openCourseOfPage;

        /// <summary>The pages that the page view shows.</summary>
        public PageViewModel Page { get; } = new PageViewModel();

        /// <summary>Whether the page view shows in place of the map.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ShownZoomFactor)), NotifyPropertyChangedFor(nameof(ZoomSliderValue))]
        private bool isPageShown;

        /// <summary>
        /// The printer and the paper whose result the page shows, as the status bar tells them, or null when the map shows or when NotPurplePen
        /// does not make the dots of the page.
        /// </summary>
        [ObservableProperty]
        private TextReference? printerOfPage;

        /// <summary>The zoom factor of the view that shows, which is that of the map or that of the page.</summary>
        public float ShownZoomFactor {
            get => IsPageShown ? Page.ZoomFactor : MapZoomFactor;
            set {
                if (IsPageShown)
                    Page.ZoomFactor = value;
                else
                    MapZoomFactor = value;
            }
        }

        // Follow the zoom of the page. The main window calls it when it starts.
        private void InitializePage()
        {
            Page.PropertyChanged += (sender, e) => {
                if (e.PropertyName == nameof(PageViewModel.ZoomFactor)) {
                    OnPropertyChanged(nameof(ShownZoomFactor));
                    OnPropertyChanged(nameof(ZoomSliderValue));
                }
            };
        }

        /// <summary>
        /// Shows the page view in place of the map, or the map again.
        /// </summary>
        [RelayCommand(CanExecute = nameof(HasPage))]
        private void ShowPage()
        {
            IsPageShown = !IsPageShown;
        }

        // Has the selected recipe pages? The default view and a recipe that makes files with course data have none.
        private bool HasPage => RecipeSelection.Recipe is Recipe recipe && RecipeSelection.Steps.FindRoute(recipe).Template.HasPreview;

        partial void OnIsPageShownChanged(bool value)
        {
            if (value && controller != null) {
                // A tool that works on the map ends when the map goes away.
                if (controller.CanCancelMode())
                    controller.CancelMode();
                MouseLocationInMap = null;
                UpdatePage();
            }
            UpdateStatusText();
            UpdatePrinterOfPage();
        }

        // Tell the printer and the paper of the page, after the page has come or gone, or after the recipe, its device or the language has changed.
        private void UpdatePrinterOfPage()
        {
            bool hasDots = IsPageShown && RecipeSelection.Recipe is Recipe recipe && RecipeSelection.Steps.FindRoute(recipe).Template.Handoff == PrintHandoff.ReducedRaster;
            PrinterOfPage = hasDots ? RecipeNames.DescribePrinter(RecipeSelection.TargetDevice) : null;
        }

        // Make the pages again when something from which they are made has changed, and go to the page of the part of the course that is open in
        // the main window when another one opens. The main window calls it when it is idle.
        private void UpdatePage()
        {
            if (controller == null || !IsPageShown || controller.MapDisplay.IsLoadingMap)
                return;

            // The user has selected a tool that works on the map, or a recipe without pages.
            if (!HasPage || controller.CanCancelMode()) {
                IsPageShown = false;
                return;
            }

            CourseDesignator openCourse = controller.CurrentCourseDesignator;
            bool isPartOpened = openCourse != openCourseOfPage;
            openCourseOfPage = openCourse;

            (Recipe? Recipe, CourseDesignator Course, long EventChangeNum, int MapLoadCount) source = (RecipeSelection.Recipe, openCourse.WithAllParts(), controller.GetEventDB().ChangeNum, controller.MapDisplay.LoadCount);
            if (!ReferenceEquals(source.Recipe, sourceOfPages.Recipe) || source.Course != sourceOfPages.Course || source.EventChangeNum != sourceOfPages.EventChangeNum
                || source.MapLoadCount != sourceOfPages.MapLoadCount)
            {
                sourceOfPages = source;
                RequestPreview? former = Page.Preview;
                RequestPreview preview = printAndExportRunner.CreatePreview(RecipeSelection.CreateRequest(FindOpenCourse(controller)));
                Page.Show(preview, isPartOpened ? preview.FindPageOfPart(openCourse) : Page.CurrentPageIndex);
                former?.Dispose();
            }
            else if (isPartOpened && Page.Preview != null) {
                Page.CurrentPageIndex = Page.Preview.FindPageOfPart(openCourse);
            }
        }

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
