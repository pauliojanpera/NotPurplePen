// MainWindowTests.cs
//
// Tests of the main window with an open event.

using System.Drawing;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvPurplePen.Views;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;
using PurplePen.ViewModels;

namespace AvPurplePen.Tests
{
    /// <summary>
    /// Opens an event in the main window with the services of the application, on a platform without a screen.
    /// </summary>
    [TestFixture]
    public class MainWindowTests
    {
        private static readonly string[] eventFiles = { "GRC.ppen", "GRC-Jan2017.ocd" };

        /// <summary>
        /// The button Proof changes between the map and the proof, and the same place of the map stays in the middle at the same size. It does so also after the user
        /// has moved the view that shows, and after the recipe panel has opened or closed beside it or the window has got another size.
        /// </summary>
        /// <param name="course">The course. Course 2 has a wide page.</param>
        /// <param name="turnsWidePage">Whether a wide page is turned to portrait.</param>
        [TestCase("Course 1", false)]
        [TestCase("Course 2", false)]
        [TestCase("Course 2", true)]
        public Task ButtonProofShowsTheSamePlace(string course, bool turnsWidePage)
        {
            return RunAsync((viewModel, controller, window) => {
                controller.SelectTab(Array.IndexOf(controller.GetTabNames(), course));
                SelectRecipe(Recipe.ProcessTonesId);
                viewModel.RecipePanel.PageTab.TurnsWidePage = turnsWidePage;
                RectangleF printArea = controller.GetCurrentPrintAreaRectangle(controller.CurrentCourseDesignator);

                Action openPanel = () => viewModel.RecipePanel.EditCommand.Execute(null), closePanel = () => viewModel.RecipePanel.HideCommand.Execute(null);
                (string Name, Action Change)[] changesOfMapAndOfProof = {
                    ("the map moves", () => MoveMap(0.3F, 0.6F, 3)),
                    ("the panel opens beside the proof", openPanel),
                    ("the panel closes beside the map", closePanel),
                    ("the proof gets larger", () => viewModel.Page.ZoomFactor *= 1.5F),
                    ("the panel opens beside the map, and only the narrower view is narrower than the page", () => { openPanel(); MoveMap(0.3F, 0.5F, 0.8F); }),
                    ("the proof moves", () => viewModel.Page.Viewport.ShowArea(MapAreaShowMode.FitRectangle, new RectangleF(viewModel.Page.CurrentPage!.PlaceOfMap.FindOnPage(FindPlace(0.6F, 0.5F)), new SizeF()))),
                    ("the map moves beside the panel", () => MoveMap(0.6F, 0.3F, 2)),
                    ("the panel closes beside the proof", closePanel),
                    ("the window gets narrower beside the map", () => window.Width = 700),
                    ("the window gets wider beside the proof", () => window.Width = 1200),
                    ("the panel opens beside the map", openPanel),
                    ("the default view hides the proof and the panel, and a recipe is selected again", () => { SelectRecipe(null); Settle(); SelectRecipe(Recipe.ProcessTonesId); MoveMap(0.4F, 0.4F, 3); }),
                };
                foreach ((string name, Action change) in changesOfMapAndOfProof) {
                    change();
                    Settle();
                    bool isProofShown = viewModel.IsPageShown;
                    (PointF Center, float ZoomFactor) shown = ReadView();
                    viewModel.ShowPageCommand.Execute(null);
                    Settle();
                    (PointF Center, float ZoomFactor) next = ReadView();
                    Assert.That(viewModel.IsPageShown, Is.Not.EqualTo(isProofShown));
                    Assert.That((next.Center.X, next.Center.Y), Is.EqualTo((shown.Center.X, shown.Center.Y)).Within(0.1), name);
                    Assert.That(next.ZoomFactor, Is.EqualTo(shown.ZoomFactor).Within(0.1).Percent, name);
                }

                void SelectRecipe(string? preset) => viewModel.SelectPresetRecipeCommand.Execute(preset);

                PointF FindPlace(float across, float down) => new PointF(printArea.Left + across * printArea.Width, printArea.Bottom - down * printArea.Height);

                void MoveMap(float across, float down, float zoomFactor)
                {
                    viewModel.MapZoomFactor = zoomFactor;
                    viewModel.MapViewport.ShowArea(MapAreaShowMode.FitRectangle, new RectangleF(FindPlace(across, down), new SizeF()));
                }

                // The point of the map in the middle of the view that shows, and the zoom factor of the map with which the map has the size of the view.
                (PointF Center, float ZoomFactor) ReadView()
                {
                    if (!viewModel.IsPageShown)
                        return (Find<MapViewer>("mapViewer").Center, Find<MapViewer>("mapViewer").ZoomFactor);
                    PrintPageViewer pageViewer = Find<PrintPageViewer>("pageViewer");
                    PlaceOfMap place = pageViewer.Page!.PlaceOfMap;
                    return (place.FindOnMap(pageViewer.Center), pageViewer.ZoomFactor * place.Enlargement);
                }

                TControl Find<TControl>(string name) where TControl : Control
                {
                    return window.GetVisualDescendants().OfType<TControl>().Single(control => control.Name == name);
                }

                // Lets the window get its size, and the application be idle.
                void Settle()
                {
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                    viewModel.UpdateStateOnIdle();
                }
            });
        }

        // Opens a copy of an event of the test files in the main window, and runs a test. The other tests get their user settings back.
        // test: the test.
        private static async Task RunAsync(Action<MainWindowViewModel, Controller, MainWindow> test)
        {
            string folder = Directory.CreateTempSubdirectory("AvPurplePen.Tests-").FullName;
            UserSettings otherSettings = UserSettings.Current;
            try {
                foreach (string file in eventFiles)
                    File.Copy(Path.Combine(FindTestFiles(), "bitmapcreate", file), Path.Combine(folder, file));
                Program.RegisterServices();
                UserSettings.Current = null!;
                UserSettings.Initialize(Path.Combine(folder, "settings.json"));

                await TestSession.Current.Dispatch(async () => {
                    MainWindowViewModel viewModel = new MainWindowViewModel();
                    using Controller controller = new Controller(viewModel);
                    MainWindow window = new MainWindow { DataContext = viewModel, Width = 1200, Height = 800 };
                    window.Show();
                    try {
                        Assert.That(await controller.LoadInitialFile(Path.Combine(folder, eventFiles[0]), false), Is.True);
                        viewModel.UpdateStateOnIdle();
                        test(viewModel, controller, window);
                    }
                    finally {
                        await viewModel.ExitCommand.ExecuteAsync(null);
                    }
                    return true;
                }, CancellationToken.None);
            }
            finally {
                UserSettings.Current = otherSettings;
                Directory.Delete(folder, true);
            }
        }

        // Finds the folder of the test files, which is beside those of the projects.
        private static string FindTestFiles()
        {
            DirectoryInfo? folder = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, "TestFiles")))
                folder = folder.Parent;
            return Path.Combine(folder?.FullName ?? throw new DirectoryNotFoundException("The test files are not above the folder of the tests."), "TestFiles");
        }
    }
}
