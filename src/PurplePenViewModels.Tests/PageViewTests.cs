// PageViewTests.cs
//
// Tests of the page view of the main window, which shows the pages of the open course as they go out with the selected recipe.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;
using PurplePen.ViewModels;
using SkiaSharp;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Presses the button Page, selects recipes and courses and edits the event as the user does, and reads what the main window shows. Course 1
    /// has a tall page and Course 2 a wide one, Exchg has a map exchange, and the relay has variations.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class PageViewTests
    {
        private const float Dpi = 40;

        private OpenEvent openEvent = null!;

        private MainWindowViewModel Window => openEvent.ViewModel;
        private RecipePanelViewModel Panel => Window.RecipePanel;
        private PreviewPage Page => Window.Page.CurrentPage!;

        /// <summary>Opens the event.</summary>
        [SetUp]
        public async Task OpenTheEvent()
        {
            openEvent = await OpenEvent.OpenAsync(new StandInPrinting(printUsingPdf: true));
        }

        /// <summary>Closes the event.</summary>
        [TearDown]
        public void CloseTheEvent()
        {
            openEvent.Dispose();
        }

        // ===== The page follows its sources =====

        /// <summary>
        /// Another page shows when the recipe, the open course or the event changes. It is always the page that the preview of the request of the
        /// recipe has.
        /// </summary>
        /// <param name="change">What changes.</param>
        [Test]
        public void PageFollows([Values("turn", "crop", "colorants", "dots", "destination", "course", "event")] string change)
        {
            OpenCourse("Course 2");
            RequestPreviewTests.SetSmallPage(openEvent, openEvent.FindCourse("Course 2"));
            ShowPageOf(Recipe.ProcessTonesId);
            using SKBitmap before = DrawThePage();

            switch (change) {
                case "turn": Panel.PageTab.TurnsWidePage = true; break;
                case "crop": Panel.PageTab.PrintAreaIndex = 1; break;
                case "colorants": Choose(Panel.ColorantsStep, PresentationColorants.Rgb); break;
                case "dots": Choose(Panel.RasterizingStep, PresentationRasterizer.NotPurplePen); break;
                case "destination": ChooseDestination(PrintFormat.Image); break;
                case "course": OpenCourse("Course 1"); break;
                case "event": MoveAControl(); break;
            }
            Window.UpdateStateOnIdle();
            using SKBitmap after = DrawThePage();
            Assert.That(IsTheSame(before, after), Is.False);

            if (change == "event") {
                openEvent.Controller.Undo();
                Window.UpdateStateOnIdle();
                using SKBitmap undone = DrawThePage();
                Assert.That(IsTheSame(undone, before), Is.True);
            }
        }

        /// <summary>
        /// The page has the dots of the target device of the recipe, also after the user has changed the device in the settings window. When the user
        /// removes the device, the page has the dots of the default one.
        /// </summary>
        [Test]
        public async Task PageFollowsTheTargetDevice()
        {
            OpenCourse("Course 2");
            RequestPreviewTests.SetSmallPage(openEvent, openEvent.FindCourse("Course 2"));
            DeviceProfiles.Write(new DeviceProfile("Kirjuri", 300, 300, Colorant.ProcessColorants));
            ShowPageOf(Recipe.ScreenedLaserPrintingId);
            using SKBitmap ofDefaultDevice = DrawThePage();

            SelectDevice("Kirjuri");
            using SKBitmap ofDevice = DrawThePage();
            Assert.That(IsTheSame(ofDevice, ofDefaultDevice), Is.False);

            await openEvent.EditDevicesAsync(section => section.SelectedDevice!.Resolution = new DeviceResolution(1200, 1200));
            Window.UpdateStateOnIdle();
            using SKBitmap ofChangedDevice = DrawThePage();
            Assert.That(IsTheSame(ofChangedDevice, ofDevice) || IsTheSame(ofChangedDevice, ofDefaultDevice), Is.False);

            await openEvent.EditDevicesAsync(section => section.RemoveDeviceCommand.Execute(null));
            Window.UpdateStateOnIdle();
            using SKBitmap withoutDevice = DrawThePage();
            Assert.That(IsTheSame(withoutDevice, ofDefaultDevice), Is.True);
        }

        /// <summary>
        /// The page shows the paper of the printer, and the status bar tells the two and whether the spread of the printer is measured. The generic
        /// laser printer and plain paper stand in while no device is chosen, and for a device whose spread the user has not given.
        /// </summary>
        [Test]
        public async Task PageShowsThePaperOfThePrinter()
        {
            OpenCourse("Course 2");
            RequestPreviewTests.SetSmallPage(openEvent, openEvent.FindCourse("Course 2"));
            DeviceProfiles.Write(new DeviceProfile("Kirjuri", 600, 600, Colorant.ProcessColorants));
            ShowPageOf(Recipe.ScreenedLaserPrintingId);
            Assert.That(Panel.Recipe.Asks(RecipeStep.Destination), Is.True);
            Assert.That(Window.PrinterOfPage, Is.EqualTo(new TextReference("MainFrame_genericPrinter", "Generic Laser Printer", "Plain Paper")));
            using SKBitmap ofGenericPrinter = DrawThePage();

            SelectDevice("Brother MFC-L9550CDW");
            Assert.That(Window.PrinterOfPage, Is.EqualTo(new TextReference("MainFrame_measuredPrinter", "Brother MFC-L9550CDW", "MultiCopy 100 g/m²")));

            SelectDevice("Kirjuri");
            Assert.That(Window.PrinterOfPage, Is.EqualTo(new TextReference("MainFrame_unmeasuredPrinter", "Kirjuri", "Generic Laser Printer", "Plain Paper")));
            using SKBitmap ofUnmeasuredDevice = DrawThePage();
            Assert.That(IsTheSame(ofUnmeasuredDevice, ofGenericPrinter), Is.True);

            await openEvent.EditDevicesAsync(section => {
                TargetDeviceItem device = section.SelectedDevice!;
                (device.IsMeasured, device.PaperName) = (true, "Paper");
                foreach (ColorantSpreadItem spread in device.Spreads)
                    spread.Across = 40;
            });
            Window.UpdateStateOnIdle();
            Assert.That(Window.PrinterOfPage, Is.EqualTo(new TextReference("MainFrame_measuredPrinter", "Kirjuri", "Paper")));
            using SKBitmap ofMeasuredDevice = DrawThePage();
            Assert.That(IsTheSame(ofMeasuredDevice, ofUnmeasuredDevice), Is.False);

            PressPage();
            Assert.That(Window.PrinterOfPage, Is.Null, "the map shows the dots alone");
            PressPage();
            Assert.That(Window.PrinterOfPage, Is.Not.Null);
            Choose(Panel.RasterizingStep, PresentationRasterizer.Device);
            Assert.That(Window.PrinterOfPage, Is.Null, "the printer makes the dots");
        }

        /// <summary>The generic laser printer and its paper have their names in the language of the user interface, in the status bar and in the list of the devices.</summary>
        [Test]
        public void GenericPrinterFollowsTheLanguage()
        {
            OpenCourse("Course 1");
            ShowPageOf(Recipe.ScreenedLaserPrintingId);
            CultureInfo english = CultureInfo.CurrentUICulture;
            try {
                CultureInfo.CurrentUICulture = new CultureInfo("fi");
                Window.UpdateStateOnIdle();
                Assert.That(Window.PrinterOfPage, Is.EqualTo(new TextReference("MainFrame_genericPrinter", "Tavallinen lasertulostin", "Tavallinen paperi")));
                Assert.That(Panel.DestinationTab.TargetDevice.Device!.Name, Is.EqualTo("Tavallinen lasertulostin"));
            }
            finally {
                CultureInfo.CurrentUICulture = english;
            }
        }

        /// <summary>
        /// The page stays the same object while nothing changes that it shows, so it is not drawn again. The page follows its sources also while the
        /// map shows, from the time when the page shows again.
        /// </summary>
        [Test]
        public void PageStaysWhileItsSourcesStay()
        {
            OpenCourse("Course 1");
            ShowPageOf(Recipe.ProcessTonesId);
            PreviewPage page = Page;
            Window.UpdateStateOnIdle();
            openEvent.Controller.SelectDescriptionLine(4);
            Window.UpdateStateOnIdle();
            Assert.That(openEvent.Controller.GetSelectionDescription(), Has.Length.GreaterThan(1));
            Assert.That(Page, Is.SameAs(page));

            PressPage();
            Assert.That(Window.IsPageShown, Is.False);
            MoveAControl();
            Window.UpdateStateOnIdle();
            Assert.That(Page, Is.SameAs(page));
            PressPage();
            Assert.That(Page, Is.Not.SameAs(page));
        }

        /// <summary>The page has the map as it is after it was loaded again.</summary>
        [Test]
        public void PageFollowsTheMap()
        {
            OpenCourse("Course 1");
            ShowPageOf(Recipe.ProcessTonesId);
            using SKBitmap before = DrawThePage();
            openEvent.Controller.ChangeMapFile(MapType.None, null, openEvent.Controller.MapScale, 0);
            Window.UpdateStateOnIdle();
            using SKBitmap after = DrawThePage();
            Assert.That(IsTheSame(before, after), Is.False);
        }

        // ===== The pages of the course =====

        /// <summary>
        /// The pages are those of the course or of the variation that is open in the main window. The page view goes to the page of a part when the
        /// part opens. A change of the recipe leaves the page that the user has gone to.
        /// </summary>
        [Test]
        public void PagesAreThoseOfTheOpenCourse()
        {
            OpenCourse("Course 1");
            ShowPageOf(Recipe.ProcessTonesId);
            Assert.That((Window.Page.PageCount, Window.Page.HasSeveralPages, Page.CourseDesignator), Is.EqualTo((1, false, new CourseDesignator(openEvent.FindCourse("Course 1")))));

            PressPage();
            Id<Course> exchange = openEvent.FindCourse("Exchg");
            OpenCourse("Exchg");
            openEvent.Controller.SelectPart(1);
            PressPage();
            Assert.That((Window.Page.PageCount, Window.Page.HasSeveralPages, Page.CourseDesignator), Is.EqualTo((2, true, new CourseDesignator(exchange, 1))), "the page view opens at the page of the part");
            Assert.That(Window.Page.PageNumberOfPages.Arguments, Is.EqualTo(new object[] { 2, 2 }));
            Assert.That(Window.Page.PartOfCourse, Is.EqualTo("Part 2"));

            Window.Page.PreviousPageCommand.Execute(null);
            Panel.PageTab.TurnsWidePage = true;
            Window.UpdateStateOnIdle();
            Assert.That(Page.CourseDesignator, Is.EqualTo(new CourseDesignator(exchange, 0)), "the user has gone to the page");
            IReadOnlyList<PreviewPage> pages = Window.Page.Pages;
            foreach (int part in new[] { 0, 1 }) {
                openEvent.Controller.SelectPart(part);
                Window.UpdateStateOnIdle();
                Assert.That(Page, Is.SameAs(pages[part]), "the parts of a course are pages of the same preview");
            }

            openEvent.Controller.SelectPart(-1);
            Panel.ContentStep.HasMapExchangesOnOneMap = true;
            Window.UpdateStateOnIdle();
            Assert.That((Window.Page.PageCount, Page.CourseDesignator, Window.Page.PartOfCourse), Is.EqualTo((1, new CourseDesignator(exchange), "")));
        }

        /// <summary>All the variations of a relay have their pages, and one that is open in the main window has its own.</summary>
        [Test]
        public void VariationsHaveTheirPages()
        {
            EventDB eventDB = openEvent.Controller.GetEventDB();
            Id<Course> relay = eventDB.AllCourseIds.First(id => QueryEvent.HasVariations(eventDB, id));
            OpenCourse(eventDB.GetCourse(relay).name);
            ShowPageOf(Recipe.ProcessTonesId);
            object[] variations = openEvent.Controller.GetVariations();
            Assert.That(Window.Page.PageCount, Is.EqualTo(variations.Length - 1).And.GreaterThan(1), "the first entry is all the variations");

            openEvent.Controller.CurrentVariation = variations.Last();
            Window.UpdateStateOnIdle();
            Assert.That(Window.Page.PageCount, Is.EqualTo(1));
            Assert.That((Page.CourseDesignator.VariationInfo.CodeString, Window.Page.PartOfCourse), Is.EqualTo((openEvent.Controller.CurrentCourseDesignator.VariationInfo.CodeString, variations.Last().ToString())));
        }

        // ===== The map and the page =====

        /// <summary>
        /// The map comes back when the user selects a tool that works on it, wants to see the whole map or course, or selects the default view or a
        /// recipe that has no pages. The button is then disabled for the two last ones. The page view ends a tool.
        /// </summary>
        [Test]
        public void MapComesBackWhenItIsNeeded()
        {
            OpenCourse("Course 1");
            Assert.That(Window.ShowPageCommand.CanExecute(null), Is.False, "the default view has no page");

            ShowPageOf(Recipe.ProcessTonesId);
            Window.AddControlCommand.Execute(null);
            Window.UpdateStateOnIdle();
            Assert.That((Window.IsPageShown, openEvent.Controller.CanCancelMode()), Is.EqualTo((false, true)));
            Assert.That(Window.StatusBarText, Is.EqualTo(openEvent.Controller.StatusText));

            PressPage();
            Assert.That((Window.IsPageShown, openEvent.Controller.CanCancelMode()), Is.EqualTo((true, false)));
            Assert.That(Window.StatusBarText, Is.EqualTo(StatusBarText.PageView));

            foreach (Action needMap in new Action[] { () => Window.ViewEntireMapCommand.Execute(null), () => Window.ViewEntireCourseCommand.Execute(null) }) {
                needMap();
                Assert.That(Window.IsPageShown, Is.False);
                PressPage();
            }

            ChooseDestination(PrintFormat.Gpx);
            Window.UpdateStateOnIdle();
            Assert.That((Window.IsPageShown, Window.ShowPageCommand.CanExecute(null)), Is.EqualTo((false, false)));

            ShowPageOf(Recipe.PlatePrintingId);
            Window.SelectRecipeCommand.Execute(null);
            Window.UpdateStateOnIdle();
            Assert.That((Window.IsPageShown, Window.ShowPageCommand.CanExecute(null)), Is.EqualTo((false, false)));
        }

        /// <summary>
        /// The zoom of the status bar and of the View menu is that of the view that shows. The map has the zoom that it had when it comes back.
        /// </summary>
        [Test]
        public void ZoomIsThatOfTheShownView()
        {
            OpenCourse("Course 1");
            Window.MapZoomFactor = 2;
            ShowPageOf(Recipe.ProcessTonesId);
            List<string?> changed = new List<string?>();
            Window.PropertyChanged += (sender, e) => changed.Add(e.PropertyName);
            Window.Page.ZoomFactor = 0.5F;
            Assert.That(changed, Is.SupersetOf(new[] { nameof(Window.ShownZoomFactor), nameof(Window.ZoomSliderValue) }));
            Assert.That(Window.ShownZoomFactor, Is.EqualTo(0.5F));

            Window.SetZoomCommand.Execute(1.5);
            Assert.That((Window.Page.ZoomFactor, Window.MapZoomFactor), Is.EqualTo((1.5F, 2F)));
            Window.UpdateStateOnIdle();
            Assert.That((Window.Zoom150Checked, Window.Zoom200Checked), Is.EqualTo((true, false)));
            Window.ZoomSliderValue = 100;
            Assert.That((Window.Page.ZoomFactor, Window.MapZoomFactor), Is.EqualTo((10F, 2F)));

            changed.Clear();
            PressPage();
            Assert.That(changed, Is.SupersetOf(new[] { nameof(Window.ShownZoomFactor), nameof(Window.ZoomSliderValue) }));
            Assert.That(Window.ShownZoomFactor, Is.EqualTo(2F));
        }

        /// <summary>The page view tells what prevents the pages, and shows them when nothing prevents them any more.</summary>
        [Test]
        public void ObstacleShowsInPlaceOfThePages()
        {
            OpenCourse("Course 1");
            ShowPageOf(Recipe.ProcessTonesId);
            Choose(Panel.MapColorsStep, PresentationMapColors.IofColors);
            Window.UpdateStateOnIdle();
            Assert.That((Window.IsPageShown, Window.Page.HasPages, Window.Page.CurrentPage), Is.EqualTo((true, false, (PreviewPage?)null)));
            Assert.That(Window.Page.Obstacle, Does.Contain(openEvent.Controller.GetAnswersOfMapColors().Count(color => color.Value == null).ToString()), "the map colors are not identified");

            openEvent.IdentifyMapColors();
            Window.UpdateStateOnIdle();
            Assert.That(Window.Page.Obstacle, Is.Null);
            DrawThePage().Dispose();
        }

        // ===== The user =====

        private void OpenCourse(string name)
        {
            openEvent.Controller.SelectTab(Array.IndexOf(openEvent.Controller.GetTabNames(), name));
            Window.UpdateStateOnIdle();
        }

        // Selects a preset recipe, opens the recipe panel and shows the page beside it.
        private void ShowPageOf(string recipe)
        {
            Window.SelectPresetRecipeCommand.Execute(recipe);
            Panel.EditCommand.Execute(null);
            Window.UpdateStateOnIdle();
            PressPage();
            Assert.That((Window.IsPageShown, Panel.IsShown), Is.EqualTo((true, true)));
        }

        private void PressPage()
        {
            Assert.That(Window.ShowPageCommand.CanExecute(null), Is.True);
            Window.ShowPageCommand.Execute(null);
        }

        // Chooses a value of a step.
        private static void Choose(RecipeOptionsStepViewModel step, object value)
        {
            step.Options.Single(option => option.Name.Key == "Recipe_" + value).IsSelected = true;
        }

        // Chooses the target device that has a name.
        private void SelectDevice(string name)
        {
            TargetDeviceTabViewModel choice = Panel.DestinationTab.TargetDevice;
            choice.Device = choice.Devices.Single(device => device.Name == name);
            Window.UpdateStateOnIdle();
        }

        // Chooses files as the destination.
        private void ChooseDestination(PrintFormat format)
        {
            Panel.DestinationTab.PageFiles.Concat(Panel.DestinationTab.DataFiles).Single(option => option.Name.Key == "PrintAndExport_destination_" + format).IsSelected = true;
        }

        // Moves the first control of the open course.
        private void MoveAControl()
        {
            EventDB eventDB = openEvent.Controller.GetEventDB();
            Id<CourseControl> courseControl = QueryEvent.EnumCourseControlIds(eventDB, openEvent.Controller.CurrentCourseDesignator).First();
            Id<ControlPoint> control = eventDB.GetCourseControl(courseControl).control;
            PointF location = eventDB.GetControl(control).location;
            openEvent.Controller.GetUndoMgr().BeginCommand(1, "Move a control");
            ChangeEvent.ChangeControlLocation(eventDB, control, new PointF(location.X + 8, location.Y + 8));
            openEvent.Controller.GetUndoMgr().EndCommand(1);
        }

        // ===== The page =====

        // Draws the page that shows, which is that of the preview of the request.
        private SKBitmap DrawThePage()
        {
            PrintAndExportRequest request = Panel.CreateRequest();
            request.Courses = CourseSelection.Of(openEvent.Controller.GetEventDB(), new[] { openEvent.Controller.CurrentCourseDesignator.CourseId });
            using RequestPreview expected = openEvent.CreateRunner().CreatePreview(request);
            Assert.That(expected.Error, Is.Null);
            Assert.That(Window.Page.PageCount, Is.EqualTo(expected.Pages.Count));

            SKBitmap image = RequestPreviewTests.DrawPage(Page, Window.Page.ColorConverter!, Dpi);
            using SKBitmap expectedImage = RequestPreviewTests.DrawPage(expected.Pages[Window.Page.CurrentPageIndex], expected.ColorConverter, Dpi);
            Assert.That(IsTheSame(image, expectedImage), Is.True);
            return image;
        }

        private static bool IsTheSame(SKBitmap image, SKBitmap other)
        {
            return image.Info.Size == other.Info.Size && RequestPreviewTests.CountDifferentPixels(image, other.GetPixel) == 0;
        }
    }
}
