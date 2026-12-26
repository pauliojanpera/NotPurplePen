using System;
using System.Drawing;

using PurplePen.MapModel;
using PurplePen.Graphics2D;
using Matrix = PurplePen.Graphics2D.Matrix;

namespace PurplePen
{
    // The screened view of a map display (PresentationDrawing.ScreenedView): it shows the bits that a target device gets when it
    // prints a page, or what the device makes of them on its paper, where the colorants spread (SpreadModel). The view draws its
    // area at the resolution of the device on the four-color route (FourColorRoute), so its bits are those that the route gives
    // to the device. Where a pixel of the view covers several result pixels, it shows the mean of their light, as the eye joins
    // the dots of a print into a tone. The map view shows the bits of the page as it is on the map, and a preview shows the paper,
    // with a turned page as it goes out. A screened view does not change after it is made, and two are equal when they show the
    // same.
    public sealed class ScreenedView : IEquatable<ScreenedView>
    {
        // The most result pixels that a pixel of the view covers when the view shows the exact bits: one, with room for the
        // rounding of the area. Beyond it, they cannot be told apart, and the input of the reduction follows the resolution of
        // the view.
        private const double MaxExactPixels = 1.001;

        // The subsamples of a coarse input to a pixel of the view. The time of a drawing follows the pixels of the view, and a
        // map that fills only a part of the view is drawn finer.
        private const int CoarseSubsamplesOfPixel = 16;

        // Make a screened view.
        // targetDevice: the device.
        // page: the page on the map.
        // scaleRatio: the ratio of the print scale to the map scale (CourseView.ScaleRatio).
        // isTurned: whether the device gets the page turned a quarter turn clockwise.
        // showsPaper: whether the view shows the paper, and not the bits.
        public ScreenedView(DeviceProfile targetDevice, RectangleF page, float scaleRatio, bool isTurned = false, bool showsPaper = false)
        {
            TargetDevice = targetDevice;
            Page = page;
            ScaleRatio = scaleRatio;
            IsTurned = isTurned;
            ShowsPaper = showsPaper;
        }

        public DeviceProfile TargetDevice { get; }
        public RectangleF Page { get; }
        public float ScaleRatio { get; }
        public bool IsTurned { get; }
        public bool ShowsPaper { get; }

        // Draw an area of the map onto a graphics target.
        // mapDisplay: the map display.
        // target: the graphics target.
        // area: the area, in map coordinates.
        // pixelSize: the size of a pixel of the view, in map coordinates.
        // colorConverter: gives the color of each combination of the process colorants at full tone.
        // throwOnCancel: called now and then to throw if the drawing is to stop, or null.
        public void Draw(MapDisplay mapDisplay, IGraphicsTarget target, RectangleF area, float pixelSize, IColorConverter colorConverter, Action throwOnCancel)
        {
            using (DrawingTurn turn = new DrawingTurn(GetOrder(area, mapDisplay.Bounds, pixelSize), throwOnCancel)) {
                FourColorRoute route = new FourColorRoute(mapDisplay, TargetDevice, Page, ScaleRatio, IsTurned);
                Matrix pixelsToMap = route.MapToPixels;
                RectangleF areaInPixels = Geometry.TransformRectangle(pixelsToMap, area);
                pixelsToMap.Invert();
                SizeF areaOnPage = IsTurned ? new SizeF(area.Height, area.Width) : area.Size;
                Size size = new Size(Math.Max(1, (int)Math.Round(areaOnPage.Width / pixelSize)), Math.Max(1, (int)Math.Round(areaOnPage.Height / pixelSize)));
                using (IGraphicsBitmap bitmap = DrawBitmap(mapDisplay, route, areaInPixels, size, colorConverter, turn, throwOnCancel)) {
                    target.PushTransform(pixelsToMap);
                    target.DrawBitmap(bitmap, areaInPixels, BitmapScaling.NearestNeighbor);
                    target.PopTransform();
                }
            }
        }

