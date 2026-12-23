using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;

namespace PurplePen.MapModel
{
    // The name and the OCAD id of a palette color, by which an event refers to it, as the map is a file of its own.
    public readonly struct PaletteColorKey : IEquatable<PaletteColorKey>
    {
        public readonly string Name;        // The name, empty for a palette color without a name.
        public readonly short OcadId;

        public PaletteColorKey(string name, short ocadId)
        {
            Name = name ?? "";
            OcadId = ocadId;
        }

        // The key of a palette color.
        public static PaletteColorKey Of(SymColor color)
        {
            return new PaletteColorKey(color.Name, color.OcadId);
        }

        public bool Equals(PaletteColorKey other)
        {
            return OcadId == other.OcadId && string.Equals(Name, other.Name, StringComparison.Ordinal);
        }

        public override bool Equals(object obj)
        {
            return obj is PaletteColorKey && Equals((PaletteColorKey)obj);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Name, OcadId);
        }

        public override string ToString()
        {
            return string.Format("{0} ({1})", Name, OcadId);
        }
    }

    // The answer to the question which IOF color a palette color is: an IOF color, or an own color, which is no IOF color,
    // for example a color of a logo. An own color can have a shade, which the user knows for example from the guide of the logo.
    public sealed class MapColorAnswer : IEquatable<MapColorAnswer>
    {
        public static readonly MapColorAnswer OwnColor = new MapColorAnswer();

        private MapColorAnswer()
        {
        }

        // Make the answer that a palette color is an IOF color.
        // iofColor: the IOF color.
        public MapColorAnswer(IofColor iofColor)
        {
            IofColor = iofColor ?? throw new ArgumentNullException(nameof(iofColor));
        }

        // Make the answer that a palette color is an own color with a shade.
        // ownShade: the RGB value of the shade, in sRGB.
        public MapColorAnswer(Color ownShade)
        {
            OwnShade = Color.FromArgb(ownShade.R, ownShade.G, ownShade.B);
        }

        // The IOF color, or null for an own color.
        public IofColor IofColor { get; }

        // The RGB value of the shade of an own color, in sRGB, or null for an own color whose shade comes from the numbers of the map,
        // and for an IOF color.
        public Color? OwnShade { get; }

        // The shade of an own color as the files have it: the RGB value as six hexadecimal digits, or null when there is no shade.
        public string OwnShadeText
        {
            get { return (OwnShade is Color shade) ? string.Format(CultureInfo.InvariantCulture, "{0:X2}{1:X2}{2:X2}", shade.R, shade.G, shade.B) : null; }
        }

        // Make the answer that a palette color is an own color, with the shade that a file has. Returns false when the shade is no RGB
        // value of six hexadecimal digits.
        // ownShadeText: the shade as OwnShadeText gives it, or null for an own color without a shade.
        // ownColor: receives the answer, or null.
        public static bool TryReadOwnColor(string ownShadeText, out MapColorAnswer ownColor)
        {
            int rgb = 0;
            bool isRead = ownShadeText == null || (ownShadeText.Length == 6 && int.TryParse(ownShadeText, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out rgb));
            ownColor = !isRead ? null : (ownShadeText == null) ? OwnColor : new MapColorAnswer(Color.FromArgb(rgb));
            return isRead;
        }

        // Is the palette color an own color?
        public bool IsOwnColor
        {
            get { return IofColor is null; }
        }

        public bool Equals(MapColorAnswer other)
        {
            return other is not null && object.Equals(IofColor, other.IofColor) && OwnShade == other.OwnShade;
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as MapColorAnswer);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(IofColor, OwnShade);
        }

        public override string ToString()
        {
            return !IsOwnColor ? IofColor.Name : (OwnShade == null) ? "own color" : "own color " + OwnShadeText;
        }
    }

    // The IOF inks of the palette colors of a drawing.
    public interface IIofInkSource
    {
        // The IOF ink of a palette color, or null for one that is not identified, or that is an own color.
        // color: the palette color.
        Ink GetIofInk(SymColor color);
    }

    // The identification of the palette colors of the map of an event, and of its templates that are maps: the answers that
    // the user has confirmed, by the names and OCAD ids of the palette colors. The course file keeps it. It does not change
    // the numbers of the map. It does not change after it is made, and two are equal when they have the same answers.
    public sealed class MapColorIdentification : IEquatable<MapColorIdentification>
    {
        // The identification of an event without answers.
        public static readonly MapColorIdentification None = new MapColorIdentification(Enumerable.Empty<KeyValuePair<PaletteColorKey, MapColorAnswer>>());

        private readonly List<KeyValuePair<PaletteColorKey, MapColorAnswer>> answers;
        private readonly Dictionary<PaletteColorKey, MapColorAnswer> answersByKey;

        // Make an identification.
        // answers: the answers of palette colors, each palette color once.
        public MapColorIdentification(IEnumerable<KeyValuePair<PaletteColorKey, MapColorAnswer>> answers)
        {
            this.answers = answers.ToList();
            if (this.answers.Exists(answer => answer.Value == null))
                throw new ArgumentException("An answer is not null.", nameof(answers));
            answersByKey = new Dictionary<PaletteColorKey, MapColorAnswer>(this.answers);
        }

        // The answers, in the order given.
        public IReadOnlyList<KeyValuePair<PaletteColorKey, MapColorAnswer>> Answers
        {
            get { return answers; }
        }

        // Is the identification without answers?
        public bool IsEmpty
        {
            get { return answers.Count == 0; }
        }

        // The answer of a palette color, or null for one that is not identified.
        // key: the name and the OCAD id of the palette color.
        public MapColorAnswer GetAnswer(PaletteColorKey key)
        {
            MapColorAnswer answer;
            return answersByKey.TryGetValue(key, out answer) ? answer : null;
        }

        // The answers for the palette colors of maps.
        // maps: the map of the event and its templates that are maps.
        public MapColorAnswers ForMaps(IEnumerable<Map> maps)
        {
            return new MapColorAnswers(this, maps);
        }

        public bool Equals(MapColorIdentification other)
        {
            return other != null && answers.Count == other.answers.Count && answers.All(answer => answer.Value.Equals(other.GetAnswer(answer.Key)));
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as MapColorIdentification);
        }

        public override int GetHashCode()
        {
            return answers.Aggregate(0, (hash, answer) => hash ^ HashCode.Combine(answer.Key, answer.Value));
        }
    }

    // The answers that an identification has for the palette colors of maps. The palette colors of other maps, for example those
    // of the courses, have none here.
    public sealed class MapColorAnswers : IIofInkSource
    {
        private readonly MapColorIdentification identification;
        private readonly HashSet<Map> maps;

        internal MapColorAnswers(MapColorIdentification identification, IEnumerable<Map> maps)
        {
            this.identification = identification;
            this.maps = new HashSet<Map>(maps);
        }

        // The answer of a palette color, or null for one that is not identified, and for one of another map.
        // color: the palette color.
        public MapColorAnswer GetAnswer(SymColor color)
        {
            return maps.Contains(color.ContainingMap) ? identification.GetAnswer(PaletteColorKey.Of(color)) : null;
        }

        // The IOF ink of a palette color: its own, as a palette color of a course that is an IOF color has, or that of its answer.
        // color: the palette color.
        public Ink GetIofInk(SymColor color)
        {
            return color.GetInk(ColoringTechnique.IofBaseColors) ?? GetAnswer(color)?.IofColor?.Ink;
        }

        // The IOF color that a palette color is (GetIofInk), or null for an own color and for one that is not identified.
        // color: the palette color.
        public IofColor GetIofColor(SymColor color)
        {
            return (GetIofInk(color) is Ink iofInk) ? IofColor.FromInk(iofInk) : null;
        }
    }
}
