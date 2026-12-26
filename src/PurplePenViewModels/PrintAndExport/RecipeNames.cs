// RecipeNames.cs
//
// The names of the steps of the recipes and of their values, and short descriptions of what a recipe and the map view show.

using System.Collections.Generic;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// Refers to the texts of the view that name the steps and the values of the recipes.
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
        /// Names a value of a step of the look, or another text of the recipes.
        /// </summary>
        /// <param name="value">The value of the enumeration of the step, or the name of the text in its key.</param>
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
            return new TextReference("PrintAndExport_destination_" + ((destination.Kind == PrintDestinationKind.Printer) ? "Printer" : destination.Format));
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
                yield return Of("dotsOfNotPurplePen");
            foreach (TextReference text in DescribeMissingContent(look))
                yield return text;
        }

        /// <summary>
        /// Describes the printer and the paper whose result the page view shows, and tells whether their spread is measured.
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
        /// Describes the choices of a recipe that the application does not ask, in short: a content other than the courses, the look and the
        /// destination.
        /// </summary>
        /// <param name="recipe">The recipe, whose route there is here.</param>
        /// <param name="steps">How the steps of the recipe limit each other.</param>
        public static IEnumerable<TextReference> DescribeDecisions(Recipe recipe, RecipeSteps steps)
        {
            bool IsDecided(RecipeStep step) => steps.GetState(recipe, step) == RecipeStepState.Decided;

            if (recipe.Content != PrintContent.Courses)
                yield return OfContent(recipe.Content);
            if (IsDecided(RecipeStep.Medium))
                yield return Of(recipe.Look.Medium);
            if (IsDecided(RecipeStep.MapColors)) {
                foreach (TextReference text in DescribeMapColors(recipe.Look))
                    yield return text;
            }
            if (IsDecided(RecipeStep.Colorants))
                yield return Of(recipe.Look.Colorants);
            if (IsDecided(RecipeStep.Rasterizing) && recipe.Look.Rasterizer == PresentationRasterizer.NotPurplePen)
                yield return Of("dotsOfNotPurplePen");
            if (IsDecided(RecipeStep.Destination))
                yield return OfDestination(steps.FindRoute(recipe).Destination);
        }

        /// <summary>
        /// Tells what a recipe does to its destination, as the button does that runs a recipe without a name of its own.
        /// </summary>
        /// <param name="recipe">The recipe, whose route there is here.</param>
        /// <param name="steps">How the steps of the recipe limit each other.</param>
        public static TextReference OfAction(Recipe recipe, RecipeSteps steps)
        {
            return (steps.GetState(recipe, RecipeStep.Destination) == RecipeStepState.Asked) ? Of("printOrExport") : OfAction(steps.FindRoute(recipe).Destination);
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
        /// <param name="steps">How the steps of the recipe limit each other.</param>
        public static bool AsksSomething(Recipe recipe, RecipeSteps steps)
        {
            return recipe.AsksConfirmation || RecipeSteps.All.Any(step => steps.GetState(recipe, step) == RecipeStepState.Asked);
        }

        /// <summary>
        /// Adds three dots to the name of a recipe or of its action when the application asks something before the run.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <param name="recipe">The recipe, whose route there is here.</param>
        /// <param name="steps">How the steps of the recipe limit each other.</param>
        public static TextReference WithDots(TextReference name, Recipe recipe, RecipeSteps steps)
        {
            return AsksSomething(recipe, steps) ? Of("withDots", name) : name;
        }
    }
}
