#if TEST
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;
using System;
using System.Drawing;

namespace PurplePen.Tests
{
    // Utilities for rendering test output through Skia into bitmaps.
    internal static class TestRenderingUtils
    {
        // Create a bitmap and map the given drawing-coordinate rectangle onto the full bitmap.
        // Set yAxisIncreasesUpward for map coordinates, where the bottom of the rectangle maps
        // to the bottom of the bitmap and the top maps to the top of the bitmap.
        public static SKBitmap RenderToBitmap(int width, int height, RectangleF rectangle, bool yAxisIncreasesUpward, Action<IGraphicsTarget> draw)
        {
            SKBitmap bitmap = new SKBitmap(new SKImageInfo(width, height, SKImageInfo.PlatformColorType, SKAlphaType.Premul));
            using (SKCanvas canvas = new SKCanvas(bitmap)) {
                canvas.Clear(SKColors.White);

                float horizontalScale = width / rectangle.Width;
                float verticalScale = height / rectangle.Height;
                canvas.Scale(horizontalScale, yAxisIncreasesUpward ? -verticalScale : verticalScale);
                canvas.Translate(-rectangle.Left, yAxisIncreasesUpward ? -rectangle.Bottom : -rectangle.Top);

                using (Skia_GraphicsTarget graphicsTarget = new Skia_GraphicsTarget(canvas, false))
                    draw(graphicsTarget);
            }

            return bitmap;
        }

        // Draw onto an existing bitmap, with no coordinate mapping, using Skia_GraphicsTarget.
        public static void RenderToExistingBitmap(SKBitmap bitmap, Action<IGraphicsTarget> draw)
        {
            using (SKCanvas canvas = new SKCanvas(bitmap))
            using (Skia_GraphicsTarget graphicsTarget = new Skia_GraphicsTarget(canvas, false))
                draw(graphicsTarget);
        }
    }
}
#endif
