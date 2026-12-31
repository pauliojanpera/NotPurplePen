// RecipeStepsTests.cs
//
// Tests of the questions of a recipe in their steps, and of how the answers limit each other.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Tries the combinations of the answers, and the choices and the answers of the user.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class RecipeStepsTests
    {
        private static readonly RecipeStep[] stepsOfLook = { RecipeStep.Medium, RecipeStep.MapColors, RecipeStep.Colorants, RecipeStep.Rasterizing, RecipeStep.DepthReduction };

        // The questions whose answers limit each other.
        private static readonly RecipeQuestion[] limitingQuestions = { RecipeQuestion.Content, RecipeQuestion.Medium, RecipeQuestion.MapColors, RecipeQuestion.Colorants, RecipeQuestion.Rasterizing, RecipeQuestion.Destination, RecipeQuestion.Format };

        private OpenEvent openEvent = null!;
        private PrintAndExportRunner runner = null!;
        private RecipeSteps steps = null!;

        // A recipe that has decided all its questions: a PDF of the process tones.
        private Recipe decided = null!;

        /// <summary>Opens the event, and identifies the colors of its map.</summary>
        [OneTimeSetUp]
        public async Task OpenTheEvent()
        {
            openEvent = await OpenEvent.OpenAsync(new StandInPrinting(printUsingPdf: true));
            openEvent.IdentifyMapColors();
            runner = openEvent.CreateRunner();
            steps = new RecipeSteps(runner);
            decided = OpenEvent.Recipes.Find("application:process-tones") with { AskedQuestions = Array.Empty<RecipeQuestion>() };
        }

        /// <summary>Closes the event.</summary>
        [OneTimeTearDown]
        public void CloseTheEvent()
        {
            openEvent.Dispose();
        }

        // ===== The questions and their flags =====

        /// <summary>
        /// The steps have their questions in the order in which the user sees them, in one group or in several. The answers to seven questions limit
        /// others, and each is a main question in each recipe.
        /// </summary>
        [Test]
        public void EachQuestionBelongsToAStep()
        {
            Assert.That(RecipeSteps.All.SelectMany(RecipeSteps.QuestionsOf), Is.EqualTo(RecipeSteps.AllQuestions));
            Assert.That(RecipeSteps.All.Select(step => RecipeSteps.QuestionsOf(step).Count()), Is.EqualTo(new[] { 7, 1, 2, 1, 1, 1, 3, 3, 12, 4 }));
            Assert.That(RecipeSteps.AllQuestions.Where(question => decided.GetValue(question) != null), Is.EqualTo(limitingQuestions));
            Assert.That(limitingQuestions.Select(question => RecipeSteps.GroupOf(question).First()), Is.EqualTo(limitingQuestions));
            Assert.That(RecipeSteps.AllQuestions.GroupBy(question => RecipeSteps.GroupOf(question).First()).Select(group => group.ToArray()), Is.EqualTo(RecipeSteps.AllQuestions.Select(question => RecipeSteps.GroupOf(question).ToArray()).DistinctBy(group => group[0])));
        }

        /// <summary>
        /// The questions of a recipe are those that have to do with its content, its destination and its format. The first one of each group is a main
        /// question, whose answer the others of the group refine.
        /// </summary>
        /// <param name="content">The content.</param>
        /// <param name="format">The format, which tells the destination.</param>
        /// <param name="questions">The questions, step by step, with a line between the groups of a step.</param>
        [TestCase(PrintContent.CourseMaps, PrintFormat.Raster, "Content Courses PartsOfMap, Medium, MapColors, Colorants, Rasterizing, LargePrintArea WidePage, Destination | TargetDevice, Format, Copies Pauses")]
        [TestCase(PrintContent.CourseMaps, PrintFormat.Pdf, "Content Courses PartsOfMap, Medium, MapColors, Colorants, Rasterizing, LargePrintArea WidePage, Destination Folder | TargetDevice, Format MapContent, FileDivision FileNames")]
        [TestCase(PrintContent.CourseMaps, PrintFormat.Svg, "Content Courses PartsOfMap, Medium, MapColors, Colorants, Rasterizing, LargePrintArea WidePage, Destination Folder | TargetDevice, Format SvgBitmaps SvgCompression SvgPatterns SvgUnionForm MapContent, FileDivision FileNames")]
        [TestCase(PrintContent.CourseMaps, PrintFormat.Png, "Content Courses PartsOfMap, Medium, MapColors, Colorants, Rasterizing, WidePage, Destination Folder | TargetDevice, Format ImageResolution WorldFile, FileNames")]
        [TestCase(PrintContent.CourseMaps, PrintFormat.Jpeg, "Content Courses PartsOfMap, Medium, MapColors, Colorants, Rasterizing, WidePage, Destination Folder | TargetDevice, Format ImageResolution ImageQuality WorldFile, FileNames")]
        [TestCase(PrintContent.CourseMaps, PrintFormat.SeparatedTiff, "Content Courses PartsOfMap, Medium, MapColors Shades, Colorants, Rasterizing, DepthReduction, WidePage, Destination Folder | TargetDevice, Format WorldFile, FileNames")]
        [TestCase(PrintContent.CourseData, PrintFormat.MapFile, "Content Courses, Destination Folder, Format MapFileVersion, FileNames")]
        [TestCase(PrintContent.CourseData, PrintFormat.IofXml, "Content, Destination Folder, Format XmlVersion, FileNames")]
        [TestCase(PrintContent.CourseData, PrintFormat.Gpx, "Content Courses, Destination Folder, Format WaypointPrefix, FileNames")]
        [TestCase(PrintContent.CourseData, PrintFormat.Kml, "Content Courses, Destination Folder, Format, FileDivision FileNames")]
        [TestCase(PrintContent.CourseData, PrintFormat.RouteGadget, "Content, Destination Folder, Format XmlVersion, FileNames")]
        [TestCase(PrintContent.Descriptions, PrintFormat.Raster, "Content Courses DescriptionCopies DescriptionAppearance, Paper, Destination, Format")]
        [TestCase(PrintContent.Descriptions, PrintFormat.Pdf, "Content Courses DescriptionCopies DescriptionAppearance, Paper, Destination Folder, Format, FileNames")]
        [TestCase(PrintContent.PunchCards, PrintFormat.Raster, "Content Courses PunchCardCopies PunchCardAppearance, Paper, Destination, Format")]
        [TestCase(PrintContent.PunchCards, PrintFormat.Pdf, "Content Courses PunchCardCopies PunchCardAppearance, Paper, Destination Folder, Format, FileNames")]
        public void RecipeHasTheQuestionsOfItsRoute(PrintContent content, PrintFormat format, string questions)
        {
            MapPresentation look = (format == PrintFormat.SeparatedTiff) ? MapPresentation.ScreenedLaserPrinting with { MapColors = PresentationMapColors.IofColors } : MapPresentation.ProcessTones;
            Recipe recipe = CreateRecipe(look, runner.FindRoutes(content).Single(route => route.Format == format));
            IGrouping<RecipeQuestion?, RecipeQuestion>[] groups = RecipeSteps.AllQuestions.Where(question => steps.Concerns(recipe, question)).GroupBy(question => steps.FindMainQuestion(recipe, question)).ToArray();
            Assert.That(string.Join(", ", groups.GroupBy(group => RecipeSteps.StepOf(group.First())).Select(ofStep => string.Join(" | ", ofStep.Select(group => string.Join(" ", group))))), Is.EqualTo(questions));
            Assert.That(groups.Select(group => group.Key), Is.EqualTo(groups.Select(group => group.First())));
            Assert.That(RecipeSteps.AllQuestions.Where(question => steps.FindMainQuestion(recipe, question) == null), Is.EqualTo(RecipeSteps.AllQuestions.Where(question => !RecipeSteps.GroupOf(question).Any(other => steps.Concerns(recipe, other)))));
        }

        /// <summary>
        /// The questions that refine the answer to a main question have its flag, until the user gives one a flag of its own. The next change of the
        /// main question takes them all along. Those of the choices that the recipe has not now follow too.
        /// </summary>
        [Test]
        public void RefiningQuestionFollowsTheMainQuestion()
        {
            Recipe asking = steps.Ask(decided, RecipeQuestion.Format, true);
            Assert.That(asking.AskedQuestions, Is.EqualTo(RecipeSteps.QuestionsOf(RecipeStep.Format)));
            Recipe own = steps.Ask(asking, RecipeQuestion.MapContent, false);
            Assert.That(own.AskedQuestions, Is.EqualTo(asking.AskedQuestions.Except(new[] { RecipeQuestion.MapContent })));
            Assert.That(steps.Ask(own, RecipeQuestion.Format, false).AskedQuestions, Is.Empty);
            Assert.That(steps.Ask(steps.Ask(own, RecipeQuestion.Format, false), RecipeQuestion.Format, true).AskedQuestions, Is.EqualTo(asking.AskedQuestions));

            // The folder follows the destination, and the device is a main question of its own.
            Assert.That(steps.Ask(decided, RecipeQuestion.Destination, true).AskedQuestions, Is.EqualTo(new[] { RecipeQuestion.Destination, RecipeQuestion.Folder }));
            Assert.That(steps.Ask(decided, RecipeQuestion.TargetDevice, true).AskedQuestions, Is.EqualTo(new[] { RecipeQuestion.TargetDevice }));

            // The large print area is the main question of the page of a PDF, and the wide page is that of an image.
            Recipe ofPage = steps.Ask(decided, RecipeQuestion.WidePage, true), ofImage = ofPage.WithValue(RecipeQuestion.Format, PrintFormat.Png);
            Assert.That(ofPage.AskedQuestions, Is.EqualTo(new[] { RecipeQuestion.WidePage }));
            Assert.That((steps.GetState(ofPage, RecipeStep.Page), steps.GetState(ofImage, RecipeStep.Page)), Is.EqualTo((RecipeQuestionState.Asked, RecipeQuestionState.Asked)));
            Assert.That(steps.Ask(steps.Ask(ofImage, RecipeQuestion.WidePage, false), RecipeQuestion.WidePage, true).AskedQuestions, Is.EqualTo(RecipeSteps.QuestionsOf(RecipeStep.Page)));
        }

        /// <summary>The state of a step is that of the question that the application has to ask, or of one that follows, or else it is decided.</summary>
        [Test]
        public void StepHasTheFirstStateOfItsQuestions()
        {
            Assert.That(steps.GetState(decided, RecipeStep.Content), Is.EqualTo(RecipeQuestionState.Decided));
            Recipe asksCourses = decided.Ask(RecipeQuestion.Courses, true);
            Assert.That((steps.GetState(asksCourses, RecipeStep.Content), steps.GetState(asksCourses, RecipeQuestion.Content), steps.GetState(asksCourses, RecipeQuestion.PartsOfMap)),
                        Is.EqualTo((RecipeQuestionState.Asked, RecipeQuestionState.Decided, RecipeQuestionState.Decided)));

            // The decided format leaves the content one value.
            Recipe asksContent = decided.WithValue(RecipeQuestion.Format, PrintFormat.Svg).Ask(RecipeQuestion.Content, true);
            Assert.That((steps.GetState(asksContent, RecipeStep.Content), steps.GetState(asksContent, RecipeQuestion.Content)), Is.EqualTo((RecipeQuestionState.Follows, RecipeQuestionState.Follows)));
            Assert.That(steps.GetState(asksContent.Ask(RecipeQuestion.Courses, true), RecipeStep.Content), Is.EqualTo(RecipeQuestionState.Asked));
            Assert.That(steps.GetState(asksContent, RecipeStep.DepthReduction), Is.EqualTo(RecipeQuestionState.NotConcerned));
        }

        // ===== The limits =====

        /// <summary>
        /// The questions refuse exactly the combinations of a look, a content, a destination and a format that the presentation or the route refuses.
        /// Each of the others makes a request in which the check finds no obstacle.
        /// </summary>
        [Test]
        public void QuestionsRefuseWhatThePresentationAndTheRouteRefuse()
        {
            CourseSelection courses = CourseSelection.AllOf(openEvent.Controller.GetEventDB(), hasAllControls: false);
            foreach (MapPresentation look in EnumerateLooks()) {
                foreach (PrintRoute route in Enum.GetValues<PrintContent>().SelectMany(runner.FindRoutes)) {
                    Recipe recipe = CreateRecipe(look, route);
                    bool isRefused = limitingQuestions.Any(question => !steps.FindValues(recipe, question).Single(value => Equals(value.Value, recipe.GetValue(question))).IsPossible);
                    Assert.That(isRefused, Is.EqualTo(!look.IsPossible || !route.Template.CanDraw(look)), Describe(recipe));
                    if (!isRefused)
                        Assert.That(runner.Check(recipe.CreateRequest(courses)).Where(finding => finding.IsObstacle).Select(finding => finding.Message), Is.Empty, Describe(recipe));
                }
            }
        }

        /// <summary>
        /// With each combination of the choices, and whichever questions the recipe asks, each question has a value that is possible. Each of the
        /// others tells why it is not, and the reason is true. A choice of a possible value gives a combination that is possible too.
        /// </summary>
        [Test]
        public void EachQuestionHasAPossibleValueAndEachOtherTellsWhy()
        {
            Recipe[] combinations = (from look in EnumerateLooks()
                                     from route in Enum.GetValues<PrintContent>().SelectMany(runner.FindRoutes)
                                     where look.IsPossible && route.Template.CanDraw(look)
                                     select CreateRecipe(look, route)).ToArray();
            HashSet<object> CombinationsOf(IEnumerable<Recipe> recipes) => recipes.Select(recipe => (object)string.Join(" ", limitingQuestions.Select(recipe.GetValue))).ToHashSet();
            HashSet<object> possible = CombinationsOf(combinations);
            HashSet<TextReference> reasons = new HashSet<TextReference>();

            foreach (Recipe combination in combinations) {
                for (int asked = 0; asked < 1 << limitingQuestions.Length; ++asked) {
                    Recipe recipe = combination with { AskedQuestions = limitingQuestions.Where((question, index) => (asked & 1 << index) != 0).ToArray() };
                    foreach (RecipeQuestion question in limitingQuestions) {
                        IReadOnlyList<RecipeQuestionValue> values = steps.FindValues(recipe, question);
                        if (!values.Any(value => value.IsPossible))
                            Assert.Fail(question + " has no possible value: " + Describe(recipe));
                        foreach (RecipeQuestionValue value in values) {
                            TextReference? reason = RecipeNames.OfObstacle(question, value, steps.FindRoute(recipe));
                            if (value.IsPossible != (reason == null) || (reason != null && !IsTrue(reason, recipe, question, value.Value)))
                                Assert.Fail(question + " " + value.Value + " tells " + reason + ": " + Describe(recipe));
                            if (reason != null)
                                reasons.Add(reason);
                            else if (steps.Choose(recipe, question, recipe.WithValue(question, value.Value)).Recipe is Recipe chosen && (!Equals(chosen.GetValue(question), value.Value) || !possible.IsSupersetOf(CombinationsOf(new[] { chosen }))))
                                Assert.Fail(question + " " + value.Value + " gives " + Describe(chosen) + ": " + Describe(recipe));
                        }
                    }
                }
            }
            Assert.That(combinations, Has.Length.EqualTo(124));
            Assert.That(reasons.Select(reason => reason.Key).Distinct(), Has.Exactly(10).Items);
            UserInterfaceTexts.AssertExist(reasons);
        }

        // Is the reason true with which a value of a question of a recipe is not possible?
        private static bool IsTrue(TextReference reason, Recipe recipe, RecipeQuestion question, object value)
        {
            MapPresentation look = recipe.Look, withValue = recipe.WithValue(question, value).Look;
            PrintFormat format = (question == RecipeQuestion.Format) ? (PrintFormat)value : recipe.Format;
            bool hasSpotColors = withValue.Colorants == PresentationColorants.SpotColors;
            switch (reason.Key) {
                case "Recipe_courseDataIsNotPrinted": return recipe.Content == PrintContent.CourseData && Equals(value, "printer");
                case "Recipe_destinationIsDecided": return !recipe.Asks(RecipeQuestion.Destination) && ((TextReference)reason.Arguments[0]).Key == "PrintAndExport_destination_" + ((recipe.Destination == "printer") ? "Printer" : "File");
                case "Recipe_formatIsDecided": return !recipe.Asks(RecipeQuestion.Format) && ((TextReference)reason.Arguments[0]).Key == "PrintAndExport_format_" + recipe.Format;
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

        /// <summary>A value that a decided question limits tells when it is available, or which decided choice prevents it.</summary>
        /// <param name="question">The question, which the recipe asks as all the others.</param>
        /// <param name="value">The value.</param>
        /// <param name="limiting">The question that limits it, the only decided one.</param>
        /// <param name="limitingValue">The value of that question.</param>
        /// <param name="obstacle">The text that tells why.</param>
        [TestCase(RecipeQuestion.Colorants, PresentationColorants.Cmyk, RecipeQuestion.Medium, PresentationMedium.Display, "Recipe_displayHasOnlyRgb")]
        [TestCase(RecipeQuestion.Colorants, PresentationColorants.SpotColors, RecipeQuestion.Medium, PresentationMedium.Display, "Recipe_displayHasOnlyRgb")]
        [TestCase(RecipeQuestion.Medium, PresentationMedium.Display, RecipeQuestion.Colorants, PresentationColorants.Cmyk, "Recipe_displayHasOnlyRgb")]
        [TestCase(RecipeQuestion.Colorants, PresentationColorants.SpotColors, RecipeQuestion.MapColors, PresentationMapColors.IofColors, "Recipe_iofColorsHaveNoSpotColors")]
        [TestCase(RecipeQuestion.MapColors, PresentationMapColors.IofColors, RecipeQuestion.Colorants, PresentationColorants.SpotColors, "Recipe_iofColorsHaveNoSpotColors")]
        [TestCase(RecipeQuestion.Rasterizing, PresentationRasterizer.NotPurplePen, RecipeQuestion.Colorants, PresentationColorants.Rgb, "Recipe_notPurplePenRasterizesOnlyCmyk")]
        [TestCase(RecipeQuestion.Colorants, PresentationColorants.Rgb, RecipeQuestion.Rasterizing, PresentationRasterizer.NotPurplePen, "Recipe_notPurplePenRasterizesOnlyCmyk")]
        [TestCase(RecipeQuestion.Medium, PresentationMedium.Display, RecipeQuestion.Rasterizing, PresentationRasterizer.NotPurplePen, "Recipe_notPurplePenRasterizesOnlyForPaper")]
        [TestCase(RecipeQuestion.Rasterizing, PresentationRasterizer.NotPurplePen, RecipeQuestion.Medium, PresentationMedium.Display, "Recipe_notPurplePenRasterizesOnlyForPaper")]
        [TestCase(RecipeQuestion.Destination, "printer", RecipeQuestion.Rasterizing, PresentationRasterizer.NotPurplePen, "Recipe_whenTheDeviceRasterizes")]
        [TestCase(RecipeQuestion.Format, PrintFormat.Pdf, RecipeQuestion.Rasterizing, PresentationRasterizer.NotPurplePen, "Recipe_whenTheDeviceRasterizes")]
        [TestCase(RecipeQuestion.Format, PrintFormat.Gif, RecipeQuestion.Rasterizing, PresentationRasterizer.NotPurplePen, "Recipe_whenTheDeviceRasterizes")]
        [TestCase(RecipeQuestion.Format, PrintFormat.SeparatedTiff, RecipeQuestion.Rasterizing, PresentationRasterizer.Device, "Recipe_whenNotPurplePenRasterizes")]
        [TestCase(RecipeQuestion.Format, PrintFormat.Svg, RecipeQuestion.Colorants, PresentationColorants.SpotColors, "Recipe_svgHasNoSpotColors")]
        [TestCase(RecipeQuestion.Colorants, PresentationColorants.SpotColors, RecipeQuestion.Format, PrintFormat.Svg, "Recipe_svgHasNoSpotColors")]
        [TestCase(RecipeQuestion.Rasterizing, PresentationRasterizer.NotPurplePen, RecipeQuestion.Format, PrintFormat.Pdf, "Recipe_formatIsDecided(PrintAndExport_format_Pdf)")]
        [TestCase(RecipeQuestion.Rasterizing, PresentationRasterizer.Device, RecipeQuestion.Format, PrintFormat.SeparatedTiff, "Recipe_formatIsDecided(PrintAndExport_format_SeparatedTiff)")]
        [TestCase(RecipeQuestion.Colorants, PresentationColorants.Rgb, RecipeQuestion.Format, PrintFormat.SeparatedTiff, "Recipe_formatIsDecided(PrintAndExport_format_SeparatedTiff)")]
        [TestCase(RecipeQuestion.Content, PrintContent.Descriptions, RecipeQuestion.Format, PrintFormat.Svg, "Recipe_formatIsDecided(PrintAndExport_format_Svg)")]
        [TestCase(RecipeQuestion.Content, PrintContent.CourseMaps, RecipeQuestion.Format, PrintFormat.Gpx, "Recipe_formatIsDecided(PrintAndExport_format_Gpx)")]
        [TestCase(RecipeQuestion.Content, PrintContent.CourseData, RecipeQuestion.Destination, "printer", "Recipe_destinationIsDecided(PrintAndExport_destination_Printer)")]
        [TestCase(RecipeQuestion.Rasterizing, PresentationRasterizer.NotPurplePen, RecipeQuestion.Destination, "printer", "Recipe_destinationIsDecided(PrintAndExport_destination_Printer)")]
        [TestCase(RecipeQuestion.Destination, "printer", RecipeQuestion.Content, PrintContent.CourseData, "Recipe_courseDataIsNotPrinted")]
        public void ObstacleOfAValueTellsWhy(RecipeQuestion question, object value, RecipeQuestion limiting, object limitingValue, string obstacle)
        {
            Recipe recipe = (from look in EnumerateLooks().Where(look => look.IsPossible).OrderBy(look => look.Colorants != PresentationColorants.Cmyk)
                             from route in Enum.GetValues<PrintContent>().SelectMany(runner.FindRoutes).OrderBy(route => route.Destination.Kind != PrintDestinationKind.File)
                             where route.Template.CanDraw(look)
                             select CreateRecipe(look, route) with { AskedQuestions = RecipeSteps.AllQuestions.Where(other => other != limiting).ToArray() }).First(candidate => Equals(candidate.GetValue(limiting), limitingValue));
            RecipeQuestionValue found = steps.FindValues(recipe, question).Single(candidate => Equals(candidate.Value, value));
            Assert.That(RecipeNames.OfObstacle(question, found, steps.FindRoute(recipe))?.ToString(), Is.EqualTo(obstacle));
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
                AssertFormats(toDestination.WithValue(RecipeQuestion.Colorants, PresentationColorants.SpotColors), ofSpotColors);
                AssertFormats(toDestination.WithValue(RecipeQuestion.Content, PrintContent.Descriptions), PrintFormat.Pdf);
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
            Assert.That(FindSteps(recipe, RecipeQuestionState.NotConcerned), Is.EqualTo(stepsOfLook.Concat(notConcerned).Order()));

            Recipe asking = decided with { AskedQuestions = RecipeSteps.AllQuestions };
            Recipe chosen = steps.Choose(asking, RecipeQuestion.Content, asking.WithValue(RecipeQuestion.Content, content)).Recipe;
            Assert.That(FindSteps(chosen, RecipeQuestionState.NotConcerned), Is.EqualTo(stepsOfLook.Concat(notConcerned.Where(step => step == RecipeStep.Page)).Order()));
        }

        /// <summary>The depth reduction concerns a recipe whose dots NotPurplePen makes, and the shades one that has IOF colors.</summary>
        [Test]
        public void MethodsAndShadesConcernTheirLooks()
        {
            Assert.That(steps.GetState(decided.Ask(RecipeQuestion.DepthReduction, true), RecipeQuestion.DepthReduction), Is.EqualTo(RecipeQuestionState.NotConcerned));
            Recipe screened = OpenEvent.Recipes.Find("application:screened-laser-printing");
            Assert.That(steps.GetState(screened, RecipeQuestion.DepthReduction), Is.EqualTo(RecipeQuestionState.Decided));
            Assert.That(steps.GetState(screened.Ask(RecipeQuestion.DepthReduction, true), RecipeQuestion.DepthReduction), Is.EqualTo(RecipeQuestionState.Asked));

            Recipe asksShades = decided.Ask(RecipeQuestion.Shades, true);
            Assert.That(steps.GetState(asksShades, RecipeQuestion.Shades), Is.EqualTo(RecipeQuestionState.NotConcerned));
            Assert.That(steps.GetState(asksShades.WithValue(RecipeQuestion.MapColors, PresentationMapColors.IofColors), RecipeQuestion.Shades), Is.EqualTo(RecipeQuestionState.Asked));
        }

        /// <summary>The preset recipes ask all the questions of the content, the page, the destination, the format, and the job and the files.</summary>
        [Test]
        public void PresetRecipesAskWhatIsNotTheirLook()
        {
            RecipeStep[] asked = { RecipeStep.Content, RecipeStep.Page, RecipeStep.Destination, RecipeStep.Format, RecipeStep.JobAndFiles };
            foreach (Recipe recipe in OpenEvent.Recipes.All) {
                Assert.That(FindSteps(recipe, RecipeQuestionState.Asked), Is.EqualTo(asked), recipe.Id);
                Assert.That(FindSteps(recipe, RecipeQuestionState.Follows), Is.Empty, recipe.Id);
                Assert.That(recipe.AskedQuestions, Is.EqualTo(asked.SelectMany(RecipeSteps.QuestionsOf)), recipe.Id);
            }
        }

        /// <summary>
        /// The format follows when the content has one format at the destination, as the pages to the printer and a PDF of the control descriptions. The
        /// application asks its settings also then.
        /// </summary>
        [Test]
        public void FormatFollowsWhenThereIsNothingToSelect()
        {
            Recipe asking = steps.Ask(decided, RecipeQuestion.Format, true), withoutMap = asking.WithValue(RecipeQuestion.Content, PrintContent.Descriptions), screened = OpenEvent.Recipes.Find("application:screened-laser-printing");
            Assert.That(steps.GetState(asking, RecipeStep.Format), Is.EqualTo(RecipeQuestionState.Asked));
            Assert.That(steps.GetState(asking with { Destination = "printer", Format = PrintFormat.Raster }, RecipeStep.Format), Is.EqualTo(RecipeQuestionState.Follows));
            Assert.That(steps.GetState(withoutMap, RecipeStep.Format), Is.EqualTo(RecipeQuestionState.Follows));
            Assert.That((steps.GetState(screened, RecipeQuestion.Format), steps.GetState(screened, RecipeQuestion.WorldFile), steps.GetState(screened, RecipeStep.Format)),
                        Is.EqualTo((RecipeQuestionState.Follows, RecipeQuestionState.Asked, RecipeQuestionState.Asked)), "a world file beside each image");
        }

        /// <summary>An asked question follows when the answers before it, or the decided ones after it, leave it one value.</summary>
        [Test]
        public void AskedQuestionFollowsWhenOneValueIsLeft()
        {
            Recipe recipe = decided.WithValue(RecipeQuestion.Medium, PresentationMedium.Display).WithValue(RecipeQuestion.Colorants, PresentationColorants.Rgb) with { AskedQuestions = new[] { RecipeQuestion.Colorants, RecipeQuestion.Rasterizing } };
            Assert.That(FindSteps(recipe, RecipeQuestionState.Follows), Is.EqualTo(new[] { RecipeStep.Colorants, RecipeStep.Rasterizing }), "a display has RGB");

            recipe = OpenEvent.Recipes.Find("application:screened-laser-printing") with { AskedQuestions = new[] { RecipeQuestion.Medium, RecipeQuestion.MapColors, RecipeQuestion.Colorants } };
            Assert.That(FindSteps(recipe, RecipeQuestionState.Follows), Is.EqualTo(new[] { RecipeStep.Medium, RecipeStep.Colorants }), "NotPurplePen makes the dots");
            Assert.That(FindSteps(recipe, RecipeQuestionState.Asked), Is.EqualTo(new[] { RecipeStep.MapColors }));
        }

        /// <summary>A choice moves the values that do not go with it to the first possible ones, and tells which questions moved.</summary>
        [Test]
        public void ChoiceMovesTheValuesThatDoNotGoWithIt()
        {
            RecipeChange toDots = steps.Choose(decided, RecipeQuestion.Rasterizing, decided.WithValue(RecipeQuestion.Rasterizing, PresentationRasterizer.NotPurplePen));
            Assert.That(toDots.MovedQuestions, Is.EqualTo(new[] { RecipeQuestion.Format }));
            Assert.That((toDots.Recipe.Destination, toDots.Recipe.Format), Is.EqualTo(("file", PrintFormat.SeparatedTiff)));

            RecipeChange toDisplay = steps.Choose(toDots.Recipe, RecipeQuestion.Medium, toDots.Recipe.WithValue(RecipeQuestion.Medium, PresentationMedium.Display));
            Assert.That(toDisplay.MovedQuestions, Is.EqualTo(new[] { RecipeQuestion.Colorants, RecipeQuestion.Rasterizing, RecipeQuestion.Format }));
            Assert.That(toDisplay.Recipe.Look, Is.EqualTo(MapPresentation.Display));
            Assert.That((toDisplay.Recipe.Destination, toDisplay.Recipe.Format), Is.EqualTo(("file", PrintFormat.Pdf)), "the first format of the files");

            RecipeChange toCmyk = steps.Choose(toDisplay.Recipe, RecipeQuestion.Medium, toDisplay.Recipe.WithValue(RecipeQuestion.Medium, PresentationMedium.Paper));
            Assert.That(toCmyk.MovedQuestions, Is.Empty, "the paper goes with everything");

            RecipeChange toData = steps.Choose(decided, RecipeQuestion.Content, decided.WithValue(RecipeQuestion.Content, PrintContent.CourseData));
            Assert.That((toData.Recipe.Format, toData.MovedQuestions.Single()), Is.EqualTo((PrintFormat.MapFile, RecipeQuestion.Format)));
            RecipeChange toPrinter = steps.Choose(decided, RecipeQuestion.Destination, decided.WithValue(RecipeQuestion.Destination, "printer"));
            Assert.That((toPrinter.Recipe.Format, toPrinter.MovedQuestions.Single()), Is.EqualTo((PrintFormat.Raster, RecipeQuestion.Format)));
        }

        /// <summary>A choice that the answers before it do not allow is not made.</summary>
        [Test]
        public void ImpossibleChoiceIsNotMade()
        {
            Recipe recipe = decided.WithValue(RecipeQuestion.Rasterizing, PresentationRasterizer.NotPurplePen).WithValue(RecipeQuestion.Format, PrintFormat.SeparatedTiff);
            Assert.That(steps.Choose(recipe, RecipeQuestion.Destination, recipe.WithValue(RecipeQuestion.Destination, "printer")).Recipe, Is.EqualTo(recipe));
            Assert.That(steps.Choose(recipe, RecipeQuestion.Format, recipe.WithValue(RecipeQuestion.Format, PrintFormat.Pdf)).Recipe, Is.EqualTo(recipe));
        }

        /// <summary>An answer to an asked question moves no decided one, also when the decided one is after it.</summary>
        [Test]
        public void AnswerMovesNoDecidedQuestion()
        {
            Recipe recipe = decided.Ask(RecipeQuestion.Medium, true);
            Assert.That(steps.Choose(recipe, RecipeQuestion.Medium, recipe.WithValue(RecipeQuestion.Medium, PresentationMedium.Display)).Recipe, Is.EqualTo(recipe), "the decided CMYK needs paper");

            recipe = recipe.Ask(RecipeQuestion.Colorants, true);
            RecipeChange change = steps.Choose(recipe, RecipeQuestion.Medium, recipe.WithValue(RecipeQuestion.Medium, PresentationMedium.Display));
            Assert.That(change.MovedQuestions, Is.EqualTo(new[] { RecipeQuestion.Colorants }));
            Assert.That(change.Recipe.Look, Is.EqualTo(MapPresentation.Display));
        }

        /// <summary>The look, which course data leaves out, does not keep the user from the course maps. It then limits their formats.</summary>
        [Test]
        public void LookOfDataDoesNotLimitTheContent()
        {
            Recipe data = CreateRecipe(MapPresentation.ScreenedLaserPrinting, runner.FindRoutes(PrintContent.CourseData).Single(route => route.Format == PrintFormat.Gpx));
            RecipeChange change = steps.Choose(data, RecipeQuestion.Content, data.WithValue(RecipeQuestion.Content, PrintContent.CourseMaps));
            Assert.That((change.Recipe.Content, change.Recipe.Format), Is.EqualTo((PrintContent.CourseMaps, PrintFormat.SeparatedTiff)));
            Assert.That(change.MovedQuestions, Is.EqualTo(new[] { RecipeQuestion.Format }));
        }

        /// <summary>A recipe whose destination or format there is not here has the first possible one, and asks it with the questions that refine it.</summary>
        [Test]
        public void MissingDestinationIsAsked()
        {
            Recipe adapted = steps.Adapt(decided.WithValue(RecipeQuestion.Destination, "queue:maps"));
            Assert.That((adapted.Destination, adapted.Format), Is.EqualTo(("printer", PrintFormat.Raster)));
            Assert.That(adapted.AskedQuestions, Is.EqualTo(new[] { RecipeQuestion.Destination, RecipeQuestion.Format }.SelectMany(RecipeSteps.GroupOf)));
            Assert.That(steps.GetState(adapted, RecipeStep.Destination), Is.EqualTo(RecipeQuestionState.Asked));

            adapted = steps.Adapt(decided.WithValue(RecipeQuestion.Format, PrintFormat.Gpx));
            Assert.That((adapted.Destination, adapted.Format), Is.EqualTo(("file", PrintFormat.Pdf)));
            Assert.That(adapted.AskedQuestions, Is.EqualTo(RecipeSteps.QuestionsOf(RecipeStep.Format)));
            Assert.That(steps.Adapt(decided), Is.EqualTo(decided));
        }

        /// <summary>The pages of a map that is a PDF file have the size of the map, so what becomes of a large print area has one answer, which the application does not ask.</summary>
        [Test]
        public async Task PagesOfAPdfMapAreNotDivided()
        {
            using OpenEvent withPdfMap = await OpenEvent.OpenAsync(new StandInPrinting(printUsingPdf: true));
            PrintAndExportRunner runnerOfPdfMap = withPdfMap.CreateRunner();
            RecipeSteps stepsOfPdfMap = new RecipeSteps(runnerOfPdfMap);
            Recipe asking = steps.Ask(decided, RecipeQuestion.LargePrintArea, true);
            Assert.That((runnerOfPdfMap.CanDividePrintAreas, stepsOfPdfMap.GetState(asking, RecipeQuestion.LargePrintArea)), Is.EqualTo((true, RecipeQuestionState.Asked)));
            withPdfMap.Controller.ChangeMapFile(MapType.PDF, Path.Combine(OpenEvent.FindSources(), "TestFiles", "controller", "marymoor.pdf"), 10000, 0);
            Assert.That((runnerOfPdfMap.CanDividePrintAreas, stepsOfPdfMap.GetState(asking, RecipeQuestion.LargePrintArea), stepsOfPdfMap.GetState(asking, RecipeQuestion.WidePage)), Is.EqualTo((false, RecipeQuestionState.Follows, RecipeQuestionState.Asked)));
        }

        /// <summary>Without the printing of the platform, there is no printer among the destinations.</summary>
        [Test]
        public void PlatformWithoutPrintingHasNoPrinter()
        {
            openEvent.Printing = null;
            try {
                RecipeSteps withoutPrinter = new RecipeSteps(openEvent.CreateRunner());
                Recipe asking = steps.Ask(decided, RecipeQuestion.Destination, true).Ask(RecipeQuestion.TargetDevice, true), screened = asking with { Look = MapPresentation.ScreenedLaserPrinting, Format = PrintFormat.SeparatedTiff };
                Assert.That(withoutPrinter.FindValues(asking, RecipeQuestion.Destination).Select(value => value.Value), Is.EqualTo(new[] { "file" }));
                Assert.That((withoutPrinter.GetState(asking, RecipeQuestion.Destination), withoutPrinter.GetState(asking, RecipeQuestion.Folder)), Is.EqualTo((RecipeQuestionState.Follows, RecipeQuestionState.Asked)), "a file is the only destination");
                Assert.That((withoutPrinter.GetState(screened, RecipeQuestion.Destination), withoutPrinter.GetState(screened, RecipeQuestion.TargetDevice)), Is.EqualTo((RecipeQuestionState.Follows, RecipeQuestionState.Asked)), "the TIFF has a device");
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

        // Creates a recipe that has decided all its questions.
        private static Recipe CreateRecipe(MapPresentation look, PrintRoute route)
        {
            return new Recipe { Name = "Evening", Look = look, Content = route.Template.Content, Destination = route.Destination.Id, Format = route.Format };
        }

        // Describes the choices of a recipe that limit each other, and which of them it asks.
        private static string Describe(Recipe recipe)
        {
            return string.Join(" ", limitingQuestions.Select(question => recipe.GetValue(question) + (recipe.Asks(question) ? "?" : "")));
        }

        // The steps of a recipe that have a state.
        private IEnumerable<RecipeStep> FindSteps(Recipe recipe, RecipeQuestionState state)
        {
            return RecipeSteps.All.Where(step => steps.GetState(recipe, step) == state);
        }
    }
}
