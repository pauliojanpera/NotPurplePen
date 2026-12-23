// ColorSampleViewModelBase.cs
//
// Base class of the ViewModels of the dialogs that show samples of the colors of a course.

using PurplePen.Graphics2D;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// Base class of the ViewModels of the dialogs that show samples of the colors of a course, in the colors of the map view.
    /// </summary>
    public abstract class ColorSampleViewModelBase : ViewModelBase
    {
        /// <summary>The conversion of the colors of the samples. The caller gives that of the map view (<see cref="IMapDisplay.ColorConverter"/>).</summary>
        public IColorConverter ColorConverter { get; init; } = PaperColorConverter.Instance;
    }
}
