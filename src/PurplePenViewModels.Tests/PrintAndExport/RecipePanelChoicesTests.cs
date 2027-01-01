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
        // The formats of the files of the courses and of the map, in their groups.
        private const string needsPrinter = "Available when the presentation device is a printer.", needsDisplay = "Available when the presentation device is a display.", needsDevice = "Available when there is a presentation device.",
                             needsNoMap = "Available when the map is not included.", needsNoMapAndNoDevice = "Available when the map is not included and there is no presentation device.", needsNoDevice = "Available when there is no presentation device.",
                             dataNeedsNoDevice = "MapFile (" + needsNoDevice + "), IofXml (" + needsNoMapAndNoDevice + "), Gpx (" + needsNoMapAndNoDevice + "), Kml (" + needsNoMapAndNoDevice + ")";
        private const string formatsOfFiles = "Pages: Pdf Svg, Images: Png Jpeg Gif SeparatedTiff, WebService: RouteGadget, OtherProgram: MapFile IofXml Gpx Kml";

        // ===== The content, the device, the connection and the format =====

        /// <summary>
        /// Among all the steps, the panel has exactly the questions that the core has for the content and the format, each in its step. The model of the
        /// printer, the print job or the files, and the settings of the format are below the options that they refine. Each step begins with a main
        /// question, and each main question has a heading of its own. The steps of the look and the page do not concern the courses as data, and those of the look
        /// do not concern the control descriptions and the punch cards. Such a step tells the reason.
        /// </summary>
        /// <param name="content">The content.</param>
        /// <param name="format">The format.</param>
        /// <param name="parts">The parts of the steps that have questions, and the settings of the format.</param>
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.Raster, "Model Job Page")]
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.Pdf, "Model Files Settings:MapContent Page")]
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.Svg, "Model Files Settings:SvgBitmaps,SvgCompression,SvgPatterns,SvgUnionForm,MapContent Page")]
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.Png, "Model Files Settings:ImageResolution,WorldFile Page")]
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.Jpeg, "Model Files Settings:ImageResolution,ImageQuality,WorldFile Page")]
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.Gif, "Model Files Settings:ImageResolution,WorldFile Page")]
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.SeparatedTiff, "Model Files Settings:WorldFile Page")]
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.MapFile, "Files Settings:MapFileVersion")]
        [TestCase(PrintContent.Courses, PrintFormat.IofXml, "Files Settings:XmlVersion")]
        [TestCase(PrintContent.Courses, PrintFormat.Gpx, "Files Settings:WaypointPrefix")]
        [TestCase(PrintContent.Courses, PrintFormat.Kml, "Files")]
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.RouteGadget, "Files Settings:XmlVersion")]
        [TestCase(PrintContent.Descriptions, PrintFormat.Raster, "Job Page")]
        [TestCase(PrintContent.Descriptions, PrintFormat.Pdf, "Files Page")]
        [TestCase(PrintContent.PunchCards, PrintFormat.Raster, "Job Page")]
        [TestCase(PrintContent.PunchCards, PrintFormat.Pdf, "Files Page")]
        public void PanelHasTheQuestionsOfTheRoute(PrintContent content, PrintFormat format, string parts)
        {
            Edit((format == PrintFormat.SeparatedTiff) ? Recipe.ScreenedLaserPrintingId : Recipe.ProcessTonesId);
            if (format == PrintFormat.RouteGadget)
                Panel.Decide();
            Panel.Select(content, format);
            Assert.That((Panel.Recipe.Content, Panel.Recipe.Connection, Panel.Recipe.Format, Panel.Route.Contents.Contains(content)), Is.EqualTo((content, RecipePanelOptions.ConnectionOf(format), format, true)));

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
            PrintDestinationTabViewModel destination = Panel.DestinationTab;
            IEnumerable<PrintAndExportOption> options = Panel.ContentStep.Contents.Concat(destination.Devices).Concat(destination.Connections).Concat(Panel.FindFormats());
            PrintAndExportTabViewModel[] shownParts = options.Where(option => option.IsSelected).Select(option => option.ShownPart).OfType<PrintAndExportTabViewModel>().ToArray();
            Assert.That(shownParts[0], Is.SameAs(Panel.ContentStep.Details));
            Assert.That(ListNames(" ", ("Model", shownParts.Contains(destination.TargetDevice)), ("Job", shownParts.Contains(destination.Job)), ("Files", shownParts.Contains(destination.Files)),
                                       ("Settings:" + settings, shownParts.Contains(formatSettings)), ("Page", Panel.PageTab.IsShown)), Is.EqualTo(parts));
            Assert.That(options.Where(option => !option.IsSelected).Select(option => option.ShownPart), Is.All.Null);
            Assert.That(new PrintAndExportTabViewModel?[] { Panel.ContentStep.DetailsAlone, destination.TargetDeviceAlone, destination.PartOfConnectionAlone, Panel.FormatTab.SettingsWithoutFormat }, Is.All.Null);
            foreach (PrintAndExportTabViewModel part in Panel.Steps.OfType<RecipeTabsStepViewModel>().SelectMany(step => step.Tabs))
                Assert.That(part.IsShown, Is.EqualTo(part.HasChoices), part.GetType().Name);

            bool isData = format is PrintFormat.MapFile or PrintFormat.IofXml or PrintFormat.Gpx or PrintFormat.Kml or PrintFormat.RouteGadget, drawsMap = content.HasCoursesOrMap() && !isData;
            foreach (RecipeStep step in new[] { RecipeStep.Medium, RecipeStep.MapColors, RecipeStep.Colorants, RecipeStep.Rasterizing })
                Assert.That(Step(step).IsConcerned, Is.EqualTo(drawsMap), step.ToString());
            Assert.That((Step(RecipeStep.Page).IsConcerned, Step(RecipeStep.Format).IsConcerned), Is.EqualTo((!isData, true)));
            string reason = drawsMap ? "Recipe_deviceRasterizes" : (format == PrintFormat.RouteGadget) ? "Recipe_imageOfRouteGadget" : isData ? "Recipe_nothingIsDrawn" : "Recipe_sheetsHaveNoMap";
            Assert.That(Panel.Steps.Where(step => !step.IsConcerned).Select(step => step.Note!.Key), Is.All.EqualTo(reason));
            Assert.That(Panel.Steps.Where(step => step.IsConcerned).Select(step => step.Note), Is.All.Null);
            Assert.That((Panel.ContentStep.HasMapExchangeChoice, Panel.ContentStep.HasAllControlsChoice), Is.EqualTo((drawsMap, format is not (PrintFormat.IofXml or PrintFormat.RouteGadget))));
            Assert.That(Panel.Steps.Where(step => step.IsConcerned), Has.All.Matches<RecipeStepViewModel>(step => step.Summary.Count > 0));

            static string ListNames(string separator, params (string Name, bool IsShown)[] all) => string.Join(separator, all.Where(one => one.IsShown).Select(one => one.Name));
        }

        /// <summary>
        /// The connections are the same with each content: a direct one and a file. The formats are those of the content by the connection, and the courses and
        /// the map have the same ones together and alone. When there are several groups of formats, each has a heading. The formats of the data tell what they
        /// are, and so does a format that is in no group, unless its name tells it.
        /// </summary>
        /// <param name="content">The content.</param>
        /// <param name="ofFiles">The formats of the files.</param>
        [TestCase(PrintContent.CoursesAndMap, formatsOfFiles)]
        [TestCase(PrintContent.Courses, formatsOfFiles)]
        [TestCase(PrintContent.Map, formatsOfFiles)]
        [TestCase(PrintContent.Descriptions, "Pdf")]
        [TestCase(PrintContent.PunchCards, "Pdf")]
        public void ConnectionsHaveTheFormatsOfTheContent(PrintContent content, string ofFiles)
        {
            Edit(Recipe.ProcessTonesId);
            Panel.Select(content);
            Assert.That(Panel.DestinationTab.Connections.Select(option => option.Name.Key), Is.EqualTo(new[] { "PrintAndExport_connection_Direct", "PrintAndExport_connection_File" }));
            Assert.That(DescribeFormats(), Is.EqualTo(ofFiles));
            Assert.That(Panel.FormatTab.Groups.All(group => (group.Description == null) == (group.Title == null)), Is.True);
            Assert.That(Panel.FindFormats().Where(option => option.Description != null).Select(option => option.Description!.Key), Is.EqualTo(Panel.FindFormats().Skip(6).Select(option => option.Name.Key + "_Description")));

            Panel.Find(DeviceConnection.Direct).Select();
            Assert.That(DescribeFormats(), Is.EqualTo("Raster"));
            Assert.That(Panel.FindFormats().Single().Description!.Key, Is.EqualTo("PrintAndExport_format_Raster_Description"));

            string DescribeFormats() => string.Join(", ", Panel.FormatTab.Groups.Select(group => ((group.Title != null) ? group.Title.Key!.Replace("PrintAndExport_group_", "") + ": " : "") + string.Join(" ", group.Options.Select(option => option.Name.Key!.Replace("PrintAndExport_format_", "")))));
        }

        /// <summary>
        /// The user selects each presentation device in turn, and the panel tells which contents, connections and formats go with it, and why the others do not.
        /// The contents tell it when the recipe has decided its device and asks its content. The courses and the map are in the content.
        /// </summary>
        /// <param name="device">The device.</param>
        /// <param name="contents">The contents, each that does not go with the device with its reason.</param>
        /// <param name="connections">The connections, in the same way.</param>
        /// <param name="formats">The formats of the files, in the same way.</param>
        [TestCase(PresentationDevice.Printer, "CoursesAndMap, Descriptions, PunchCards", "Direct, File", "Pdf, Svg, Png, Jpeg, Gif, SeparatedTiff, RouteGadget (" + needsDisplay + "), " + dataNeedsNoDevice)]
        [TestCase(PresentationDevice.PrintingPress, "CoursesAndMap, Descriptions, PunchCards", "Direct (" + needsPrinter + "), File",
                  "Pdf, Svg, Png, Jpeg, Gif, SeparatedTiff (" + needsPrinter + "), RouteGadget (" + needsDisplay + "), " + dataNeedsNoDevice)]
        [TestCase(PresentationDevice.Display, "CoursesAndMap, Descriptions, PunchCards", "Direct (" + needsPrinter + "), File", "Pdf, Svg, Png, Jpeg, Gif, SeparatedTiff (" + needsPrinter + "), RouteGadget, " + dataNeedsNoDevice)]
        [TestCase(PresentationDevice.None, "CoursesAndMap, Descriptions (It is decided to have no presentation device.), PunchCards (It is decided to have no presentation device.)", "Direct (" + needsPrinter + "), File",
                  "Pdf (" + needsDevice + "), Svg (" + needsDevice + "), Png (" + needsDevice + "), Jpeg (" + needsDevice + "), Gif (" + needsDevice + "), SeparatedTiff (" + needsPrinter + "), RouteGadget (" + needsDisplay + "), "
                  + "MapFile, IofXml (" + needsNoMap + "), Gpx (" + needsNoMap + "), Kml (" + needsNoMap + ")")]
        public void EachDeviceTellsWhatGoesWithIt(PresentationDevice device, string contents, string connections, string formats)
        {
            Edit(Recipe.ProcessTonesId);
            Panel.Decide();
            Panel.Find(device).Select();
            Assert.That((Describe(Panel.DestinationTab.Connections), Describe(Panel.FindFormats())), Is.EqualTo((connections, formats)));
            Assert.That(Panel.DestinationTab.Devices.Select(option => option.IsAvailable), Is.All.True);

            Panel.ContentStep.ContentQuestion.IsAsked = Panel.FormatTab.FormatQuestion.IsAsked = true;
            Assert.That(Describe(Panel.ContentStep.Contents), Is.EqualTo(contents));

            static string Describe(IEnumerable<PrintAndExportOption> options) => string.Join(", ", options.Select(option => option.Name.Key!.Split('_')[^1] + (option.IsAvailable ? "" : " (" + UserInterfaceTexts.InEnglish(option.Obstacle) + ")")));
        }

        /// <summary>
        /// All the courses go into one PDF, until the user selects PNG: each course then gets an image of its own, and the step Destination a dot. The list tells with
        /// which formats the courses can go together. They are together again when the user selects PDF.
        /// </summary>
        [Test]
        public async Task EachCourseHasAnImageOfItsOwn()
        {
            ExportFilesTabViewModel files = Panel.DestinationTab.Files;
            Edit(Recipe.ProcessTonesId);
            Panel.Decide();
            Panel.SelectedStep = Step(RecipeStep.Destination);
            files.Select(CoursePdfSettings.PdfFileCreation.SingleFile);
            Assert.That(files.FirstFile, Is.EqualTo(Path.Combine(openEvent.Folder, "GRC.pdf")));

            Panel.SelectedStep = Step(RecipeStep.Format);
            Panel.Find(PrintFormat.Png).Select();
            Assert.That(Panel.Steps.Where(step => step.HasMoved).Select(step => step.Step), Is.EqualTo(new[] { RecipeStep.Destination }));
            Assert.That(files.FileDivisions.Select(division => UserInterfaceTexts.InEnglish(division.Name)), Is.EqualTo(new[] { "One for each course", "All courses in one, when the format is PDF or SVG", "One for each part and variation, when the format is PDF or SVG" }));
            Panel.SelectedStep = Step(RecipeStep.Destination);
            Assert.That((files.FileDivision!.Value, files.FirstFile), Is.EqualTo((CoursePdfSettings.PdfFileCreation.FilePerCourse, Path.Combine(openEvent.Folder, "Course 1.png"))));
            files.FileDivision = files.FileDivisions[1];
            Assert.That(files.FileDivision.Value, Is.EqualTo(CoursePdfSettings.PdfFileCreation.FilePerCourse), "the view does not select a gray one");
            Panel.FormatTab.FormatSettings.ImageResolutionText = "20";
            Panel.HideCommand.Execute(null);
            await Window.RunRecipeCommand.ExecuteAsync(null);
            Assert.That(openEvent.ListWrittenFiles(), Has.Length.GreaterThan(1).And.All.EndsWith(".png"));

            Panel.EditCommand.Execute(null);
            Panel.Find(PrintFormat.Pdf).Select();
            Assert.That(files.FileDivision.Value, Is.EqualTo(CoursePdfSettings.PdfFileCreation.SingleFile));
        }

        /// <summary>
        /// A format that the other choices prevent tells all of what it needs, and formats one below the other with the same reason tell it once, below the last of
        /// them. While the recipe asks the format, the look that it has decided is among the reasons of the formats of pages and of images.
        /// </summary>
        [Test]
        public void FormatsFollowTheOtherChoices()
        {
            const string screened = "The rasterizer is decided: the device.", spotColors = "The colorants are decided: spot colors.";
            Edit(Recipe.ProcessTonesId);
            AssertFormats("Pdf Svg Png Jpeg Gif", ("SeparatedTiff", screened, true));
            Choose(Panel.ColorantsStep, PresentationColorants.SpotColors);
            AssertFormats("Pdf Png Jpeg Gif", ("Svg", spotColors, true), ("SeparatedTiff", spotColors + " " + screened, true));
            Panel.Decide();
            AssertFormats("Pdf Svg Png Jpeg Gif SeparatedTiff");
            Panel.Find(PresentationDevice.Display).Select();
            AssertFormats("Pdf Svg Png Jpeg Gif", ("SeparatedTiff", "Available when the presentation device is a printer.", true));

            Edit(Recipe.ScreenedLaserPrintingId);
            AssertFormats("SeparatedTiff", new[] { "Pdf", "Svg", "Png", "Jpeg", "Gif" }.Select(format => (format, "The rasterizer is decided: NotPurplePen.", format is "Svg" or "Gif")).ToArray());
            Panel.Find(PrintContent.Descriptions).Select();
            AssertFormats("Pdf");
            Panel.Select(PrintContent.Courses, PrintFormat.Gpx);
            AssertFormatsOf("MapFile IofXml Gpx Kml", 7);
            Panel.ContentStep.HasSelectedCourses = true;
            AssertFormatsOf("MapFile Gpx Kml", 7, ("IofXml", "Available when all the courses are included.", true));
            Panel.Select(PrintContent.CoursesAndMap, PrintFormat.MapFile);
            AssertFormatsOf("MapFile", 7, ("IofXml", "Available when the map is not included and all the courses are included.", true), ("Gpx", needsNoMap, false), ("Kml", needsNoMap, true));

            void AssertFormats(string possible, params (string Format, string Reason, bool IsShown)[] others) => AssertFormatsOf(possible, 0, others);

            // Checks the formats of pages and of images, or those of the data, that the user can select, and the others, each with its reason and whether it
            // shows there.
            // first: the place of the first of them.
            void AssertFormatsOf(string possible, int first, params (string Format, string Reason, bool IsShown)[] others)
            {
                TextReference OfFormat(string format) => new TextReference("PrintAndExport_format_" + format);
                PrintAndExportOption[] formats = Panel.FindFormats().Skip(first).Take(6).ToArray();
                Assert.That(formats.Where(option => option.IsAvailable).Select(option => option.Name), Is.EqualTo(possible.Split(' ').Select(OfFormat)));
                Assert.That(formats.Where(option => !option.IsAvailable).Select(option => (option.Name, UserInterfaceTexts.InEnglish(option.Obstacle), option.HasShownObstacle)), Is.EqualTo(others.Select(other => (OfFormat(other.Format), other.Reason, other.IsShown))));
            }
        }

        /// <summary>
        /// The control descriptions and the punch cards go to the printer or into a PDF, on a paper that the user selects. They have no map, so
        /// the map view stays as it was, and the courses and the map then get their look back.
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

            Panel.Find(PrintContent.CoursesAndMap).Select();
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

        /// <summary>A recipe keeps the settings that its route does not take, for the time when the user selects their connection or their format again.</summary>
        [Test]
        public void SettingsStayWhileAnotherConnectionIsSelected()
        {
            Edit(Recipe.ProcessTonesId);
            Panel.Find(DeviceConnection.Direct).Select();
            Panel.DestinationTab.Job.Copies = 3;
            Panel.Find(DeviceConnection.File).Select();
            Assert.That(Panel.DestinationTab.Job.HasChoices, Is.False);
            Panel.Find(PrintFormat.Jpeg).Select();
            Panel.FormatTab.FormatSettings.ImageQuality = 60;
            Panel.FormatTab.FormatSettings.ImageResolutionText = "150";
            Panel.Find(PrintFormat.Png).Select();
            Assert.That((Panel.FormatTab.FormatSettings.ImageQualityQuestion.IsShown, Panel.FormatTab.FormatSettings.ImageResolutionText), Is.EqualTo((false, "150")), "the images have the same resolution");
            Panel.Find(PrintFormat.Jpeg).Select();
            Assert.That((Panel.FormatTab.FormatSettings.ImageQualityQuestion.IsShown, Panel.FormatTab.FormatSettings.ImageQuality), Is.EqualTo((true, 60m)));
            Panel.Find(DeviceConnection.Direct).Select();
            Assert.That(Panel.DestinationTab.Job.Copies, Is.EqualTo(3));
        }

        /// <summary>The bottom row tells who draws the pages or the images and who rasterizes them, and the colors and the samples that the device gets.</summary>
        /// <param name="format">The format.</param>
        /// <param name="content">The content.</param>
        /// <param name="look">The identifier of the preset recipe that has the look, or "display".</param>
        /// <param name="effects">The texts of the bottom row.</param>
        [TestCase(PrintFormat.Raster, PrintContent.CoursesAndMap, "display", "ApplicationDrawsPages DriverRasterizes Rgb")]
        [TestCase(PrintFormat.Raster, PrintContent.CoursesAndMap, "plate-printing", "ApplicationDrawsPages DriverRasterizes PrintInRgb")]
        [TestCase(PrintFormat.Png, PrintContent.CoursesAndMap, "display", "ApplicationDrawsImages Rgb 200×200")]
        [TestCase(PrintFormat.Jpeg, PrintContent.CoursesAndMap, "plate-printing", "ApplicationDrawsImages PrintInRgb 200×200")]
        [TestCase(PrintFormat.Pdf, PrintContent.CoursesAndMap, "display", "ReaderDraws Rgb")]
        [TestCase(PrintFormat.Pdf, PrintContent.CoursesAndMap, "process-tones", "ReaderDraws Cmyk")]
        [TestCase(PrintFormat.Pdf, PrintContent.CoursesAndMap, "plate-printing", "ReaderDraws SpotColors")]
        [TestCase(PrintFormat.Svg, PrintContent.CoursesAndMap, "display", "ReaderDraws Rgb")]
        [TestCase(PrintFormat.Svg, PrintContent.CoursesAndMap, "process-tones", "ReaderDraws CmykAndRgb")]
        [TestCase(PrintFormat.SeparatedTiff, PrintContent.CoursesAndMap, "screened-laser-printing", "ApplicationRasterizesImages Cmyk 600×600")]
        [TestCase(PrintFormat.Kml, PrintContent.Courses, "display", "Data")]
        [TestCase(PrintFormat.Raster, PrintContent.Descriptions, "display", "ApplicationDrawsPages DriverRasterizes PrintInRgb")]
        [TestCase(PrintFormat.Pdf, PrintContent.Descriptions, "process-tones", "ReaderDraws Rgb")]
        public void BottomRowTellsWhatTheRouteDoes(PrintFormat format, PrintContent content, string look, string effects)
        {
            Window.SelectRecipeCommand.Execute(new Recipe { Name = "Evening", Content = content, Look = OpenEvent.FindLook(look), Connection = RecipePanelOptions.ConnectionOf(format), Format = format }.WithDevice());
            Panel.EditCommand.Execute(null);
            Assert.That(string.Join(" ", Panel.Effects.Select(effect => (effect.Key == "PrintAndExport_samples") ? string.Join("×", effect.Arguments) : effect.Key!.Replace("PrintAndExport_effect_", ""))), Is.EqualTo(effects));
        }

        // ===== The parts of the steps =====

        /// <summary>The direct connection has the printer that NotPurplePen has selected, where it can select one, and else tells who asks for it.</summary>
        [Test]
        public async Task DirectConnectionShowsThePrinter()
        {
            Edit(Recipe.ProcessTonesId);
            Ask(RecipeStep.Destination, false);
            PrintJobTabViewModel job = Panel.DestinationTab.Job;
            Panel.Find(DeviceConnection.Direct).Select();
            Assert.That((job.ChangePrinterCommand.CanExecute(null), job.AsksPrinterLater, job.PrinterName, Summary), Is.EqualTo((false, true, "", "PrintAndExport_device_Printer Recipe_directConnection PrintAndExport_oneCopy")));

            openEvent.Printing!.PrintUsingPdf = false;
            Panel.Find(DeviceConnection.File).Select();
            Panel.Find(DeviceConnection.Direct).Select();
            Assert.That((job.ChangePrinterCommand.CanExecute(null), job.AsksPrinterLater, job.PrinterName, Summary), Is.EqualTo((true, false, "Printer 1", "PrintAndExport_device_Printer Printer 1 PrintAndExport_oneCopy")));
            await job.ChangePrinterCommand.ExecuteAsync(null);
            Assert.That((job.PrinterName, Summary), Is.EqualTo(("Printer 2", "PrintAndExport_device_Printer Printer 2 PrintAndExport_oneCopy")));
        }

        // What the list of the steps tells of the step Destination.
        private string Summary => string.Join(" ", Step(RecipeStep.Destination).Summary.Select(text => text.ToString()));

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

        /// <summary>The step Destination tells the prefix of the names, or that there is none, and the name of one file.</summary>
        [Test]
        public void StepTellsTheNamesOfTheFiles()
        {
            openEvent.OpenPanel(PrintAndExportStart.CourseImages);
            AssertNames("PrintAndExport_noPrefix");
            Panel.DestinationTab.Files.FileNamePrefix = "evening";
            AssertNames("evening");
            Panel.DestinationTab.Files.PrefixIsEventFileName = true;
            AssertNames("CreateImageFiles_prefixIsEventFileName_Text");
            openEvent.OpenPanel(PrintAndExportStart.Gpx);
            AssertNames("GRC");

            void AssertNames(string names)
            {
                Assert.That(Step(RecipeStep.Destination).Summary.Last().ToString(), Is.EqualTo(names));
                UserInterfaceTexts.AssertExist(Step(RecipeStep.Destination).Summary);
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
            Window.SelectRecipeCommand.Execute(new Recipe { Name = "Values", Content = PrintContent.CoursesAndMap, PresentationDevice = PresentationDevice.None, Connection = DeviceConnection.File, Format = PrintFormat.MapFile, RouteSettings = new RouteSettings { MapFileFormat = ofMapper } });
            Panel.EditCommand.Execute(null);
            Panel.Name = "Mapper";
            Panel.SaveCommand.Execute(null);
            Assert.That((Programs, Panel.FormatTab.FormatSettings.MapFileFormat!.Format, IsChanged), Is.EqualTo(("OCAD", ofMap, false)));

            Panel.DestinationTab.Files.FileNamePrefix = "p";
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
            object[] parts = typeof(PrintAndExportTabViewModel).Assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(PrintAndExportTabViewModel))).Select(type => Activator.CreateInstance(type)!).ToArray();
            Assert.That(parts, Has.Length.EqualTo(9));
            foreach (object shown in parts.Concat(panel.Steps).Append(panel.ConfirmationStep).Append(panel)) {
                foreach (PropertyInfo property in shown.GetType().GetProperties().Where(property => property.GetIndexParameters().Length == 0))
                    Assert.DoesNotThrow(() => property.GetValue(shown), shown.GetType().Name + "." + property.Name);
            }
        }
    }
}
