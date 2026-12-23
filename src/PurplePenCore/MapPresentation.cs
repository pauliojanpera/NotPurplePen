using System.Drawing;
using System.Text.Json.Serialization;

namespace PurplePen
{
    using PurplePen.MapModel;

    // The surface on which an end product is seen. It selects the conversion of the CMYK values of the map.
    public enum PresentationMedium { Paper, Display }

    // Where the colors of the map in an end product come from: the own numbers of the map, or the IOF colors that the user has
    // identified in it (MapColorIdentification), whose shades a shade table gives.
    public enum PresentationMapColors { NumbersOfMap, IofColors }

    // The colorants of an end product. RGB is for a display, or for a device that takes only RGB.
    public enum PresentationColorants { Rgb, Cmyk, SpotColors }

    // Who makes the dots of an end product: the device that shows or prints it, or NotPurplePen with the depth reduction methods, for
    // the target device of the settings.
    public enum PresentationRasterizer { Device, NotPurplePen }

    // An end product: a named way to present the map, which the map view shows and an export makes. It has all that shows in the
    // map, and nothing else. It does not change after it is made, and two are equal when they present the map in the same way under
    // the same name.
    public sealed record MapPresentation : ISavedItem
    {
        // The end products of the application. The names are texts of the user interface.
        public static readonly MapPresentation Display = new MapPresentation {
            Id = "display", Medium = PresentationMedium.Display, Colorants = PresentationColorants.Rgb
        };
        public static readonly MapPresentation PlatePrinting = new MapPresentation {
            Id = "plate-printing", Colorants = PresentationColorants.SpotColors
        };
        public static readonly MapPresentation ScreenedLaserPrinting = new MapPresentation {
            Id = "screened-laser-printing", Colorants = PresentationColorants.Cmyk, Rasterizer = PresentationRasterizer.NotPurplePen
        };
        public static readonly MapPresentation PublishedImage = new MapPresentation {
            Id = "published-image", Colorants = PresentationColorants.SpotColors, TurnsWidePage = true
        };
        public static readonly MapPresentation PublishedPdf = new MapPresentation {
            Id = "published-pdf", Colorants = PresentationColorants.Cmyk
        };

        // The identifier of an end product of the application, or null for one of the user.
        public string Id { get; init; }

        // The name of an end product of the user, or null for one of the application.
        public string Name { get; init; }

        public PresentationMedium Medium { get; init; }
        public PresentationMapColors MapColors { get; init; }

        // The identifier of the shade table of the IOF colors (ShadeTable.Id). The own numbers of the map do not take it, and the
        // printing inks of the IOF have the shades of the table PMS.
        public string ShadeTableId { get; init; } = ShadeTable.All[0].Id;

        // Does the end product change with the answers of the user for the palette colors of the map? The answers give a palette color its
        // shade, and the depth reduction methods of its IOF color. Without the base map, the end product shows only the colors of the
        // courses, which are known.
        [JsonIgnore]
        public bool UsesMapColorAnswers {
            get { return HasBaseMap && (MapColors == PresentationMapColors.IofColors || DepthReductionMethods.MethodsOfIofColors.Count > 0); }
        }

        // Does the end product need an answer for each palette color of the map? The shades need it. The methods do not, as a palette color
        // that is not identified has the method of its use.
        [JsonIgnore]
        public bool NeedsMapColorAnswers {
            get { return UsesMapColorAnswers && MapColors == PresentationMapColors.IofColors; }
        }

        public PresentationColorants Colorants { get; init; }

        // Is the end product printed with the printing inks of the IOF: are its IOF colors in spot colors?
        [JsonIgnore]
        public bool HasIofPrintingInks {
            get { return MapColors == PresentationMapColors.IofColors && Colorants == PresentationColorants.SpotColors; }
        }

        public PresentationRasterizer Rasterizer { get; init; }

        // The methods by which NotPurplePen makes the dots, the same for all the maps. An end product whose dots the device makes has
        // none.
        public DepthReductionMethods DepthReductionMethods { get; init; } = DepthReductionMethods.None;

        // The content: the base map, and the control descriptions that the courses place on the map.
        public bool HasBaseMap { get; init; } = true;
        public bool HasControlDescriptions { get; init; } = true;

        // Are the parts of a course with map exchanges on one map in an export? The map view shows the part that the user selects.
        public bool HasMapExchangesOnOneMap { get; init; }

        // The page: whether a print area larger than the page is cropped to it, or divided into pages, and whether a page that is
        // wider than it is tall is turned to portrait.
        public bool CropsLargePrintArea { get; init; } = true;
        public bool TurnsWidePage { get; init; }

        // Is a page turned a quarter turn clockwise to portrait?
        // page: the page.
        public bool IsTurned(RectangleF page)
        {
            return TurnsWidePage && page.Width > page.Height;
        }

        [JsonIgnore]
        public string Key {
            get { return (Id != null) ? "application:" + Id : "user:" + Name; }
        }

        // The name, or the identifier, of the end product that has a key.
        // key: the key, or null.
        public static string NameOfKey(string key)
        {
            return key?.Substring(key.IndexOf(':') + 1) ?? "";
        }

        // Is there such a combination? A display shows RGB, the printing inks of the IOF are PMS colors, NotPurplePen makes the dots of
        // the process colorants only, and the methods are for the dots that it makes.
        [JsonIgnore]
        public bool IsPossible {
            get {
                return (Medium == PresentationMedium.Paper || Colorants == PresentationColorants.Rgb)
                       && (!HasIofPrintingInks || ShadeTableId == ShadeTable.Pms.Id)
                       && ((Rasterizer == PresentationRasterizer.Device) ? DepthReductionMethods.IsEmpty : Colorants == PresentationColorants.Cmyk)
                       && ShadeTable.Find(ShadeTableId) != null;
            }
        }

        public bool IsComplete()
        {
            return (Id == null) != (Name == null) && DepthReductionMethods != null && IsPossible;
        }
    }
}
