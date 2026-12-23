using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;

namespace PurplePen.Graphics2D
{
    // Interface that abstracts writing to PDF Files.
    public interface IPdfWriter
    {
        // Create a PDF document writer to write a PDF.
        // cmykMode: whether the document has the CMYK values of the colors, or RGB values.
        // colorConverter: gives the RGB values of a document in RGB, or null for the conversion of the display (DisplayColorConverter).
        IPdfDocumentWriter CreateDocument(string fileName, string title, bool cmykMode, IColorConverter colorConverter = null);

        // Test whether we can read a page of a PDF. Returns true if we can, false if not.
        bool CanReadPdfPage(string pdfImport, int pageImport);
    }


    // Interface that abstracts writing to a single PDF file, using IGraphicsTarget
    // as the graphics interface for drawing.
    public interface IPdfDocumentWriter
    {
        // Begin writing to a blank page.
        IGraphicsTarget BeginPage(SizeF pageSizeInInches);

        // Begin writing a page that is initialized with the contents of an existing PDF page.
        // The pdfImport is the file name of the PDF to import from, and pageImport is the page number (0-based) to import from that file.
        // The page size is determined from the imported page.
        IGraphicsTarget BeginCopiedPage(string pdfImport, int pageImport);

        // Begin writing a page that is initialized with the partial contents of an existing PDF page.
        // The pdfImport is the file name of the PDF to import from, and pageImport is the page number (0-based) to import from that file.
        // partialSourcePageInInches is a rectangle in the coordinate space of the imported PDF page that specifies the portion of the page to import,
        // and destinationInInches is a rectangle in the coordinate space of the new PDF page that specifies where to place the imported portion.
        // With isTurned, the new page is that of the destination after a quarter turn clockwise, and pageSizeInInches is its size.
        IGraphicsTarget BeginCopiedPartialPage(string pdfImport, int pageImport, SizeF pageSizeInInches, RectangleF partialSourcePageInInches, RectangleF destinationInInches,
                                               bool isTurned = false);

        // Add a page whose only content is an image, from the top left corner of the page. Consecutive pages with the same image
        // share it in the file.
        // imageSize: the size of the image, in pixels.
        // dpi: the resolution of the image, in pixels to an inch.
        // writePixels: writes the pixels to a stream, row by row from the top, each as three bytes: red, green and blue.
        void AddImagePage(SizeF pageSizeInInches, Size imageSize, float dpi, Action<Stream> writePixels);

        // Finish writing to the current page. After calling EndPage, the caller should dispose the IGraphicsTarget returned by BeginPage or BeginCopiedPage.
        void EndPage(IGraphicsTarget graphicsTarget);

        // Whether the document carries the content of the maps that its pages draw as an embedded file, and not only the
        // tables of the palette colors and the symbol definitions drawn. It does unless it is set otherwise before Save.
        bool WriteMapContent { get; set; }

        // Whether the document names the output condition of its colors as its output intent: the offset printing FOGRA51 of
        // CMYK values, or sRGB of RGB values. It does unless it is set otherwise before Save.
        bool HasOutputIntent { get; set; }

        // Save the PDF document to the file specified in CreateDocument.
        void Save();
    }
}
