#if TEST
using System;
using System.Drawing;
using PurplePen.Graphics2D;
using SkiaSharp;
using TestingUtils;

namespace PurplePen.MapModel.Tests
{
    // Draws maps with Skia, for the tests that check a map by its image.
    internal static class MapImageTestUtil
    {
        // Draw an area of a map into an image, with the y axis of the map pointing up, and compare the image with its baseline. The
        // image is anti-aliased, so that lines thinner than a pixel are in it.
        // imageSize: the size of the image in pixels.
        // mapArea: the area of the map that the image shows.
        // baselineFileName: the path of the baseline.
        // draw: draws the area into a graphics target, in map coordinates.
        public static void CheckImage(Size imageSize, RectangleF mapArea, string baselineFileName, Action<IGraphicsTarget> draw)
        {
            SKBitmap image;
            using (Skia_BitmapGraphicsTarget grTarget = new Skia_BitmapGraphicsTarget(imageSize.Width, imageSize.Height, false, CmykColor.FromCmyk(0, 0, 0, 0), mapArea, true)) {
                grTarget.PushAntiAliasing(true);
                draw(grTarget);
                grTarget.PopAntiAliasing();
                image = ((Skia_Bitmap)grTarget.FinishBitmap()).Bitmap;
            }

            BitmapTestUtil.CompareBitmapBaseline(image, baselineFileName);
        }
    }
}
#endif
