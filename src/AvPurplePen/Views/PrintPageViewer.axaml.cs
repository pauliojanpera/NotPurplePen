// PrintPageViewer.axaml.cs
//
// Displays one page of a preview in a PanAndZoom control. The page is drawn by
// PreviewPageDrawing (wrapped in a CachedDrawing so it is rendered in the
// background and stays crisp at every zoom level). When the page changes, the
// old one shows until the new one has been rendered.
//
//   * Mouse wheel / trackpad pinch zooms around the pointer.
//   * Dragging with the left or middle button pans.
//   * Scrolling is constrained so the center of the window stays on the page; when
//     the page is smaller than the window in a dimension it is centered.
//   * FitPage(), FitWidth(), ShowActualSize(), ZoomIn(), ZoomOut(), and ZoomFactor
//     change the zoom. FitPage and FitWidth are "sticky": they are re-applied when the
//     control is resized or the page changes, until the user zooms some other way.
//   * A page that takes the place of another shows the same place of the map at the
//     same size, when it has the place.
//
// World coordinates are millimeters (see PreviewPageDrawing), so a ZoomFactor
// of 1 is actual size.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using AvUtil;
using PurplePen;
using PurplePen.Graphics2D;
using System;
using PointF = System.Drawing.PointF;
using RectangleF = System.Drawing.RectangleF;
using static AvUtil.PanAndZoom;

namespace AvPurplePen.Views
{
    /// <summary>
    /// Shows a <see cref="PreviewPage"/> with panning and zooming.
    /// </summary>
    public partial class PrintPageViewer : UserControl
    {
        // How the zoom is chosen automatically when the page or control size changes.
        private enum FitMode { None, FitPage, FitWidth }

        // The factor that ZoomIn/ZoomOut change the zoom by.
        private const float ZoomStep = 1.41421356F;  // square root of 2; two steps double the zoom.

        // How many times farther than its edges the center of the window can go when the page is larger than the window. So the center reaches
        // the edge of a page that is a third larger than the window, and nothing jumps when the page begins to fit into the window.
        private const double FreedomOfCenter = 4;

        /// <summary>Defines the <see cref="Page"/> property.</summary>
        public static readonly StyledProperty<PreviewPage?> PageProperty =
            AvaloniaProperty.Register<PrintPageViewer, PreviewPage?>(nameof(Page));

        /// <summary>Defines the <see cref="ColorConverter"/> property.</summary>
        public static readonly StyledProperty<IColorConverter?> ColorConverterProperty =
            AvaloniaProperty.Register<PrintPageViewer, IColorConverter?>(nameof(ColorConverter));

        /// <summary>Defines the <see cref="ZoomFactor"/> property (1 is actual size).</summary>
        public static readonly DirectProperty<PrintPageViewer, float> ZoomFactorProperty =
            AvaloniaProperty.RegisterDirect<PrintPageViewer, float>(nameof(ZoomFactor), o => o.ZoomFactor, (o, value) => o.ZoomFactor = value);

        /// <summary>Defines the <see cref="Center"/> property.</summary>
        public static readonly DirectProperty<PrintPageViewer, PointF> CenterProperty =
            AvaloniaProperty.RegisterDirect<PrintPageViewer, PointF>(nameof(Center), o => o.Center);

        /// <summary>Defines the <see cref="ViewportController"/> property.</summary>
        public static readonly StyledProperty<MapViewportController?> ViewportControllerProperty =
            AvaloniaProperty.Register<PrintPageViewer, MapViewportController?>(nameof(ViewportController));

        // The current fit mode. The page initially fits in the window.
        private FitMode fitMode = FitMode.FitPage;

        // True while this control is changing the zoom itself (so the change doesn't cancel the fit mode).
        private bool applyingZoom = false;

        // The drawing of the page and its renders, or null while there is no page.
        private PreviewPageDrawing? pageDrawing;
        private CachedDrawing? cachedDrawing;

        // The page that showed last, or null when none has.
        private PreviewPage? lastPage;

        private PointF center;

