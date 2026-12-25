// RecipePanelTests.cs
//
// Tests of the recipe panel, in which the user changes the selected recipe and saves it.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Opens the panel on an event as the user does, and reads the request of the recipe, what the map view and the toolbar show, and what
    /// the user settings keep.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class RecipePanelTests
    {
        private OpenEvent openEvent = null!;
        private Queue<MessageBoxButton> answers = null!;

        /// <summary>Opens the event.</summary>
        [SetUp]
        public async Task OpenTheEvent()
        {
            openEvent = await OpenEvent.OpenAsync(new StandInPrinting(printUsingPdf: true));
            answers = new Queue<MessageBoxButton>();
            openEvent.Answer = dialog => {
                ((MessageBoxDialogViewModel)dialog).ChosenButton = answers.Dequeue();
                return Task.FromResult(true);
            };
        }

        /// <summary>Closes the event.</summary>
        [TearDown]
        public void CloseTheEvent()
        {
            openEvent.Dispose();
        }

        // ===== The steps =====

        /// <summary>
        /// A choice in each step changes the request of the recipe, and the map view shows its look at once. The button has the name of the
        /// recipe while only answers have changed, and then what the recipe does to its destination, with dots while the application asks
        /// something. The event does not change.
        /// </summary>
        [Test]
        public async Task EachStepChangesTheRequestTheMapAndTheButton()
        {
            Edit(Recipe.ProcessTonesId);
            AssertRequest(MapPresentation.ProcessTones, "file:pdf", "Recipe_withDots(Export in Process Tones)");

            Panel.ContentStep.HasAllControls = true;
            Panel.ContentStep.HasMapExchangesOnOneMap = true;
            Panel.ContentStep.HasControlDescriptions = false;
            MapPresentation look = MapPresentation.ProcessTones with { HasControlDescriptions = false };
            PrintAndExportRequest request = AssertRequest(look, "file:pdf", "Recipe_withDots(Export in Process Tones)");
            Assert.That((request.Courses.HasAllControls, request.Courses.IsAllCourses, request.ContentSettings.HasMapExchangesOnOneMap), Is.EqualTo((true, true, true)));

            Choose(Panel.MapColorsStep, PresentationMapColors.IofColors);
            Panel.MapColorsStep.ShadeTables[1].IsSelected = true;
            look = look with { MapColors = PresentationMapColors.IofColors, ShadeTableId = "iof-2024" };
            AssertRequest(look, "file:pdf", "Recipe_withDots(Recipe_printOrExport)");

            Choose(Panel.RasterizingStep, PresentationRasterizer.NotPurplePen);
            look = look with { Rasterizer = PresentationRasterizer.NotPurplePen };
            AssertRequest(look, "file:separated-tiff", "Recipe_withDots(Recipe_printOrExport)");
            DepthReductionMethods methods = new DepthReductionMethods(new Dictionary<InkUse, DepthReductionMethod> { { InkUse.Lines, ThresholdMethod.AmScreen("Fine", 150, 45, SpotFunction.Euclidean) } }, null, null);
            await ChooseMethodsAsync(methods);
            look = look with { DepthReductionMethods = methods };
            AssertRequest(look, "file:separated-tiff", "Recipe_withDots(Recipe_printOrExport)");

            Choose(Panel.RasterizingStep, PresentationRasterizer.Device);
            look = look with { Rasterizer = PresentationRasterizer.Device, DepthReductionMethods = DepthReductionMethods.None };
            Choose(Panel.ColorantsStep, PresentationColorants.Rgb);
            look = look with { Colorants = PresentationColorants.Rgb };
            Choose(Panel.MediumStep, PresentationMedium.Display);
            look = look with { Medium = PresentationMedium.Display };
            Panel.DestinationTab.Printers.Single().IsSelected = true;
            Panel.PageTab.TurnsWidePage = true;
            Panel.PageTab.PrintAreaIndex = 1;
            Panel.JobTab.Copies = 3;
            request = AssertRequest(look, "printer", "Recipe_withDots(Recipe_printOrExport)");
            Assert.That((request.Route, request.RouteSettings.TurnsWidePage, request.RouteSettings.CropsLargePrintArea, request.RouteSettings.Copies), Is.EqualTo(("system-raster", true, false, 3)));

            Step(RecipeStep.Destination).AsksEachTime = false;
            AssertRequest(look, "printer", "Recipe_withDots(Recipe_print)");
            foreach (RecipeStepViewModel step in Panel.Steps.Where(step => step.IsAsked).ToArray())
                step.AsksEachTime = false;
            AssertRequest(look, "printer", "Recipe_print");
            Panel.AsksConfirmation = true;
            AssertRequest(look, "printer", "Recipe_withDots(Recipe_print)");
            Panel.AsksConfirmation = false;

            Destination("file:image").IsSelected = true;
            Panel.FilesTab.Subfolder = "web";
            Panel.FormatTab.ImageResolutionText = "150";
            request = AssertRequest(look, "file:image", "Recipe_export");
            Assert.That((request.RouteSettings.Subfolder, request.RouteSettings.ImageResolution, request.RouteSettings.TurnsWidePage), Is.EqualTo(("web", 150F, true)));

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
            Panel.SelectedStep = Panel.ColorantsStep;
            Choose(Panel.ColorantsStep, PresentationColorants.SpotColors);
            Assert.That((Panel.Recipe.Look.Rasterizer, Panel.Recipe.Destination), Is.EqualTo((PresentationRasterizer.Device, "printer")));
            Assert.That(MovedSteps, Is.EqualTo(new[] { RecipeStep.Rasterizing, RecipeStep.Destination, RecipeStep.Route }));
            Assert.That(Shown.Drawing.ScreenedView, Is.Null);

            Panel.SelectedStep = Panel.RasterizingStep;
            Assert.That(MovedSteps, Is.EqualTo(new[] { RecipeStep.Destination, RecipeStep.Route }));
            Assert.That(ObstacleOf(Panel.RasterizingStep, PresentationRasterizer.NotPurplePen), Is.EqualTo(TextReference.Literal(MiscText.NotPurplePenRasterizesOnlyCmyk)));
            Assert.That(ObstacleOf(Panel.MapColorsStep, PresentationMapColors.IofColors), Is.Null, "the map colors are before the colorants");
            Assert.That(Destination("file:svg").Obstacle, Is.EqualTo(TextReference.Literal(MiscText.RouteTakesNoSpotColors)));
            Assert.That(Destination("file:separated-tiff").IsAvailable, Is.False);

            // A radio button that another one unchecks selects nothing.
            Panel.ColorantsStep.Options[0].IsSelected = false;
            Assert.That(Panel.Recipe.Look.Colorants, Is.EqualTo(PresentationColorants.SpotColors));

            Select(Recipe.PlatePrintingId);
            Assert.That(MovedSteps, Is.Empty);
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
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(MapPresentation.ScreenedLaserPrinting with { Id = null, DepthReductionMethods = methods }));
            Assert.That(Panel.DepthReductionStep.Methods.Select(text => text.ToString()), Is.EqualTo(new[] {
                "Recipe_methodOf(DepthReductionMethodsDialog_Lines, Fine)",
                "Recipe_methodOf(Recipe_useOfIofColor(DepthReductionMethodsDialog_Lines, " + MapColorAnswerOption.NameOf(IofColor.FromName("Brown 100%")) + "), Finer)",
            }));

            Choose(Panel.RasterizingStep, PresentationRasterizer.Device);
            Assert.That((Panel.DepthReductionStep.IsConcerned, Panel.DepthReductionStep.Note!.Key), Is.EqualTo((false, "Recipe_deviceMakesTheDots")));
            Choose(Panel.RasterizingStep, PresentationRasterizer.NotPurplePen);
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
            Assert.That((Panel.MapColorsStep.HasIofColors, Panel.ColorantsStep.Remark), Is.EqualTo((false, (TextReference?)null)), "the own numbers of the map have no shades");

            Choose(Panel.MapColorsStep, PresentationMapColors.IofColors);
            TextReference purple = MapColorAnswerOption.NameOf(IofColor.Purple);
            Assert.That(Panel.MapColorsStep.HasIofColors, Is.True);
            Assert.That(((TextReference)Panel.ColorantsStep.Remark!.Arguments[0]).Arguments, Is.EqualTo(new object[] { purple, TextReference.Literal(ownColor) }));
            Panel.MapColorsStep.ShadeTables[1].IsSelected = true;
            Assert.That(((TextReference)Panel.ColorantsStep.Remark!.Arguments[0]).Arguments, Is.EqualTo(new object[] { TextReference.Literal(ownColor) }));
            Choose(Panel.ColorantsStep, PresentationColorants.Rgb);
            Assert.That(Panel.ColorantsStep.Remark, Is.Null, "RGB shows the shades");
        }

        /// <summary>
        /// A recipe can decide to take all the courses. Single courses belong to the event, so the application always asks them, and the panel
        /// remembers the last ones for each recipe.
        /// </summary>
        [Test]
        public void SingleCoursesAreAlwaysAsked()
        {
            Edit(Recipe.ProcessTonesId);
            RecipeContentStepViewModel step = Panel.ContentStep;
            step.AsksEachTime = false;
            Assert.That((step.HasAllCourses, step.CanDecide, step.IsDecided), Is.EqualTo((true, true, true)));
            Panel.SaveCommand.Execute(null);

            step.HasSelectedCourses = true;
            Assert.That((step.HasAllCourses, step.CanDecide, step.IsAsked), Is.EqualTo((false, false, true)));
            step.SelectCourses(new[] { openEvent.FindCourse("Course 1") }, new Dictionary<Id<Course>, VariationChoices>());
            Assert.That(Panel.CreateRequest().Courses.CourseIds, Is.EqualTo(new[] { openEvent.FindCourse("Course 1") }));
            Assert.That(step.Summary.First().Key, Is.EqualTo("PrintAndExport_oneCourse"));
            Assert.That(IsChanged, Is.True, "the saved recipe does not ask the courses");
            Panel.SaveCommand.Execute(null);

            Select(Recipe.PlatePrintingId);
            Assert.That(Panel.CreateRequest().Courses.IsAllCourses, Is.True);
            Edit(Recipe.ProcessTonesId);
            Assert.That(Panel.CreateRequest().Courses.CourseCount, Is.EqualTo(1));
            Assert.That(UserSettings.Current.Recipes.ToJsonString(), Does.Not.Contain("Course 1"));

            step.HasAllCourses = true;
            Assert.That((step.CanDecide, Panel.CreateRequest().Courses.IsAllCourses), Is.EqualTo((true, true)));
            step.AsksEachTime = false;
            Assert.That(step.IsDecided, Is.True);
        }

        /// <summary>The name of the file belongs to the event, so the recipe does not have it.</summary>
        [Test]
        public void NameOfTheFileStaysWithTheEvent()
        {
            Edit(Recipe.ProcessTonesId);
            Destination("file:gpx").IsSelected = true;
            Assert.That(Panel.FilesTab.FileName, Is.EqualTo("GRC"));
            Panel.FilesTab.FileName = "waypoints";
            Panel.FormatTab.WaypointPrefix = "W";
            PrintAndExportRequest request = Panel.CreateRequest();
            Assert.That((request.RouteSettings.FileName, request.RouteSettings.WaypointPrefix), Is.EqualTo(("waypoints", "W")));
            Assert.That(Panel.FilesTab.FileName, Is.EqualTo("waypoints"));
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
            Assert.That(Panel.ContentStep.Summary.First(), Is.EqualTo(Panel.ContentStep.AllCoursesChoice));
            Panel.ContentStep.HasSelectedCourses = true;

            string copy = Path.Combine(openEvent.Folder, "copy.ppen");
            File.Copy(Path.Combine(openEvent.Folder, "GRC.ppen"), copy);
            Assert.That(await openEvent.Controller.LoadNewFile(copy), Is.True);
            Window.UpdateStateOnIdle();
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(MapPresentation.PlatePrinting with { Id = null, Colorants = PresentationColorants.Rgb }));
            Assert.That((Panel.IsShown, Panel.ContentStep.HasAllCourses, Panel.ContentStep.AllCoursesChoice), Is.EqualTo((true, true, courses)));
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
            Destination("file:image").IsSelected = true;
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
            Assert.That(Saved("user:Web maps").Look, Is.EqualTo(MapPresentation.PlatePrinting with { Id = null, Colorants = PresentationColorants.Rgb }));

            // The same recipe
            Choose(Panel.MediumStep, PresentationMedium.Display);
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
            Choose(Panel.MediumStep, PresentationMedium.Display);
            Assert.That((Panel.CanRename, Panel.EditNameCommand.CanExecute(null)), Is.EqualTo((false, false)), "the recipe has changes");
            Panel.RevertCommand.Execute(null);

            Panel.SelectedStep = Panel.MediumStep;
            Panel.Name = "Night";
            Panel.RenameCommand.Execute(null);
            Assert.That((Panel.IsShown, Panel.SelectedStep, Panel.Name, Panel.RecipeName.ToString()), Is.EqualTo((true, (RecipeStepViewModel)Panel.MediumStep, "Night", "Night")));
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
        /// A new recipe has nothing chosen and asks each step. A choice decides its step, and shows in the map. The recipe has no name before the
        /// user saves it, and it stays while another recipe is selected.
        /// </summary>
        [Test]
        public void NewRecipeAsksWhatTheUserHasNotDecided()
        {
            Window.NewRecipeCommand.Execute(null);
            Assert.That((Panel.IsShown, Panel.Name, Panel.RecipeName.Key, Window.RunName.ToString()), Is.EqualTo((true, "", "Recipe_unnamed", "Recipe_withDots(Recipe_printOrExport)")));
            Assert.That(Panel.Steps.Where(step => step.IsConcerned).All(step => step.AsksEachTime && step.IsUntouched), Is.True);
            Assert.That(Panel.MediumStep.Options.Any(option => option.IsSelected), Is.False);
            Assert.That(Panel.MediumStep.Summary.Single().Key, Is.EqualTo("Recipe_isAskedEachTime"));
            AssertSaving("Recipe_saveButton", canSave: false);

            Choose(Panel.MediumStep, PresentationMedium.Display);
            Assert.That((Panel.MediumStep.IsDecided, Panel.MediumStep.IsUntouched), Is.EqualTo((true, false)));
            Assert.That(Shown.Drawing.Presentation.Medium, Is.EqualTo(PresentationMedium.Display));
            Destination("file:image").IsSelected = true;
            Assert.That(Window.RunName.ToString(), Is.EqualTo("Recipe_withDots(Recipe_export)"));

            Select(Recipe.PlatePrintingId);
            Window.UpdateStateOnIdle();
            RecipeMenuEntry unnamed = Window.RecipeMenu.Single(entry => entry.Mark?.Key == "Recipe_isNotSaved");
            unnamed.Command!.Execute(unnamed.Parameter);
            Panel.EditCommand.Execute(null);
            Assert.That((Panel.Recipe.Look.Medium, Panel.Recipe.Destination), Is.EqualTo((PresentationMedium.Display, "file:image")));

            Panel.Name = "Web";
            AssertSaving("Recipe_saveButton", canSave: true);
            Panel.SaveCommand.Execute(null);
            Assert.That(Saved("user:Web").AskedSteps, Is.EqualTo(RecipeSteps.All.Except(new[] { RecipeStep.Medium, RecipeStep.Destination })));
        }

        /// <summary>Changes that the user has not saved stay while another recipe is selected, and go when the application closes.</summary>
        [Test]
        public void ChangesStayWhileAnotherRecipeIsSelected()
        {
            Edit(Recipe.PlatePrintingId);
            Choose(Panel.ColorantsStep, PresentationColorants.Rgb);
            Select(Recipe.ProcessTonesId);
            Assert.That((Panel.IsShown, IsChanged), Is.EqualTo((false, false)));
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(MapPresentation.ProcessTones with { Id = null }));

            Edit(Recipe.PlatePrintingId);
            Assert.That((Panel.Recipe.Look.Colorants, IsChanged), Is.EqualTo((PresentationColorants.Rgb, true)));
            Assert.That(Shown.Drawing.Presentation.Colorants, Is.EqualTo(PresentationColorants.Rgb));
            Assert.That(openEvent.Messages, Is.Empty);
            Assert.That(Saved("application:plate-printing").Look.Colorants, Is.EqualTo(PresentationColorants.SpotColors));
        }

        // ===== The toolbar =====

        /// <summary>
        /// The button that runs the recipe opens the print and export dialog with the content, the destination, the route and the settings of
        /// the recipe with its changes, and with the look that the map view shows. The dialog names the recipe.
        /// </summary>
        [Test]
        public async Task RunOpensTheDialogWithTheChoicesOfTheRecipe()
        {
            Edit(Recipe.ProcessTonesId);
            Destination("file:image").IsSelected = true;
            Panel.PageTab.TurnsWidePage = true;
            Panel.FormatTab.ImageResolutionText = "150";
            Panel.ContentStep.HasMapExchangesOnOneMap = true;
            Panel.ContentStep.HasSelectedCourses = true;
            Panel.ContentStep.SelectCourses(new[] { openEvent.FindCourse("Course 1") }, new Dictionary<Id<Course>, VariationChoices>());
            PrintAndExportRequest expected = Panel.CreateRequest();
            await AssertDialogAsync(expected, TextReference.Literal("Export in Process Tones"));

            Choose(Panel.ColorantsStep, PresentationColorants.Rgb);
            await AssertDialogAsync(Panel.CreateRequest(), new TextReference(null, TextReference.Literal("Export in Process Tones"), new TextReference("Recipe_isChanged")));

            Window.SelectPresetRecipeCommand.Execute(null);
            openEvent.Answer = dialog => {
                Assert.That(((PrintAndExportDialogViewModel)dialog).ContentTab.PresentationName, Is.EqualTo(TextReference.Literal("Default View")));
                return Task.FromResult(false);
            };
            await Window.PrintAndExportCommand.ExecuteAsync(PrintAndExportStart.CourseImages);

            async Task AssertDialogAsync(PrintAndExportRequest request, TextReference name)
            {
                int dialogCount = 0;
                openEvent.Answer = view => {
                    ++dialogCount;
                    PrintAndExportDialogViewModel dialog = (PrintAndExportDialogViewModel)view;
                    PrintAndExportRequest ofDialog = dialog.CreateRequest();
                    Assert.That((ofDialog.Content, ofDialog.Destination, ofDialog.Route), Is.EqualTo((request.Content, request.Destination, request.Route)));
                    Assert.That(ofDialog.Presentation, Is.EqualTo(request.Presentation));
                    Assert.That(SettingsDescription.Of(ofDialog.RouteSettings), Is.EqualTo(SettingsDescription.Of(openEvent.CreateRunner().CompleteSettings(dialog.Route, request.RouteSettings))));
                    Assert.That(SettingsDescription.Of(openEvent, ofDialog), Is.EqualTo(SettingsDescription.Of(openEvent, request)));
                    Assert.That(dialog.ContentTab.PresentationName, Is.EqualTo(name));
                    return Task.FromResult(false);
                };
                await Window.RunRecipeCommand.ExecuteAsync(null);
                Assert.That(dialogCount, Is.EqualTo(1));
            }
        }

        /// <summary>
        /// The button Page shows the preview of the course or the variation that is open in the main window, in the colors of the recipe, on the
        /// routes that have a preview. It tells what prevents the page.
        /// </summary>
        [Test]
        public async Task PageShowsTheOpenCourse()
        {
            List<int> pageCounts = new List<int>();
            openEvent.Answer = view => {
                if (view is PrintPreviewDialogViewModel preview)
                    pageCounts.Add(preview.PrintTarget!.Pages.Count);
                return Task.FromResult(true);
            };
            Select(Recipe.ProcessTonesId);
            openEvent.Controller.SelectTab(Array.IndexOf(openEvent.Controller.GetTabNames(), "Course 1"));
            await Window.ShowPageCommand.ExecuteAsync(null);
            string relay = openEvent.Controller.GetTabNames().Single(name => {
                openEvent.Controller.SelectTab(Array.IndexOf(openEvent.Controller.GetTabNames(), name));
                return openEvent.Controller.HasVariations;
            });
            openEvent.Controller.SelectTab(Array.IndexOf(openEvent.Controller.GetTabNames(), relay));
            object[] variations = openEvent.Controller.GetVariations();
            await Window.ShowPageCommand.ExecuteAsync(null);
            openEvent.Controller.CurrentVariation = variations.Last();
            await Window.ShowPageCommand.ExecuteAsync(null);
            Assert.That(pageCounts, Is.EqualTo(new[] { 1, variations.Length - 1, 1 }));

            Panel.EditCommand.Execute(null);
            Choose(Panel.MapColorsStep, PresentationMapColors.IofColors);
            await Window.ShowPageCommand.ExecuteAsync(null);
            Assert.That(pageCounts, Has.Count.EqualTo(3));
            Assert.That(openEvent.Messages, Has.Count.EqualTo(1), "the map colors are not identified");

            Destination("file:gpx").IsSelected = true;
            Assert.That(Window.ShowPageCommand.CanExecute(null), Is.False);
            Destination("file:pdf").IsSelected = true;
            Assert.That(Window.ShowPageCommand.CanExecute(null), Is.True);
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
            Choose(Panel.ColorantsStep, PresentationColorants.SpotColors);
            AddTexts(texts);
            Choose(Panel.MapColorsStep, PresentationMapColors.IofColors);
            Panel.ContentStep.HasBaseMap = Panel.ContentStep.HasControlDescriptions = false;
            Panel.ContentStep.HasMapExchangesOnOneMap = true;
            Panel.ContentStep.HasSelectedCourses = true;
            Panel.ContentStep.SelectCourses(new[] { openEvent.FindCourse("Course 1") }, new Dictionary<Id<Course>, VariationChoices>());
            AddTexts(texts);
            Destination("file:gpx").IsSelected = true;
            AddTexts(texts);
            foreach (string destination in new[] { "file:pdf", "printer" }) {
                Destination(destination).IsSelected = true;
                Step(RecipeStep.Destination).AsksEachTime = false;
                AddTexts(texts);
            }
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

            texts.UnionWith(texts.SelectMany(text => text.Arguments).OfType<TextReference>().ToArray());
            texts.UnionWith(texts.SelectMany(text => text.Arguments).OfType<TextReference>().ToArray());
            Assert.That(texts.Count(text => text.Key != null), Is.GreaterThan(80));
            foreach (string file in new[] { "UIText.resx", "UIText.fi.resx" }) {
                Dictionary<string, string> language = XDocument.Load(Path.Combine(OpenEvent.FindSources(), "AvPurplePen", file)).Root!.Elements("data")
                    .ToDictionary(data => data.Attribute("name")!.Value, data => data.Element("value")!.Value);
                foreach (TextReference text in texts.Where(text => text.Key != null)) {
                    Assert.That(language, Does.ContainKey(text.Key!), file);
                    Assert.That(Regex.Matches(language[text.Key!], @"\{\d\}").Select(match => match.Value).Distinct().Count(), Is.EqualTo(text.Arguments.Count), text.Key);
                }
            }
        }

        // The texts that the panel, the toolbar, the menu and the status bar name now.
        private void AddTexts(HashSet<TextReference> texts)
        {
            Window.UpdateStateOnIdle();
            texts.UnionWith(new[] { Window.RunName, Window.SelectedName, Panel.RecipeName, Panel.SaveName, Panel.RestoreName, Panel.MapColorsStep.MapColorCounts, Panel.ContentStep.AllCoursesChoice });
            texts.UnionWith(Window.LookDescription.Concat(Panel.Effects).Concat(Panel.DepthReductionStep.Methods));
            foreach (RecipeMenuEntry entry in Window.RecipeMenu.Where(entry => !entry.IsLine))
                texts.UnionWith(entry.Description.Append(entry.Name).Append(entry.Mark ?? entry.Name));
            foreach (RecipeStepViewModel step in Panel.Steps)
                texts.UnionWith(step.Summary.Append(step.Title).Append(step.StateName).Append(step.Note ?? step.Title));
            foreach (PrintAndExportOption option in Panel.Steps.OfType<RecipeOptionsStepViewModel>().SelectMany(step => step.Options).Concat(Panel.MapColorsStep.ShadeTables).Concat(Destinations).Concat(Panel.RouteTab.Routes))
                texts.UnionWith(new[] { option.Name, option.Description ?? option.Name, option.Obstacle ?? option.Name });
            texts.Add(Panel.ColorantsStep.Remark ?? Panel.RecipeName);
        }

        // ===== Helpers =====

        private MainWindowViewModel Window => openEvent.ViewModel;

        private RecipePanelViewModel Panel => Window.RecipePanel;

        // What the map view shows.
        private MapDisplay Shown => Window.MapDisplay!;

        // Has the selected recipe changes that are not saved? The button that saves by the name of the recipe tells it.
        private bool IsChanged => Window.SelectedName.Arguments.Count > 1;

        private IEnumerable<RecipeStep> MovedSteps => Panel.Steps.Where(step => step.HasMoved).Select(step => step.Step);

        private IEnumerable<string> KeysOfTheUser => OpenEvent.Recipes.All.Where(recipe => recipe.Id == null).Select(recipe => recipe.Key);

        private IEnumerable<PrintAndExportOption> Destinations => Panel.DestinationTab.Printers.Concat(Panel.DestinationTab.PageFiles).Concat(Panel.DestinationTab.DataFiles);

        private static Recipe Saved(string key)
        {
            return OpenEvent.Recipes.Find(key);
        }

        private RecipeStepViewModel Step(RecipeStep step)
        {
            return Panel.Steps.Single(candidate => candidate.Step == step);
        }

        // Selects a preset recipe, which hides the panel.
        private void Select(string id)
        {
            Window.SelectPresetRecipeCommand.Execute(id);
            Assert.That(Panel.IsShown, Is.False);
        }

        // Selects a preset recipe and shows its steps.
        private void Edit(string id)
        {
            Select(id);
            Panel.EditCommand.Execute(null);
            Assert.That((Panel.IsShown, Panel.SelectedStep), Is.EqualTo((true, (RecipeStepViewModel)Panel.ContentStep)));
        }

        // Saves a preset recipe as a recipe of the user, whose steps the panel then shows.
        private void SaveAs(string name, string id)
        {
            Edit(id);
            Panel.Name = name;
            Panel.SaveCommand.Execute(null);
            Assert.That(Saved("user:" + name), Is.Not.Null);
        }

        // Selects a value in a step of the look.
        private static void Choose(RecipeOptionsStepViewModel step, object value)
        {
            PrintAndExportOption option = step.Options.Single(candidate => candidate.Name.Key == "Recipe_" + value);
            Assert.That(option.Obstacle, Is.Null, value.ToString());
            option.IsSelected = true;
            Assert.That(option.IsSelected, Is.True, value.ToString());
        }

        private static TextReference? ObstacleOf(RecipeOptionsStepViewModel step, object value)
        {
            return step.Options.Single(candidate => candidate.Name.Key == "Recipe_" + value).Obstacle;
        }

        // The option of a destination, by the identifier of the destination.
        private PrintAndExportOption Destination(string id)
        {
            PrintDestination destination = openEvent.CreateRunner().FindRoutes(PrintContent.Courses).Select(route => route.Destination).First(candidate => candidate.Id == id);
            string name = (destination.Kind == PrintDestinationKind.Printer) ? "Printer" : destination.Format.ToString()!;
            return Destinations.Single(option => option.Name.Key == "PrintAndExport_destination_" + name);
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
        // look: the look, with or without the identifier of a presentation of the application.
        // destination: the identifier of the destination.
        // runName: the text of the button.
        private PrintAndExportRequest AssertRequest(MapPresentation look, string destination, string runName)
        {
            PrintAndExportRequest request = Panel.CreateRequest();
            Assert.That(request.Presentation, Is.EqualTo(look with { Id = null }));
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(request.Presentation));
            Assert.That((request.Destination, Window.RunName.ToString()), Is.EqualTo((destination, runName)));
            return request;
        }

        // Checks what the button that saves does.
        private void AssertSaving(string name, bool canSave)
        {
            Assert.That((Panel.SaveName.Key, Panel.SaveCommand.CanExecute(null)), Is.EqualTo((name, canSave)));
        }
    }
}
