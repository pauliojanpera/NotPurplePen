// OutputColors.cs
//
// Reads the colors of what the tests draw and export.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Reads the colors of the views, the previews and the files.
    /// </summary>
    internal static class OutputColors
    {
        /// <summary>
        /// Draws an area of a map display into an image of 200 × 200 pixels, as the map view draws it, and returns its pixels.
        /// </summary>
        /// <param name="view">The map display.</param>
        /// <param name="area">The area, in the coordinates of the map.</param>
        public static SKColor[] DrawView(MapDisplay view, RectangleF area)
        {
            using SKBitmap image = new SKBitmap(200, 200);
            using SKCanvas canvas = new SKCanvas(image);
            canvas.Clear(SKColors.White);
            canvas.Scale(image.Width / area.Width, image.Height / area.Height);
            canvas.Translate(-area.Left, -area.Top);
            using Skia_GraphicsTarget target = new Skia_GraphicsTarget(canvas, ownCanvas: false, view.ColorConverter);
            view.Draw(target, area, area.Width / image.Width, null);
            return image.Pixels;
        }

        /// <summary>
        /// Draws the only page of a preview, as the preview dialog shows it, and returns its pixels.
        /// </summary>
        /// <param name="recording">The recorded page.</param>
        /// <param name="colorConverter">The color converter of the preview.</param>
        public static SKColor[] DrawPreview(RecordingPrintTarget recording, IColorConverter colorConverter)
        {
            RecordedPrintPage page = recording.Pages.Single();
            using SKBitmap image = new SKBitmap((int)page.PaperSize.SizeInHundreths.Width, (int)page.PaperSize.SizeInHundreths.Height);
            using SKCanvas canvas = new SKCanvas(image);
            canvas.Clear(SKColors.White);
            using Skia_GraphicsTarget target = new Skia_GraphicsTarget(canvas, ownCanvas: false, colorConverter);
            Assert.That(page.Draw(target), Is.True);
            return image.Pixels;
        }

        /// <summary>
        /// Tells whether two colors differ by at most one level in each component, as the rounding of the shares of the colorants moves
        /// them.
        /// </summary>
        /// <param name="color">A color.</param>
        /// <param name="otherColor">The other color.</param>
        public static bool IsWithinALevel(SKColor color, SKColor otherColor)
        {
            return IsWithin(1, color, otherColor);
        }

        /// <summary>
        /// Tells whether two colors differ by at most some levels in each component.
        /// </summary>
        /// <param name="levels">The levels.</param>
        /// <param name="color">A color.</param>
        /// <param name="otherColor">The other color.</param>
        public static bool IsWithin(int levels, SKColor color, SKColor otherColor)
        {
            return Math.Abs(color.Red - otherColor.Red) <= levels && Math.Abs(color.Green - otherColor.Green) <= levels && Math.Abs(color.Blue - otherColor.Blue) <= levels;
        }

        /// <summary>
        /// Reads the colors of the fills and the strokes of a PDF whose colors are RGB, each once, in the order in which the pages draw them.
        /// </summary>
        /// <param name="path">The path of the PDF.</param>
        public static List<SKColor> ReadRgbOfPdf(string path)
        {
            return ReadPdf(path, "rg", 3).Select(shares => new SKColor(ToLevel(shares[0]), ToLevel(shares[1]), ToLevel(shares[2]))).ToList();
        }

        /// <summary>
        /// Reads the CMYK values of the fills and the strokes of a PDF whose colors are CMYK, each once, in the order in which the pages
        /// draw them, as FormatCmyk formats them.
        /// </summary>
        /// <param name="path">The path of the PDF.</param>
        public static List<string> ReadCmykOfPdf(string path)
        {
            return ReadPdf(path, "k", 4).Select(shares => FormatCmyk(CmykColor.FromCmyk(shares[0], shares[1], shares[2], shares[3]))).ToList();
        }

        // Reads the operands of the operators of a PDF that set a color, each once.
        // path: the path of the PDF.
        // fillOperator: the operator that sets the color of the fills, in lower case. That of the strokes is the same in upper case.
        // count: the number of the operands.
        private static IEnumerable<float[]> ReadPdf(string path, string fillOperator, int count)
        {
            string pattern = @"((?:[\d.]+\s+){" + count + "})(?:" + fillOperator + "|" + fillOperator.ToUpperInvariant() + @")\b";
            return Regex.Matches(PdfFileContent.ReadDrawing(path), pattern).Select(match => match.Groups[1].Value.Trim()).Distinct()
                .Select(operands => Regex.Split(operands, @"\s+").Select(operand => float.Parse(operand, CultureInfo.InvariantCulture)).ToArray());
        }

        private static byte ToLevel(float share)
        {
            return (byte)Math.Round(255 * share);
        }

        /// <summary>
        /// Reads the paints of an SVG, each once: the RGB value, and the CMYK value beside it, as FormatCmyk formats it, or null.
        /// </summary>
        /// <param name="svg">The document, or a part of it.</param>
        public static List<(SKColor Rgb, string? Cmyk)> ReadSvg(string svg)
        {
            return Regex.Matches(svg, @"(fill|stroke):(#[0-9a-f]+)(?:;\1:\2 icc-color\(cmyk,([^)]*)\))?").Select(match => (SKColor.Parse(match.Groups[2].Value), match.Groups[3].Success ? match.Groups[3].Value : null))
                .Distinct().ToList();
        }

        /// <summary>
        /// Formats a CMYK value as the SVG has it, for example ".76,0,.91,0".
        /// </summary>
        /// <param name="color">The value.</param>
        public static string FormatCmyk(CmykColor color)
        {
            return string.Join(",", new[] { color.Cyan, color.Magenta, color.Yellow, color.Black }.Select(share => (share == 0) ? "0" : share.ToString("#.###", CultureInfo.InvariantCulture)));
        }
    }
}
