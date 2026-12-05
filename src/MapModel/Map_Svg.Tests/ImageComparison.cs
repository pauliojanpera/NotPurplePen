using System;
using System.IO;
using SkiaSharp;

namespace Map_Svg.Tests
{
    // Compares Chromium's image of a document with the image it should match, within a pixel tolerance (F-1), and
    // measures how far the two differ.
    public static class ImageComparison
    {
        // The channel differences that the measurement counts pixels beyond.
        private static readonly int[] measuredDifferences = { 0, 8, 32, 64 };

        // Describe how Chromium's image falls outside the tolerance of the image it should match, or return null when no
        // pixel does. The differences are measured into the loop's results as measurements/<name>.tsv; beyond the
        // tolerance, Chromium's image and an image of the pixels outside it go there as renderings/<name>.png and
        // differences/<name>.png. Chromium's image of every comparison is kept as renderings/<name>.png in the directory
        // of renderings, when there is one.
        // name: the name of the case, which names the saved files.
        // expected: the image to match.
        // rendering: Chromium's image.
        // tolerance: how far the images may differ.
        public static string DescribeDifference(string name, SKBitmap expected, SKBitmap rendering, PixelTolerance tolerance)
        {
            return DescribeDifference(name, expected, rendering, tolerance, out int pixelsOutside);
        }

        // Describe how Chromium's image falls outside the tolerance of the image it should match, or return null when no
        // pixel does, as the other overload does, and give how many pixels lie outside the tolerance.
        // name: the name of the case, which names the saved files.
        // expected: the image to match.
        // rendering: Chromium's image.
        // tolerance: how far the images may differ.
        // pixelsOutside: receives how many pixels lie outside the tolerance, or -1 when the images differ in size.
        public static string DescribeDifference(string name, SKBitmap expected, SKBitmap rendering, PixelTolerance tolerance, out int pixelsOutside)
        {
            return DescribeDifferenceIn("", "Chromium's image", "", name, expected, rendering, tolerance, out pixelsOutside);
        }

        // Describe how a browser's image of a document falls outside the tolerance of Chromium's image of the same
        // document (F-5), or return null when no pixel does, as DescribeDifference describes Chromium's image against a
        // reference: the differences are measured into browsers/<browser>/measurements/<name>.tsv, and beyond the
        // tolerance the browser's image and the image of the pixels outside it go to browsers/<browser>/renderings/ and
        // browsers/<browser>/differences/. The browser's image of every comparison is kept as browsers/<browser>/<name>.png
        // in the directory of renderings, when there is one.
        // browser: the browser, Firefox or WebKit.
        // name: the name of the document, which names the saved files.
        // chromium: Chromium's image of the document.
        // rendering: the browser's image of it.
        // tolerance: how far the images may differ.
        // pixelsOutside: receives how many pixels lie outside the tolerance, or -1 when the images differ in size.
        public static string DescribeBrowserDifference(Browser browser, string name, SKBitmap chromium, SKBitmap rendering, PixelTolerance tolerance,
                                                       out int pixelsOutside)
        {
            return DescribeDifferenceIn(BrowserFolder(browser), browser + "'s image", " of Chromium's", name, chromium, rendering, tolerance, out pixelsOutside);
        }

        // The folder of the loop's results that holds what the browser check measured of a browser.
        // browser: the browser.
        public static string BrowserFolder(Browser browser)
        {
            return Path.Combine("browsers", browser.ToString().ToLowerInvariant());
        }

