// PrintPreviewDialogViewModel.cs
//
// ViewModel for the Print Preview dialog. The dialog shows the pages of a
// request to print or export (RequestPreview). RequestDialogs opens it.
//
// This ViewModel handles page navigation only. Zooming and panning are pure
// view behavior and live in the PrintPageViewer control.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PurplePen.Graphics2D;
using System;
using System.Collections.Generic;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// ViewModel for the Print Preview dialog. The caller sets
    /// <see cref="Preview"/>, then shows the dialog.
    /// </summary>
    public partial class PrintPreviewDialogViewModel : ViewModelBase
    {
        // ===== Inputs (set by caller before showing) =====

        /// <summary>
        /// The preview whose pages the dialog shows. The caller disposes it after
        /// the dialog closes. Setting it resets the current page to the first page.
        /// </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(Pages))]
        [NotifyPropertyChangedFor(nameof(PageCount))]
        [NotifyPropertyChangedFor(nameof(HasPages))]
        [NotifyPropertyChangedFor(nameof(ColorConverter))]
        private RequestPreview? preview;

        // ===== UI state =====

        /// <summary>
        /// Zero-based index of the page being shown, or -1 if there are no
        /// pages. Bound two-way to the page thumbnail list.
        /// </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CurrentPage))]
        [NotifyPropertyChangedFor(nameof(CurrentPageNumber))]
        [NotifyCanExecuteChangedFor(nameof(FirstPageCommand))]
        [NotifyCanExecuteChangedFor(nameof(PreviousPageCommand))]
        [NotifyCanExecuteChangedFor(nameof(NextPageCommand))]
        [NotifyCanExecuteChangedFor(nameof(LastPageCommand))]
        private int currentPageIndex = -1;

        // ===== Computed properties =====

        /// <summary>The pages, in order. Empty if there is no preview.</summary>
        public IReadOnlyList<PreviewPage> Pages => Preview?.Pages ?? Array.Empty<PreviewPage>();

        /// <summary>The number of pages.</summary>
        public int PageCount => Pages.Count;

        /// <summary>True if there is at least one page to show.</summary>
        public bool HasPages => PageCount > 0;

        /// <summary>Converts the CMYK colors of the pages to those of the output. Null if there is no preview.</summary>
        public IColorConverter? ColorConverter => Preview?.ColorConverter;

        /// <summary>The page being shown, or null if there are no pages.</summary>
        public PreviewPage? CurrentPage =>
            (CurrentPageIndex >= 0 && CurrentPageIndex < PageCount) ? Pages[CurrentPageIndex] : null;

        /// <summary>
        /// One-based number of the page being shown (0 if there are no pages).
        /// Settable so a page-number box can be bound to it two-way; out of
        /// range values are clamped.
        /// </summary>
        public int CurrentPageNumber
        {
            get => CurrentPageIndex + 1;
            set {
                if (HasPages)
                    CurrentPageIndex = Math.Clamp(value, 1, PageCount) - 1;
            }
        }

        // Reset to the first page whenever the preview changes.
        partial void OnPreviewChanged(RequestPreview? value)
        {
            CurrentPageIndex = HasPages ? 0 : -1;
        }

        // ===== Page navigation commands =====

        /// <summary>Go to the first page.</summary>
        [RelayCommand(CanExecute = nameof(CanGoBack))]
        private void FirstPage() => CurrentPageIndex = 0;

        /// <summary>Go to the previous page.</summary>
        [RelayCommand(CanExecute = nameof(CanGoBack))]
        private void PreviousPage() => CurrentPageIndex -= 1;

        /// <summary>Go to the next page.</summary>
        [RelayCommand(CanExecute = nameof(CanGoForward))]
        private void NextPage() => CurrentPageIndex += 1;

        /// <summary>Go to the last page.</summary>
        [RelayCommand(CanExecute = nameof(CanGoForward))]
        private void LastPage() => CurrentPageIndex = PageCount - 1;

        // True if there is a page before the current one.
        private bool CanGoBack() => HasPages && CurrentPageIndex > 0;

        // True if there is a page after the current one.
        private bool CanGoForward() => HasPages && CurrentPageIndex < PageCount - 1;
    }
}
