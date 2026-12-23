using System;
using PurplePen;

namespace Map_Svg.Tests
{
    // The CMYK profile that the tests give to the documents, which is that of the exports.
    internal static class TestCmykProfile
    {
        public static readonly byte[] Data = PaperColorConverter.Instance.Profile.ToArray();

        // The declaration of the profile, under the name to which icc-color() refers (COL-3).
        public static readonly string Declaration =
            "<color-profile id=\"cmyk\" name=\"cmyk\" xlink:href=\"data:application/vnd.iccprofile;base64," + Convert.ToBase64String(Data) + "\"/>";
    }
}
