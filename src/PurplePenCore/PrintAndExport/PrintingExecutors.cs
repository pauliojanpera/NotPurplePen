using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace PurplePen
{
    using PurplePen.Graphics2D;

    // Prints the pages of an IPrintable on the printer of the operating system, or writes them into one PDF file.
    internal abstract class PagePrintingExecutor<TSettings> : RequestExecutor<TSettings>
    {
        protected PagePrintingExecutor(RequestContext context) : base(context)
        {
        }

        // The pages of the content.
        protected abstract IPrintable CreatePrintable();

        // The paper and the margins of the pages that have none of their own.
        protected abstract PrintingPaperSizeWithMargins Paper { get; }

        // The printer gets the colors of the paper, and a PDF file has those of a display.
        protected override IColorConverter ColorConverter {
            get { return IsDirect ? PaperColorConverter.Instance : DisplayColorConverter.Instance; }
        }

        private string DocumentTitle {
            get { return QueryEvent.GetEventTitle(EventDB, " "); }
        }

        // Do the pages go to the printer directly?
        private bool IsDirect {
            get { return Route.Connection == DeviceConnection.Direct; }
        }

        public override List<string> FindFiles()
        {
            return IsDirect ? base.FindFiles() : new List<string> { FilePath(".pdf") };
        }

        // The pages as recordings. The resolution of a PDF stands for that of a printer too.
        public override RequestPreview CreatePreview()
        {
            RecordingPrintTarget recording = new RecordingPrintTarget(PdfPrintTarget.PdfDpi);
            try {
                Print(recording);
                return new RequestPreview(recording.Pages, ColorConverter, recording);
            }
            catch {
                recording.Dispose();
                throw;
            }
        }

        public override Task RunAsync()
        {
            return IsDirect ? PrintOnSystemPrinterAsync() : base.RunAsync();
        }

        protected override void WriteFiles()
        {
            Print(new PdfPrintTarget(FilePath(".pdf"), cmykMode: false));
        }

        // Print the rasters of the pages on the printer of the operating system. A printing that takes a PDF gets them in one, from
        // a temporary folder of its own, so that the file can have the title of the document, which may be the name of the print job.
        // The title keeps each character that this operating system allows in the name of a file.
        private async Task PrintOnSystemPrinterAsync()
        {
            if (!DocumentPrinting.PrintUsingPdf) {
                Print(DocumentPrinting.GetPrintingTarget(ColorConverter));
                return;
            }

            string folder = Path.Combine(Path.GetTempPath(), "NotPurplePen-" + Guid.NewGuid().ToString("N"));
            try {
                Directory.CreateDirectory(folder);
                string title = string.Join('_', DocumentTitle.Split(Path.GetInvalidFileNameChars())).Trim();
                string pdfFile = Path.Combine(folder, ((title.Length > 0) ? title : Path.GetFileNameWithoutExtension(Controller.FileName)) + ".pdf");
                WriteRasters(pdfFile);
                await DocumentPrinting.PrintPdfAsync(pdfFile);
            }
            finally {
                try {
                    Directory.Delete(folder, true);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) {
                    // The operating system empties its temporary folder.
                }
            }
        }

        // Write the rasters of the pages into a PDF file. When the request shows its progress, the user can cancel it.
        // pdfFile: the file.
        private void WriteRasters(string pdfFile)
        {
            RasterPdfPrintTarget printingTarget = new RasterPdfPrintTarget(pdfFile, ColorConverter);
            if (!Request.ShowsProgress) {
                Print(printingTarget);
                return;
            }

            printingTarget.PageStarting += (pageNumber, pageCount) => {
                if (Controller.UpdateProgressDialog(string.Format(MiscText.PrintingPage, pageNumber, pageCount), (double)(pageNumber - 1) / pageCount))
                    throw new Exception(MiscText.CancelledByUser);
            };
            Controller.ShowProgressDialog(true);
            try {
                Print(printingTarget);
            }
            finally {
                Controller.EndProgressDialog();
            }
        }

        private void Print(IPrintingTarget printingTarget)
        {
            PrintManager printManager = new PrintManager(DocumentTitle, printingTarget, CreatePrintable());
            printManager.SetDefaultPaperSize(Paper);
            printManager.DoPrinting();
        }
    }

    // Prints the courses.
    internal sealed class CoursePrintingExecutor : PagePrintingExecutor<CoursePrintSettings>
    {
        public CoursePrintingExecutor(RequestContext context) : base(context)
        {
        }

        // The colors of the presentation.
        protected override IColorConverter ColorConverter {
            get { return new PresentationDrawing(Presentation, DrawingTarget.PrinterRaster).ColorConverter; }
        }

        // The print area of each course has its paper and its margins.
        protected override PrintingPaperSizeWithMargins Paper {
            get {
                return new PrintingPaperSizeWithMargins(PrintingStandards.StandardPaperSizes[PrintingStandards.DefaultEnglishPaperSizeIndex], new PrintingMarginSize(0));
            }
        }

        protected override CoursePrintSettings CreateClassSettings()
        {
            return new CoursePrintSettings {
                CourseIds = Courses.CourseIds,
                AllCourses = Courses.IsAllCourses,
                VariationChoicesPerCourse = Courses.VariationChoicesPerCourse,
                Presentation = Presentation,
                PageChoices = PageChoices,
                Count = Settings.Copies.Value,
                PauseAfterCourseOrPart = Settings.PauseAfterCourse.Value,
            };
        }

        public override IEnumerable<PrintAndExportFinding> Check()
        {
            return CheckCroppedPrintAreas();
        }

        protected override IPrintable CreatePrintable()
        {
            return new CoursePrinting(EventDB, SymbolDB, Controller, Controller.MapDisplay, CreateClassSettings(), CourseAppearance);
        }

        // The preview shows one copy.
        public override RequestPreview CreatePreview()
        {
            return CreatePreviewOfPaper(DrawingTarget.PrinterRaster);
        }
    }

    // Prints the control descriptions, or writes them into a PDF file.
    internal sealed class DescriptionPrintingExecutor : PagePrintingExecutor<DescriptionPrintSettings>
    {
        public DescriptionPrintingExecutor(RequestContext context) : base(context)
        {
        }

        protected override PrintingPaperSizeWithMargins Paper {
            get { return Settings.Paper; }
        }

        protected override DescriptionPrintSettings CreateClassSettings()
        {
            return new DescriptionPrintSettings {
                CourseIds = Courses.CourseIds,
                AllCourses = Courses.IsAllCourses,
                VariationChoicesPerCourse = Courses.VariationChoicesPerCourse,
                CountKind = ContentSettings.DescriptionLayout,
                Count = ContentSettings.DescriptionCount,
                BoxSize = ContentSettings.DescriptionLineSize,
                UseCourseDefault = ContentSettings.DescriptionKind == null,
                DescKind = ContentSettings.DescriptionKind ?? DescriptionKind.Symbols,
            };
        }

        protected override IPrintable CreatePrintable()
        {
            return new DescriptionPrinting(EventDB, SymbolDB, CreateClassSettings());
        }
    }

    // Prints the punch cards, or writes them into a PDF file.
    internal sealed class PunchCardPrintingExecutor : PagePrintingExecutor<CorePunchPrintSettings>
    {
        public PunchCardPrintingExecutor(RequestContext context) : base(context)
        {
        }

        protected override PrintingPaperSizeWithMargins Paper {
            get { return Settings.Paper; }
        }

        protected override CorePunchPrintSettings CreateClassSettings()
        {
            return new CorePunchPrintSettings {
                CourseIds = Courses.CourseIds,
                AllCourses = Courses.IsAllCourses,
                VariationChoicesPerCourse = Courses.VariationChoicesPerCourse,
                Count = ContentSettings.PunchCardCopies,
                BoxSize = ContentSettings.PunchBoxSize,
            };
        }

        protected override IPrintable CreatePrintable()
        {
            return new PunchPrinting(EventDB, CreateClassSettings());
        }
    }
}
