// IofSpotColorProductTests.cs
//
// Tests of the end product whose map colors are IOF colors and whose colorants are spot colors: its plates, which are those of the
// printing inks of the IOF, and the map view, the exports and the dialogs that show them.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using PurplePen.ViewModels;
using SkiaSharp;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Shows and exports a course on maps whose palette colors are identified. IofPrintingInkTests has the tests of the plates that a PDF
    /// is separated into.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class IofSpotColorProductTests
    {
        private const string Yellow = "PANTONE 136 C", Green = "PANTONE 361 C", Grey = "PANTONE 428 C", Brown = "PANTONE 471 C", Blue = "PANTONE 299 C", Black = "Black",
                             GreenForSkiO = "PANTONE 354 C", Purple = "PANTONE Purple C";

        private static readonly MapPresentation presentation = MapPresentation.PlatePrinting with { MapColors = PresentationMapColors.IofColors };
        private static readonly IofColor grey = IofColor.FromName("Grey 100%"), greenForSkiO = IofColor.FromName("Green for Ski-O 100%"), orange = IofColor.FromName("Orange 100%");

        private OpenEvent openEvent = null!;

        /// <summary>Opens the event.</summary>
        [SetUp]
        public async Task OpenTheEvent()
        {
            openEvent = await OpenEvent.OpenAsync();
            openEvent.PdfWriter = new PdfWriter();
        }

        /// <summary>Closes the event.</summary>
        [TearDown]
        public void CloseTheEvent()
        {
            openEvent.Dispose();
        }

        /// <summary>
        /// An OCAD map that has only CMYK values is printed with the printing inks of the IOF: yellow, green, brown, blue, black and the purple
        /// of the courses, and grey when the map has it. The PDF has no other colorants, and no color outside them. The core tells the same
        /// plates in the order in which they are printed.
        /// </summary>
        /// <param name="hasGrey">Whether the map has grey.</param>
        [Test]
        public async Task MapWithOnlyCmykValuesHasThePlatesOfTheIof([Values] bool hasGrey)
        {
            OpenStripes(IofColor.StandardColors.Except(new[] { greenForSkiO, orange }).Concat(hasGrey ? new[] { grey } : Array.Empty<IofColor>()));
            string[] plates = new[] { Yellow, Green, Grey, Brown, Blue, Black, Purple }.Where(plate => plate != Grey || hasGrey).ToArray();
            PrintAndExportRequest request = openEvent.CreateRequest("pdf-file", presentation);
            Assert.That(openEvent.CreateRunner().FindPlates(request).Select(plate => plate.Name), Is.EqualTo(plates));
            Assert.That(openEvent.ShowWholeMap(presentation).Plates.Select(plate => plate.Name), Is.EqualTo(plates));

            string pdf = (await openEvent.RunAsync(request)).Single();
            Assert.That(PdfFileContent.ReadColorants(pdf), Is.EquivalentTo(plates));
            Assert.That(Regex.Matches(PdfFileContent.ReadDrawing(pdf), @"(?<=\s)(g|G|rg|RG|k|K)(?=\s)"), Is.Empty, "the operators of the device colors");
        }

        /// <summary>
        /// Each IOF color has its shade of the table PMS in the map view, in an image and in the print preview, whatever its CMYK value in the
        /// map is.
        /// </summary>
        [Test]
        public async Task IofColorHasTheShadeOfTheTablePms()
        {
            IofColor[] colors = IofColor.StandardColors.Append(grey).Append(IofColor.FromName("Yellow 50% + Green 20%")).ToArray();
            SKColor[] shades = colors.Select(color => ToSkia(ShadeTable.Pms.GetShade(color).Rgb)).ToArray();
            OpenStripes(colors);
            MapDisplay view = openEvent.ShowWholeMap(presentation);
            Assert.That(StripedMap.DrawStripes(view, colors.Length), Is.EqualTo(shades));
            Assert.That(view.GetPaletteColorsOfMaps().Reverse().Select(color => ToSkia(view.GetShownColor(color))), Is.EqualTo(shades), "the shown colors of the palette colors");

            using SKBitmap image = SKBitmap.Decode((await openEvent.RunAsync(openEvent.CreateRequest("image-file", presentation, new RouteSettings { ImageResolution = 50 }))).Single());
            Assert.That(shades.Except(image.Pixels), Is.Empty, "the image");
            Assert.That(shades.Except(openEvent.DrawPreview(openEvent.CreateRequest("pdf-file", presentation))), Is.Empty, "the print preview");
        }

        /// <summary>
        /// The IOF gave no printing ink for orange, which has the process colorants of its CMYK value: the plates of magenta and yellow come after
        /// those of the IOF. The green for Ski-O is the last ink of the map, before the purple of the courses.
        /// </summary>
        [Test]
        public async Task OrangeHasThePlatesOfMagentaAndYellow()
        {
            OpenStripes(new[] { IofColor.Black, greenForSkiO, orange });
            MapDisplay view = openEvent.ShowWholeMap(presentation);
            Assert.That(view.Plates.Select(plate => plate.Name), Is.EqualTo(new[] { Black, GreenForSkiO, Purple, "Magenta", "Yellow" }));
            Ink ink = view.InkSource.GetInk(view.GetPaletteColorsOfMaps().First());
            Assert.That(ink.Components.Select(component => (component.Colorant, component.Factor)), Is.EqualTo(new[] { (Colorant.Magenta, 0.6F), (Colorant.Yellow, 1F) }));
            Assert.That(PdfFileContent.ReadColorants((await openEvent.RunAsync(openEvent.CreateRequest("pdf-file", presentation))).Single()), Is.EquivalentTo(new[] { Black, GreenForSkiO, Purple, "Magenta", "Yellow" }));
        }

        /// <summary>
        /// The mixtures of the IOF are shares of the printing inks of their base colors. An own color has the process colorants that its CMYK
        /// value, or that of the shade that the user has given it, has a share of, and so has a palette color that is not identified.
        /// </summary>
        [Test]
        public void InksHaveOnlyTheColorantsThatPrintThem()
        {
            Color ownShade = Color.FromArgb(26, 153, 51);
            CmykColor cmykOfOwnShade = Shade.FromRgb(ownShade).Cmyk;
            Open(MapFileFormatKind.OCAD, Array.Empty<Colorant>(),
                 (new SymColor("Olive", 1, 0.38F, 0.27F, 1, 0, false), new MapColorAnswer(IofColor.OliveGreen)),
                 (new SymColor("Forest", 2, 1, 0, 0.8F, 0.3F, false), new MapColorAnswer(IofColor.DarkGreen)),
                 (new SymColor("Contours", 3, 0, 0.56F, 1, 0.18F, false), new MapColorAnswer(IofColor.FromName("Brown 30%"))),
                 (new SymColor("Logo", 4, 0, 0.5F, 0, 0.25F, false), MapColorAnswer.OwnColor),
                 (new SymColor("Logo with a shade", 5, 0.8F, 0, 0.9F, 0.1F, false), new MapColorAnswer(ownShade)),
                 (new SymColor("Not identified", 6, 0.75F, 0, 0, 0, false), null));

            AssertInks(("Olive", "PANTONE 136 C 1, PANTONE 361 C 0.5", true), ("Forest", "PANTONE 361 C 1, Black 0.5", true), ("Contours", "PANTONE 471 C 0.3", true),
                       ("Logo", "Magenta 0.5, Black 0.25", true), ("Logo with a shade", Describe(IofPrintingInks.GetComponents(cmykOfOwnShade)), true), ("Not identified", "Cyan 0.75", true));
            Assert.That(openEvent.ViewModel.MapDisplay!.Plates.Select(plate => plate.Name), Is.EqualTo(new[] { Yellow, Green, Brown, Black, Purple, "Cyan", "Magenta", "Yellow" }));
        }

        /// <summary>
        /// A full tone of black, brown, blue, green or purple that draws no areas is printed over the colorants below it. It erases them when it
        /// draws an area, and so do the tints, the mixtures, yellow, grey and white.
        /// </summary>
        [Test]
        public void FullTonesOfLinesAndPointsOverprint()
        {
            string[] overprinted = { "Black 100%", "Brown 100%", "Blue 100%", "Green 100%", "Purple 100%", "Green for Ski-O 100%" };
            string[] erasing = { "Yellow 100%", "Grey 100%", "Orange 100%", "Green 60%", "Brown 50%", "Black 50%", "Olive green", "Dark green", "White" };
            foreach (bool drawsAreas in new[] { false, true }) {
                string path = Path.Combine(openEvent.Folder, "uses" + drawsAreas + ".ocd");
                string[] names = overprinted.Concat(erasing).ToArray();
                using (Map map = new Map(new Skia_TextMetrics(), null)) {
                    using (map.Write()) {
                        map.MapScale = 10000;
                        for (int index = 0; index < names.Length; ++index) {
                            SymColor color = map.AddColor(new SymColor(names[index], (short)(index + 1), 0.1F, 0.2F, 0.3F, 0.4F, false));
                            LineSymDef line = new LineSymDef("Line of " + names[index], (index + 1) + ".0", color, 1, LineJoinMode.Miter, LineCapMode.Flat);
                            AreaSymDef area = new AreaSymDef("Area of " + names[index], (index + 1) + ".1", color, null);
                            map.AddSymdef(line);
                            map.AddSymdef(area);
                            map.AddSymbol(new LineSymbol(line, new SymPath(new[] { new PointF(0, 5 * index), new PointF(50, 5 * index) })));
                            if (drawsAreas)
                                map.AddSymbol(new AreaSymbol(area, new SymPathWithHoles(new SymPath(new[] { new PointF(60, 5 * index), new PointF(70, 5 * index), new PointF(70, 5 * index + 4), new PointF(60, 5 * index) }), null), 0, new PointF()));
                        }
                    }
                    InputOutput.WriteFile(path, map, new MapFileFormat(MapFileFormatKind.OCAD, 12));
                }
                openEvent.OpenMap(path, new MapColorIdentification(names.Select((name, index) => KeyValuePair.Create(new PaletteColorKey(name, (short)(index + 1)), new MapColorAnswer(IofColor.FromName(name))))));

                MapDisplay view = openEvent.ShowWholeMap(presentation);
                Assert.That(view.GetPaletteColorsOfMaps().Where(color => !view.InkSource.HasKnockout(color)).Select(color => color.Name), Is.EquivalentTo(drawsAreas ? Array.Empty<string>() : overprinted));
            }
        }

        /// <summary>
        /// The spot definitions of a map tell more than its IOF colors: which colorants a palette color erases, by the knockout and by the share 0.
        /// They stay, for the printing inks of the IOF. A spot colorant that is an IOF color is the printing ink of the IOF in an own color
        /// too, so that it has one plate, and another spot colorant has a plate of its own.
        /// </summary>
        [Test]
        public void SpotDefinitionsOfTheMapKeepWhatTheyErase()
        {
            Colorant green = new Colorant("GREEN", CmykColor.FromCmyk(0.76F, 0, 0.91F, 0), null), yellow = new Colorant("YELLOW", CmykColor.FromCmyk(0, 0.27F, 0.79F, 0), null),
                     red = new Colorant("RED", CmykColor.FromCmyk(0, 1, 1, 0), null);
            (SymColor, MapColorAnswer?)[] colors = {
                Define("Yellow", "Yellow 100%", true, (yellow, 1)),
                Define("Forest: slow run", "Green 60%", false, (green, 0.6F), (yellow, 0)),
                Define("Undergrowth", "Green 30%", false, (green, 0.3F)),
                Define("Green", "Green 100%", true, (green, 1)),
                Define("White for green", "White", false, (green, 0)),
                Define("White", "White", true, (green, 0), (yellow, 0), (red, 0)),
                Define("Logo", null, false, (green, 0.5F), (red, 0.2F)),
                Define("Red", null, true, (red, 1)),
            };
            Open(MapFileFormatKind.OpenMapper, new[] { green, yellow, red }, colors);

            AssertInks(("Yellow", "PANTONE 136 C 1", true), ("Forest: slow run", "PANTONE 361 C 0.6, PANTONE 136 C 0", false), ("Undergrowth", "PANTONE 361 C 0.3", false), ("Green", "PANTONE 361 C 1", true),
                       ("White for green", "PANTONE 361 C 0", false), ("White", "PANTONE 361 C 0, PANTONE 136 C 0, RED 0", true), ("Logo", "PANTONE 361 C 0.5, RED 0.2", false), ("Red", "RED 1", true));
            Assert.That(openEvent.ViewModel.MapDisplay!.Plates.Select(plate => plate.Name), Is.EqualTo(new[] { Yellow, Green, Purple, "RED" }));

            // Makes a palette color with a spot definition.
            // name: the name.
            // iofColor: the name of the IOF color, or null for an own color.
            // hasKnockout: whether the map gives it the knockout.
            // components: the spot colorants with their shares.
            static (SymColor, MapColorAnswer?) Define(string name, string? iofColor, bool hasKnockout, params (Colorant Colorant, float Share)[] components)
            {
                SymColor color = new SymColor(name, 0, 0.1F, 0.2F, 0.3F, 0.4F, !hasKnockout);
                color.SetSpotComposition(components.Select(component => new InkComponent(component.Colorant, component.Share)).ToArray());
                if (components.Length == 1 && components[0].Share == 1)
                    color.SetSpotColorant(components[0].Colorant);
                return (color, (iofColor != null) ? new MapColorAnswer(IofColor.FromName(iofColor)) : MapColorAnswer.OwnColor);
            }
        }

        /// <summary>
        /// The submenu Colorants has the plates in the order in which they are printed, those of the IOF with the names of their base colors. A
        /// plate that the user hides is not in the map view, as in a separation of the others.
        /// </summary>
        [Test]
        public void SubmenuHasThePlatesInThePrintingOrder()
        {
            IofColor[] colors = { IofColor.OliveGreen, IofColor.DarkGreen, IofColor.Black, IofColor.FromName("Yellow 100%"), IofColor.FromName("Green 100%"), IofColor.FromName("Black 50%") };
            OpenStripes(colors.Append(orange));
            MapDisplay view = openEvent.ShowWholeMap(presentation);
            ColorantVisibility[] plates = openEvent.ViewModel.Colorants.Where(item => item.IsInDrawing).ToArray();
            Assert.That(plates.Select(item => (item.NameOfBaseColor?.Key, item.Name)), Is.EqualTo(new (string?, string)[] {
                (MapColorAnswerOption.NameOf(Colorant.IofYellow).Key, Yellow), (MapColorAnswerOption.NameOf(Colorant.IofGreen).Key, Green), (null, Black), (MapColorAnswerOption.NameOf(Colorant.IofPurple).Key, Purple), (null, "Magenta"), (null, "Yellow")
            }));

            plates[1].IsShown = false;
            Assert.That(StripedMap.DrawStripes(view, 6), Is.EqualTo(new[] { colors[3], colors[5], colors[2], colors[3], IofColor.White, colors[5] }.Select(color => ToSkia(ShadeTable.Pms.GetShade(color).Rgb))));

            // The own numbers of the map have the process colorants, which the user has not hidden.
            openEvent.ShowWholeMap(MapPresentation.PlatePrinting);
            Assert.That(openEvent.ViewModel.Colorants.Where(item => item.IsInDrawing).Select(item => (item.Name, item.IsShown)), Is.EqualTo(new[] { ("Cyan", true), ("Magenta", true), ("Yellow", true), ("Black", true) }));
            view = openEvent.ShowWholeMap(presentation);
            Assert.That(openEvent.ViewModel.Colorants.Where(item => !item.IsShown).Select(item => item.Name), Is.EqualTo(new[] { Green }));
        }

        /// <summary>
        /// The print and export dialog tells the number and the names of the plates of a PDF in spot colors, and of no other file. It tells the
        /// others when the user identifies the palette colors again.
        /// </summary>
        [Test]
        public void ExportDialogTellsThePlates()
        {
            OpenStripes(new[] { IofColor.OliveGreen, IofColor.FromName("Brown 100%"), IofColor.FromName("Blue 50%") });
            openEvent.ShowWholeMap(presentation);
            PrintAndExportDialogViewModel dialog = openEvent.OpenDialog(PrintAndExportStart.CoursePdf);
            AssertPlates(Yellow, Green, Brown, Blue, "MainFrame_blackColorantMenu_Text", Purple);
            dialog.ContentTab.SelectCourses(new[] { openEvent.FindCourse("Course 1") }, new Dictionary<Id<Course>, VariationChoices>());
            dialog.Update();
            AssertPlates(Yellow, Green, Brown, Blue, "MainFrame_blackColorantMenu_Text", Purple);

            openEvent.Controller.SetMapColorIdentification(new MapColorIdentification(openEvent.Controller.GetMapColorIdentification().Answers.Select(answer => KeyValuePair.Create(answer.Key, new MapColorAnswer(IofColor.FromName("Green 60%"))))));
            dialog.Update();
            AssertPlates(Green, "MainFrame_blackColorantMenu_Text", Purple);

            dialog = openEvent.OpenDialog(PrintAndExportStart.CourseImages);
            Assert.That(dialog.Effects.Select(effect => effect.Key), Has.None.EqualTo("PrintAndExport_plates"));

            // Checks the plates that the dialog tells.
            void AssertPlates(params string[] expected)
            {
                TextReference plates = dialog.Effects.Single(effect => effect.Key == "PrintAndExport_plates");
                Assert.That(plates.Arguments[0], Is.EqualTo(expected.Length));
                Assert.That(ReadNames((TextReference)plates.Arguments[1]), Is.EqualTo(expected));
            }

            // The names of a list of plates, or the keys of those that are translated.
            static IEnumerable<string> ReadNames(TextReference text)
            {
                return (text.Key == "PrintAndExport_plateNames") ? text.Arguments.Cast<TextReference>().SelectMany(ReadNames) : new[] { text.Key ?? text.ToString()! };
            }
        }

        // Opens an OCAD map with a stripe of each of some IOF colors, whose CMYK values tell nothing of the colors.
        // colors: the IOF colors.
        private void OpenStripes(IEnumerable<IofColor> colors)
        {
            Open(MapFileFormatKind.OCAD, Array.Empty<Colorant>(), colors.Select((color, index) => (new SymColor(color.Name, (short)(index + 1), 0.1F, 0.02F * index, 0.3F, 0.05F, false), (MapColorAnswer?)new MapColorAnswer(color))).ToArray());
        }

        // Opens a map with a stripe of each of some palette colors, on a page that has them all, and shows the end product.
        // format: the format of the map.
        // spotColorants: the spot colorants of the palette colors.
        // colors: the palette colors with the answers of the user, or null for one that is not identified.
        private void Open(MapFileFormatKind format, Colorant[] spotColorants, params (SymColor Color, MapColorAnswer? Answer)[] colors)
        {
            bool isOcad = format == MapFileFormatKind.OCAD;
            string path = Path.Combine(openEvent.Folder, "stripes" + (isOcad ? ".ocd" : ".omap"));
            Dictionary<string, MapColorAnswer> answers = colors.Where(color => color.Answer != null).ToDictionary(color => color.Color.Name, color => color.Answer!);
            StripedMap.Write(path, isOcad ? new MapFileFormat(format, 12) : new MapFileFormat(format, OpenMapperSubKind.OMap, 9), colors.Select(color => color.Color).ToList(), spotColorants);
            openEvent.OpenMap(path, MapColorIdentification.None, sideInHundredths: 2400);
            openEvent.Controller.SetMapColorIdentification(new MapColorIdentification(openEvent.Controller.MapDisplay.GetPaletteColorsOfMaps().Where(color => answers.ContainsKey(color.Name)).Select(color => KeyValuePair.Create(PaletteColorKey.Of(color), answers[color.Name]))));
            openEvent.ShowWholeMap(presentation);
        }

        // Checks the inks of the palette colors of the map, and whether they erase the colorants that they do not have.
        private void AssertInks(params (string Name, string Components, bool HasKnockout)[] expected)
        {
            MapDisplay view = openEvent.ViewModel.MapDisplay!;
            IEnumerable<SymColor> colors = view.GetPaletteColorsOfMaps().Reverse().Where(color => expected.Any(expectedColor => expectedColor.Name == color.Name));
            Assert.That(colors.Select(color => (color.Name, Describe(view.InkSource.GetInk(color).Components), view.InkSource.HasKnockout(color))), Is.EqualTo(expected));
        }

        private static string Describe(IEnumerable<InkComponent> components)
        {
            return string.Join(", ", components.Select(component => FormattableString.Invariant($"{component.Colorant.Name} {component.Factor:0.####}")));
        }

        private static SKColor ToSkia(Color color)
        {
            return new SKColor(color.R, color.G, color.B);
        }
    }
}
