// RecipePanelTests.cs
//
// Tests of the recipe panel, in which the user changes the selected recipe and saves it.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Opens the panel on an event as the user does, and reads the request of the recipe, what the map view and the toolbar show, and what
    /// the user settings keep.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class RecipePanelTests : RecipePanelTestBase
    {
        // ===== The steps =====

        /// <summary>
        /// A choice in each step changes the request of the recipe, and the map view shows its look at once. The button has the name of the
        /// recipe while only answers have changed, and then what the recipe does by its connection, with dots while the application asks
        /// something. The event does not change.
        /// </summary>
        [Test]
        public async Task EachStepChangesTheRequestTheMapAndTheButton()
        {
            Edit(Recipe.ProcessTonesId);
            AssertRequest(MapPresentation.ProcessTones, PrintFormat.Pdf, "Recipe_withDots(Export in Process Tones)");

            Panel.ContentStep.HasAllControls = true;
            Panel.ContentStep.HasMapExchangesOnOneMap = true;
            Panel.ContentStep.HasControlDescriptions = false;
            MapPresentation look = MapPresentation.ProcessTones with { HasControlDescriptions = false };
            PrintAndExportRequest request = AssertRequest(look, PrintFormat.Pdf, "Recipe_withDots(Export in Process Tones)");
            Assert.That((request.Courses.HasAllControls, request.Courses.IsAllCourses, request.ContentSettings.HasMapExchangesOnOneMap), Is.EqualTo((true, true, true)));

            Choose(Panel.MapColorsStep, PresentationMapColors.IofColors);
            Panel.MapColorsStep.ShadeTables[1].IsSelected = true;
            look = look with { MapColors = PresentationMapColors.IofColors, ShadeTableId = "iof-2024" };
            AssertRequest(look, PrintFormat.Pdf, "Recipe_withDots(Recipe_printOrExport)");

            Ask(RecipeStep.Format, false);
            Panel.Find(PrintFormat.SeparatedTiff).Select();
            look = look with { Rasterizer = PresentationRasterizer.NotPurplePen };
            AssertRequest(look, PrintFormat.SeparatedTiff, "Recipe_withDots(Recipe_export)");
            DepthReductionMethods methods = new DepthReductionMethods(new Dictionary<InkUse, DepthReductionMethod> { { InkUse.Lines, ThresholdMethod.AmScreen("Fine", 150, 45, SpotFunction.Euclidean) } }, null, null);
            await ChooseMethodsAsync(methods);
            look = look with { DepthReductionMethods = methods };
            AssertRequest(look, PrintFormat.SeparatedTiff, "Recipe_withDots(Recipe_export)");

            Panel.Find(PrintFormat.Pdf).Select();
            look = look with { Rasterizer = PresentationRasterizer.Device, DepthReductionMethods = DepthReductionMethods.None };
            Choose(Panel.ColorantsStep, PresentationColorants.Rgb);
            look = look with { Colorants = PresentationColorants.Rgb };
            Ask(RecipeStep.Format, true);
            Panel.Find(DeviceConnection.Direct).Select();
            Panel.PageTab.TurnsWidePage = true;
            Panel.PageTab.PrintAreaIndex = 1;
            Panel.DestinationTab.Job.Copies = 3;
            request = AssertRequest(look, PrintFormat.Raster, "Recipe_withDots(Recipe_printOrExport)");
            Assert.That((request.RouteSettings.TurnsWidePage, request.RouteSettings.CropsLargePrintArea, request.RouteSettings.Copies), Is.EqualTo((true, false, 3)));

            Ask(RecipeStep.Destination, false);
            AssertRequest(look, PrintFormat.Raster, "Recipe_withDots(Recipe_print)");
            foreach (RecipeStepViewModel step in Panel.Steps.Where(step => step.IsAsked).ToArray())
                Ask(step.Step, false);
            AssertRequest(look, PrintFormat.Raster, "Recipe_print");
            Panel.AsksConfirmation = true;
            AssertRequest(look, PrintFormat.Raster, "Recipe_withDots(Recipe_print)");
            Panel.AsksConfirmation = false;

            Panel.Find(PresentationDevice.Display).Select();
            look = look with { Medium = PresentationMedium.Display };
            Panel.Find(PrintFormat.Png).Select();
            Panel.DestinationTab.Files.Folder.FolderPath = "web";
            Panel.FormatTab.FormatSettings.ImageResolutionText = "150";
            AssertRequest(look, PrintFormat.Png, "Recipe_withDots(Recipe_export)");
            Ask(RecipeStep.Format, false);
            request = AssertRequest(look, PrintFormat.Png, "Recipe_export");
            Assert.That((request.RouteSettings.OutputFolder.Path, request.RouteSettings.ImageResolution, request.RouteSettings.TurnsWidePage), Is.EqualTo(("web", 150F, true)));

            Assert.That(openEvent.Controller.GetUndoStatus().CanUndo, Is.False);
            Assert.That(openEvent.Controller.IsDirty, Is.False);
        }

        /// <summary>
        /// A choice moves the steps whose values do not go with it to possible ones, and marks them until the user opens them. A value that the
        /// recipe cannot have tells why, and the view does not select it.
        /// </summary>
        [Test]
        public void ChoiceMovesAndMarksOtherSteps()
        {
            Edit(Recipe.ScreenedLaserPrintingId);
            Panel.Decide();
            Panel.SelectedStep = Step(RecipeStep.Destination);
            Panel.Find(PresentationDevice.Display).Select();
            Assert.That((Panel.Recipe.Look, Panel.Recipe.Connection, Panel.Recipe.Format), Is.EqualTo((MapPresentation.Display, DeviceConnection.File, PrintFormat.Pdf)));
            Assert.That(MovedSteps, Is.EqualTo(new[] { RecipeStep.Format, RecipeStep.Medium, RecipeStep.Colorants, RecipeStep.Rasterizing }));
            Assert.That(Shown.Drawing.ScreenedView, Is.Null);

            Panel.SelectedStep = Panel.RasterizingStep;
            Assert.That(MovedSteps, Is.EqualTo(new[] { RecipeStep.Format, RecipeStep.Medium, RecipeStep.Colorants }));
            Assert.That(ObstacleOf(Panel.MediumStep, PresentationMedium.Paper), Is.EqualTo("Available when the presentation device is a printer or a printing press."));
            Assert.That(ObstacleOf(Panel.ColorantsStep, PresentationColorants.Cmyk), Is.EqualTo("Available when the presentation device is a printer or a printing press and the medium is paper."));
            Assert.That(ObstacleOf(Panel.RasterizingStep, PresentationRasterizer.NotPurplePen), Is.EqualTo("Available when the presentation device is a printer, the format is TIFF, 1 bit, the medium is paper and the colorants are CMYK."));
            Assert.That(ObstacleOf(Panel.MapColorsStep, PresentationMapColors.IofColors), Is.Null, "the map colors are before the colorants");
            Assert.That(UserInterfaceTexts.InEnglish(Panel.Find(PrintFormat.SeparatedTiff).Obstacle), Is.EqualTo("Available when the presentation device is a printer."));

            // A radio button that another one unchecks selects nothing.
            Panel.ColorantsStep.Options[0].IsSelected = false;
            Assert.That(Panel.Recipe.Look.Colorants, Is.EqualTo(PresentationColorants.Rgb));

            Select(Recipe.PlatePrintingId);
            Assert.That(MovedSteps, Is.Empty);
        }

        /// <summary>
        /// The dialog of the methods tells the printer for whose paper the model-based error diffusion makes the dots: the generic one until the user
        /// chooses the target device of the recipe. The step names the method that the user gives to the lines, and the map view has it.
        /// </summary>
        [Test]
        public async Task ErrorDiffusionIsForThePrinterOfTheRecipe()
        {
            Edit(Recipe.ScreenedLaserPrintingId);
            await AnswerMethodsDialogAsync(dialog => {
                Assert.That(dialog.Printer, Is.EqualTo(new TextReference("MainFrame_genericPrinter", "Generic Laser Printer", "Plain Paper")));
                return false;
            });

            TargetDeviceTabViewModel choice = Panel.DestinationTab.TargetDevice;
            choice.Device = choice.Devices.Single(device => device.Name == "Brother MFC-L9550CDW");
            await AnswerMethodsDialogAsync(dialog => {
                Assert.That(dialog.Printer, Is.EqualTo(new TextReference("MainFrame_measuredPrinter", "Brother MFC-L9550CDW", "MultiCopy 100 g/m²")));
                dialog.Rows[1].IsErrorDiffusion = true;
                return true;
            });
            Assert.That(Panel.DepthReductionStep.Methods.Select(text => text.ToString()), Is.EqualTo(new[] { "Recipe_methodOf(DepthReductionMethodsDialog_Lines, DepthReductionMethodsDialog_errorDiffusion)" }));
            DepthReductionMethods methods = new DepthReductionMethods(new Dictionary<InkUse, DepthReductionMethod> { { InkUse.Lines, ModelBasedErrorDiffusion.Instance } }, null);
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(MapPresentation.ScreenedLaserPrinting with { DepthReductionMethods = methods }));
        }

        /// <summary>
        /// The dialog of the depth reduction methods opens with the methods of the recipe when NotPurplePen makes the dots. OK gives the
        /// methods to the recipe, which the map view shows at once, and Cancel changes nothing. The step does not concern a recipe whose dots
        /// the device makes, and the recipe keeps its methods meanwhile.
        /// </summary>
        [Test]
        public async Task RecipeHasTheMethodsOfTheDotsThatNotPurplePenMakes()
        {
            Edit(Recipe.ScreenedLaserPrintingId);
            Assert.That(Panel.DepthReductionStep.Methods, Is.EqualTo(new[] { new TextReference("Recipe_defaultScreens") }));
            await EditMethodsAsync(isAccepted: false);
            Assert.That((IsChanged, Panel.MapColorsStep.UsesIdentification), Is.EqualTo((false, false)));

            await EditMethodsAsync(isAccepted: true);
            Assert.That((IsChanged, Panel.MapColorsStep.UsesIdentification), Is.EqualTo((true, true)), "an IOF color has a method of its own");
            DepthReductionMethods methods = Panel.Recipe.DepthReductionMethods;
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(MapPresentation.ScreenedLaserPrinting with { DepthReductionMethods = methods }));
            Assert.That(Panel.DepthReductionStep.Methods.Select(text => text.ToString()), Is.EqualTo(new[] {
                "Recipe_methodOf(DepthReductionMethodsDialog_Lines, Fine)",
                "Recipe_methodOf(Recipe_useOfIofColor(DepthReductionMethodsDialog_Lines, " + MapColorAnswerOption.NameOf(IofColor.FromName("Brown 100%")) + "), Finer)",
            }));

            Panel.Decide();
            Panel.Find(PrintFormat.Pdf).Select();
            Assert.That((Panel.DepthReductionStep.IsConcerned, Panel.DepthReductionStep.Note!.Key), Is.EqualTo((false, "Recipe_deviceRasterizes")));
            Panel.Find(PrintFormat.SeparatedTiff).Select();
            Assert.That((Panel.DepthReductionStep.IsConcerned, Panel.DepthReductionStep.Note), Is.EqualTo((true, (TextReference?)null)));
            Assert.That(Shown.Drawing.Presentation.DepthReductionMethods, Is.EqualTo(methods));

            // Gives the lines a method, and those in brown 100 % one of their own, in the dialog of the methods.
            // isAccepted: whether the user accepts the dialog.
            async Task EditMethodsAsync(bool isAccepted)
            {
                await AnswerMethodsDialogAsync(dialog => {
                    Assert.That(dialog.Methods, Is.EqualTo(Panel.Recipe.DepthReductionMethods));
                    DepthReductionMethodRow lines = dialog.Rows[1];
                    lines.IsAmScreen = true;
                    (lines.Frequency, lines.Angle, lines.MethodName) = (150, 45, "Fine");
                    dialog.SelectedRow = lines;
                    dialog.AddIofColorCommand.Execute(null);
                    IofColorMethodRow brownLines = dialog.SelectedIofColor!;
                    brownLines.Color.SelectedOption = brownLines.Color.Options.Single(option => option.Answer?.IofColor?.Name == "Brown 100%");
                    (brownLines.Frequency, brownLines.MethodName) = (200, "Finer");
                    return isAccepted;
                });
            }
        }

        /// <summary>
        /// The panel tells how the palette colors of the map are identified, also after the user has identified them from the panel, and which
        /// shades the CMYK values do not reach: with PMS the purple of the course and of the map, and an own shade.
        /// </summary>
        [Test]
        public async Task PanelTellsTheIdentificationOfTheMapColors()
        {
            Edit(Recipe.ProcessTonesId);
            int count = openEvent.Controller.GetMapColorsToIdentify().Count;
            Assert.That(Panel.MapColorsStep.MapColorCounts, Is.EqualTo(new TextReference("Recipe_mapColorCounts", 0, 0, count)));

            string ownColor = "";
            openEvent.Answer = view => {
                MapColorIdentificationDialogViewModel identification = (MapColorIdentificationDialogViewModel)view;
                identification.ConfirmSuggestionsCommand.Execute(null);
                MapColorRow own = identification.Rows.First(), notIdentified = identification.Rows.Last();
                own.SelectedOption = own.Options.Single(option => option.Input == MapColorAnswerInput.OwnShade);
                (own.Red, own.Green, own.Blue) = (0, 255, 0);
                ownColor = own.Name;
                notIdentified.IsConfirmed = false;
                return Task.FromResult(true);
            };
            await Panel.MapColorsStep.IdentifyMapColorsCommand.ExecuteAsync(null);
            Window.UpdateStateOnIdle();
            int confirmed = openEvent.Controller.GetMapColorIdentification().Answers.Count;
            Assert.That(Panel.MapColorsStep.MapColorCounts, Is.EqualTo(new TextReference("Recipe_mapColorCounts", confirmed - 1, 1, count - confirmed)));
            Assert.That((Panel.MapColorsStep.ShadesQuestion.IsShown, Panel.ColorantsStep.Remark), Is.EqualTo((false, (TextReference?)null)), "the own numbers of the map have no shades");

            Choose(Panel.MapColorsStep, PresentationMapColors.IofColors);
            TextReference purple = MapColorAnswerOption.NameOf(IofColor.Purple);
            Assert.That(Panel.MapColorsStep.ShadesQuestion.IsShown, Is.True);
            Assert.That(((TextReference)Panel.ColorantsStep.Remark!.Arguments[0]).Arguments, Is.EqualTo(new object[] { purple, TextReference.Literal(ownColor) }));
            Panel.MapColorsStep.ShadeTables[1].IsSelected = true;
            Assert.That(((TextReference)Panel.ColorantsStep.Remark!.Arguments[0]).Arguments, Is.EqualTo(new object[] { TextReference.Literal(ownColor) }));
            Choose(Panel.ColorantsStep, PresentationColorants.Rgb);
            Assert.That(Panel.ColorantsStep.Remark, Is.Null, "RGB shows the shades");
        }

        /// <summary>
        /// A recipe can decide to take all the courses. Single courses belong to the event, so the application always asks them, and the user cannot change
        /// their flag, which tells why. The other questions of the step can be decided. The panel remembers the last courses for each recipe, and the flag
        /// of the recipe is there again when the user takes all the courses.
        /// </summary>
        [Test]
        public void SingleCoursesAreAlwaysAsked()
        {
            Edit(Recipe.ProcessTonesId);
            RecipeContentStepViewModel step = Panel.ContentStep;
            Ask(RecipeStep.Content, false);
            Assert.That((step.HasAllCourses, step.CoursesQuestion.CanChangeFlag, step.IsDecided), Is.EqualTo((true, true, true)));
            Panel.SaveCommand.Execute(null);

            step.HasSelectedCourses = true;
            AssertFixed();
            step.CoursesQuestion.IsAsked = false;
            Ask(RecipeStep.Content, true);
            Ask(RecipeStep.Content, false);
            AssertFixed();
            step.SelectCourses(new[] { openEvent.FindCourse("Course 1") }, new Dictionary<Id<Course>, VariationChoices>());
            Assert.That(Panel.CreateRequest().Courses.CourseIds, Is.EqualTo(new[] { openEvent.FindCourse("Course 1") }));
            Assert.That(step.Answers.ElementAt(1).Key, Is.EqualTo("PrintAndExport_oneCourse"));
            Assert.That(step.Summary.Select(text => text.ToString()), Is.EqualTo(new[] { "Recipe_questionsAreAsked(RecipeQuestion_Courses)", "PrintAndExport_content_CoursesAndMap" }));

            // The flag of the recipe comes back with all the courses, and with the revert.
            step.HasAllCourses = true;
            AssertDecided();
            step.HasSelectedCourses = true;
            Panel.RevertCommand.Execute(null);
            AssertDecided();

            step.HasSelectedCourses = true;
            step.SelectCourses(new[] { openEvent.FindCourse("Course 1") }, new Dictionary<Id<Course>, VariationChoices>());
            Panel.SaveCommand.Execute(null);
            Assert.That((IsChanged, Panel.Recipe.AskedQuestions.Contains(RecipeQuestion.Courses)), Is.EqualTo((false, true)), "the saved recipe asks the courses");
            Select(Recipe.PlatePrintingId);
            Assert.That(Panel.CreateRequest().Courses.IsAllCourses, Is.True);
            Edit(Recipe.ProcessTonesId);
            Assert.That(Panel.CreateRequest().Courses.CourseCount, Is.EqualTo(1));
            Assert.That(UserSettings.Current.Recipes.ToJsonString(), Does.Not.Contain("Course 1"));

            step.HasAllCourses = true;
            Assert.That((step.CoursesQuestion.CanChangeFlag, step.CoursesQuestion.IsAsked, Panel.CreateRequest().Courses.IsAllCourses), Is.EqualTo((true, true, true)));
            step.CoursesQuestion.IsAsked = false;
            Assert.That(step.IsDecided, Is.True);

            void AssertFixed()
            {
                Assert.That((step.CoursesQuestion.IsAsked, step.CoursesQuestion.CanChangeFlag, step.CoursesQuestion.FollowsMainQuestion, step.CoursesQuestion.FlagTip.Key), Is.EqualTo((true, false, false, "Recipe_flag_Courses")));
                Assert.That((step.ContentQuestion.IsAsked, step.ContentQuestion.CanChangeFlag, step.CourseDrawingQuestion.IsAsked, step.CourseDrawingQuestion.CanChangeFlag), Is.EqualTo((false, true, false, true)));
                Assert.That((step.IsAsked, IsChanged), Is.EqualTo((true, true)), "the saved recipe does not ask the courses");
            }

            void AssertDecided()
            {
                Assert.That((step.HasAllCourses, step.CoursesQuestion.IsAsked, step.CoursesQuestion.CanChangeFlag, step.IsDecided, IsChanged), Is.EqualTo((true, false, true, true, false)));
            }
        }

        /// <summary>
        /// The courses that the user selects and a format that always has the whole event exclude each other, and each tells why. The selected courses are an
        /// answer, so they do not change a decided format, and an asked one becomes the nearest that can have them.
        /// </summary>
        /// <param name="content">The content.</param>
        /// <param name="format">The format.</param>
        /// <param name="nearest">The nearest format that can have selected courses, which has one course in a file.</param>
        /// <param name="other">Another format that can have them.</param>
        /// <param name="decision">Why the user cannot select courses.</param>
        [TestCase(PrintContent.Courses, PrintFormat.IofXml, PrintFormat.MapFile, PrintFormat.Kml, "The format is decided: IOF XML.")]
        [TestCase(PrintContent.CoursesAndMap, PrintFormat.RouteGadget, PrintFormat.Pdf, PrintFormat.Png, "The format is decided: RouteGadget.")]
        public async Task SelectedCoursesAndTheWholeEventExcludeEachOther(PrintContent content, PrintFormat format, PrintFormat nearest, PrintFormat other, string decision)
        {
            SelectRecipe(content, format, new[] { RecipeQuestion.Courses, RecipeQuestion.FileNames });
            RecipeContentStepViewModel step = Panel.ContentStep;
            Panel.EditCommand.Execute(null);
            AssertWholeEvent();
            step.HasSelectedCourses = true;
            AssertWholeEvent();

            Panel.FormatTab.FormatQuestion.IsAsked = true;
            Assert.That(step.CoursesQuestion.State, Is.EqualTo(RecipeQuestionState.Asked));
            step.SelectedCoursesOption.Select();
            Assert.That((Panel.Recipe.Format, step.HasAllControlsChoice), Is.EqualTo((nearest, true)));
            Assert.That(MovedSteps.Take(2), Is.EqualTo(new[] { RecipeStep.Destination, RecipeStep.Format }));
            Assert.That(UserInterfaceTexts.InEnglish(Panel.Find(format).Obstacle), Is.EqualTo("Available when all the courses are included."));
            step.HasAllCourses = true;
            Panel.Find(format).Select();

            // The recipe is again as it is saved. The selected courses are no change of it, but its format does not take them.
            Panel.Find(other).Select();
            step.SelectedCoursesOption.Select();
            Panel.RevertCommand.Execute(null);
            AssertWholeEvent();

            Panel.HideCommand.Execute(null);
            await Window.RunRecipeCommand.ExecuteAsync(null);
            Assert.That(ShownQuestions, Is.EqualTo(new[] { RecipeQuestion.FileNames }));

            void AssertWholeEvent()
            {
                Assert.That((Panel.Recipe.Format, step.HasAllCourses, step.HasSelectedCourses, step.HasAllControlsChoice, Panel.CreateRequest().Courses.IsAllCourses), Is.EqualTo((format, true, false, false, true)));
                Assert.That((step.CoursesQuestion.IsShown, step.CoursesQuestion.State, UserInterfaceTexts.InEnglish(step.SelectedCoursesOption.Obstacle)), Is.EqualTo((true, RecipeQuestionState.Follows, decision)));
                Assert.That(step.Summary.Select(text => text.Key), Is.EqualTo(new[] { "PrintAndExport_content_" + content, "Recipe_allCourses" }));
            }
        }

        /// <summary>
        /// A name that the user writes for the file belongs to the event, so the application always asks it, and the user cannot change its flag. An empty
        /// field and the default name give the flag of the recipe back.
        /// </summary>
        [Test]
        public void WrittenFileNameIsAlwaysAsked()
        {
            Edit(Recipe.ProcessTonesId);
            Panel.Select(PrintContent.Courses, PrintFormat.Gpx);
            Ask(RecipeStep.Destination, false);
            Panel.SaveCommand.Execute(null);
            ExportFilesTabViewModel files = Panel.DestinationTab.Files;
            Assert.That((files.FileName, files.DefaultFileName, files.FileNamesQuestion.IsMain), Is.EqualTo(("GRC", "GRC", false)));
            foreach (string otherName in new[] { "", "  ", "GRC" }) {
                files.FileName = "waypoints";
                Assert.That((files.FileNamesQuestion.IsAsked, files.FileNamesQuestion.CanChangeFlag, files.FileNamesQuestion.FlagTip.Key), Is.EqualTo((true, false, "Recipe_flag_FileNames")));
                Assert.That((Step(RecipeStep.Destination).IsAsked, IsChanged), Is.EqualTo((true, true)));
                files.FileName = otherName;
                Assert.That((files.FileNamesQuestion.IsAsked, files.FileNamesQuestion.CanChangeFlag, Step(RecipeStep.Destination).IsDecided, IsChanged), Is.EqualTo((false, true, true, false)), "\"" + otherName + "\"");
                Assert.That(Panel.CreateRequest().RouteSettings.FileName, Is.Null);
            }
        }

        /// <summary>The name of the file belongs to the event, so the recipe does not have it.</summary>
        [Test]
        public void NameOfTheFileStaysWithTheEvent()
        {
            Edit(Recipe.ProcessTonesId);
            Panel.Select(PrintContent.Courses, PrintFormat.Gpx);
            Assert.That(Panel.DestinationTab.Files.FileName, Is.EqualTo("GRC"));
            Panel.DestinationTab.Files.FileName = "waypoints";
            Panel.FormatTab.FormatSettings.WaypointPrefix = "W";
            PrintAndExportRequest request = Panel.CreateRequest();
            Assert.That((request.RouteSettings.FileName, request.RouteSettings.WaypointPrefix), Is.EqualTo(("waypoints", "W")));
            Assert.That(Panel.DestinationTab.Files.FileName, Is.EqualTo("waypoints"));
            Assert.That((Panel.Recipe.RouteSettings.FileName, Panel.Recipe.RouteSettings.WaypointPrefix), Is.EqualTo(((string?)null, "W")));
        }

        /// <summary>The panel shows the courses of the event after a change of it, and the settings of the routes for another event.</summary>
        [Test]
        public async Task PanelFollowsTheEvent()
        {
            Edit(Recipe.PlatePrintingId);
            Choose(Panel.ColorantsStep, PresentationColorants.Rgb);
            TextReference courses = Panel.ContentStep.AllCoursesChoice;
            openEvent.Controller.GetUndoMgr().BeginCommand(1, "Delete a course");
            ChangeEvent.DeleteCourse(openEvent.Controller.GetEventDB(), openEvent.FindCourse("Course 1"));
            openEvent.Controller.GetUndoMgr().EndCommand(1);
            Window.UpdateStateOnIdle();
            Assert.That(Panel.ContentStep.AllCoursesChoice.Arguments[0], Is.EqualTo((int)courses.Arguments[0] - 1));
            Assert.That(Panel.ContentStep.Summary.Take(2), Is.EqualTo(new[] { new TextReference("PrintAndExport_content_CoursesAndMap"), Panel.ContentStep.AllCoursesChoice }));
            Panel.ContentStep.HasSelectedCourses = true;
            Assert.That(Panel.ContentStep.CoursesQuestion.CanChangeFlag, Is.False);

            string copy = Path.Combine(openEvent.Folder, "copy.ppen");
            File.Copy(Path.Combine(openEvent.Folder, "GRC.ppen"), copy);
            Assert.That(await openEvent.Controller.LoadNewFile(copy), Is.True);
            Window.UpdateStateOnIdle();
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(MapPresentation.PlatePrinting with { Colorants = PresentationColorants.Rgb }));
            Assert.That((Panel.IsShown, Panel.ContentStep.HasAllCourses, Panel.ContentStep.AllCoursesChoice, Panel.ContentStep.CoursesQuestion.CanChangeFlag), Is.EqualTo((true, true, courses, true)));
        }

        /// <summary>The map view draws the map again once for a choice that shows in it, and not for the others or for a name.</summary>
        [Test]
        public void MapViewDrawsAgainForAChoiceThatShows()
        {
            Edit(Recipe.ProcessTonesId);
            int drawings = 0;
            Shown.Changed += () => ++drawings;

            Panel.Name = "Evening map";
            Panel.PageTab.TurnsWidePage = true;
            Panel.AsksConfirmation = true;
            Panel.Find(PrintFormat.Png).Select();
            Panel.SaveCommand.Execute(null);
            Assert.That(drawings, Is.Zero);
            Choose(Panel.ColorantsStep, PresentationColorants.Rgb);
            Assert.That(drawings, Is.EqualTo(1));
        }

        // ===== The name and the saving =====

        /// <summary>
        /// The button that saves tells what it does with the name in the field: it saves the recipe, makes a new one, or replaces the recipe that
        /// has the name. The default view has its name for itself.
        /// </summary>
        [Test]
        public void SaveFollowsTheNameInTheField()
        {
            Edit(Recipe.PlatePrintingId);
            AssertSaving("Recipe_saveButton", canSave: false);
            Choose(Panel.ColorantsStep, PresentationColorants.Rgb);
            AssertSaving("Recipe_saveButton", canSave: true);
            foreach (string name in new[] { "", "  ", "Default View", " default view " }) {
                Panel.Name = name;
                AssertSaving("Recipe_saveButton", canSave: false);
            }

            // A new recipe, which leaves the preset recipe as it was
            Panel.Name = " Web maps ";
            AssertSaving("Recipe_saveAsNewButton", canSave: true);
            Panel.SaveCommand.Execute(null);
            Assert.That((Panel.IsShown, Panel.Name, Window.RunName.ToString()), Is.EqualTo((true, "Web maps", "Recipe_withDots(Web maps)")));
            AssertSaving("Recipe_saveButton", canSave: false);
            Assert.That(Saved("application:plate-printing"), Is.EqualTo(OpenEvent.Recipes.FindOriginal(Saved("application:plate-printing"))));
            Assert.That(Saved("user:Web maps").Look, Is.EqualTo(MapPresentation.PlatePrinting with { Colorants = PresentationColorants.Rgb }));

            // The same recipe
            Panel.Find(PresentationDevice.Display).Select();
            AssertSaving("Recipe_saveButton", canSave: true);
            Panel.SaveCommand.Execute(null);
            Assert.That(Saved("user:Web maps").Look.Medium, Is.EqualTo(PresentationMedium.Display));

            // Another recipe, which gets the choices and keeps its name
            Panel.Name = "export in process tones";
            AssertSaving("Recipe_replaceButton", canSave: true);
            Panel.SaveCommand.Execute(null);
            Assert.That((Panel.Name, Panel.IsPreset), Is.EqualTo(("Export in Process Tones", true)));
            Assert.That(Saved("application:process-tones").Look.Medium, Is.EqualTo(PresentationMedium.Display));
            Assert.That(OpenEvent.Recipes.All.Select(recipe => recipe.Key), Is.EqualTo(new[] { "application:plate-printing", "application:process-tones", "application:screened-laser-printing", "user:Web maps" }));
        }

        /// <summary>
        /// The user gives a recipe of the user without changes another name, which no other recipe has. Upper and lower case are the same for two
        /// recipes, but the user can change them in a name.
        /// </summary>
        [Test]
        public void RecipeOfTheUserGetsAnotherName()
        {
            SaveAs("Evening", Recipe.ProcessTonesId);
            Assert.That((Panel.CanRename, Panel.EditNameCommand.CanExecute(null)), Is.EqualTo((false, true)));
            Panel.Name = "Export for plate printing";
            Assert.That(Panel.CanRename, Is.False, "another recipe has the name");
            Panel.Name = "Night";
            Assert.That((Panel.CanRename, Panel.HasRevertButton), Is.EqualTo((true, false)));
            Choose(Panel.ColorantsStep, PresentationColorants.Rgb);
            Assert.That((Panel.CanRename, Panel.EditNameCommand.CanExecute(null)), Is.EqualTo((false, false)), "the recipe has changes");
            Panel.RevertCommand.Execute(null);

            Panel.SelectedStep = Panel.MediumStep;
            Panel.Name = "Night";
            Panel.RenameCommand.Execute(null);
            Assert.That((Panel.IsShown, Panel.SelectedStep, Panel.Name, Panel.RecipeName.ToString()), Is.EqualTo((true, (RecipePanelStepViewModel)Panel.MediumStep, "Night", "Night")));
            Assert.That(KeysOfTheUser, Is.EqualTo(new[] { "user:Night" }));

            Select(Recipe.PlatePrintingId);
            Assert.That((Panel.CanRename, Panel.EditNameCommand.CanExecute(null)), Is.EqualTo((false, false)), "a preset recipe keeps its name");
        }

        /// <summary>The command that renames shows the panel and moves to the field.</summary>
        [Test]
        public void RenamingStartsInTheField()
        {
            SaveAs("Evening", Recipe.ProcessTonesId);
            Panel.HideCommand.Execute(null);
            int requests = 0;
            Panel.NameEditRequested += () => ++requests;
            Panel.EditNameCommand.Execute(null);
            Assert.That((Panel.IsShown, requests), Is.EqualTo((true, 1)));
        }

        /// <summary>Revert Changes takes the changes of the recipe and of the name back.</summary>
        [Test]
        public void ChangesAreTakenBack()
        {
            SaveAs("Evening", Recipe.ProcessTonesId);
            Recipe saved = Panel.Recipe;
            Assert.That((Panel.HasRevertButton, Panel.RevertCommand.CanExecute(null)), Is.EqualTo((true, false)));

            Panel.Name = "Export in Process Tones";
            Assert.That(Panel.RevertCommand.CanExecute(null), Is.True);
            Choose(Panel.ColorantsStep, PresentationColorants.Rgb);
            Panel.AsksConfirmation = true;
            Panel.RevertCommand.Execute(null);
            Assert.That((Panel.Name, IsChanged, Panel.IsShown), Is.EqualTo(("Evening", false, true)));
            Assert.That(Panel.Recipe, Is.EqualTo(saved));
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(saved.Look));
        }

        /// <summary>
        /// The user restores a preset recipe. When the user has saved changes of it, the application asks first. Without them, the button takes
        /// the changes back, so there is no other button for that.
        /// </summary>
        [Test]
        public async Task PresetRecipeIsRestored()
        {
            Edit(Recipe.PlatePrintingId);
            Recipe original = Panel.Recipe;
            Assert.That((Panel.IsPreset, Panel.HasRevertButton, Panel.DeleteCommand.CanExecute(null)), Is.EqualTo((true, false, false)));
            Choose(Panel.ColorantsStep, PresentationColorants.Rgb);
            Assert.That((Panel.RestoreName.Key, Panel.DeleteCommand.CanExecute(null)), Is.EqualTo(("Recipe_restoreButton", true)));
            await Panel.DeleteCommand.ExecuteAsync(null);
            Assert.That(Panel.Recipe, Is.EqualTo(original));
            Assert.That(openEvent.Messages, Is.Empty);

            Choose(Panel.ColorantsStep, PresentationColorants.Rgb);
            Panel.SaveCommand.Execute(null);
            Assert.That((Panel.RestoreName.Key, Panel.HasRevertButton, Panel.DeleteCommand.CanExecute(null)), Is.EqualTo(("Recipe_restoreMenu", true, true)));
            answers.Enqueue(MessageBoxButton.No);
            await Panel.DeleteCommand.ExecuteAsync(null);
            Assert.That(Saved(original.Key).Look.Colorants, Is.EqualTo(PresentationColorants.Rgb));
            answers.Enqueue(MessageBoxButton.Yes);
            await Panel.DeleteCommand.ExecuteAsync(null);
            Assert.That(openEvent.Messages, Is.EqualTo(Enumerable.Repeat(string.Format(MiscText.RestoreRecipeQuestion, "Export for Plate Printing"), 2)));
            Assert.That((Panel.IsShown, Panel.Name), Is.EqualTo((true, "Export for Plate Printing")));
            Assert.That(new[] { Panel.Recipe, Saved(original.Key) }, Is.All.EqualTo(original));
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(original.Look));
        }

        /// <summary>The courses and the name of the file that the user has given for the event stay when the user saves the recipe by another name.</summary>
        [Test]
        public void AnotherNameKeepsTheChoicesOfTheEvent()
        {
            Edit(Recipe.ProcessTonesId);
            Panel.Select(PrintContent.Courses, PrintFormat.Gpx);
            Panel.ContentStep.HasSelectedCourses = true;
            Panel.ContentStep.SelectCourses(new[] { openEvent.FindCourse("Course 1") }, new Dictionary<Id<Course>, VariationChoices>());
            Panel.DestinationTab.Files.FileName = "waypoints";
            foreach (string name in new[] { "Evening", "Night" }) {
                Panel.Name = name;
                if (name == "Night")
                    Panel.RenameCommand.Execute(null);
                else
                    Panel.SaveCommand.Execute(null);
                Assert.That((Panel.Recipe.Name, Panel.ContentStep.HasSelectedCourses, Panel.DestinationTab.Files.FileName), Is.EqualTo((name, true, "waypoints")));
                PrintAndExportRequest request = Panel.CreateRequest();
                Assert.That((request.Courses.CourseIds.Single(), request.RouteSettings.FileName), Is.EqualTo((openEvent.FindCourse("Course 1"), "waypoints")));
            }
        }

        /// <summary>The user deletes a recipe of the user, after a question. The default view is then selected.</summary>
        [Test]
        public async Task RecipeOfTheUserIsDeleted()
        {
            SaveAs("Evening", Recipe.ProcessTonesId);
            answers.Enqueue(MessageBoxButton.No);
            await Panel.DeleteCommand.ExecuteAsync(null);
            Assert.That(KeysOfTheUser, Is.EqualTo(new[] { "user:Evening" }));
            answers.Enqueue(MessageBoxButton.Yes);
            await Panel.DeleteCommand.ExecuteAsync(null);
            Assert.That(openEvent.Messages, Is.EqualTo(Enumerable.Repeat(string.Format(MiscText.DeleteRecipeQuestion, "Evening"), 2)));
            Assert.That(KeysOfTheUser, Is.Empty);
            Assert.That((Window.HasRecipe, Panel.IsShown, Panel.EditCommand.CanExecute(null)), Is.EqualTo((false, false, false)));
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(MapPresentation.Display));
        }

        /// <summary>
        /// A new recipe has nothing chosen and asks each question. A step whose questions depend on the answer to a main question begins with its main
        /// questions alone, and the answer decides its question and brings those that refine it. A choice shows in the map. The recipe has no name before
        /// the user saves it, and it stays while another recipe is selected.
        /// </summary>
        [Test]
        public void NewRecipeAsksWhatTheUserHasNotDecided()
        {
            Window.NewRecipeCommand.Execute(null);
            Assert.That((Panel.IsShown, Panel.Name, Panel.RecipeName.Key, Window.RunName.ToString()), Is.EqualTo((true, "", "Recipe_unnamed", "Recipe_withDots(Recipe_printOrExport)")));
            Assert.That(Panel.Steps.Where(step => step.IsConcerned).All(step => step.IsUntouched && step.Questions.All(question => question.IsAsked)), Is.True);
            Assert.That(ShownQuestions, Is.EqualTo(new[] {
                RecipeQuestion.Content, RecipeQuestion.PresentationDevice, RecipeQuestion.Connection, RecipeQuestion.Format,
                RecipeQuestion.Medium, RecipeQuestion.MapColors, RecipeQuestion.Colorants, RecipeQuestion.Rasterizing, RecipeQuestion.LargePrintArea, RecipeQuestion.WidePage,
            }));
            Assert.That(Panel.DestinationTab.Devices.Concat(Panel.DestinationTab.Connections).Any(option => option.IsSelected), Is.False);
            Assert.That(Step(RecipeStep.Destination).Summary.Single().Key, Is.EqualTo("Recipe_isAskedEachTime"));
            AssertSaving("Recipe_saveButton", canSave: false);

            Panel.Find(PresentationDevice.Display).Select();
            Assert.That((Panel.DestinationTab.DeviceQuestion.IsAsked, Panel.DestinationTab.ConnectionQuestion.IsAsked, Panel.MediumStep.IsFollowing), Is.EqualTo((false, true, true)));
            Assert.That(Shown.Drawing.Presentation.Medium, Is.EqualTo(PresentationMedium.Display));
            Panel.Find(PrintContent.CoursesAndMap).Select();
            Assert.That((Step(RecipeStep.Content).IsDecided, Panel.ContentStep.CoursesQuestion.IsShown, Panel.ContentStep.CourseDrawingQuestion.IsShown), Is.EqualTo((true, true, true)));
            Panel.Find(DeviceConnection.File).Select();
            Assert.That(Window.RunName.ToString(), Is.EqualTo("Recipe_withDots(Recipe_export)"));
            Assert.That((Panel.FindFormats().Any(option => option.IsSelected), Panel.FormatTab.FormatSettings.IsShown), Is.EqualTo((false, false)));
            Panel.Find(PrintFormat.Png).Select();
            Assert.That((Panel.FormatTab.FormatSettings.IsShown, Step(RecipeStep.Format).IsDecided), Is.EqualTo((true, true)));
            Panel.FormatTab.FormatSettings.WorldFileQuestion.IsAsked = true;

            Select(Recipe.PlatePrintingId);
            Window.UpdateStateOnIdle();
            RecipeMenuEntry unnamed = Window.RecipeMenu.Single(entry => entry.Mark?.Key == "Recipe_isNotSaved");
            unnamed.Command!.Execute(unnamed.Parameter);
            Panel.EditCommand.Execute(null);
            Assert.That((Panel.Recipe.Look.Medium, Panel.Recipe.Connection, Panel.Recipe.Format), Is.EqualTo((PresentationMedium.Display, DeviceConnection.File, PrintFormat.Png)));

            Panel.Name = "Web";
            AssertSaving("Recipe_saveButton", canSave: true);
            Panel.SaveCommand.Execute(null);
            Assert.That(Saved("user:Web").AskedQuestions, Is.EqualTo(RecipeSteps.AllQuestions.Where(question => RecipeSteps.StepOf(question) is not (RecipeStep.Content or RecipeStep.Destination or RecipeStep.Format) || question == RecipeQuestion.WorldFile)));
        }

        /// <summary>Changes that the user has not saved stay while another recipe is selected, and go when the application closes.</summary>
        [Test]
        public void ChangesStayWhileAnotherRecipeIsSelected()
        {
            Edit(Recipe.PlatePrintingId);
            Choose(Panel.ColorantsStep, PresentationColorants.Rgb);
            Select(Recipe.ProcessTonesId);
            Assert.That((Panel.IsShown, IsChanged), Is.EqualTo((false, false)));
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(MapPresentation.ProcessTones));

            Edit(Recipe.PlatePrintingId);
            Assert.That((Panel.Recipe.Look.Colorants, IsChanged), Is.EqualTo((PresentationColorants.Rgb, true)));
            Assert.That(Shown.Drawing.Presentation.Colorants, Is.EqualTo(PresentationColorants.Rgb));
            Assert.That(openEvent.Messages, Is.Empty);
            Assert.That(Saved("application:plate-printing").Look.Colorants, Is.EqualTo(PresentationColorants.SpotColors));
        }

        // ===== The page =====

        /// <summary>
        /// The page has the colors of the output: those of the medium of the look, and for a content without the map those of the paper in a print
        /// and those of the display in a PDF.
        /// </summary>
        [Test]
        public void PageHasTheColorsOfTheOutput()
        {
            Edit(Recipe.ProcessTonesId);
            Panel.Decide();
            Window.ShowPageCommand.Execute(null);
            foreach ((PresentationDevice device, PrintFormat format, PresentationMedium medium) in new[] {
                (PresentationDevice.Display, PrintFormat.Pdf, PresentationMedium.Display), (PresentationDevice.Printer, PrintFormat.Raster, PresentationMedium.Display),
                (PresentationDevice.Printer, PrintFormat.Raster, PresentationMedium.Paper), (PresentationDevice.Printer, PrintFormat.Pdf, PresentationMedium.Paper),
            }) {
                Panel.Find(device).Select();
                foreach (PrintContent content in new[] { PrintContent.Descriptions, PrintContent.PunchCards, PrintContent.CoursesAndMap }) {
                    Panel.Select(content, format);
                    if (content == PrintContent.CoursesAndMap)
                        Choose(Panel.MediumStep, medium);
                    Window.UpdateStateOnIdle();
                    Assert.That((Panel.Recipe.PresentationDevice, Window.IsPageShown, Window.Page.HasPages), Is.EqualTo((device, true, true)));
                    bool isOnPaper = (content == PrintContent.CoursesAndMap) ? medium == PresentationMedium.Paper : format == PrintFormat.Raster;
                    Assert.That(Window.Page.ColorConverter, Is.SameAs(isOnPaper ? PaperColorConverter.Instance : DisplayColorConverter.Instance), device + " " + content + " " + format);
                }
            }
        }

        // ===== The texts =====

        /// <summary>
        /// Each text that the panel, the toolbar and the menu name is among the English and the Finnish texts of the user interface, with a place
        /// for each of its values.
        /// </summary>
        [Test]
        public void TextsExist()
        {
            HashSet<TextReference> texts = new HashSet<TextReference>();
            Edit(Recipe.ScreenedLaserPrintingId);
            AddTexts(texts);
            Panel.Decide();
            foreach (PresentationDevice device in Enum.GetValues<PresentationDevice>().Reverse()) {
                Panel.Find(device).Select();
                AddTexts(texts);
            }
            Choose(Panel.ColorantsStep, PresentationColorants.SpotColors);
            AddTexts(texts);
            Choose(Panel.MapColorsStep, PresentationMapColors.IofColors);
            Panel.ContentStep.MapPart.IsIncluded = Panel.ContentStep.HasControlDescriptions = false;
            Panel.ContentStep.HasMapExchangesOnOneMap = true;
            Panel.ContentStep.HasSelectedCourses = true;
            Panel.ContentStep.SelectCourses(new[] { openEvent.FindCourse("Course 1") }, new Dictionary<Id<Course>, VariationChoices>());
            AddTexts(texts);
            foreach ((PrintContent content, PrintFormat format) in new[] { (PrintContent.Courses, PrintFormat.Gpx), (PrintContent.CoursesAndMap, PrintFormat.Pdf), (PrintContent.CoursesAndMap, PrintFormat.Raster) }) {
                Panel.Select(content, format);
                AddTexts(texts);
                foreach (bool isAsked in new[] { false, true }) {
                    foreach (RecipeStepViewModel step in Panel.Steps.Where(step => step.IsConcerned))
                        Ask(step.Step, isAsked);
                    AddTexts(texts);
                }
            }
            Panel.DestinationTab.Files.FileName = "waypoints";
            AddTexts(texts);
            Panel.Name = "Web";
            AddTexts(texts);
            Panel.Name = "Export for Plate Printing";
            Panel.SaveCommand.Execute(null);
            AddTexts(texts);
            SaveAs("Evening", Recipe.ProcessTonesId);
            Panel.Name = "Export for Plate Printing";
            AddTexts(texts);
            Window.NewRecipeCommand.Execute(null);
            AddTexts(texts);
            Panel.AsksConfirmation = true;
            Window.RunRecipeCommand.Execute(null);
            AddTexts(texts);
            Panel.ToggleStepColumnCommand.Execute(null);
            AddTexts(texts);
            Panel.ToggleAllStepsCommand.Execute(null);
            AddTexts(texts);

            foreach (RouteCase route in RouteCase.All) {
                route.OpenPanel(openEvent, null);
                AddTexts(texts);
                if (Panel.PageTab.LargePrintAreaQuestion.IsConcerned)
                    Panel.PageTab.PrintAreaIndex = 1;
                if (Panel.PageTab.WidePageQuestion.IsConcerned)
                    Panel.PageTab.TurnsWidePage = true;
                if (Panel.DestinationTab.Job.HasChoices)
                    Panel.DestinationTab.Job.Copies = 2;
                if (Panel.DestinationTab.Files.Folder.HasChoices) {
                    Panel.DestinationTab.Files.Folder.BaseFolderIndex = (int)BaseFolder.MapFile;
                    Panel.DestinationTab.Files.Folder.FolderPath = "new";
                }
                if (Panel.FormatTab.FormatSettings.WorldFileQuestion.IsConcerned)
                    Panel.FormatTab.FormatSettings.WorldFile = true;
                Panel.ToggleAllStepsCommand.Execute(null);
                AddTexts(texts);
            }
            texts.UnionWith(new[] { new TextReference("Recipe_fileIsWritten", ""), new TextReference("Recipe_filesAreWritten", 2, ""), new TextReference("Recipe_isSentForPrinting", "") });

            Assert.That(texts.Count(text => text.Key != null), Is.GreaterThan(150));
            UserInterfaceTexts.AssertExist(texts);
        }

        // The texts that the panel, the toolbar, the menu and the status bar name now.
        private void AddTexts(HashSet<TextReference> texts)
        {
            Window.UpdateStateOnIdle();
            texts.UnionWith(new[] { Window.RunName, Window.RunTip, Window.SelectedName, Panel.RunName, Panel.ShowStepsName, Panel.StepColumnName, Panel.RecipeName, Panel.SaveName, Panel.RestoreName, Panel.MapColorsStep.MapColorCounts, Panel.ContentStep.AllCoursesChoice });
            texts.UnionWith(Window.LookDescription.Concat(Panel.Effects).Concat(Panel.DepthReductionStep.Methods));
            foreach (RecipeMenuEntry entry in Window.RecipeMenu.Where(entry => !entry.IsLine))
                texts.UnionWith(entry.Description.Append(entry.Name).Append(entry.Mark ?? entry.Name));
            foreach (RecipePanelStepViewModel step in Panel.Steps.Append<RecipePanelStepViewModel>(Panel.ConfirmationStep))
                texts.UnionWith(step.Summary.Append(step.Title).Append(step.StateName).Append(step.Note ?? step.Title));
            foreach (RecipeQuestionViewModel question in Panel.Steps.SelectMany(step => step.Questions).Where(question => question.IsConcerned))
                texts.UnionWith(question.DescribeAnswer().Concat(new[] { question.FlagName, question.FlagTip, question.Title ?? question.FlagName, question.Note ?? question.FlagName }));
            foreach (PrintAndExportOption option in Panel.Steps.OfType<RecipeOptionsStepViewModel>().SelectMany(step => step.Options).Concat(Panel.MapColorsStep.ShadeTables).Concat(Panel.ContentStep.Contents).Append(Panel.ContentStep.SelectedCoursesOption).Concat(Panel.DestinationTab.Devices).Concat(Panel.DestinationTab.Connections).Concat(Panel.FindFormats()))
                texts.UnionWith(new[] { option.Name, option.Description ?? option.Name, option.Obstacle ?? option.Name, option.Aside ?? option.Name });
            texts.UnionWith(Panel.DestinationTab.Files.FileDivisions.Select(division => division.Name).Append(Panel.DestinationTab.TargetDevice.Effect));
            texts.UnionWith(Panel.FormatTab.Groups.SelectMany(group => new[] { group.Title, group.Description }).OfType<TextReference>());
            texts.UnionWith(new[] { Panel.PageTab.TurnName, Panel.DestinationTab.Files.Folder.PathPlaceholder ?? Panel.RecipeName, Panel.ColorantsStep.Remark ?? Panel.RecipeName });
        }

        /// <summary>
        /// The texts of the panel have no word for a route, and tell by what an option is available and not what a device takes. A drawing makes
        /// pixels and a rasterizing makes screen dots, so no text tells of dots alone. The depth reduction methods have a dialog of their own. The panel
        /// has no check box that asks a step.
        /// </summary>
        /// <param name="file">The file of the language.</param>
        /// <param name="otherWords">The words that the panel does not have.</param>
        [TestCase("UIText.resx", @"\broutes?\b|\btakes? (no|only)\b|depth-reduced|(?<!screen )\bdots\b|\bas a raster\b")]
        [TestCase("UIText.fi.resx", @"\breit(ti|it|in|illä|iltä)\b|\bei ota\b|\bottaa\b|typistetty tiff|(?<!kuva|rasteri|reitti)piste(et|itä|iden)|\bdataa?\b|\brasterina?\b")]
        public void TextsHaveOneMeaningForAWord(string file, string otherWords)
        {
            string views = Path.Combine(OpenEvent.FindSources(), "AvPurplePen", "Views");
            HashSet<string> keysOfViews = Directory.GetFiles(Path.Combine(views, "PrintAndExport"), "*.axaml").Concat(Directory.GetFiles(views, "Recipe*.axaml"))
                .SelectMany(view => Regex.Matches(File.ReadAllText(view), @"resx:Localize (\w+)")).Select(match => match.Groups[1].Value).ToHashSet();
            KeyValuePair<string, string>[] texts = UserInterfaceTexts.Read(file).Where(text => keysOfViews.Contains(text.Key) || Regex.IsMatch(text.Key, "^(PrintAndExport|Recipe(Step|Question|MainQuestion|QuestionState|Condition|Decision|Value)?)_")).ToArray();
            Assert.That(texts, Has.Length.GreaterThan(250));
            Assert.That(texts.Where(text => Regex.IsMatch(text.Value, otherWords, RegexOptions.IgnoreCase)), Is.Empty);
        }

        /// <summary>
        /// The heading of each question is a name, and not a question. A direct connection has a job and not a file.
        /// </summary>
        /// <param name="file">The file of the language.</param>
        /// <param name="headings">The headings of the main questions, in the order in which the user sees them.</param>
        [TestCase("UIText.resx", "Exported Content, Presentation Device, Connection, File Format, Job Format, Medium, Map Colors, Colorants, Rasterizing, Depth Reduction Methods, Sheet Size, Fit to the Page, Image Orientation")]
        [TestCase("UIText.fi.resx", "Vietävä sisältö, Esityslaite, Yhteystapa, Tiedostomuoto, Työn muoto, Esitysmuoto, Karttavärit, Väriaineet, Rasterointi, Typistysmenetelmät, Arkin koko, Sovitus sivulle, Kuvan suunta")]
        public void HeadingsAreNames(string file, string headings)
        {
            Dictionary<string, string> texts = UserInterfaceTexts.Read(file);
            SortedDictionary<(RecipeQuestion Question, string Key), string> ofMainQuestions = new SortedDictionary<(RecipeQuestion Question, string Key), string>();
            foreach (RouteCase route in RouteCase.All) {
                route.OpenPanel(openEvent, null);
                foreach (RecipeQuestionViewModel question in Panel.Steps.SelectMany(step => step.Questions).Where(question => question.IsConcerned && question.Title != null)) {
                    string heading = texts[question.Title!.Key!];
                    Assert.That(heading, Does.Not.Contain("?"), route + ": " + question.Question);
                    if (question.IsMain)
                        ofMainQuestions[(question.Question, question.Title.Key!)] = heading;
                }
                if (Panel.FormatTab.FormatQuestion.IsConcerned)
                    Assert.That(Panel.FormatTab.FormatQuestion.Title!.Key, Is.EqualTo((route.Format == PrintFormat.Raster) ? "RecipeMainQuestion_JobFormat" : "RecipeMainQuestion_Format"), route.ToString());
            }
            Assert.That(string.Join(", ", ofMainQuestions.Values), Is.EqualTo(headings));
        }

        /// <summary>A page is the paper with the print area on it, and an image is the print area alone. The texts of each format of the drawings have the word of the format.</summary>
        [Test]
        public void TextsTellPagesFromImages()
        {
            Dictionary<string, string>[] languages = UserInterfaceTexts.Files.Select(UserInterfaceTexts.Read).ToArray();
            foreach (RouteCase route in RouteCase.All.Where(route => route.Start.Content == PrintContent.CoursesAndMap && !route.HasData)) {
                route.OpenPanel(openEvent, null);
                Panel.PageTab.TurnsWidePage = true;
                string[] texts = Panel.Effects.Concat(Step(RecipeStep.Page).Summary).Append(Panel.PageTab.TurnName).Append(Panel.PageTab.Questions.Single(question => question.IsMain).Title!).SelectMany(text => languages.Select(language => language.GetValueOrDefault(text.Key!, ""))).ToArray();
                bool isImage = route.Format is PrintFormat.Png or PrintFormat.Jpeg or PrintFormat.Gif or PrintFormat.SeparatedTiff;
                string own = isImage ? "^(images?|kuva.*)$" : "^(pages?|sivu.*)$", other = isImage ? "^(pages?|sivu.*)$" : "^(images?|kuva.*)$";
                string[] words = texts.SelectMany(text => Regex.Split(text.ToLowerInvariant(), @"\W+")).ToArray();
                Assert.That((words.Count(word => Regex.IsMatch(word, own)) >= 6, words.Any(word => Regex.IsMatch(word, other))), Is.EqualTo((true, false)), route + ": " + string.Join(" | ", texts));
            }
        }

        // ===== Helpers =====

        private IEnumerable<RecipeStep> MovedSteps => Panel.Steps.Where(step => step.HasMoved).Select(step => step.Step);

        private IEnumerable<string> KeysOfTheUser => OpenEvent.Recipes.All.Where(recipe => recipe.Id == null).Select(recipe => recipe.Key);

        private static string? ObstacleOf(RecipeOptionsStepViewModel step, object value)
        {
            return UserInterfaceTexts.InEnglish(step.Options.Single(candidate => candidate.Name.Key == "Recipe_" + value).Obstacle);
        }

        // Answers the dialog of the depth reduction methods, which the step opens.
        // answer: changes the dialog, and tells whether the user accepts it.
        private async Task AnswerMethodsDialogAsync(Func<DepthReductionMethodsDialogViewModel, bool> answer)
        {
            openEvent.Answer = dialog => Task.FromResult(answer((DepthReductionMethodsDialogViewModel)dialog));
            await Panel.DepthReductionStep.EditMethodsCommand.ExecuteAsync(null);
        }

        // Gives the recipe an AM screen for the lines, by the dialog of the methods.
        // methods: the methods that come of it.
        private async Task ChooseMethodsAsync(DepthReductionMethods methods)
        {
            await AnswerMethodsDialogAsync(dialog => {
                DepthReductionMethodRow lines = dialog.Rows[1];
                lines.IsAmScreen = true;
                (lines.Frequency, lines.Angle, lines.MethodName) = (150, 45, "Fine");
                return true;
            });
            Assert.That(Panel.Recipe.DepthReductionMethods, Is.EqualTo(methods));
        }

        // Checks the request of the recipe, the look that the map view shows, and the button that runs the recipe.
        // look: the look.
        // format: the format, which tells the connection.
        // runName: the text of the button.
        private PrintAndExportRequest AssertRequest(MapPresentation look, PrintFormat format, string runName)
        {
            PrintAndExportRequest request = Panel.CreateRequest();
            Assert.That(request.Presentation, Is.EqualTo(look));
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(request.Presentation));
            Assert.That((request.Connection, request.Format, Window.RunName.ToString()), Is.EqualTo((RecipePanelOptions.ConnectionOf(format), format, runName)));
            return request;
        }

        // Checks what the button that saves does.
        private void AssertSaving(string name, bool canSave)
        {
            Assert.That((Panel.SaveName.Key, Panel.SaveCommand.CanExecute(null)), Is.EqualTo((name, canSave)));
        }
    }
}
