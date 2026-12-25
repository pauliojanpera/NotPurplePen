// OutputFinding.cs
//
// Something that the recipe panel tells of a run before it or after it.

namespace PurplePen.ViewModels
{
    /// <summary>
    /// What prevents a run, why the last one failed, or a note on the result.
    /// </summary>
    /// <param name="Text">What the user needs to know.</param>
    /// <param name="IsObstacle">Whether the run fails or failed with it.</param>
    /// <param name="IsOfMapColorIdentification">Whether the user takes it away by the identification of the map colors.</param>
    public sealed record OutputFinding(TextReference Text, bool IsObstacle, bool IsOfMapColorIdentification);
}
