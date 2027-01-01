using System.Collections.Generic;

namespace PurplePen
{
    // The questions of a recipe, step by step in the order in which the user sees them (RecipeSteps.StepOf). The choices of a question belong
    // together. The questions of a step are in one group or in several (RecipeSteps.GroupOf). The first question of a group that concerns a recipe
    // is a main question of the step, and the others of the group refine its answer. The answers to some questions limit those to others
    // (Recipe.GetValue).
    public enum RecipeQuestion
    {
        // The step Content
        Content, Courses, CourseDrawing, DescriptionCopies, DescriptionAppearance, PunchCardCopies, PunchCardAppearance,

        // The step Destination, whose connection is a group of its own
        PresentationDevice, TargetDevice,
        Connection, Copies, Pauses, Folder, FileDivision, FileNames,

        // The step Format
        Format, ImageResolution, ImageQuality, WorldFile, SvgBitmaps, SvgCompression, SvgPatterns, SvgUnionForm, MapContent, MapFileVersion, XmlVersion, WaypointPrefix,

        // The steps of the look
        Medium,
        MapColors, Shades,
        Colorants,
        Rasterizing,
        DepthReduction,

        // The step Page
        Paper, LargePrintArea, WidePage,
    }

    // What the application does with a question of a recipe at the run. The state of a step is the first one here that one of its questions has.
    public enum RecipeQuestionState
    {
        Asked,          // The application asks the question.
        Follows,        // The recipe asks the question, but the other choices leave it one answer.
        Decided,        // The recipe knows the answer.
        NotConcerned    // The question has nothing to do with the content, the presentation device, the connection or the format.
    }

    // The courses of a recipe: all those of the event, or those that the user has selected.
    public enum CourseRange { AllCourses, SelectedCourses }

    // A value that can be the answer to a question.
    // Value: the value (Recipe.GetValue).
    // Conditions: what the recipe needs before it can have the value, in the order of the questions. There are none for a value that it can have.
    public sealed record RecipeQuestionValue(object Value, IReadOnlyList<RecipeCondition> Conditions)
    {
        public bool IsPossible {
            get { return Conditions.Count == 0; }
        }
    }

    // A condition of a value: another question whose answer does not go with it.
    // Question: the other question.
    // Values: the answers with which the recipe can have the value (Recipe.GetValue).
    // IsOfLaterQuestion: whether the other question is after that of the value. The recipe has then decided it.
    public sealed record RecipeCondition(RecipeQuestion Question, IReadOnlyList<object> Values, bool IsOfLaterQuestion);
}
