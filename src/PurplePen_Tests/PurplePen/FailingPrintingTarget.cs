using PurplePen;
using PurplePen.Graphics2D;
using System;

namespace PurplePen_Tests.PurplePen
{
    // A printing target whose printing fails when the pages go to the printer, as it does for a printer that does not exist.
    internal class FailingPrintingTarget : IPrintingTarget
    {
        readonly string message;

        // message: the message of the exception that ends the printing.
        public FailingPrintingTarget(string message)
        {
            this.message = message;
        }

        public void StartPrinting(string documentTitle, int pageCount)
        {
        }

        public float GetPrinterDpi()
        {
            return 600F;
        }

        public void PrintPage(int pageNumber, PrintingPaperSize paperSize, Action<IGraphicsTarget> drawPage)
        {
        }

        public void EndPrinting()
        {
            throw new InvalidOperationException(message);
        }
    }
}
