// PageViewModel.cs
//
// The pages of a request to print or export (RequestPreview), of which one shows at a time in the page view of the main window (PageView).

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PurplePen.Graphics2D;
using System;
using System.Collections.Generic;
using System.Drawing;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// Shows the pages of a preview, and goes from a page to another. The view zooms and scrolls the page.
    /// </summary>
    public partial class PageViewModel : ViewModelBase
    {
        private RequestPreview? preview;
        private int currentPageIndex = -1;

        /// <summary>The zoom factor of the page. With 1, the page has its own size on the display.</summary>
        [ObservableProperty]
        private float zoomFactor = 1;

        /// <summary>The point of the page in the middle of the view, in the coordinates of the page. The view tells it.</summary>
        [ObservableProperty]
        private PointF center;

        /// <summary>Asks the view to show an area of the page, in the coordinates of the page.</summary>
        public MapViewportController Viewport { get; } = new MapViewportController();

        /// <summary>What the pages simulate and how well it is known, or null while the view does not show.</summary>
        [ObservableProperty]
        private ProofDescription? proof;

        // ===== The pages =====

        /// <summary>
        /// The preview whose pages show, or null. Its first page shows when it is set. The caller disposes it when it does not show any more.
        /// </summary>
        public RequestPreview? Preview {
            get => preview;
            set => Show(value, 0);
        }

        /// <summary>
        /// Shows the pages of a preview.
        /// </summary>
        /// <param name="preview">The preview, or null for no pages.</param>
        /// <param name="pageIndex">The index of the page that shows, if there is one. Otherwise, the last page shows.</param>
        public void Show(RequestPreview? preview, int pageIndex)
        {
            this.preview = preview;
            currentPageIndex = HasPages ? Math.Clamp(pageIndex, 0, PageCount - 1) : -1;
            OnPropertyChanged(nameof(Preview));
            OnPropertyChanged(nameof(Pages));
            OnPropertyChanged(nameof(PageCount));
            OnPropertyChanged(nameof(HasPages));
            OnPropertyChanged(nameof(HasSeveralPages));
            OnPropertyChanged(nameof(Obstacle));
            OnPropertyChanged(nameof(ColorConverter));
            NotifyPageChanged();
        }

        /// <summary>The pages, in order. Empty if there is no preview.</summary>
        public IReadOnlyList<PreviewPage> Pages => Preview?.Pages ?? Array.Empty<PreviewPage>();

        /// <summary>The number of pages.</summary>
        public int PageCount => Pages.Count;

        /// <summary>Whether there is a page to show.</summary>
        public bool HasPages => PageCount > 0;

        /// <summary>Whether there is a page to go to.</summary>
        public bool HasSeveralPages => PageCount > 1;

        /// <summary>Why the request has no pages, or null.</summary>
        public string? Obstacle => Preview?.Error?.Message;

        /// <summary>Converts the CMYK colors of the pages to those of the output. Null if there is no preview.</summary>
        public IColorConverter? ColorConverter => Preview?.ColorConverter;

        // ===== The page that shows =====

        /// <summary>The zero-based index of the page that shows, or -1 if there are no pages.</summary>
        public int CurrentPageIndex {
            get => currentPageIndex;
            set {
                if (value != currentPageIndex) {
                    currentPageIndex = value;
                    NotifyPageChanged();
                }
            }
        }

        /// <summary>The page that shows, or null if there are no pages.</summary>
        public PreviewPage? CurrentPage => (CurrentPageIndex >= 0 && CurrentPageIndex < PageCount) ? Pages[CurrentPageIndex] : null;

        /// <summary>
        /// The number of the page that shows, from 1 on, or 0 if there are no pages. A number that no page has gives the first or the last page.
        /// </summary>
        public int CurrentPageNumber {
            get => CurrentPageIndex + 1;
            set {
                if (HasPages)
                    CurrentPageIndex = Math.Clamp(value, 1, PageCount) - 1;
            }
        }

        /// <summary>Tells which of the pages shows.</summary>
        public TextReference PageNumberOfPages => new TextReference("PrintPreviewDialog_pageNumberLabel_Text", CurrentPageNumber, PageCount);

        /// <summary>The variation and the part of the course that the page shows. Empty when the page shows the whole course.</summary>
        public string PartOfCourse => (CurrentPage?.CourseDesignator is CourseDesignator course) ? string.Join(" · ", DescribePart(course)) : "";

        private static IEnumerable<string> DescribePart(CourseDesignator course)
        {
            if (course.IsVariation)
                yield return course.VariationInfo.Name;
            if (!course.AllParts)
                yield return string.Format(MiscText.PartN, course.Part + 1);
        }

        private void NotifyPageChanged()
        {
            OnPropertyChanged(nameof(CurrentPageIndex));
            OnPropertyChanged(nameof(CurrentPage));
            OnPropertyChanged(nameof(CurrentPageNumber));
            OnPropertyChanged(nameof(PageNumberOfPages));
            OnPropertyChanged(nameof(PartOfCourse));
            foreach (IRelayCommand command in new[] { FirstPageCommand, PreviousPageCommand, NextPageCommand, LastPageCommand })
                command.NotifyCanExecuteChanged();
        }

        // ===== The commands =====

        /// <summary>Goes to the first page.</summary>
        [RelayCommand(CanExecute = nameof(CanGoBack))]
        private void FirstPage() => CurrentPageIndex = 0;

        /// <summary>Goes to the previous page.</summary>
        [RelayCommand(CanExecute = nameof(CanGoBack))]
        private void PreviousPage() => CurrentPageIndex -= 1;

        /// <summary>Goes to the next page.</summary>
        [RelayCommand(CanExecute = nameof(CanGoForward))]
        private void NextPage() => CurrentPageIndex += 1;

        /// <summary>Goes to the last page.</summary>
        [RelayCommand(CanExecute = nameof(CanGoForward))]
        private void LastPage() => CurrentPageIndex = PageCount - 1;

        private bool CanGoBack() => CurrentPageIndex > 0;

        private bool CanGoForward() => CurrentPageIndex < PageCount - 1;
    }
}
