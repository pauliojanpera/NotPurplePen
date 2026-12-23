using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using Map_Svg.Tests;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using PdfSharp.Pdf;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;

namespace Map_PDF.Tests
{
    // The PDF files of courses, of the PDF export and of the printing to PDF: their pages draw the map and the courses by the PDF
    // encoding in the rendering mode and with the coloring technique that the caller gives, and the files embed the document of
    // the maps that the SVG export writes.
    [TestFixture]
    public class CoursePdfTests
    {
        private static readonly Id<Course>[] courseIds = { new Id<Course>(2), new Id<Course>(3) };

        private string folder;
        private CourseExport.LoadedEvent loadedEvent;

        [OneTimeSetUp]
        public async Task LoadEvent()
        {
            folder = Directory.CreateTempSubdirectory("npp-course-pdf-").FullName;
            CourseExport.RegisterServices(services => services.AddSingleton<IPdfWriter, PdfWriter>());
            loadedEvent = await CourseExport.LoadAsync("courseprinting/Lord Hill Feb 2024 - Final.ppen", MapType.OCAD, true);
        }

        [OneTimeTearDown]
        public void DeleteFolder()
        {
            Directory.Delete(folder, true);
        }

        [Test]
        public void ExportEmbedsTheDocumentOfTheSvgExport()
        {
            string svgFile = Path.Combine(folder, "courses.svg");
            new CourseSvg(loadedEvent.Controller.GetEventDB(), loadedEvent.SymbolDB, loadedEvent.Controller, CloneMapDisplay(), new CourseSvgSettings {
                CourseIds = courseIds, AllCourses = false, ShowProgressDialog = false, FileCreation = CoursePdfSettings.PdfFileCreation.SingleFile, outputDirectory = CreateFolder("svg"),
            }, loadedEvent.Controller.GetCourseAppearance()).CreateSvgs();
            XElement documentOfSvg = XDocument.Load(Directory.GetFiles(Path.Combine(folder, "svg")).Single()).Descendants(PdfPageStructure.Npp + "document").Single();
            documentOfSvg.Descendants().Attributes("views").Remove();

            PdfPageStructure structure = new PdfPageStructure(Export("pdf", new CoursePdfSettings()));
            XElement document = structure.ReadMapDocument().Root;
            Assert.AreEqual(Describe(documentOfSvg), Describe(document));
            Assert.AreEqual(3, document.Elements().Count(), "the background map and the two courses");
            Assert.IsNotNull(document.Elements().First().Element(PdfPageStructure.Npp + "georeference"));
            Assert.AreEqual(2, document.Descendants(PdfPageStructure.Npp + "course").Count());
            Assert.IsNotEmpty(document.Descendants(PdfPageStructure.Npp + "object"));

            Assert.Greater(PdfEncodingTests.CheckReferences(structure, structure.ReadMapDocument()), 1000);
            CollectionAssert.AreEqual(new[] { "1 2", "1 3" }, structure.Pages.Select(page => string.Join(" ", page.Select(group => group.References['m']).Distinct())), "the maps of each page");
        }

        [Test]
        public void ExportLeavesTheContentOutWhenTheSettingsSaySo()
        {
            XElement document = new PdfPageStructure(Export("no-content", new CoursePdfSettings { WriteMapContent = false })).ReadMapDocument().Root;
            Assert.IsEmpty(document.Descendants(PdfPageStructure.Npp + "symbol"));
            Assert.IsNotEmpty(document.Descendants(PdfPageStructure.Npp + "symdef"));
        }

        // The export of a dialog, whose settings give no rendering mode, draws in the palette color order.
        [TestCase(ColorModel.CMYK, "/DeviceCMYK")]
        [TestCase(ColorModel.RGB, "/DeviceRGB")]
        public void ExportIsInThePaletteColorOrderByDefault(ColorModel colorModel, string colorSpace)
        {
            foreach (PaintedGroup group in new PdfPageStructure(Export("default-" + colorModel, new CoursePdfSettings { ColorModel = colorModel })).Pages.SelectMany(groups => groups))
                Assert.AreEqual(colorSpace, FindColorSpace(group));
        }

        [TestCase(RenderingMode.PaletteColorOrder, ColoringTechnique.LaserPrinting, "/DeviceCMYK")]
        [TestCase(RenderingMode.Colorants, ColoringTechnique.PlatePrinting, "/DeviceN /Separation")]
        [TestCase(RenderingMode.Colorants, ColoringTechnique.LaserPrinting, "/DeviceN")]
        public void ExportAndPrintingDrawInTheRenderingModeOfTheCaller(RenderingMode renderingMode, ColoringTechnique coloringTechnique, string colorSpaces)
        {
            string name = renderingMode + "-" + coloringTechnique;
            PdfPageStructure exported = new PdfPageStructure(Export("export-" + name, new CoursePdfSettings { RenderingMode = renderingMode, ColoringTechnique = coloringTechnique }));
            PdfPageStructure printed = new PdfPageStructure(Print("print-" + name, renderingMode, coloringTechnique));

            foreach (PdfPageStructure structure in new[] { exported, printed })
                Assert.AreEqual(colorSpaces, string.Join(" ", structure.Pages.SelectMany(groups => groups).Select(FindColorSpace).Distinct().OrderBy(colorSpace => colorSpace, StringComparer.Ordinal)));
            Assert.AreEqual(DescribeGroups(exported), DescribeGroups(printed));
            Assert.AreEqual(Describe(exported.ReadMapDocument().Root), Describe(printed.ReadMapDocument().Root), "the printing embeds the document, too");
        }

