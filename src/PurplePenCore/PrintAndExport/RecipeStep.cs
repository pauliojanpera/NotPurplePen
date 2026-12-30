namespace PurplePen
{
    // The steps of a recipe, which are the groups of its choices. A step limits the ones after it, so their order here is the order in
    // which the user sees them.
    public enum RecipeStep { Content, Medium, MapColors, Colorants, Rasterizing, DepthReduction, Page, Destination, Format, JobAndFiles }

    // What the application does with a step of a recipe at the run.
    public enum RecipeStepState
    {
        Decided,        // The recipe knows the values.
        Asked,          // The application asks the values.
        Follows,        // The step is open, but the other steps leave it one value.
        NotConcerned    // The step has nothing to do with the content or the destination.
    }

    // A value that a step can have, and what prevents it.
    public sealed class RecipeStepValue
    {
        internal RecipeStepValue(object value, RecipeStep? preventingStep)
        {
            Value = value;
            PreventingStep = preventingStep;
        }

        // The value (Recipe.GetValue).
        public object Value { get; }

        // The step whose value does not go with this one, or null when the recipe can have this one.
        public RecipeStep? PreventingStep { get; }

        public bool IsPossible {
            get { return PreventingStep == null; }
        }
    }
}
