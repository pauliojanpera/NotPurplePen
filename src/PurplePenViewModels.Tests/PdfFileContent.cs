// PdfFileContent.cs
//
// Reads what the PDF files of the exports draw, and the document of the maps that they embed.

using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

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
