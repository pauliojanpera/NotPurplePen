namespace PurplePen
{
    // The questions of a recipe, step by step in the order in which the user sees them (RecipeSteps.StepOf). The choices of a question belong
    // together. The questions of a step are in one group or in several (RecipeSteps.GroupOf). The first question of a group that concerns a recipe
    // is a main question of the step, and the others of the group refine its answer. Only the answers to main questions limit other questions.
    public enum RecipeQuestion
    {
        // The step Content
        Content, Courses, PartsOfMap, DescriptionCopies, DescriptionAppearance, PunchCardCopies, PunchCardAppearance,

        // The steps of the look
        Medium,
        MapColors, Shades,
        Colorants,
        Rasterizing,
        DepthReduction,

        // The step Page
        Paper, LargePrintArea, WidePage,

        // The step Destination, whose device is a group of its own
        Destination, Folder,
        TargetDevice,

        // The step Format
        Format, ImageResolution, ImageQuality, WorldFile, SvgBitmaps, SvgCompression, SvgPatterns, SvgUnionForm, MapContent, MapFileVersion, XmlVersion, WaypointPrefix,

        // The step JobAndFiles
        Copies, Pauses, FileDivision, FileNames,
    }

    // What the application does with a question of a recipe at the run. The state of a step is the first one here that one of its questions has.
    public enum RecipeQuestionState
    {
        Asked,          // The application asks the question.
        Follows,        // The recipe asks the question, but the other choices leave it one answer.
        Decided,        // The recipe knows the answer.
        NotConcerned    // The question has nothing to do with the content, the destination or the format.
    }

    // A value that can be the answer to a question, and what prevents it.
    public sealed class RecipeQuestionValue
    {
        internal RecipeQuestionValue(object value, RecipeQuestion? preventingQuestion)
        {
            Value = value;
            PreventingQuestion = preventingQuestion;
        }

        // The value (Recipe.GetValue).
        public object Value { get; }

        // The question whose answer does not go with this value, or null when the recipe can have the value.
        public RecipeQuestion? PreventingQuestion { get; }

        public bool IsPossible {
            get { return PreventingQuestion == null; }
        }
    }
}
