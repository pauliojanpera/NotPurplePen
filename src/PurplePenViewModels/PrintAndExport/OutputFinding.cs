// OutputFinding.cs
//
// Something that the print and export dialog and the recipe panel tell of a run before it or after it.

namespace PurplePen.ViewModels
{
    /// <summary>
    /// What prevents a run, why the last one failed, or a note on the result.
    /// </summary>
    /// <param name="Text">What the user needs to know. When only some of the outputs of a preset have it, the text names the output.</param>
    /// <param name="IsObstacle">Whether the run fails or failed with it.</param>
    /// <param name="IsOfMapColorIdentification">Whether the user takes it away by the identification of the map colors.</param>
    public sealed record OutputFinding(TextReference Text, bool IsObstacle, bool IsOfMapColorIdentification);
}
