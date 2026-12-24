// PrintAndExportDialogPresetTests.cs
//
// Tests of the presets in the print and export dialog: how the user saves, changes, runs and deletes them.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Tests the presets on an event that is open in the main window's view model. A stand-in dialog service answers the dialogs
    /// that the dialog opens.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class PrintAndExportDialogPresetTests
    {
        // A presentation of the user, which the PDF, the SVG and the printer take.
        private static readonly MapPresentation eveningMap = MapPresentation.ProcessTones with { Id = null, Name = "Evening map" };

        private OpenEvent openEvent = null!;
        private PrintAndExportEventChoices eventChoices = null!;

        /// <summary>Opens the event.</summary>
        [OneTimeSetUp]
        public async Task OpenTheEvent()
        {
            openEvent = await OpenEvent.OpenAsync();
        }

        /// <summary>Closes the event.</summary>
        [OneTimeTearDown]
        public void CloseTheEvent()
        {
            openEvent.Dispose();
        }

        /// <summary>Forgets what the other tests chose, wrote and asked, and shows a presentation that each route but that of the TIFF can draw.</summary>
        [SetUp]
        public void Initialize()
        {
            openEvent.DeleteWrittenFiles();
            openEvent.RestartUserSettings();
            openEvent.Messages.Clear();
            openEvent.Answer = null;
            openEvent.Printing = new StandInPrinting(printUsingPdf: true);
            openEvent.Show(MapPresentation.ProcessTones);
            openEvent.Controller.SetMapColorIdentification(MapColorIdentification.None);
            eventChoices = new PrintAndExportEventChoices(openEvent.Controller.GetEventDB());
        }

        // ===== Saving =====

        /// <summary>
        /// A preset that is saved, and read again after a restart, gives the class of the route the settings that the choices gave
        /// from which it was saved, with the presentation that the map view showed then.
        /// </summary>
        /// <param name="route">The route.</param>
        [TestCaseSource(typeof(RouteCase), nameof(RouteCase.All))]
        public async Task PresetGivesTheSettingsOfItsChoices(RouteCase route)
        {
            DialogChoices choices = new DialogChoices(openEvent, "files", Id<Course>.None, openEvent.FindCourse("Course 1"), openEvent.FindCourse("Relay")) { HasMapExchangesOnOneMap = true };
            PrintAndExportDialogViewModel dialog = route.OpenDialog(openEvent, choices);
            await SaveAsPresetAsync(dialog, "Saved");
            string settings = route.DescribeSettings(openEvent, choices);
            Assert.That(DescribeClassSettings(dialog), Is.EqualTo(settings), "the dialog has the preset with the same choices");

            Restart();
            openEvent.Show(MapPresentation.ProcessTones with { Colorants = PresentationColorants.Rgb });
            dialog = OpenDialog(null);
            dialog.SelectContent(route.Start.Content);
            FindPreset(dialog, "Saved").IsSelected = true;
            RouteCase.SelectCoursesAndFileName(dialog, choices);
            Assert.That(DescribeClassSettings(dialog), Is.EqualTo(settings));
            Assert.That(FindPreset(dialog, "Saved").IsChanged, Is.False);
        }

        /// <summary>The user saves outputs one after another into a preset, which exports the courses of another run with one choice.</summary>
        [Test]
        public async Task PresetExportsAllItsOutputs()
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.CourseImages);
            dialog.FormatTab.ImageResolutionText = "40";
            dialog.FilesTab.Subfolder = "web";
            await SaveAsPresetAsync(dialog, "Race day");
            dialog.SelectDestination(PrintDestination.OfFiles(PrintFormat.IofXml));
            await AddToPresetAsync(dialog, "Race day");
            Assert.That(dialog.Outputs.Select(output => output.Route.Id), Is.EqualTo(new[] { "image-file", "iof-xml-file" }));
            Assert.That(dialog.Route.Id, Is.EqualTo("iof-xml-file"), "the tabs show the output that the user added");

            Restart();
            dialog = OpenDialog(PrintAndExportStart.CoursePdf);
            FindPreset(dialog, "Race day").IsSelected = true;
            dialog.ContentTab.SelectCourses(new[] { openEvent.FindCourse("Course 1") }, new Dictionary<Id<Course>, VariationChoices>());
            Assert.That(dialog.RunName, Is.EqualTo(new TextReference("PrintAndExport_nameOf", new TextReference("PrintAndExport_exportButton"), TextReference.Literal("Race day"))));
            Assert.That(await RunAsync(dialog), Is.True);
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] { "GRC.xml", "web/Course 1.png" }));

            dialog = OpenDialog(null);
            Assert.That(FindPreset(dialog, "Race day").IsSelected, Is.True, "the last run was that of the preset");
            Assert.That(dialog.Courses.CourseIds, Is.EqualTo(new[] { openEvent.FindCourse("Course 1") }));
            Assert.That(OpenDialog(PrintAndExportStart.CourseImages).FormatTab.ImageResolutionText, Is.EqualTo("200"), "the preset leaves the last choices of the route");
        }

        /// <summary>The user gives a new preset a name that no preset has.</summary>
        [Test]
        public async Task NewPresetHasANameOfItsOwn()
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.DescriptionPdf);
            SavePresetDialogViewModel? shown = null;
            openEvent.Answer = question => {
                shown = (SavePresetDialogViewModel)question;
                return Task.FromResult(false);
            };
            await dialog.DestinationTab.SaveAsPresetCommand.ExecuteAsync(null);
            Assert.That((shown!.HasPresets, shown.CanSave), Is.EqualTo((false, false)));
            Assert.That(dialog.DestinationTab.Presets, Is.Empty, "the user cancelled");

            await SaveAsPresetAsync(dialog, " Descriptions ");
            dialog = OpenDialog(PrintAndExportStart.CoursePdf);
            openEvent.Answer = question => {
                shown = (SavePresetDialogViewModel)question;
                return Task.FromResult(false);
            };
            await dialog.DestinationTab.SaveAsPresetCommand.ExecuteAsync(null);
            Assert.That(shown.PresetNames.Select(name => name.ToString()), Is.EqualTo(new[] { MiscText.PublishingPresetName }), "the presets of the content");
            foreach ((string name, bool canSave) in new[] { ("", false), ("  ", false), ("descriptions", false), ("Descriptions ", false), ("Maps", true) }) {
                shown.Name = name;
                Assert.That(shown.CanSave, Is.EqualTo(canSave), name);
            }
            shown.Name = "";
            shown.IsNew = false;
            Assert.That(shown.CanSave, Is.True);
        }

        // ===== Changing =====

        /// <summary>A change is for the runs of the dialog until the user saves it, and marks the preset.</summary>
        [Test]
        public async Task ChangeStaysOnlyWhenTheUserSavesIt()
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.CoursePdf);
            await SaveAsPresetAsync(dialog, "Maps");
            Assert.That(dialog.DestinationTab.SavePresetChangesCommand.CanExecute(null), Is.False);

            dialog.FilesTab.FileNamePrefix = "p";
            Assert.That(FindPreset(dialog, "Maps").IsChanged, Is.True);
            Assert.That(dialog.DestinationTab.Summary.Select(text => text.ToString()), Is.EqualTo(new[] { "Maps", "PrintAndExport_presetIsChanged" }));
            dialog.FilesTab.FileNamePrefix = "";
            Assert.That(FindPreset(dialog, "Maps").IsChanged, Is.False);

            dialog.FilesTab.FileNamePrefix = "p";
            dialog.ContentTab.SelectCourses(new[] { openEvent.FindCourse("Course 1") }, new Dictionary<Id<Course>, VariationChoices>());
            dialog.SelectDestination(PrintDestination.OfFiles(PrintFormat.Svg));
            FindPreset(dialog, "Maps").IsSelected = true;
            Assert.That(dialog.FilesTab.FileNamePrefix, Is.EqualTo("p"), "the preset keeps the change while the user tries another destination");
            Assert.That(await RunAsync(dialog), Is.True);
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] { "p-Course 1.pdf" }));

            dialog = OpenDialog(null);
            Assert.That((FindPreset(dialog, "Maps").IsSelected, dialog.FilesTab.FileNamePrefix), Is.EqualTo((true, "")));

            dialog.FilesTab.FileNamePrefix = "q";
            dialog.DestinationTab.SavePresetChangesCommand.Execute(null);
            Assert.That((FindPreset(dialog, "Maps").IsChanged, dialog.FilesTab.FileNamePrefix), Is.EqualTo((false, "q")));
            Restart();
            dialog = OpenDialog(null);
            FindPreset(dialog, "Maps").IsSelected = true;
            Assert.That(dialog.FilesTab.FileNamePrefix, Is.EqualTo("q"));
        }

        /// <summary>A setting that the open event cannot take stays in the preset when the user saves another change.</summary>
        [Test]
        public void SettingThatTheEventCannotTakeStaysInThePreset()
        {
            MapFileFormat mapper = new MapFileFormat(MapFileFormatKind.OpenMapper, OpenMapperSubKind.OMap, 9);
            WritePreset("Mapper", "map-file", new RouteSettings { MapFileFormat = mapper, FileNamePrefix = "" });
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.CoursePdf);
            FindPreset(dialog, "Mapper").IsSelected = true;
            Assert.That(dialog.Settings.MapFileFormat, Is.EqualTo(openEvent.Controller.MapDisplay.MapVersion));
            Assert.That(FindPreset(dialog, "Mapper").IsChanged, Is.False);

            dialog.FilesTab.FileNamePrefix = "p";
            dialog.DestinationTab.SavePresetChangesCommand.Execute(null);
            RouteSettings saved = FindPreset(dialog, "Mapper").Preset.Outputs.Single().Settings;
            Assert.That((saved.MapFileFormat, saved.FileNamePrefix), Is.EqualTo(((MapFileFormat?)mapper, "p")));
            Assert.That(saved.WaypointPrefix, Is.Null);
        }

        /// <summary>A preset that the user saves by another name takes the changes with it.</summary>
        [Test]
        public async Task ChangesGoToTheNewPreset()
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.IofXml);
            await SaveAsPresetAsync(dialog, "First");
            dialog.FilesTab.Subfolder = "xml";
            dialog.FilesTab.FileName = "results";
            await SaveAsPresetAsync(dialog, "Second");

            Assert.That((FindPreset(dialog, "Second").IsSelected, dialog.FilesTab.Subfolder, dialog.FilesTab.FileName), Is.EqualTo((true, "xml", "results")));
            Assert.That(FindPreset(dialog, "Second").Preset.Outputs.Single().Settings.FileName, Is.Null, "the name of the file belongs to the event");
            FindPreset(dialog, "First").IsSelected = true;
            Assert.That((dialog.FilesTab.Subfolder, FindPreset(dialog, "First").IsChanged), Is.EqualTo(("", false)));
        }

        /// <summary>
        /// The user selects the output that the tabs show, and takes it out of the preset. That is a change as the others. Each output has the
        /// presentation that the map view showed when the user added it.
        /// </summary>
        [Test]
        public async Task TabsShowOneOutputWhichTheUserCanRemove()
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.CoursePdf);
            await SaveAsPresetAsync(dialog, "Maps");
            Assert.That(FindPreset(dialog, "Maps").Outputs, Is.Empty, "there is nothing to select");
            Assert.That(dialog.DestinationTab.RemoveOutputCommand.CanExecute(null), Is.False);
            openEvent.Show(MapPresentation.Display);
            dialog = OpenDialog(PrintAndExportStart.CourseSvg);
            await AddToPresetAsync(dialog, "Maps");

            IReadOnlyList<PrintAndExportOption> outputs = FindPreset(dialog, "Maps").Outputs;
            Assert.That(outputs.Select(output => output.Name.ToString()), Is.EqualTo(new[] {
                "PrintAndExport_destination_Pdf · Presentation_process-tones · PrintAndExport_eventFileFolder", "PrintAndExport_destination_Svg · Presentation_display · PrintAndExport_eventFileFolder",
            }));
            Assert.That(outputs.Select(output => output.IsSelected), Is.EqualTo(new[] { false, true }));
            outputs[0].IsSelected = true;
            Assert.That((dialog.Route.Id, dialog.ContentTab.PresentationName.Key), Is.EqualTo(("pdf-file", "Presentation_process-tones")));
            Assert.That(FindPreset(dialog, "Maps").Outputs, Is.SameAs(outputs), "the buttons stay while the user clicks them");
            Assert.That(dialog.PreviewCommand.CanExecute(null), Is.True);
            dialog.FilesTab.Subfolder = "maps";
            Assert.That(FindPreset(dialog, "Maps").Outputs[0].Name.ToString(), Does.EndWith(" · maps"));

            dialog.DestinationTab.RemoveOutputCommand.Execute(null);
            Assert.That(dialog.Outputs.Select(output => output.Route.Id), Is.EqualTo(new[] { "svg-file" }));
            Assert.That((dialog.Route.Id, FindPreset(dialog, "Maps").IsChanged, FindPreset(dialog, "Maps").HasOutputs), Is.EqualTo(("svg-file", true, false)));
            Assert.That(FindPreset(dialog, "Maps").OutputNames.ToString(), Is.EqualTo("PrintAndExport_destination_Svg"));
            Assert.That(ReadPreset("Maps").Outputs, Has.Count.EqualTo(2));
            dialog.DestinationTab.SavePresetChangesCommand.Execute(null);
            Assert.That(ReadPreset("Maps").Outputs.Select(output => (output.Route, output.Presentation)), Is.EqualTo(new[] { ("svg-file", MapPresentation.Display.Key) }));
        }

        /// <summary>The names of the outputs of a preset follow the changes of the user.</summary>
        [Test]
        public async Task NamesOfTheOutputsFollowTheChanges()
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.CourseImages);
            await SaveAsPresetAsync(dialog, "Web");
            PresetOption web = FindPreset(dialog, "Web");
            List<string> names = new List<string> { web.OutputNames.ToString() };
            web.PropertyChanged += (sender, e) => {
                if (e.PropertyName == nameof(PresetOption.OutputNames))
                    names.Add(web.OutputNames.ToString());
            };
            dialog.FormatTab.ImageFormat = dialog.FormatTab.ImageFormats.Single(format => format.Kind == BitmapCreationSettings.BitmapKind.Jpeg);
            Assert.That((names.First(), names.Last(), web.IsChanged), Is.EqualTo(("PNG", "JPEG", true)));
        }

        /// <summary>Two presets whose outputs have the same names keep their own outputs.</summary>
        [Test]
        public async Task PresetsWithTheSameNamesOfOutputsAreApart()
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.CoursePdf);
            foreach (string name in new[] { "A", "B" }) {
                dialog.SelectDestination(PrintDestination.OfFiles(PrintFormat.Pdf));
                dialog.FilesTab.FileNamePrefix = name;
                await SaveAsPresetAsync(dialog, name);
                dialog.SelectDestination(PrintDestination.OfFiles(PrintFormat.Svg));
                dialog.FilesTab.FileNamePrefix = name;
                await AddToPresetAsync(dialog, name);
            }

            foreach (string name in new[] { "A", "B" }) {
                FindPreset(dialog, name).IsSelected = true;
                FindPreset(dialog, name).Outputs[0].IsSelected = true;
                Assert.That((dialog.Route.Id, dialog.FilesTab.FileNamePrefix, FindPreset(dialog, name).IsSelected), Is.EqualTo(("pdf-file", name, true)));
            }
        }

        // ===== The preset of the application =====

        /// <summary>
        /// The command that publishes the courses opens the dialog with its preset, whatever the map view shows. The preset gives a JPEG file of
        /// each course and of all the controls in the target folder, and a PDF file of each in a folder of the event, each with its presentation.
        /// </summary>
        [Test]
        public async Task PublishingGivesItsSettingsToTheClasses()
        {
            openEvent.Show(MapPresentation.ScreenedLaserPrinting);
            List<string> settings = new List<string>();
            CourseSelection? courses = null;
            openEvent.Answer = shown => {
                PrintAndExportDialogViewModel dialog = (PrintAndExportDialogViewModel)shown;
                Assert.That((FindPreset(dialog, null).IsSelected, FindPreset(dialog, null).IsChanged), Is.EqualTo((true, false)));
                courses = dialog.Courses;
                foreach (PrintAndExportOption output in FindPreset(dialog, null).Outputs) {
                    output.IsSelected = true;
                    settings.Add(DescribeClassSettings(dialog));
                }
                return Task.FromResult(false);
            };
            await openEvent.ViewModel.PrintAndExportCommand.ExecuteAsync(PrintAndExportStart.Publish);

            Assert.That(courses!.CourseIds, Is.EqualTo(CourseSelection.AllOf(openEvent.Controller.GetEventDB(), hasAllControls: true).CourseIds));
            string targetFolder = Path.Combine(Path.GetDirectoryName(openEvent.Folder)!, "Print", "System");
            BitmapCreationSettings images = new BitmapCreationSettings {
                CourseIds = courses.CourseIds, VariationChoicesPerCourse = courses.VariationChoicesPerCourse, ExportedBitmapKind = BitmapCreationSettings.BitmapKind.Jpeg, Dpi = 600,
                Presentation = MapPresentation.PlatePrinting, PageChoices = new CoursePageChoices { TurnsWidePage = true }, Quality = 95, outputDirectory = targetFolder, filePrefix = "",
            };
            CoursePdfSettings pdf = new CoursePdfSettings {
                CourseIds = courses.CourseIds, VariationChoicesPerCourse = courses.VariationChoicesPerCourse, Presentation = MapPresentation.ProcessTones,
                outputDirectory = Path.Combine(targetFolder, "GRC"), filePrefix = "",
            };
            Assert.That(settings, Is.EqualTo(new[] { SettingsDescription.Of(images), SettingsDescription.Of(pdf) }));
        }

        /// <summary>
        /// Publishing writes the files that the command wrote when it had a dialog of its own: the images in the folder Print/System beside
        /// the folder of the event, and the PDF files in a folder there that has the name of the event.
        /// </summary>
        [Test]
        public async Task PublishingWritesItsFilesToTheirFolders()
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.Publish);
            Assert.That(dialog.FormatTab.ImageResolutionText, Is.EqualTo("600"));
            dialog.FormatTab.ImageResolutionText = "40";
            dialog.ContentTab.SelectCourses(new[] { Id<Course>.None, openEvent.FindCourse("Course 1"), openEvent.FindCourse("Exchg") }, new Dictionary<Id<Course>, VariationChoices>());
            Assert.That(await RunAsync(dialog), Is.True);
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] {
                "../Print/System/All controls.jpg", "../Print/System/Course 1.jpg", "../Print/System/Exchg-1.jpg", "../Print/System/Exchg-2.jpg",
                "../Print/System/GRC/All controls.pdf", "../Print/System/GRC/Course 1.pdf", "../Print/System/GRC/Exchg.pdf",
            }));
        }

        // ===== The presentations =====

        /// <summary>
        /// Two outputs of a preset can have the same presentation, one of the user, which they name. The preset is read again after a restart
        /// and runs with it, while the map view shows another one.
        /// </summary>
        [Test]
        public async Task OutputsCanHaveTheSamePresentation()
        {
            OpenEvent.Save(eveningMap);
            openEvent.Show(eveningMap);
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.CoursePdf);
            await SaveAsPresetAsync(dialog, "Evening");
            dialog.SelectDestination(PrintDestination.OfFiles(PrintFormat.Svg));
            await AddToPresetAsync(dialog, "Evening");
            UserSettings.Current.Save();

            Restart();
            Assert.That(ReadPreset("Evening").Outputs.Select(output => output.Presentation), Is.EqualTo(new[] { "user:Evening map", "user:Evening map" }));
            openEvent.Show(MapPresentation.PlatePrinting);
            dialog = OpenDialog(null);
            FindPreset(dialog, "Evening").IsSelected = true;
            Assert.That(dialog.Outputs.Select(output => output.Presentation), Is.EqualTo(new[] { eveningMap, eveningMap }));
            dialog.ContentTab.SelectCourses(new[] { openEvent.FindCourse("Exchg") }, new Dictionary<Id<Course>, VariationChoices>());
            Assert.That(await RunAsync(dialog), Is.True);
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] { "Exchg.pdf", "Exchg.svg" }));
        }

        /// <summary>A preset names a presentation that is saved, so the user saves the changes that the map view shows before a preset.</summary>
        [Test]
        public void PresetNeedsASavedPresentation()
        {
            openEvent.Show(MapPresentation.ProcessTones with { HasControlDescriptions = false });
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.CoursePdf);
            Assert.That((dialog.DestinationTab.HasSavedPresentation, dialog.DestinationTab.SaveAsPresetCommand.CanExecute(null)), Is.EqualTo((false, false)));
            Assert.That(dialog.RunCommand.CanExecute(null), Is.True, "the export takes the changes");

            dialog.SelectDestination(PrintDestination.OfFiles(PrintFormat.IofXml));
            Assert.That(dialog.DestinationTab.SaveAsPresetCommand.CanExecute(null), Is.True, "the route draws no presentation");
        }

        /// <summary>
        /// A preset whose presentation there is no longer, or whose route cannot draw it any more, tells why the user cannot select it. The
        /// command that opens the dialog with such a preset opens the destinations.
        /// </summary>
        [Test]
        public void PresetTellsWhyItsPresentationCannotBeMade()
        {
            WritePreset("Lost", "pdf-file", new RouteSettings(), eveningMap);
            OpenEvent.Save(MapPresentation.ProcessTones with { Rasterizer = PresentationRasterizer.NotPurplePen });

            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.Publish);
            Assert.That(FindPreset(dialog, "Lost").Obstacle, Is.EqualTo(new TextReference("PrintAndExport_nameOf", new TextReference("PrintAndExport_destination_Pdf"), string.Format(MiscText.PresentationIsMissing, "Evening map"))));
            Assert.That(FindPreset(dialog, null).Obstacle, Is.EqualTo(new TextReference("PrintAndExport_nameOf", new TextReference("PrintAndExport_destination_Pdf"), MiscText.RouteTakesNoReducedPresentation)));
            Assert.That(dialog.DestinationTab.Presets.Select(preset => preset.IsAvailable), Is.All.False);
            Assert.That((dialog.DestinationTab.HasPreset, dialog.SelectedTab), Is.EqualTo((false, dialog.DestinationTab)));
        }

        /// <summary>
        /// An output of a preset whose presentation is in IOF colors does not start without the answers for the map colors. The dialog names
        /// it, and the user can select the preset, whose other output has no obstacle.
        /// </summary>
        [Test]
        public async Task OutputInIofColorsNeedsTheAnswersOfTheMapColors()
        {
            MapPresentation inIofColors = eveningMap with { MapColors = PresentationMapColors.IofColors };
            OpenEvent.Save(inIofColors);
            openEvent.Show(inIofColors);
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.CoursePdf);
            await SaveAsPresetAsync(dialog, "Race day");
            openEvent.Show(MapPresentation.ProcessTones);
            dialog = OpenDialog(PrintAndExportStart.CourseSvg);
            await AddToPresetAsync(dialog, "Race day");
            dialog.ContentTab.SelectCourses(new[] { openEvent.FindCourse("Course 1") }, new Dictionary<Id<Course>, VariationChoices>());
            dialog.Update();

            string message = string.Format(MiscText.MapColorsAreNotIdentified, openEvent.Controller.GetMapColorsToIdentify().Count);
            Assert.That(FindPreset(dialog, "Race day").IsAvailable, Is.True);
            Assert.That(dialog.Findings, Is.EqualTo(new[] {
                new OutputFinding(new TextReference("PrintAndExport_nameOf", new TextReference("PrintAndExport_destination_Pdf"), message), IsObstacle: true, IsOfMapColorIdentification: true),
            }));
            Assert.That(dialog.RunCommand.CanExecute(null), Is.False);

            // The core runs the other output.
            IReadOnlyList<PrintAndExportResult> results = await openEvent.CreateRunner().RunAsync(dialog.Outputs.Select(output => output.CreateRequest(dialog.Courses)).ToArray());
            Assert.That(results.Select(result => (result.Status, result.Error?.Message)), Is.EqualTo(new[] { (PrintAndExportStatus.Failed, message), (PrintAndExportStatus.Completed, null) }));
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] { "Course 1.svg" }));

            openEvent.DeleteWrittenFiles();
            openEvent.IdentifyMapColors();
            dialog.Update();
            Assert.That(dialog.Findings, Is.Empty);
            Assert.That(await RunAsync(dialog), Is.True);
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] { "Course 1.pdf", "Course 1.svg" }));
        }

        /// <summary>The presets and the last choices of an earlier version, which had the settings of the presentations, are not read.</summary>
        [Test]
        public void PresetsOfAnEarlierVersionDoNotShow()
        {
            const string use = "{ \"Content\": \"courses\", \"ContentSettings\": { \"BaseMap\": false }, \"Destination\": \"file:svg\", \"Route\": \"svg-file\", \"Settings\": { \"ColorModel\": \"cmyk\", \"CropLargePrintArea\": true } }";
            UserSettings.Current.Save();
            string file = Path.Combine(openEvent.Folder, "settings.json");
            JsonNode settings = JsonNode.Parse(File.ReadAllText(file))!;
            settings["PrintAndExportPresets"] = JsonNode.Parse("[ { \"Name\": \"Old\", \"Outputs\": [ " + use + " ] } ]");
            settings["PrintAndExport"] = JsonNode.Parse("{ \"Uses\": [ " + use + " ], \"LastPreset\": \"user:Old\" }");
            File.WriteAllText(file, settings.ToJsonString());

            Restart();
            PrintAndExportDialogViewModel dialog = OpenDialog(null);
            Assert.That(dialog.DestinationTab.Presets.Select(option => option.Preset.Key), Is.EqualTo(new[] { "application:publish" }));
            Assert.That((dialog.DestinationTab.HasPreset, dialog.Route.Destination.Id), Is.EqualTo((false, "printer")));
        }

        // ===== Deleting =====

        /// <summary>A preset of the user goes after a question, and the dialog selects the destination of the output that the tabs showed.</summary>
        [Test]
        public async Task DeletingAsksAndTakesThePresetAway()
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.CourseSvg);
            Assert.That(dialog.DestinationTab.DeletePresetCommand.CanExecute(null), Is.False);
            await SaveAsPresetAsync(dialog, "Maps");
            Assert.That(dialog.DestinationTab.DeletePresetName.Key, Is.EqualTo("PrintAndExport_deletePresetButton"));

            await DeletePresetAsync(dialog, MessageBoxButton.No);
            Assert.That(openEvent.Messages, Is.EqualTo(new[] { string.Format(MiscText.DeletePresetQuestion, "Maps") }));
            Assert.That(FindPreset(dialog, "Maps").IsSelected, Is.True);

            await DeletePresetAsync(dialog, MessageBoxButton.Yes);
            Assert.That(dialog.DestinationTab.Presets.Select(option => option.Preset.Name), Does.Not.Contain("Maps"));
            Assert.That((dialog.DestinationTab.HasPreset, dialog.Route.Id), Is.EqualTo((false, "svg-file")));
            Assert.That(dialog.DestinationTab.PageFiles[1].IsSelected, Is.True);
            Restart();
            Assert.That(OpenDialog(null).DestinationTab.Presets.Select(option => option.Preset.Name), Does.Not.Contain("Maps"));
        }

        /// <summary>The preset of the application changes as the others, and the user can restore it but not delete it.</summary>
        [Test]
        public async Task PresetOfTheApplicationIsRestored()
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.Publish);
            Assert.That(dialog.DestinationTab.DeletePresetName.Key, Is.EqualTo("PrintAndExport_restorePresetButton"));
            Assert.That(dialog.DestinationTab.DeletePresetCommand.CanExecute(null), Is.False);

            dialog.FilesTab.Subfolder = "maps";
            dialog.DestinationTab.SavePresetChangesCommand.Execute(null);
            RouteSettings saved = FindPreset(dialog, null).Preset.Outputs[0].Settings;
            Assert.That((saved.Subfolder, saved.FileNamePrefix, saved.WorldFile, saved.SvgBitmaps), Is.EqualTo(("maps", "", false, (SvgBitmapHandling?)null)), "the preset has each setting of its route");
            Restart();
            dialog = OpenDialog(PrintAndExportStart.Publish);
            Assert.That(dialog.FilesTab.Subfolder, Is.EqualTo("maps"));

            await DeletePresetAsync(dialog, MessageBoxButton.Yes);
            Assert.That(openEvent.Messages, Is.EqualTo(new[] { MiscText.RestorePresetQuestion }));
            Assert.That((dialog.DestinationTab.HasPreset, dialog.FilesTab.Subfolder), Is.EqualTo((true, Path.Combine("..", "Print", "System"))));
            Assert.That(dialog.DestinationTab.DeletePresetCommand.CanExecute(null), Is.False);
        }

        // ===== The courses =====

        /// <summary>The courses go with the user from a destination to another one, and each preset has its own choice of all the controls.</summary>
        [Test]
        public async Task CoursesGoWithTheUserAndAllControlsBelongToThePreset()
        {
            Id<Course> course = openEvent.FindCourse("Course 1");
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.CoursePdf);
            dialog.ContentTab.SelectCourses(new[] { Id<Course>.None, course }, new Dictionary<Id<Course>, VariationChoices>());
            await SaveAsPresetAsync(dialog, "With all controls");
            Assert.That(dialog.Courses.CourseIds, Is.EqualTo(new[] { Id<Course>.None, course }));

            Restart();
            dialog = OpenDialog(PrintAndExportStart.CoursePdf);
            Assert.That(dialog.Courses.HasAllControls, Is.False);
            dialog.ContentTab.SelectCourses(new[] { course }, new Dictionary<Id<Course>, VariationChoices>());
            FindPreset(dialog, "With all controls").IsSelected = true;
            Assert.That(dialog.Courses.CourseIds, Is.EqualTo(new[] { Id<Course>.None, course }));

            Id<Course> otherCourse = openEvent.FindCourse("Course 2");
            dialog.ContentTab.SelectCourses(new[] { Id<Course>.None, otherCourse }, new Dictionary<Id<Course>, VariationChoices>());
            dialog.SelectDestination(PrintDestination.OfFiles(PrintFormat.Svg));
            Assert.That(dialog.Courses.CourseIds, Is.EqualTo(new[] { otherCourse }));
            FindPreset(dialog, "With all controls").IsSelected = true;
            Assert.That(dialog.Courses.CourseIds, Is.EqualTo(new[] { Id<Course>.None, otherCourse }));

            dialog.ContentTab.SelectCourses(new[] { otherCourse }, new Dictionary<Id<Course>, VariationChoices>());
            dialog.Update();
            Assert.That(FindPreset(dialog, "With all controls").IsChanged, Is.True);
        }

        /// <summary>A content gets its preset back, and shows only its own presets.</summary>
        [Test]
        public async Task ContentKeepsItsPreset()
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.DescriptionPdf);
            await SaveAsPresetAsync(dialog, "Descriptions");
            dialog.SelectContent(PrintContent.Courses);
            Assert.That(dialog.DestinationTab.HasPreset, Is.False);
            Assert.That(dialog.DestinationTab.Presets.Select(option => option.Preset.Key), Is.EqualTo(new[] { "application:publish" }));
            dialog.SelectContent(PrintContent.Descriptions);
            Assert.That(FindPreset(dialog, "Descriptions").IsSelected, Is.True);
        }

        // ===== The run =====

        /// <summary>What the check finds about some of the outputs names them, and what it finds about each one does not.</summary>
        [Test]
        public async Task FindingsNameTheirOutputs()
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.CoursePdf);
            await SaveAsPresetAsync(dialog, "Maps");
            dialog.SelectDestination(PrintDestination.OfFiles(PrintFormat.Svg));
            await AddToPresetAsync(dialog, "Maps");
            dialog.FilesTab.OtherFolder = "";
            dialog.FilesTab.IsOtherFolder = true;
            dialog.FilesTab.OtherFolder = "missing";
            Assert.That(dialog.Findings.Select(finding => finding.Text), Is.EqualTo(new[] {
                new TextReference("PrintAndExport_nameOf", new TextReference("PrintAndExport_destination_Svg"), string.Format(MiscText.FolderDoesNotExist, "missing")),
            }));
            Assert.That(dialog.RunCommand.CanExecute(null), Is.False);
            FindPreset(dialog, "Maps").Outputs[0].IsSelected = true;
            Assert.That((dialog.PreviewCommand.CanExecute(null), dialog.RunCommand.CanExecute(null)), Is.EqualTo((true, false)), "the PDF has no obstacle");

            dialog.ContentTab.SelectCourses(Array.Empty<Id<Course>>(), new Dictionary<Id<Course>, VariationChoices>());
            dialog.Update();
            Assert.That(dialog.Findings.Select(finding => finding.Text.ToString()), Is.EqualTo(new[] { MiscText.NoCoursesSelected }));
        }

        /// <summary>When an output fails, the others run, and the dialog tells which one failed and why, and stays open.</summary>
        [Test]
        public async Task FailedOutputIsNamed()
        {
            PrintAndExportDialogViewModel dialog = OpenDialog(PrintAndExportStart.PrintCourses);
            await SaveAsPresetAsync(dialog, "Race day");
            dialog.SelectDestination(PrintDestination.OfFiles(PrintFormat.IofXml));
            await AddToPresetAsync(dialog, "Race day");
            Assert.That(dialog.RunName.Arguments[0], Is.EqualTo(new TextReference("PrintAndExport_Text")), "the button prints and exports");

            openEvent.Printing!.Error = new IOException("no paper");
            IReadOnlyList<TextReference>? failures = null;
            openEvent.Answer = message => {
                failures = ((FailedOutputsDialogViewModel)message).Failures;
                return Task.FromResult(true);
            };
            Assert.That(await RunAsync(dialog, answer: false), Is.False);
            Assert.That(failures, Is.EqualTo(new[] { new TextReference("PrintAndExport_nameOf", new TextReference("PrintAndExport_destination_Printer"), "no paper") }));
            Assert.That(openEvent.ListWrittenFiles(), Is.EqualTo(new[] { "GRC.xml" }));

            openEvent.Printing.Error = null;
            IReadOnlyList<string>? asked = null;
            openEvent.Answer = question => {
                asked = ((OverwritingFilesDialogViewModel)question).Filenames;
                return Task.FromResult(true);
            };
            Assert.That(await RunAsync(dialog, answer: false), Is.True);
            Assert.That(asked, Is.EqualTo(new[] { Path.Combine(openEvent.Folder, "GRC.xml") }));
            Assert.That(openEvent.Printing.Jobs, Has.Count.EqualTo(1));
        }

        /// <summary>A preset with an output that has no route here shows, and the user cannot select it.</summary>
        [Test]
        public void PresetWithoutARouteIsNotAvailable()
        {
            WritePreset("Newer", "pdf-file", new RouteSettings());
            JsonNode output = UserSettings.Current.PresentationPresets[0]!["Outputs"]![0]!;
            (output["Destination"], output["Route"]) = ("queue:maps", "queue-tiff");
            PrintAndExportMemory memory = new PrintAndExportMemory { LastPreset = "user:Newer" };
            memory.WriteTo(UserSettings.Current);

            PrintAndExportDialogViewModel dialog = OpenDialog(null);
            PresetOption newer = FindPreset(dialog, "Newer");
            Assert.That((newer.IsAvailable, newer.IsSelected, newer.OutputNames.ToString()), Is.EqualTo((false, false, "queue:maps")));
            Assert.That(newer.Obstacle, Is.EqualTo(new TextReference("PrintAndExport_nameOf", TextReference.Literal("queue:maps"), string.Format(MiscText.DestinationIsMissing, "queue:maps"))));
            Assert.That(FindPreset(dialog, null).IsAvailable, Is.True);
        }

        // ===== Helpers =====

        // Opens the dialog with the last choices and the presets in the user settings.
        // start: the start, or null for the last use.
        private PrintAndExportDialogViewModel OpenDialog(PrintAndExportStart? start)
        {
            return openEvent.OpenDialog(start, eventChoices);
        }

        // Reads the user settings from their file, and forgets the choices for the event, as the application does when it starts.
        private void Restart()
        {
            openEvent.RestartUserSettings();
            eventChoices = new PrintAndExportEventChoices(openEvent.Controller.GetEventDB());
        }

        // The option of a preset of the user, or of the preset of the application.
        // name: the name, or null for the preset of the application.
        private static PresetOption FindPreset(PrintAndExportDialogViewModel dialog, string? name)
        {
            return dialog.DestinationTab.Presets.Single(option => option.Preset.Name == name);
        }

        private async Task SaveAsPresetAsync(PrintAndExportDialogViewModel dialog, string name)
        {
            openEvent.Answer = question => {
                ((SavePresetDialogViewModel)question).Name = name;
                return Task.FromResult(true);
            };
            await dialog.DestinationTab.SaveAsPresetCommand.ExecuteAsync(null);
        }

        private async Task AddToPresetAsync(PrintAndExportDialogViewModel dialog, string name)
        {
            openEvent.Answer = question => {
                SavePresetDialogViewModel choice = (SavePresetDialogViewModel)question;
                choice.IsNew = false;
                choice.PresetIndex = choice.PresetNames.ToList().IndexOf(TextReference.Literal(name));
                return Task.FromResult(true);
            };
            await dialog.DestinationTab.SaveAsPresetCommand.ExecuteAsync(null);
        }

        private async Task DeletePresetAsync(PrintAndExportDialogViewModel dialog, MessageBoxButton answer)
        {
            openEvent.Answer = question => {
                ((MessageBoxDialogViewModel)question).ChosenButton = answer;
                return Task.FromResult(answer == MessageBoxButton.Yes);
            };
            await dialog.DestinationTab.DeletePresetCommand.ExecuteAsync(null);
        }

        // Runs the outputs, and returns whether the dialog closes.
        // answer: whether the dialogs that the dialog opens have no answer.
        private async Task<bool> RunAsync(PrintAndExportDialogViewModel dialog, bool answer = true)
        {
            if (answer)
                openEvent.Answer = null;
            bool isCompleted = false;
            Action complete = () => isCompleted = true;
            dialog.Completed += complete;
            await dialog.RunCommand.ExecuteAsync(null);
            dialog.Completed -= complete;
            return isCompleted;
        }

        // The settings that the class of the shown output gets, with the paper.
        private string DescribeClassSettings(PrintAndExportDialogViewModel dialog)
        {
            return SettingsDescription.Of(openEvent, dialog.CreateRequest());
        }

        // Writes a preset with one output of the courses into the user settings.
        // presentation: the presentation of the output, or null for ProcessTones, which a route that draws none leaves out.
        private void WritePreset(string name, string route, RouteSettings settings, MapPresentation? presentation = null)
        {
            PrintRoute printRoute = openEvent.CreateRunner().FindRoutes(PrintContent.Courses).Single(candidate => candidate.Id == route);
            PrintAndExportPresets presets = OpenEvent.Presets;
            presets.Save(new PrintAndExportPreset {
                Name = name,
                Outputs = new[] {
                    new RouteUse {
                        Content = PrintContent.Courses, ContentSettings = new ContentSettings(), Presentation = (presentation ?? MapPresentation.ProcessTones).Key,
                        Destination = printRoute.Destination.Id, Route = route, Settings = settings,
                    },
                },
            });
            presets.WriteTo(UserSettings.Current);
        }

        // A preset as the user settings have it.
        private static PrintAndExportPreset ReadPreset(string name)
        {
            return OpenEvent.Presets.FindPresets(PrintContent.Courses).Single(preset => preset.Name == name);
        }
    }
}
