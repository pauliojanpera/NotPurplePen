// RecipeStepsTests.cs
//
// Tests of how the steps of a recipe limit each other.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Tries the combinations of the values of the steps, and the choices and the answers of the user.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class RecipeStepsTests
    {
        private static readonly RecipeStep[] stepsOfLook = { RecipeStep.Medium, RecipeStep.MapColors, RecipeStep.Colorants, RecipeStep.Rasterizing, RecipeStep.DepthReduction };

        private OpenEvent openEvent = null!;
        private PrintAndExportRunner runner = null!;
        private RecipeSteps steps = null!;

        // A recipe that has decided all its steps: a PDF of the process tones.
        private Recipe decided = null!;

        /// <summary>Opens the event, and identifies the colors of its map.</summary>
        [OneTimeSetUp]
        public async Task OpenTheEvent()
        {
            openEvent = await OpenEvent.OpenAsync(new StandInPrinting(printUsingPdf: true));
            openEvent.IdentifyMapColors();
            runner = openEvent.CreateRunner();
            steps = new RecipeSteps(runner);
            decided = OpenEvent.Recipes.Find("application:process-tones") with { AskedSteps = Array.Empty<RecipeStep>() };
        }

        /// <summary>Closes the event.</summary>
        [OneTimeTearDown]
        public void CloseTheEvent()
        {
            openEvent.Dispose();
        }

        /// <summary>
        /// The steps refuse exactly the combinations of a look, a destination and a route that the presentation or the route refuses. Each of the
        /// others makes a request in which the check finds no obstacle.
        /// </summary>
        [Test]
        public void StepsRefuseWhatThePresentationAndTheRouteRefuse()
        {
            CourseSelection courses = CourseSelection.AllOf(openEvent.Controller.GetEventDB(), hasAllControls: false);
            foreach (MapPresentation look in EnumerateLooks()) {
                foreach (PrintRoute route in Enum.GetValues<PrintContent>().SelectMany(runner.FindRoutes)) {
                    Recipe recipe = CreateRecipe(look, route);
                    bool isRefused = RecipeSteps.All.Where(step => recipe.GetValue(step) != null)
                        .Any(step => steps.FindValues(recipe, step).Single(value => Equals(value.Value, recipe.GetValue(step))).Obstacle != null);
                    Assert.That(isRefused, Is.EqualTo(!look.IsPossible || route.Template.DescribeObstacle(look) != null), look + " to " + route.Destination.Id);
                    if (!isRefused)
                        Assert.That(runner.Check(recipe.CreateRequest(courses)).Where(finding => finding.IsObstacle).Select(finding => finding.Message), Is.Empty, look + " to " + route.Destination.Id);
                }
            }
        }

        /// <summary>A value that a decided step limits tells why the recipe cannot have it, and which destination does not take it.</summary>
        /// <param name="step">The step, which the recipe asks as all the others.</param>
        /// <param name="value">The value.</param>
        /// <param name="limiting">The step that limits it, the only decided one.</param>
        /// <param name="limitingValue">The value of that step.</param>
        /// <param name="obstacle">The name of the text that tells why.</param>
        /// <param name="destination">The destination that does not take the value, or null.</param>
        [TestCase(RecipeStep.Colorants, PresentationColorants.Cmyk, RecipeStep.Medium, PresentationMedium.Display, nameof(MiscText.DisplayHasOnlyRgb), null)]
        [TestCase(RecipeStep.Colorants, PresentationColorants.SpotColors, RecipeStep.Medium, PresentationMedium.Display, nameof(MiscText.DisplayHasOnlyRgb), null)]
        [TestCase(RecipeStep.Colorants, PresentationColorants.SpotColors, RecipeStep.MapColors, PresentationMapColors.IofColors, nameof(MiscText.IofColorsHaveNoSpotColors), null)]
        [TestCase(RecipeStep.Rasterizing, PresentationRasterizer.NotPurplePen, RecipeStep.Colorants, PresentationColorants.Rgb, nameof(MiscText.NotPurplePenRasterizesOnlyCmyk), null)]
        [TestCase(RecipeStep.Medium, PresentationMedium.Display, RecipeStep.Colorants, PresentationColorants.Cmyk, nameof(MiscText.DisplayHasOnlyRgb), null)]
        [TestCase(RecipeStep.Medium, PresentationMedium.Display, RecipeStep.Rasterizing, PresentationRasterizer.NotPurplePen, nameof(MiscText.NotPurplePenRasterizesOnlyCmyk), null)]
        [TestCase(RecipeStep.MapColors, PresentationMapColors.IofColors, RecipeStep.Colorants, PresentationColorants.SpotColors, nameof(MiscText.IofColorsHaveNoSpotColors), null)]
        [TestCase(RecipeStep.Colorants, PresentationColorants.SpotColors, RecipeStep.Destination, "file:svg", nameof(MiscText.RouteTakesNoSpotColors), "file:svg")]
        [TestCase(RecipeStep.Rasterizing, PresentationRasterizer.NotPurplePen, RecipeStep.Destination, "file:pdf", nameof(MiscText.RouteTakesNoReducedPresentation), "file:pdf")]
        [TestCase(RecipeStep.Rasterizing, PresentationRasterizer.Device, RecipeStep.Destination, "file:separated-tiff", nameof(MiscText.RouteTakesOnlyReducedPresentation), "file:separated-tiff")]
        [TestCase(RecipeStep.Colorants, PresentationColorants.Rgb, RecipeStep.Destination, "file:separated-tiff", nameof(MiscText.RouteTakesOnlyReducedPresentation), "file:separated-tiff")]
        [TestCase(RecipeStep.Destination, "file:pdf", RecipeStep.Rasterizing, PresentationRasterizer.NotPurplePen, nameof(MiscText.RouteTakesNoReducedPresentation), null)]
        [TestCase(RecipeStep.Destination, "file:separated-tiff", RecipeStep.Rasterizing, PresentationRasterizer.Device, nameof(MiscText.RouteTakesOnlyReducedPresentation), null)]
        [TestCase(RecipeStep.Content, PrintContent.Descriptions, RecipeStep.Destination, "file:svg", nameof(MiscText.DestinationDoesNotTakeContent), null)]
        public void ObstacleOfAValueTellsWhy(RecipeStep step, object value, RecipeStep limiting, object limitingValue, string obstacle, string? destination)
        {
            Recipe recipe = (from look in EnumerateLooks().Where(look => look.IsPossible).OrderBy(look => look.Colorants != PresentationColorants.Cmyk)
                             from route in runner.FindRoutes(PrintContent.Courses).Where(route => route.Template.DescribeObstacle(look) == null)
                             select CreateRecipe(look, route) with { AskedSteps = RecipeSteps.All.Where(other => other != limiting).ToArray() }).First(candidate => Equals(candidate.GetValue(limiting), limitingValue));
            RecipeStepValue found = steps.FindValues(recipe, step).Single(candidate => Equals(candidate.Value, value));
            Assert.That(found.Obstacle, Is.EqualTo(MiscText.ResourceManager.GetString(obstacle)));
            Assert.That(found.ObstacleDestination?.Id, Is.EqualTo(destination));
        }

        /// <summary>The steps of the look do not concern a content without a map and a file with course data, and neither do the page and the route concern data.</summary>
        /// <param name="content">The content.</param>
        /// <param name="destination">The destination.</param>
        /// <param name="notConcerned">The steps that do not concern the recipe, apart from those of the look.</param>
        [TestCase(PrintContent.Courses, "file:map-file", RecipeStep.Page, RecipeStep.Route)]
        [TestCase(PrintContent.Courses, "file:iof-xml", RecipeStep.Page, RecipeStep.Route)]
        [TestCase(PrintContent.Descriptions, "file:pdf")]
        [TestCase(PrintContent.Descriptions, "printer", RecipeStep.JobAndFiles)]
        [TestCase(PrintContent.PunchCards, "printer", RecipeStep.JobAndFiles)]
        public void StepsDoNotConcernEachContentAndDestination(PrintContent content, string destination, params RecipeStep[] notConcerned)
        {
            Recipe recipe = CreateRecipe(MapPresentation.ScreenedLaserPrinting, runner.FindRoutes(content).Single(route => route.Destination.Id == destination));
            Assert.That(RecipeSteps.All.Where(step => steps.GetState(recipe, step) == RecipeStepState.NotConcerned), Is.EqualTo(stepsOfLook.Concat(notConcerned).Order()));
        }

        /// <summary>The page, and the job and the files, concern exactly the routes that take settings of the step.</summary>
        [Test]
        public void StepsOfTheSettingsConcernTheRoutesThatTakeThem()
        {
            foreach (PrintRoute route in Enum.GetValues<PrintContent>().SelectMany(runner.FindRoutes)) {
                RouteSettings defaults = runner.CompleteSettings(route, new RouteSettings());
                foreach (RecipeStep step in new[] { RecipeStep.Page, RecipeStep.JobAndFiles })
                    Assert.That(steps.Concerns(CreateRecipe(MapPresentation.ProcessTones, route), step), Is.EqualTo(Recipe.FindSettings(step).Any(setting => setting.GetValue(defaults) != null)), step + " of " + route.Template.Content + " to " + route.Destination.Id);
            }
        }

        /// <summary>The depth reduction concerns a recipe whose dots NotPurplePen makes.</summary>
        [Test]
        public void DepthReductionConcernsTheDotsOfNotPurplePen()
        {
            Assert.That(steps.GetState(decided.Ask(RecipeStep.DepthReduction, true), RecipeStep.DepthReduction), Is.EqualTo(RecipeStepState.NotConcerned));
            Recipe screened = OpenEvent.Recipes.Find("application:screened-laser-printing");
            Assert.That(steps.GetState(screened, RecipeStep.DepthReduction), Is.EqualTo(RecipeStepState.Decided));
            Assert.That(steps.GetState(screened.Ask(RecipeStep.DepthReduction, true), RecipeStep.DepthReduction), Is.EqualTo(RecipeStepState.Asked));
        }

        /// <summary>The preset recipes ask their content, page, destination, and job and files. Each destination has one route, which follows.</summary>
        [Test]
        public void PresetRecipesAskWhatIsNotTheirLook()
        {
            foreach (Recipe recipe in OpenEvent.Recipes.All) {
                Assert.That(FindSteps(recipe, RecipeStepState.Asked), Is.EqualTo(new[] { RecipeStep.Content, RecipeStep.Page, RecipeStep.Destination, RecipeStep.JobAndFiles }), recipe.Id);
                Assert.That(FindSteps(recipe, RecipeStepState.Follows), Is.EqualTo(new[] { RecipeStep.Route }), recipe.Id);
            }
        }

        /// <summary>An asked step follows when the steps before it, or the decided steps after it, leave it one value.</summary>
        [Test]
        public void AskedStepFollowsWhenOneValueIsLeft()
        {
            Recipe recipe = decided.WithValue(RecipeStep.Medium, PresentationMedium.Display).WithValue(RecipeStep.Colorants, PresentationColorants.Rgb) with { AskedSteps = new[] { RecipeStep.Colorants, RecipeStep.Rasterizing } };
            Assert.That(FindSteps(recipe, RecipeStepState.Follows), Is.EqualTo(new[] { RecipeStep.Colorants, RecipeStep.Rasterizing }), "a display has RGB");

            recipe = OpenEvent.Recipes.Find("application:screened-laser-printing") with { AskedSteps = new[] { RecipeStep.Medium, RecipeStep.MapColors, RecipeStep.Colorants } };
            Assert.That(FindSteps(recipe, RecipeStepState.Follows), Is.EqualTo(new[] { RecipeStep.Medium, RecipeStep.Colorants }), "NotPurplePen makes the dots");
            Assert.That(FindSteps(recipe, RecipeStepState.Asked), Is.EqualTo(new[] { RecipeStep.MapColors }));
        }

        /// <summary>A choice moves the values that do not go with it to the first possible ones, and tells which steps moved.</summary>
        [Test]
        public void ChoiceMovesTheValuesThatDoNotGoWithIt()
        {
            RecipeChange toDots = steps.Choose(decided, RecipeStep.Rasterizing, decided.WithValue(RecipeStep.Rasterizing, PresentationRasterizer.NotPurplePen));
            Assert.That(toDots.MovedSteps, Is.EqualTo(new[] { RecipeStep.Destination, RecipeStep.Route }));
            Assert.That((toDots.Recipe.Destination, toDots.Recipe.Route), Is.EqualTo(("file:separated-tiff", "separated-tiff-file")));

            RecipeChange toDisplay = steps.Choose(toDots.Recipe, RecipeStep.Medium, toDots.Recipe.WithValue(RecipeStep.Medium, PresentationMedium.Display));
            Assert.That(toDisplay.MovedSteps, Is.EqualTo(new[] { RecipeStep.Colorants, RecipeStep.Rasterizing, RecipeStep.Destination, RecipeStep.Route }));
            Assert.That(toDisplay.Recipe.Look, Is.EqualTo(MapPresentation.Display with { Id = null }));
            Assert.That(toDisplay.Recipe.Destination, Is.EqualTo("printer"), "the first destination");

            RecipeChange toCmyk = steps.Choose(toDisplay.Recipe, RecipeStep.Medium, toDisplay.Recipe.WithValue(RecipeStep.Medium, PresentationMedium.Paper));
            Assert.That(toCmyk.MovedSteps, Is.Empty, "the paper goes with everything");
        }

        /// <summary>A choice that the steps before it do not allow is not made.</summary>
        [Test]
        public void ImpossibleChoiceIsNotMade()
        {
            Recipe recipe = decided.WithValue(RecipeStep.Rasterizing, PresentationRasterizer.NotPurplePen).WithValue(RecipeStep.Destination, "file:separated-tiff").WithValue(RecipeStep.Route, "separated-tiff-file");
            RecipeChange change = steps.Choose(recipe, RecipeStep.Destination, recipe.WithValue(RecipeStep.Destination, "file:pdf"));
            Assert.That(change.Recipe, Is.EqualTo(recipe));
        }

        /// <summary>An answer to an asked step moves no decided step, also when the decided step is after it.</summary>
        [Test]
        public void AnswerMovesNoDecidedStep()
        {
            Recipe recipe = decided.Ask(RecipeStep.Medium, true);
            Assert.That(steps.Choose(recipe, RecipeStep.Medium, recipe.WithValue(RecipeStep.Medium, PresentationMedium.Display)).Recipe, Is.EqualTo(recipe), "the decided CMYK needs paper");

            recipe = recipe.Ask(RecipeStep.Colorants, true);
            RecipeChange change = steps.Choose(recipe, RecipeStep.Medium, recipe.WithValue(RecipeStep.Medium, PresentationMedium.Display));
            Assert.That(change.MovedSteps, Is.EqualTo(new[] { RecipeStep.Colorants }));
            Assert.That(change.Recipe.Look, Is.EqualTo(MapPresentation.Display with { Id = null }));
        }

        /// <summary>The look that a file with course data leaves out does not keep the user from another destination, unless the recipe has decided the look and asks the destination.</summary>
        [Test]
        public void LookOfDataDoesNotLimitTheDestination()
        {
            Recipe data = CreateRecipe(MapPresentation.ScreenedLaserPrinting, runner.FindRoutes(PrintContent.Courses).Single(route => route.Id == "gpx-file"));
            RecipeChange change = steps.Choose(data, RecipeStep.Destination, data.WithValue(RecipeStep.Destination, "file:pdf"));
            Assert.That(change.Recipe.Destination, Is.EqualTo("file:pdf"));
            Assert.That(change.MovedSteps, Is.EqualTo(new[] { RecipeStep.Rasterizing, RecipeStep.Route }));

            Recipe asking = data.Ask(RecipeStep.Destination, true).Ask(RecipeStep.Route, true);
            Assert.That(steps.FindValues(asking, RecipeStep.Destination).Single(value => Equals(value.Value, "file:pdf")).Obstacle, Is.EqualTo(MiscText.RouteTakesNoReducedPresentation));
        }

        /// <summary>A recipe whose destination or route there is not here has the first possible one, and asks it.</summary>
        [Test]
        public void MissingDestinationIsAsked()
        {
            Recipe recipe = decided.WithValue(RecipeStep.Destination, "queue:maps").WithValue(RecipeStep.Route, "queue-tiff");
            Recipe adapted = steps.Adapt(recipe);
            Assert.That((adapted.Destination, adapted.Route), Is.EqualTo(("printer", "system-raster")));
            Assert.That(adapted.AskedSteps, Is.EqualTo(new[] { RecipeStep.Destination, RecipeStep.Route }));
            Assert.That(steps.GetState(adapted, RecipeStep.Destination), Is.EqualTo(RecipeStepState.Asked));

            adapted = steps.Adapt(decided.WithValue(RecipeStep.Route, "old-route"));
            Assert.That((adapted.Destination, adapted.Route), Is.EqualTo(("file:pdf", "pdf-file")));
            Assert.That(adapted.AskedSteps, Is.EqualTo(new[] { RecipeStep.Route }));
            Assert.That(steps.Adapt(decided), Is.EqualTo(decided));
        }

        /// <summary>Without the printing of the platform, there is no printer among the destinations.</summary>
        [Test]
        public void PlatformWithoutPrintingHasNoPrinter()
        {
            openEvent.Printing = null;
            try {
                RecipeSteps withoutPrinter = new RecipeSteps(openEvent.CreateRunner());
                Assert.That(withoutPrinter.FindValues(decided, RecipeStep.Destination).Select(value => value.Value), Has.No.Member("printer"));
                Recipe punchCards = withoutPrinter.Choose(decided, RecipeStep.Content, decided.WithValue(RecipeStep.Content, PrintContent.PunchCards)).Recipe.Ask(RecipeStep.Destination, true);
                Assert.That(withoutPrinter.GetState(punchCards, RecipeStep.Destination), Is.EqualTo(RecipeStepState.Follows), "a PDF is the only destination");
            }
            finally {
                openEvent.Printing = new StandInPrinting(printUsingPdf: true);
            }
        }

        // ===== Helpers =====

        // All the combinations of the choices of a look, also those that there are not.
        private static IEnumerable<MapPresentation> EnumerateLooks()
        {
            return from medium in Enum.GetValues<PresentationMedium>()
                   from mapColors in Enum.GetValues<PresentationMapColors>()
                   from colorants in Enum.GetValues<PresentationColorants>()
                   from rasterizer in Enum.GetValues<PresentationRasterizer>()
                   select new MapPresentation { Medium = medium, MapColors = mapColors, Colorants = colorants, Rasterizer = rasterizer };
        }

        // Creates a recipe that has decided all its steps.
        private static Recipe CreateRecipe(MapPresentation look, PrintRoute route)
        {
            return new Recipe { Name = "Evening", Look = look, Content = route.Template.Content, Destination = route.Destination.Id, Route = route.Id };
        }

        // The steps of a recipe that have a state.
        private IEnumerable<RecipeStep> FindSteps(Recipe recipe, RecipeStepState state)
        {
            return RecipeSteps.All.Where(step => steps.GetState(recipe, step) == state);
        }
    }
}
