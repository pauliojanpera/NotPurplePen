// FormatSettingsTabViewModel.cs
//
// The settings of the selected format in the step Format of the recipe panel.

using PurplePen.MapModel;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The settings of the formats, each of which is a question that concerns the formats that have it.
    /// </summary>
    public partial class FormatSettingsTabViewModel : PrintAndExportTabViewModel
    {
        private string imageResolutionText = "";

        /// <summary>
        /// Creates the settings of an empty panel, for the designer.
        /// </summary>
        public FormatSettingsTabViewModel() : this(new RecipePanelViewModel())
        {
        }

        /// <summary>
        /// Creates the settings.
        /// </summary>
        /// <param name="choices">The panel.</param>
        internal FormatSettingsTabViewModel(RecipePanelViewModel choices) : base(choices)
        {
            Questions = new[] {
                ImageResolutionQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.ImageResolution, () => ReferToText("resolution", Settings.ImageResolution!)),
                ImageQualityQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.ImageQuality, () => ReferToText("quality", Settings.ImageQuality!)),
                WorldFileQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.WorldFile, () => ReferToText(WorldFile ? "worldFile" : "noWorldFile")),
                SvgBitmapsQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.SvgBitmaps, Enumerable.Empty<TextReference>),
                SvgCompressionQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.SvgCompression, () => SvgIsCompressed ? TextReference.Literal(".svgz") : null),
                SvgPatternsQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.SvgPatterns, Enumerable.Empty<TextReference>),
                SvgUnionFormQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.SvgUnionForm, Enumerable.Empty<TextReference>),
                MapContentQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.MapContent, () => ReferToText(MapContent ? "mapContent" : "noMapContent")),
                MapFileVersionQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.MapFileVersion, () => TextReference.Literal(MapFileFormat?.DisplayName ?? "")),
                XmlVersionQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.XmlVersion, () => ReferToItem("CreateRouteGadget_comboBoxIofXml", XmlVersionIndex)),
                WaypointPrefixQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.WaypointPrefix, () => (WaypointPrefix.Length > 0) ? TextReference.Literal(WaypointPrefix) : ReferToText("noPrefix")),
            };
        }

        // ===== The images =====

        /// <summary>The resolution of the images.</summary>
        public RecipeQuestionViewModel ImageResolutionQuestion { get; }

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

        /// <summary>The quality of the images whose format has one.</summary>
        public RecipeQuestionViewModel ImageQualityQuestion { get; }

        /// <summary>The quality of the images, from 1 to 100.</summary>
        public decimal ImageQuality
        {
            get => Settings.ImageQuality ?? 0;
            set => ChangeChoice(ImageQuality, value, newValue => Settings.ImageQuality = (int)newValue);
        }

        /// <summary>The world file of each image, for a map with real world coordinates.</summary>
        public RecipeQuestionViewModel WorldFileQuestion { get; }

        /// <summary>Whether a world file is written beside each image.</summary>
        public bool WorldFile
        {
            get => Settings.WorldFile == true;
            set => ChangeChoice(WorldFile, value, newValue => Settings.WorldFile = newValue);
        }

        // ===== The SVG files =====

        /// <summary>The bitmaps of the map in the files.</summary>
        public RecipeQuestionViewModel SvgBitmapsQuestion { get; }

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

        /// <summary>The compression of the files.</summary>
        public RecipeQuestionViewModel SvgCompressionQuestion { get; }

        /// <summary>Whether the files are compressed.</summary>
        public bool SvgIsCompressed
        {
            get => Settings.SvgIsCompressed == true;
            set => ChangeChoice(SvgIsCompressed, value, newValue => Settings.SvgIsCompressed = newValue);
        }

        /// <summary>The area patterns and the dashes in the files.</summary>
        public RecipeQuestionViewModel SvgPatternsQuestion { get; }

        /// <summary>Whether the elements of the area patterns and the dashes are shapes of their own.</summary>
        public bool SvgPatternsAsShapes
        {
            get => Settings.SvgPatternsAsShapes == true;
            set => ChangeChoice(SvgPatternsAsShapes, value, newValue => Settings.SvgPatternsAsShapes = newValue);
        }

        /// <summary>The union form.</summary>
        public RecipeQuestionViewModel SvgUnionFormQuestion { get; }

        /// <summary>Whether the files have the union form.</summary>
        public bool SvgUnionForm
        {
            get => Settings.SvgUnionForm == true;
            set => ChangeChoice(SvgUnionForm, value, newValue => Settings.SvgUnionForm = newValue);
        }

        // ===== The SVG and PDF files =====

        /// <summary>The content of the maps in the files that draw them.</summary>
        public RecipeQuestionViewModel MapContentQuestion { get; }

        /// <summary>Whether the files carry the content of the maps that they draw.</summary>
        public bool MapContent
        {
            get => Settings.MapContent == true;
            set => ChangeChoice(MapContent, value, newValue => Settings.MapContent = newValue);
        }

        // ===== The map files =====

        /// <summary>The program and the version of the map files.</summary>
        public RecipeQuestionViewModel MapFileVersionQuestion { get; }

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

        /// <summary>The version of IOF XML.</summary>
        public RecipeQuestionViewModel XmlVersionQuestion { get; }

        /// <summary>The version of IOF XML: 0 for version 2, and 1 for version 3.</summary>
        public int XmlVersionIndex
        {
            get => (Settings.XmlVersion == 2) ? 0 : 1;
            set => ChangeIndex(XmlVersionIndex, value, newIndex => Settings.XmlVersion = newIndex + 2);
        }

        /// <summary>The names of the waypoints in a GPX file.</summary>
        public RecipeQuestionViewModel WaypointPrefixQuestion { get; }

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
            base.ShowRoute();
        }
    }
}
