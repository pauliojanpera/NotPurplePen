// PrintAndExportRouteTests.cs
//
// Tests of each route of the print and export dialog: the settings that its class gets, and the prints and the files that the run makes.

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
    /// Opens the dialog for each route, with a presentation of the route in the map view, and makes the choices of the user.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class PrintAndExportRouteTests
    {
        private OpenEvent openEvent = null!;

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

        /// <summary>Forgets what the other tests chose and wrote.</summary>
        [SetUp]
        public void Initialize()
        {
            openEvent.DeleteWrittenFiles();
            openEvent.RestartUserSettings();
            openEvent.Messages.Clear();
        }

        /// <summary>Each route template has a case, so that a new route needs one.</summary>
        [Test]
        public void EachRouteHasACase()
        {
            Assert.That(RouteCase.All.Select(route => (route.Start.Content, route.Route)).Distinct(), Is.EquivalentTo(RouteTemplate.All.Select(template => (template.Content, template.Id))));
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
            DialogChoices? choices = isChosen ? new DialogChoices(openEvent, "files", Id<Course>.None, openEvent.FindCourse("Course 1"), openEvent.FindCourse("Relay")) { HasMapExchangesOnOneMap = true } : null;
            PrintAndExportRequest request = route.OpenDialog(openEvent, choices).CreateRequest();

            Assert.That((request.Route, request.Presentation), Is.EqualTo((route.Route, RouteTemplate.All.First(template => template.Id == route.Route && template.Content == request.Content).DrawsPresentation ? route.Presentation : null)));
            Assert.That(SettingsDescription.Of(openEvent, request), Is.EqualTo(route.DescribeSettings(openEvent, choices)));
        }

        /// <summary>The run prints the pages, or writes the files with the names that the choices give them.</summary>
        /// <param name="route">The route.</param>
        [TestCaseSource(typeof(RouteCase), nameof(RouteCase.All))]
        public async Task RunMakesThePrintOrTheFiles(RouteCase route)
        {
            DialogChoices choices = new DialogChoices(openEvent, "files", openEvent.FindCourse("Exchg"));
            PrintAndExportDialogViewModel dialog = route.OpenDialog(openEvent, choices);
            Assert.That(dialog.Findings.Where(finding => finding.IsObstacle).Select(finding => finding.Text), Is.Empty);
            bool isCompleted = false;
            dialog.Completed += () => isCompleted = true;
            await dialog.RunCommand.ExecuteAsync(null);

            Assert.That(openEvent.Messages, Is.Empty);
            Assert.That(isCompleted, Is.True);
            Assert.That(Directory.GetFiles(choices.Folder).Select(Path.GetFileName).Order(StringComparer.Ordinal), Is.EqualTo(route.Files));
            Assert.That(openEvent.Printing!.Jobs, Has.Count.EqualTo((route.Files.Count == 0) ? 1 : 0));
            string pages = string.Concat(openEvent.Printing.Jobs.Concat(Directory.GetFiles(choices.Folder, "*.pdf").Select(File.ReadAllText)));
            Assert.That(pages, Does.Not.Contain("blank"));
        }
    }
}
