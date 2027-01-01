// PageViewTests.cs
//
// Tests of the page view of the main window, which shows the proof: the pages of the open course as the selected recipe and the device that prints
// them make them.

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
    /// Presses the button Proof, selects recipes and courses and edits the event as the user does, and reads what the main window shows. Course 1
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
        public void PageFollows([Values("turn", "crop", "colorants", "dots", "device", "format", "course", "event")] string change)
        {
            OpenSmallPage("Course 2");
            ShowPageOf(Recipe.ProcessTonesId);
            Panel.Decide();
            using SKBitmap before = DrawThePage();

            switch (change) {
                case "turn": Panel.PageTab.TurnsWidePage = true; break;
                case "crop": Panel.PageTab.PrintAreaIndex = 1; break;
                case "colorants": Choose(Panel.ColorantsStep, PresentationColorants.Rgb); break;
                case "dots": Panel.Find(PrintFormat.SeparatedTiff).Select(); break;
                case "device": Panel.Find(PresentationDevice.PrintingPress).Select(); break;
                case "format": Panel.Find(PrintFormat.Png).Select(); break;
                case "course": OpenSmallPage("Course 1"); break;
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
        /// <param name="recipe">The recipe: NotPurplePen or the device makes its dots.</param>
        [TestCase(Recipe.ScreenedLaserPrintingId)]
        [TestCase(Recipe.ProcessTonesId)]
        public async Task PageFollowsTheTargetDevice(string recipe)
        {
            OpenSmallPage("Course 2");
            DeviceProfiles.Write(new DeviceProfile("Kirjuri", 300, 300, Colorant.ProcessColorants));
            ShowPageOf(recipe);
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
        /// The page shows the paper of the printer. A device whose spread the user has not given prints like the generic laser printer on plain paper, and
        /// one whose spread the user has measured prints otherwise.
        /// </summary>
        /// <param name="recipe">The recipe: NotPurplePen or the device makes its dots.</param>
        [TestCase(Recipe.ScreenedLaserPrintingId)]
        [TestCase(Recipe.ProcessTonesId)]
        public async Task PageShowsThePaperOfThePrinter(string recipe)
        {
            OpenSmallPage("Course 2");
            DeviceProfiles.Write(new DeviceProfile("Kirjuri", 600, 600, Colorant.ProcessColorants));
            ShowPageOf(recipe);
            Assert.That(Panel.Recipe.Asks(RecipeQuestion.TargetDevice), Is.True);
            using SKBitmap ofGenericPrinter = DrawThePage();

            SelectDevice("Kirjuri");
            using SKBitmap ofUnmeasuredDevice = DrawThePage();
            Assert.That(IsTheSame(ofUnmeasuredDevice, ofGenericPrinter), Is.True);

            await MeasureTheDeviceAsync();
            using SKBitmap ofMeasuredDevice = DrawThePage();
            Assert.That(IsTheSame(ofMeasuredDevice, ofUnmeasuredDevice), Is.False);
        }

        // ===== The legend and the status bar =====

        /// <summary>
        /// The legend names the device and the paper, and tells how well the dots, the spread and the colors are known. The status bar tells the same in
        /// short. The dots are known when NotPurplePen makes them. The own dots of the printer whose screens are known are inferred, and those of another one
        /// are guessed.
        /// </summary>
        [Test]
        public async Task LegendTellsHowWellTheProofIsKnown()
        {
            OpenCourse("Course 1");
            DeviceProfiles.Write(new DeviceProfile("Kirjuri", 600, 600, Colorant.ProcessColorants));
            ShowPageOf(Recipe.ScreenedLaserPrintingId);
            TextReference ofNotPurplePen = RecipeNames.Of("screenOfNotPurplePen"), ofLaserPrinters = RecipeNames.Of("screensOfLaserPrinters", 141F, 150F);
            AssertLegend("Generic Laser Printer", "Plain Paper", (Certainty.Known, ofNotPurplePen), (Certainty.Guessed, RecipeNames.Of("spreadAtEdges", 10F)));
            SelectDevice("Brother MFC-L9550CDW");
            AssertLegend("Brother MFC-L9550CDW", "MultiCopy 100 g/m²", (Certainty.Known, ofNotPurplePen), (Certainty.Measured, RecipeNames.Of("spreadBetween", 3F, 14F)));

            Panel.Decide();
            Panel.Find(PrintFormat.Pdf).Select();
            AssertLegend("Brother MFC-L9550CDW", "MultiCopy 100 g/m²", (Certainty.Inferred, RecipeNames.Of("screensOfDevice", 106F, 190F)), (Certainty.Measured, RecipeNames.Of("spreadBetween", 3F, 14F)));
            SelectDevice("Kirjuri");
            AssertLegend("Kirjuri", "Plain Paper", (Certainty.Guessed, ofLaserPrinters), (Certainty.Guessed, RecipeNames.Of("spreadAtEdges", 10F)));
            await MeasureTheDeviceAsync();
            AssertLegend("Kirjuri", "Paper", (Certainty.Guessed, ofLaserPrinters), (Certainty.Measured, RecipeNames.Of("spreadBetween", 10F, 40F)));

            PressPage();
            Assert.That(Window.Page.Proof, Is.Null, "the map shows only what NotPurplePen makes");

            void AssertLegend(string device, string paper, (Certainty, TextReference) dots, (Certainty, TextReference) spread)
            {
                ProofDescription proof = Window.Page.Proof!;
                Assert.That((proof.Name, proof.Paper, proof.Explanation), Is.EqualTo((TextReference.Literal(device), TextReference.Literal(paper), (TextReference?)null)));
                (Certainty Certainty, TextReference Description)[] parts = { dots, spread, (Certainty.Guessed, RecipeNames.Of("colorsOfOffsetPaper")) };
                Assert.That(proof.Parts.Select(part => (part.Name, part.Certainty, part.CertaintyName, part.Description)), Is.EqualTo(new[] { "proofScreen", "proofSpread", "proofColors" }
                    .Zip(parts, (name, part) => (RecipeNames.Of(name), part.Certainty, RecipeNames.Of(part.Certainty), part.Description))));
                Assert.That(proof.Summary, Is.EqualTo(new TextReference(null, TextReference.Literal(device), RecipeNames.Of("proofScreenInSummary", RecipeNames.Of(dots.Item1)),
                                                                        RecipeNames.Of("proofSpreadInSummary", RecipeNames.Of(spread.Item1)), RecipeNames.Of("proofColorsInSummary", RecipeNames.Of(Certainty.Guessed)))));
            }
        }

        /// <summary>The proof of an output that no printer prints tells why it has no dots, and names the presentation device or the content.</summary>
        [Test]
        public void LegendTellsWhyTheProofHasNoPrinter()
        {
            OpenCourse("Course 1");
            ShowPageOf(Recipe.PlatePrintingId);
            AssertLegend(RecipeNames.OfDevice(PresentationDevice.PrintingPress), "proofOfSpotColors");
            Choose(Panel.ColorantsStep, PresentationColorants.Cmyk);
            AssertLegend(RecipeNames.OfDevice(PresentationDevice.PrintingPress), "proofOfPress");
            Panel.Find(PresentationDevice.Display).Select();
            AssertLegend(RecipeNames.OfDevice(PresentationDevice.Display), "proofOfDisplay");
            foreach (PrintContent content in new[] { PrintContent.Descriptions, PrintContent.PunchCards }) {
                Panel.Select(content, PrintFormat.Pdf);
                AssertLegend(RecipeNames.OfContent(content), "proofOfSheets");
            }

            void AssertLegend(TextReference name, string explanation)
            {
                ProofDescription proof = Window.Page.Proof!;
                Assert.That((proof.Name, proof.Paper, proof.Explanation, proof.Parts.Count), Is.EqualTo((name, (TextReference?)null, RecipeNames.Of(explanation), 0)));
                Assert.That(proof.Summary, Is.EqualTo(new TextReference(null, name, RecipeNames.Of(explanation + "InSummary"))));
            }
        }

        /// <summary>The generic laser printer and its paper have their names in the language of the user interface, in the legend and in the list of the devices.</summary>
        [Test]
        public void GenericPrinterFollowsTheLanguage()
        {
            OpenCourse("Course 1");
            ShowPageOf(Recipe.ScreenedLaserPrintingId);
            CultureInfo english = CultureInfo.CurrentUICulture;
            try {
                CultureInfo.CurrentUICulture = new CultureInfo("fi");
                Window.UpdateStateOnIdle();
                Assert.That((Window.Page.Proof!.Name, Window.Page.Proof.Paper), Is.EqualTo((TextReference.Literal("Tavallinen lasertulostin"), TextReference.Literal("Tavallinen paperi"))));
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
            Panel.ContentStep.HasSelectedCourses = true;
            Window.UpdateStateOnIdle();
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
            OpenSmallPage("Course 1");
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

            Panel.Select(PrintContent.CourseData, PrintFormat.Gpx);
            Window.UpdateStateOnIdle();
            Assert.That((Window.IsPageShown, Window.ShowPageCommand.CanExecute(null)), Is.EqualTo((false, false)));

            ShowPageOf(Recipe.PlatePrintingId);
            Window.SelectRecipeCommand.Execute(null);
            Window.UpdateStateOnIdle();
            Assert.That((Window.IsPageShown, Window.ShowPageCommand.CanExecute(null)), Is.EqualTo((false, false)));
        }

        /// <summary>
        /// The button shows the same place of the map at the same size on the proof and on the map, whatever the scale of the page is, and also when a wide
        /// page is turned to portrait. When the user has moved the proof or changed its zoom, the map follows, and otherwise it stays as it was.
        /// </summary>
        /// <param name="course">The course, whose print scale is not that of the map.</param>
        /// <param name="turnsWidePage">Whether a wide page is turned.</param>
        [TestCase("Course 1", false)]
        [TestCase("Course 2", false)]
        [TestCase("Course 2", true)]
        public void ProofShowsThePlaceOfTheMap(string course, bool turnsWidePage)
        {
            const float zoomFactor = 3;
            OpenCourse(course);
            FollowTheViews();
            RectangleF printArea = openEvent.Controller.GetCurrentPrintAreaRectangle(openEvent.Controller.CurrentCourseDesignator);
            PointF place = new PointF(printArea.Left + 0.3F * printArea.Width, printArea.Top + 0.6F * printArea.Height), other = new PointF(printArea.Left + 0.7F * printArea.Width, printArea.Top + 0.2F * printArea.Height);
            (Window.MapCenter, Window.MapZoomFactor) = (place, zoomFactor);
            ShowPageOf(Recipe.ProcessTonesId);
            Panel.PageTab.TurnsWidePage = turnsWidePage;
            PressPage();
            PressPage();
            Window.UpdateStateOnIdle();
            Assert.That(Page.PaperSize.Landscape, Is.EqualTo(course == "Course 2" && !turnsWidePage));

            // The lengths of the page are those of the map at the print scale.
            float enlargement = 1 / CourseView.CreatePrintingCourseView(openEvent.Controller.GetEventDB(), openEvent.Controller.CurrentCourseDesignator).ScaleRatio;
            Assert.That(enlargement, Is.Not.EqualTo(1).Within(0.01));
            PlaceOfMap placeOfMap = Page.PlaceOfMap;
            Assert.That(Window.Page.ZoomFactor, Is.EqualTo(zoomFactor / enlargement).Within(0.001));
            Assert.That(placeOfMap.FindOnMap(Window.Page.Center), Is.EqualTo(place).Using<PointF>(IsNear));

            PressPage();
            Assert.That((Window.IsPageShown, Window.MapCenter, Window.MapZoomFactor), Is.EqualTo((false, place, zoomFactor)), "the map stays as it was");

            PressPage();
            Window.UpdateStateOnIdle();
            (Window.Page.Center, Window.Page.ZoomFactor) = (placeOfMap.FindOnPage(other), 5 / enlargement);
            PressPage();
            Assert.That(Window.MapCenter, Is.EqualTo(other).Using<PointF>(IsNear), "the user has moved the proof");
            Assert.That(Window.MapZoomFactor, Is.EqualTo(5).Within(0.01));

            static bool IsNear(PointF point, PointF expected) => Math.Abs(point.X - expected.X) + Math.Abs(point.Y - expected.Y) < 0.05;
        }

        /// <summary>
        /// The proof shows the page that has the place of the map: that of the open part, or another one when a large print area is divided into pages. A page
        /// without a map shows whole.
        /// </summary>
        [Test]
        public void ProofShowsThePageOfThePlace()
        {
            OpenCourse("Course 2");
            RequestPreviewTests.SetSmallPage(openEvent, openEvent.FindCourse("Course 2"));
            FollowTheViews();
            ShowPageOf(Recipe.ProcessTonesId);
            Panel.PageTab.PrintAreaIndex = 1;
            Window.UpdateStateOnIdle();
            RectangleF printArea = openEvent.Controller.GetCurrentPrintAreaRectangle(openEvent.Controller.CurrentCourseDesignator);
            Assert.That(Window.Page.PageCount, Is.GreaterThan(1));

            List<int> shown = new List<int>();
            foreach (PointF place in new[] { new PointF(printArea.Left + 5, printArea.Bottom - 5), new PointF(printArea.Right - 5, printArea.Top + 5) }) {
                PressPage();
                Window.MapCenter = place;
                PressPage();
                Assert.That(Page.PlaceOfMap.Has(place), Is.True);
                shown.Add(Window.Page.CurrentPageIndex);
            }
            Assert.That(shown, Is.Unique);

            PressPage();
            Window.MapCenter = new PointF(printArea.Left - 500, printArea.Top);
            PressPage();
            Assert.That(Page.PlaceOfMap.Has(Window.MapCenter), Is.False, "the place is on no page");

            RectangleF shownArea = default;
            Window.Page.Viewport.ShowAreaRequested += (mode, area) => shownArea = area;
            Panel.Select(PrintContent.Descriptions, PrintFormat.Pdf);
            PressPage();
            PressPage();
            Assert.That(shownArea, Is.EqualTo(new RectangleF(new PointF(), Page.PaperSize.SizeInHundreths)));
        }

        /// <summary>
        /// The zoom of the status bar and of the View menu is that of the view that shows.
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
            Assert.That(Window.ShownZoomFactor, Is.EqualTo(Window.MapZoomFactor));
        }

        /// <summary>The page view tells what prevents the pages, and shows them when nothing prevents them any more.</summary>
        [Test]
        public void ObstacleShowsInPlaceOfThePages()
        {
            OpenSmallPage("Course 1");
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

        // Opens a course, and gives it a wide page of 3 × 2 in, which is soon drawn also with dots, and a larger print area with the first control in its middle.
        private void OpenSmallPage(string name)
        {
            const int width = 300, height = 200;
            OpenCourse(name);
            EventDB eventDB = openEvent.Controller.GetEventDB();
            CourseDesignator course = openEvent.Controller.CurrentCourseDesignator;
            float unitsOfHundredth = 0.254F * CourseView.CreatePrintingCourseView(eventDB, course).ScaleRatio;
            PointF middle = eventDB.GetControl(FindFirstControl()).location;
            SizeF area = new SizeF(1.5F * width * unitsOfHundredth, 1.5F * height * unitsOfHundredth);
            RequestPreviewTests.SetWidePage(openEvent, course.CourseId, width, height, new RectangleF(middle.X - area.Width / 2, middle.Y - area.Height / 2, area.Width, area.Height));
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

        // Does what the map view and the page view do when the main window asks them for a place: they bring it to their middle.
        private void FollowTheViews()
        {
            Window.MapViewport.ShowAreaRequested += (mode, area) => Window.MapCenter = area.Location;
            Window.Page.Viewport.ShowAreaRequested += (mode, area) => Window.Page.Center = area.Location;
        }

        // Tells in the settings window that the spread of the selected device is measured, and what it is.
        private async Task MeasureTheDeviceAsync()
        {
            await openEvent.EditDevicesAsync(section => {
                TargetDeviceItem device = section.SelectedDevice!;
                (device.IsMeasured, device.PaperName) = (true, "Paper");
                foreach (ColorantSpreadItem spread in device.Spreads)
                    spread.Across = 40;
            });
            Window.UpdateStateOnIdle();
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

        // Finds the first control of the open course.
        private Id<ControlPoint> FindFirstControl()
        {
            EventDB eventDB = openEvent.Controller.GetEventDB();
            return eventDB.GetCourseControl(QueryEvent.EnumCourseControlIds(eventDB, openEvent.Controller.CurrentCourseDesignator).First()).control;
        }

        // Moves the first control of the open course.
        private void MoveAControl()
        {
            EventDB eventDB = openEvent.Controller.GetEventDB();
            Id<ControlPoint> control = FindFirstControl();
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