        // The order of the turn of a drawing. A viewer draws the visible area, its surroundings and the whole map at the same
        // time, and shows the last two until the next visible area is ready. So the smallest area goes first, and of two drawings
        // of the same area the one with the fewest pixels. The whole map is last, as the visible area can be larger than it.
        // area: the area of the drawing.
        // bounds: the bounds of the map.
        // pixelSize: the size of a pixel of the view.
        private static float GetOrder(RectangleF area, RectangleF bounds, float pixelSize)
        {
            bool isWholeMap = Math.Abs(area.Left - bounds.Left) < pixelSize && Math.Abs(area.Top - bounds.Top) < pixelSize
                              && Math.Abs(area.Right - bounds.Right) < pixelSize && Math.Abs(area.Bottom - bounds.Bottom) < pixelSize;
            return isWholeMap ? float.MaxValue : area.Width * area.Height / pixelSize;
        }

        // Draw an area of the page, as the device gets it, into a bitmap with the pixels of the view.
        // mapDisplay, colorConverter, throwOnCancel: as in the drawing onto a graphics target.
        // route: the route of the page.
        // areaInPixels: the area, in result pixels from the top left corner of the page.
        // size: the pixels of the view, across and down the page.
        // turn: the turn of the drawing, which gives way after each band.
        private IGraphicsBitmap DrawBitmap(MapDisplay mapDisplay, FourColorRoute route, RectangleF areaInPixels, Size size, IColorConverter colorConverter, DrawingTurn turn, Action throwOnCancel)
        {
            LightOfPixels light = ShowsPaper ? new LightOfPaper(size, areaInPixels, colorConverter, TargetDevice) : new LightOfBits(size, areaInPixels, colorConverter);
            Action<Rectangle, byte[][][]> receiveBand = (band, bits) => {
                light.Add(band, bits);
                turn.GiveWay();
            };

            // Outside the map and the course, the page is blank. The paper has what the device gets, which is the page alone.
            RectangleF drawn = Geometry.TransformRectangle(route.MapToPixels, RectangleF.Inflate(mapDisplay.Bounds, 5, 5));
            if (ShowsPaper)
                drawn.Intersect(new RectangleF(new PointF(), FourColorRoute.GetPageSize(TargetDevice, Page, ScaleRatio, IsTurned)));
            RectangleF shown = RectangleF.Intersect(drawn, areaInPixels);
            if (!shown.IsEmpty) {
                Rectangle pixels = FindPixels(RectangleF.Intersect(drawn, RectangleF.Inflate(areaInPixels, light.Reach.Width, light.Reach.Height))), shownPixels = FindPixels(shown);
                if (light.PixelsAcross * light.PixelsDown <= MaxExactPixels)
                    route.Reduce(pixels, receiveBand, throwOnCancel);
                else
                    route.ReduceCoarsely(pixels, (double)CoarseSubsamplesOfPixel * size.Width * size.Height / shownPixels.Width / shownPixels.Height, receiveBand, throwOnCancel);
                light.Finish();
            }
            return light.ToBitmap();
        }

        // Find the result pixels that an area touches.
        // area: the area, in result pixels.
        private static Rectangle FindPixels(RectangleF area)
        {
            return Rectangle.FromLTRB((int)Math.Floor(area.Left), (int)Math.Floor(area.Top), (int)Math.Ceiling(area.Right), (int)Math.Ceiling(area.Bottom));
        }

        public bool Equals(ScreenedView other)
        {
            return other != null && TargetDevice.Equals(other.TargetDevice) && Page == other.Page && ScaleRatio == other.ScaleRatio && IsTurned == other.IsTurned
                && ShowsPaper == other.ShowsPaper;
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as ScreenedView);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(TargetDevice, Page, ScaleRatio, IsTurned, ShowsPaper);
        }
    }
}
