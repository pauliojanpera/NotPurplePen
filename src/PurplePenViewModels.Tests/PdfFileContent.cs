// PdfFileContent.cs
//
// Reads what the PDF files of the exports draw, and the document of the maps that they embed.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using Matrix = System.Numerics.Matrix3x2;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Reads the content of PDF files.
    /// </summary>
    internal static class PdfFileContent
    {
        /// <summary>
        /// Reads what the pages draw: their content streams, with those of the form XObjects that they paint in their places.
        /// </summary>
        /// <param name="path">The path of the PDF.</param>
        public static string ReadDrawing(string path)
        {
            using PdfDocument pdf = PdfReader.Open(path, PdfDocumentOpenMode.Import);
            return string.Concat(pdf.Pages.Cast<PdfPage>().Select(page => ReadStream(page.Contents.CreateSingleContent(), page.Resources)));
        }

        /// <summary>
        /// Reads the document of the maps (npp:document), which the PDF embeds as its only file.
        /// </summary>
        /// <param name="path">The path of the PDF.</param>
        public static string ReadMapDocument(string path)
        {
            using PdfDocument pdf = PdfReader.Open(path, PdfDocumentOpenMode.Import);
            PdfDictionary embeddedFiles = pdf.Internals.Catalog.Elements.GetDictionary("/Names")!.Elements.GetDictionary("/EmbeddedFiles")!;
            PdfDictionary fileSpecification = embeddedFiles.Elements.GetArray("/Names")!.Elements.GetDictionary(1)!;
            return Encoding.UTF8.GetString(fileSpecification.Elements.GetDictionary("/EF")!.Elements.GetDictionary("/F")!.Stream!.UnfilteredValue);
        }

        /// <summary>
        /// Reads the points of the paths that the pages draw, in points of the page from its bottom left corner, in the order in which they
        /// are drawn. A form XObject has the same coordinates as the place that paints it.
        /// </summary>
        /// <param name="path">The path of the PDF.</param>
        public static PointF[] ReadPathPoints(string path)
        {
            List<PointF> points = new List<PointF>();
            Stack<Matrix> saved = new Stack<Matrix>();
            Matrix transform = Matrix.Identity;
            List<float> operands = new List<float>();
            foreach (string token in Regex.Split(ReadDrawing(path), @"\s+")) {
                if (float.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out float number)) {
                    operands.Add(number);
                    continue;
                }

                switch (token) {
                    case "q":
                        saved.Push(transform);
                        break;
                    case "Q":
                        transform = saved.Pop();
                        break;
                    case "cm":
                        transform = new Matrix(operands[0], operands[1], operands[2], operands[3], operands[4], operands[5]) * transform;
                        break;
                    case "m" or "l" or "c":
                        for (int index = 0; index < operands.Count; index += 2) {
                            System.Numerics.Vector2 point = System.Numerics.Vector2.Transform(new System.Numerics.Vector2(operands[index], operands[index + 1]), transform);
                            points.Add(new PointF(point.X, point.Y));
                        }
                        break;
                }
                operands.Clear();
            }
            return points.ToArray();
        }

        // Reads a content stream, with those of the form XObjects that it paints in their places.
        // content: the stream.
        // resources: the resources that the content stream names.
        private static string ReadStream(PdfDictionary content, PdfDictionary resources)
        {
            return Regex.Replace(Encoding.ASCII.GetString(content.Stream!.UnfilteredValue), @"(/\S+)\s+Do\b", painting => {
                PdfDictionary xObject = resources.Elements.GetDictionary("/XObject")!.Elements.GetDictionary(painting.Groups[1].Value)!;
                return (xObject.Elements.GetName("/Subtype") == "/Form") ? ReadStream(xObject, xObject.Elements.GetDictionary("/Resources")!) : "";
            });
        }
    }
}
