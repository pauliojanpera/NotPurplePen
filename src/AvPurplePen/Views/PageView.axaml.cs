// PageView.axaml.cs
//
// Code-behind of the page view. PageViewModel has the pages, and the page viewer zooms and scrolls the page that shows.

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace AvPurplePen.Views
{
    /// <summary>
    /// Shows the pages of a <see cref="PurplePen.ViewModels.PageViewModel"/>, one at a time.
    /// </summary>
    public partial class PageView : UserControl
    {
        /// <summary>Creates the page view.</summary>
        public PageView()
        {
            InitializeComponent();
        }

        /// <summary>Scrolls the page by the same steps as a click of an arrow of a scroll bar.</summary>
        /// <param name="horizontalSteps">The number of steps to the right.</param>
        /// <param name="verticalSteps">The number of steps down.</param>
        public void ScrollBySmallIncrements(int horizontalSteps, int verticalSteps)
        {
            pageViewer.ScrollBySmallIncrements(horizontalSteps, verticalSteps);
        }

        /// <summary>Keeps the page in its place on the display when the right or the bottom edge of the view moves next.</summary>
        public void KeepPlaceAtNextResize()
        {
            pageViewer.KeepPlaceAtNextResize();
        }

        // Show the whole page.
        private void FitPageButton_Click(object? sender, RoutedEventArgs e)
        {
            pageViewer.FitPage();
        }
    }
}
