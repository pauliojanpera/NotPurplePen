// MapColorIdentificationTests.cs
//
// Tests of the identification of the map colors: the suggestions from the symbols and the names of an OCAD map and of a Mapper
// map, the answers in the event, in its course file and in the undo, the memory that gives them to other events, and the IOF
// inks in the content of the maps in an SVG.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;
using NUnit.Framework;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using SkiaSharp;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Identifies the palette colors of the maps of an open event. Its map is an OCAD map with the symbols of ISSOM 2007, until a
    /// test changes it.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class MapColorIdentificationTests
    {
        private static readonly string mapperMap = Path.Combine("TestFiles", "findpurple", "issprom_blank.omap");       // ISSprOM 2019-2.

        private OpenEvent openEvent = null!;

        [SetUp]
        public async Task OpenTheEvent()
        {
            openEvent = await OpenEvent.OpenAsync();
        }

        [TearDown]
        public void CloseTheEvent()
        {
            openEvent.Dispose();
        }

        private Controller Controller => openEvent.Controller;

        // ===== The suggestions =====

        /// <summary>
        /// A palette color gets its suggestion from most of the symbols that it draws, whatever it draws in them. The name decides
        /// between the colors that the symbols give equally, and gives the suggestion when the symbols give none.
        /// </summary>
        /// <param name="isMapper">Whether the map is the Mapper map.</param>
        /// <param name="ocadId">The OCAD id of the palette color.</param>
        /// <param name="name">Its name.</param>
        /// <param name="iofColor">The name of the suggested IOF color, or null.</param>
        /// <param name="source">What the suggestion comes from.</param>
        [TestCase(false, 4, "Brown", "Brown 100%", MapColorSuggestionSource.Symbols)]
        [TestCase(false, 24, "Blue (areas)", "Blue 100%", MapColorSuggestionSource.Symbols, Description = "lines, points and areas")]
        [TestCase(false, 22, "Grey (bare rock)", "Grey 100%", MapColorSuggestionSource.Symbols, Description = "212 is black 20 % or grey")]
        [TestCase(false, 16, "Black 20% (bare rock)", "Black 20%", MapColorSuggestionSource.Symbols, Description = "212 is black 20 % or grey")]
        [TestCase(false, 18, "Green 100%/Black 50%", "Dark green", MapColorSuggestionSource.Symbols)]
        [TestCase(false, 28, "Covering white", "White", MapColorSuggestionSource.Name)]
        [TestCase(false, 3, "Red", null, null)]
        [TestCase(true, 3, "Green 100%", "Green 100%", MapColorSuggestionSource.Symbols)]
        [TestCase(true, 16, "Blue 100% for area features", "Blue 100%", MapColorSuggestionSource.Symbols, Description = "lines and areas")]
        [TestCase(true, 14, "Lower brown 30%", "Brown 30%", MapColorSuggestionSource.Symbols, Description = "501 is brown 30 % or brown 50 %")]
        [TestCase(true, 4, "White for railway", "White", MapColorSuggestionSource.Name)]
        [TestCase(true, 23, "Black 30% for bare rock", "Black 30%", MapColorSuggestionSource.Name)]
        [TestCase(true, 19, "OpenOrienteering Blue", null, null)]
        public void SuggestionComesFromTheSymbolsAndThenFromTheName(bool isMapper, short ocadId, string name, string? iofColor, MapColorSuggestionSource? source)
        {
            if (isMapper)
                Controller.ChangeMapFile(MapType.OCAD, Path.Combine(OpenEvent.FindSources(), mapperMap), 4000, 0);

            MapColorToIdentify color = Find(new PaletteColorKey(name, ocadId));
            Assert.That(color.Suggestion?.Answer.IofColor?.Name, Is.EqualTo(iofColor));
            Assert.That(color.Suggestion?.Source, Is.EqualTo(source));
        }

        /// <summary>The rows are the palette colors that the symbols use, from top to bottom, with the numbers of the symbols.</summary>
        [Test]
        public void PaletteColorsThatNoSymbolUsesAreLeftOut()
        {
            IReadOnlyList<MapColorToIdentify> colors = Controller.GetMapColorsToIdentify();
            List<SymColor> palette = Controller.MapDisplay.GetMapColors();
            Assert.That(palette, Has.Count.EqualTo(111));
            Assert.That(colors, Has.Count.EqualTo(35));
            Assert.That(colors.Select(color => color.Key), Is.EqualTo(palette.AsEnumerable().Reverse().Select(PaletteColorKey.Of).Where(key => colors.Any(color => color.Key.Equals(key)))));
            Assert.That(Find(new PaletteColorKey("Purple (control circles)", 17)).SymbolNumbers, Is.EqualTo(new[] { "701", "702", "703", "704", "706" }));
            Assert.That(Find(new PaletteColorKey("Black 20% (canopies, not bare r", 1)).SymbolNumbers, Is.EqualTo(new[] { "526.2", "526.6" }));
        }

        // Finds a palette color of the maps of the event.
        private MapColorToIdentify Find(PaletteColorKey key)
        {
            return Controller.GetMapColorsToIdentify().Single(color => color.Key.Equals(key));
        }

        // ===== The answers in the event =====

        private static readonly PaletteColorKey brown = new PaletteColorKey("Brown", 4), white = new PaletteColorKey("Covering white", 28), red = new PaletteColorKey("Red", 3),
            olive = new PaletteColorKey("Yellow 100%,/Green 50% (527.1)", 12), other = new PaletteColorKey("Of another map", 7);

        private static readonly MapColorIdentification answers = new MapColorIdentification(new Dictionary<PaletteColorKey, MapColorAnswer> {
            { brown, new MapColorAnswer(IofColor.FromName("Brown 100%")) }, { white, new MapColorAnswer(IofColor.White) }, { red, MapColorAnswer.OwnColor },
            { olive, new MapColorAnswer(new IofColor(new[] { new IofColorPart(Colorant.IofYellow, 50), new IofColorPart(Colorant.IofGreen, 20) })) },
        });

        /// <summary>The answers go into the course file and back, and OK is one change, which one undo takes back.</summary>
        [Test]
        public void AnswersAreInTheCourseFileAndAreOneChange()
        {
            Controller.SetMapColorIdentification(answers);
            Assert.That(Controller.GetUndoStatus().UndoName, Is.EqualTo("Identify Map Colors"));
            Assert.That(Controller.Save(), Is.True);

            string path = Path.Combine(openEvent.Folder, "GRC.ppen");
            XElement element = XElement.Load(path).Descendants("map-color-identification").Single();
            Assert.That(element.Elements("color").Select(color => $"{color.Attribute("ocad-id")!.Value} {color.Attribute("name")!.Value}: "
                    + string.Join(" + ", color.Elements().Select(answer => answer.Name + string.Concat(answer.Elements("base-color").Select(part => $" {part.Attribute("name")!.Value} {part.Attribute("percentage")!.Value}"))))),
                Is.EqualTo(new[] { "4 Brown: iof-color Brown 100", "28 Covering white: iof-color", "3 Red: own-color", "12 Yellow 100%,/Green 50% (527.1): iof-color Yellow 50 Green 20" }));
            Assert.That(ReadIdentification(path), Is.EqualTo(answers));

            Controller.Undo();
            Assert.That(Controller.GetMapColorIdentification().IsEmpty, Is.True);
            Assert.That(Controller.GetUndoStatus().CanUndo, Is.False);
            Controller.Redo();
            Assert.That(Controller.GetMapColorIdentification(), Is.EqualTo(answers));

            Controller.SetMapColorIdentification(MapColorIdentification.None);
            Assert.That(Controller.Save(), Is.True);
            Assert.That(XElement.Load(path).Descendants("map-color-identification"), Is.Empty);
        }

        /// <summary>A course file whose IOF color is not made of base colors and percentages does not open.</summary>
        [TestCase("<base-color name=\"Pink\" percentage=\"50\"/>")]
        [TestCase("<base-color name=\"Brown\" percentage=\"0\"/>")]
        [TestCase("<base-color name=\"Brown\" percentage=\"50\"/><base-color name=\"Brown\" percentage=\"30\"/>")]
        public void BadIofColorIsAnErrorOfTheCourseFile(string baseColors)
        {
            string path = Path.Combine(openEvent.Folder, "bad.ppen");
            Controller.SetMapColorIdentification(answers);
            Assert.That(Controller.SaveAs(path), Is.True);
            XElement file = XElement.Load(path);
            file.Descendants("iof-color").First().ReplaceNodes(XElement.Parse("<parts>" + baseColors + "</parts>").Elements());
            file.Save(path);

            Assert.That(() => ReadIdentification(path), Throws.InstanceOf<XmlFileFormatException>());
        }

        // Reads the identification of a course file.
        private static MapColorIdentification ReadIdentification(string path)
        {
            EventDB eventDB = new EventDB(new UndoMgr(5));
            eventDB.Load(path);
            return eventDB.GetEvent().mapColorIdentification;
        }

        // ===== The memory =====

        /// <summary>
        /// Another event with the same palette gets the answers confirmed as it opens. They are no change to undo, the event does
        /// not ask to be saved, and its next save writes them. The answers of the event itself stay.
        /// </summary>
        [Test]
        public async Task AnotherEventGetsTheAnswersOfTheSamePalette()
        {
            string path = Path.Combine(openEvent.Folder, "another.ppen");
            MapColorIdentification own = new MapColorIdentification(new Dictionary<PaletteColorKey, MapColorAnswer> { { brown, MapColorAnswer.OwnColor }, { other, new MapColorAnswer(IofColor.Black) } });
            ChangeEventOnly(own);
            Assert.That(Controller.SaveAs(path), Is.True);
            Controller.SetMapColorIdentification(answers);

            Assert.That(await Controller.LoadNewFile(path), Is.True);
            MapColorIdentification expected = new MapColorIdentification(own.Answers.Concat(answers.Answers.Where(answer => !answer.Key.Equals(brown))));
            Assert.That(Controller.GetMapColorIdentification(), Is.EqualTo(expected));
            Assert.That(Controller.IsDirty, Is.False);
            Assert.That(Controller.GetUndoStatus().CanUndo, Is.False);

            Assert.That(ReadIdentification(path), Is.EqualTo(own));
            Assert.That(Controller.Save(), Is.True);
            Assert.That(ReadIdentification(path), Is.EqualTo(expected));
        }

        /// <summary>A change of the map file gives the event the answers of the new palette, and its undo takes them back.</summary>
        [Test]
        public void ChangeOfTheMapFileGetsTheAnswersOfThePalette()
        {
            PaletteColorKey green = new PaletteColorKey("Green 100%", 3);
            string path = Path.Combine(OpenEvent.FindSources(), mapperMap);
            Controller.ChangeMapFile(MapType.OCAD, path, 4000, 0);
            Controller.SetMapColorIdentification(new MapColorIdentification(new Dictionary<PaletteColorKey, MapColorAnswer> { { green, new MapColorAnswer(IofColor.FromName("Green 100%")) } }));
            Controller.Undo();
            while (Controller.GetUndoStatus().CanUndo)
                Controller.Undo();
            Assert.That(Path.GetFileName(Controller.MapDisplay.FileName), Is.EqualTo("GRC-Jan2017.ocd"));
            Assert.That(Controller.GetMapColorIdentification().IsEmpty, Is.True);

            Controller.ChangeMapFile(MapType.OCAD, path, 4000, 0);
            Assert.That(Controller.GetMapColorIdentification().GetAnswer(green)?.IofColor, Is.EqualTo(IofColor.FromName("Green 100%")));
            while (Controller.GetUndoStatus().CanUndo)
                Controller.Undo();
            Assert.That(Controller.GetMapColorIdentification().IsEmpty, Is.True);
        }

        /// <summary>
        /// When a name, an OCAD id or a color value of the palette is another, the answers are suggestions: that of the palette
        /// color with the same name and OCAD id comes before the symbols and the name. The OCAD id of a Mapper color is its place in
        /// the palette, and only a Mapper map gives an RGB value.
        /// </summary>
        /// <param name="change">What is another in the palette.</param>
        /// <param name="kind">The format of the maps.</param>
        [TestCase("name", MapFileFormatKind.OCAD)]
        [TestCase("OCAD id", MapFileFormatKind.OCAD)]
        [TestCase("CMYK value", MapFileFormatKind.OCAD)]
        [TestCase("nothing", MapFileFormatKind.OCAD)]
        [TestCase("name", MapFileFormatKind.OpenMapper)]
        [TestCase("RGB value", MapFileFormatKind.OpenMapper)]
        [TestCase("nothing", MapFileFormatKind.OpenMapper)]
        public void AnswersAreSuggestionsForAnotherPalette(string change, MapFileFormatKind kind)
        {
            PaletteColorKey line = new PaletteColorKey("Line", 0);
            MapColorAnswer orange = new MapColorAnswer(IofColor.FromName("Orange 100%"));
            Controller.ChangeMapFile(MapType.OCAD, WriteMap("first", kind, new SymColor("Water", 1, 1, 0, 0, 0, false)), Controller.MapScale, 0);
            Assert.That(Find(line).Suggestion.Answer.IofColor, Is.EqualTo(IofColor.FromName("Brown 100%")), "from the symbol 101");
            Controller.SetMapColorIdentification(new MapColorIdentification(new Dictionary<PaletteColorKey, MapColorAnswer> { { line, orange } }));
            ChangeEventOnly(MapColorIdentification.None);

            SymColor water = new SymColor((change == "name") ? "Sea" : "Water", (short)((change == "OCAD id") ? 3 : 1), 1, (change == "CMYK value") ? 0.1F : 0, 0, 0, false);
            if (change == "RGB value")
                water.SetInk(Ink.FromRgb("Water", 0, 0.5F, 1));
            Controller.ChangeMapFile(MapType.OCAD, WriteMap("second", kind, water), Controller.MapScale, 0);

            Assert.That(Controller.GetMapColorIdentification().GetAnswer(line), Is.EqualTo((change == "nothing") ? orange : null));
            Assert.That(Find(line).Suggestion.Answer, Is.EqualTo(orange));
            Assert.That(Find(line).Suggestion.Source, Is.EqualTo(MapColorSuggestionSource.Memory));
        }

        /// <summary>A memory that is no memory is empty, and the next answers replace it.</summary>
        [TestCase("no JSON")]
        [TestCase("null")]
        [TestCase("[null]")]
        [TestCase("[{\"colors\":[null]}]")]
        [TestCase("[{\"colors\":[{\"name\":\"Brown\",\"ocadId\":4,\"colorValue\":\"\",\"iofColor\":\"Pink 100%\"}]}]")]
        public void BadMemoryIsEmpty(string text)
        {
            File.WriteAllText(Path.Combine(openEvent.Folder, "MapColorIdentifications.json"), text);
            Assert.That(MapColorMemory.Read().FindAnswer(brown), Is.Null);

            Controller.SetMapColorIdentification(answers);
            Assert.That(MapColorMemory.Read().FindAnswer(brown), Is.EqualTo(answers.GetAnswer(brown)));
            Assert.That(MapColorMemory.Read().FindAnswer(red), Is.EqualTo(MapColorAnswer.OwnColor));
        }

        // ===== The drawing and the content of the maps =====

        /// <summary>
        /// The answers change nothing in what the view and the exports draw. Only the content of the maps in an SVG has the IOF inks:
        /// those of the palette colors of the background map and of its template that the user has identified, and those of the
        /// program's own colors, which nobody asks.
        /// </summary>
        [Test]
        public async Task AnswersChangeOnlyTheContentOfTheMaps()
        {
            openEvent.PdfWriter = new PdfWriter();
            string template = WriteMap("template", MapFileFormatKind.OCAD, new SymColor("Shallow water", 5, 0.5F, 0, 0, 0, false));
            Controller.ChangeMapFile(MapType.OCAD, WriteMap("map", MapFileFormatKind.OCAD, new SymColor("Water", 1, 1, 0, 0, 0, false), template), Controller.MapScale, 0);
            Assert.That(Controller.GetMapColorsToIdentify().Select(color => color.Key.Name), Is.EqualTo(new[] { "Line", "Water", "Shallow water" }));

            SKColor[] view = DrawView();
            byte[] image = File.ReadAllBytes(await ExportAsync("image-file")), tiff = File.ReadAllBytes(await ExportAsync("separated-tiff-file"));
            string pdf = ReadPdfContent(await ExportAsync("pdf-file")), svg = File.ReadAllText(await ExportAsync("svg-file"));
            string[] ownColors = { "Black: Black 1", "Lower purple: Purple 1", "Purple: Purple 1", "White: " + string.Join(" + ", Colorant.IofBaseColors.Select(baseColor => baseColor.Name + " 0")) };
            Assert.That(ReadIofInks(svg), Is.EquivalentTo(ownColors));

            Controller.SetMapColorIdentification(new MapColorIdentification(new Dictionary<PaletteColorKey, MapColorAnswer> {
                { new PaletteColorKey("Line", 0), MapColorAnswer.OwnColor }, { new PaletteColorKey("Water", 1), new MapColorAnswer(IofColor.FromName("Blue 100%")) },
                { new PaletteColorKey("Shallow water", 5), new MapColorAnswer(IofColor.FromName("Yellow 50% + Blue 30%")) },
            }));
            Assert.That(DrawView(), Is.EqualTo(view));
            Assert.That(File.ReadAllBytes(await ExportAsync("image-file")), Is.EqualTo(image));
            Assert.That(File.ReadAllBytes(await ExportAsync("separated-tiff-file")), Is.EqualTo(tiff));
            Assert.That(ReadPdfContent(await ExportAsync("pdf-file")), Is.EqualTo(pdf));
            string identified = File.ReadAllText(await ExportAsync("svg-file"));
            Assert.That(RemoveMetadata(identified), Is.EqualTo(RemoveMetadata(svg)));
            Assert.That(ReadIofInks(identified), Is.EquivalentTo(ownColors.Concat(new[] { "Water: Blue 1", "Shallow water: Yellow 0.5 + Blue 0.3" })));
        }

        // Draws the view around the start of the course.
        private SKColor[] DrawView()
        {
            RectangleF area = new RectangleF(-50, -50, 100, 100);
            using SKBitmap bitmap = new SKBitmap(200, 200);
            using SKCanvas canvas = new SKCanvas(bitmap);
            canvas.Clear(SKColors.White);
            canvas.Scale(bitmap.Width / area.Width, bitmap.Height / area.Height);
            canvas.Translate(-area.Left, -area.Top);
            using Skia_GraphicsTarget target = new Skia_GraphicsTarget(canvas, ownCanvas: false, SwopColorConverter.Instance);
            Controller.MapDisplay.Draw(target, area, area.Width / bitmap.Width, null);
            Assert.That(bitmap.Pixels.Distinct().Count(), Is.GreaterThan(2));
            return bitmap.Pixels;
        }

        // Exports the course Course 1 into a folder of the route, and returns the path of the file.
        // route: the identifier of the route.
        private async Task<string> ExportAsync(string route)
        {
            PrintAndExportRunner runner = openEvent.CreateRunner();
            PrintAndExportResult result = await runner.RunAsync(new PrintAndExportRequest {
                Content = PrintContent.Courses,
                Courses = CourseSelection.Of(Controller.GetEventDB(), new[] { openEvent.FindCourse("Course 1") }),
                Destination = runner.FindRoutes(PrintContent.Courses).Single(candidate => candidate.Id == route).Destination.Id,
                Route = route,
                RouteSettings = new RouteSettings { Subfolder = route },
                CanOverwriteFiles = true,
            });
            Assert.That(result.Error, Is.Null);
            return Directory.GetFiles(Path.Combine(openEvent.Folder, route)).Single();
        }

        // Reads what the pages of a PDF draw.
        private static string ReadPdfContent(string path)
        {
            using PdfDocument pdf = PdfReader.Open(path, PdfDocumentOpenMode.Import);
            return string.Concat(pdf.Pages.Cast<PdfPage>().Select(page => Encoding.ASCII.GetString(page.Contents.CreateSingleContent().Stream!.UnfilteredValue)));
        }

        private static string RemoveMetadata(string svg)
        {
            return Regex.Replace(svg, "<metadata>.*</metadata>", "", RegexOptions.Singleline);
        }

        // Reads the IOF inks of the palette colors in the content of the maps: "Water: Blue 1".
        private static IEnumerable<string> ReadIofInks(string svg)
        {
            foreach (XElement map in XElement.Parse(svg).Descendants().Where(element => element.Name.LocalName == "map")) {
                string[] colorants = map.Elements().Where(element => element.Name.LocalName == "colorant").Select(colorant => colorant.Attribute("name")!.Value).ToArray();
                foreach (XElement ink in map.Descendants().Where(element => element.Name.LocalName == "ink" && (string?)element.Attribute("coloring-technique") == "iof-base-colors"))
                    yield return ink.Parent!.Attribute("name")!.Value + ": " + string.Join(" + ", ink.Elements().Select(component => colorants[(int)component.Attribute("colorant")!] + " " + (float)component.Attribute("factor")!));
            }
        }

        // Gives the event an identification that the memory does not keep.
        private void ChangeEventOnly(MapColorIdentification identification)
        {
            Controller.GetUndoMgr().BeginCommand(1, "Test");
            ChangeEvent.ChangeMapColorIdentification(Controller.GetEventDB(), identification);
            Controller.GetUndoMgr().EndCommand(1);
        }

        // Writes a map with the palette color "Line", which draws the contours 101, and another palette color below it, which draws the
        // lakes 301. Returns the path.
        // name: the name of the file without its extension, in the folder of the event.
        // kind: the format.
        // water: the other palette color.
        // template: the path of the map that is a template of the map, or null.
        private string WriteMap(string name, MapFileFormatKind kind, SymColor water, string? template = null)
        {
            using Map map = new Map(new Skia_TextMetrics(), null);
            using (map.Write()) {
                map.MapScale = Controller.MapScale;
                map.AddColor(water);
                SymColor line = map.AddColor("Line", 0, 0, 0.56F, 1, 0.18F, false);
                LineSymDef contour = new LineSymDef("Contour", "101", line, 0.14F, LineJoinMode.Round, LineCapMode.Flat);
                map.AddSymdef(contour);
                AreaSymDef lake = new AreaSymDef("Lake", "301", water, null);
                map.AddSymdef(lake);
                map.AddSymbol(new LineSymbol(contour, new SymPath(new[] { new PointF(-500, -500), new PointF(500, 500) })));
                for (float bottom = -500; bottom < 500; bottom += 40) {
                    float top = bottom + ((template == null) ? 40 : 20);       // The lakes of the template are also between those of the map.
                    PointF[] shore = { new PointF(-500, bottom), new PointF(500, bottom), new PointF(500, top), new PointF(-500, top), new PointF(-500, bottom) };
                    map.AddSymbol(new AreaSymbol(lake, new SymPathWithHoles(new SymPath(shore), null), 0, new PointF()));
                }
                if (template != null)
                    map.Templates = new[] { new TemplateInfo(template, new PointF(0, 0), 0, 0, true) };
            }
            string path = Path.Combine(openEvent.Folder, name + ((kind == MapFileFormatKind.OCAD) ? ".ocd" : ".omap"));
            InputOutput.WriteFile(path, map, (kind == MapFileFormatKind.OCAD) ? new MapFileFormat(kind, 12) : new MapFileFormat(kind, OpenMapperSubKind.OMap, 9));
            return path;
        }
    }
}
