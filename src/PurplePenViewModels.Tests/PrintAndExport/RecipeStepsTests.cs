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
        private static readonly RecipeQuestion[] limitingQuestions = { RecipeQuestion.Content, RecipeQuestion.Courses, RecipeQuestion.Medium, RecipeQuestion.MapColors, RecipeQuestion.Colorants, RecipeQuestion.Rasterizing, RecipeQuestion.Destination, RecipeQuestion.Format };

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
        /// The steps have their questions in the order in which the user sees them, in one group or in several. The answers to eight questions limit
        /// others. The courses refine the content, and each of the others is a main question in each recipe.
        /// </summary>
        [Test]
        public void EachQuestionBelongsToAStep()
        {
            Assert.That(RecipeSteps.All.SelectMany(RecipeSteps.QuestionsOf), Is.EqualTo(RecipeSteps.AllQuestions));
            Assert.That(RecipeSteps.All.Select(step => RecipeSteps.QuestionsOf(step).Count()), Is.EqualTo(new[] { 7, 1, 2, 1, 1, 1, 3, 3, 12, 4 }));
            Assert.That(RecipeSteps.AllQuestions.Where(question => decided.GetValue(question) != null), Is.EqualTo(limitingQuestions));
            Assert.That(limitingQuestions.Where(question => RecipeSteps.GroupOf(question).First() != question), Is.EqualTo(new[] { RecipeQuestion.Courses }));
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
        [TestCase(PrintContent.CourseData, PrintFormat.IofXml, "Content Courses, Destination Folder, Format XmlVersion, FileNames")]
        [TestCase(PrintContent.CourseData, PrintFormat.Gpx, "Content Courses, Destination Folder, Format WaypointPrefix, FileNames")]
        [TestCase(PrintContent.CourseData, PrintFormat.Kml, "Content Courses, Destination Folder, Format, FileDivision FileNames")]
        [TestCase(PrintContent.CourseData, PrintFormat.RouteGadget, "Content Courses, Destination Folder, Format XmlVersion, FileNames")]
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
        /// The questions refuse exactly the combinations of a look, a content, a destination, a format and the courses that the presentation or the route
        /// refuses. Each of the others makes a request in which the check finds no obstacle.
        /// </summary>
        [Test]
        public void QuestionsRefuseWhatThePresentationAndTheRouteRefuse()
        {
            CourseSelection courses = CourseSelection.AllOf(openEvent.Controller.GetEventDB(), hasAllControls: false);
            foreach (MapPresentation look in EnumerateLooks()) {
                foreach (PrintRoute route in Enum.GetValues<PrintContent>().SelectMany(runner.FindRoutes)) {
                    foreach (CourseRange range in Enum.GetValues<CourseRange>()) {
                        Recipe recipe = CreateRecipe(look, route, range);
                        bool isRefused = limitingQuestions.Any(question => !steps.FindValues(recipe, question).Single(value => Equals(value.Value, recipe.GetValue(question))).IsPossible);
                        Assert.That(isRefused, Is.EqualTo(!IsPossible(look, route, range)), Describe(recipe));
                        if (!isRefused)
                            Assert.That(runner.Check(recipe.CreateRequest(courses)).Where(finding => finding.IsObstacle).Select(finding => finding.Message), Is.Empty, Describe(recipe));
                    }
                }
            }
        }

        /// <summary>
        /// Each choice in each combination of the answers, whichever questions the recipe asks, gives a combination that is possible too. The answers that limit
        /// the question stay as they are, and no fewer of the others can change: the content changes when there is no other way, an answer that refines
        /// another one changes before a main one, and then the last answers change before the first ones. A choice that the limiting answers do not allow
        /// changes nothing.
        /// </summary>
        [Test]
        public void ChoiceChangesTheFewestOtherAnswers()
        {
            Recipe[] combinations = EnumerateCombinations();
            Assert.That(combinations, Has.Length.EqualTo(230));
            object[][] possible = combinations.Select(AnswersOf).ToArray();
            foreach (Recipe combination in combinations) {
                foreach (RecipeQuestion question in limitingQuestions) {
                    foreach (object value in possible.Select(answers => answers[Array.IndexOf(limitingQuestions, question)]).Distinct()) {
                        // The combinations that have the value differ from the present answers in these questions.
                        object[] chosen = AnswersOf(combination.WithValue(question, value));
                        RecipeQuestion[][] ways = possible.Select(answers => FindChanges(chosen, answers)).Where(changes => !changes.Contains(question)).DistinctBy(changes => string.Join(" ", changes))
                            .OrderBy(CountChanges).ThenByDescending(changes => string.Concat(changes.Select(change => (char)change)), StringComparer.Ordinal).ToArray();
                        foreach (Recipe recipe in EnumerateFlags(combination, question)) {
                            RecipeQuestion[] limiting = FindLimiting(recipe, question);
                            RecipeQuestion[]? fewest = Array.Find(ways, changes => !changes.Intersect(limiting).Any());
                            RecipeChange change = steps.Choose(recipe, question, recipe.WithValue(question, value));
                            object[] result = AnswersOf(change.Recipe);
                            bool isRight = (fewest == null) ? ReferenceEquals(change.Recipe, recipe) && change.MovedQuestions.Count == 0
                                : result[Array.IndexOf(limitingQuestions, question)].Equals(value) && possible.Any(result.SequenceEqual) && !change.MovedQuestions.Intersect(limiting).Any()
                                  && change.MovedQuestions.SequenceEqual(fewest) && change.MovedQuestions.SequenceEqual(FindChanges(chosen, result));
                            if (!isRight)
                                Assert.Fail(question + " " + value + " gives " + Describe(change.Recipe) + ": " + Describe(recipe));
                        }
                    }
                }
            }
        }

        // The questions to which two combinations of the answers have different answers.
        private static RecipeQuestion[] FindChanges(object[] answers, object[] others)
        {
            return limitingQuestions.Where((question, index) => !answers[index].Equals(others[index])).ToArray();
        }

        // How much some changes are: whether the content is among them, how many they are, and how many of them are those of a main question.
        private static (bool, int, int) CountChanges(RecipeQuestion[] changes)
        {
            return (changes.Contains(RecipeQuestion.Content), changes.Length, changes.Count(question => question != RecipeQuestion.Courses));
        }

        /// <summary>
        /// In each combination of the answers, and whichever questions the recipe asks, each question has a value that is possible. Each of the others tells what
        /// it needs, and that is true: the recipe can have the value as soon as it has all of what the value needs, and not before. The reason is whole
        /// sentences in each language.
        /// </summary>
        [Test]
        public void EachQuestionHasAPossibleValueAndEachOtherTellsWhatItNeeds()
        {
            HashSet<TextReference> reasons = new HashSet<TextReference>();
            HashSet<string> tried = new HashSet<string>();
            foreach (RecipeQuestion question in limitingQuestions) {
                foreach (Recipe recipe in EnumerateCombinations().SelectMany(combination => EnumerateFlags(combination, question))) {
                    // The values follow from the answers that limit the question, and the formats also from the content and the destination.
                    IEnumerable<RecipeQuestion> limiting = FindLimiting(recipe, question).Union(new[] { RecipeQuestion.Content, RecipeQuestion.Destination }.Where(other => question == RecipeQuestion.Format));
                    if (!tried.Add(question + ": " + string.Join(" ", limiting.Select(other => other + " " + recipe.GetValue(other)))))
                        continue;

                    IReadOnlyList<RecipeQuestionValue> values = steps.FindValues(recipe, question);
                    if (!values.Any(value => value.IsPossible))
                        Assert.Fail(question + " has no possible value: " + Describe(recipe));
                    foreach (RecipeQuestionValue value in values.Where(value => !value.IsPossible)) {
                        if (!IsTrue(value, recipe, question))
                            Assert.Fail(question + " " + value.Value + " needs " + string.Join(", ", value.Conditions.Select(condition => condition.Question + " " + string.Join("/", condition.Values))) + ": " + Describe(recipe));
                        reasons.Add(RecipeNames.OfObstacle(value, recipe)!);
                    }
                    Assert.That(values.Where(value => value.IsPossible).Select(value => RecipeNames.OfObstacle(value, recipe)), Is.All.Null);
                }
            }

            UserInterfaceTexts.AssertExist(reasons);
            foreach (string file in UserInterfaceTexts.Files) {
                string[] sentences = reasons.Select(reason => UserInterfaceTexts.Compose(reason, UserInterfaceTexts.Read(file))).ToArray();
                Assert.That(sentences, Is.All.Match(@"^\p{Lu}[^{}.]*[^{}. ]\.( \p{Lu}[^{}.]*[^{}. ]\.)*$"), file);
                Assert.That(sentences, Is.Unique, file);
            }
            Assert.That(reasons, Has.Count.EqualTo(67));
        }

        // Is it true what a value of a question needs in a recipe?
        private bool IsTrue(RecipeQuestionValue value, Recipe recipe, RecipeQuestion question)
        {
            RecipeQuestion[] limiting = FindLimiting(recipe, question);
            if (value.Conditions.Any(condition => !limiting.Contains(condition.Question) || condition.Values.Contains(recipe.GetValue(condition.Question)) || condition.IsOfLaterQuestion != condition.Question > question))
                return false;

            // The user answers a question before this one in another way, and tells that the application asks a decided one after it.
            IEnumerable<Recipe> Fulfill(IEnumerable<Recipe> recipes, RecipeCondition condition) => recipes.SelectMany(one => condition.IsOfLaterQuestion ? new[] { one.Ask(condition.Question, true) } : condition.Values.Select(answer => one.WithValue(condition.Question, answer)));
            bool HasValue(Recipe one) => steps.FindValues(one, question).Single(candidate => Equals(candidate.Value, value.Value)).IsPossible;
            return value.Conditions.Aggregate((IEnumerable<Recipe>)new[] { recipe }, Fulfill).All(HasValue)
                   && value.Conditions.All(missing => !value.Conditions.Where(condition => condition != missing).Aggregate((IEnumerable<Recipe>)new[] { recipe }, Fulfill).Any(HasValue));
        }

        /// <summary>
        /// A value that the recipe cannot have tells with which answers to the questions before it the value is available, and which decided answers after it prevent
        /// it.
        /// </summary>
        /// <param name="answers">The answers of the recipe, in the order of the questions.</param>
        /// <param name="asked">The questions that the recipe asks.</param>
        /// <param name="question">The question.</param>
        /// <param name="value">The value.</param>
        /// <param name="english">The reason in English.</param>
        /// <param name="finnish">The reason in Finnish.</param>
        [TestCase("CourseMaps AllCourses Paper NumbersOfMap Cmyk Device file Pdf", "", RecipeQuestion.Format, PrintFormat.SeparatedTiff, "Available when NotPurplePen rasterizes.", "Käytettävissä, kun rasteroinnin tekee NotPurplePen.")]
        [TestCase("CourseMaps AllCourses Paper NumbersOfMap Rgb Device file Pdf", "", RecipeQuestion.Format, PrintFormat.SeparatedTiff, "Available when the colorants are CMYK and NotPurplePen rasterizes.", "Käytettävissä, kun väriaineina on CMYK ja rasteroinnin tekee NotPurplePen.")]
        [TestCase("CourseMaps AllCourses Display NumbersOfMap Rgb Device file Pdf", "", RecipeQuestion.Format, PrintFormat.SeparatedTiff, "Available when the medium is paper, the colorants are CMYK and NotPurplePen rasterizes.", "Käytettävissä, kun esitysmuoto on paperi, väriaineina on CMYK ja rasteroinnin tekee NotPurplePen.")]
        [TestCase("CourseMaps AllCourses Paper NumbersOfMap Cmyk NotPurplePen file SeparatedTiff", "", RecipeQuestion.Format, PrintFormat.Pdf, "Available when the device rasterizes.", "Käytettävissä, kun rasteroinnin tekee laite.")]
        [TestCase("CourseMaps AllCourses Paper NumbersOfMap Cmyk NotPurplePen file SeparatedTiff", "", RecipeQuestion.Destination, "printer", "Available when the device rasterizes.", "Käytettävissä, kun rasteroinnin tekee laite.")]
        [TestCase("CourseMaps AllCourses Paper NumbersOfMap SpotColors Device file Pdf", "", RecipeQuestion.Format, PrintFormat.Svg, "Available when the colorants are RGB or CMYK.", "Käytettävissä, kun väriaineina on RGB tai CMYK.")]
        [TestCase("CourseMaps AllCourses Display NumbersOfMap Rgb Device file Pdf", "", RecipeQuestion.Colorants, PresentationColorants.Cmyk, "Available when the medium is paper.", "Käytettävissä, kun esitysmuoto on paperi.")]
        [TestCase("CourseMaps AllCourses Paper IofColors Cmyk Device file Pdf", "", RecipeQuestion.Colorants, PresentationColorants.SpotColors, "Available when the map colors are the own numbers of the map.", "Käytettävissä, kun karttaväreinä ovat kartan omat luvut.")]
        [TestCase("CourseData AllCourses Paper NumbersOfMap Cmyk Device file Gpx", "", RecipeQuestion.Destination, "printer", "Available when the content is course maps, control descriptions or punch cards.", "Käytettävissä, kun sisältönä ovat ratapiirrokset, rastinmääritteet tai leimauskuviot.")]
        [TestCase("CourseData SelectedCourses Paper NumbersOfMap Cmyk Device file Gpx", "", RecipeQuestion.Format, PrintFormat.IofXml, "Available when all the courses are included.", "Käytettävissä, kun mukana ovat kaikki radat.")]
        [TestCase("CourseData AllCourses Paper NumbersOfMap Cmyk Device file IofXml", "", RecipeQuestion.Courses, CourseRange.SelectedCourses, "The format is decided: IOF XML.", "Muodoksi on päätetty IOF XML.")]
        [TestCase("CourseMaps AllCourses Paper NumbersOfMap Cmyk Device file Png", "Content", RecipeQuestion.Content, PrintContent.Descriptions, "The format is decided: PNG.", "Muodoksi on päätetty PNG.")]
        [TestCase("CourseMaps AllCourses Paper NumbersOfMap Cmyk Device printer Raster", "Content", RecipeQuestion.Content, PrintContent.CourseData, "The destination is decided: a printer. The format is decided: pixels to the driver.", "Kohteeksi on päätetty tulostin. Muodoksi on päätetty kuvapisteet ajurille.")]
        [TestCase("CourseMaps AllCourses Paper NumbersOfMap SpotColors Device file Pdf", "MapColors", RecipeQuestion.MapColors, PresentationMapColors.IofColors, "The colorants are decided: spot colors.", "Väriaineiksi on päätetty spottivärit.")]
        [TestCase("CourseMaps AllCourses Paper NumbersOfMap Rgb Device file Pdf", "Rasterizing", RecipeQuestion.Rasterizing, PresentationRasterizer.NotPurplePen, "Available when the colorants are CMYK. The format is decided: PDF.", "Käytettävissä, kun väriaineina on CMYK. Muodoksi on päätetty PDF.")]
        [TestCase("CourseMaps AllCourses Paper NumbersOfMap Cmyk NotPurplePen file SeparatedTiff", "Medium", RecipeQuestion.Medium, PresentationMedium.Display, "The colorants are decided: CMYK. The rasterizer is decided: NotPurplePen. The format is decided: TIFF, 1 bit.", "Väriaineiksi on päätetty CMYK. Rasteroinnin tekijäksi on päätetty NotPurplePen. Muodoksi on päätetty TIFF, 1 bitti.")]
        public void ObstacleOfAValueTellsWhatItNeeds(string answers, string asked, RecipeQuestion question, object value, string english, string finnish)
        {
            Recipe recipe = EnumerateCombinations().Single(candidate => string.Join(" ", AnswersOf(candidate)) == answers) with { AskedQuestions = asked.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Enum.Parse<RecipeQuestion>).ToArray() };
            TextReference reason = RecipeNames.OfObstacle(steps.FindValues(recipe, question).Single(candidate => Equals(candidate.Value, value)), recipe)!;
            Assert.That(UserInterfaceTexts.Files.Select(file => UserInterfaceTexts.Compose(reason, UserInterfaceTexts.Read(file))), Is.EqualTo(new[] { english, finnish }));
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
            Recipe data = decided with { Look = MapPresentation.ScreenedLaserPrinting, Content = PrintContent.CourseData, Format = PrintFormat.Gpx };
            AssertFormats(data, ofData);
            AssertFormats(data.WithValue(RecipeQuestion.Courses, CourseRange.SelectedCourses), PrintFormat.MapFile, PrintFormat.Gpx, PrintFormat.Kml);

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

        /// <summary>A choice moves the values that do not go with it to the nearest possible ones, and tells which questions moved.</summary>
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

        /// <summary>
        /// A recipe whose destination or format there is not here has the nearest possible one, and asks it with the questions that refine it. With the
        /// destination, it asks the format too.
        /// </summary>
        [Test]
        public void MissingDestinationIsAsked()
        {
            Recipe adapted = steps.Adapt(decided.WithValue(RecipeQuestion.Destination, "queue:maps"));
            Assert.That((adapted.Destination, adapted.Format), Is.EqualTo(("file", PrintFormat.Pdf)), "a PDF is a file");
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

        // Is there a combination of a look, a route and the courses?
        private static bool IsPossible(MapPresentation look, PrintRoute route, CourseRange courses)
        {
            return look.IsPossible && route.Template.CanDraw(look) && (courses == CourseRange.AllCourses || route.Format is not (PrintFormat.IofXml or PrintFormat.RouteGadget));
        }

        // All the combinations of the answers that there are, as recipes that have decided all their questions.
        private Recipe[] EnumerateCombinations()
        {
            return (from look in EnumerateLooks()
                    from route in Enum.GetValues<PrintContent>().SelectMany(runner.FindRoutes)
                    from courses in Enum.GetValues<CourseRange>()
                    where IsPossible(look, route, courses)
                    select CreateRecipe(look, route, courses)).ToArray();
        }

        // A combination of the answers as a recipe that has decided a question, and as those that ask it, with each combination of the flags of the others that
        // limit it only when they are decided.
        private static IEnumerable<Recipe> EnumerateFlags(Recipe combination, RecipeQuestion question)
        {
            RecipeQuestion[] others = limitingQuestions.Except(FindLimiting(combination with { AskedQuestions = limitingQuestions }, question).Append(question)).ToArray();
            return Enumerable.Range(0, 1 << others.Length).Select(flags => combination with { AskedQuestions = others.Where((other, index) => (flags & 1 << index) != 0).Append(question).ToArray() }).Prepend(combination);
        }

        // The questions whose answers limit that to a question: those before it, and the decided ones after it when the recipe asks it. The look does not limit
        // what has no look. The courses that the user selects are always an answer.
        private static RecipeQuestion[] FindLimiting(Recipe recipe, RecipeQuestion question)
        {
            bool HasToDoWithTheContent(RecipeQuestion one) => recipe.Content == PrintContent.CourseMaps || !stepsOfLook.Contains(RecipeSteps.StepOf(one));
            bool isAsked = recipe.Asks(question) || question == RecipeQuestion.Courses;
            return limitingQuestions.Where(other => other != question && ((isAsked && !recipe.Asks(other)) || (other < question && HasToDoWithTheContent(other) == HasToDoWithTheContent(question)))).ToArray();
        }

        // The answers of a recipe that limit each other, in the order of their questions.
        private static object[] AnswersOf(Recipe recipe)
        {
            return limitingQuestions.Select(recipe.GetValue).ToArray();
        }

        // Creates a recipe that has decided all its questions, unless the user has selected its courses.
        private static Recipe CreateRecipe(MapPresentation look, PrintRoute route, CourseRange courses = CourseRange.AllCourses)
        {
            Recipe recipe = new Recipe { Name = "Evening", Look = look, Content = route.Template.Content, Destination = route.Destination.Id, Format = route.Format };
            return recipe.WithValue(RecipeQuestion.Courses, courses);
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
