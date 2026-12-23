// OutputFinding.cs
//
// Something that the check of the outputs of the print and export dialog found.

namespace PurplePen.ViewModels
{
    /// <summary>
    /// An obstacle, with which the run of an output fails, or a note on its result.
    /// </summary>
    /// <param name="Text">What the check found. When only some of the outputs have it, the text names the output.</param>
    /// <param name="IsObstacle">Whether it is an obstacle.</param>
    /// <param name="IsOfMapColorIdentification">Whether the user takes it away by the identification of the map colors.</param>
    public sealed record OutputFinding(TextReference Text, bool IsObstacle, bool IsOfMapColorIdentification);
}