        // The point that the ViewModel has asked to the center of the window, and the center that the window got, in world coordinates. The two differ
        // when the window is larger than the page. The window can get another size when it shows, so the point comes to the center again when the size
        // changes, if nothing else has moved the page.
        private (Point Asked, Point Got)? askedCenter;

        /// <summary>Create the control.</summary>
        public PrintPageViewer()
        {
            InitializeComponent();
        }

        /// <summary>The page to show, or null to show nothing.</summary>
        public PreviewPage? Page {
            get => GetValue(PageProperty);
            set => SetValue(PageProperty, value);
        }

        /// <summary>Converts CMYK colors to display colors. Null uses the Skia default conversion.</summary>
        public IColorConverter? ColorConverter {
            get => GetValue(ColorConverterProperty);
            set => SetValue(ColorConverterProperty, value);
        }

        /// <summary>The current zoom factor; 1 shows the page at actual size. Setting it zooms around the center of the window.</summary>
        public float ZoomFactor {
            get => panAndZoom.ZoomFactor;
            set {
                if (value != panAndZoom.ZoomFactor) {
                    fitMode = FitMode.None;
                    SetZoom(value);
                }
            }
        }

        /// <summary>The point of the page in the center of the window, in hundredths of an inch from the top left corner of the page.</summary>
        public PointF Center {
            get => center;
            private set => SetAndRaise(CenterProperty, ref center, value);
        }

        /// <summary>
        /// The channel through which a ViewModel asks the control to show an area of the page, in the units of <see cref="Center"/>. An empty area
        /// comes to the center of the window without a change of the zoom, and the area of the whole page is fitted as <see cref="FitPage"/> does.
        /// </summary>
        public MapViewportController? ViewportController {
            get => GetValue(ViewportControllerProperty);
            set => SetValue(ViewportControllerProperty, value);
        }

        /// <summary>Zoom so the whole page is visible. Stays in effect when the window is resized.</summary>
        public void FitPage()
        {
            fitMode = FitMode.FitPage;
            ApplyFitMode(showTop: true);
        }

        /// <summary>Zoom so the page width fills the window, showing the top of the page. Stays in effect when the window is resized.</summary>
        public void FitWidth()
        {
            fitMode = FitMode.FitWidth;
            ApplyFitMode(showTop: true);
        }

        /// <summary>Show the page at its actual size.</summary>
        public void ShowActualSize()
        {
            fitMode = FitMode.None;
            SetZoom(1.0F);
        }

        /// <summary>Zoom in one step, around the center of the window.</summary>
        public void ZoomIn()
        {
            fitMode = FitMode.None;
            SetZoom(panAndZoom.ZoomFactor * ZoomStep);
        }

        /// <summary>Zoom out one step, around the center of the window.</summary>
        public void ZoomOut()
        {
            fitMode = FitMode.None;
            SetZoom(panAndZoom.ZoomFactor / ZoomStep);
        }

        /// <summary>Keep the page in its place on the display when the right or the bottom edge of the control moves next.</summary>
        public void KeepPlaceAtNextResize()
        {
            panAndZoom.KeepPlaceAtNextResize();
        }

        /// <summary>Scroll by the same steps as a click of an arrow of a scroll bar.</summary>
        /// <param name="horizontalSteps">The number of steps to the right.</param>
        /// <param name="verticalSteps">The number of steps down.</param>
        public void ScrollBySmallIncrements(int horizontalSteps, int verticalSteps)
        {
            panAndZoom.ScrollBySmallIncrements(horizontalSteps, verticalSteps);
        }

