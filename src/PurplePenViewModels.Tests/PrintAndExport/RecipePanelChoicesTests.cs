// RecipePanelChoicesTests.cs
//
// Tests of the choices that the steps of the recipe panel have for each content and each destination.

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
    /// Selects the contents and the destinations in the steps of a recipe, and reads the choices that the panel then has.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class RecipePanelChoicesTests : RecipePanelTestBase
    {
        // ===== The content and the destination =====

        /// <summary>
        /// The steps of the page, and of the job and the files, have only the choices that the route takes. The steps of the look, the page and
        /// the route do not concern course data, and those of the look do not concern the control descriptions and the punch cards.
        /// </summary>
        /// <param name="content">The content.</param>
        /// <param name="destination">The destination.</param>
        /// <param name="parts">The parts of the steps that have choices.</param>
        [TestCase(PrintContent.Courses, "printer", "Page Job")]
        [TestCase(PrintContent.Courses, "file:pdf", "Page Files Format")]
        [TestCase(PrintContent.Courses, "file:svg", "Page Files Format")]
        [TestCase(PrintContent.Courses, "file:separated-tiff", "Page Files Format")]
        [TestCase(PrintContent.Courses, "file:image", "Page Files Format")]
        [TestCase(PrintContent.Courses, "file:map-file", "Files Format")]
        [TestCase(PrintContent.Courses, "file:iof-xml", "Files Format")]
        [TestCase(PrintContent.Courses, "file:gpx", "Files Format")]
        [TestCase(PrintContent.Courses, "file:kml", "Files")]
        [TestCase(PrintContent.Courses, "file:route-gadget", "Files Format")]
        [TestCase(PrintContent.Descriptions, "printer", "Page")]
        [TestCase(PrintContent.Descriptions, "file:pdf", "Page Files")]
        [TestCase(PrintContent.PunchCards, "printer", "Page")]
        [TestCase(PrintContent.PunchCards, "file:pdf", "Page Files")]
        public void StepsHaveTheChoicesOfTheRoute(PrintContent content, string destination, string parts)
        {
            Edit((destination == "file:separated-tiff") ? Recipe.ScreenedLaserPrintingId : Recipe.ProcessTonesId);
            Content(content).IsSelected = true;
            Destination(destination).IsSelected = true;
            Assert.That((Panel.Recipe.Content, Panel.Recipe.Destination, Panel.Route.Template.Content), Is.EqualTo((content, destination, content)));

            (string Name, PrintAndExportTabViewModel Part)[] all = { ("Page", Panel.PageTab), ("Job", Panel.JobTab), ("Files", Panel.FilesTab), ("Format", Panel.FormatTab) };
            Assert.That(string.Join(" ", all.Where(part => part.Part.HasChoices).Select(part => part.Name)), Is.EqualTo(parts));
            foreach (RecipeStep step in new[] { RecipeStep.Page, RecipeStep.JobAndFiles })
                Assert.That(Step(step).IsConcerned, Is.EqualTo(((RecipeTabsStepViewModel)Step(step)).Tabs.Any(part => part.HasChoices)), step.ToString());

            bool drawsMap = Panel.Route.Template.DrawsPresentation, isData = Panel.Route.Template.Handoff == PrintHandoff.Data;
            foreach (RecipeStep step in new[] { RecipeStep.Medium, RecipeStep.MapColors, RecipeStep.Colorants, RecipeStep.Rasterizing })
                Assert.That(Step(step).IsConcerned, Is.EqualTo(drawsMap), step.ToString());
            Assert.That(Step(RecipeStep.Route).IsConcerned, Is.EqualTo(!isData));
            Assert.That((Panel.ContentStep.HasMap, Panel.ContentStep.HasMapExchangeChoice, Panel.ContentStep.IsDescriptions, Panel.ContentStep.IsPunchCards), Is.EqualTo((drawsMap, drawsMap, content == PrintContent.Descriptions, content == PrintContent.PunchCards)));
            Assert.That(Panel.Steps.Where(step => step.IsConcerned), Has.All.Matches<RecipeStepViewModel>(step => step.Summary.Count > 0));
        }

        /// <summary>
        /// The control descriptions and the punch cards go to the printer or into a PDF, on a paper that the user selects. They have no map, so
        /// the map view stays as it was, and the courses then get their look back.
        /// </summary>
        [Test]
        public void ContentWithoutTheMapLeavesTheMapViewAsItIs()
        {
            Edit(Recipe.PlatePrintingId);
            Destination("file:image").IsSelected = true;
            Assert.That(Destinations.Count(), Is.EqualTo(10));

            foreach (PrintContent content in new[] { PrintContent.Descriptions, PrintContent.PunchCards }) {
                Content(content).IsSelected = true;
                Assert.That(Destinations.Select(option => option.Name.Key), Is.EqualTo(new[] { "PrintAndExport_destination_Printer", "PrintAndExport_destination_Pdf" }));
                Assert.That(Step(RecipeStep.Destination).HasMoved, Is.True);
                Assert.That((Panel.PageTab.HasPaperChoice, Panel.CreateRequest().Presentation), Is.EqualTo((true, (MapPresentation?)null)));
                Assert.That(Shown.Drawing.Presentation, Is.EqualTo(MapPresentation.PlatePrinting));
            }

            Content(PrintContent.Courses).IsSelected = true;
            Assert.That((Panel.PageTab.HasPaperChoice, Panel.CreateRequest().Presentation), Is.EqualTo((false, MapPresentation.PlatePrinting)));
        }

        /// <summary>The control descriptions and the punch cards have their own settings, which the request gets. The recipe keeps them for its next run.</summary>
        [Test]
        public void DescriptionsAndPunchCardsHaveTheirOwnSettings()
        {
            Edit(Recipe.ProcessTonesId);
            Content(PrintContent.Descriptions).IsSelected = true;
            Assert.That(Panel.ContentStep.IsDescriptionCountEnabled, Is.False);
            Panel.ContentStep.DescriptionLayoutIndex = (int)CorePrintingCountKind.DescriptionCount;
            Assert.That(Panel.ContentStep.IsDescriptionCountEnabled, Is.True);
            Panel.ContentStep.DescriptionCount = 4;
            Panel.ContentStep.DescriptionKindIndex = 3;
            Panel.ContentStep.DescriptionLineSize = 5.5m;
            Panel.ContentStep.DescriptionKindIndex = -1;    // The list has no selected item while the view loads.

            Content(PrintContent.PunchCards).IsSelected = true;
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
            Content(PrintContent.PunchCards).IsSelected = true;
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

        /// <summary>A recipe keeps the settings that its route does not take, for the time when the user selects their destination again.</summary>
        [Test]
        public void SettingsStayWhileAnotherDestinationIsSelected()
        {
            Edit(Recipe.ProcessTonesId);
            Destination("printer").IsSelected = true;
            Panel.JobTab.Copies = 3;
            Destination("file:pdf").IsSelected = true;
            Assert.That(Panel.JobTab.HasChoices, Is.False);
            Destination("printer").IsSelected = true;
            Assert.That(Panel.JobTab.Copies, Is.EqualTo(3));
        }

        /// <summary>The bottom row tells who draws the pages and makes the dots, and the colors and the samples that the destination gets.</summary>
        /// <param name="route">The route.</param>
        /// <param name="content">The content.</param>
        /// <param name="look">The identifier of the preset recipe that has the look, or "display".</param>
        /// <param name="effects">The texts of the bottom row.</param>
        [TestCase("system-raster", PrintContent.Courses, "display", "ApplicationDraws DriverReducesDepth Rgb")]
        [TestCase("system-raster", PrintContent.Courses, "plate-printing", "ApplicationDraws DriverReducesDepth PrintInRgb")]
        [TestCase("image-file", PrintContent.Courses, "display", "ApplicationDraws Rgb 200×200")]
        [TestCase("image-file", PrintContent.Courses, "plate-printing", "ApplicationDraws PrintInRgb 200×200")]
        [TestCase("pdf-file", PrintContent.Courses, "display", "ReaderDraws Rgb")]
        [TestCase("pdf-file", PrintContent.Courses, "process-tones", "ReaderDraws Cmyk")]
        [TestCase("pdf-file", PrintContent.Courses, "plate-printing", "ReaderDraws SpotColors")]
        [TestCase("svg-file", PrintContent.Courses, "display", "ReaderDraws Rgb")]
        [TestCase("svg-file", PrintContent.Courses, "process-tones", "ReaderDraws CmykAndRgb")]
        [TestCase("separated-tiff-file", PrintContent.Courses, "screened-laser-printing", "ApplicationDraws MethodsApply Cmyk 1200×600")]
        [TestCase("kml-file", PrintContent.Courses, "display", "Data")]
        [TestCase("system-raster", PrintContent.Descriptions, "display", "ApplicationDraws DriverReducesDepth PrintInRgb")]
        [TestCase("pdf-file", PrintContent.Descriptions, "process-tones", "ReaderDraws Rgb")]
        public void BottomRowTellsWhatTheRouteDoes(string route, PrintContent content, string look, string effects)
        {
            PrintRoute printRoute = openEvent.CreateRunner().FindRoutes(content).Single(candidate => candidate.Id == route);
            Window.SelectRecipeCommand.Execute(new Recipe { Name = "Evening", Content = content, Look = OpenEvent.FindLook(look), Destination = printRoute.Destination.Id, Route = route });
            Panel.EditCommand.Execute(null);
            Assert.That(string.Join(" ", Panel.Effects.Select(effect => (effect.Key == "PrintAndExport_samples") ? string.Join("×", effect.Arguments) : effect.Key!.Replace("PrintAndExport_effect_", ""))), Is.EqualTo(effects));
        }

        // ===== The parts of the steps =====

        /// <summary>The step of the destination shows the printer that NotPurplePen has selected, where it can select one.</summary>
        [Test]
        public async Task DestinationShowsThePrinter()
        {
            Edit(Recipe.ProcessTonesId);
            Destination("printer").IsSelected = true;
            Assert.That((Panel.DestinationTab.ChangePrinterCommand.CanExecute(null), Panel.DestinationTab.AsksPrinterLater), Is.EqualTo((false, true)));

            openEvent.Printing!.PrintUsingPdf = false;
            Destination("file:pdf").IsSelected = true;
            Destination("printer").IsSelected = true;
            Assert.That((Panel.DestinationTab.ChangePrinterCommand.CanExecute(null), Panel.DestinationTab.AsksPrinterLater), Is.EqualTo((true, false)));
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

        /// <summary>The files show the whole path of their folder, and whether the export makes the folder.</summary>
        [Test]
        public void FilesShowThePathOfTheirFolder()
        {
            openEvent.OpenPanel(PrintAndExportStart.CoursePdf);
            Assert.That(Panel.FilesTab.FolderPath, Is.EqualTo(new TextReference("PrintAndExport_folderPath", openEvent.Folder)));

            List<string?> changes = new List<string?>();
            Panel.FilesTab.PropertyChanged += (sender, change) => changes.Add(change.PropertyName);
            Panel.FilesTab.Subfolder = " ../maps ";
            Assert.That(changes, Does.Contain(nameof(Panel.FilesTab.FolderPath)));
            string folder = Path.Combine(Path.GetDirectoryName(openEvent.Folder)!, "maps");
            Assert.That(Panel.FilesTab.FolderPath, Is.EqualTo(new TextReference("PrintAndExport_newFolderPath", folder)));
            Assert.That(Panel.FilesTab.Summary.Skip(1).Select(text => text.ToString()), Is.EqualTo(new[] { "PrintAndExport_eventFileFolder", "../maps" }));

            Panel.FilesTab.HasEventSubfolder = true;
            Assert.That(Panel.FilesTab.FolderPath, Is.EqualTo(new TextReference("PrintAndExport_newFolderPath", Path.Combine(folder, "GRC"))));

            Panel.FilesTab.IsOtherFolder = true;
            Assert.That(Panel.FilesTab.Summary.Last().ToString(), Is.EqualTo(Path.Combine(openEvent.Folder, "../maps", "GRC")));
            Panel.FilesTab.OtherFolder = "";
            Assert.That(Panel.FilesTab.FolderPath, Is.EqualTo(TextReference.Literal("")));
        }

        /// <summary>A resolution that is no number gives the default resolution.</summary>
        [Test]
        public void ResolutionThatIsNoNumberIsTheDefault()
        {
            openEvent.OpenPanel(PrintAndExportStart.CourseImages);
            Panel.FormatTab.ImageResolutionText = "72.5";
            Assert.That(Panel.CreateRequest().RouteSettings.ImageResolution, Is.EqualTo(72.5F));
            foreach (string text in new[] { "", "many", "0", "-5" }) {
                Panel.FormatTab.ImageResolutionText = text;
                Assert.That(Panel.CreateRequest().RouteSettings.ImageResolution, Is.EqualTo(200F), text);
            }
        }

        /// <summary>
        /// The map files are of the program of the map. A recipe with a format of another program makes them in the format of the map, and keeps its
        /// own format when the user saves another change.
        /// </summary>
        [Test]
        public void MapFilesAreOfTheProgramOfTheMap()
        {
            MapFileFormat ofMapper = new MapFileFormat(MapFileFormatKind.OpenMapper, OpenMapperSubKind.OMap, 9), ofMap = openEvent.Controller.MapDisplay.MapVersion;
            Window.SelectRecipeCommand.Execute(new Recipe { Name = "Values", Destination = "file:map-file", Route = "map-file", RouteSettings = new RouteSettings { MapFileFormat = ofMapper } });
            Panel.EditCommand.Execute(null);
            Panel.Name = "Mapper";
            Panel.SaveCommand.Execute(null);
            Assert.That((Programs, Panel.FormatTab.MapFileFormat!.Format, IsChanged), Is.EqualTo(("OCAD", ofMap, false)));

            Panel.FilesTab.FileNamePrefix = "p";
            Panel.SaveCommand.Execute(null);
            Assert.That((Saved("user:Mapper").RouteSettings.MapFileFormat, Saved("user:Mapper").RouteSettings.FileNamePrefix), Is.EqualTo(((MapFileFormat?)ofMapper, "p")));

            openEvent.Controller.ChangeMapFile(MapType.OCAD, Path.Combine(OpenEvent.FindSources(), "TestFiles", "findpurple", "isom_blank.omap"), 10000, 0);
            Window.UpdateStateOnIdle();
            Assert.That((Programs, Panel.FormatTab.MapFileFormat!.Format, IsChanged), Is.EqualTo(("OpenMapper", ofMapper, false)));
        }

        // The programs of the formats of the map files.
        private string Programs => string.Join(" ", Panel.FormatTab.MapFileFormats.Select(format => format.Format.kind).Distinct());

        /// <summary>The designer shows the panel, each step and each part of a step without an event.</summary>
        [Test]
        public void DesignerShowsEachPart()
        {
            RecipePanelViewModel panel = new RecipePanelViewModel();
            object[] parts = panel.Steps.OfType<RecipeTabsStepViewModel>().SelectMany(step => step.Tabs).Select(part => Activator.CreateInstance(part.GetType())!).ToArray();
            Assert.That(parts, Has.Length.EqualTo(6));
            foreach (object shown in parts.Concat(panel.Steps).Append(panel.ConfirmationStep).Append(panel)) {
                foreach (PropertyInfo property in shown.GetType().GetProperties().Where(property => property.GetIndexParameters().Length == 0))
                    Assert.DoesNotThrow(() => property.GetValue(shown), shown.GetType().Name + "." + property.Name);
            }
        }
    }
}
