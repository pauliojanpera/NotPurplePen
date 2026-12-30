// PrintFormatTabViewModel.cs
//
// The choices of the step Format of the recipe panel: the formats of the content at the destination, and the settings of the selected one.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PurplePen.MapModel;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// Formats that the view shows one below the other.
    /// </summary>
    /// <param name="Title">What the formats have in common, or null when all the formats are in one group.</param>
    /// <param name="Description">What it means, or null.</param>
    /// <param name="Options">The formats.</param>
    public sealed record PrintFormatGroup(TextReference? Title, TextReference? Description, IReadOnlyList<PrintAndExportOption> Options);

    /// <summary>
    /// The formats, of which those of pages are apart from those of images. The view shows the settings that the selected format has.
    /// </summary>
    public partial class PrintFormatTabViewModel : PrintAndExportTabViewModel
    {
        private (PrintContent, PrintDestination)? shownContentAndDestination;      // Those whose formats the groups have.
        private string imageResolutionText = "";

        /// <summary>
        /// Creates the choices of an empty panel, for the designer.
        /// </summary>
        public PrintFormatTabViewModel() : this(new RecipePanelViewModel())
        {
        }

        /// <summary>
        /// Creates the choices.
        /// </summary>
        /// <param name="choices">The panel.</param>
        internal PrintFormatTabViewModel(RecipePanelViewModel choices) : base(choices)
        {
        }

        /// <inheritdoc/>
        internal override RecipeStep Step => RecipeStep.Format;

        // ===== The formats =====

        /// <summary>The formats of the content at the destination.</summary>
        public IReadOnlyList<PrintFormatGroup> Groups { get; private set; } = Array.Empty<PrintFormatGroup>();

        // Creates the groups of the formats. When there is one group, each format tells what it is.
        private PrintFormatGroup[] CreateGroups()
        {
            ILookup<bool, PrintRoute> routes = Choices.FindRoutes().Where(route => route.Destination == Choices.Route.Destination).ToLookup(route => route.Template.MakesImages);
            return routes.Select(group => (routes.Count == 1) ? new PrintFormatGroup(null, null, CreateOptions(group, isDescribed: true))
                : new PrintFormatGroup(ReferToText(group.Key ? "asImages" : "asPages"), ReferToText(group.Key ? "asImages_Description" : "asPages_Description"), CreateOptions(group, isDescribed: false))).ToArray();
        }

        private IReadOnlyList<PrintAndExportOption> CreateOptions(IEnumerable<PrintRoute> routes, bool isDescribed)
        {
            return PrintAndExportOption.List(routes.Select(route => Choices.CreateOption(RecipeStep.Format, route.Format, RecipeNames.OfFormat(route.Format), () => isDescribed ? RecipeNames.DescribeFormat(route.Format) : null)));
        }

        /// <summary>Whether the selected format has settings.</summary>
        public bool HasSettings => !Choices.IsUntouched(RecipeStep.Format) && (HasImageChoices || HasWorldFileChoice || HasSvgChoices || HasMapContentChoice || HasMapFileChoices || HasXmlChoices || HasGpxChoices);

        // ===== The images =====

        /// <summary>Whether the route draws images whose resolution the user selects.</summary>
        public bool HasImageChoices => Settings.ImageResolution != null;

        /// <summary>Some resolutions, in pixels to an inch.</summary>
        public IReadOnlyList<string> ImageResolutions { get; } = new[] { "100", "150", "200", "300", "400", "500", "600" };

        /// <summary>The resolution of the images as the user writes it. A text that is no resolution gives the default one.</summary>
        public string ImageResolutionText
        {
            get => imageResolutionText;
            set => ChangeChoice(imageResolutionText, value ?? "", newValue => {
                imageResolutionText = newValue;
                bool isResolution = float.TryParse(newValue, NumberStyles.Float, CultureInfo.CurrentCulture, out float resolution) && resolution > 0;
                Settings.ImageResolution = isResolution ? resolution : Choices.CreateDefaultSettings().ImageResolution;
            });
        }

        /// <summary>Whether the format of the images has a quality.</summary>
        public bool HasImageQualityChoice => Settings.ImageQuality != null;

        /// <summary>The quality of the images, from 1 to 100.</summary>
        public decimal ImageQuality
        {
            get => Settings.ImageQuality ?? 0;
            set => ChangeChoice(ImageQuality, value, newValue => Settings.ImageQuality = (int)newValue);
        }

        /// <summary>Whether the route can write a world file beside each image.</summary>
        public bool HasWorldFileChoice => Settings.WorldFile != null;

        /// <summary>Whether a world file is written beside each image.</summary>
        public bool WorldFile
        {
            get => Settings.WorldFile == true;
            set => ChangeChoice(WorldFile, value, newValue => Settings.WorldFile = newValue);
        }

        // ===== The SVG files =====

        /// <summary>Whether the route writes SVG files.</summary>
        public bool HasSvgChoices => Settings.SvgBitmaps != null;

        /// <summary>How the bitmaps of the map reach the files, an index of SvgBitmapHandling.</summary>
        public int SvgBitmapsIndex
        {
            get => (int)(Settings.SvgBitmaps ?? default);
            set => ChangeIndex(SvgBitmapsIndex, value, newIndex => Settings.SvgBitmaps = (SvgBitmapHandling)newIndex);
        }

        /// <summary>The quality of the bitmaps whose own format is JPEG, from 1 to 100.</summary>
        public decimal SvgJpegQuality
        {
            get => Settings.SvgJpegQuality ?? 0;
            set => ChangeChoice(SvgJpegQuality, value, newValue => Settings.SvgJpegQuality = (int)newValue);
        }

        /// <summary>Whether the files are compressed.</summary>
        public bool SvgIsCompressed
        {
            get => Settings.SvgIsCompressed == true;
            set => ChangeChoice(SvgIsCompressed, value, newValue => Settings.SvgIsCompressed = newValue);
        }

        /// <summary>Whether the elements of the area patterns and the dashes are shapes of their own.</summary>
        public bool SvgPatternsAsShapes
        {
            get => Settings.SvgPatternsAsShapes == true;
            set => ChangeChoice(SvgPatternsAsShapes, value, newValue => Settings.SvgPatternsAsShapes = newValue);
        }

        /// <summary>Whether the files have the union form.</summary>
        public bool SvgUnionForm
        {
            get => Settings.SvgUnionForm == true;
            set => ChangeChoice(SvgUnionForm, value, newValue => Settings.SvgUnionForm = newValue);
        }

        // ===== The SVG and PDF files =====

        /// <summary>Whether the files of the route can carry the content of the maps that they draw.</summary>
        public bool HasMapContentChoice => Settings.MapContent != null;

        /// <summary>Whether the files carry the content of the maps that they draw.</summary>
        public bool MapContent
        {
            get => Settings.MapContent == true;
            set => ChangeChoice(MapContent, value, newValue => Settings.MapContent = newValue);
        }

        // ===== The map files =====

        /// <summary>Whether the route writes map files.</summary>
        public bool HasMapFileChoices => Settings.MapFileFormat != null;

        /// <summary>The formats of the map files, of the program of the map of the event.</summary>
        public IReadOnlyList<FileFormatOption> MapFileFormats { get; private set; } = FileFormatOption.CreateAll(MapFileFormatKind.None);

        /// <summary>The format of the map files.</summary>
        public FileFormatOption? MapFileFormat
        {
            get => MapFileFormats.FirstOrDefault(option => option.Format.Equals(Settings.MapFileFormat));
            set {
                if (value != null)
                    ChangeChoice(MapFileFormat, value, newValue => Settings.MapFileFormat = newValue!.Format);
            }
        }

        // ===== The other data files =====

        /// <summary>Whether the route writes IOF XML.</summary>
        public bool HasXmlChoices => Settings.XmlVersion != null;

        /// <summary>The version of IOF XML: 0 for version 2, and 1 for version 3.</summary>
        public int XmlVersionIndex
        {
            get => (Settings.XmlVersion == 2) ? 0 : 1;
            set => ChangeIndex(XmlVersionIndex, value, newIndex => Settings.XmlVersion = newIndex + 2);
        }

        /// <summary>Whether the route writes GPX.</summary>
        public bool HasGpxChoices => Settings.WaypointPrefix != null;

        /// <summary>The text before the codes of the controls in the names of the waypoints.</summary>
        public string WaypointPrefix
        {
            get => Settings.WaypointPrefix ?? "";
            set => ChangeChoice(WaypointPrefix, value ?? "", newValue => Settings.WaypointPrefix = newValue);
        }

        /// <inheritdoc/>
        internal override void ShowRoute()
        {
            imageResolutionText = Settings.ImageResolution?.ToString(CultureInfo.CurrentCulture) ?? "";
            MapDisplay? mapDisplay = Choices.Controller?.MapDisplay;
            IReadOnlyList<FileFormatOption> formats = FileFormatOption.CreateAll((mapDisplay?.MapType == MapType.OCAD) ? mapDisplay.MapVersion.kind : MapFileFormatKind.None);
            if (!formats.SequenceEqual(MapFileFormats))
                MapFileFormats = formats;

            (PrintContent, PrintDestination) contentAndDestination = (Template.Content, Choices.Route.Destination);
            if (shownContentAndDestination != contentAndDestination) {
                shownContentAndDestination = contentAndDestination;
                Groups = CreateGroups();
            }
            foreach (PrintAndExportOption format in Groups.SelectMany(group => group.Options))
                format.Refresh();
            base.ShowRoute();
        }

        /// <inheritdoc/>
        protected override IEnumerable<TextReference> DescribeChoices()
        {
            yield return HasMapFileChoices ? TextReference.Literal(MapFileFormat?.DisplayName ?? "") : RecipeNames.OfFormat(Template.Format);
            if (HasImageChoices)
                yield return ReferToText("resolution", Settings.ImageResolution!);
            if (HasImageQualityChoice)
                yield return ReferToText("quality", Settings.ImageQuality!);
            if (HasWorldFileChoice)
                yield return ReferToText(WorldFile ? "worldFile" : "noWorldFile");
            if (HasSvgChoices && SvgIsCompressed)
                yield return TextReference.Literal(".svgz");
            if (HasMapContentChoice)
                yield return ReferToText(MapContent ? "mapContent" : "noMapContent");
            if (HasXmlChoices)
                yield return ReferToItem("CreateRouteGadget_comboBoxIofXml", XmlVersionIndex);
            if (HasGpxChoices)
                yield return (WaypointPrefix.Length > 0) ? TextReference.Literal(WaypointPrefix) : ReferToText("noPrefix");
        }
    }
}
