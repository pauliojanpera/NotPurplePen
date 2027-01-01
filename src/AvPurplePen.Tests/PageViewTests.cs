// PageViewTests.cs
//
// Tests of the view of the proof: the legend, and the place and the size at which a page shows.

using System.Drawing;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvPurplePen.Controls;
using AvPurplePen.Views;
using NUnit.Framework;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using PurplePen.ViewModels;
using Matrix = PurplePen.Graphics2D.Matrix;

namespace AvPurplePen.Tests
{
    /// <summary>
    /// Shows pages that have a map, but draw nothing, in a window with the styles of the application.
    /// </summary>
    [TestFixture]
    public class PageViewTests
    {
        private const float WidthOfWindow = 900;

        // A tall page with a map at its own scale, and a turned page with the same map at 1.5 times the size.
        private static readonly StandInPage tallPage = new StandInPage(850, 1100, new Matrix(100 / 25.4F, 0, 0, -100 / 25.4F, 400, 500));
        private static readonly StandInPage turnedPage = new StandInPage(850, 1100, new Matrix(0, 150 / 25.4F, 150 / 25.4F, 0, 300, 600));

        /// <summary>
        /// The legend names the device and the paper, and tells how well the screen, the spread and the colors are known. Each part has its mark, and what it is.
        /// Beside a narrow page, the legend leaves out what the parts are.
        /// </summary>
        /// <param name="language">The language of the user interface.</param>
        /// <param name="texts">The texts of the legend.</param>
        [TestCase("en", "Brother MFC-L9550CDW", "MultiCopy 100 g/m²", "Screen", "inferred", "The device's own screens, 106–190 lines to an inch", "Spread", "measured", "3–14 µm at an edge",
                  "Colors", "guessed", "As on offset paper (FOGRA51)")]
        [TestCase("fi", "Brother MFC-L9550CDW", "MultiCopy 100 g/m²", "Rasteri", "päätelty", "Laitteen omat rasterit, 106–190 linjaa tuumalle", "Leviäminen", "mitattu", "3–14 µm reunassa",
                  "Värit", "arvattu", "Kuin offsetpaperilla (FOGRA51)")]
        public Task LegendTellsWhatTheProofSimulates(string language, params string[] texts)
        {
            return RunAsync(language, (page, window) => {
                page.Proof = ProofDescription.Of(new Recipe { Look = MapPresentation.ProcessTones }, DeviceProfile.BrotherMfcL9550Cdw);
                window.UpdateLayout();
                Assert.That(ReadLegend(window), Is.EqualTo(texts));
                Assert.That(FindLegend(window).GetVisualDescendants().OfType<CertaintyMark>().Select(mark => mark.Certainty), Is.EqualTo(new[] { Certainty.Inferred, Certainty.Measured, Certainty.Guessed }));

                Resize(window, 450, window.Height);
                Assert.That(ReadLegend(window), Is.EqualTo(texts.Where((text, index) => index is not (4 or 7 or 10))));
            });
        }

        /// <summary>The legend of a proof without a printer tells why it has no dots, also beside a narrow page.</summary>
        [Test]
        public Task LegendTellsWhyTheProofHasNoPrinter()
        {
            return RunAsync("fi", (page, window) => {
                page.Proof = ProofDescription.Of(new Recipe { Look = MapPresentation.Display, PresentationDevice = PresentationDevice.Display }, DeviceProfile.Default);
                Resize(window, 450, window.Height);
                Assert.That(ReadLegend(window), Is.EqualTo(new[] { "Näyttö", "Lopputuote katsotaan näytöltä, joten vedos on kuva itse." }));
            });
        }