        // Describe how an image falls outside the tolerance of the image it should match, or return null when no pixel
        // does, measuring the differences into a folder of the loop's results, and keeping the images there beyond the
        // tolerance and in the directory of renderings always.
        // folder: the folder within the results and the directory of renderings, or the empty string for their roots.
        // subject: what the image is, in the words of a failure, such as "Chromium's image".
        // ofExpected: what the tolerance is of, in the words of a failure, such as " of Chromium's", or the empty string.
        // name: the name of the case, which names the saved files.
        // expected: the image to match.
        // rendering: the image.
        // tolerance: how far the images may differ.
        // pixelsOutside: receives how many pixels lie outside the tolerance, or -1 when the images differ in size.
        private static string DescribeDifferenceIn(string folder, string subject, string ofExpected, string name, SKBitmap expected, SKBitmap rendering,
                                                   PixelTolerance tolerance, out int pixelsOutside)
        {
            LoopResults.KeepRendering(folder.Length == 0 ? Path.Combine("renderings", name + ".png") : Path.Combine(folder, name + ".png"), rendering);
            pixelsOutside = -1;
            if (expected.Width != rendering.Width || expected.Height != rendering.Height) {
                LoopResults.SaveImage(Path.Combine(folder, "renderings", name + ".png"), rendering);
                return string.Format("{5} of {0} is {1}x{2} pixels, the image it should match {3}x{4}.",
                                     name, rendering.Width, rendering.Height, expected.Width, expected.Height, subject);
            }

            int[] excess = MeasureExcess(expected, rendering, tolerance);
            int largestExcess = 0;
            pixelsOutside = 0;
            foreach (int pixelExcess in excess) {
                if (pixelExcess > 0) {
                    ++pixelsOutside;
                    largestExcess = Math.Max(largestExcess, pixelExcess);
                }
            }
            LoopResults.SaveText(Path.Combine(folder, "measurements", name + ".tsv"),
                                 MeasureDifferences(expected, rendering, pixelsOutside, largestExcess));
            if (pixelsOutside == 0)
                return null;

            LoopResults.SaveImage(Path.Combine(folder, "renderings", name + ".png"), rendering);
            string differencePath = Path.Combine(folder, "differences", name + ".png");
            using (SKBitmap difference = ShowPixelsOutside(expected, excess))
                LoopResults.SaveImage(differencePath, difference);
            return string.Format("{4} of {0} has {1} pixels outside the tolerance{5} ({2}), by up to {3} levels; see {6}.",
                                 name, pixelsOutside, tolerance, largestExcess, subject, ofExpected, differencePath.Replace('\\', '/'));
        }

        // Measure, for each pixel, how many levels a color channel of either image lies beyond the range the tolerance
        // holds it to in the other image: zero where every channel lies within it, both ways round, and zero at an edge
        // where the two images, blurred, agree within the tolerance's edge levels and edge share of the contrast.
        // expected: the image to match.
        // rendering: Chromium's image, of the same size.
        // tolerance: how far the images may differ.
        public static int[] MeasureExcess(SKBitmap expected, SKBitmap rendering, PixelTolerance tolerance)
        {
            int width = expected.Width, height = expected.Height;
            byte[][] expectedChannels = SplitChannels(expected), renderedChannels = SplitChannels(rendering);
            int[] excess = new int[width * height];
            bool[] atEdge = new bool[width * height];
            for (int channel = 0; channel < 3; ++channel) {
                CompareWithinReach(excess, atEdge, renderedChannels[channel], expectedChannels[channel], width, height, tolerance);
                CompareWithinReach(excess, atEdge, expectedChannels[channel], renderedChannels[channel], width, height, tolerance);
            }
            PassEdgesWhoseBlurredImagesAgree(excess, atEdge, expectedChannels, renderedChannels, width, height, tolerance);
            return excess;
        }

        // Raise each pixel's excess to how far a channel of one image lies beyond the range that channel takes in the
        // other image within the tolerance's reach, widened by its slack, and mark the pixels where that range is wider
        // than the slack: an edge lies within reach of them.
        // excess: the excess of each pixel so far.
        // atEdge: whether an edge lies within reach of each pixel, so far.
        // values: the channel held to the range.
        // range: the channel whose neighbourhoods give the range.
        // width, height: the size of the images.
        // tolerance: how far the images may differ.
        private static void CompareWithinReach(int[] excess, bool[] atEdge, byte[] values, byte[] range, int width, int height, PixelTolerance tolerance)
        {
            byte[] lowest = FindWithinReach(range, width, height, tolerance.Reach, false);
            byte[] highest = FindWithinReach(range, width, height, tolerance.Reach, true);
            for (int index = 0; index < values.Length; ++index) {
                int beyond = Math.Max(lowest[index] - tolerance.Slack - values[index], values[index] - highest[index] - tolerance.Slack);
                if (beyond > excess[index])
                    excess[index] = beyond;
                if (highest[index] - lowest[index] > tolerance.Slack)
                    atEdge[index] = true;
            }
        }

