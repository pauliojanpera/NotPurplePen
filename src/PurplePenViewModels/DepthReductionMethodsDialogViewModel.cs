// DepthReductionMethodsDialogViewModel.cs
//
// The view model of the dialog of the depth reduction methods: the methods of the points, the lines and the areas of all the
// maps, those of single IOF colors as exceptions to them, and those of each process colorant.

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
    /// The kind of the depth reduction method of a row of the dialog.
    /// </summary>
    public enum DepthReductionMethodKind
    {
        /// <summary>No method of its own.</summary>
        None,
        /// <summary>An AM screen of a frequency, an angle and a spot function.</summary>
        AmScreen,
        /// <summary>An array of thresholds, read from a gray image.</summary>
        ThresholdArray,
        /// <summary>The model-based error diffusion.</summary>
        ErrorDiffusion,
    }

    /// <summary>
    /// A row of the dialog: a use of the inks or a process colorant, and its depth reduction method.
    /// </summary>
    public partial class DepthReductionMethodRow : ObservableObject
    {
        /// <summary>
        /// Makes a row.
        /// </summary>
        /// <param name="use">The use of the inks, or None for a process colorant.</param>
        /// <param name="title">What the row is.</param>
        /// <param name="description">What the method of the row applies to.</param>
        /// <param name="noMethodHint">What applies when the row has no method.</param>
        /// <param name="method">The method, or null for none.</param>
        public DepthReductionMethodRow(InkUse use, TextReference title, TextReference description, TextReference noMethodHint, DepthReductionMethod? method)
        {
            Use = use;
            Title = title;
            Description = description;
            NoMethodHint = noMethodHint;
            Show(method);
        }

        /// <summary>The use of the inks, or None for a process colorant.</summary>
        public InkUse Use { get; }

        /// <summary>What the row is.</summary>
        public virtual TextReference Title { get; }

        /// <summary>Whether the row is a single IOF color, an exception to the method of its use.</summary>
        public virtual bool IsIofColor => false;

        /// <summary>What the method of the row applies to.</summary>
        public TextReference Description { get; }

        /// <summary>What applies when the row has no method.</summary>
        public TextReference NoMethodHint { get; }

        /// <summary>The kind of the method of the row.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasNoMethod), nameof(IsAmScreen), nameof(IsThresholdArray), nameof(IsErrorDiffusion), nameof(CanHaveName), nameof(MethodSummary))]
        private DepthReductionMethodKind kind;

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
            get => Kind == DepthReductionMethodKind.None;
            set { if (value) Kind = DepthReductionMethodKind.None; }
        }

        /// <summary>Whether the method of the row is an AM screen. Setting true selects it.</summary>
        public bool IsAmScreen
        {
            get => Kind == DepthReductionMethodKind.AmScreen;
            set { if (value) Kind = DepthReductionMethodKind.AmScreen; }
        }

        /// <summary>Whether the method of the row is an array of thresholds. Setting true selects it.</summary>
        public bool IsThresholdArray
        {
            get => Kind == DepthReductionMethodKind.ThresholdArray;
            set { if (value) Kind = DepthReductionMethodKind.ThresholdArray; }
        }

        /// <summary>Whether the method of the row is the model-based error diffusion. Setting true selects it.</summary>
        public bool IsErrorDiffusion
        {
            get => Kind == DepthReductionMethodKind.ErrorDiffusion;
            set { if (value) Kind = DepthReductionMethodKind.ErrorDiffusion; }
        }

        /// <summary>Whether the user can name the method. The error diffusion has its name only.</summary>
        public bool CanHaveName => !IsErrorDiffusion;

        /// <summary>The size of the array of thresholds, across and down, or empty without one.</summary>
        public string ThresholdArraySizeText => (ThresholdArray == null) ? "" : string.Format(CultureInfo.InvariantCulture, "{0} × {1}", ThresholdArray.TileWidth, ThresholdArray.TileHeight);

        /// <summary>The name of the method of the row, which the list shows, or empty without one.</summary>
        public TextReference MethodSummary => IsErrorDiffusion ? NameOf(ModelBasedErrorDiffusion.Instance) : TextReference.Literal(NameOfMethod() ?? "");

        /// <summary>Whether the row has a method. An array of thresholds that is not read is none.</summary>
        public bool HasMethod => IsErrorDiffusion || NameOfMethod() != null;

        /// <summary>
        /// Names a method. The model-based error diffusion has its name in the language of the user interface.
        /// </summary>
        /// <param name="method">The method.</param>
        public static TextReference NameOf(DepthReductionMethod method)
        {
            return (method is ModelBasedErrorDiffusion) ? new TextReference("DepthReductionMethodsDialog_errorDiffusion") : TextReference.Literal(method.Name);
        }

        /// <summary>
        /// The method of the row, or null for none, and for an array of thresholds that is not read. An AM screen
        /// without a name of its own gets the name of its frequency and angle, and an array the name of its image.
        /// </summary>
        public DepthReductionMethod? ToMethod()
        {
            if (IsErrorDiffusion)
                return ModelBasedErrorDiffusion.Instance;
            string? name = NameOfMethod();
            if (name == null)
                return null;
            if (Kind == DepthReductionMethodKind.AmScreen)
                return ThresholdMethod.AmScreen(name, (float)Frequency, (float)Angle, SpotFunction);
            return new ThresholdMethod(name, ThresholdArray!.TileWidth, ThresholdArray.TileHeight, ThresholdArray.GetThresholds());
        }

        // The name of the threshold method of the row: its own name, or the name that it gets from its parameters. Null when
        // the row has none.
        private string? NameOfMethod()
        {
            string name = MethodName.Trim();
            switch (Kind) {
                case DepthReductionMethodKind.AmScreen:
                    if (!(Frequency > 0))
                        return null;
                    return (name.Length > 0) ? name : ThresholdMethod.NameOfAmScreen((float)Frequency, (float)Angle);
                case DepthReductionMethodKind.ThresholdArray:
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
                Kind = (method is ModelBasedErrorDiffusion) ? DepthReductionMethodKind.ErrorDiffusion : DepthReductionMethodKind.None;
                return;
            }

            if (thresholdMethod.IsAmScreen) {
                Kind = DepthReductionMethodKind.AmScreen;
                Frequency = (decimal)(double)thresholdMethod.Frequency;
                Angle = (decimal)(double)thresholdMethod.Angle;
                SpotFunction = thresholdMethod.SpotFunction;
                MethodName = (thresholdMethod.Name == ThresholdMethod.NameOfAmScreen(thresholdMethod.Frequency, thresholdMethod.Angle)) ? "" : thresholdMethod.Name;
            }
            else {
                Kind = DepthReductionMethodKind.ThresholdArray;
                ThresholdArray = thresholdMethod;
                MethodName = thresholdMethod.Name;
            }
        }
    }

    /// <summary>
    /// A row of the dialog that is a single IOF color, whose ink has a method of its own for a use.
    /// </summary>
    public sealed class IofColorMethodRow : DepthReductionMethodRow
    {
        /// <summary>
        /// Makes a row.
        /// </summary>
        /// <param name="use">The use.</param>
        /// <param name="iofColor">The IOF color, or null for one that the user is to select.</param>
        /// <param name="method">The method.</param>
        public IofColorMethodRow(InkUse use, IofColor? iofColor, DepthReductionMethod? method)
            : base(use, new TextReference("DepthReductionMethodsDialog_noIofColor"), new TextReference("DepthReductionMethodsDialog_" + use + "OfIofColorDescription"),
                   TextReference.Literal(""), method)
        {
            Color = new MapColorAnswerChoice(MapColorAnswerChoice.IofColors, (iofColor is not null) ? new MapColorAnswer(iofColor) : null);
            Color.PropertyChanged += (sender, e) => {
                if (e.PropertyName == nameof(MapColorAnswerChoice.Answer)) {
                    OnPropertyChanged(nameof(IofColor));
                    OnPropertyChanged(nameof(Title));
                }
            };
        }

        /// <summary>The choice of the IOF color.</summary>
        public MapColorAnswerChoice Color { get; }

        /// <summary>The IOF color, or null when the user has not selected one.</summary>
        public IofColor? IofColor => Color.Answer?.IofColor;

        /// <inheritdoc/>
        public override TextReference Title => (IofColor is null) ? base.Title : MapColorAnswerOption.NameOf(IofColor);

        /// <inheritdoc/>
        public override bool IsIofColor => true;
    }

    /// <summary>
    /// The dialog of the depth reduction methods. The caller reads Methods after OK.
    /// </summary>
    public partial class DepthReductionMethodsDialogViewModel : ViewModelBase
    {
        private readonly Dictionary<InkUse, DepthReductionMethodRow> rowsOfUses;
        private readonly Dictionary<Colorant, DepthReductionMethodRow> rowsOfProcessColorants;

        /// <summary>
        /// Creates the dialog without methods, for the designer.
        /// </summary>
        public DepthReductionMethodsDialogViewModel() : this(DepthReductionMethods.None)
        {
        }

        /// <summary>
        /// Creates the dialog.
        /// </summary>
        /// <param name="methods">The methods with which the dialog opens.</param>
        /// <param name="targetDevice">The target device, or null while none is chosen, when the generic laser printer stands in for it.</param>
        public DepthReductionMethodsDialogViewModel(DepthReductionMethods methods, DeviceProfile? targetDevice = null)
        {
            Printer = RecipeNames.DescribePrinter(targetDevice ?? DeviceProfile.Default);
            rowsOfUses = InkUses.All.ToDictionary(use => use, use => new DepthReductionMethodRow(
                use, ReferToText(use.ToString()), ReferToText(use + "Description"), ReferToText("useWithoutMethod"), methods.GetMethodOfUse(use)));
            rowsOfProcessColorants = Colorant.ProcessColorants.ToDictionary(colorant => colorant, colorant => new DepthReductionMethodRow(
                InkUse.None, ReferToText("processColorant", "CMYK".Substring(Colorant.ProcessColorants.IndexOf(colorant), 1)), ReferToText("processColorantDescription"),
                ReferToText("processColorantWithoutMethod"), methods.GetMethodOfProcessColorant(colorant)));
            Rows = new ObservableCollection<DepthReductionMethodRow>(InkUses.All.Select(use => rowsOfUses[use]).Concat(Colorant.ProcessColorants.Select(colorant => rowsOfProcessColorants[colorant])));
            foreach (KeyValuePair<IofColorUse, DepthReductionMethod> pair in methods.MethodsOfIofColors)
                Add(new IofColorMethodRow(pair.Key.Use, pair.Key.IofColor, pair.Value));
            selectedRow = Rows[0];
        }

        /// <summary>
        /// The rows: the points, the lines and the areas, each with its IOF colors that have a method of their own below it, and the process
        /// colorants C, M, Y and K.
        /// </summary>
        public ObservableCollection<DepthReductionMethodRow> Rows { get; }

        /// <summary>The printer and the paper for whose spread the error diffusion makes the dots, and whether the spread is measured.</summary>
        public TextReference Printer { get; }

        /// <summary>The row whose method the dialog shows.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasSelectedRow), nameof(SelectedIofColor))]
        [NotifyCanExecuteChangedFor(nameof(LoadThresholdArrayCommand), nameof(AddIofColorCommand), nameof(RemoveIofColorCommand))]
        private DepthReductionMethodRow? selectedRow;

        /// <summary>The selected row when it is a single IOF color, or null.</summary>
        public IofColorMethodRow? SelectedIofColor => SelectedRow as IofColorMethodRow;

        /// <summary>Why the last image could not be read as an array of thresholds, or empty.</summary>
        [ObservableProperty]
        private string errorText = "";

        /// <summary>Whether a row is selected.</summary>
        public bool HasSelectedRow => SelectedRow != null;

        /// <summary>The methods of the rows, when the rows of the IOF colors are complete (AreIofColorsComplete).</summary>
        public DepthReductionMethods Methods => new DepthReductionMethods(GetMethods(rowsOfUses), GetMethods(rowsOfProcessColorants),
            RowsOfIofColors.ToDictionary(row => new IofColorUse(row.IofColor!, row.Use), row => row.ToMethod()!));

        // ===== The IOF colors that have a method of their own =====

        private IEnumerable<IofColorMethodRow> RowsOfIofColors => Rows.OfType<IofColorMethodRow>();

        /// <summary>Whether each row of an IOF color has its color and its method, and no use has an IOF color twice, so that the user can accept the dialog.</summary>
        public bool AreIofColorsComplete => RowsOfIofColors.All(row => row.IofColor is not null && row.HasMethod)
            && RowsOfIofColors.DistinctBy(row => (row.Use, row.IofColor)).Count() == RowsOfIofColors.Count();

        /// <summary>The opacity of the text that tells what the rows of the IOF colors lack. The text keeps its place in the dialog.</summary>
        public double IncompleteIofColorsOpacity => AreIofColorsComplete ? 0.0 : 1.0;

        /// <summary>
        /// Adds an IOF color to the use of the selected row, at first with the method of the use, or with an AM screen when the use has no
        /// method. The user selects the color.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanAddIofColor))]
        private void AddIofColor()
        {
            InkUse use = SelectedRow!.Use;
            IofColorMethodRow row = new IofColorMethodRow(use, null, rowsOfUses[use].ToMethod());
            if (!row.HasMethod)
                row.IsAmScreen = true;
            Add(row);
            SelectedRow = row;
        }

        private bool CanAddIofColor => SelectedRow != null && SelectedRow.Use != InkUse.None;

        /// <summary>
        /// Removes the selected IOF color, so that its ink has the method of the use, and selects the row above it.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanRemoveIofColor))]
        private void RemoveIofColor()
        {
            IofColorMethodRow removed = SelectedIofColor!;
            SelectedRow = Rows[Rows.IndexOf(removed) - 1];
            Rows.Remove(removed);
            UpdateIofColors();
        }

        private bool CanRemoveIofColor => SelectedIofColor != null;

        // Add the row of an IOF color below those of its use.
        private void Add(IofColorMethodRow row)
        {
            Rows.Insert(Rows.IndexOf(Rows.Last(other => other.Use == row.Use)) + 1, row);
            row.PropertyChanged += (sender, e) => UpdateIofColors();
            UpdateIofColors();
        }

        private void UpdateIofColors()
        {
            OnPropertyChanged(nameof(AreIofColorsComplete));
            OnPropertyChanged(nameof(IncompleteIofColorsOpacity));
        }

        // The methods of rows, without the rows that have none.
        // rows: the rows by what they are.
        private static Dictionary<TKey, DepthReductionMethod> GetMethods<TKey>(Dictionary<TKey, DepthReductionMethodRow> rows) where TKey : notnull
        {
            Dictionary<TKey, DepthReductionMethod> methods = new Dictionary<TKey, DepthReductionMethod>();
            foreach (KeyValuePair<TKey, DepthReductionMethodRow> pair in rows) {
                DepthReductionMethod? method = pair.Value.ToMethod();
                if (method != null)
                    methods.Add(pair.Key, method);
            }
            return methods;
        }

        // Refers to a text of the dialog.
        // name: the name of the text.
        // arguments: the values of its placeholders.
        private static TextReference ReferToText(string name, params object[] arguments)
        {
            return new TextReference("DepthReductionMethodsDialog_" + name, arguments);
        }

        /// <summary>
        /// Reads the array of thresholds of the selected row from a gray image that the user picks.
        /// </summary>
        [RelayCommand(CanExecute = nameof(HasSelectedRow))]
        private async Task LoadThresholdArray()
        {
            DepthReductionMethodRow? row = SelectedRow;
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
        public void LoadThresholdArrayFrom(DepthReductionMethodRow row, string fileName)
        {
            try {
                row.ThresholdArray = ThresholdArrayImage.Read(fileName, Path.GetFileNameWithoutExtension(fileName));
                row.MethodName = "";
                row.Kind = DepthReductionMethodKind.ThresholdArray;
                ErrorText = "";
            }
            catch (ApplicationException e) {
                ErrorText = e.Message;
            }
        }
    }
}
