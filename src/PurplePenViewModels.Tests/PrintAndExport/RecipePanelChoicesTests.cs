// RecipePanelChoicesTests.cs
//
// Tests of the choices that the steps of the recipe panel have for each content, each destination and each format.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Selects the contents, the destinations and the formats in the steps of a recipe, and reads the choices that the panel then has.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class RecipePanelChoicesTests : RecipePanelTestBase
    {
        // ===== The content, the destination and the format =====

        /// <summary>
        /// Among all the steps, the panel has exactly the questions that the core has for the content and the format, each in its step. A step shows
        /// only its parts that have a question, and the settings of a format are below it. Each step begins with a main question, and each main
        /// question has a heading of its own. The steps of the look and the page do not concern course data, and those of the look do not concern the
        /// control descriptions and the punch cards.
        /// </summary>
        /// <param name="content">The content.</param>
        /// <param name="format">The format.</param>
        /// <param name="parts">The parts of the steps that have questions, and the settings of the format.</param>
        [TestCase(PrintContent.CourseMaps, PrintFormat.Raster, "Page Job")]
        [TestCase(PrintContent.CourseMaps, PrintFormat.Pdf, "Page Files Settings:MapContent")]
        [TestCase(PrintContent.CourseMaps, PrintFormat.Svg, "Page Files Settings:SvgBitmaps,SvgCompression,SvgPatterns,SvgUnionForm,MapContent")]
        [TestCase(PrintContent.CourseMaps, PrintFormat.Png, "Page Files Settings:ImageResolution,WorldFile")]
        [TestCase(PrintContent.CourseMaps, PrintFormat.Jpeg, "Page Files Settings:ImageResolution,ImageQuality,WorldFile")]
        [TestCase(PrintContent.CourseMaps, PrintFormat.Gif, "Page Files Settings:ImageResolution,WorldFile")]
        [TestCase(PrintContent.CourseMaps, PrintFormat.SeparatedTiff, "Page Files Settings:WorldFile")]
        [TestCase(PrintContent.CourseData, PrintFormat.MapFile, "Files Settings:MapFileVersion")]
        [TestCase(PrintContent.CourseData, PrintFormat.IofXml, "Files Settings:XmlVersion")]
        [TestCase(PrintContent.CourseData, PrintFormat.Gpx, "Files Settings:WaypointPrefix")]
        [TestCase(PrintContent.CourseData, PrintFormat.Kml, "Files")]
        [TestCase(PrintContent.CourseData, PrintFormat.RouteGadget, "Files Settings:XmlVersion")]
        [TestCase(PrintContent.Descriptions, PrintFormat.Raster, "Page")]
        [TestCase(PrintContent.Descriptions, PrintFormat.Pdf, "Page Files")]
        [TestCase(PrintContent.PunchCards, PrintFormat.Raster, "Page")]
        [TestCase(PrintContent.PunchCards, PrintFormat.Pdf, "Page Files")]
        public void PanelHasTheQuestionsOfTheRoute(PrintContent content, PrintFormat format, string parts)
        {
            Edit((format == PrintFormat.SeparatedTiff) ? Recipe.ScreenedLaserPrintingId : Recipe.ProcessTonesId);
            Panel.Select(content, format);
            Assert.That((Panel.Recipe.Content, Panel.Recipe.Destination, Panel.Recipe.Format, Panel.Route.Template.Content), Is.EqualTo((content, RecipePanelOptions.DestinationOf(format).Id, format, content)));

            RecipeSteps steps = new RecipeSteps(openEvent.CreateRunner());
            Assert.That(ShownQuestions, Is.EqualTo(RecipeSteps.AllQuestions.Where(question => steps.Concerns(Panel.Recipe, question))));
            foreach (RecipeStepViewModel step in Panel.Steps) {
                RecipeQuestionViewModel[] shown = step.Questions.Where(question => question.IsShown).ToArray();
                Assert.That((step.IsConcerned, shown.FirstOrDefault()?.IsMain == true), Is.EqualTo((shown.Length > 0, shown.Length > 0)), step.Step.ToString());
                foreach (RecipeQuestionViewModel question in shown) {
                    bool isMain = steps.FindMainQuestion(Panel.Recipe, question.Question) == question.Question;
                    Assert.That((question.IsMain, question.Title?.Key?.StartsWith("RecipeMainQuestion_") == true), Is.EqualTo((isMain, isMain)), question.Question.ToString());
                }
            }

            FormatSettingsTabViewModel formatSettings = Panel.FormatTab.FormatSettings;
            string settings = string.Join(",", formatSettings.Questions.Where(question => question.IsShown).Select(question => question.Question));
            Assert.That(ListNames(" ", ("Page", Panel.PageTab.IsShown), ("Job", Panel.JobTab.IsShown), ("Files", Panel.FilesTab.IsShown), ("Settings:" + settings, formatSettings.IsShown)), Is.EqualTo(parts));
            Assert.That(Panel.FindFormats().Select(option => option.ShownPart), Is.EqualTo(Panel.FindFormats().Select(option => (option.IsSelected && formatSettings.IsShown) ? formatSettings : null)), "the settings are below the selected format");
            Assert.That(Panel.FormatTab.SettingsWithoutFormat, Is.Null);
            foreach (PrintAndExportTabViewModel part in Panel.Steps.OfType<RecipeTabsStepViewModel>().SelectMany(step => step.Tabs))
                Assert.That(part.IsShown, Is.EqualTo(part.HasChoices), part.GetType().Name);

            bool drawsMap = content == PrintContent.CourseMaps;
            foreach (RecipeStep step in new[] { RecipeStep.Medium, RecipeStep.MapColors, RecipeStep.Colorants, RecipeStep.Rasterizing })
                Assert.That(Step(step).IsConcerned, Is.EqualTo(drawsMap), step.ToString());
            Assert.That((Step(RecipeStep.Page).IsConcerned, Step(RecipeStep.Format).IsConcerned), Is.EqualTo((content != PrintContent.CourseData, true)));
            Assert.That((Panel.ContentStep.HasMapExchangeChoice, Panel.ContentStep.HasAllControlsChoice), Is.EqualTo((drawsMap, format is not (PrintFormat.IofXml or PrintFormat.RouteGadget))));
            Assert.That(Panel.Steps.Where(step => step.IsConcerned), Has.All.Matches<RecipeStepViewModel>(step => step.Summary.Count > 0));

            static string ListNames(string separator, params (string Name, bool IsShown)[] all) => string.Join(separator, all.Where(one => one.IsShown).Select(one => one.Name));
        }

        /// <summary>
        /// The destinations are the same with each content: the printer and a file. Course data cannot be printed, which the printer tells. The formats
        /// are those of the content at the destination. When there are pages and images, each group has a heading, and when not, each format tells
        /// what it is, unless its name tells it.
        /// </summary>
        /// <param name="content">The content.</param>
        /// <param name="ofPrinter">The formats at the printer, or null when the content cannot go there.</param>
        /// <param name="ofFiles">The formats of the files.</param>
        [TestCase(PrintContent.CourseMaps, "Raster", "asPages: Pdf Svg, asImages: Png Jpeg Gif SeparatedTiff")]
        [TestCase(PrintContent.CourseData, null, "MapFile IofXml Gpx Kml RouteGadget")]
        [TestCase(PrintContent.Descriptions, "Raster", "Pdf")]
        [TestCase(PrintContent.PunchCards, "Raster", "Pdf")]
        public void DestinationsHaveTheFormatsOfTheContent(PrintContent content, string? ofPrinter, string ofFiles)
        {
            Edit(Recipe.ProcessTonesId);
            Panel.Find(content).Select();
            Assert.That(Panel.FindDestinations().Select(option => option.Name.Key), Is.EqualTo(new[] { "PrintAndExport_destination_Printer", "PrintAndExport_destination_File" }));
            Assert.That(DescribeFormats(), Is.EqualTo(ofFiles));
            Assert.That(Panel.FormatTab.Groups.All(group => (group.Description == null) == (group.Title == null)), Is.True);
            Assert.That(Panel.FindFormats().Where(option => option.Description != null).Select(option => option.Description!.Key), Is.EqualTo((content == PrintContent.CourseData) ? Panel.FindFormats().Select(option => option.Name.Key + "_Description") : Array.Empty<string>()));

            PrintAndExportOption printer = Panel.Find(PrintDestinationKind.Printer);
            Assert.That(UserInterfaceTexts.InEnglish(printer.Obstacle), Is.EqualTo((ofPrinter == null) ? "Available when the content is course maps, control descriptions or punch cards." : null));
            if (ofPrinter != null) {
                printer.Select();
                Assert.That(DescribeFormats(), Is.EqualTo(ofPrinter));
                Assert.That(Panel.FindFormats().Single().Description!.Key, Is.EqualTo("PrintAndExport_format_Raster_Description"));
            }

            string DescribeFormats() => string.Join(", ", Panel.FormatTab.Groups.Select(group => ((group.Title != null) ? group.Title.Key!.Replace("PrintAndExport_", "") + ": " : "") + string.Join(" ", group.Options.Select(option => option.Name.Key!.Replace("PrintAndExport_format_", "")))));
        }

        /// <summary>
        /// The file tells in which formats the content can go into it with the other choices. A format that the other choices prevent tells all of what it
        /// needs, and formats one below the other with the same reason tell it once, below the last of them.
        /// </summary>
        [Test]
        public void FileAndFormatsFollowTheOtherChoices()
        {
            Edit(Recipe.ProcessTonesId);
            AssertFormats("Pdf Svg Png Jpeg Gif", ("SeparatedTiff", "NotPurplePen rasterizes", true));
            Choose(Panel.ColorantsStep, PresentationColorants.SpotColors);
            AssertFormats("Pdf Png Jpeg Gif", ("Svg", "the colorants are RGB or CMYK", true), ("SeparatedTiff", "the colorants are CMYK and NotPurplePen rasterizes", true));
            Choose(Panel.ColorantsStep, PresentationColorants.Cmyk);
            Choose(Panel.RasterizingStep, PresentationRasterizer.NotPurplePen);
            AssertFormats("SeparatedTiff", new[] { "Pdf", "Svg", "Png", "Jpeg", "Gif" }.Select(format => (format, "the device rasterizes", format is "Svg" or "Gif")).ToArray());
            Assert.That(UserInterfaceTexts.InEnglish(Panel.Find(PrintDestinationKind.Printer).Obstacle), Is.EqualTo("Available when the device rasterizes."));
            Panel.Find(PrintContent.Descriptions).Select();
            AssertFormats("Pdf");
            Panel.Find(PrintContent.CourseData).Select();
            AssertFormats("MapFile IofXml Gpx Kml RouteGadget");
            Panel.ContentStep.HasSelectedCourses = true;
            AssertFormats("MapFile Gpx Kml", ("IofXml", "all the courses are included", true), ("RouteGadget", "all the courses are included", true));

            // Checks the description of the file, and the formats that the user cannot select, each with its reason and whether it shows there.
            void AssertFormats(string possible, params (string Format, string Condition, bool IsShown)[] others)
            {
                TextReference OfFormat(string format) => new TextReference("PrintAndExport_format_" + format);
                Assert.That(Panel.DestinationTab.File.Description, Is.EqualTo(TextReference.Line(possible.Split(' ').Select(OfFormat))));
                Assert.That(Panel.FindFormats().Where(option => option.IsAvailable).Select(option => option.Name), Is.EqualTo(possible.Split(' ').Select(OfFormat)));
                Assert.That(Panel.FindFormats().Where(option => !option.IsAvailable).Select(option => (option.Name, UserInterfaceTexts.InEnglish(option.Obstacle), option.HasShownObstacle)), Is.EqualTo(others.Select(other => (OfFormat(other.Format), "Available when " + other.Condition + ".", other.IsShown))));
            }
        }

        /// <summary>
        /// The control descriptions and the punch cards go to the printer or into a PDF, on a paper that the user selects. They have no map, so
        /// the map view stays as it was, and the course maps then get their look back.
        /// </summary>
        [Test]
        public void ContentWithoutTheMapLeavesTheMapViewAsItIs()
        {
            Edit(Recipe.PlatePrintingId);
            Panel.Find(PrintFormat.Png).Select();

            foreach (PrintContent content in new[] { PrintContent.Descriptions, PrintContent.PunchCards }) {
                Panel.Find(content).Select();
                Assert.That((Step(RecipeStep.Destination).HasMoved, Step(RecipeStep.Format).HasMoved, Panel.Recipe.Format), Is.EqualTo((false, true, PrintFormat.Pdf)));
                Assert.That((Panel.PageTab.PaperQuestion.IsMain, Panel.CreateRequest().Presentation), Is.EqualTo((true, (MapPresentation?)null)));
                Assert.That(Shown.Drawing.Presentation, Is.EqualTo(MapPresentation.PlatePrinting));
            }

            Panel.Find(PrintContent.CourseMaps).Select();
            Assert.That((Panel.PageTab.PaperQuestion.IsShown, Panel.CreateRequest().Presentation), Is.EqualTo((false, MapPresentation.PlatePrinting)));
        }

        /// <summary>The control descriptions and the punch cards have their own settings, which the request gets. The recipe keeps them for its next run.</summary>
        [Test]
        public void DescriptionsAndPunchCardsHaveTheirOwnSettings()
        {
            Edit(Recipe.ProcessTonesId);
            Panel.Find(PrintContent.Descriptions).Select();
            Assert.That(Panel.ContentStep.IsDescriptionCountEnabled, Is.False);
            Panel.ContentStep.DescriptionLayoutIndex = (int)CorePrintingCountKind.DescriptionCount;
            Assert.That(Panel.ContentStep.IsDescriptionCountEnabled, Is.True);
            Panel.ContentStep.DescriptionCount = 4;
            Panel.ContentStep.DescriptionKindIndex = 3;
            Panel.ContentStep.DescriptionLineSize = 5.5m;
            Panel.ContentStep.DescriptionKindIndex = -1;    // The list has no selected item while the view loads.

            Panel.Find(PrintContent.PunchCards).Select();
            Panel.ContentStep.PunchCardCopies = 2;
            Panel.ContentStep.PunchBoxSize = 15.5m;
            ContentSettings settings = Panel.CreateRequest().ContentSettings;
            Assert.That((settings.DescriptionLayout, settings.DescriptionCount, settings.DescriptionKind, settings.DescriptionLineSize), Is.EqualTo((CorePrintingCountKind.DescriptionCount, 4, (DescriptionKind?)DescriptionKind.SymbolsAndText, 5.5F)));
            Assert.That((settings.PunchCardCopies, settings.PunchBoxSize), Is.EqualTo((2, 15.5F)));
            Panel.SaveCommand.Execute(null);
            Assert.That((Saved("application:process-tones").Content, Saved("application:process-tones").ContentSettings.PunchCardCopies), Is.EqualTo((PrintContent.PunchCards, 2)));
        }

        /// <summary>The dialog of the layout of the punch cards changes the event when the user accepts it.</summary>
        [Test]
        public async Task LayoutOfThePunchCardsBelongsToTheEvent()
        {
            Edit(Recipe.ProcessTonesId);
            Panel.Find(PrintContent.PunchCards).Select();
            foreach (bool isAccepted in new[] { false, true }) {
                openEvent.Answer = dialog => {
                    PunchCardLayoutDialogViewModel layout = (PunchCardLayoutDialogViewModel)dialog;
                    PunchcardFormat format = layout.PunchcardFormat;
                    format.boxesAcross = 5;
                    layout.PunchcardFormat = format;
                    return Task.FromResult(isAccepted);
                };
                await Panel.ContentStep.ShowPunchCardLayoutCommand.ExecuteAsync(null);
                Assert.That((openEvent.Controller.GetPunchcardFormat().boxesAcross == 5, openEvent.Controller.GetUndoStatus().CanUndo), Is.EqualTo((isAccepted, isAccepted)));
            }
        }

        /// <summary>A recipe keeps the settings that its route does not take, for the time when the user selects their destination or their format again.</summary>
        [Test]
        public void SettingsStayWhileAnotherDestinationIsSelected()
        {
            Edit(Recipe.ProcessTonesId);
            Panel.Find(PrintDestinationKind.Printer).Select();
            Panel.JobTab.Copies = 3;
            Panel.Find(PrintDestinationKind.File).Select();
            Assert.That(Panel.JobTab.HasChoices, Is.False);
            Panel.Find(PrintFormat.Jpeg).Select();
            Panel.FormatTab.FormatSettings.ImageQuality = 60;
            Panel.FormatTab.FormatSettings.ImageResolutionText = "150";
            Panel.Find(PrintFormat.Png).Select();
            Assert.That((Panel.FormatTab.FormatSettings.ImageQualityQuestion.IsShown, Panel.FormatTab.FormatSettings.ImageResolutionText), Is.EqualTo((false, "150")), "the images have the same resolution");
            Panel.Find(PrintFormat.Jpeg).Select();
            Assert.That((Panel.FormatTab.FormatSettings.ImageQualityQuestion.IsShown, Panel.FormatTab.FormatSettings.ImageQuality), Is.EqualTo((true, 60m)));
            Panel.Find(PrintDestinationKind.Printer).Select();
            Assert.That(Panel.JobTab.Copies, Is.EqualTo(3));
        }

        /// <summary>The bottom row tells who draws the pages or the images and who rasterizes them, and the colors and the samples that the destination gets.</summary>
        /// <param name="format">The format.</param>
        /// <param name="content">The content.</param>
        /// <param name="look">The identifier of the preset recipe that has the look, or "display".</param>
        /// <param name="effects">The texts of the bottom row.</param>
        [TestCase(PrintFormat.Raster, PrintContent.CourseMaps, "display", "ApplicationDrawsPages DriverRasterizes Rgb")]
        [TestCase(PrintFormat.Raster, PrintContent.CourseMaps, "plate-printing", "ApplicationDrawsPages DriverRasterizes PrintInRgb")]
        [TestCase(PrintFormat.Png, PrintContent.CourseMaps, "display", "ApplicationDrawsImages Rgb 200×200")]
        [TestCase(PrintFormat.Jpeg, PrintContent.CourseMaps, "plate-printing", "ApplicationDrawsImages PrintInRgb 200×200")]
        [TestCase(PrintFormat.Pdf, PrintContent.CourseMaps, "display", "ReaderDraws Rgb")]
        [TestCase(PrintFormat.Pdf, PrintContent.CourseMaps, "process-tones", "ReaderDraws Cmyk")]
        [TestCase(PrintFormat.Pdf, PrintContent.CourseMaps, "plate-printing", "ReaderDraws SpotColors")]
        [TestCase(PrintFormat.Svg, PrintContent.CourseMaps, "display", "ReaderDraws Rgb")]
        [TestCase(PrintFormat.Svg, PrintContent.CourseMaps, "process-tones", "ReaderDraws CmykAndRgb")]
        [TestCase(PrintFormat.SeparatedTiff, PrintContent.CourseMaps, "screened-laser-printing", "ApplicationRasterizesImages Cmyk 600×600")]
        [TestCase(PrintFormat.Kml, PrintContent.CourseData, "display", "Data")]
        [TestCase(PrintFormat.Raster, PrintContent.Descriptions, "display", "ApplicationDrawsPages DriverRasterizes PrintInRgb")]
        [TestCase(PrintFormat.Pdf, PrintContent.Descriptions, "process-tones", "ReaderDraws Rgb")]
        public void BottomRowTellsWhatTheRouteDoes(PrintFormat format, PrintContent content, string look, string effects)
        {
            Window.SelectRecipeCommand.Execute(new Recipe { Name = "Evening", Content = content, Look = OpenEvent.FindLook(look), Destination = RecipePanelOptions.DestinationOf(format).Id, Format = format });
            Panel.EditCommand.Execute(null);
            Assert.That(string.Join(" ", Panel.Effects.Select(effect => (effect.Key == "PrintAndExport_samples") ? string.Join("×", effect.Arguments) : effect.Key!.Replace("PrintAndExport_effect_", ""))), Is.EqualTo(effects));
        }

        // ===== The parts of the steps =====

        /// <summary>The step of the destination shows the printer that NotPurplePen has selected, where it can select one.</summary>
        [Test]
        public async Task DestinationShowsThePrinter()
        {
            Edit(Recipe.ProcessTonesId);
            PrintAndExportOption printer = Panel.Find(PrintDestinationKind.Printer);
            printer.Select();
            Assert.That((Panel.DestinationTab.ChangePrinterCommand.CanExecute(null), Panel.DestinationTab.AsksPrinterLater, printer.Description?.Key), Is.EqualTo((false, true, "PrintAndExport_asksPrinterLater")));

            openEvent.Printing!.PrintUsingPdf = false;
            Panel.Find(PrintDestinationKind.File).Select();
            printer.Select();
            Assert.That((Panel.DestinationTab.ChangePrinterCommand.CanExecute(null), Panel.DestinationTab.AsksPrinterLater, printer.Description), Is.EqualTo((true, false, (TextReference?)null)));
            Assert.That(Step(RecipeStep.Destination).Summary.Single().ToString(), Is.EqualTo("Printer 1"));
            await Panel.DestinationTab.ChangePrinterCommand.ExecuteAsync(null);
            Assert.That(Step(RecipeStep.Destination).Summary.Single().ToString(), Is.EqualTo("Printer 2"));
        }

        /// <summary>The paper of the descriptions changes with the paper size control.</summary>
        [Test]
        public void PaperIsThatOfTheControl()
        {
            openEvent.OpenPanel(PrintAndExportStart.PrintDescriptions);
            Panel.PageTab.Paper.PaperWidth = 1169;
            Panel.PageTab.Paper.PaperHeight = 1654;
            Panel.PageTab.Paper.Landscape = true;
            Panel.PageTab.Paper.PaperMarginLeft = 55;

            PrintingPaperSizeWithMargins paper = Panel.CreateRequest().RouteSettings.Paper;
            Assert.That((paper.PaperSize.Name, paper.PaperSize.Landscape, paper.MarginSize.LeftInHundreths), Is.EqualTo(("A3", true, 55F)));
            Assert.That(Step(RecipeStep.Page).Summary.Select(text => text.ToString()), Is.EqualTo(new[] { "A3", MiscText.Landscape }));
        }

        /// <summary>The step Job and Files tells the prefix of the names, or that there is none, and the name of one file.</summary>
        [Test]
        public void StepTellsTheNamesOfTheFiles()
        {
            openEvent.OpenPanel(PrintAndExportStart.CourseImages);
            AssertNames("PrintAndExport_noPrefix");
            Panel.FilesTab.FileNamePrefix = "evening";
            AssertNames("evening");
            Panel.FilesTab.PrefixIsEventFileName = true;
            AssertNames("CreateImageFiles_prefixIsEventFileName_Text");
            openEvent.OpenPanel(PrintAndExportStart.Gpx);
            AssertNames("GRC");

            void AssertNames(string names)
            {
                Assert.That(Step(RecipeStep.JobAndFiles).Summary.Single().ToString(), Is.EqualTo(names));
                UserInterfaceTexts.AssertExist(Step(RecipeStep.JobAndFiles).Summary);
            }
        }

        /// <summary>A resolution that is no number gives the default resolution.</summary>
        [Test]
        public void ResolutionThatIsNoNumberIsTheDefault()
        {
            openEvent.OpenPanel(PrintAndExportStart.CourseImages);
            Panel.FormatTab.FormatSettings.ImageResolutionText = "72.5";
            Assert.That(Panel.CreateRequest().RouteSettings.ImageResolution, Is.EqualTo(72.5F));
            foreach (string text in new[] { "", "many", "0", "-5" }) {
                Panel.FormatTab.FormatSettings.ImageResolutionText = text;
                Assert.That(Panel.CreateRequest().RouteSettings.ImageResolution, Is.EqualTo(200F), text);
            }
        }

        /// <summary>A map without real world coordinates gives no world files. The TIFF has then no settings, so its format follows from the rasterizing.</summary>
        [Test]
        public void WorldFileNeedsRealWorldCoordinates()
        {
            Edit(Recipe.ScreenedLaserPrintingId);
            Assert.That((Panel.FormatTab.FormatSettings.WorldFileQuestion.IsShown, Panel.FormatTab.FormatSettings.IsShown, Step(RecipeStep.Format).IsAsked), Is.EqualTo((true, true, true)));

            openEvent.Controller.ChangeMapFile(MapType.OCAD, Path.Combine(OpenEvent.FindSources(), "TestFiles", "findpurple", "isom_blank.omap"), 10000, 0);
            Window.UpdateStateOnIdle();
            Assert.That((Panel.FormatTab.FormatSettings.WorldFileQuestion.IsShown, Panel.FormatTab.FormatSettings.IsShown, Step(RecipeStep.Format).IsFollowing), Is.EqualTo((false, false, true)));
            Assert.That(Panel.Find(PrintFormat.SeparatedTiff).IsSelected, Is.True);
        }

        /// <summary>
        /// The map files are of the program of the map. A recipe with a format of another program makes them in the format of the map, and keeps its
        /// own format when the user saves another change.
        /// </summary>
        [Test]
        public void MapFilesAreOfTheProgramOfTheMap()
        {
            MapFileFormat ofMapper = new MapFileFormat(MapFileFormatKind.OpenMapper, OpenMapperSubKind.OMap, 9), ofMap = openEvent.Controller.MapDisplay.MapVersion;
            Window.SelectRecipeCommand.Execute(new Recipe { Name = "Values", Content = PrintContent.CourseData, Destination = PrintDestination.File.Id, Format = PrintFormat.MapFile, RouteSettings = new RouteSettings { MapFileFormat = ofMapper } });
            Panel.EditCommand.Execute(null);
            Panel.Name = "Mapper";
            Panel.SaveCommand.Execute(null);
            Assert.That((Programs, Panel.FormatTab.FormatSettings.MapFileFormat!.Format, IsChanged), Is.EqualTo(("OCAD", ofMap, false)));

            Panel.FilesTab.FileNamePrefix = "p";
            Panel.SaveCommand.Execute(null);
            Assert.That((Saved("user:Mapper").RouteSettings.MapFileFormat, Saved("user:Mapper").RouteSettings.FileNamePrefix), Is.EqualTo(((MapFileFormat?)ofMapper, "p")));

            openEvent.Controller.ChangeMapFile(MapType.OCAD, Path.Combine(OpenEvent.FindSources(), "TestFiles", "findpurple", "isom_blank.omap"), 10000, 0);
            Window.UpdateStateOnIdle();
            Assert.That((Programs, Panel.FormatTab.FormatSettings.MapFileFormat!.Format, IsChanged), Is.EqualTo(("OpenMapper", ofMapper, false)));
        }

        // The programs of the formats of the map files.
        private string Programs => string.Join(" ", Panel.FormatTab.FormatSettings.MapFileFormats.Select(format => format.Format.kind).Distinct());

        /// <summary>The designer shows the panel, each step and each part of a step without an event.</summary>
        [Test]
        public void DesignerShowsEachPart()
        {
            RecipePanelViewModel panel = new RecipePanelViewModel();
            object[] parts = panel.Steps.OfType<RecipeTabsStepViewModel>().SelectMany(step => step.Tabs).Select(part => Activator.CreateInstance(part.GetType())!).ToArray();
            Assert.That(parts, Has.Length.EqualTo(5));
            foreach (object shown in parts.Concat(panel.Steps).Append(panel.ConfirmationStep).Append(panel)) {
                foreach (PropertyInfo property in shown.GetType().GetProperties().Where(property => property.GetIndexParameters().Length == 0))
                    Assert.DoesNotThrow(() => property.GetValue(shown), shown.GetType().Name + "." + property.Name);
            }
        }
    }
}
