// RecipeOptionsStepViewModel.cs
//
// The steps of the look of a recipe that have one value: the medium, the map colors, the colorants and the rasterizing.

using CommunityToolkit.Mvvm.Input;
using PurplePen.MapModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// A step whose value the user selects among a few. A value that the recipe cannot have shows with the reason.
    /// </summary>
    public class RecipeOptionsStepViewModel : RecipeStepViewModel
    {
        /// <summary>
        /// Creates the step.
        /// </summary>
        /// <param name="panel">The panel.</param>
        /// <param name="step">The step.</param>
        /// <param name="values">The values, in the order in which the user sees them.</param>
        /// <param name="describedValues">The values that have a description.</param>
        internal RecipeOptionsStepViewModel(RecipePanelViewModel panel, RecipeStep step, Array values, params object[] describedValues) : base(panel, step)
        {
            Options = values.Cast<object>().Select(value => new PrintAndExportOption(
                RecipeNames.Of(value), describedValues.Contains(value) ? RecipeNames.Of(value + "_Description") : null, () => !IsUntouched && Equals(Recipe.GetValue(Step), value),
                () => Choose(Recipe.WithValue(Step, value)), () => Panel.DescribeObstacle(Step, value))).ToArray();
        }

        /// <summary>The values.</summary>
        public IReadOnlyList<PrintAndExportOption> Options { get; }

        /// <summary>The name of the group of the options, which exclude each other.</summary>
        public string GroupName => "RecipeStep" + Step;

        /// <summary>What the user should know of the selected value, or null.</summary>
        public virtual TextReference? Remark => null;

        /// <inheritdoc/>
        protected override IEnumerable<TextReference> DescribeValues()
        {
            yield return RecipeNames.Of(Recipe.GetValue(Step));
        }

        /// <inheritdoc/>
        internal override void Refresh()
        {
            base.Refresh();
            foreach (PrintAndExportOption option in Options)
                option.Refresh();
            OnPropertyChanged(nameof(Remark));
        }
    }

    /// <summary>
    /// The colorants. With IOF colors in CMYK, the step tells the colors whose shades CMYK does not reach.
    /// </summary>
    public sealed class RecipeColorantsStepViewModel : RecipeOptionsStepViewModel
    {
        /// <summary>
        /// Creates the step.
        /// </summary>
        /// <param name="panel">The panel.</param>
        internal RecipeColorantsStepViewModel(RecipePanelViewModel panel)
            : base(panel, RecipeStep.Colorants, Enum.GetValues<PresentationColorants>(), PresentationColorants.SpotColors)
        {
        }

        /// <inheritdoc/>
        public override TextReference? Remark
        {
            get {
                TextReference[] colors = FindColorsOutsideCmyk().ToArray();
                return (colors.Length > 0) ? RecipeNames.Of("colorsOutsideCmyk", TextReference.Line(colors)) : null;
            }
        }

        // The IOF colors of the map and of the courses, and the own colors, whose shades the recipe does not have, as its CMYK values do not
        // reach them.
        private IEnumerable<TextReference> FindColorsOutsideCmyk()
        {
            MapPresentation look = Recipe.Look;
            if (look.MapColors != PresentationMapColors.IofColors || look.Colorants != PresentationColorants.Cmyk)
                return Enumerable.Empty<TextReference>();

            ShadeTable shadeTable = ShadeTable.Find(look.ShadeTableId);
            IEnumerable<IofColor> iofColors = Panel.MapColors.Select(color => color.Value?.IofColor!).Where(iofColor => iofColor is not null).Prepend(IofColor.Purple).Distinct();
            return iofColors.Where(iofColor => !shadeTable.GetShade(iofColor).IsReachedByCmyk).Select(MapColorAnswerOption.NameOf)
                .Concat(Panel.MapColors.Where(color => color.Value?.OwnShade is System.Drawing.Color ownShade && !Shade.FromRgb(ownShade).IsReachedByCmyk).Select(color => TextReference.Literal(color.Key.Name)));
        }
    }

    /// <summary>
    /// The map colors: the own numbers of the map, or the IOF colors in the shades of a shade table, with how the palette colors of the map
    /// are identified.
    /// </summary>
    public sealed partial class RecipeMapColorsStepViewModel : RecipeOptionsStepViewModel
    {
        /// <summary>
        /// Creates the step.
        /// </summary>
        /// <param name="panel">The panel.</param>
        internal RecipeMapColorsStepViewModel(RecipePanelViewModel panel) : base(panel, RecipeStep.MapColors, Enum.GetValues<PresentationMapColors>())
        {
            ShadeTables = ShadeTable.All.Select(shadeTable => new PrintAndExportOption(
                RecipeNames.OfShadeTable(shadeTable.Id), null, () => Recipe.Look.ShadeTableId == shadeTable.Id,
                () => Choose(Recipe with { Look = Recipe.Look with { ShadeTableId = shadeTable.Id } }))).ToArray();
        }

        /// <summary>The shade tables, of which one gives the shades of the IOF colors.</summary>
        public IReadOnlyList<PrintAndExportOption> ShadeTables { get; }

        /// <summary>Whether the map has the shades of the IOF colors that the user has identified in it.</summary>
        public bool HasIofColors => !IsUntouched && Recipe.Look.MapColors == PresentationMapColors.IofColors;

        /// <summary>Whether the look uses the answers of the user about the palette colors of the map: for the shades, or for the depth reduction methods of IOF colors.</summary>
        public bool UsesIdentification => HasIofColors || Recipe.Look.UsesMapColorAnswers;

        /// <summary>How many of the palette colors of the map are IOF colors, own colors, and not identified.</summary>
        public TextReference MapColorCounts
        {
            get {
                IReadOnlyList<KeyValuePair<PaletteColorKey, MapColorAnswer?>> colors = Panel.MapColors;
                return (colors.Count == 0) ? RecipeNames.Of("noMapColors")
                    : RecipeNames.Of("mapColorCounts", colors.Count(color => color.Value?.IofColor != null), colors.Count(color => color.Value?.IsOwnColor == true), colors.Count(color => color.Value == null));
            }
        }

        /// <summary>
        /// Lets the user identify the palette colors of the map.
        /// </summary>
        [RelayCommand]
        private async Task IdentifyMapColors()
        {
            await Panel.IdentifyMapColorsAsync();
        }

        /// <inheritdoc/>
        protected override IEnumerable<TextReference> DescribeValues()
        {
            return RecipeNames.DescribeMapColors(Recipe.Look);
        }

        /// <inheritdoc/>
        internal override void Refresh()
        {
            base.Refresh();
            foreach (PrintAndExportOption shadeTable in ShadeTables)
                shadeTable.Refresh();
            OnPropertyChanged(nameof(HasIofColors));
            OnPropertyChanged(nameof(UsesIdentification));
            OnPropertyChanged(nameof(MapColorCounts));
        }
    }
}