        /// <summary>
        /// The view model gets the point in the middle of the view, and brings a point there without a change of the zoom. The middle of the view stays on the
        /// page, and the area of the whole page shows whole.
        /// </summary>
        [Test]
        public Task ViewShowsTheAskedPlace()
        {
            return RunAsync("en", (page, window) => {
                page.ZoomFactor = 4;
                Show(new RectangleF(300, 700, 0, 0));
                AssertView(new PointF(300, 700), 4);
                Show(new RectangleF(-2000, 5000, 0, 0));
                AssertView(new PointF(0, 1100), 4);

                Show(new RectangleF(0, 0, 850, 1100));
                float zoomOfWholePage = page.ZoomFactor;
                AssertView(new PointF(425, 550), zoomOfWholePage);
                Assert.That(zoomOfWholePage, Is.LessThan(1));
                Resize(window, window.Width, window.Height / 2);
                Assert.That(page.ZoomFactor, Is.LessThan(0.6F * zoomOfWholePage), "the whole page shows also after a change of the size of the window");

                // The wheel zooms around the pointer, also above the legend.
                page.Proof = ProofDescription.Of(new Recipe { Look = MapPresentation.ProcessTones }, DeviceProfile.Default);
                page.ZoomFactor = 4;
                window.UpdateLayout();
                Border legend = FindLegend(window);
                window.MouseWheel(legend.TranslatePoint(new Avalonia.Point(legend.Bounds.Width / 2, legend.Bounds.Height / 2), window)!.Value, new Vector(0, 1));
                Assert.That(page.ZoomFactor, Is.GreaterThan(4));

                void Show(RectangleF area)
                {
                    page.Viewport.ShowArea(MapAreaShowMode.FitRectangle, area);
                    window.UpdateLayout();
                }

                void AssertView(PointF center, float zoomFactor)
                {
                    Assert.That((page.Center.X, page.Center.Y), Is.EqualTo((center.X, center.Y)).Within(0.1));
                    Assert.That(page.ZoomFactor, Is.EqualTo(zoomFactor).Within(0.001));
                }
            });
        }

        /// <summary>
        /// A page that takes the place of another one shows the same place of the map at the same size, also when it is turned and the scale of its map is another
        /// one. A page that shows whole stays whole.
        /// </summary>
        [Test]
        public Task NextPageShowsTheSamePlaceOfTheMap()
        {
            return RunAsync("en", (page, window) => {
                page.ZoomFactor = 4;
                page.Viewport.ShowArea(MapAreaShowMode.FitRectangle, new RectangleF(500, 400, 0, 0));
                window.UpdateLayout();
                PointF place = tallPage.PlaceOfMap.FindOnMap(page.Center);

                page.Preview = CreatePreview(turnedPage);
                window.UpdateLayout();
                PointF placeOfNext = turnedPage.PlaceOfMap.FindOnMap(page.Center);
                Assert.That((placeOfNext.X, placeOfNext.Y), Is.EqualTo((place.X, place.Y)).Within(0.05));
                Assert.That(page.ZoomFactor * turnedPage.PlaceOfMap.Enlargement, Is.EqualTo(4 * tallPage.PlaceOfMap.Enlargement).Within(0.001));

                page.Viewport.ShowArea(MapAreaShowMode.FitRectangle, new RectangleF(0, 0, 850, 1100));
                window.UpdateLayout();
                float zoomOfWholePage = page.ZoomFactor;
                page.Preview = CreatePreview(tallPage);
                window.UpdateLayout();
                Assert.That(page.ZoomFactor, Is.EqualTo(zoomOfWholePage).Within(0.001));
            });
        }

        // Shows the tall page in the view, and runs a test.
        // language: the language of the user interface.
        // test: the test.
        private static Task RunAsync(string language, Action<PageViewModel, Window> test)
        {
            return TestSession.Current.Dispatch(() => {
                CultureInfo.CurrentUICulture = new CultureInfo(language);
                LocalizedStringManager.Instance.NotifyLanguageChanged();
                PageViewModel page = new PageViewModel { Preview = CreatePreview(tallPage) };
                Window window = new Window { Width = WidthOfWindow, Height = 700, Content = new PageView { DataContext = page } };
                window.Show();
                try {
                    test(page, window);
                }
                finally {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        // Changes the size of a window. The platform does it after a while.
        private static void Resize(Window window, double width, double height)
        {
            (window.Width, window.Height) = (width, height);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }

        private static RequestPreview CreatePreview(PreviewPage page)
        {
            return new RequestPreview(new[] { page }, PaperColorConverter.Instance);
        }

        private static Border FindLegend(Window window)
        {
            return window.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "legend");
        }

        // The texts of the legend that the user sees, from the top.
        private static IEnumerable<string?> ReadLegend(Window window)
        {
            return FindLegend(window).GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text);
        }

        // A page that has a map and draws nothing.
        private sealed class StandInPage : PreviewPage
        {
            // width, height: the size of the page, in hundredths of an inch.
            // mapToPage: takes the map to the page.
            public StandInPage(float width, float height, Matrix mapToPage) : base(1, new PrintingPaperSize(width, height), null!)
            {
                PlaceOfMap = new PlaceOfMap(new RectangleF(0, 0, width, height), mapToPage);
            }

            public override PlaceOfMap PlaceOfMap { get; }

            public override void Draw(IGraphicsTarget target, RectangleF area, float pixelSize, CancellationToken cancellationToken)
            {
            }
        }
    }
}