        // Clear the excess of each pixel outside the range at an edge where the two images, each blurred, differ in every
        // channel by no more than the tolerance's edge levels, and no more than its edge share of the contrast around the
        // pixel: there the rasterizers mixed the colors of meeting edges each their own way. Held to its contrast, a
        // faint edge is held as closely as a dark one.
        // excess: the excess of each pixel.
        // atEdge: whether an edge lies within reach of each pixel.
        // expected, rendering: the channels of the two images.
        // width, height: the size of the images.
        // tolerance: how far the images may differ.
        private static void PassEdgesWhoseBlurredImagesAgree(int[] excess, bool[] atEdge, byte[][] expected, byte[][] rendering, int width, int height, PixelTolerance tolerance)
        {
            if (tolerance.EdgeBlur <= 0)
                return;
            double[] kernel = MakeGaussianKernel(tolerance.EdgeBlur);
            int blurReach = kernel.Length / 2;

            // The levels the blurred images may differ by at each pixel to judge, or -1 where there is none to judge.
            double[] allowed = new double[excess.Length];
            bool anyToJudge = false;
            for (int y = 0; y < height; ++y) {
                for (int x = 0; x < width; ++x) {
                    int index = y * width + x;
                    if (excess[index] > 0 && atEdge[index]) {
                        allowed[index] = Math.Min(tolerance.EdgeLevels, tolerance.EdgeShare * MeasureContrast(expected, rendering, width, height, x, y, blurReach));
                        anyToJudge = true;
                    }
                    else {
                        allowed[index] = -1;
                    }
                }
            }
            if (!anyToJudge)
                return;

            for (int channel = 0; channel < 3; ++channel) {
                double[] blurredExpected = Blur(expected[channel], width, height, kernel);
                double[] blurredRendering = Blur(rendering[channel], width, height, kernel);
                for (int index = 0; index < excess.Length; ++index) {
                    if (allowed[index] >= 0 && Math.Abs(blurredExpected[index] - blurredRendering[index]) > allowed[index])
                        allowed[index] = -1;
                }
            }
            for (int index = 0; index < excess.Length; ++index) {
                if (allowed[index] >= 0)
                    excess[index] = 0;
            }
        }

        // Measure the contrast around a pixel: the widest range a color channel takes within a reach of it in either
        // image, counting what lies beyond the images as white.
        // expected, rendering: the channels of the two images.
        // width, height: the size of the images.
        // x, y: the pixel.
        // reach: how many pixels away the range is taken.
        private static int MeasureContrast(byte[][] expected, byte[][] rendering, int width, int height, int x, int y, int reach)
        {
            int contrast = 0;
            foreach (byte[][] channels in new byte[][][] { expected, rendering }) {
                foreach (byte[] values in channels) {
                    int lowest = 255, highest = 0;
                    for (int row = y - reach; row <= y + reach; ++row) {
                        for (int column = x - reach; column <= x + reach; ++column) {
                            int value = (row < 0 || row >= height || column < 0 || column >= width) ? 255 : values[row * width + column];
                            lowest = Math.Min(lowest, value);
                            highest = Math.Max(highest, value);
                        }
                    }
                    contrast = Math.Max(contrast, highest - lowest);
                }
            }
            return contrast;
        }

        // Make the weights of a Gaussian blur, reaching four standard deviations to each side, summing to 1.
        // standardDeviation: the standard deviation, in pixels.
        private static double[] MakeGaussianKernel(double standardDeviation)
        {
            int radius = (int) Math.Ceiling(4 * standardDeviation);
            double[] kernel = new double[2 * radius + 1];
            double sum = 0;
            for (int offset = -radius; offset <= radius; ++offset) {
                kernel[offset + radius] = Math.Exp(-offset * offset / (2 * standardDeviation * standardDeviation));
                sum += kernel[offset + radius];
            }
            for (int index = 0; index < kernel.Length; ++index)
                kernel[index] /= sum;
            return kernel;
        }

        // Blur a channel along its rows and then its columns, counting what lies beyond the image as white.
        // values: the channel.
        // width, height: the size of the image.
        // kernel: the weights of the blur.
        private static double[] Blur(byte[] values, int width, int height, double[] kernel)
        {
            int radius = kernel.Length / 2;
            double[] alongRows = new double[values.Length];
            for (int y = 0; y < height; ++y) {
                for (int x = 0; x < width; ++x) {
                    double sum = 0;
                    for (int step = -radius; step <= radius; ++step) {
                        int column = x + step;
                        sum += kernel[step + radius] * ((column < 0 || column >= width) ? 255 : values[y * width + column]);
                    }
                    alongRows[y * width + x] = sum;
                }
            }

            double[] result = new double[values.Length];
            for (int y = 0; y < height; ++y) {
                for (int x = 0; x < width; ++x) {
                    double sum = 0;
                    for (int step = -radius; step <= radius; ++step) {
                        int row = y + step;
                        sum += kernel[step + radius] * ((row < 0 || row >= height) ? 255 : alongRows[row * width + x]);
                    }
                    result[y * width + x] = sum;
                }
            }
            return result;
        }

