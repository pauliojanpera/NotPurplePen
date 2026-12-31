// MainWindowViewModel_Page.cs
//
// The page view of the main window: it shows the proof of the open course, which is its pages as the selected recipe and the device that prints them
// make them, in place of the map. The pages follow the recipe, the open course and the event.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PurplePen.MapModel;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;

namespace PurplePen.ViewModels
{
    public partial class MainWindowViewModel
    {
        // What the pages were made from: the selected recipe, its device, the open course with its variation, the event and the map. When one of
        // them changes, the pages are made again.
        private (Recipe? Recipe, DeviceProfile? Device, CourseDesignator? Course, long EventChangeNum, int MapLoadCount) sourceOfPages;

        // The course and the part for which the page view went to a page.
        private CourseDesignator? openCourseOfPage;

        // The view of the map that the page view had when it had come in place of the map and was in its place, or null when it was not yet or has no map.
        private ViewOfMap? firstViewOfPage;

        /// <summary>The pages that the page view shows.</summary>
        public PageViewModel Page { get; } = new PageViewModel();

        /// <summary>Whether the page view shows in place of the map.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ShownZoomFactor)), NotifyPropertyChangedFor(nameof(ZoomSliderValue))]
        private bool isPageShown;

        /// <summary>The point of the map in the middle of the map view, in map coordinates. The view tells it.</summary>
        [ObservableProperty]
        private PointF mapCenter;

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
                firstViewOfPage = null;
                UpdatePage();
                ShowViewOfMapOnPage();
            }
            else {
                ShowViewOfPageOnMap();
            }
            UpdateStatusText();
            UpdateProof();
        }

        // Describe the proof that the page view shows, after the page has come or gone, or after the recipe, its device or the language has changed.
        private void UpdateProof()
        {
            Page.Proof = (IsPageShown && RecipeSelection.Recipe is Recipe recipe) ? ProofDescription.Of(recipe, RecipeSelection.TargetDevice) : null;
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
            PointF place = (firstViewOfPage != null && FindViewOfPage() is ViewOfMap viewOfPage) ? viewOfPage.Center : MapCenter;

            (Recipe? Recipe, DeviceProfile Device, CourseDesignator Course, long EventChangeNum, int MapLoadCount) source =
                (RecipeSelection.Recipe, RecipeSelection.TargetDevice, openCourse.WithAllParts(), controller.GetEventDB().ChangeNum, controller.MapDisplay.LoadCount);
            if (!ReferenceEquals(source.Recipe, sourceOfPages.Recipe) || !source.Device.Equals(sourceOfPages.Device) || source.Course != sourceOfPages.Course
                || source.EventChangeNum != sourceOfPages.EventChangeNum || source.MapLoadCount != sourceOfPages.MapLoadCount)
            {
                sourceOfPages = source;
                RequestPreview? former = Page.Preview;
                RequestPreview preview = printAndExportRunner.CreatePreview(RecipeSelection.CreateRequest(FindOpenCourse(controller)));
                Page.Show(preview, isPartOpened ? preview.FindPage(openCourse, place) : Page.CurrentPageIndex);
                former?.Dispose();
            }
            else if (isPartOpened && Page.Preview != null) {
                Page.CurrentPageIndex = Page.Preview.FindPage(openCourse, place);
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

        // ===== The same place on the map and on the page =====

        // A view of the map: the point in its middle and the zoom factor of the map view with which the map has the size of the view.
        private readonly record struct ViewOfMap(PointF Center, float ZoomFactor)
        {
            // Do two views show the same place at the same size, but for the rounding of the coordinates?
            public bool IsAlike(ViewOfMap other)
            {
                return Math.Abs(Center.X - other.Center.X) + Math.Abs(Center.Y - other.Center.Y) < 0.01F && Math.Abs(ZoomFactor / other.ZoomFactor - 1) < 0.0001F;
            }
        }

        // Find the view of the map that the page view has, or null when its page has no map.
        private ViewOfMap? FindViewOfPage()
        {
            return (Page.CurrentPage?.PlaceOfMap is PlaceOfMap place) ? new ViewOfMap(place.FindOnMap(Page.Center), Page.ZoomFactor * place.Enlargement) : null;
        }

        // Show the place of the map view on the page at the same size, on the page that has it. A page without a map shows whole.
        private void ShowViewOfMapOnPage()
        {
            if (Page.Preview == null || !Page.HasPages)
                return;

            if (Page.CurrentPage?.PlaceOfMap?.Has(MapCenter) == false)
                Page.CurrentPageIndex = Page.Preview.FindPage(controller!.CurrentCourseDesignator, MapCenter);
            if (Page.CurrentPage?.PlaceOfMap is PlaceOfMap place) {
                Page.ZoomFactor = MapZoomFactor / place.Enlargement;
                Page.Viewport.ShowArea(MapAreaShowMode.FitRectangle, new RectangleF(place.FindOnPage(MapCenter), new SizeF()));
            }
            else {
                Page.Viewport.ShowArea(MapAreaShowMode.FitRectangle, new RectangleF(new PointF(), Page.CurrentPage!.PaperSize.SizeInHundreths));
            }
        }

        // Remember the view of the page when it is in its place. The main window calls it when it is idle.
        private void RememberFirstViewOfPage()
        {
            if (IsPageShown)
                firstViewOfPage ??= FindViewOfPage();
        }

        // Show the place of the page on the map at the same size. The map stays where it was when the user has not moved the page.
        private void ShowViewOfPageOnMap()
        {
            if (firstViewOfPage is ViewOfMap first && FindViewOfPage() is ViewOfMap view && !view.IsAlike(first)) {
                MapZoomFactor = view.ZoomFactor;
                MapViewport.ShowArea(MapAreaShowMode.FitRectangle, new RectangleF(view.Center, new SizeF()));
            }
        }
    }
}
