// RecipeStepsTests.cs
//
// Tests of how the steps of a recipe limit each other.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;
using PurplePen.ViewModels;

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
        /// The steps refuse exactly the combinations of a look, a content, a destination and a format that the presentation or the route refuses.
        /// Each of the others makes a request in which the check finds no obstacle.
        /// </summary>
        [Test]
        public void StepsRefuseWhatThePresentationAndTheRouteRefuse()
        {
            CourseSelection courses = CourseSelection.AllOf(openEvent.Controller.GetEventDB(), hasAllControls: false);
            foreach (MapPresentation look in EnumerateLooks()) {
                foreach (PrintRoute route in Enum.GetValues<PrintContent>().SelectMany(runner.FindRoutes)) {
                    Recipe recipe = CreateRecipe(look, route);
                    bool isRefused = RecipeSteps.All.Where(step => recipe.GetValue(step) != null)
                        .Any(step => !steps.FindValues(recipe, step).Single(value => Equals(value.Value, recipe.GetValue(step))).IsPossible);
                    Assert.That(isRefused, Is.EqualTo(!look.IsPossible || !route.Template.CanDraw(look)), Describe(recipe));
                    if (!isRefused)
                        Assert.That(runner.Check(recipe.CreateRequest(courses)).Where(finding => finding.IsObstacle).Select(finding => finding.Message), Is.Empty, Describe(recipe));
                }
            }
        }

        /// <summary>
        /// With each combination of the choices, and whichever steps the recipe asks, each step has a value that is possible. Each of the others
        /// tells why it is not, and the reason is true. A choice of a possible value gives a combination that is possible too.
        /// </summary>
        [Test]
        public void EachStepHasAPossibleValueAndEachOtherTellsWhy()
        {
            RecipeStep[] stepsWithValues = RecipeSteps.All.Where(step => decided.GetValue(step) != null).ToArray();
            Recipe[] combinations = (from look in EnumerateLooks()
                                     from route in Enum.GetValues<PrintContent>().SelectMany(runner.FindRoutes)
                                     where look.IsPossible && route.Template.CanDraw(look)
                                     select CreateRecipe(look, route)).ToArray();
            HashSet<object> CombinationsOf(IEnumerable<Recipe> recipes) => recipes.Select(recipe => (object)string.Join(" ", stepsWithValues.Select(recipe.GetValue))).ToHashSet();
            HashSet<object> possible = CombinationsOf(combinations);
            HashSet<TextReference> reasons = new HashSet<TextReference>();

            foreach (Recipe combination in combinations) {
                for (int asked = 0; asked < 1 << stepsWithValues.Length; ++asked) {
                    Recipe recipe = combination with { AskedSteps = stepsWithValues.Where((step, index) => (asked & 1 << index) != 0).ToArray() };
                    foreach (RecipeStep step in stepsWithValues) {
                        IReadOnlyList<RecipeStepValue> values = steps.FindValues(recipe, step);
                        if (!values.Any(value => value.IsPossible))
                            Assert.Fail(step + " has no possible value: " + Describe(recipe));
                        foreach (RecipeStepValue value in values) {
                            TextReference? reason = RecipeNames.OfObstacle(step, value, steps.FindRoute(recipe));
                            if (value.IsPossible != (reason == null) || (reason != null && !IsTrue(reason, recipe, step, value.Value)))
                                Assert.Fail(step + " " + value.Value + " tells " + reason + ": " + Describe(recipe));
                            if (reason != null)
                                reasons.Add(reason);
                            else if (steps.Choose(recipe, step, recipe.WithValue(step, value.Value)).Recipe is Recipe chosen && (!Equals(chosen.GetValue(step), value.Value) || !possible.IsSupersetOf(CombinationsOf(new[] { chosen }))))
                                Assert.Fail(step + " " + value.Value + " gives " + Describe(chosen) + ": " + Describe(recipe));
                        }
                    }
                }
            }
            Assert.That(combinations, Has.Length.EqualTo(124));
            Assert.That(reasons.Select(reason => reason.Key).Distinct(), Has.Exactly(10).Items);
            UserInterfaceTexts.AssertExist(reasons);
        }

        // Is the reason true with which a value of a step of a recipe is not possible?
        private static bool IsTrue(TextReference reason, Recipe recipe, RecipeStep step, object value)
        {
            MapPresentation look = recipe.Look, withValue = recipe.WithValue(step, value).Look;
            PrintFormat format = (step == RecipeStep.Format) ? (PrintFormat)value : recipe.Format;
            bool hasSpotColors = withValue.Colorants == PresentationColorants.SpotColors;
            switch (reason.Key) {
                case "Recipe_courseDataIsNotPrinted": return recipe.Content == PrintContent.CourseData && Equals(value, "printer");
                case "Recipe_destinationIsDecided": return !recipe.Asks(RecipeStep.Destination) && ((TextReference)reason.Arguments[0]).Key == "PrintAndExport_destination_" + ((recipe.Destination == "printer") ? "Printer" : "File");
                case "Recipe_formatIsDecided": return !recipe.Asks(RecipeStep.Format) && ((TextReference)reason.Arguments[0]).Key == "PrintAndExport_format_" + recipe.Format;
                case "Recipe_displayHasOnlyRgb": return withValue.Medium == PresentationMedium.Display && withValue.Colorants != PresentationColorants.Rgb;
                case "Recipe_iofColorsHaveNoSpotColors": return withValue.MapColors == PresentationMapColors.IofColors && hasSpotColors;
                case "Recipe_svgHasNoSpotColors": return format == PrintFormat.Svg && hasSpotColors;
                case "Recipe_notPurplePenRasterizesOnlyCmyk": return withValue.Rasterizer == PresentationRasterizer.NotPurplePen && withValue.Colorants != PresentationColorants.Cmyk;
                case "Recipe_notPurplePenRasterizesOnlyForPaper": return withValue.Rasterizer == PresentationRasterizer.NotPurplePen && withValue.Medium == PresentationMedium.Display;
                case "Recipe_whenTheDeviceRasterizes": return look.Rasterizer == PresentationRasterizer.NotPurplePen && !Equals(value, PrintFormat.SeparatedTiff);
                case "Recipe_whenNotPurplePenRasterizes": return look.Rasterizer == PresentationRasterizer.Device && Equals(value, PrintFormat.SeparatedTiff);
                default: return false;
            }
        }

        /// <summary>A value that a decided step limits tells when it is available, or which decided choice prevents it.</summary>
        /// <param name="step">The step, which the recipe asks as all the others.</param>
        /// <param name="value">The value.</param>
        /// <param name="limiting">The step that limits it, the only decided one.</param>
        /// <param name="limitingValue">The value of that step.</param>
        /// <param name="obstacle">The text that tells why.</param>
        [TestCase(RecipeStep.Colorants, PresentationColorants.Cmyk, RecipeStep.Medium, PresentationMedium.Display, "Recipe_displayHasOnlyRgb")]
        [TestCase(RecipeStep.Colorants, PresentationColorants.SpotColors, RecipeStep.Medium, PresentationMedium.Display, "Recipe_displayHasOnlyRgb")]
        [TestCase(RecipeStep.Medium, PresentationMedium.Display, RecipeStep.Colorants, PresentationColorants.Cmyk, "Recipe_displayHasOnlyRgb")]
        [TestCase(RecipeStep.Colorants, PresentationColorants.SpotColors, RecipeStep.MapColors, PresentationMapColors.IofColors, "Recipe_iofColorsHaveNoSpotColors")]
        [TestCase(RecipeStep.MapColors, PresentationMapColors.IofColors, RecipeStep.Colorants, PresentationColorants.SpotColors, "Recipe_iofColorsHaveNoSpotColors")]
        [TestCase(RecipeStep.Rasterizing, PresentationRasterizer.NotPurplePen, RecipeStep.Colorants, PresentationColorants.Rgb, "Recipe_notPurplePenRasterizesOnlyCmyk")]
        [TestCase(RecipeStep.Colorants, PresentationColorants.Rgb, RecipeStep.Rasterizing, PresentationRasterizer.NotPurplePen, "Recipe_notPurplePenRasterizesOnlyCmyk")]
        [TestCase(RecipeStep.Medium, PresentationMedium.Display, RecipeStep.Rasterizing, PresentationRasterizer.NotPurplePen, "Recipe_notPurplePenRasterizesOnlyForPaper")]
        [TestCase(RecipeStep.Rasterizing, PresentationRasterizer.NotPurplePen, RecipeStep.Medium, PresentationMedium.Display, "Recipe_notPurplePenRasterizesOnlyForPaper")]
        [TestCase(RecipeStep.Destination, "printer", RecipeStep.Rasterizing, PresentationRasterizer.NotPurplePen, "Recipe_whenTheDeviceRasterizes")]
        [TestCase(RecipeStep.Format, PrintFormat.Pdf, RecipeStep.Rasterizing, PresentationRasterizer.NotPurplePen, "Recipe_whenTheDeviceRasterizes")]
        [TestCase(RecipeStep.Format, PrintFormat.Gif, RecipeStep.Rasterizing, PresentationRasterizer.NotPurplePen, "Recipe_whenTheDeviceRasterizes")]
        [TestCase(RecipeStep.Format, PrintFormat.SeparatedTiff, RecipeStep.Rasterizing, PresentationRasterizer.Device, "Recipe_whenNotPurplePenRasterizes")]
        [TestCase(RecipeStep.Format, PrintFormat.Svg, RecipeStep.Colorants, PresentationColorants.SpotColors, "Recipe_svgHasNoSpotColors")]
        [TestCase(RecipeStep.Colorants, PresentationColorants.SpotColors, RecipeStep.Format, PrintFormat.Svg, "Recipe_svgHasNoSpotColors")]
        [TestCase(RecipeStep.Rasterizing, PresentationRasterizer.NotPurplePen, RecipeStep.Format, PrintFormat.Pdf, "Recipe_formatIsDecided(PrintAndExport_format_Pdf)")]
        [TestCase(RecipeStep.Rasterizing, PresentationRasterizer.Device, RecipeStep.Format, PrintFormat.SeparatedTiff, "Recipe_formatIsDecided(PrintAndExport_format_SeparatedTiff)")]
        [TestCase(RecipeStep.Colorants, PresentationColorants.Rgb, RecipeStep.Format, PrintFormat.SeparatedTiff, "Recipe_formatIsDecided(PrintAndExport_format_SeparatedTiff)")]
        [TestCase(RecipeStep.Content, PrintContent.Descriptions, RecipeStep.Format, PrintFormat.Svg, "Recipe_formatIsDecided(PrintAndExport_format_Svg)")]
        [TestCase(RecipeStep.Content, PrintContent.CourseMaps, RecipeStep.Format, PrintFormat.Gpx, "Recipe_formatIsDecided(PrintAndExport_format_Gpx)")]
        [TestCase(RecipeStep.Content, PrintContent.CourseData, RecipeStep.Destination, "printer", "Recipe_destinationIsDecided(PrintAndExport_destination_Printer)")]
        [TestCase(RecipeStep.Rasterizing, PresentationRasterizer.NotPurplePen, RecipeStep.Destination, "printer", "Recipe_destinationIsDecided(PrintAndExport_destination_Printer)")]
        [TestCase(RecipeStep.Destination, "printer", RecipeStep.Content, PrintContent.CourseData, "Recipe_courseDataIsNotPrinted")]
        public void ObstacleOfAValueTellsWhy(RecipeStep step, object value, RecipeStep limiting, object limitingValue, string obstacle)
        {
            Recipe recipe = (from look in EnumerateLooks().Where(look => look.IsPossible).OrderBy(look => look.Colorants != PresentationColorants.Cmyk)
                             from route in Enum.GetValues<PrintContent>().SelectMany(runner.FindRoutes).OrderBy(route => route.Destination.Kind != PrintDestinationKind.File)
                             where route.Template.CanDraw(look)
                             select CreateRecipe(look, route) with { AskedSteps = RecipeSteps.All.Where(other => other != limiting).ToArray() }).First(candidate => Equals(candidate.GetValue(limiting), limitingValue));
            RecipeStepValue found = steps.FindValues(recipe, step).Single(candidate => Equals(candidate.Value, value));
            Assert.That(RecipeNames.OfObstacle(step, found, steps.FindRoute(recipe))?.ToString(), Is.EqualTo(obstacle));
        }

        /// <summary>
        /// The formats of the files are those in which the other choices let the content go into a file, whichever the destination of the recipe is.
        /// </summary>
        [Test]
        public void FilesHaveTheFormatsThatGoWithTheOtherChoices()
        {
            PrintFormat[] ofSpotColors = { PrintFormat.Pdf, PrintFormat.Png, PrintFormat.Jpeg, PrintFormat.Gif }, ofData = { PrintFormat.MapFile, PrintFormat.IofXml, PrintFormat.Gpx, PrintFormat.Kml, PrintFormat.RouteGadget };
            foreach (string destination in new[] { "file", "printer" }) {
                Recipe toDestination = decided with { Destination = destination, Format = (destination == "file") ? PrintFormat.Pdf : PrintFormat.Raster };
                AssertFormats(toDestination, PrintFormat.Pdf, PrintFormat.Svg, PrintFormat.Png, PrintFormat.Jpeg, PrintFormat.Gif);
                AssertFormats(toDestination.WithValue(RecipeStep.Colorants, PresentationColorants.SpotColors), ofSpotColors);
                AssertFormats(toDestination.WithValue(RecipeStep.Content, PrintContent.Descriptions), PrintFormat.Pdf);
            }
            AssertFormats(decided with { Look = MapPresentation.ScreenedLaserPrinting, Format = PrintFormat.SeparatedTiff }, PrintFormat.SeparatedTiff);
            AssertFormats(decided with { Look = MapPresentation.ScreenedLaserPrinting, Content = PrintContent.CourseData, Format = PrintFormat.Gpx }, ofData);

            void AssertFormats(Recipe recipe, params PrintFormat[] formats) => Assert.That(steps.FindFormats(recipe, PrintDestination.File), Is.EqualTo(formats), Describe(recipe));
        }

        /// <summary>
        /// The steps of the look concern only the course maps, and the page does not concern course data. They leave the recipe as soon as the user
        /// selects the content.
        /// </summary>
        /// <param name="content">The content.</param>
        /// <param name="format">The format.</param>
        /// <param name="notConcerned">The steps that do not concern the recipe, apart from those of the look.</param>
        [TestCase(PrintContent.CourseData, PrintFormat.MapFile, RecipeStep.Page)]
        [TestCase(PrintContent.CourseData, PrintFormat.IofXml, RecipeStep.Page)]
        [TestCase(PrintContent.Descriptions, PrintFormat.Pdf)]
        [TestCase(PrintContent.Descriptions, PrintFormat.Raster, RecipeStep.JobAndFiles)]
        [TestCase(PrintContent.PunchCards, PrintFormat.Raster, RecipeStep.JobAndFiles)]
        public void StepsDoNotConcernEachContentAndDestination(PrintContent content, PrintFormat format, params RecipeStep[] notConcerned)
        {
            Recipe recipe = CreateRecipe(MapPresentation.ScreenedLaserPrinting, runner.FindRoutes(content).Single(route => route.Format == format));
            Assert.That(RecipeSteps.All.Where(step => steps.GetState(recipe, step) == RecipeStepState.NotConcerned), Is.EqualTo(stepsOfLook.Concat(notConcerned).Order()));

            Recipe asking = decided with { AskedSteps = RecipeSteps.All };
            Recipe chosen = steps.Choose(asking, RecipeStep.Content, asking.WithValue(RecipeStep.Content, content)).Recipe;
            Assert.That(FindSteps(chosen, RecipeStepState.NotConcerned), Is.EqualTo(stepsOfLook.Concat(notConcerned.Where(step => step == RecipeStep.Page)).Order()));
        }

        /// <summary>The page, and the job and the files, concern exactly the routes that take settings of the step.</summary>
        [Test]
        public void StepsOfTheSettingsConcernTheRoutesThatTakeThem()
        {
            foreach (PrintRoute route in Enum.GetValues<PrintContent>().SelectMany(runner.FindRoutes)) {
                RouteSettings defaults = runner.CompleteSettings(route, new RouteSettings());
                foreach (RecipeStep step in new[] { RecipeStep.Page, RecipeStep.JobAndFiles })
                    Assert.That(steps.Concerns(CreateRecipe(MapPresentation.ProcessTones, route), step), Is.EqualTo(Recipe.FindSettings(step).Any(setting => setting.GetValue(defaults) != null)), step + " of " + route.Template.Content + " as " + route.Format);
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

        /// <summary>The preset recipes ask their content, page, destination, format, and job and files.</summary>
        [Test]
        public void PresetRecipesAskWhatIsNotTheirLook()
        {
            RecipeStep[] asked = { RecipeStep.Content, RecipeStep.Page, RecipeStep.Destination, RecipeStep.Format, RecipeStep.JobAndFiles };
            foreach (Recipe recipe in OpenEvent.Recipes.All) {
                Assert.That(FindSteps(recipe, RecipeStepState.Asked), Is.EqualTo(asked), recipe.Id);
                Assert.That(FindSteps(recipe, RecipeStepState.Follows), Is.Empty, recipe.Id);
            }
        }

        /// <summary>
        /// The format follows when the content has one format without settings at the destination, as the pages to the printer and a PDF of the control
        /// descriptions. It is asked when its settings are open, also with one format.
        /// </summary>
        [Test]
        public void FormatFollowsWhenThereIsNothingToSelect()
        {
            Recipe asking = decided.Ask(RecipeStep.Format, true), withoutMap = asking.WithValue(RecipeStep.Content, PrintContent.Descriptions), screened = OpenEvent.Recipes.Find("application:screened-laser-printing");
            Assert.That(steps.GetState(asking, RecipeStep.Format), Is.EqualTo(RecipeStepState.Asked));
            Assert.That(steps.GetState(asking with { Destination = "printer", Format = PrintFormat.Raster }, RecipeStep.Format), Is.EqualTo(RecipeStepState.Follows));
            Assert.That(steps.GetState(withoutMap, RecipeStep.Format), Is.EqualTo(RecipeStepState.Follows));
            Assert.That((steps.HasSeveralValues(screened, RecipeStep.Format), steps.GetState(screened, RecipeStep.Format)), Is.EqualTo((false, RecipeStepState.Asked)), "a world file beside each image");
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
            Assert.That(toDots.MovedSteps, Is.EqualTo(new[] { RecipeStep.Format }));
            Assert.That((toDots.Recipe.Destination, toDots.Recipe.Format), Is.EqualTo(("file", PrintFormat.SeparatedTiff)));

            RecipeChange toDisplay = steps.Choose(toDots.Recipe, RecipeStep.Medium, toDots.Recipe.WithValue(RecipeStep.Medium, PresentationMedium.Display));
            Assert.That(toDisplay.MovedSteps, Is.EqualTo(new[] { RecipeStep.Colorants, RecipeStep.Rasterizing, RecipeStep.Format }));
            Assert.That(toDisplay.Recipe.Look, Is.EqualTo(MapPresentation.Display));
            Assert.That((toDisplay.Recipe.Destination, toDisplay.Recipe.Format), Is.EqualTo(("file", PrintFormat.Pdf)), "the first format of the files");

            RecipeChange toCmyk = steps.Choose(toDisplay.Recipe, RecipeStep.Medium, toDisplay.Recipe.WithValue(RecipeStep.Medium, PresentationMedium.Paper));
            Assert.That(toCmyk.MovedSteps, Is.Empty, "the paper goes with everything");

            RecipeChange toData = steps.Choose(decided, RecipeStep.Content, decided.WithValue(RecipeStep.Content, PrintContent.CourseData));
            Assert.That((toData.Recipe.Format, toData.MovedSteps.Single()), Is.EqualTo((PrintFormat.MapFile, RecipeStep.Format)));
            RecipeChange toPrinter = steps.Choose(decided, RecipeStep.Destination, decided.WithValue(RecipeStep.Destination, "printer"));
            Assert.That((toPrinter.Recipe.Format, toPrinter.MovedSteps.Single()), Is.EqualTo((PrintFormat.Raster, RecipeStep.Format)));
        }

        /// <summary>A choice that the steps before it do not allow is not made.</summary>
        [Test]
        public void ImpossibleChoiceIsNotMade()
        {
            Recipe recipe = decided.WithValue(RecipeStep.Rasterizing, PresentationRasterizer.NotPurplePen).WithValue(RecipeStep.Format, PrintFormat.SeparatedTiff);
            Assert.That(steps.Choose(recipe, RecipeStep.Destination, recipe.WithValue(RecipeStep.Destination, "printer")).Recipe, Is.EqualTo(recipe));
            Assert.That(steps.Choose(recipe, RecipeStep.Format, recipe.WithValue(RecipeStep.Format, PrintFormat.Pdf)).Recipe, Is.EqualTo(recipe));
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
            Assert.That(change.Recipe.Look, Is.EqualTo(MapPresentation.Display));
        }

        /// <summary>The look, which course data leaves out, does not keep the user from the course maps. It then limits their formats.</summary>
        [Test]
        public void LookOfDataDoesNotLimitTheContent()
        {
            Recipe data = CreateRecipe(MapPresentation.ScreenedLaserPrinting, runner.FindRoutes(PrintContent.CourseData).Single(route => route.Format == PrintFormat.Gpx));
            RecipeChange change = steps.Choose(data, RecipeStep.Content, data.WithValue(RecipeStep.Content, PrintContent.CourseMaps));
            Assert.That((change.Recipe.Content, change.Recipe.Format), Is.EqualTo((PrintContent.CourseMaps, PrintFormat.SeparatedTiff)));
            Assert.That(change.MovedSteps, Is.EqualTo(new[] { RecipeStep.Format }));
        }

        /// <summary>A recipe whose destination or format there is not here has the first possible one, and asks it.</summary>
        [Test]
        public void MissingDestinationIsAsked()
        {
            Recipe adapted = steps.Adapt(decided.WithValue(RecipeStep.Destination, "queue:maps"));
            Assert.That((adapted.Destination, adapted.Format), Is.EqualTo(("printer", PrintFormat.Raster)));
            Assert.That(adapted.AskedSteps, Is.EqualTo(new[] { RecipeStep.Destination, RecipeStep.Format }));
            Assert.That(steps.GetState(adapted, RecipeStep.Destination), Is.EqualTo(RecipeStepState.Asked));

            adapted = steps.Adapt(decided.WithValue(RecipeStep.Format, PrintFormat.Gpx));
            Assert.That((adapted.Destination, adapted.Format), Is.EqualTo(("file", PrintFormat.Pdf)));
            Assert.That(adapted.AskedSteps, Is.EqualTo(new[] { RecipeStep.Format }));
            Assert.That(steps.Adapt(decided), Is.EqualTo(decided));
        }

        /// <summary>Without the printing of the platform, there is no printer among the destinations.</summary>
        [Test]
        public void PlatformWithoutPrintingHasNoPrinter()
        {
            openEvent.Printing = null;
            try {
                RecipeSteps withoutPrinter = new RecipeSteps(openEvent.CreateRunner());
                Recipe asking = decided.Ask(RecipeStep.Destination, true);
                Assert.That(withoutPrinter.FindValues(asking, RecipeStep.Destination).Select(value => value.Value), Is.EqualTo(new[] { "file" }));
                Assert.That(withoutPrinter.GetState(asking, RecipeStep.Destination), Is.EqualTo(RecipeStepState.Follows), "a file is the only destination");
                Assert.That(withoutPrinter.GetState(asking with { Look = MapPresentation.ScreenedLaserPrinting, Format = PrintFormat.SeparatedTiff }, RecipeStep.Destination), Is.EqualTo(RecipeStepState.Asked), "the TIFF has a device");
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
            return new Recipe { Name = "Evening", Look = look, Content = route.Template.Content, Destination = route.Destination.Id, Format = route.Format };
        }

        // Describes the choices of a recipe and which steps it asks.
        private static string Describe(Recipe recipe)
        {
            return string.Join(" ", RecipeSteps.All.Select(step => recipe.GetValue(step) + (recipe.Asks(step) ? "?" : "")).Where(text => text.Length > 0));
        }

        // The steps of a recipe that have a state.
        private IEnumerable<RecipeStep> FindSteps(Recipe recipe, RecipeStepState state)
        {
            return RecipeSteps.All.Where(step => steps.GetState(recipe, step) == state);
        }
    }
}
