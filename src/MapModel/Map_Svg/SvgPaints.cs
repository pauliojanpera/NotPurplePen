using System;
using System.Drawing;
using System.Text;
using PurplePen.Graphics2D;

namespace PurplePen.MapModel
{
    // Writes the declarations that paint a fill or a stroke with a color (COL-1 to COL-6). The sRGB value is the color in
    // which a display shows the color (PaintColor.ToDisplayColor). Under the CMYK color model a CMYK value is declared a
    // second time, as the same sRGB followed by icc-color() with the map's CMYK values: a browser, which rejects that
    // declaration, keeps the first, and a print tool reads the second.
    public sealed class SvgPaints
    {
        // The name of the CMYK profile that icc-color() refers to, which is also the id of its declaration: the
        // document declares it once, with an ICC profile behind it, since Inkscape shows a color's CMYK values only
        // through a profile that has an id and a CMYK ICC profile (COL-3, F-6).
        public const string CmykProfileName = "cmyk";

        // Converts colors to sRGB.
        private readonly IColorConverter colorConverter;

        // The ICC profile of the CMYK values of the colors, as under the CMYK color model, or null when colors carry none.
        private readonly byte[] cmykProfile;

        // Whether a declaration has referred to the CMYK profile, which the document then declares.
        public bool RefersToCmykProfile { get; private set; }

        // Whether colors carry their CMYK values, as under the CMYK color model; the profile's id is then the document's
        // to give, and no other id takes it (L-5).
        public bool DeclaresCmykColors
        {
            get { return cmykProfile != null; }
        }

        // The CMYK profile as a data URI, which stands behind the name, when colors carry their CMYK values.
        public string CmykProfileHref
        {
            get { return "data:application/vnd.iccprofile;base64," + Convert.ToBase64String(cmykProfile); }
        }

        // Create the paints of a document.
        // colorConverter: converts colors to sRGB.
        // cmykProfile: the ICC profile of the CMYK values that colors carry, or null for colors without them.
        public SvgPaints(IColorConverter colorConverter, byte[] cmykProfile)
        {
            this.colorConverter = colorConverter;
            this.cmykProfile = cmykProfile;
        }

        // The declarations that paint a property with a color, such as "fill:#f00;fill:#f00 icc-color(cmyk,0,1,1,0)",
        // followed by its opacity when the color is not opaque (COL-5).
        // property: "fill" or "stroke".
        // color: the color.
        public string Paint(string property, PaintColor color)
        {
            string rgb = FormatRgb(color.ToDisplayColor(colorConverter));
            StringBuilder declarations = new StringBuilder();
            declarations.Append(property).Append(':').Append(rgb);
            if (DeclaresCmykColors && color is CmykColor cmykColor) {
                declarations.Append(';').Append(property).Append(':').Append(rgb).Append(" icc-color(").Append(CmykProfileName);
                foreach (float component in new float[] { cmykColor.Cyan, cmykColor.Magenta, cmykColor.Yellow, cmykColor.Black })
                    declarations.Append(',').Append(SvgNumbers.FormatShortest(component));
                declarations.Append(')');
                RefersToCmykProfile = true;
            }
            if (color.Alpha < 1)
                declarations.Append(';').Append(property).Append("-opacity:").Append(SvgNumbers.FormatShortest(color.Alpha));
            return declarations.ToString();
        }

        // Write an sRGB color in hex, with three digits when that is exact (COL-6).
        // color: the color; its alpha is written apart.
        public static string FormatRgb(Color color)
        {
            const string hexDigits = "0123456789abcdef";
            byte[] channels = { color.R, color.G, color.B };
            bool everyChannelRepeatsItsDigit = true;
            foreach (byte channel in channels) {
                if (channel >> 4 != (channel & 15))
                    everyChannelRepeatsItsDigit = false;
            }

            StringBuilder text = new StringBuilder("#");
            foreach (byte channel in channels) {
                text.Append(hexDigits[channel >> 4]);
                if (!everyChannelRepeatsItsDigit)
                    text.Append(hexDigits[channel & 15]);
            }
            return text.ToString();
        }
    }
}
