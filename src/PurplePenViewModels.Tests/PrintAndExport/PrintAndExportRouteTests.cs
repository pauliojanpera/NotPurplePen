// PrintAndExportRouteTests.cs
//
// Tests of each route of the prints and the exports: the settings that its class gets, and the prints and the files that the run makes.

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Uses the command of the File menu for each route, while the map view shows a look that the route can draw, and makes the choices of the
    /// user in the recipe panel.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class PrintAndExportRouteTests : RecipePanelTestBase
    {
        /// <summary>Each content has a case in each of its formats, so that a new route needs one.</summary>
        [Test]
        public void EachRouteHasACase()
        {
            Assert.That(RouteCase.All.Select(route => (route.Start.Content, route.Format)).Distinct(), Is.EquivalentTo(PrintRoute.All.Select(template => (template.Contents[0], template.Format))));
        }

        /// <summary>
        /// The class of the route gets the choices of the user, and its defaults when the user changes nothing. A route that draws a
        /// presentation gets the one that the map view shows.
        /// </summary>
        /// <param name="route">The route.</param>
        /// <param name="isChosen">Whether the user makes choices.</param>
        [Test]
        public void RouteGetsTheChoicesOfTheUser([ValueSource(typeof(RouteCase), nameof(RouteCase.All))] RouteCase route, [Values] bool isChosen)
        {
            PanelChoices? choices = isChosen ? new PanelChoices(openEvent, "files", Id<Course>.None, openEvent.FindCourse("Course 1"), openEvent.FindCourse("Relay")) { HasMapExchangesOnOneMap = true } : null;
            PrintAndExportRequest request = route.OpenPanel(openEvent, choices).CreateRequest();

            Assert.That((request.Content, request.Connection, request.Format), Is.EqualTo((route.Start.Content, RecipePanelOptions.ConnectionOf(route.Format), route.Format)));
            Assert.That(request.Presentation, Is.EqualTo((request.Content.HasCoursesOrMap() && !route.HasData) ? route.Presentation : null));
            Assert.That(SettingsDescription.Of(openEvent, request), Is.EqualTo(route.DescribeSettings(openEvent, choices)));
        }

        /// <summary>
        /// The run prints the pages, or writes the files with the names that the choices give them. After it, the main window has the recipe that
        /// was selected before the command.
        /// </summary>
        /// <param name="route">The route.</param>
        [TestCaseSource(typeof(RouteCase), nameof(RouteCase.All))]
        public async Task RunMakesThePrintOrTheFiles(RouteCase route)
        {
            PanelChoices choices = new PanelChoices(openEvent, "files", openEvent.FindCourse("Exchg"));
            route.OpenPanel(openEvent, choices);
            Assert.That(Panel.Findings.Where(finding => finding.IsObstacle).Select(finding => finding.Text), Is.Empty);
            await Panel.RunCommand.ExecuteAsync(null);

            Assert.That(openEvent.Messages, Is.Empty);
            Assert.That((Panel.IsShown, Panel.Notice != null, Panel.Recipe.Name, Window.SelectedName.ToString()), Is.EqualTo((false, true, "Look", "Look")));
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(route.Presentation));
            Assert.That(Directory.GetFiles(choices.Folder).Select(Path.GetFileName).Order(StringComparer.Ordinal), Is.EqualTo(route.Files));
            Assert.That(openEvent.Printing!.Jobs, Has.Count.EqualTo((route.Files.Count == 0) ? 1 : 0));
            string pages = string.Concat(openEvent.Printing.Jobs.Concat(Directory.GetFiles(choices.Folder, "*.pdf").Select(File.ReadAllText)));
            Assert.That(pages, Does.Not.Contain("blank"));
        }
    }
}
