// ColorDefinitionsDialogViewModel.cs
//
// The view model of the color definition dialog: the depth reduction method that the event gives to each process
// colorant and to each palette color of the map, which the TIFF export uses on its four-color route.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PurplePen.MapModel;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The kind of the depth reduction method of a row of the color definition dialog.
    /// </summary>
    public enum ColorDefinitionMethodKind
    {
        /// <summary>No method of its own.</summary>
        None,
        /// <summary>An AM screen of a frequency, an angle and a spot function.</summary>
        AmScreen,
        /// <summary>An array of thresholds, read from a gray image.</summary>
        ThresholdArray,
    }

    /// <summary>
    /// A row of the color definition dialog: a process colorant or a palette color of the map, and the depth reduction
    /// method that the event gives to it.
    /// </summary>
    public partial class ColorDefinitionRow : ObservableObject
    {
        // The letters of the process colorants, in the order of Colorant.ProcessColorants.
        private static readonly string[] processColorantLetters = { "C", "M", "Y", "K" };

        private ColorDefinitionRow(Colorant? processColorant, string name, short ocadId, string ocadIdText, string cmykText, DepthReductionMethod? method)
        {
            ProcessColorant = processColorant;
            Name = name;
            OcadId = ocadId;
            OcadIdText = ocadIdText;
            CmykText = cmykText;
            Show(method);
        }

        /// <summary>
        /// Makes the row of a process colorant, named by its letter.
        /// </summary>
        /// <param name="colorant">The process colorant.</param>
        /// <param name="method">The method that the event gives to it, or null.</param>
        public static ColorDefinitionRow OfProcessColorant(Colorant colorant, DepthReductionMethod? method)
        {
            int index = Colorant.ProcessColorants.IndexOf(colorant);
            if (index < 0)
                throw new ArgumentException("The row of a process colorant has a process colorant.", nameof(colorant));
            return new ColorDefinitionRow(colorant, processColorantLetters[index], 0, "", "", method);
        }

        /// <summary>
        /// Makes the row of a palette color of the map.
        /// </summary>
        /// <param name="color">The palette color.</param>
        /// <param name="method">The method that the event gives to it, or null.</param>
        public static ColorDefinitionRow OfPaletteColor(Controller.PaletteColorInfo color, DepthReductionMethod? method)
        {
            string cmyk = string.Format(CultureInfo.InvariantCulture, "{0:0.#} {1:0.#} {2:0.#} {3:0.#}",
                                        color.cmyk.Cyan * 100, color.cmyk.Magenta * 100, color.cmyk.Yellow * 100, color.cmyk.Black * 100);
            return new ColorDefinitionRow(null, color.name ?? "", color.ocadId, color.ocadId.ToString(CultureInfo.InvariantCulture), cmyk, method);
        }

        /// <summary>The process colorant of the row, or null for a palette color.</summary>
        public Colorant? ProcessColorant { get; }

        /// <summary>Whether the row is a process colorant.</summary>
        public bool IsProcessColorant => ProcessColorant != null;

        /// <summary>The name of the palette color, or the letter of the process colorant.</summary>
        public string Name { get; }

        /// <summary>The OCAD id of the palette color.</summary>
        public short OcadId { get; }

        /// <summary>The OCAD id of the palette color as text, empty for a process colorant.</summary>
        public string OcadIdText { get; }

        /// <summary>The CMYK value of the palette color in percent, empty for a process colorant.</summary>
        public string CmykText { get; }

        /// <summary>The kind of the method of the row.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasNoMethod), nameof(IsAmScreen), nameof(IsThresholdArray), nameof(MethodSummary))]
        private ColorDefinitionMethodKind kind;

        /// <summary>The frequency of the AM screen, in lines to an inch.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(MethodSummary))]
        private decimal frequency = 150;

        /// <summary>The angle of the AM screen, in degrees.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(MethodSummary))]
        private decimal angle = 45;

        /// <summary>The spot function of the AM screen.</summary>
        [ObservableProperty]
        private SpotFunction spotFunction = SpotFunction.Euclidean;

        /// <summary>The name of the method, or empty for the name that the method gets from its parameters.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(MethodSummary))]
        private string methodName = "";

        /// <summary>The array of thresholds that the row read from an image, or null.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ThresholdArraySizeText), nameof(MethodSummary))]
        private ThresholdMethod? thresholdArray;

        /// <summary>Whether the row has no method of its own. Setting true selects that.</summary>
        public bool HasNoMethod
        {
            get => Kind == ColorDefinitionMethodKind.None;
            set { if (value) Kind = ColorDefinitionMethodKind.None; }
        }

        /// <summary>Whether the method of the row is an AM screen. Setting true selects it.</summary>
        public bool IsAmScreen
        {
            get => Kind == ColorDefinitionMethodKind.AmScreen;
            set { if (value) Kind = ColorDefinitionMethodKind.AmScreen; }
        }

        /// <summary>Whether the method of the row is an array of thresholds. Setting true selects it.</summary>
        public bool IsThresholdArray
        {
            get => Kind == ColorDefinitionMethodKind.ThresholdArray;
            set { if (value) Kind = ColorDefinitionMethodKind.ThresholdArray; }
        }

        /// <summary>The size of the array of thresholds, across and down, or empty without one.</summary>
        public string ThresholdArraySizeText => (ThresholdArray == null) ? "" : string.Format(CultureInfo.InvariantCulture, "{0} × {1}", ThresholdArray.TileWidth, ThresholdArray.TileHeight);

        /// <summary>The name of the method of the row, which the list shows, or empty without one.</summary>
        public string MethodSummary => NameOfMethod() ?? "";

        /// <summary>
        /// The method of the row, or null for none, and for an array of thresholds that is not read. An AM screen
        /// without a name of its own gets the name of its frequency and angle, and an array the name of its image.
        /// </summary>
        public DepthReductionMethod? ToMethod()
        {
            string? name = NameOfMethod();
            if (name == null)
                return null;
            if (Kind == ColorDefinitionMethodKind.AmScreen)
                return ThresholdMethod.AmScreen(name, (float)Frequency, (float)Angle, SpotFunction);
            return new ThresholdMethod(name, ThresholdArray!.TileWidth, ThresholdArray.TileHeight, ThresholdArray.GetThresholds());
        }

        // The name of the method of the row: its own name, or the name that it gets from its parameters. Null when the
        // row has no method.
        private string? NameOfMethod()
        {
            string name = MethodName.Trim();
            switch (Kind) {
                case ColorDefinitionMethodKind.AmScreen:
                    if (!(Frequency > 0))
                        return null;
                    return (name.Length > 0) ? name : ThresholdMethod.NameOfAmScreen((float)Frequency, (float)Angle);
                case ColorDefinitionMethodKind.ThresholdArray:
                    if (ThresholdArray == null)
                        return null;
                    return (name.Length > 0) ? name : ThresholdArray.Name;
                default:
                    return null;
            }
        }

        // Show a method in the row: its kind, its parameters and its name. An AM screen whose name is the name of its
        // frequency and angle shows no name of its own.
        // method: the method, or null for none.
        private void Show(DepthReductionMethod? method)
        {
            ThresholdMethod? thresholdMethod = method as ThresholdMethod;
            if (thresholdMethod == null) {
                Kind = ColorDefinitionMethodKind.None;
                return;
            }

            if (thresholdMethod.IsAmScreen) {
                Kind = ColorDefinitionMethodKind.AmScreen;
                Frequency = (decimal)(double)thresholdMethod.Frequency;
                Angle = (decimal)(double)thresholdMethod.Angle;
                SpotFunction = thresholdMethod.SpotFunction;
                MethodName = (thresholdMethod.Name == ThresholdMethod.NameOfAmScreen(thresholdMethod.Frequency, thresholdMethod.Angle)) ? "" : thresholdMethod.Name;
            }
            else {
                Kind = ColorDefinitionMethodKind.ThresholdArray;
                ThresholdArray = thresholdMethod;
                MethodName = thresholdMethod.Name;
            }
        }
    }

    /// <summary>
    /// The color definition dialog: the depth reduction method that the event gives to each process colorant, which is
    /// the default of the export for it, and to each palette color of the map, by its name and OCAD id. The caller
    /// fills the rows with SetColors and reads DepthReductionMethods after OK. A method of a palette color that the
    /// map does not have stays as it is.
    /// </summary>
    public partial class ColorDefinitionsDialogViewModel : ViewModelBase
    {
        // The methods of palette colors that the map does not have.
        private readonly List<PaletteColorMethod> methodsOfOtherPaletteColors = new List<PaletteColorMethod>();

        /// <summary>The rows: the process colorants, then the palette colors of the map, from top to bottom.</summary>
        public ObservableCollection<ColorDefinitionRow> Rows { get; } = new ObservableCollection<ColorDefinitionRow>();

        /// <summary>The row whose method the dialog shows.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasSelectedRow))]
        [NotifyCanExecuteChangedFor(nameof(LoadThresholdArrayCommand))]
        private ColorDefinitionRow? selectedRow;

        /// <summary>Why the last image could not be read as an array of thresholds, or empty.</summary>
        [ObservableProperty]
        private string errorText = "";

        /// <summary>Whether a row is selected.</summary>
        public bool HasSelectedRow => SelectedRow != null;

        /// <summary>
        /// Fills the rows: each process colorant and each palette color of the map, once for each name and OCAD id,
        /// with the method that the event gives to it.
        /// </summary>
        /// <param name="paletteColors">The palette colors of the map, from top to bottom.</param>
        /// <param name="methods">The methods of the event.</param>
        public void SetColors(IEnumerable<Controller.PaletteColorInfo> paletteColors, DepthReductionMethods methods)
        {
            Rows.Clear();
            methodsOfOtherPaletteColors.Clear();
            foreach (Colorant colorant in Colorant.ProcessColorants)
                Rows.Add(ColorDefinitionRow.OfProcessColorant(colorant, methods.GetMethodOfProcessColorant(colorant)));

            List<Controller.PaletteColorInfo> shown = new List<Controller.PaletteColorInfo>();
            foreach (Controller.PaletteColorInfo color in paletteColors) {
                if (shown.Exists(other => other.ocadId == color.ocadId && (other.name ?? "") == (color.name ?? "")))
                    continue;
                shown.Add(color);
                Rows.Add(ColorDefinitionRow.OfPaletteColor(color, methods.GetMethodOfPaletteColor(color.name, color.ocadId)));
            }

            foreach (PaletteColorMethod method in methods.MethodsOfPaletteColors) {
                if (!shown.Exists(color => method.IsOf(color.name, color.ocadId)))
                    methodsOfOtherPaletteColors.Add(method);
            }
            SelectedRow = Rows.FirstOrDefault();
        }

        /// <summary>
        /// The methods of the rows, with the methods of the palette colors that the map does not have.
        /// </summary>
        public DepthReductionMethods DepthReductionMethods
        {
            get
            {
                List<PaletteColorMethod> methodsOfPaletteColors = new List<PaletteColorMethod>();
                List<KeyValuePair<Colorant, DepthReductionMethod>> methodsOfProcessColorants = new List<KeyValuePair<Colorant, DepthReductionMethod>>();
                foreach (ColorDefinitionRow row in Rows) {
                    DepthReductionMethod? method = row.ToMethod();
                    if (method == null)
                        continue;
                    if (row.ProcessColorant != null)
                        methodsOfProcessColorants.Add(new KeyValuePair<Colorant, DepthReductionMethod>(row.ProcessColorant, method));
                    else
                        methodsOfPaletteColors.Add(new PaletteColorMethod(row.Name, row.OcadId, method));
                }
                methodsOfPaletteColors.AddRange(methodsOfOtherPaletteColors);
                return new DepthReductionMethods(methodsOfPaletteColors, methodsOfProcessColorants);
            }
        }

        /// <summary>
        /// Reads the array of thresholds of the selected row from a gray image that the user picks.
        /// </summary>
        [RelayCommand(CanExecute = nameof(HasSelectedRow))]
        private async Task LoadThresholdArray()
        {
            ColorDefinitionRow? row = SelectedRow;
            if (row == null)
                return;

            FileOpenSingleViewModel fileVm = new FileOpenSingleViewModel {
                FileFilters = MiscText.ThresholdArrayImageFileFilter,
            };
            if (await Services.DialogService.ShowDialogAsync(fileVm) && fileVm.SelectedFile != null)
                LoadThresholdArrayFrom(row, fileVm.SelectedFile);
        }

        /// <summary>
        /// Reads the array of thresholds of a row from a gray image, and selects it as the method of the row. When the
        /// image cannot be read, the error text tells why, and the row does not change.
        /// </summary>
        /// <param name="row">The row.</param>
        /// <param name="fileName">The file of the image.</param>
        public void LoadThresholdArrayFrom(ColorDefinitionRow row, string fileName)
        {
            try {
                row.ThresholdArray = ThresholdArrayImage.Read(fileName, Path.GetFileNameWithoutExtension(fileName));
                row.MethodName = "";
                row.Kind = ColorDefinitionMethodKind.ThresholdArray;
                ErrorText = "";
            }
            catch (ApplicationException e) {
                ErrorText = e.Message;
            }
        }
    }
}