        // Find, for each pixel, the lowest or highest value a channel takes within reach of it, counting what lies beyond
        // the image as white: the blank paper around the page.
        // values: the channel.
        // width, height: the size of the image.
        // reach: how many pixels away a value is found.
        // highest: whether to find the highest value rather than the lowest.
        private static byte[] FindWithinReach(byte[] values, int width, int height, int reach, bool highest)
        {
            // The square neighbourhood is the row neighbourhood of the column neighbourhood.
            byte[] alongRows = new byte[values.Length];
            for (int y = 0; y < height; ++y) {
                for (int x = 0; x < width; ++x) {
                    int found = highest ? 0 : 255;
                    for (int step = -reach; step <= reach; ++step) {
                        int column = x + step;
                        int value = (column < 0 || column >= width) ? 255 : values[y * width + column];
                        found = highest ? Math.Max(found, value) : Math.Min(found, value);
                    }
                    alongRows[y * width + x] = (byte) found;
                }
            }

            byte[] result = new byte[values.Length];
            for (int y = 0; y < height; ++y) {
                for (int x = 0; x < width; ++x) {
                    int found = highest ? 0 : 255;
                    for (int step = -reach; step <= reach; ++step) {
                        int row = y + step;
                        int value = (row < 0 || row >= height) ? 255 : alongRows[row * width + x];
                        found = highest ? Math.Max(found, value) : Math.Min(found, value);
                    }
                    result[y * width + x] = (byte) found;
                }
            }
            return result;
        }

        // Split an image into its red, green and blue channels.
        // image: the image.
        private static byte[][] SplitChannels(SKBitmap image)
        {
            SKColor[] pixels = image.Pixels;
            byte[][] channels = { new byte[pixels.Length], new byte[pixels.Length], new byte[pixels.Length] };
            for (int index = 0; index < pixels.Length; ++index) {
                channels[0][index] = pixels[index].Red;
                channels[1][index] = pixels[index].Green;
                channels[2][index] = pixels[index].Blue;
            }
            return channels;
        }

        // Make an image of the pixels outside the tolerance: red over a pale ghost of the image to match.
        // expected: the image to match.
        // excess: each pixel's excess beyond the tolerance.
        private static SKBitmap ShowPixelsOutside(SKBitmap expected, int[] excess)
        {
            SKColor[] pixels = expected.Pixels;
            SKColor[] shown = new SKColor[pixels.Length];
            for (int index = 0; index < pixels.Length; ++index) {
                if (excess[index] > 0) {
                    shown[index] = new SKColor(255, 0, 0);
                }
                else {
                    double luminance = 0.2126 * pixels[index].Red + 0.7152 * pixels[index].Green + 0.0722 * pixels[index].Blue;
                    byte ghost = (byte) Math.Round(255 - (255 - luminance) * 0.16);
                    shown[index] = new SKColor(ghost, ghost, ghost);
                }
            }
            SKBitmap image = new SKBitmap(expected.Width, expected.Height, SKColorType.Rgba8888, SKAlphaType.Opaque);
            image.Pixels = shown;
            return image;
        }

        // Measure how two images of one size differ, as a header line and a line of values, tab separated: the largest
        // difference in a color channel, how many pixels differ by more than each measured difference, and how many lie
        // outside the tolerance, by up to how many levels.
        // expected: the image to match.
        // rendering: Chromium's image.
        // pixelsOutside: how many pixels lie outside the tolerance.
        // largestExcess: by how many levels the farthest of them does.
        private static string MeasureDifferences(SKBitmap expected, SKBitmap rendering, int pixelsOutside, int largestExcess)
        {
            SKColor[] expectedPixels = expected.Pixels;
            SKColor[] renderedPixels = rendering.Pixels;
            int largestDifference = 0;
            int[] pixelsBeyond = new int[measuredDifferences.Length];
            for (int index = 0; index < expectedPixels.Length; ++index) {
                SKColor a = expectedPixels[index], b = renderedPixels[index];
                int difference = Math.Max(Math.Abs(a.Red - b.Red), Math.Max(Math.Abs(a.Green - b.Green), Math.Abs(a.Blue - b.Blue)));
                largestDifference = Math.Max(largestDifference, difference);
                for (int level = 0; level < measuredDifferences.Length; ++level) {
                    if (difference > measuredDifferences[level])
                        ++pixelsBeyond[level];
                }
            }

            string header = "largest difference\tpixels";
            string values = largestDifference + "\t" + expectedPixels.Length;
            for (int level = 0; level < measuredDifferences.Length; ++level) {
                header += "\tbeyond " + measuredDifferences[level];
                values += "\t" + pixelsBeyond[level];
            }
            header += "\toutside tolerance\tlargest excess";
            values += "\t" + pixelsOutside + "\t" + largestExcess;
            return header + "\n" + values + "\n";
        }
    }
}
