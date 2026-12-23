// ExportFormatTabViewModel.cs
//
// The tab Format of the print and export dialog: the settings that belong to the format of the files.

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PurplePen.MapModel;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The tab of the format of the files: the settings of the images, the SVG files, the map files, the IOF XML files and the
    /// GPX files. The view shows the ones that the route takes.
    /// </summary>
    public partial class ExportFormatTabViewModel : PrintAndExportTabViewModel
    {
        private string imageResolutionText = "";

        /// <summary>
        /// Creates the tab of an empty dialog, for the designer.
        /// </summary>
        public ExportFormatTabViewModel() : this(new PrintAndExportDialogViewModel())
        {
        }

        /// <summary>
        /// Creates the tab.
        /// </summary>
        /// <param name="dialog">The dialog.</param>
        internal ExportFormatTabViewModel(PrintAndExportDialogViewModel dialog) : base(dialog, "formatTab")
        {
            // The formats and the resolutions are the ones of the dialogs of the images and of the map files.
            ImageFormats = new CreateImageFilesDialogViewModel().AvailableFileFormats.Where(option => option.Kind != BitmapCreationSettings.BitmapKind.Tiff).ToArray();
            ImageResolutions = new CreateImageFilesDialogViewModel().DpiOptions;
            MapDisplay? mapDisplay = dialog.Controller?.MapDisplay;
            MapFileFormats = new CreateOcadFilesDialogViewModel {
                RestrictToFormat = (mapDisplay?.MapType == MapType.OCAD) ? mapDisplay.MapVersion.kind : MapFileFormatKind.None,
            }.AvailableFileFormats;
        }

        /// <inheritdoc/>
        public override bool HasChoices => HasImageChoices || HasWorldFileChoice || HasSvgChoices || HasMapContentChoice || HasMapFileChoices || HasXmlChoices || HasGpxChoices;

        // ===== The images =====

        /// <summary>Whether the route writes images.</summary>
        public bool HasImageChoices => Settings.ImageFormat != null;

        /// <summary>The formats of the images.</summary>
        public IReadOnlyList<BitmapKindOption> ImageFormats { get; }

        /// <summary>The format of the images.</summary>
        public BitmapKindOption? ImageFormat
        {
            get => ImageFormats.FirstOrDefault(option => option.Kind == Settings.ImageFormat);
            set {
                if (value != null)
                    ChangeChoice(ImageFormat, value, newValue => Settings.ImageFormat = newValue!.Kind);
                OnPropertyChanged(nameof(IsImageQualityEnabled));
            }
        }

        /// <summary>Some resolutions, in pixels to an inch.</summary>
        public IReadOnlyList<string> ImageResolutions { get; }

        /// <summary>The resolution of the images as the user writes it. A text that is no resolution gives the default one.</summary>
        public string ImageResolutionText
        {
            get => imageResolutionText;
            set => ChangeChoice(imageResolutionText, value ?? "", newValue => {
                imageResolutionText = newValue;
                bool isResolution = float.TryParse(newValue, NumberStyles.Float, CultureInfo.CurrentCulture, out float resolution) && resolution > 0;
                Settings.ImageResolution = isResolution ? resolution : Dialog.CreateDefaultSettings().ImageResolution;
            });
        }

        /// <summary>Whether the format of the images has a quality.</summary>
        public bool IsImageQualityEnabled => Settings.ImageFormat == BitmapCreationSettings.BitmapKind.Jpeg;

        /// <summary>The quality of the images, from 1 to 100.</summary>
        public decimal ImageQuality
        {
            get => Settings.ImageQuality ?? 0;
            set => ChangeChoice(ImageQuality, value, newValue => Settings.ImageQuality = (int)newValue);
        }

        /// <summary>Whether the route can write a world file beside each image. The map needs real world coordinates for it.</summary>
        public bool HasWorldFileChoice => Settings.WorldFile != null && Dialog.Controller?.BitmapFilesCanCreateWorldFile() == true;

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
        public IReadOnlyList<FileFormatOption> MapFileFormats { get; }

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
            base.ShowRoute();
        }

        /// <inheritdoc/>
        protected override IEnumerable<TextReference> DescribeChoices()
        {
            if (HasImageChoices) {
                yield return TextReference.Literal(ImageFormat!.DisplayName);
                yield return ReferToText("resolution", Settings.ImageResolution!);
            }
            if (HasWorldFileChoice)
                yield return ReferToText(WorldFile ? "worldFile" : "noWorldFile");
            if (HasSvgChoices)
                yield return TextReference.Literal(SvgIsCompressed ? ".svgz" : ".svg");
            if (HasMapContentChoice)
                yield return ReferToText(MapContent ? "mapContent" : "noMapContent");
            if (HasMapFileChoices)
                yield return TextReference.Literal(MapFileFormat?.DisplayName ?? "");
            if (HasXmlChoices)
                yield return ReferToItem("CreateRouteGadget_comboBoxIofXml", XmlVersionIndex);
            if (HasGpxChoices)
                yield return (WaypointPrefix.Length > 0) ? TextReference.Literal(WaypointPrefix) : ReferToText("noPrefix");
        }
    }
}
