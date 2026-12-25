namespace PurplePen
{
    // The steps of a recipe, which are the groups of its choices. A step limits the ones after it, so their order here is the order in
    // which the user sees them.
    public enum RecipeStep { Content, Medium, MapColors, Colorants, Rasterizing, DepthReduction, Page, Destination, Route, JobAndFiles }

    // What the application does with a step of a recipe at the run.
    public enum RecipeStepState
    {
        Decided,        // The recipe knows the values.
        Asked,          // The application asks the values.
        Follows,        // The step is open, but the other steps leave it one value.
        NotConcerned    // The step has nothing to do with the content or the destination.
    }

    // A value that a step can have, and why it does not go with the steps that limit the step.
    public sealed class RecipeStepValue
    {
        internal RecipeStepValue(object value, string obstacle, PrintDestination obstacleDestination)
        {
            Value = value;
            Obstacle = obstacle;
            ObstacleDestination = obstacleDestination;
        }

        // The value (Recipe.GetValue).
        public object Value { get; }

        // Why the recipe cannot have the value, or null when it can.
        public string Obstacle { get; }

        // The destination that does not take the value of a step of the look, or null when the obstacle is another one.
        public PrintDestination ObstacleDestination { get; }
    }
}
