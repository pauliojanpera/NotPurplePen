using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using TestingUtils;

using PointF = System.Drawing.PointF;
using RectangleF = System.Drawing.RectangleF;

namespace Map_PDF.Tests
{
    // The colorant separations of the first page of a PDF file: the plate of each colorant, which the Ghostscript of the
    // repository draws with its device tiffsep. The device converts no colors.
    internal sealed class PdfSeparations
    {
        private const int Dpi = 100;
        private static readonly string[] processColorants = { "Cyan", "Magenta", "Yellow", "Black" };

        private readonly Dictionary<string, Image<L8>> plates = new Dictionary<string, Image<L8>>();
        private readonly RectangleF area;           // The area of the page, in the coordinates of its drawing.

        // Draw the colorant separations of a PDF file.
        // fileName: the PDF file.
        // folder: a folder for the plates.
        // area: the area of the map that the page shows, in millimetres with the Y axis up, or null to find it from the
        //   registration marks of the page (FindAreaFromMarks).
        // marks: the rectangle through the outermost points of the registration marks, or null.
        public PdfSeparations(string fileName, string folder, RectangleF? area, RectangleF? marks = null)
        {
            string plateFile = Path.Combine(folder, Path.GetFileNameWithoutExtension(fileName) + "-plate.tif");
            ProcessStartInfo startInfo = new ProcessStartInfo(TestUtil.GetToolFullPath("gswin32c.exe"),
                                                              FormattableString.Invariant($"-q -dSAFER -dBATCH -dNOPAUSE -r{Dpi} -sDEVICE=tiffsep \"-sOutputFile={plateFile}\" \"{fileName}\"")) {
                CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
            };

            // Ghostscript numbers the plates of the spot colorants, and prints their names in the order of the numbers.
            List<string> spotColorants = new List<string>();
            DataReceivedEventHandler readLine = (sender, line) => {
                const string heading = "%%SeparationName: ";
                lock (spotColorants) {
                    if (line.Data != null && line.Data.StartsWith(heading, StringComparison.Ordinal))
                        spotColorants.Add(line.Data.Substring(heading.Length).Trim());
                }
            };
            using (Process process = new Process { StartInfo = startInfo }) {
                process.OutputDataReceived += readLine;
                process.ErrorDataReceived += readLine;
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                process.WaitForExit();
            }

            foreach (string colorant in processColorants)
                plates.Add(colorant, Image.Load<L8>(Path.ChangeExtension(plateFile, "." + colorant + ".tif")));
            for (int index = 0; index < spotColorants.Count; ++index)
                plates.Add(spotColorants[index], Image.Load<L8>(Path.ChangeExtension(plateFile, ".s" + index + ".tif")));
            this.area = area ?? FindAreaFromMarks(marks.Value);
        }

        // The names of the colorants that have a plate, the process colorants first.
        public IReadOnlyList<string> Colorants
        {
            get { return plates.Keys.ToList(); }
        }

        // The share of a colorant at a point, from 0 to 1: the median of the pixels around it. A colorant without a plate has
        // the share 0.
        // colorant: the name of the colorant.
        // point: the point.
        public float GetShare(string colorant, PointF point)
        {
            Image<L8> plate;
            if (!plates.TryGetValue(colorant, out plate))
                return 0;
            int x = (int)((point.X - area.Left) / area.Width * plate.Width), y = (int)((area.Bottom - point.Y) / area.Height * plate.Height);
            List<int> shares = new List<int>();
            for (int row = y - 1; row <= y + 1; ++row) {
                for (int column = x - 1; column <= x + 1; ++column)
                    shares.Add(255 - plate[column, row].PackedValue);
            }
            shares.Sort();
            return shares[shares.Count / 2] / 255F;
        }

        // The area of the page, from its registration marks: the marks have the full tone of black, or of each spot colorant when
        // there are any, and nothing else on the page has it.
        // marks: the rectangle through the outermost points of the marks.
        private RectangleF FindAreaFromMarks(RectangleF marks)
        {
            Image<L8>[] platesOfMarks = plates.Where(plate => !processColorants.Contains(plate.Key)).Select(plate => plate.Value).ToArray();
            if (platesOfMarks.Length == 0)
                platesOfMarks = new Image<L8>[] { plates["Black"] };

            int width = platesOfMarks[0].Width, height = platesOfMarks[0].Height, left = width, top = height, right = 0, bottom = 0;
            for (int y = 0; y < height; ++y) {
                for (int x = 0; x < width; ++x) {
                    if (platesOfMarks.All(plate => plate[x, y].PackedValue < 10)) {
                        left = Math.Min(left, x);
                        right = Math.Max(right, x + 1);
                        top = Math.Min(top, y);
                        bottom = Math.Max(bottom, y + 1);
                    }
                }
            }
            float scaleX = marks.Width / (right - left), scaleY = marks.Height / (bottom - top);
            return new RectangleF(marks.Left - left * scaleX, marks.Bottom + top * scaleY - height * scaleY, width * scaleX, height * scaleY);
        }
    }
}
