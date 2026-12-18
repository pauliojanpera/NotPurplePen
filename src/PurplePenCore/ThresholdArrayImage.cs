using System;
using System.IO;
using PurplePen.Graphics2D;
using PurplePen.MapModel;

namespace PurplePen
{
    // Reads the array of thresholds of a threshold method from a gray image, for the color definition dialog: each pixel
    // is the threshold of its sample. The gray value g of a pixel, from 0 for black to 255 for white, is the threshold
    // 1 + g × 254 / 255, rounded, so that a black pixel inks its sample at the lowest share and a white pixel only at the
    // full share. A pixel of color gives its luma.
    public static class ThresholdArrayImage
    {
        // The largest array that the reading takes, across and down, in pixels.
        public const int MaxSize = 1024;

        // Read a threshold method from a gray image.
        // fileName: the file of the image.
        // name: the name of the method.
        // Throws ApplicationException, with a message for the user, when the image cannot be read or is too large.
        public static ThresholdMethod Read(string fileName, string name)
        {
            IGraphicsBitmap bitmap;
            try {
                using (Stream stream = new FileStream(fileName, FileMode.Open, FileAccess.Read))
                    bitmap = Services.BitmapLoader.ReadBitmapFromStream(stream);
            }
            catch (Exception e) {
                throw new ApplicationException(string.Format(MiscText.ThresholdArrayImageCannotBeRead, fileName, e.Message), e);
            }
            if (bitmap == null)
                throw new ApplicationException(string.Format(MiscText.ThresholdArrayImageCannotBeRead, fileName, ""));

            using (bitmap) {
                int width = bitmap.PixelWidth, height = bitmap.PixelHeight;
                if (width > MaxSize || height > MaxSize)
                    throw new ApplicationException(string.Format(MiscText.ThresholdArrayImageTooLarge, width, height, MaxSize));

                byte[] thresholds = new byte[width * height];
                byte[] rgb = new byte[3 * width];
                for (int y = 0; y < height; ++y) {
                    bitmap.CopyRowRgb(y, rgb);
                    for (int x = 0; x < width; ++x) {
                        int luma = (299 * rgb[3 * x] + 587 * rgb[3 * x + 1] + 114 * rgb[3 * x + 2] + 500) / 1000;
                        thresholds[y * width + x] = (byte)(1 + (luma * 254 + 127) / 255);
                    }
                }
                return new ThresholdMethod(name, width, height, thresholds);
            }
        }
    }
}