        // The colorants of printing composite in CMYK, so a printing in RGB draws in the palette color order.
        [Test]
        public void PrintingInRgbIsInThePaletteColorOrder()
        {
            string fileName = Print("print-rgb", RenderingMode.Colorants, ColoringTechnique.PlatePrinting, cmykMode: false);
            foreach (PaintedGroup group in new PdfPageStructure(fileName).Pages.SelectMany(groups => groups))
                Assert.AreEqual("/DeviceRGB", FindColorSpace(group));
        }

        // The color space of the color of a group.
        private static string FindColorSpace(PaintedGroup group)
        {
            (string name, string[] operands) = group.Operators.First(pdfOperator => pdfOperator.Name == "k" || pdfOperator.Name == "rg" || pdfOperator.Name == "cs");
            if (name != "cs")
                return (name == "k") ? "/DeviceCMYK" : "/DeviceRGB";
            return ((PdfArray)PdfPageStructure.FindResource(group.Form.Elements.GetDictionary("/Resources"), "/ColorSpace", operands[0])).Elements.GetName(0);
        }

        // The groups of the pages, each with its blend mode, its opacity and its references, on a line of its own.
        private static string DescribeGroups(PdfPageStructure structure)
        {
            return string.Join("\n", structure.Pages.SelectMany((groups, page) => groups.Select(group => page + ": " + group + ", map " + group.References['m'] + ", color " + group.References['c'])));
        }

        // An element with its descendants, each on a line of its own, so that a difference shows its place.
        private static string Describe(XElement element)
        {
            return string.Join("\n", element.DescendantsAndSelf().Select(descendant => descendant.Name.LocalName + " " + string.Join(" ", descendant.Attributes().Where(attribute => !attribute.IsNamespaceDeclaration)) +
                                                                                       string.Concat(descendant.Nodes().OfType<XText>().Select(text => text.Value.Trim()))));
        }

        // Export the courses into one file, and return its name.
        // name: the name of the folder of the file.
        // settings: the settings whose defaults the test changes.
        private string Export(string name, CoursePdfSettings settings)
        {
            settings.CourseIds = courseIds;
            settings.AllCourses = false;
            settings.ShowProgressDialog = false;
            settings.FileCreation = CoursePdfSettings.PdfFileCreation.SingleFile;
            settings.outputDirectory = CreateFolder(name);
            new CoursePdf(loadedEvent.Controller.GetEventDB(), loadedEvent.SymbolDB, loadedEvent.Controller, CloneMapDisplay(), settings, loadedEvent.Controller.GetCourseAppearance()).CreatePdfs();
            return Directory.GetFiles(settings.outputDirectory).Single();
        }

        // Print the courses to a PDF file, and return its name.
        // name: the name of the file.
        // renderingMode: the rendering mode of the map display that the printing gets.
        // coloringTechnique: its coloring technique.
        // cmykMode: whether the colors of the file are CMYK.
        private string Print(string name, RenderingMode renderingMode, ColoringTechnique coloringTechnique, bool cmykMode = true)
        {
            string fileName = Path.Combine(folder, name + ".pdf");
            MapDisplay mapDisplay = CloneMapDisplay();
            mapDisplay.RenderingMode = renderingMode;
            mapDisplay.ColoringTechnique = coloringTechnique;
            CoursePrinting printing = new CoursePrinting(loadedEvent.Controller.GetEventDB(), loadedEvent.SymbolDB, loadedEvent.Controller, mapDisplay,
                                                         new CoursePrintSettings { CourseIds = courseIds, AllCourses = false }, loadedEvent.Controller.GetCourseAppearance());
            PrintManager printManager = new PrintManager("", new PdfPrintTarget(fileName, cmykMode), printing);
            printManager.SetDefaultPaperSize(new PrintingPaperSizeWithMargins(PrintingStandards.StandardPaperSizes[0], new PrintingMarginSize(0)));
            printManager.DoPrinting();
            return fileName;
        }

        // The map display of the event, for an export or a printing.
        private MapDisplay CloneMapDisplay()
        {
            return loadedEvent.Controller.MapDisplay.CloneToFullIntensity();
        }

        // Create a folder within the folder of the tests, and return its path.
        private string CreateFolder(string name)
        {
            return Directory.CreateDirectory(Path.Combine(folder, name)).FullName;
        }
    }
}
