// DepthReductionMethodsDialogViewModel.cs
//
// The view model of the dialog of the depth reduction methods: the methods of the points, the lines and the areas of all the
// maps, and of each process colorant.

using System;
using System.Collections.Generic;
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
    }

    /// <summary>
    /// A row of the dialog: a use of the inks or a process colorant, and its depth reduction method.
    /// </summary>
    public partial class DepthReductionMethodRow : ObservableObject
    {
        /// <summary>
        /// Makes a row.
        /// </summary>
        /// <param name="title">What the row is.</param>
        /// <param name="description">What the method of the row applies to.</param>
        /// <param name="noMethodHint">What applies when the row has no method.</param>
        /// <param name="method">The method, or null for none.</param>
        public DepthReductionMethodRow(TextReference title, TextReference description, TextReference noMethodHint, DepthReductionMethod? method)
        {
            Title = title;
            Description = description;
            NoMethodHint = noMethodHint;
            Show(method);
        }

        /// <summary>What the row is.</summary>
        public TextReference Title { get; }

        /// <summary>What the method of the row applies to.</summary>
        public TextReference Description { get; }

        /// <summary>What applies when the row has no method.</summary>
        public TextReference NoMethodHint { get; }

        /// <summary>The kind of the method of the row.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasNoMethod), nameof(IsAmScreen), nameof(IsThresholdArray), nameof(MethodSummary))]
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
            if (Kind == DepthReductionMethodKind.AmScreen)
                return ThresholdMethod.AmScreen(name, (float)Frequency, (float)Angle, SpotFunction);
            return new ThresholdMethod(name, ThresholdArray!.TileWidth, ThresholdArray.TileHeight, ThresholdArray.GetThresholds());
        }

        // The name of the method of the row: its own name, or the name that it gets from its parameters. Null when the
        // row has no method.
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
                Kind = DepthReductionMethodKind.None;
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
        public DepthReductionMethodsDialogViewModel(DepthReductionMethods methods)
        {
            rowsOfUses = InkUses.All.ToDictionary(use => use, use => new DepthReductionMethodRow(
                ReferToText(use.ToString()), ReferToText(use + "Description"), ReferToText("useWithoutMethod"), methods.GetMethodOfUse(use)));
            rowsOfProcessColorants = Colorant.ProcessColorants.ToDictionary(colorant => colorant, colorant => new DepthReductionMethodRow(
                ReferToText("processColorant", "CMYK".Substring(Colorant.ProcessColorants.IndexOf(colorant), 1)), ReferToText("processColorantDescription"),
                ReferToText("processColorantWithoutMethod"), methods.GetMethodOfProcessColorant(colorant)));
            Rows = InkUses.All.Select(use => rowsOfUses[use]).Concat(Colorant.ProcessColorants.Select(colorant => rowsOfProcessColorants[colorant])).ToList();
            selectedRow = Rows[0];
        }

        /// <summary>The rows: the points, the lines, the areas, and the process colorants C, M, Y and K.</summary>
        public IReadOnlyList<DepthReductionMethodRow> Rows { get; }

        /// <summary>The row whose method the dialog shows.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasSelectedRow))]
        [NotifyCanExecuteChangedFor(nameof(LoadThresholdArrayCommand))]
        private DepthReductionMethodRow? selectedRow;

        /// <summary>Why the last image could not be read as an array of thresholds, or empty.</summary>
        [ObservableProperty]
        private string errorText = "";

        /// <summary>Whether a row is selected.</summary>
        public bool HasSelectedRow => SelectedRow != null;

        /// <summary>The methods of the rows.</summary>
        public DepthReductionMethods Methods => new DepthReductionMethods(GetMethods(rowsOfUses), GetMethods(rowsOfProcessColorants));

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
