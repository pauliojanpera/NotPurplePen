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
        private static readonly RecipeQuestion[] limitingQuestions = {
            RecipeQuestion.Content, RecipeQuestion.Courses, RecipeQuestion.PresentationDevice, RecipeQuestion.Connection, RecipeQuestion.Format,
            RecipeQuestion.Medium, RecipeQuestion.MapColors, RecipeQuestion.Colorants, RecipeQuestion.Rasterizing,
        };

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
        /// The steps have their questions in the order in which the user sees them, in one group or in several. The answers to nine questions limit each
        /// other. The courses refine the content, and each of the others is a main question in each recipe. The number of the files follows from the format.
        /// </summary>
        [Test]
        public void EachQuestionBelongsToAStep()
        {
            Assert.That(RecipeSteps.All.SelectMany(RecipeSteps.QuestionsOf), Is.EqualTo(RecipeSteps.AllQuestions));
            Assert.That(RecipeSteps.All.Select(step => RecipeSteps.QuestionsOf(step).Count()), Is.EqualTo(new[] { 7, 8, 12, 1, 2, 1, 1, 1, 3 }));
            Assert.That(RecipeSteps.AllQuestions.Where(question => decided.GetValue(question) != null), Is.EqualTo(limitingQuestions.Append(RecipeQuestion.FileDivision).Order()));
            Assert.That(limitingQuestions.Where(question => RecipeSteps.GroupOf(question).First() != question), Is.EqualTo(new[] { RecipeQuestion.Courses }));
            Assert.That(RecipeSteps.AllQuestions.GroupBy(question => RecipeSteps.GroupOf(question).First()).Select(group => group.ToArray()), Is.EqualTo(RecipeSteps.AllQuestions.Select(question => RecipeSteps.GroupOf(question).ToArray()).DistinctBy(group => group[0])));
        }

        /// <summary>
        /// The questions of a recipe are those that have to do with its content, its presentation device, its connection and its format. The first one of
        /// each group is a main question, whose answer the others of the group refine. A printing press and a display have no model.
        /// </summary>
        /// <param name="device">The presentation device.</param>
        /// <param name="content">The content.</param>
        /// <param name="format">The format, which tells the connection.</param>
        /// <param name="questions">The questions, step by step, with a line between the groups of a step.</param>
        [TestCase(PresentationDevice.Printer, PrintContent.CoursesAndMap, PrintFormat.Raster, "Content Courses CourseDrawing, PresentationDevice TargetDevice | Connection Copies Pauses, Format, Medium, MapColors, Colorants, Rasterizing, LargePrintArea WidePage")]
        [TestCase(PresentationDevice.Printer, PrintContent.CoursesAndMap, PrintFormat.Pdf, "Content Courses CourseDrawing, PresentationDevice TargetDevice | Connection Folder FileDivision FileNames, Format MapContent, Medium, MapColors, Colorants, Rasterizing, LargePrintArea WidePage")]
        [TestCase(PresentationDevice.PrintingPress, PrintContent.CoursesAndMap, PrintFormat.Pdf, "Content Courses CourseDrawing, PresentationDevice | Connection Folder FileDivision FileNames, Format MapContent, Medium, MapColors, Colorants, Rasterizing, LargePrintArea WidePage")]
        [TestCase(PresentationDevice.Display, PrintContent.CoursesAndMap, PrintFormat.Svg, "Content Courses CourseDrawing, PresentationDevice | Connection Folder FileDivision FileNames, Format SvgBitmaps SvgCompression SvgPatterns SvgUnionForm MapContent, Medium, MapColors, Colorants, Rasterizing, LargePrintArea WidePage")]
        [TestCase(PresentationDevice.Display, PrintContent.CoursesAndMap, PrintFormat.Png, "Content Courses CourseDrawing, PresentationDevice | Connection Folder FileDivision FileNames, Format ImageResolution WorldFile, Medium, MapColors, Colorants, Rasterizing, WidePage")]
        [TestCase(PresentationDevice.Printer, PrintContent.CoursesAndMap, PrintFormat.Jpeg, "Content Courses CourseDrawing, PresentationDevice TargetDevice | Connection Folder FileDivision FileNames, Format ImageResolution ImageQuality WorldFile, Medium, MapColors, Colorants, Rasterizing, WidePage")]
        [TestCase(PresentationDevice.Printer, PrintContent.CoursesAndMap, PrintFormat.SeparatedTiff, "Content Courses CourseDrawing, PresentationDevice TargetDevice | Connection Folder FileDivision FileNames, Format WorldFile, Medium, MapColors Shades, Colorants, Rasterizing, DepthReduction, WidePage")]
        [TestCase(PresentationDevice.None, PrintContent.CoursesAndMap, PrintFormat.MapFile, "Content Courses, PresentationDevice | Connection Folder FileDivision FileNames, Format MapFileVersion")]
        [TestCase(PresentationDevice.None, PrintContent.Courses, PrintFormat.IofXml, "Content Courses, PresentationDevice | Connection Folder FileDivision FileNames, Format XmlVersion")]
        [TestCase(PresentationDevice.None, PrintContent.Courses, PrintFormat.Gpx, "Content Courses, PresentationDevice | Connection Folder FileDivision FileNames, Format WaypointPrefix")]
        [TestCase(PresentationDevice.None, PrintContent.Courses, PrintFormat.Kml, "Content Courses, PresentationDevice | Connection Folder FileDivision FileNames, Format")]
        [TestCase(PresentationDevice.Display, PrintContent.CoursesAndMap, PrintFormat.RouteGadget, "Content Courses, PresentationDevice | Connection Folder FileDivision FileNames, Format XmlVersion")]
        [TestCase(PresentationDevice.Printer, PrintContent.Map, PrintFormat.Raster, "Content, PresentationDevice TargetDevice | Connection Copies, Format, Medium, MapColors, Colorants, Rasterizing, LargePrintArea WidePage")]
        [TestCase(PresentationDevice.PrintingPress, PrintContent.Map, PrintFormat.Pdf, "Content, PresentationDevice | Connection Folder FileNames, Format MapContent, Medium, MapColors, Colorants, Rasterizing, LargePrintArea WidePage")]
        [TestCase(PresentationDevice.Display, PrintContent.Courses, PrintFormat.Png, "Content Courses CourseDrawing, PresentationDevice | Connection Folder FileDivision FileNames, Format ImageResolution WorldFile, Medium, MapColors, Colorants, Rasterizing, WidePage")]
        [TestCase(PresentationDevice.Printer, PrintContent.Descriptions, PrintFormat.Raster, "Content Courses DescriptionCopies DescriptionAppearance, PresentationDevice | Connection, Format, Paper")]
        [TestCase(PresentationDevice.Display, PrintContent.Descriptions, PrintFormat.Pdf, "Content Courses DescriptionCopies DescriptionAppearance, PresentationDevice | Connection Folder FileNames, Format, Paper")]
        [TestCase(PresentationDevice.Printer, PrintContent.PunchCards, PrintFormat.Raster, "Content Courses PunchCardCopies PunchCardAppearance, PresentationDevice | Connection, Format, Paper")]
        [TestCase(PresentationDevice.PrintingPress, PrintContent.PunchCards, PrintFormat.Pdf, "Content Courses PunchCardCopies PunchCardAppearance, PresentationDevice | Connection Folder FileNames, Format, Paper")]
        public void RecipeHasTheQuestionsOfItsRoute(PresentationDevice device, PrintContent content, PrintFormat format, string questions)
        {
            MapPresentation look = (format == PrintFormat.SeparatedTiff) ? MapPresentation.ScreenedLaserPrinting with { MapColors = PresentationMapColors.IofColors }
                : (device == PresentationDevice.Display) ? MapPresentation.Display : MapPresentation.ProcessTones;
            Recipe recipe = CreateRecipe(look, device, content, runner.FindRoutes(content).Single(route => route.Format == format));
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

            // The model follows the presentation device, and the files follow the connection.
            Assert.That(steps.Ask(decided, RecipeQuestion.PresentationDevice, true).AskedQuestions, Is.EqualTo(new[] { RecipeQuestion.PresentationDevice, RecipeQuestion.TargetDevice }));
            Assert.That(steps.Ask(decided, RecipeQuestion.Connection, true).AskedQuestions, Is.EqualTo(new[] { RecipeQuestion.Connection, RecipeQuestion.Copies, RecipeQuestion.Pauses, RecipeQuestion.Folder, RecipeQuestion.FileDivision, RecipeQuestion.FileNames }));
            Assert.That(steps.Ask(decided, RecipeQuestion.FileDivision, true).AskedQuestions, Is.EqualTo(new[] { RecipeQuestion.FileDivision }));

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
            Assert.That((steps.GetState(asksCourses, RecipeStep.Content), steps.GetState(asksCourses, RecipeQuestion.Content), steps.GetState(asksCourses, RecipeQuestion.CourseDrawing)),
                        Is.EqualTo((RecipeQuestionState.Asked, RecipeQuestionState.Decided, RecipeQuestionState.Decided)));

            // The decided format leaves the content one value.
            Recipe asksContent = (decided with { Content = PrintContent.Courses, PresentationDevice = PresentationDevice.None, Format = PrintFormat.Kml }).Ask(RecipeQuestion.Content, true);
            Assert.That((steps.GetState(asksContent, RecipeStep.Content), steps.GetState(asksContent, RecipeQuestion.Content)), Is.EqualTo((RecipeQuestionState.Follows, RecipeQuestionState.Follows)));
            Assert.That(steps.GetState(asksContent.Ask(RecipeQuestion.Courses, true), RecipeStep.Content), Is.EqualTo(RecipeQuestionState.Asked));
            Assert.That(steps.GetState(asksContent, RecipeStep.DepthReduction), Is.EqualTo(RecipeQuestionState.NotConcerned));
        }

        // ===== The limits =====

        /// <summary>
        /// The questions refuse exactly the combinations of a content, the courses, a presentation device, a connection, a format and a look that the
        /// presentation or the route refuses. Each of the others makes a request in which the check finds no obstacle.
        /// </summary>
        [Test]
        public void QuestionsRefuseWhatThePresentationAndTheRouteRefuse()
        {
            CourseSelection courses = CourseSelection.AllOf(openEvent.Controller.GetEventDB(), hasAllControls: false);
            Assert.That(EnumerateCombinations(), Has.Length.EqualTo(362));
            foreach (Recipe recipe in EnumerateRecipes()) {
                bool isRefused = limitingQuestions.Where(question => steps.Concerns(recipe, question)).Any(question => !steps.FindValues(recipe, question).Any(value => value.IsPossible && value.Value.Equals(recipe.GetValue(question))));
                Assert.That(isRefused, Is.EqualTo(!IsPossible(recipe)), Describe(recipe));
                if (!isRefused)
                    Assert.That(runner.Check(recipe.CreateRequest(courses)).Where(finding => finding.IsObstacle).Select(finding => finding.Message), Is.Empty, Describe(recipe));
            }
        }

        /// <summary>
        /// Each choice in each combination of the answers, whichever questions the recipe asks, gives a combination that is possible too. The answers that limit
        /// the question stay as they are, and no fewer of the others can change: the content changes when there is no other way. Then the answers that
        /// concerned the recipe stay before the others, a main one before one that refines it, and the first ones before the last ones. A choice that
        /// the limiting answers do not allow changes nothing.
        /// </summary>
        /// <param name="question">The question to which the choice is the answer.</param>
        [TestCaseSource(nameof(limitingQuestions))]
        public void ChoiceChangesTheFewestOtherAnswers(RecipeQuestion question)
        {
            Recipe[] combinations = EnumerateCombinations();
            object?[][] possible = combinations.Select(AnswersOf).ToArray();
            int place = Array.IndexOf(limitingQuestions, question);
            foreach (Recipe combination in combinations.Where(combination => steps.Concerns(combination, question))) {
                RecipeQuestion[] concerned = limitingQuestions.Where(other => steps.Concerns(combination, other)).ToArray();
                foreach (object value in possible.Select(answers => answers[place]).OfType<object>().Distinct()) {
                    // The combinations that have the value differ from the answers with the choice in these questions.
                    Recipe chosen = combination.WithValue(question, value);
                    RecipeQuestion[][] ways = possible.Select(answers => FindChanges(chosen, answers)).Where(changes => !changes.Contains(question)).DistinctBy(changes => string.Join(" ", changes))
                        .OrderBy(changes => CountChanges(changes, concerned)).ThenByDescending(changes => string.Concat(changes.Select(change => (char)change)), StringComparer.Ordinal).ToArray();
                    foreach (Recipe recipe in EnumerateFlags(combination, question)) {
                        RecipeQuestion[] limiting = FindLimiting(recipe, question);
                        RecipeQuestion[]? fewest = Array.Find(ways, changes => !changes.Intersect(limiting).Any());
                        RecipeChange change = steps.Choose(recipe, question, recipe.WithValue(question, value));
                        object?[] result = AnswersOf(change.Recipe);
                        RecipeQuestion[] moved = limitingQuestions.Where((other, index) => other != question && result[index] is object answer && !answer.Equals(recipe.GetValue(other))).ToArray();
                        bool isRight = (fewest == null) ? ReferenceEquals(change.Recipe, recipe) && change.MovedQuestions.Count == 0
                            : value.Equals(result[place]) && possible.Any(result.SequenceEqual) && FindChanges(chosen, result).SequenceEqual(fewest) && change.MovedQuestions.Where(other => other != RecipeQuestion.FileDivision).SequenceEqual(moved);
                        if (!isRight)
                            Assert.Fail(question + " " + value + " gives " + Describe(change.Recipe) + ": " + Describe(recipe));
                    }
                }
            }
        }

        // The questions to which a combination of the answers has another answer than a recipe.
        private static RecipeQuestion[] FindChanges(Recipe recipe, object?[] answers)
        {
            return limitingQuestions.Where((question, index) => answers[index] is object answer && !answer.Equals(recipe.GetValue(question))).ToArray();
        }

        // How much some changes are: whether the content is among them, how many of them concerned the recipe, how many of these are those of a main question, and
        // how many they are.
        private static (bool, int, int, int) CountChanges(RecipeQuestion[] changes, RecipeQuestion[] concerned)
        {
            RecipeQuestion[] changesOfConcerned = changes.Intersect(concerned).ToArray();
            return (changes.Contains(RecipeQuestion.Content), changesOfConcerned.Length, changesOfConcerned.Count(question => question != RecipeQuestion.Courses), changes.Length);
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
                foreach (Recipe recipe in EnumerateCombinations().Where(combination => steps.Concerns(combination, question)).SelectMany(combination => EnumerateFlags(combination, question))) {
                    // The values follow from the answers that limit the question.
                    if (!tried.Add(question + ": " + recipe.Content + " " + string.Join(" ", FindLimiting(recipe, question).Select(other => other + " " + recipe.GetValue(other)))))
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
            Assert.That(reasons, Has.Count.EqualTo(194));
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
        /// <param name="answers">The answers of the recipe, in the order of the questions. The selected courses are always asked.</param>
        /// <param name="asked">The questions that the recipe asks.</param>
        /// <param name="question">The question.</param>
        /// <param name="value">The value.</param>
        /// <param name="english">The reason in English.</param>
        /// <param name="finnish">The reason in Finnish.</param>
        [TestCase("CoursesAndMap AllCourses PrintingPress File Pdf Paper NumbersOfMap Cmyk Device", "", RecipeQuestion.Connection, DeviceConnection.Direct, "Available when the presentation device is a printer.", "Käytettävissä, kun esityslaite on tulostin.")]
        [TestCase("CoursesAndMap AllCourses Display File Pdf Display NumbersOfMap Rgb Device", "", RecipeQuestion.Format, PrintFormat.SeparatedTiff, "Available when the presentation device is a printer.", "Käytettävissä, kun esityslaite on tulostin.")]
        [TestCase("CoursesAndMap AllCourses Printer File Svg Paper NumbersOfMap Cmyk Device", "", RecipeQuestion.Colorants, PresentationColorants.SpotColors, "Available when the format is PDF, PNG, JPEG or GIF.", "Käytettävissä, kun muoto on PDF, PNG, JPEG tai GIF.")]
        [TestCase("CoursesAndMap AllCourses Printer File Pdf Paper NumbersOfMap Cmyk Device", "", RecipeQuestion.Rasterizing, PresentationRasterizer.NotPurplePen, "Available when the format is TIFF, 1 bit.", "Käytettävissä, kun muoto on TIFF, 1 bitti.")]
        [TestCase("CoursesAndMap AllCourses Printer File Pdf Paper IofColors Cmyk Device", "", RecipeQuestion.Colorants, PresentationColorants.SpotColors, "Available when the map colors are the own numbers of the map.", "Käytettävissä, kun karttaväreinä ovat kartan omat luvut.")]
        [TestCase("CoursesAndMap AllCourses Display File Pdf Display NumbersOfMap Rgb Device", "", RecipeQuestion.Colorants, PresentationColorants.Cmyk, "Available when the presentation device is a printer or a printing press and the medium is paper.", "Käytettävissä, kun esityslaite on tulostin tai painokone ja esitysmuoto on paperi.")]
        [TestCase("CoursesAndMap AllCourses Printer File Pdf Paper NumbersOfMap Cmyk Device", "", RecipeQuestion.Medium, PresentationMedium.Display, "Available when the presentation device is a display.", "Käytettävissä, kun esityslaite on näyttö.")]
        [TestCase("Courses AllCourses None File Gpx", "", RecipeQuestion.Connection, DeviceConnection.Direct, "Available when the presentation device is a printer.", "Käytettävissä, kun esityslaite on tulostin.")]
        [TestCase("Courses SelectedCourses? None File Gpx", "", RecipeQuestion.Format, PrintFormat.IofXml, "Available when all the courses are included.", "Käytettävissä, kun mukana ovat kaikki radat.")]
        [TestCase("Courses AllCourses None File IofXml", "", RecipeQuestion.Courses, CourseRange.SelectedCourses, "The format is decided: IOF XML.", "Muodoksi on päätetty IOF XML.")]
        [TestCase("Descriptions AllCourses Printer File Pdf", "", RecipeQuestion.PresentationDevice, PresentationDevice.None, "Available when the content is the courses.", "Käytettävissä, kun sisältönä ovat radat.")]
        [TestCase("CoursesAndMap AllCourses PrintingPress File Png Paper NumbersOfMap Cmyk Device", "Content", RecipeQuestion.Content, PrintContent.Descriptions, "The format is decided: PNG.", "Muodoksi on päätetty PNG.")]
        [TestCase("Courses AllCourses None File Kml", "Content", RecipeQuestion.Content, PrintContent.PunchCards, "It is decided to have no presentation device. The format is decided: KML.", "Esityslaite on päätetty jättää pois. Muodoksi on päätetty KML.")]
        [TestCase("Courses AllCourses None File Kml", "Content", RecipeQuestion.Content, PrintContent.CoursesAndMap, "The format is decided: KML.", "Muodoksi on päätetty KML.")]
        [TestCase("CoursesAndMap AllCourses Display File RouteGadget", "Content", RecipeQuestion.Content, PrintContent.Map, "The format is decided: RouteGadget.", "Muodoksi on päätetty Reittihärveli.")]
        [TestCase("CoursesAndMap AllCourses None File MapFile", "", RecipeQuestion.Format, PrintFormat.IofXml, "Available when the map is not included.", "Käytettävissä, kun kartta ei ole mukana.")]
        [TestCase("CoursesAndMap AllCourses Display File Png Display NumbersOfMap Rgb Device", "", RecipeQuestion.Format, PrintFormat.Gpx, "Available when the map is not included and there is no presentation device.", "Käytettävissä, kun kartta ei ole mukana ja esityslaitetta ei ole.")]
        [TestCase("CoursesAndMap AllCourses Display File Png Display NumbersOfMap Rgb Device", "", RecipeQuestion.Format, PrintFormat.MapFile, "Available when there is no presentation device.", "Käytettävissä, kun esityslaitetta ei ole.")]
        [TestCase("Courses AllCourses None File IofXml", "", RecipeQuestion.Format, PrintFormat.RouteGadget, "Available when the map is included and the presentation device is a display.", "Käytettävissä, kun kartta on mukana ja esityslaite on näyttö.")]
        [TestCase("Courses AllCourses None File IofXml", "", RecipeQuestion.Format, PrintFormat.Pdf, "Available when there is a presentation device.", "Käytettävissä, kun esityslaite on valittu.")]
        [TestCase("Map Printer File Pdf Paper NumbersOfMap Cmyk Device", "", RecipeQuestion.Format, PrintFormat.Kml, "Available when the courses are included, the map is not included and there is no presentation device.", "Käytettävissä, kun radat ovat mukana, kartta ei ole mukana ja esityslaitetta ei ole.")]
        [TestCase("Map Printer File Pdf Paper NumbersOfMap Cmyk Device", "", RecipeQuestion.PresentationDevice, PresentationDevice.None, "Available when the courses are included.", "Käytettävissä, kun radat ovat mukana.")]
        [TestCase("CoursesAndMap AllCourses Printer File SeparatedTiff Paper NumbersOfMap Cmyk NotPurplePen", "PresentationDevice", RecipeQuestion.PresentationDevice, PresentationDevice.Display, "The format is decided: TIFF, 1 bit. The medium is decided: paper. The colorants are decided: CMYK. The rasterizer is decided: NotPurplePen.", "Muodoksi on päätetty TIFF, 1 bitti. Esitysmuodoksi on päätetty paperi. Väriaineiksi on päätetty CMYK. Rasteroinnin tekijäksi on päätetty NotPurplePen.")]
        [TestCase("CoursesAndMap AllCourses Printer File Pdf Paper NumbersOfMap SpotColors Device", "MapColors", RecipeQuestion.MapColors, PresentationMapColors.IofColors, "The colorants are decided: spot colors.", "Väriaineiksi on päätetty spottivärit.")]
        [TestCase("CoursesAndMap AllCourses Printer File Pdf Paper NumbersOfMap Rgb Device", "Rasterizing", RecipeQuestion.Rasterizing, PresentationRasterizer.NotPurplePen, "Available when the format is TIFF, 1 bit and the colorants are CMYK.", "Käytettävissä, kun muoto on TIFF, 1 bitti ja väriaineina on CMYK.")]
        public void ObstacleOfAValueTellsWhatItNeeds(string answers, string asked, RecipeQuestion question, object value, string english, string finnish)
        {
            Recipe recipe = EnumerateCombinations().First(candidate => Describe(candidate) == answers) with { AskedQuestions = asked.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Enum.Parse<RecipeQuestion>).ToArray() };
            TextReference reason = RecipeNames.OfObstacle(steps.FindValues(recipe, question).Single(candidate => Equals(candidate.Value, value)), recipe)!;
            Assert.That(UserInterfaceTexts.Files.Select(file => UserInterfaceTexts.Compose(reason, UserInterfaceTexts.Read(file))), Is.EqualTo(new[] { english, finnish }));
        }

        /// <summary>
        /// The format tells how many files the courses go into. A number that the recipe cannot have now tells with which formats it is available. The
        /// recipe keeps the answer of the user, and has it again when the format allows it.
        /// </summary>
        /// <param name="content">The content.</param>
        /// <param name="courses">The courses.</param>
        /// <param name="format">The format.</param>
        /// <param name="divisions">The divisions of the courses into files, with the formats of those that this one does not allow.</param>
        [TestCase(PrintContent.CoursesAndMap, CourseRange.AllCourses, PrintFormat.Pdf, "FilePerCourse, SingleFile, FilePerCoursePart")]
        [TestCase(PrintContent.CoursesAndMap, CourseRange.SelectedCourses, PrintFormat.Svg, "FilePerCourse, SingleFile, FilePerCoursePart")]
        [TestCase(PrintContent.CoursesAndMap, CourseRange.AllCourses, PrintFormat.Png, "FilePerCourse, SingleFile: Pdf Svg, FilePerCoursePart: Pdf Svg")]
        [TestCase(PrintContent.CoursesAndMap, CourseRange.AllCourses, PrintFormat.SeparatedTiff, "FilePerCourse, SingleFile: Pdf Svg, FilePerCoursePart: Pdf Svg")]
        [TestCase(PrintContent.CoursesAndMap, CourseRange.AllCourses, PrintFormat.Raster, "")]
        [TestCase(PrintContent.Courses, CourseRange.AllCourses, PrintFormat.Kml, "FilePerCourse, SingleFile")]
        [TestCase(PrintContent.CoursesAndMap, CourseRange.AllCourses, PrintFormat.MapFile, "FilePerCourse")]
        [TestCase(PrintContent.Courses, CourseRange.AllCourses, PrintFormat.MapFile, "FilePerCourse, SingleFile: IofXml Gpx Kml")]
        [TestCase(PrintContent.Courses, CourseRange.SelectedCourses, PrintFormat.MapFile, "FilePerCourse, SingleFile: Gpx Kml")]
        [TestCase(PrintContent.Courses, CourseRange.AllCourses, PrintFormat.IofXml, "FilePerCourse: MapFile Kml, SingleFile")]
        [TestCase(PrintContent.Courses, CourseRange.AllCourses, PrintFormat.Gpx, "FilePerCourse: MapFile Kml, SingleFile")]
        [TestCase(PrintContent.CoursesAndMap, CourseRange.AllCourses, PrintFormat.RouteGadget, "FilePerCourse: Pdf Svg Png Jpeg Gif, SingleFile, FilePerCoursePart: Pdf Svg")]
        [TestCase(PrintContent.Map, CourseRange.AllCourses, PrintFormat.Pdf, "")]
        [TestCase(PrintContent.Descriptions, CourseRange.AllCourses, PrintFormat.Pdf, "")]
        public void FormatTellsTheNumberOfTheFiles(PrintContent content, CourseRange courses, PrintFormat format, string divisions)
        {
            Recipe recipe = EnumerateCombinations().First(candidate => (candidate.Content, candidate.GetValue(RecipeQuestion.Courses), candidate.Format).Equals((content, courses, format)));
            IReadOnlyList<RecipeQuestionValue> values = steps.FindValues(recipe, RecipeQuestion.FileDivision);
            Assert.That(string.Join(", ", values.Select(value => value.IsPossible ? value.Value : value.Value + ": " + string.Join(" ", value.Conditions.Single().Values))), Is.EqualTo(divisions));
            Assert.That(values.SelectMany(value => value.Conditions).Select(condition => (condition.Question, condition.IsOfLaterQuestion)).Distinct(), Is.SubsetOf(new[] { (RecipeQuestion.Format, false) }));

            foreach (CoursePdfSettings.PdfFileCreation answer in PrintRoute.AllFileDivisions) {
                Recipe answered = recipe.WithValue(RecipeQuestion.FileDivision, answer);
                object? expected = values.Where(value => value.IsPossible).OrderBy(value => !value.Value.Equals(answer)).FirstOrDefault()?.Value;
                Assert.That((answered.GetValue(RecipeQuestion.FileDivision), answered.RouteSettings.FileDivision), Is.EqualTo((expected, answer)));
            }
        }

        /// <summary>
        /// The user selects PNG while all the courses are in one PDF: each course gets a file of its own, whether or not the recipe asks the format. They are
        /// together again when the user selects PDF.
        /// </summary>
        /// <param name="asked">The question that the recipe asks, or null for none.</param>
        [TestCase(null)]
        [TestCase(RecipeQuestion.Format)]
        [TestCase(RecipeQuestion.FileDivision)]
        public void AnotherFormatMovesTheNumberOfTheFiles(RecipeQuestion? asked)
        {
            Recipe together = decided.WithValue(RecipeQuestion.FileDivision, CoursePdfSettings.PdfFileCreation.SingleFile);
            if (asked is RecipeQuestion question)
                together = together.Ask(question, true);
            RecipeChange toImage = steps.Choose(together, RecipeQuestion.Format, together.WithValue(RecipeQuestion.Format, PrintFormat.Png));
            Assert.That((toImage.Recipe.Format, toImage.Recipe.GetValue(RecipeQuestion.FileDivision)), Is.EqualTo((PrintFormat.Png, CoursePdfSettings.PdfFileCreation.FilePerCourse)));
            Assert.That(toImage.MovedQuestions, Is.EqualTo(new[] { RecipeQuestion.FileDivision }));
            Assert.That(steps.GetState(toImage.Recipe, RecipeQuestion.FileDivision), Is.EqualTo((asked == RecipeQuestion.FileDivision) ? RecipeQuestionState.Follows : RecipeQuestionState.Decided));

            RecipeChange toPdf = steps.Choose(toImage.Recipe, RecipeQuestion.Format, toImage.Recipe.WithValue(RecipeQuestion.Format, PrintFormat.Pdf));
            Assert.That((toPdf.Recipe, toPdf.MovedQuestions.Single()), Is.EqualTo((together, RecipeQuestion.FileDivision)));
        }

        /// <summary>
        /// The steps of the look concern only what NotPurplePen draws of the courses and of the map, and the page does not concern the data. They leave the
        /// recipe as soon as the user selects the content and the device.
        /// </summary>
        /// <param name="content">The content.</param>
        /// <param name="device">The presentation device.</param>
        /// <param name="format">The format.</param>
        /// <param name="notConcerned">The steps that do not concern the recipe, apart from those of the look.</param>
        [TestCase(PrintContent.CoursesAndMap, PresentationDevice.None, PrintFormat.MapFile, RecipeStep.Page)]
        [TestCase(PrintContent.Courses, PresentationDevice.None, PrintFormat.IofXml, RecipeStep.Page)]
        [TestCase(PrintContent.Descriptions, PresentationDevice.Display, PrintFormat.Pdf)]
        [TestCase(PrintContent.Descriptions, PresentationDevice.Printer, PrintFormat.Raster)]
        [TestCase(PrintContent.PunchCards, PresentationDevice.Printer, PrintFormat.Raster)]
        public void StepsDoNotConcernEachContent(PrintContent content, PresentationDevice device, PrintFormat format, params RecipeStep[] notConcerned)
        {
            Recipe recipe = CreateRecipe(MapPresentation.ScreenedLaserPrinting, device, content, runner.FindRoutes(content).Single(route => route.Format == format));
            Assert.That(FindSteps(recipe, RecipeQuestionState.NotConcerned), Is.EqualTo(stepsOfLook.Concat(notConcerned).Order()));

            Recipe asking = decided with { AskedQuestions = RecipeSteps.AllQuestions };
            Recipe chosen = steps.Choose(asking, RecipeQuestion.Content, asking.WithValue(RecipeQuestion.Content, content)).Recipe;
            chosen = steps.Choose(chosen, RecipeQuestion.PresentationDevice, chosen.WithValue(RecipeQuestion.PresentationDevice, device)).Recipe;
            Assert.That(FindSteps(chosen, RecipeQuestionState.NotConcerned), Is.EqualTo(stepsOfLook.Concat(notConcerned).Order()));
        }

        /// <summary>
        /// The courses go to a presentation device as a drawing, and to another program as data. The user selects the device, and the steps of the look and of
        /// the page then concern the recipe or not, while the courses and the map stay. The map alone, the control descriptions and the punch cards need a
        /// device.
        /// </summary>
        [Test]
        public void DeviceTellsWhetherTheCoursesAreDrawn()
        {
            RecipeStep[] stepsOfDrawing = stepsOfLook.Except(new[] { RecipeStep.DepthReduction }).Append(RecipeStep.Page).ToArray();
            foreach (PrintContent content in new[] { PrintContent.CoursesAndMap, PrintContent.Courses }) {
                Recipe drawn = decided with { Content = content };
                RecipeChange toProgram = steps.Choose(drawn, RecipeQuestion.PresentationDevice, drawn.WithValue(RecipeQuestion.PresentationDevice, PresentationDevice.None));
                Assert.That((toProgram.Recipe.Content, toProgram.Recipe.Connection, toProgram.Recipe.Format), Is.EqualTo((content, DeviceConnection.File, PrintFormat.MapFile)));
                Assert.That(toProgram.MovedQuestions, Is.EqualTo(new[] { RecipeQuestion.Format }));
                Assert.That(FindSteps(toProgram.Recipe, RecipeQuestionState.NotConcerned), Is.EqualTo(stepsOfDrawing.Append(RecipeStep.DepthReduction).Order()));

                RecipeChange toDisplay = steps.Choose(toProgram.Recipe, RecipeQuestion.PresentationDevice, toProgram.Recipe.WithValue(RecipeQuestion.PresentationDevice, PresentationDevice.Display));
                Assert.That((toDisplay.Recipe.Content, toDisplay.Recipe.Format, toDisplay.Recipe.Look), Is.EqualTo((content, PrintFormat.Pdf, MapPresentation.Display with { HasMap = content.HasMap() })));
                Assert.That(toDisplay.MovedQuestions, Is.EqualTo(new[] { RecipeQuestion.Format, RecipeQuestion.Medium, RecipeQuestion.Colorants }));
                Assert.That(FindSteps(toDisplay.Recipe, RecipeQuestionState.Decided).Intersect(stepsOfDrawing), Is.EqualTo(stepsOfDrawing));
            }

            foreach (PrintContent content in new[] { PrintContent.Map, PrintContent.Descriptions, PrintContent.PunchCards }) {
                Recipe recipe = decided with { Content = content };
                RecipeQuestionValue none = steps.FindValues(recipe, RecipeQuestion.PresentationDevice).Single(value => value.Value is PresentationDevice.None);
                Assert.That(none.Conditions.Single().Values, Is.EqualTo(new object[] { PrintContent.CoursesAndMap, PrintContent.Courses }));
                Assert.That(steps.Choose(recipe, RecipeQuestion.PresentationDevice, recipe.WithValue(RecipeQuestion.PresentationDevice, PresentationDevice.None)).Recipe, Is.EqualTo(recipe));
            }
        }

        /// <summary>
        /// The formats of the courses and of the map are together, and a format tells when it needs another content: a map file takes the courses with the map or
        /// without it, IOF XML, GPX and KML have no map, and RouteGadget takes both. The others take each of the contents.
        /// </summary>
        /// <param name="content">The content.</param>
        /// <param name="device">The presentation device.</param>
        /// <param name="possible">The formats of the files that the recipe can have.</param>
        /// <param name="others">What the others need, one reason after another with its formats.</param>
        [TestCase(PrintContent.CoursesAndMap, PresentationDevice.PrintingPress, "Pdf Svg Png Jpeg Gif", "RouteGadget: PresentationDevice=Display; MapFile: PresentationDevice=None; IofXml Gpx Kml: Content=Courses PresentationDevice=None; SeparatedTiff: PresentationDevice=Printer")]
        [TestCase(PrintContent.CoursesAndMap, PresentationDevice.Display, "Pdf Svg Png Jpeg Gif RouteGadget", "MapFile: PresentationDevice=None; IofXml Gpx Kml: Content=Courses PresentationDevice=None; SeparatedTiff: PresentationDevice=Printer")]
        [TestCase(PrintContent.CoursesAndMap, PresentationDevice.None, "MapFile", "Pdf Svg Png Jpeg Gif: PresentationDevice=Printer/PrintingPress/Display; RouteGadget: PresentationDevice=Display; IofXml Gpx Kml: Content=Courses; SeparatedTiff: PresentationDevice=Printer")]
        [TestCase(PrintContent.Courses, PresentationDevice.Display, "Pdf Svg Png Jpeg Gif", "RouteGadget: Content=CoursesAndMap; MapFile IofXml Gpx Kml: PresentationDevice=None; SeparatedTiff: PresentationDevice=Printer")]
        [TestCase(PrintContent.Courses, PresentationDevice.None, "MapFile IofXml Gpx Kml", "Pdf Svg Png Jpeg Gif: PresentationDevice=Printer/PrintingPress/Display; RouteGadget: Content=CoursesAndMap PresentationDevice=Display; SeparatedTiff: PresentationDevice=Printer")]
        [TestCase(PrintContent.Map, PresentationDevice.Display, "Pdf Svg Png Jpeg Gif", "RouteGadget: Content=CoursesAndMap; MapFile: Content=CoursesAndMap/Courses PresentationDevice=None; IofXml Gpx Kml: Content=Courses PresentationDevice=None; SeparatedTiff: PresentationDevice=Printer")]
        public void FormatsTellWhichContentTheyNeed(PrintContent content, PresentationDevice device, string possible, string others)
        {
            IReadOnlyList<RecipeQuestionValue> values = steps.FindValues(decided with { Content = content, PresentationDevice = device }, RecipeQuestion.Format);
            Assert.That(string.Join(" ", values.Where(value => value.IsPossible).Select(value => value.Value).Order()), Is.EqualTo(possible));
            IEnumerable<IGrouping<string, RecipeQuestionValue>> reasons = values.Where(value => !value.IsPossible).GroupBy(value => string.Join(" ", value.Conditions.Select(condition => condition.Question + "=" + string.Join("/", condition.Values))));
            Assert.That(reasons.Select(reason => string.Join(" ", reason.Select(value => value.Value).Order()) + ": " + reason.Key), Is.EquivalentTo(others.Split("; ")));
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

        /// <summary>The preset recipes ask all the questions of the content, the destination, the format and the page. That of the plates has decided its device.</summary>
        [Test]
        public void PresetRecipesAskWhatIsNotTheirLook()
        {
            RecipeStep[] asked = { RecipeStep.Content, RecipeStep.Destination, RecipeStep.Format, RecipeStep.Page };
            foreach (Recipe recipe in OpenEvent.Recipes.All) {
                bool isOfPlates = recipe.Id == Recipe.PlatePrintingId;
                Assert.That(FindSteps(recipe, RecipeQuestionState.Asked), Is.EqualTo(asked), recipe.Id);
                Assert.That(FindSteps(recipe, RecipeQuestionState.Follows), Is.Empty, recipe.Id);
                Assert.That(recipe.PresentationDevice, Is.EqualTo(isOfPlates ? PresentationDevice.PrintingPress : PresentationDevice.Printer));
                Assert.That(recipe.AskedQuestions, Is.EqualTo(asked.SelectMany(RecipeSteps.QuestionsOf).Where(question => !isOfPlates || question != RecipeQuestion.PresentationDevice)), recipe.Id);
            }
        }

        /// <summary>
        /// The format follows when the content has one format by the connection, as the pages to the printer and a PDF of the control descriptions. The
        /// application asks its settings also then.
        /// </summary>
        [Test]
        public void FormatFollowsWhenThereIsNothingToSelect()
        {
            Recipe asking = steps.Ask(decided, RecipeQuestion.Format, true), withoutMap = asking.WithValue(RecipeQuestion.Content, PrintContent.Descriptions), screened = OpenEvent.Recipes.Find("application:screened-laser-printing");
            Assert.That(steps.GetState(asking, RecipeStep.Format), Is.EqualTo(RecipeQuestionState.Asked));
            Assert.That(steps.GetState(asking with { Connection = DeviceConnection.Direct, Format = PrintFormat.Raster }, RecipeStep.Format), Is.EqualTo(RecipeQuestionState.Follows));
            Assert.That(steps.GetState(withoutMap, RecipeStep.Format), Is.EqualTo(RecipeQuestionState.Follows));
            Assert.That((steps.GetState(screened, RecipeQuestion.Format), steps.GetState(screened, RecipeQuestion.WorldFile), steps.GetState(screened, RecipeStep.Format)),
                        Is.EqualTo((RecipeQuestionState.Follows, RecipeQuestionState.Asked, RecipeQuestionState.Asked)), "a world file beside each image");
        }

        /// <summary>An asked question follows when the answers before it, or the decided ones after it, leave it one value.</summary>
        [Test]
        public void AskedQuestionFollowsWhenOneValueIsLeft()
        {
            Recipe recipe = decided with { PresentationDevice = PresentationDevice.Display, Look = MapPresentation.Display, AskedQuestions = new[] { RecipeQuestion.Medium, RecipeQuestion.Colorants, RecipeQuestion.Rasterizing } };
            Assert.That(FindSteps(recipe, RecipeQuestionState.Follows), Is.EqualTo(new[] { RecipeStep.Medium, RecipeStep.Colorants, RecipeStep.Rasterizing }), "a display has RGB");

            recipe = OpenEvent.Recipes.Find("application:screened-laser-printing") with { AskedQuestions = new[] { RecipeQuestion.Medium, RecipeQuestion.MapColors, RecipeQuestion.Colorants } };
            Assert.That(FindSteps(recipe, RecipeQuestionState.Follows), Is.EqualTo(new[] { RecipeStep.Medium, RecipeStep.Colorants }), "NotPurplePen makes the dots");
            Assert.That(FindSteps(recipe, RecipeQuestionState.Asked), Is.EqualTo(new[] { RecipeStep.MapColors }));
        }

        /// <summary>A choice moves the values that do not go with it to the nearest possible ones, and tells which questions moved.</summary>
        [Test]
        public void ChoiceMovesTheValuesThatDoNotGoWithIt()
        {
            RecipeChange toDots = steps.Choose(decided, RecipeQuestion.Format, decided.WithValue(RecipeQuestion.Format, PrintFormat.SeparatedTiff));
            Assert.That((toDots.Recipe.Look, toDots.MovedQuestions.Single()), Is.EqualTo((MapPresentation.ScreenedLaserPrinting, RecipeQuestion.Rasterizing)));

            RecipeChange toDisplay = steps.Choose(toDots.Recipe, RecipeQuestion.PresentationDevice, toDots.Recipe.WithValue(RecipeQuestion.PresentationDevice, PresentationDevice.Display));
            Assert.That(toDisplay.MovedQuestions, Is.EqualTo(new[] { RecipeQuestion.Format, RecipeQuestion.Medium, RecipeQuestion.Colorants, RecipeQuestion.Rasterizing }));
            Assert.That((toDisplay.Recipe.Connection, toDisplay.Recipe.Format, toDisplay.Recipe.Look), Is.EqualTo((DeviceConnection.File, PrintFormat.Pdf, MapPresentation.Display)), "the first format of the files");

            RecipeChange toPress = steps.Choose(toDisplay.Recipe, RecipeQuestion.PresentationDevice, toDisplay.Recipe.WithValue(RecipeQuestion.PresentationDevice, PresentationDevice.PrintingPress));
            Assert.That((toPress.Recipe.Look.Medium, toPress.Recipe.Look.Colorants, toPress.MovedQuestions.Single()), Is.EqualTo((PresentationMedium.Paper, PresentationColorants.Rgb, RecipeQuestion.Medium)), "paper goes with all colorants");

            Recipe mapFile = decided with { PresentationDevice = PresentationDevice.None, Format = PrintFormat.MapFile };
            RecipeChange toMap = steps.Choose(mapFile, RecipeQuestion.Content, mapFile.WithValue(RecipeQuestion.Content, PrintContent.Map));
            Assert.That((toMap.Recipe.PresentationDevice, toMap.Recipe.Format), Is.EqualTo((PresentationDevice.Printer, PrintFormat.Pdf)), "the map alone is no data");
            Assert.That(toMap.MovedQuestions, Is.EqualTo(new[] { RecipeQuestion.PresentationDevice, RecipeQuestion.Format }));
            RecipeChange toPrinter = steps.Choose(decided, RecipeQuestion.Connection, decided.WithValue(RecipeQuestion.Connection, DeviceConnection.Direct));
            Assert.That((toPrinter.Recipe.Format, toPrinter.MovedQuestions.Single()), Is.EqualTo((PrintFormat.Raster, RecipeQuestion.Format)));
        }

        /// <summary>A choice that the answers before it do not allow is not made.</summary>
        [Test]
        public void ImpossibleChoiceIsNotMade()
        {
            Recipe recipe = decided with { PresentationDevice = PresentationDevice.PrintingPress };
            Assert.That(steps.Choose(recipe, RecipeQuestion.Connection, recipe.WithValue(RecipeQuestion.Connection, DeviceConnection.Direct)).Recipe, Is.EqualTo(recipe));
            Assert.That(steps.Choose(recipe, RecipeQuestion.Rasterizing, recipe.WithValue(RecipeQuestion.Rasterizing, PresentationRasterizer.NotPurplePen)).Recipe, Is.EqualTo(recipe));
            Recipe data = recipe with { Content = PrintContent.Courses, PresentationDevice = PresentationDevice.None, Format = PrintFormat.Gpx };
            Assert.That(steps.Choose(data, RecipeQuestion.Medium, data.WithValue(RecipeQuestion.Medium, PresentationMedium.Display)).Recipe, Is.EqualTo(data), "the data has no look");
        }

        /// <summary>An answer to an asked question moves no decided one, also when the decided one is after it.</summary>
        [Test]
        public void AnswerMovesNoDecidedQuestion()
        {
            Recipe recipe = decided.Ask(RecipeQuestion.PresentationDevice, true);
            Assert.That(steps.Choose(recipe, RecipeQuestion.PresentationDevice, recipe.WithValue(RecipeQuestion.PresentationDevice, PresentationDevice.Display)).Recipe, Is.EqualTo(recipe), "the decided paper needs another device");

            recipe = recipe.Ask(RecipeQuestion.Medium, true).Ask(RecipeQuestion.Colorants, true);
            RecipeChange change = steps.Choose(recipe, RecipeQuestion.PresentationDevice, recipe.WithValue(RecipeQuestion.PresentationDevice, PresentationDevice.Display));
            Assert.That(change.MovedQuestions, Is.EqualTo(new[] { RecipeQuestion.Medium, RecipeQuestion.Colorants }));
            Assert.That(change.Recipe.Look, Is.EqualTo(MapPresentation.Display));
        }

        /// <summary>The look, which the data leaves out, tells the format of the drawing when the user selects a device.</summary>
        [Test]
        public void LookOfDataTellsTheFormatOfTheDrawing()
        {
            PrintRoute gpx = runner.FindRoutes(PrintContent.Courses).Single(route => route.Format == PrintFormat.Gpx);
            foreach ((MapPresentation look, PresentationDevice device, PrintFormat format) in new[] {
                (MapPresentation.ScreenedLaserPrinting, PresentationDevice.Printer, PrintFormat.SeparatedTiff), (MapPresentation.Display, PresentationDevice.Display, PrintFormat.Pdf),
            }) {
                Recipe data = CreateRecipe(look, PresentationDevice.None, PrintContent.Courses, gpx);
                RecipeChange change = steps.Choose(data, RecipeQuestion.PresentationDevice, data.WithValue(RecipeQuestion.PresentationDevice, device));
                Assert.That((change.Recipe.Look, change.Recipe.Connection, change.Recipe.Format), Is.EqualTo((look with { HasMap = false }, DeviceConnection.File, format)));
                Assert.That(change.MovedQuestions, Is.EqualTo(new[] { RecipeQuestion.FileDivision, RecipeQuestion.Format }));
            }
        }

        /// <summary>
        /// A recipe whose connection there is not here has the nearest possible one, and asks it with the questions that refine it, and with the format. One
        /// whose answers do not go together asks those that change: first the later ones, or those before the look when the look stays.
        /// </summary>
        [Test]
        public void AnswerThatDoesNotGoWithTheOthersIsAsked()
        {
            Recipe printing = decided with { Connection = DeviceConnection.Direct, Format = PrintFormat.Raster };
            openEvent.Printing = null;
            try {
                Recipe adapted = new RecipeSteps(openEvent.CreateRunner()).Adapt(printing);
                Assert.That((adapted.Connection, adapted.Format, adapted.Look), Is.EqualTo((DeviceConnection.File, PrintFormat.Pdf, decided.Look)));
                Assert.That(adapted.AskedQuestions, Is.EqualTo(new[] { RecipeQuestion.Connection, RecipeQuestion.Format }.SelectMany(RecipeSteps.GroupOf)));
            }
            finally {
                openEvent.Printing = new StandInPrinting(printUsingPdf: true);
            }

            Recipe screened = printing with { Look = MapPresentation.ScreenedLaserPrinting }, withoutDots = steps.Adapt(screened), withDots = steps.Adapt(screened, keepsLook: true);
            Assert.That((withoutDots.Connection, withoutDots.Look), Is.EqualTo((DeviceConnection.Direct, MapPresentation.ProcessTones)));
            Assert.That(withoutDots.AskedQuestions, Is.EqualTo(RecipeSteps.GroupOf(RecipeQuestion.Format).Append(RecipeQuestion.Rasterizing)));
            Assert.That((withDots.Connection, withDots.Format, withDots.Look), Is.EqualTo((DeviceConnection.File, PrintFormat.SeparatedTiff, MapPresentation.ScreenedLaserPrinting)));
            Assert.That(withDots.AskedQuestions, Is.EqualTo(new[] { RecipeQuestion.Connection, RecipeQuestion.Format }.SelectMany(RecipeSteps.GroupOf)));

            Recipe ofData = steps.Adapt(decided with { Format = PrintFormat.Gpx });
            Assert.That((ofData.Connection, ofData.Format), Is.EqualTo((DeviceConnection.File, PrintFormat.Pdf)));
            Assert.That(ofData.AskedQuestions, Is.EqualTo(RecipeSteps.QuestionsOf(RecipeStep.Format)));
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

        /// <summary>Without the printing of the platform, there is no direct connection. The files can still be for a printer.</summary>
        [Test]
        public void PlatformWithoutPrintingHasNoDirectConnection()
        {
            openEvent.Printing = null;
            try {
                RecipeSteps withoutPrinter = new RecipeSteps(openEvent.CreateRunner());
                Recipe asking = steps.Ask(decided, RecipeQuestion.Connection, true).Ask(RecipeQuestion.PresentationDevice, true);
                Assert.That(withoutPrinter.FindValues(asking, RecipeQuestion.Connection).Select(value => value.Value), Is.EqualTo(new object[] { DeviceConnection.File }));
                Assert.That((withoutPrinter.GetState(asking, RecipeQuestion.Connection), withoutPrinter.GetState(asking, RecipeQuestion.Folder)), Is.EqualTo((RecipeQuestionState.Follows, RecipeQuestionState.Asked)), "a file is the only connection");
                Assert.That(withoutPrinter.FindValues(asking, RecipeQuestion.PresentationDevice).Where(value => value.IsPossible).Select(value => value.Value), Is.EqualTo(new object[] { PresentationDevice.Printer, PresentationDevice.PrintingPress }));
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

        // Is there a combination of the answers of a recipe?
        private bool IsPossible(Recipe recipe)
        {
            PrintRoute route = steps.FindRoute(recipe);
            return (!route.DrawsPresentation || recipe.Look.IsPossible) && route.Takes(recipe.PresentationDevice, recipe.Look)
                   && (recipe.GetValue(RecipeQuestion.Courses) is CourseRange.AllCourses || recipe.Format is not (PrintFormat.IofXml or PrintFormat.RouteGadget));
        }

        // All the combinations of the answers, also those that there are not, as recipes that have decided all their questions. The content that has no look
        // has that of the process tones, and RouteGadget has those of a display.
        private IEnumerable<Recipe> EnumerateRecipes()
        {
            return from content in Enum.GetValues<PrintContent>()
                   from route in runner.FindRoutes(content)
                   from courses in (content == PrintContent.Map) ? new[] { CourseRange.AllCourses } : Enum.GetValues<CourseRange>()
                   from device in Enum.GetValues<PresentationDevice>()
                   from look in route.DrawsPresentation ? EnumerateLooks() : (route.Format == PrintFormat.RouteGadget) ? EnumerateLooks().Where(look => look.IsPossible && look.Medium == PresentationMedium.Display) : new[] { MapPresentation.ProcessTones }
                   select CreateRecipe(look, device, content, route, courses);
        }

        // All the combinations of the answers that there are.
        private Recipe[] EnumerateCombinations()
        {
            return EnumerateRecipes().Where(IsPossible).ToArray();
        }

        // A combination of the answers as a recipe that has decided a question, and as those that ask it, with each combination of the flags of the others that
        // limit it only when they are decided.
        private static IEnumerable<Recipe> EnumerateFlags(Recipe combination, RecipeQuestion question)
        {
            RecipeQuestion[] others = limitingQuestions.Except(FindLimiting(combination with { AskedQuestions = limitingQuestions }, question).Append(question)).ToArray();
            return Enumerable.Range(0, 1 << others.Length).Select(flags => combination with { AskedQuestions = others.Where((other, index) => (flags & 1 << index) != 0).Append(question).ToArray() }).Prepend(combination);
        }

        // The questions whose answers limit that to a question: those before it, and the decided ones after it when the recipe asks it. The courses that the
        // user selects are always an answer.
        private static RecipeQuestion[] FindLimiting(Recipe recipe, RecipeQuestion question)
        {
            bool isAsked = recipe.Asks(question) || question == RecipeQuestion.Courses;
            return limitingQuestions.Where(other => other != question && (other < question || (isAsked && !recipe.Asks(other)))).ToArray();
        }

        // The answers of a recipe that limit each other, in the order of their questions. Those to the questions that do not concern it are null, except for
        // the look of a display, with which RouteGadget goes.
        private object?[] AnswersOf(Recipe recipe)
        {
            return limitingQuestions.Select(question => (steps.Concerns(recipe, question) || recipe.Format == PrintFormat.RouteGadget) ? recipe.GetValue(question) : null).ToArray();
        }

        // Creates a recipe that has decided all its questions, unless the user has selected its courses.
        private static Recipe CreateRecipe(MapPresentation look, PresentationDevice device, PrintContent content, PrintRoute route, CourseRange courses = CourseRange.AllCourses)
        {
            Recipe recipe = new Recipe { Name = "Evening", Look = look, Content = content, PresentationDevice = device, Connection = route.Connection, Format = route.Format };
            return recipe.WithValue(RecipeQuestion.Courses, courses);
        }

        // Describes the answers of a recipe that limit each other, and tells which of them it asks.
        private string Describe(Recipe recipe)
        {
            return string.Join(" ", limitingQuestions.Where(question => steps.Concerns(recipe, question)).Select(question => recipe.GetValue(question) + (recipe.Asks(question) ? "?" : "")));
        }

        // The steps of a recipe that have a state.
        private IEnumerable<RecipeStep> FindSteps(Recipe recipe, RecipeQuestionState state)
        {
            return RecipeSteps.All.Where(step => steps.GetState(recipe, step) == state);
        }
    }
}
