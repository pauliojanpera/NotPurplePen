using Avalonia;
using Avalonia.Controls;

namespace AvPurplePen
{
    // A mark that names an item of a NativeMenu, which supports no x:Name, so that the code of a window can find the item
    // in its menu (MainWindow.UpdateColorantItems).
    public sealed class MenuMarks
    {
        // The mark of an item, or null.
        public static readonly AttachedProperty<string?> MarkProperty = AvaloniaProperty.RegisterAttached<MenuMarks, NativeMenuItem, string?>("Mark");

        private MenuMarks()
        {
        }

        // The mark of an item.
        public static string? GetMark(NativeMenuItem item)
        {
            return item.GetValue(MarkProperty);
        }

        // Set the mark of an item.
        public static void SetMark(NativeMenuItem item, string? value)
        {
            item.SetValue(MarkProperty, value);
        }
    }
}
