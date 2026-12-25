using System.Text.Json.Serialization;

namespace PurplePen
{
    using PurplePen.MapModel;

    // The surface on which a presentation is seen. It selects the conversion of the CMYK values of the map.
    public enum PresentationMedium { Paper, Display }

    // Where the colors of the map in a presentation come from: the own numbers of the map, or the IOF colors that the user has
    // identified in it (MapColorIdentification), whose shades a shade table gives.
    public enum PresentationMapColors { NumbersOfMap, IofColors }

    // The colorants of a presentation. RGB is for a display, or for a device that takes only RGB.
    public enum PresentationColorants { Rgb, Cmyk, SpotColors }

    // Who makes the dots of a presentation: the device that shows or prints it, or NotPurplePen with the depth reduction methods, for
    // the target device of the settings.
    public enum PresentationRasterizer { Device, NotPurplePen }

    // A presentation: a way to present the map, which the map view shows and an export makes. It is the look of a recipe or of the default
    // view. It has all that shows in the map, and nothing else. It does not change after it is made, and two are equal when they present
    // the map in the same way.
    public sealed record MapPresentation
    {
        // The looks of the default view and of the preset recipes.
        public static readonly MapPresentation Display = new MapPresentation { Medium = PresentationMedium.Display, Colorants = PresentationColorants.Rgb };
        public static readonly MapPresentation PlatePrinting = new MapPresentation { Colorants = PresentationColorants.SpotColors };
        public static readonly MapPresentation ProcessTones = new MapPresentation { Colorants = PresentationColorants.Cmyk };
        public static readonly MapPresentation ScreenedLaserPrinting = new MapPresentation {
            Colorants = PresentationColorants.Cmyk, Rasterizer = PresentationRasterizer.NotPurplePen
        };

        public PresentationMedium Medium { get; init; }
        public PresentationMapColors MapColors { get; init; }

        // The identifier of the shade table of the IOF colors (ShadeTable.Id). The own numbers of the map do not take it.
        public string ShadeTableId { get; init; } = ShadeTable.All[0].Id;

        // Does the presentation change with the answers of the user for the palette colors of the map? The answers give a palette color its
        // shade, and the depth reduction methods of its IOF color. Without the base map, the presentation shows only the colors of the
        // courses, which are known.
        [JsonIgnore]
        public bool UsesMapColorAnswers {
            get { return HasBaseMap && (MapColors == PresentationMapColors.IofColors || DepthReductionMethods.MethodsOfIofColors.Count > 0); }
        }

        // Does the presentation need an answer for each palette color of the map? The shades need it. The methods do not, as a palette color
        // that is not identified has the method of its use.
        [JsonIgnore]
        public bool NeedsMapColorAnswers {
            get { return UsesMapColorAnswers && MapColors == PresentationMapColors.IofColors; }
        }

        public PresentationColorants Colorants { get; init; }
        public PresentationRasterizer Rasterizer { get; init; }

        // The methods by which NotPurplePen makes the dots, the same for all the maps. A presentation whose dots the device makes has
        // none.
        public DepthReductionMethods DepthReductionMethods { get; init; } = DepthReductionMethods.None;

        // The content: the base map, and the control descriptions that the courses place on the map.
        public bool HasBaseMap { get; init; } = true;
        public bool HasControlDescriptions { get; init; } = true;

        // Tell why there is no such combination of choices, or null when there is. A display shows RGB, the shades have RGB and CMYK values,
        // and NotPurplePen makes the dots of the process colorants only.
        public string DescribeObstacle()
        {
            if (Medium == PresentationMedium.Display && Colorants != PresentationColorants.Rgb)
                return MiscText.DisplayHasOnlyRgb;
            if (MapColors == PresentationMapColors.IofColors && Colorants == PresentationColorants.SpotColors)
                return MiscText.IofColorsHaveNoSpotColors;
            if (Rasterizer == PresentationRasterizer.NotPurplePen && Colorants != PresentationColorants.Cmyk)
                return MiscText.NotPurplePenRasterizesOnlyCmyk;
            return null;
        }

        // Is there such a presentation? The depth reduction methods are for the dots that NotPurplePen makes.
        [JsonIgnore]
        public bool IsPossible {
            get {
                return DescribeObstacle() == null && (Rasterizer == PresentationRasterizer.NotPurplePen || DepthReductionMethods.IsEmpty)
                       && ShadeTable.Find(ShadeTableId) != null;
            }
        }
    }
}