        // Respond to changes of the page or color converter by drawing the page. The page shows the place of the map that the page before it
        // showed. Without the place, it stays where that page was, when the two have the same number and the same size.
        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == PageProperty) {
                PreviewPage? page = Page;
                askedCenter = null;
                (Point Center, float ZoomFactor)? samePlace = FindSamePlace(lastPage, page);
                UpdateDrawing(showTop: page?.PageNumber != lastPage?.PageNumber || page?.PaperSize.SizeInHundreths != lastPage?.PaperSize.SizeInHundreths);
                lastPage = page ?? lastPage;
                if (samePlace != null) {
                    SetZoom(samePlace.Value.ZoomFactor);
                    panAndZoom.CenterPoint = samePlace.Value.Center;
                }
            }
            else if (change.Property == ColorConverterProperty) {
                UpdateDrawing(showTop: false);
            }
            else if (change.Property == ViewportControllerProperty) {
                if (change.GetOldValue<MapViewportController?>() is MapViewportController oldController)
                    oldController.ShowAreaRequested -= ViewportController_ShowAreaRequested;
                if (change.GetNewValue<MapViewportController?>() is MapViewportController newController)
                    newController.ShowAreaRequested += ViewportController_ShowAreaRequested;
            }
        }

        // Find the center and the zoom with which a page shows the place of the map that the page before it shows, at the same size. Returns null when
        // a fit mode chooses them, or when the page does not have the place.
        // former: the page before it, or null.
        // page: the page, or null.
        private (Point Center, float ZoomFactor)? FindSamePlace(PreviewPage? former, PreviewPage? page)
        {
            if (fitMode != FitMode.None || former?.PlaceOfMap is not PlaceOfMap formerPlace || page?.PlaceOfMap is not PlaceOfMap place)
                return null;
            PointF pointOnMap = formerPlace.FindOnMap(Center);
            return place.Has(pointOnMap) ? (ToWorld(place.FindOnPage(pointOnMap)), ZoomFactor * formerPlace.Enlargement / place.Enlargement) : null;
        }

        // Show an area of the page, as the ViewModel asks.
        private void ViewportController_ShowAreaRequested(MapAreaShowMode mode, RectangleF area)
        {
            if (Page is PreviewPage page && area.Contains(new RectangleF(new PointF(), page.PaperSize.SizeInHundreths))) {
                FitPage();
                return;
            }

            fitMode = FitMode.None;
            Rect worldRect = new Rect(ToWorld(new PointF(area.Left, area.Bottom)), ToWorld(new PointF(area.Right, area.Top)));
            MapViewer.ShowArea(panAndZoom, mode, worldRect);
            askedCenter = (mode == MapAreaShowMode.FitRectangle) ? (worldRect.Center, panAndZoom.CenterPoint) : null;
        }

        // Convert a point of the page, in hundredths of an inch with Y down, to world coordinates, and back.
        private static Point ToWorld(PointF point)
        {
            return new Point(point.X * PreviewPageDrawing.MmPerHundredth, -point.Y * PreviewPageDrawing.MmPerHundredth);
        }

        private static PointF FromWorld(Point point)
        {
            return new PointF((float)(point.X / PreviewPageDrawing.MmPerHundredth), (float)(-point.Y / PreviewPageDrawing.MmPerHundredth));
        }

        // Recreate the drawing if the control is shown again after being detached.
        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            if (pageDrawing == null)
                UpdateDrawing(showTop: false);
        }

        // Release the drawing's cached bitmaps when the control is no longer shown (e.g., the dialog closes).
        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnDetachedFromVisualTree(e);
            RemoveDrawing();
        }

        // Draw the current page.
        // showTop: if true, scroll to the top of the page (used when the page changes).
        private void UpdateDrawing(bool showTop)
        {
            if (Page is not PreviewPage page) {
                RemoveDrawing();
                return;
            }

            if (pageDrawing != null) {
                pageDrawing.Show(page, ColorConverter);
            }
            else {
                pageDrawing = new PreviewPageDrawing(page, ColorConverter);
                cachedDrawing = new CachedDrawing(pageDrawing, pageDrawing.DrawEmptyPaper);
                panAndZoom.Drawing = cachedDrawing;
            }
            ApplyFitMode(showTop);
        }

        // Show nothing, and release the bitmaps of the renders.
        private void RemoveDrawing()
        {
            panAndZoom.Drawing = null;
            cachedDrawing?.Dispose();
            cachedDrawing = null;
            pageDrawing = null;
        }

        // Apply the current fit mode, if any, to the current drawing.
        // showTop: if true, scroll so the top of the page is visible; otherwise keep the current scroll position.
        private void ApplyFitMode(bool showTop)
        {
            IAvaloniaDrawing? drawing = panAndZoom.Drawing;
            if (drawing == null)
                return;

            Rect bounds = drawing.Bounds;

            applyingZoom = true;
            try {
                switch (fitMode) {
                case FitMode.FitPage:
                    panAndZoom.FitRectangle(bounds);
                    break;

                case FitMode.FitWidth:
                    // Fit a very short rectangle spanning the width of the drawing; FitRectangle zooms by
                    // whichever dimension is tighter, which is then the width. The rectangle is at the top of
                    // the drawing (largest Y), so after scroll constraints are applied the top is visible.
                    double centerY = showTop ? bounds.Bottom : panAndZoom.CenterPoint.Y;
                    panAndZoom.FitRectangle(new Rect(bounds.Left, centerY - 0.5, bounds.Width, 1.0));
                    break;

                default:
                    if (showTop)
                        panAndZoom.CenterPoint = new Point(bounds.Center.X, bounds.Bottom);
                    break;
                }
            }
            finally {
                applyingZoom = false;
            }
        }

        // Set the zoom factor, keeping the center of the window fixed.
        private void SetZoom(float newZoom)
        {
            applyingZoom = true;
            try {
                panAndZoom.ZoomAroundPoint(panAndZoom.CenterPoint, newZoom);
            }
            finally {
                applyingZoom = false;
            }
        }

        // Bring the asked point to the center again, or re-apply the fit mode, when the control is resized.
        private void PanAndZoom_SizeChanged(object? sender, SizeChangedEventArgs e)
        {
            if (askedCenter is (Point asked, Point got) && panAndZoom.CenterPoint == got) {
                panAndZoom.CenterPoint = asked;
                askedCenter = (asked, panAndZoom.CenterPoint);
            }
            ApplyFitMode(showTop: false);
        }

        // Forward zoom factor changes; a zoom not made by this control (e.g., mouse wheel) ends the fit mode.
        private void PanAndZoom_PropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property == PanAndZoom.ZoomFactorProperty) {
                if (!applyingZoom)
                    fitMode = FitMode.None;
                RaisePropertyChanged(ZoomFactorProperty, (float)e.OldValue!, (float)e.NewValue!);
            }
        }

        // Pan by dragging with the left or middle mouse button.
        private void PanAndZoom_MouseActivity(object? sender, BasicMouseEventArgs e)
        {
            if (e.BasicAction == BasicMouseAction.Down && (e.Button == MouseButton.Left || e.Button == MouseButton.Middle)) {
                panAndZoom.BeginPanning(e.LogicalPixelLocation, e.Button);
            }
        }

        // Tell the new center.
        private void PanAndZoom_ViewportChanged(object? sender, ViewportChangedEventArgs e)
        {
            Center = FromWorld(e.CenterPoint);
        }

        // Constrain scrolling: in each dimension, if the drawing (page plus surrounding margin) is smaller than the
        // viewport, center it; otherwise keep the center of the viewport on the page.
        private void PanAndZoom_ViewportChanging(object? sender, ViewportChangedEventArgs e)
        {
            Rect bounds = e.DrawingBounds;
            Size viewportSize = e.Viewport.Size;
            if (bounds.Width <= 0 || bounds.Height <= 0 || viewportSize.Width <= 0 || viewportSize.Height <= 0)
                return;

            e.CenterPoint = new Point(ConstrainCenter(e.CenterPoint.X, bounds.Left, bounds.Right, viewportSize.Width),
                                      ConstrainCenter(e.CenterPoint.Y, bounds.Top, bounds.Bottom, viewportSize.Height));
        }

        // Constrain one coordinate of the viewport center, as described in PanAndZoom_ViewportChanging.
        // center: the proposed center coordinate.
        // min, max: the extent of the drawing in this dimension.
        // viewportExtent: the size of the viewport in this dimension.
        private static double ConstrainCenter(double center, double min, double max, double viewportExtent)
        {
            double middle = (min + max) / 2, farthest = Math.Min((max - min) / 2 - PreviewPageDrawing.PaperMarginMm, FreedomOfCenter * Math.Max(0, max - min - viewportExtent) / 2);
            return Math.Clamp(center, middle - farthest, middle + farthest);
        }
    }
}
