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
            new CourseSvg(loadedEvent.Controller.GetEventDB(), loadedEvent.SymbolDB, loadedEvent.Controller, loadedEvent.Controller.MapDisplay, new CourseSvgSettings {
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

        // A PDF and an SVG keep the model-based error diffusion that a presentation gives to each use of the inks and to each process colorant,
        // and that which it gives to the uses of the IOF colors, of which the event tells the purples of the courses.
        [Test]
        public void FilesKeepTheErrorDiffusionOfTheirPresentation()
        {
            DepthReductionMethod diffusion = ModelBasedErrorDiffusion.Instance, screen = ThresholdMethod.AmScreen("Screen", 150, 45, SpotFunction.Euclidean);
            const string nameOfDiffusion = "model-based-error-diffusion", nameOfScreen = "threshold";
            foreach ((string name, XElement document) in ExportDocuments("diffusion-of-uses", new DepthReductionMethods(InkUses.All.ToDictionary(use => use, use => diffusion), Colorant.ProcessColorants.ToDictionary(colorant => colorant, colorant => diffusion)))) {
                (string Color, string Use, string Kind)[] ofUses = ReadMethodsOfUses(document);
                CollectionAssert.AreEquivalent(new[] { "points", "lines", "areas" }, ofUses.Select(method => method.Use).Distinct(), name);
                CollectionAssert.AreEquivalent(new[] { nameOfDiffusion }, ofUses.Select(method => method.Kind).Distinct(), name);
                foreach (XElement map in document.Elements(PdfPageStructure.Npp + "map"))
                    CollectionAssert.AreEquivalent(Colorant.ProcessColorants.Select(colorant => colorant.Name), map.Elements(PdfPageStructure.Npp + "colorant")
                        .Where(colorant => (string)colorant.Element(PdfPageStructure.Npp + "depth-reduction-method")?.Attribute("kind") == nameOfDiffusion).Select(colorant => (string)colorant.Attribute("name")), name);
            }

            DepthReductionMethods ofIofColors = new DepthReductionMethods(InkUses.All.ToDictionary(use => use, use => screen), null,
                IofColor.StandardColors.SelectMany(iofColor => InkUses.All, (iofColor, use) => new IofColorUse(iofColor, use)).ToDictionary(use => use, use => diffusion));
            foreach ((string name, XElement document) in ExportDocuments("diffusion-of-iof-colors", ofIofColors)) {
                ILookup<string, string> kinds = ReadMethodsOfUses(document).ToLookup(method => method.Color, method => method.Kind);
                Assert.IsNotEmpty(kinds["Purple"], name);
                Assert.IsTrue(kinds["Purple"].Concat(kinds["Lower purple"]).All(kind => kind == nameOfDiffusion), name);
                Assert.IsTrue(kinds.SelectMany(kind => kind).Contains(nameOfScreen), name + ": the palette colors that are not identified");
            }
        }

        // The documents of the maps in a PDF and in an SVG of a presentation with depth reduction methods, with the names of the formats.
        // name: a part of the names of the folders of the files.
        private IEnumerable<(string Name, XElement Document)> ExportDocuments(string name, DepthReductionMethods methods)
        {
            MapPresentation presentation = MapPresentation.ScreenedLaserPrinting with { DepthReductionMethods = methods };
            yield return ("PDF", new PdfPageStructure(Export("pdf-" + name, new CoursePdfSettings { Presentation = presentation })).ReadMapDocument().Root);

            new CourseSvg(loadedEvent.Controller.GetEventDB(), loadedEvent.SymbolDB, loadedEvent.Controller, loadedEvent.Controller.MapDisplay, new CourseSvgSettings {
                CourseIds = courseIds, AllCourses = false, ShowProgressDialog = false, FileCreation = CoursePdfSettings.PdfFileCreation.SingleFile, outputDirectory = CreateFolder("svg-" + name), Presentation = presentation,
            }, loadedEvent.Controller.GetCourseAppearance()).CreateSvgs();
            yield return ("SVG", XDocument.Load(Directory.GetFiles(Path.Combine(folder, "svg-" + name)).Single()).Descendants(PdfPageStructure.Npp + "document").Single());
        }

        // The depth reduction methods of the uses of the inks of laser printing in a document of maps: the palette color, the use and the kind.
        private static (string Color, string Use, string Kind)[] ReadMethodsOfUses(XElement document)
        {
            return document.Descendants(PdfPageStructure.Npp + "ink").SelectMany(ink => ink.Elements(PdfPageStructure.Npp + "depth-reduction-method"),
                (ink, method) => ((string)ink.Parent.Attribute("name"), (string)method.Attribute("use"), (string)method.Attribute("kind"))).ToArray();
        }

        [Test]
        public void ExportLeavesTheContentOutWhenTheSettingsSaySo()
        {
            XElement document = new PdfPageStructure(Export("no-content", new CoursePdfSettings { WriteMapContent = false })).ReadMapDocument().Root;
            Assert.IsEmpty(document.Descendants(PdfPageStructure.Npp + "symbol"));
            Assert.IsNotEmpty(document.Descendants(PdfPageStructure.Npp + "symdef"));
        }

        // A file in RGB has the inks of the display, a file in CMYK the CMYK values, and a file in spot colors the colorants of plate
        // printing.
        [TestCase(PresentationMedium.Display, PresentationColorants.Rgb, "/DeviceRGB")]
        [TestCase(PresentationMedium.Paper, PresentationColorants.Rgb, "/DeviceRGB")]
        [TestCase(PresentationMedium.Paper, PresentationColorants.Cmyk, "/DeviceCMYK")]
        [TestCase(PresentationMedium.Paper, PresentationColorants.SpotColors, "/DeviceN /Separation")]
        public void ExportHasTheColorantsOfItsPresentation(PresentationMedium medium, PresentationColorants colorants, string colorSpaces)
        {
            PdfPageStructure exported = new PdfPageStructure(Export(medium + "-" + colorants, new CoursePdfSettings { Presentation = new MapPresentation { Medium = medium, Colorants = colorants } }));
            Assert.AreEqual(colorSpaces, DescribeColorSpaces(exported));
        }

        // The printing of the courses into a PDF file writes the groups that the export writes, with the colorants of plate printing.
        [Test]
        public void PrintingWritesTheGroupsOfTheExport()
        {
            PdfPageStructure exported = new PdfPageStructure(Export("export-plates", new CoursePdfSettings { Presentation = MapPresentation.PlatePrinting }));
            PdfPageStructure printed = new PdfPageStructure(Print("print-plates", cmykMode: true));

            Assert.AreEqual("/DeviceN /Separation", DescribeColorSpaces(printed));
            Assert.AreEqual(DescribeGroups(exported), DescribeGroups(printed));
            Assert.AreEqual(Describe(exported.ReadMapDocument().Root), Describe(printed.ReadMapDocument().Root), "the printing embeds the document, too");
        }

        // The colorants of printing composite in CMYK, so a printing in RGB draws in the palette color order.
        [Test]
        public void PrintingInRgbIsInThePaletteColorOrder()
        {
            Assert.AreEqual("/DeviceRGB", DescribeColorSpaces(new PdfPageStructure(Print("print-rgb", cmykMode: false))));
        }

        // The color spaces of the colors of the groups, each once.
        private static string DescribeColorSpaces(PdfPageStructure structure)
        {
            return string.Join(" ", structure.Pages.SelectMany(groups => groups).Select(FindColorSpace).Distinct().OrderBy(colorSpace => colorSpace, StringComparer.Ordinal));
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
            new CoursePdf(loadedEvent.Controller.GetEventDB(), loadedEvent.SymbolDB, loadedEvent.Controller, loadedEvent.Controller.MapDisplay, settings, loadedEvent.Controller.GetCourseAppearance()).CreatePdfs();
            return Directory.GetFiles(settings.outputDirectory).Single();
        }

        // Print the courses to a PDF file, and return its name.
        // name: the name of the file.
        // cmykMode: whether the colors of the file are CMYK.
        private string Print(string name, bool cmykMode)
        {
            string fileName = Path.Combine(folder, name + ".pdf");
            CoursePrinting printing = new CoursePrinting(loadedEvent.Controller.GetEventDB(), loadedEvent.SymbolDB, loadedEvent.Controller, loadedEvent.Controller.MapDisplay,
                                                         new CoursePrintSettings { CourseIds = courseIds, AllCourses = false }, loadedEvent.Controller.GetCourseAppearance());
            PrintManager printManager = new PrintManager("", new PdfPrintTarget(fileName, cmykMode), printing);
            printManager.SetDefaultPaperSize(new PrintingPaperSizeWithMargins(PrintingStandards.StandardPaperSizes[0], new PrintingMarginSize(0)));
            printManager.DoPrinting();
            return fileName;
        }

        // Create a folder within the folder of the tests, and return its path.
        private string CreateFolder(string name)
        {
            return Directory.CreateDirectory(Path.Combine(folder, name)).FullName;
        }
    }
}
