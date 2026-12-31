// RecipeNames.cs
//
// The names of the steps and the questions of the recipes and of their values, and short descriptions of what a recipe and the map view show.

using System.Collections.Generic;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// Refers to the texts of the view that name the steps, the questions and the values of the recipes.
    /// </summary>
    internal static class RecipeNames
    {
        /// <summary>
        /// Names a step.
        /// </summary>
        /// <param name="step">The step.</param>
        public static TextReference OfStep(RecipeStep step)
        {
            return new TextReference("RecipeStep_" + step);
        }

        /// <summary>
        /// Names a question in short, inside a text.
        /// </summary>
        /// <param name="question">The question.</param>
        public static TextReference OfQuestion(RecipeQuestion question)
        {
            return new TextReference("RecipeQuestion_" + question);
        }

        /// <summary>
        /// Names some questions in a list.
        /// </summary>
        /// <param name="questions">The questions, of which there is at least one.</param>
        public static TextReference OfQuestions(IEnumerable<RecipeQuestion> questions)
        {
            return List(questions.Select(OfQuestion));
        }

        // Makes a list of texts, of which there is at least one.
        private static TextReference List(IEnumerable<TextReference> texts)
        {
            return texts.Aggregate((list, text) => Of("list", list, text));
        }

        // Makes a list of texts, of which there is at least one, with a word before the last one.
        // word: the name of the word in the key of its text.
        private static TextReference List(IEnumerable<TextReference> texts, string word)
        {
            TextReference[] all = texts.ToArray();
            return (all.Length > 1) ? Of(word, List(all[..^1]), all[^1]) : all[0];
        }

        /// <summary>
        /// Gives the heading of a main question, which is a name.
        /// </summary>
        /// <param name="question">The question.</param>
        /// <param name="destination">The destination of the recipe. A printer gets a job, and not a file.</param>
        /// <param name="hasOneFile">Whether the user gives the name of one file, and not the names of several.</param>
        public static TextReference OfMainQuestion(RecipeQuestion question, PrintDestination destination, bool hasOneFile)
        {
            return new TextReference("RecipeMainQuestion_" + question switch {
                RecipeQuestion.Format when destination.Kind == PrintDestinationKind.Printer => "JobFormat",
                RecipeQuestion.FileNames when hasOneFile => "FileName",
                _ => question.ToString(),
            });
        }

        /// <summary>
        /// Gives the heading of a question that refines the answer to a main question, or null for a question whose control tells what it asks.
        /// </summary>
        /// <param name="question">The question.</param>
        public static TextReference? OfHeading(RecipeQuestion question)
        {
            string? key = question switch {
                RecipeQuestion.Courses => "PrintCourses_coursesGroupBox_Text",
                RecipeQuestion.PartsOfMap => "Recipe_onTheMapLabel",
                RecipeQuestion.DescriptionCopies => "PrintDescriptions_copiesGroupBox_Text",
                RecipeQuestion.DescriptionAppearance => "PrintDescriptions_layoutGroup_Text",
                RecipeQuestion.PunchCardCopies => "PrintPunches_copiesGroupBox_Text",
                RecipeQuestion.PunchCardAppearance => "PrintPunches_layoutGroup_Text",
                RecipeQuestion.Shades => "Recipe_shadesLabel",
                RecipeQuestion.WaypointPrefix => "CreateGpx_waypointGroupBox_Text",
                RecipeQuestion.FileNames => "Recipe_fileNamesLabel",
                _ => null,
            };
            return (key != null) ? new TextReference(key) : null;
        }

        /// <summary>
        /// Names a value of a question of the look, or another text of the recipes.
        /// </summary>
        /// <param name="value">The value of the enumeration of the question, or the name of the text in its key.</param>
        /// <param name="arguments">The values of the placeholders of the text.</param>
        public static TextReference Of(object value, params object[] arguments)
        {
            return new TextReference("Recipe_" + value, arguments);
        }

        /// <summary>
        /// Names a shade table.
        /// </summary>
        /// <param name="shadeTableId">Its identifier.</param>
        public static TextReference OfShadeTable(string shadeTableId)
        {
            return new TextReference("ShadeTable_" + shadeTableId);
        }

        /// <summary>
        /// Names a destination.
        /// </summary>
        /// <param name="destination">The destination.</param>
        public static TextReference OfDestination(PrintDestination destination)
        {
            return new TextReference("PrintAndExport_destination_" + destination.Kind);
        }

        /// <summary>
        /// Names a format.
        /// </summary>
        /// <param name="format">The format.</param>
        public static TextReference OfFormat(PrintFormat format)
        {
            return new TextReference("PrintAndExport_format_" + format);
        }

        /// <summary>
        /// Tells what a format has, or gives null when the name of the format tells it.
        /// </summary>
        /// <param name="format">The format.</param>
        public static TextReference? DescribeFormat(PrintFormat format)
        {
            return (format == PrintFormat.Pdf) ? null : new TextReference("PrintAndExport_format_" + format + "_Description");
        }

        /// <summary>
        /// Names what comes of a route: the format of the files, or the printer.
        /// </summary>
        /// <param name="route">The route.</param>
        public static TextReference OfOutput(PrintRoute route)
        {
            return (route.Destination.Kind == PrintDestinationKind.File) ? OfFormat(route.Format) : OfDestination(route.Destination);
        }

        /// <summary>
        /// Names a content.
        /// </summary>
        /// <param name="content">The content.</param>
        public static TextReference OfContent(PrintContent content)
        {
            return new TextReference("PrintAndExport_content_" + content);
        }

        /// <summary>
        /// Tells what a content is, or gives null when the name of the content tells it.
        /// </summary>
        /// <param name="content">The content.</param>
        public static TextReference? DescribeContent(PrintContent content)
        {
            return (content is PrintContent.CourseMaps or PrintContent.CourseData) ? new TextReference("PrintAndExport_content_" + content + "_Description") : null;
        }

        /// <summary>
        /// Describes a look as the status bar tells it: the choices that show in the map, and what the map lacks.
        /// </summary>
        /// <param name="look">The look.</param>
        public static IEnumerable<TextReference> DescribeLook(MapPresentation look)
        {
            yield return Of(look.Medium);
            foreach (TextReference text in DescribeMapColors(look))
                yield return text;
            yield return Of(look.Colorants);
            if (look.Rasterizer == PresentationRasterizer.NotPurplePen)
                yield return Of("notPurplePenRasterizes");
            foreach (TextReference text in DescribeMissingContent(look))
                yield return text;
        }

        /// <summary>
        /// Describes a printer and its paper, and tells whether their spread is measured.
        /// </summary>
        /// <param name="device">The printer.</param>
        public static TextReference DescribePrinter(DeviceProfile device)
        {
            if (device.IsMeasured)
                return new TextReference("MainFrame_measuredPrinter", device.Name, device.Paper.Name);
            return device.Equals(DeviceProfile.Default) ? new TextReference("MainFrame_genericPrinter", device.Name, device.Paper.Name)
                                                        : new TextReference("MainFrame_unmeasuredPrinter", device.Name, DeviceProfile.Default.Name, device.Paper.Name);
        }

        /// <summary>
        /// Describes the map colors of a look, with the shade table of the IOF colors.
        /// </summary>
        /// <param name="look">The look.</param>
        public static IEnumerable<TextReference> DescribeMapColors(MapPresentation look)
        {
            yield return Of(look.MapColors);
            if (look.MapColors == PresentationMapColors.IofColors)
                yield return OfShadeTable(look.ShadeTableId);
        }

        /// <summary>
        /// Tells what the map of a look lacks: the base map or the control descriptions.
        /// </summary>
        /// <param name="look">The look.</param>
        public static IEnumerable<TextReference> DescribeMissingContent(MapPresentation look)
        {
            if (!look.HasBaseMap)
                yield return Of("noBaseMap");
            if (!look.HasControlDescriptions)
                yield return Of("noControlDescriptions");
        }

        /// <summary>
        /// Tells why a recipe cannot have a value as the answer to a question. One sentence tells with which answers to the questions before it the value
        /// is available, and one tells each decided answer after it that prevents it. Gives null for a value that the recipe can have.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <param name="recipe">The recipe.</param>
        public static TextReference? OfObstacle(RecipeQuestionValue value, Recipe recipe)
        {
            RecipeCondition[] before = value.Conditions.Where(condition => !condition.IsOfLaterQuestion).ToArray();
            IEnumerable<TextReference> sentences = value.Conditions.Where(condition => condition.IsOfLaterQuestion).Select(condition => new TextReference("RecipeDecision_" + condition.Question, InSentence(recipe.GetValue(condition.Question))));
            if (before.Length > 0)
                sentences = sentences.Prepend(Of("availableWhen", List(before.Select(condition => new TextReference("RecipeCondition_" + condition.Question, List(condition.Values.Select(InSentence), "or"))), "and")));
            return sentences.Aggregate((TextReference?)null, (text, sentence) => (text != null) ? Of("sentences", text, sentence) : sentence);
        }

        // Names a value of a question (Recipe.GetValue) as a sentence has it.
        private static TextReference InSentence(object value)
        {
            return (value is PrintFormat format and not PrintFormat.Raster) ? OfFormat(format) : new TextReference("RecipeValue_" + value);
        }

        /// <summary>
        /// Describes the choices of a recipe that the application does not ask, in short: a content other than the course maps, the look, and
        /// the destination or the format of the files.
        /// </summary>
        /// <param name="recipe">The recipe, whose route there is here.</param>
        /// <param name="steps">The questions of the recipe, and how their answers limit each other.</param>
        public static IEnumerable<TextReference> DescribeDecisions(Recipe recipe, RecipeSteps steps)
        {
            bool IsDecided(RecipeQuestion question) => steps.GetState(recipe, question) == RecipeQuestionState.Decided;

            if (recipe.Content != PrintContent.CourseMaps)
                yield return OfContent(recipe.Content);
            if (IsDecided(RecipeQuestion.Medium))
                yield return Of(recipe.Look.Medium);
            if (IsDecided(RecipeQuestion.MapColors)) {
                yield return Of(recipe.Look.MapColors);
                if (IsDecided(RecipeQuestion.Shades))
                    yield return OfShadeTable(recipe.Look.ShadeTableId);
            }
            if (IsDecided(RecipeQuestion.Colorants))
                yield return Of(recipe.Look.Colorants);
            if (IsDecided(RecipeQuestion.Rasterizing) && recipe.Look.Rasterizer == PresentationRasterizer.NotPurplePen)
                yield return Of("notPurplePenRasterizes");
            PrintRoute route = steps.FindRoute(recipe);
            if (IsDecided(RecipeQuestion.Format))
                yield return OfOutput(route);
            else if (IsDecided(RecipeQuestion.Destination))
                yield return OfDestination(route.Destination);
        }

        /// <summary>
        /// Tells what a recipe does to its destination, as the button does that runs a recipe without a name of its own.
        /// </summary>
        /// <param name="recipe">The recipe, whose route there is here.</param>
        /// <param name="steps">The questions of the recipe, and how their answers limit each other.</param>
        public static TextReference OfAction(Recipe recipe, RecipeSteps steps)
        {
            return (steps.GetState(recipe, RecipeQuestion.Destination) == RecipeQuestionState.Asked) ? Of("printOrExport") : OfAction(steps.FindRoute(recipe).Destination);
        }

        /// <summary>
        /// Tells what a run does to a destination.
        /// </summary>
        /// <param name="destination">The destination.</param>
        public static TextReference OfAction(PrintDestination destination)
        {
            return Of((destination.Kind == PrintDestinationKind.Printer) ? "print" : "export");
        }

        /// <summary>
        /// Tells how many courses go out.
        /// </summary>
        /// <param name="courseCount">The number of the courses.</param>
        public static TextReference OfCourseCount(int courseCount)
        {
            return (courseCount == 1) ? new TextReference("PrintAndExport_oneCourse") : new TextReference("PrintAndExport_courseCount", courseCount);
        }

        /// <summary>
        /// Tells whether the application asks something before the run of a recipe.
        /// </summary>
        /// <param name="recipe">The recipe, whose route there is here.</param>
        /// <param name="steps">The questions of the recipe, and how their answers limit each other.</param>
        public static bool AsksSomething(Recipe recipe, RecipeSteps steps)
        {
            return recipe.AsksConfirmation || RecipeSteps.AllQuestions.Any(question => steps.GetState(recipe, question) == RecipeQuestionState.Asked);
        }

        /// <summary>
        /// Adds three dots to the name of a recipe or of its action when the application asks something before the run.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <param name="recipe">The recipe, whose route there is here.</param>
        /// <param name="steps">The questions of the recipe, and how their answers limit each other.</param>
        public static TextReference WithDots(TextReference name, Recipe recipe, RecipeSteps steps)
        {
            return AsksSomething(recipe, steps) ? Of("withDots", name) : name;
        }
    }
}
