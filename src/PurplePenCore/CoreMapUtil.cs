using PurplePen.Graphics2D;
using PurplePen.MapModel;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PurplePen
{
    public class CoreMapUtil
    {




        // Create a ToolboxIcon from a bitmap.
        public static ToolboxIcon CreateToolboxIcon(IGraphicsBitmap bm)
        {
            ToolboxIcon icon = new ToolboxIcon();

            for (int x = 0; x < ToolboxIcon.WIDTH; ++x) {
                for (int y = 0; y < ToolboxIcon.HEIGHT; ++y) {
                    Color color = bm.GetPixel(x, y);
                    icon.SetPixel(x, y, color);
                }
            }

            return icon;
        }

        // Given a print area rectangle, find the best default page size that encloses it, using either the default
        // metric or english paper sizes. If the rectangle is empty, return default page.
        public static void GetDefaultPageSize(RectangleF printAreaRectangle, float printScaleRatio, out int pageWidth, out int pageHeight, out int pageMargin, out bool landscape)
        {
            bool metric = Util.IsCurrentCultureMetric();

            if (printAreaRectangle.IsEmpty) {
                PrintingPaperSize paperSize = PrintingStandards.StandardPaperSizes[metric ? PrintingStandards.DefaultMetricPaperSizeindex : PrintingStandards.DefaultEnglishPaperSizeIndex];
                pageWidth = (int) Math.Round(paperSize.SizeInHundreths.Width);
                pageHeight = (int) Math.Round(paperSize.SizeInHundreths.Height);
                pageMargin = 0;
                landscape = false;
            }
            else {
                landscape = printAreaRectangle.Width > printAreaRectangle.Height;
                // Get needed page width and height in 1/100 of inch.
                float printAreaWidth = (landscape ? printAreaRectangle.Height : printAreaRectangle.Width) / printScaleRatio * 100 / 25.4F;
                float printAreaHeight = (landscape ? printAreaRectangle.Width : printAreaRectangle.Height) / printScaleRatio * 100 / 25.4F;

                int firstIndex = metric ? 0 : PrintingStandards.FirstEnglishPaperSizeIndex;
                int endIndex = metric ? PrintingStandards.FirstEnglishPaperSizeIndex : PrintingStandards.StandardPaperSizes.Length;
                int bestIndex = -1;

                // Scan through all paper indexes to find the smallest paper that fits the area.
                // The -1 in the comparisons allows for minor (0.01 inch) rounding errors.
                for (int i = firstIndex; i < endIndex; ++i) {
                    if (PrintingStandards.StandardPaperSizes[i].SizeInHundreths.Width >= printAreaWidth - 1 && PrintingStandards.StandardPaperSizes[i].SizeInHundreths.Height >= printAreaHeight - 1 &&
                                            (bestIndex == -1 || PrintingStandards.StandardPaperSizes[i].SizeInHundreths.Width < PrintingStandards.StandardPaperSizes[bestIndex].SizeInHundreths.Width))
                        bestIndex = i;
                }
                if (bestIndex < 0)
                    bestIndex = metric ? PrintingStandards.DefaultMetricPaperSizeindex : PrintingStandards.DefaultEnglishPaperSizeIndex;

                pageWidth = (int) Math.Round(PrintingStandards.StandardPaperSizes[bestIndex].SizeInHundreths.Width);
                pageHeight = (int) Math.Round(PrintingStandards.StandardPaperSizes[bestIndex].SizeInHundreths.Height);

                // Use the default margin if it can fit, otherwise 0 margin.
                int defaultMargin = metric ? PrintingStandards.DefaultMapMetricMarginInHundreths : PrintingStandards.DefaultMapEnglishMarginInHundreths;
                if (pageWidth - printAreaWidth > defaultMargin * 2 &&
                    pageHeight - printAreaHeight > defaultMargin * 2) {
                    pageMargin = defaultMargin;
                }
                else {
                    pageMargin = 0;
                }
            }
        }

        // Give a map file name, get the default print area.
        public static PrintArea GetDefaultPrintArea(string mapFileName, float printScaleRatio)
        {
            float scale, dpi;
            Size bitmapSize;
            RectangleF mapBounds;
            MapType mapType;
            string errorMessageText;

            // If this failes, mapBounds will be empty rectangle, which is what we want to pass to GetDefaultPageSize;
            ValidateMapFile(mapFileName, out scale, out dpi, out bitmapSize, out mapBounds, out mapType, out int? _, out errorMessageText);

            PrintArea printArea = new PrintArea();
            printArea.autoPrintArea = true;
            printArea.restrictToPageSize = true;
            GetDefaultPageSize(mapBounds, printScaleRatio, out printArea.pageWidth, out printArea.pageHeight, out printArea.pageMargins, out printArea.pageLandscape);
            return printArea;

        }

        // Validate the map file to make sure it is readable. If OK, return true and set the scale.
        // If not OK, return false and set the error message. 
        public static bool ValidateMapFile(string mapFileName, out float scale, out float dpi, out Size bitmapSize, out RectangleF mapBounds, out MapType mapType, out int? lowerPurpleLayer, out string errorMessageText)
        {
            scale = 0; dpi = 0;
            mapType = MapType.None;
            lowerPurpleLayer = null;
            bitmapSize = new Size();
            string fileExtension = Path.GetExtension(mapFileName);

            if (string.Compare(fileExtension, ".pdf", StringComparison.InvariantCultureIgnoreCase) == 0) {
                if (ValidatePdf(mapFileName, out dpi, out bitmapSize, out errorMessageText) != null) {
                    mapType = MapType.PDF;
                    mapBounds = new RectangleF(0, 0, (float)bitmapSize.Width / dpi * 25.4F, (float)bitmapSize.Height / dpi * 25.4F);
                    return true;
                }
                else {
                    mapBounds = new RectangleF();
                    return false;
                }
            }

            Map map = new Map(Services.TextMetricsProvider, Services.FileLoaderProvider.GetFileLoaderForDirectory(Path.GetDirectoryName(mapFileName)), Services.PathGeometry);

            try {
                InputOutput.ReadFile(mapFileName, map);
            }
            catch (Exception e) {
                // Didn't load as an OCAD file. If it has a non-OCD/OpenMapper extension, try loading as an image.
                if ((string.Compare(fileExtension, ".ocd", StringComparison.InvariantCultureIgnoreCase) != 0) &&
                    (string.Compare(fileExtension, ".omap", StringComparison.InvariantCultureIgnoreCase) != 0) &&
                    (string.Compare(fileExtension, ".xmap", StringComparison.InvariantCultureIgnoreCase) != 0)) {
                    try {
                        IGraphicsBitmap bitmap;
                        using (Stream stream = new FileStream(mapFileName, FileMode.Open, FileAccess.Read)) {
                            bitmap = Services.BitmapLoader.ReadBitmapFromStream(stream);
                        }
                        bitmapSize = new Size(bitmap.PixelWidth, bitmap.PixelHeight);
                        dpi = (float)Math.Round(bitmap.HorizontalResolution, 1);  // Round to 1 decimal place, because images don't store DPI exactly, but close to a standard round number, so fix.
                        bitmap.Dispose();
                        mapType = MapType.Bitmap;
                        mapBounds = new RectangleF(0, 0, (float)bitmapSize.Width / dpi * 25.4F, (float)bitmapSize.Height / dpi * 25.4F);
                        errorMessageText = "";
                        return true;
                    }
                    catch {
                        // Wasn't an bitmap file either.
                        errorMessageText = string.Format(MiscText.CannotReadImageFile, mapFileName);
                        mapBounds = new RectangleF();
                        return false;
                    }
                }

                if (string.Compare(fileExtension, ".ocd", StringComparison.InvariantCultureIgnoreCase) == 0) {
                    errorMessageText = string.Format(MiscText.CannotReadMap, e.Message);
                }
                else {
                    errorMessageText = string.Format(MiscText.CannotReadMapOOM, e.Message);
                }

                mapBounds = new RectangleF();
                return false;
            }

            using (map.Read()) {
                scale = map.MapScale;
                mapBounds = map.Bounds;
                lowerPurpleLayer = FindPurple.FindLowerPurpleIfPresent(new List<SymColor>(map.AllColors));
            }

            errorMessageText = "";
            mapType = MapType.OCAD;
            return true;
        }

        public static PdfMapFile ValidatePdf(string pdfFileName, out float dpi, out Size bitmapSize, out string errorMessageText)
        {
            IPdfLoadingStatus loadingStatus = Services.PdfLoadingUI;  

            PdfMapFile mapFile = new PdfMapFile(pdfFileName);

            // Subscribe before starting: the conversion runs on a background thread and may finish
            // before BeginConversion even returns. The event is only raised when a conversion was started.
            mapFile.ConversionCompleted += delegate {
                loadingStatus.LoadingComplete(mapFile.Status == PdfMapFile.ConversionStatus.Success, mapFile.ConversionOutput);
            };

            bool ok = true;
            PdfMapFile.ConversionStatus status = mapFile.BeginConversion();
            if (status == PdfMapFile.ConversionStatus.Working) {
                // Put up a modal dialog until loading is complete.
                ok = loadingStatus.ShowLoadingStatus(pdfFileName);
            }

            status = mapFile.Status;
            if (!ok || status == PdfMapFile.ConversionStatus.Failure) {
                errorMessageText = MiscText.PdfConversionFailed;
                if (!string.IsNullOrWhiteSpace(mapFile.ConversionOutput))
                    errorMessageText += ": " + mapFile.ConversionOutput;
                dpi = 0;
                bitmapSize = default(Size);
                return null;
            }

            // Make sure resulting image file can be read.
            try {
                IGraphicsBitmap bitmap;
                using (Stream stream = new FileStream(mapFile.PngFileName, FileMode.Open, FileAccess.Read)) {
                    bitmap = Services.BitmapLoader.ReadBitmapFromStream(stream);
                }
                dpi = (float)Math.Round(bitmap.HorizontalResolution, 1); // Should be always 600, anyway, round because PNG store resolution inaccurately.
                bitmapSize = new Size(bitmap.PixelWidth, bitmap.PixelHeight);
                bitmap.Dispose();
                errorMessageText = "";
                return mapFile;
            }
            catch {
                // Couldn't read the resulting PNG
                errorMessageText = string.Format(MiscText.PdfResultNotReadable, mapFile.PngFileName);
                dpi = 0;
                bitmapSize = default(Size);
                return null;
            }
        }
    }

    public interface IPdfLoadingStatus
    {
        bool ShowLoadingStatus(string fileName);
        void LoadingComplete(bool success, string errorMessage);
    }


}
