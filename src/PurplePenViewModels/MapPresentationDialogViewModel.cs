// MapPresentationDialogViewModel.cs
//
// The dialog Presentation: the choices of a presentation, which the map view shows as the user changes them.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PurplePen.MapModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// A shade table that a presentation can have.
    /// </summary>
    public sealed class ShadeTableOption : ObservableObject
    {
        private readonly Func<string> getSelectedId;
        private readonly Action<string> select;

        /// <summary>
        /// Creates the option of a shade table.
        /// </summary>
        /// <param name="shadeTable">The shade table.</param>
        /// <param name="getSelectedId">Gives the identifier of the shade table that is selected.</param>
        /// <param name="select">Selects the shade table of an identifier.</param>
        public ShadeTableOption(ShadeTable shadeTable, Func<string> getSelectedId, Action<string> select)
        {
            Id = shadeTable.Id;
            this.getSelectedId = getSelectedId;
            this.select = select;
        }

        /// <summary>The identifier of the shade table.</summary>
        public string Id { get; }

        /// <summary>The name of the shade table.</summary>
        public TextReference Name => new TextReference("ShadeTable_" + Id);

        /// <summary>Whether the shade table is selected. An option that another one unchecks selects nothing.</summary>
        public bool IsSelected
        {
            get => getSelectedId() == Id;
            set {
                if (value)
                    select(Id);
            }
        }

        /// <summary>Tells the view that another shade table can be selected.</summary>
        public void Update()
        {
            OnPropertyChanged(nameof(IsSelected));
        }
    }

    /// <summary>
    /// The view model of the dialog Presentation, which changes the selected presentation or makes a new one. The map view shows each
    /// change at once, and Save keeps the changes in the presentations of the user settings.
    /// </summary>
    public partial class MapPresentationDialogViewModel : ViewModelBase
    {
        private readonly MapPresentations presentations;
        private readonly Action<MapPresentation> show;
        private MapPresentation? saved;     // The presentation without the changes, or null for a new one.

        /// <summary>
        /// Creates the view model of a dialog that shows nothing in a map, for the designer.
        /// </summary>
        public MapPresentationDialogViewModel() : this(MapPresentations.ReadFrom(new UserSettings()), presentation => { })
        {
        }

        /// <summary>
        /// Creates the view model, with the selected presentation.
        /// </summary>
        /// <param name="presentations">The presentations.</param>
        /// <param name="show">Shows a presentation in the map view.</param>
        public MapPresentationDialogViewModel(MapPresentations presentations, Action<MapPresentation> show)
        {
            this.presentations = presentations;
            this.show = show;
            presentation = saved = presentations.Selected;
            ShadeTables = ShadeTable.All.Select(shadeTable => new ShadeTableOption(shadeTable, () => Presentation.ShadeTableId, id => Change(Presentation with { ShadeTableId = id }))).ToArray();
        }

        /// <summary>Closes the dialog. The main window sets it when it has shown the dialog.</summary>
        public Action? RequestClose { get; set; }

        /// <summary>Whether the dialog takes no changes and does not close, while the print and export dialog is open.</summary>
        [ObservableProperty]
        private bool isBlocked;

        /// <summary>The presentation with the changes of the user.</summary>
        [ObservableProperty]
        private MapPresentation presentation;

        /// <summary>Whether the presentation has changes that the user has not saved. A new one is not saved.</summary>
        public bool IsChanged => Presentation != saved;

        /// <summary>
        /// Names a presentation: with a text of the view for one of the application, and with its own name for one of the user.
        /// </summary>
        /// <param name="presentation">The presentation.</param>
        public static TextReference NameOf(MapPresentation presentation)
        {
            return (presentation.Id != null) ? new TextReference("Presentation_" + presentation.Id) : TextReference.Literal(presentation.Name);
        }

        /// <summary>The title of the dialog, with the name of the presentation.</summary>
        public TextReference Title => new TextReference("MapPresentationDialog_Text", NameOf(Presentation));

        // ===== The name, which only a presentation of the user has =====

        /// <summary>Whether the presentation is one of the user, whose name the user gives.</summary>
        public bool IsOfTheUser => Presentation.Id == null;

        /// <summary>The name of a presentation of the user.</summary>
        public string Name
        {
            get => Presentation.Name ?? "";
            set {
                if (IsOfTheUser)
                    Change(Presentation with { Name = value });
            }
        }

        /// <summary>The opacity of the text that tells that another presentation has the name. The text keeps its place in the dialog.</summary>
        public double UsedNameOpacity => (IsOfTheUser && IsNameUsed(Name)) ? 1.0 : 0.0;

        // ===== The choices. A choice can take choices away from the rows below it. =====

        /// <summary>Whether the presentation is on paper.</summary>
        public bool IsPaper { get => Presentation.Medium == PresentationMedium.Paper; set => Select(value, Presentation with { Medium = PresentationMedium.Paper }); }

        /// <summary>Whether the presentation is on a display.</summary>
        public bool IsDisplay { get => Presentation.Medium == PresentationMedium.Display; set => Select(value, Presentation with { Medium = PresentationMedium.Display }); }

        /// <summary>Whether the map has its own numbers.</summary>
        public bool HasNumbersOfMap { get => Presentation.MapColors == PresentationMapColors.NumbersOfMap; set => Select(value, Presentation with { MapColors = PresentationMapColors.NumbersOfMap }); }

        /// <summary>Whether the map has the shades of the IOF colors that the user has identified in it.</summary>
        public bool HasIofColors { get => Presentation.MapColors == PresentationMapColors.IofColors; set => Select(value, Presentation with { MapColors = PresentationMapColors.IofColors }); }

        /// <summary>The shade tables, of which one gives the shades of the IOF colors.</summary>
        public IReadOnlyList<ShadeTableOption> ShadeTables { get; }

        /// <summary>Whether the colorants are red, green and blue.</summary>
        public bool IsRgb { get => Presentation.Colorants == PresentationColorants.Rgb; set => Select(value, Presentation with { Colorants = PresentationColorants.Rgb }); }

        /// <summary>Whether the colorants are the process colorants.</summary>
        public bool IsCmyk { get => Presentation.Colorants == PresentationColorants.Cmyk; set => Select(value, Presentation with { Colorants = PresentationColorants.Cmyk }); }

        /// <summary>Whether the spot colorants can be selected: those of the map print its own numbers.</summary>
        public bool CanHaveSpotColors => IsPaper && HasNumbersOfMap;

        /// <summary>Whether the colorants are the spot colorants of the map, beside the process colorants.</summary>
        public bool IsSpotColors { get => Presentation.Colorants == PresentationColorants.SpotColors; set => Select(value, Presentation with { Colorants = PresentationColorants.SpotColors }); }

        /// <summary>Whether the device makes the dots.</summary>
        public bool IsRasterizedByDevice { get => Presentation.Rasterizer == PresentationRasterizer.Device; set => Select(value, Presentation with { Rasterizer = PresentationRasterizer.Device }); }

        /// <summary>Whether NotPurplePen makes the dots.</summary>
        public bool IsRasterizedByNotPurplePen { get => Presentation.Rasterizer == PresentationRasterizer.NotPurplePen; set => Select(value, Presentation with { Rasterizer = PresentationRasterizer.NotPurplePen }); }

        /// <summary>
        /// Changes the depth reduction methods, by which NotPurplePen makes the dots, in a dialog of their own.
        /// </summary>
        [RelayCommand(CanExecute = nameof(IsRasterizedByNotPurplePen))]
        private async Task EditDepthReductionMethods()
        {
            MapPresentation edited = Presentation;
            DepthReductionMethodsDialogViewModel dialog = new DepthReductionMethodsDialogViewModel(edited.DepthReductionMethods);
            if (await Services.DialogService.ShowDialogAsync(dialog) && Presentation == edited)
                Change(edited with { DepthReductionMethods = dialog.Methods });
        }

        /// <summary>Whether the presentation has the base map.</summary>
        public bool HasBaseMap { get => Presentation.HasBaseMap; set => Change(Presentation with { HasBaseMap = value }); }

        /// <summary>Whether the presentation has the control descriptions that the courses place on the map.</summary>
        public bool HasControlDescriptions { get => Presentation.HasControlDescriptions; set => Change(Presentation with { HasControlDescriptions = value }); }

        /// <summary>Whether the parts of a course with map exchanges are on one map in an export.</summary>
        public bool HasMapExchangesOnOneMap { get => Presentation.HasMapExchangesOnOneMap; set => Change(Presentation with { HasMapExchangesOnOneMap = value }); }

        /// <summary>Whether a print area larger than the page is cropped to it, and not divided into pages.</summary>
        public bool CropsLargePrintArea { get => Presentation.CropsLargePrintArea; set => Change(Presentation with { CropsLargePrintArea = value }); }

        /// <summary>Whether a page that is wider than it is tall is turned to portrait.</summary>
        public bool TurnsWidePage { get => Presentation.TurnsWidePage; set => Change(Presentation with { TurnsWidePage = value }); }

        // Select the choice of a radio button. One that another radio button unchecks selects nothing.
        // isChecked: whether the radio button is checked.
        // changed: the presentation with the choice.
        private void Select(bool isChecked, MapPresentation changed)
        {
            if (isChecked)
                Change(changed);
        }

        // Change the presentation, and show it in the map. A choice that does not go with that of a row above it becomes the first one of its row.
        // changed: the presentation with the change.
        private void Change(MapPresentation changed)
        {
            if (changed.Medium == PresentationMedium.Display || (changed.MapColors == PresentationMapColors.IofColors && changed.Colorants == PresentationColorants.SpotColors))
                changed = changed with { Colorants = PresentationColorants.Rgb };
            if (changed.Colorants != PresentationColorants.Cmyk)
                changed = changed with { Rasterizer = PresentationRasterizer.Device };
            if (changed.Rasterizer != PresentationRasterizer.NotPurplePen)
                changed = changed with { DepthReductionMethods = DepthReductionMethods.None };
            if (changed != Presentation)
                Show(changed);
        }

        // Show a presentation in the dialog and in the map.
        private void Show(MapPresentation presentation)
        {
            Presentation = presentation;
            show(presentation);
            OnPropertyChanged(string.Empty);
            foreach (ShadeTableOption option in ShadeTables)
                option.Update();
            EditDepthReductionMethodsCommand.NotifyCanExecuteChanged();
            SaveCommand.NotifyCanExecuteChanged();
            DeleteCommand.NotifyCanExecuteChanged();
        }

        // ===== The identification of the map colors, which the main window tells =====

        /// <summary>
        /// The palette colors that the symbols of the map use, each with the answer that the user has confirmed, or null for one that is not
        /// identified.
        /// </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(MapColorCounts), nameof(ColorsOutsideCmyk), nameof(ColorsOutsideCmykOpacity))]
        private IReadOnlyList<KeyValuePair<PaletteColorKey, MapColorAnswer?>> mapColors = Array.Empty<KeyValuePair<PaletteColorKey, MapColorAnswer?>>();

        /// <summary>The command of the main window that shows the dialog Map Color Identification.</summary>
        public ICommand? IdentifyMapColorsCommand { get; set; }

        /// <summary>How many of the palette colors are IOF colors, own colors, and not identified.</summary>
        public TextReference MapColorCounts => (MapColors.Count == 0) ? new TextReference("MapPresentationDialog_noMapColors")
            : new TextReference("MapPresentationDialog_mapColorCounts", MapColors.Count(color => color.Value?.IofColor != null), MapColors.Count(color => color.Value?.IsOwnColor == true), MapColors.Count(color => color.Value == null));

        /// <summary>
        /// The IOF colors of the map and of the courses, and the own colors, whose shades the presentation does not have, as its CMYK values
        /// do not reach them.
        /// </summary>
        public TextReference ColorsOutsideCmyk => new TextReference("MapPresentationDialog_colorsOutsideCmyk", TextReference.Line(GetColorsOutsideCmyk()));

        /// <summary>The opacity of the text that tells the colors whose shades the presentation does not have. The text keeps its place in the dialog.</summary>
        public double ColorsOutsideCmykOpacity => GetColorsOutsideCmyk().Any() ? 1.0 : 0.0;

        private IEnumerable<TextReference> GetColorsOutsideCmyk()
        {
            if (!HasIofColors || !IsCmyk)
                return Enumerable.Empty<TextReference>();

            ShadeTable shadeTable = ShadeTable.Find(Presentation.ShadeTableId);
            IEnumerable<IofColor> iofColors = MapColors.Select(color => color.Value?.IofColor!).Where(iofColor => iofColor is not null).Prepend(IofColor.Purple).Distinct();
            return iofColors.Where(iofColor => !shadeTable.GetShade(iofColor).IsReachedByCmyk).Select(MapColorAnswerOption.NameOf)
                .Concat(MapColors.Where(color => color.Value?.OwnShade is System.Drawing.Color ownShade && !Shade.FromRgb(ownShade).IsReachedByCmyk).Select(color => TextReference.Literal(color.Key.Name)));
        }

        // ===== The presentations =====

        /// <summary>
        /// Goes on with the selected presentation. Its former changes are gone.
        /// </summary>
        public void OpenSelected()
        {
            saved = presentations.Selected;
            Show(saved);
        }

        /// <summary>
        /// Goes on with a new presentation of the user, a copy of the selected one, which the user can change and save.
        /// </summary>
        public void OpenCopy()
        {
            saved = null;
            string name = MiscText.NewPresentationName;
            for (int number = 2; IsNameUsed(name); ++number)
                name = MiscText.NewPresentationName + " " + number;
            Show(presentations.Selected with { Id = null, Name = name });
        }

        /// <summary>
        /// Saves the presentation, and selects it. The presets of the print and export dialog follow a new name.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanSave))]
        private void Save()
        {
            MapPresentation named = IsOfTheUser ? Presentation with { Name = Name.Trim() } : Presentation;
            presentations.Save(named, saved);
            presentations.Selected = named;
            if (saved != null && saved.Key != named.Key) {
                PrintAndExportPresets presets = PrintAndExportPresets.ReadFrom(UserSettings.Current);
                presets.RenamePresentation(saved, named);
                presets.WriteTo(UserSettings.Current);
            }
            KeepPresentations();
            OpenSelected();
        }

        private bool CanSave => IsChanged && (!IsOfTheUser || (Name.Trim().Length > 0 && !IsNameUsed(Name)));

        /// <summary>
        /// Deletes a presentation of the user and closes the dialog, or makes a presentation of the application again as the application
        /// has it, after a question. A presentation that a preset of the print and export dialog uses is not deleted.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanDelete))]
        private async Task Delete()
        {
            bool isOfTheUser = IsOfTheUser;
            IReadOnlyList<PrintAndExportPreset> presets = PrintAndExportPresets.ReadFrom(UserSettings.Current).FindPresetsOf(saved!);
            if (isOfTheUser && presets.Count > 0) {
                await Services.DialogService.ShowDialogAsync(new MessageBoxDialogViewModel {
                    Message = string.Format(MiscText.PresentationIsInPresets, saved!.Name, string.Join(", ", presets.Select(preset => preset.DisplayName))),
                    Buttons = MessageBoxButtons.Ok, DefaultButton = MessageBoxButton.Ok, Icon = MessageBoxIcon.Information,
                });
                return;
            }

            string message = isOfTheUser ? string.Format(MiscText.DeletePresentationQuestion, saved!.Name) : MiscText.RestorePresentationQuestion;
            if (await AskAsync(message, MessageBoxButtons.YesNo, MessageBoxButton.No) != MessageBoxButton.Yes)
                return;

            presentations.Delete(saved!);
            KeepPresentations();
            OpenSelected();
            if (isOfTheUser)
                RequestClose?.Invoke();
        }

        // A new presentation is not there to delete, and one of the application can be made again when the user has changed it.
        private bool CanDelete => saved != null && (IsOfTheUser || IsChanged || presentations.IsSaved(saved));

        /// <summary>
        /// Asks what to do with the changes that the user has not saved, before the dialog closes or goes on with another presentation.
        /// Changes that the user does not save go from the map view too.
        /// </summary>
        /// <returns>False if the user goes on with the changes.</returns>
        public async Task<bool> DecideOnChangesAsync()
        {
            if (!IsChanged)
                return true;

            MessageBoxButton answer = await AskAsync(MiscText.SavePresentationQuestion, MessageBoxButtons.YesNoCancel, MessageBoxButton.Yes);
            if (answer == MessageBoxButton.Yes && CanSave)
                Save();
            else if (answer == MessageBoxButton.No)
                OpenSelected();
            else
                return false;
            return true;
        }

        private static async Task<MessageBoxButton> AskAsync(string message, MessageBoxButtons buttons, MessageBoxButton defaultButton)
        {
            MessageBoxDialogViewModel question = new MessageBoxDialogViewModel { Message = message, Buttons = buttons, DefaultButton = defaultButton, Icon = MessageBoxIcon.Question };
            await Services.DialogService.ShowDialogAsync(question);
            return question.ChosenButton;
        }

        private void KeepPresentations()
        {
            presentations.WriteTo(UserSettings.Current);
            UserSettings.Current.Save();
        }

        // Does another presentation of the user have a name?
        private bool IsNameUsed(string name)
        {
            return presentations.All.Any(other => other.Id == null && other.Key != saved?.Key && string.Equals(other.Name, name.Trim(), StringComparison.CurrentCultureIgnoreCase));
        }
    }
}
