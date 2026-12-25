// DoubleClicks.cs
//
// How a button takes a double click.

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace AvPurplePen.Controls
{
    /// <summary>
    /// Makes a button take a double click as one press, for a button whose second press does something else than the first.
    /// </summary>
    internal static class DoubleClicks
    {
        /// <summary>
        /// Keeps the second press of a double click, and those after it, from a button.
        /// </summary>
        /// <param name="button">The button.</param>
        public static void TakeAsOnePress(Button button)
        {
            button.AddHandler(InputElement.PointerPressedEvent, (sender, e) => e.Handled |= e.ClickCount > 1, RoutingStrategies.Tunnel);
        }
    }
}
