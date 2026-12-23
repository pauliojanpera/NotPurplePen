// BaseColorPercentages.axaml.cs
//
// Code-behind for the percentages of the base colors of an IOF color.

using Avalonia;
using Avalonia.Controls;

namespace AvPurplePen.Views
{
    /// <summary>
    /// The percentages of the base colors of an IOF color, in columns. Binds to <see cref="PurplePen.ViewModels.MapColorAnswerChoice"/>.
    /// </summary>
    public partial class BaseColorPercentages : UserControl
    {
        public static readonly StyledProperty<int> ColumnsProperty = AvaloniaProperty.Register<BaseColorPercentages, int>(nameof(Columns), 1);

        public BaseColorPercentages()
        {
            InitializeComponent();
        }

        /// <summary>The number of columns.</summary>
        public int Columns
        {
            get => GetValue(ColumnsProperty);
            set => SetValue(ColumnsProperty, value);
        }
    }
}
