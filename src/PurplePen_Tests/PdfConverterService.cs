using PurplePen.PdfConverter;

namespace PurplePen.Tests
{
    // Converts PDF files into PNG files with the PdfConverter library (PDFium), as the application does.
    class PdfConverterService : IPdfConverter
    {
        // Convert a PDF file into a PNG file at the given resolution.
        //   dpi: resolution of the resulting bitmap, in dots per inch.
        //   sourcePdfFileName: the PDF file to convert.
        //   destinationPngFileName: the PNG file to create; "%d" converts every page.
        public void Convert(float dpi, string sourcePdfFileName, string destinationPngFileName)
        {
            PdfConversion.Convert(dpi, sourcePdfFileName, destinationPngFileName);
        }
    }
}
