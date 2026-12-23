using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;

namespace PurplePen.MapModel
{
    // A base color of the IOF in an IOF color, with its percentage.
    public readonly struct IofColorPart : IEquatable<IofColorPart>
    {
        public readonly Colorant BaseColor;     // The base color (Colorant.IofBaseColors).
        public readonly int Percentage;         // The percentage of its full tone, from 1 to 100.

        public IofColorPart(Colorant baseColor, int percentage)
        {
            if (baseColor == null)
                throw new ArgumentNullException(nameof(baseColor));
            if (baseColor.ColoringTechnique != ColoringTechnique.IofBaseColors)
                throw new ArgumentException(string.Format("'{0}' is not a base color of the IOF.", baseColor.Name), nameof(baseColor));
            if (percentage < 1 || percentage > 100)
                throw new ArgumentOutOfRangeException(nameof(percentage), percentage, "The percentage of a base color is from 1 to 100.");

            BaseColor = baseColor;
            Percentage = percentage;
        }

        public bool Equals(IofColorPart other)
        {
            return BaseColor == other.BaseColor && Percentage == other.Percentage;
        }

        public override bool Equals(object obj)
        {
            return obj is IofColorPart && Equals((IofColorPart)obj);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(BaseColor, Percentage);
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "{0} {1}%", BaseColor, Percentage);
        }
    }

    // An IOF color: a base color of the IOF with its percentage, or a mixture of base colors with their percentages, for
    // example brown 50 %, or olive green, which is yellow 100 % with green 50 %. White is the paper, a mixture of no base
    // colors. An IOF color tells which color it is, and not with which values it is printed. It does not change after it is
    // made, and two IOF colors are equal when they have the same base colors with the same percentages.
    public sealed class IofColor : IEquatable<IofColor>
    {
        private const string PartSeparator = " + ";

        // The IOF inks that have been asked for, one of each IOF color.
        private static readonly ConcurrentDictionary<IofColor, Ink> inks = new ConcurrentDictionary<IofColor, Ink>();

        // The mixtures that the IOF gives a name.
        public static readonly IofColor White = new IofColor();
        public static readonly IofColor OliveGreen = new IofColor((Colorant.IofYellow, 100), (Colorant.IofGreen, 50));
        public static readonly IofColor DarkGreen = new IofColor((Colorant.IofGreen, 100), (Colorant.IofBlack, 50));

        // The colors of the courses.
        public static readonly IofColor Black = new IofColor((Colorant.IofBlack, 100));
        public static readonly IofColor Purple = new IofColor((Colorant.IofPurple, 100));
        public static readonly IofColor Purple50 = new IofColor((Colorant.IofPurple, 50));

        // The IOF colors that the symbols of the present specifications of the IOF use, in the color order of the IOF (IOF
        // Printing and Colour Definitions, revision 4, chapter 6), each at its topmost place.
        public static readonly ReadOnlyCollection<IofColor> StandardColors = Array.AsReadOnly(new IofColor[] {
            Purple, White, Purple50, new IofColor((Colorant.IofGreenForSkiO, 100)), new IofColor((Colorant.IofOrange, 100)),
            Black, new IofColor((Colorant.IofBlue, 100)), new IofColor((Colorant.IofBrown, 100)), new IofColor((Colorant.IofGreen, 100)), DarkGreen,
            new IofColor((Colorant.IofBrown, 50)), new IofColor((Colorant.IofBrown, 30)),
            new IofColor((Colorant.IofBlack, 60)), new IofColor((Colorant.IofBlack, 50)), new IofColor((Colorant.IofBlack, 20)),
            new IofColor((Colorant.IofBlue, 70)), new IofColor((Colorant.IofBlue, 50)), new IofColor((Colorant.IofBlue, 30)), OliveGreen,
            new IofColor((Colorant.IofGreen, 60)), new IofColor((Colorant.IofGreen, 30)), new IofColor((Colorant.IofBlack, 35)),
            new IofColor((Colorant.IofYellow, 100)), new IofColor((Colorant.IofYellow, 75)), new IofColor((Colorant.IofYellow, 50)) });

        private readonly ReadOnlyCollection<IofColorPart> parts;

        // Make an IOF color.
        // parts: its base colors with their percentages, each base color once, or none for white.
        public IofColor(IEnumerable<IofColorPart> parts)
        {
            if (parts == null)
                throw new ArgumentNullException(nameof(parts));

            List<IofColorPart> given = parts.ToList();
            if (given.Any(part => part.BaseColor == null))
                throw new ArgumentException("A part of an IOF color has a base color.", nameof(parts));
            if (given.Select(part => part.BaseColor).Distinct().Count() != given.Count)
                throw new ArgumentException("An IOF color has each of its base colors once.", nameof(parts));

            this.parts = given.OrderByDescending(part => part.Percentage).ThenBy(part => Colorant.IofBaseColors.IndexOf(part.BaseColor)).ToList().AsReadOnly();
        }

        // Make an IOF color of base colors and their percentages.
        private IofColor(params (Colorant BaseColor, int Percentage)[] parts)
            : this(parts.Select(part => new IofColorPart(part.BaseColor, part.Percentage)))
        {
        }

        // The base colors with their percentages, from the highest percentage to the lowest. White has none.
        public IReadOnlyList<IofColorPart> Parts
        {
            get { return parts; }
        }

        // The name of the color in English, as the IOF writes it: "Brown 50%", "Yellow 50% + Green 20%", "Olive green", "Dark
        // green" or "White".
        public string Name
        {
            get
            {
                if (Equals(White))
                    return "White";
                if (Equals(OliveGreen))
                    return "Olive green";
                if (Equals(DarkGreen))
                    return "Dark green";
                return string.Join(PartSeparator, parts);
            }
        }

        // The IOF ink, the ink of the base colors of the IOF whose shares are the percentages. Each IOF color has one IOF
        // ink. That of white has each base color at the share 0, so that it covers the others as the paper does.
        public Ink Ink
        {
            get
            {
                return inks.GetOrAdd(this, color => new Ink(color.Name, ColoringTechnique.IofBaseColors,
                    color.parts.Count > 0 ? color.parts.Select(part => new InkComponent(part.BaseColor, part.Percentage / 100F))
                                          : Colorant.IofBaseColors.Select(baseColor => new InkComponent(baseColor, 0))));
            }
        }

        // The IOF color whose IOF ink an ink is.
        // ink: the ink, whose colorants are base colors of the IOF.
        public static IofColor FromInk(Ink ink)
        {
            return new IofColor(ink.Components.Where(component => component.Factor > 0).Select(component => new IofColorPart(component.Colorant, (int)Math.Round(100 * component.Factor))));
        }

        // The IOF color of a name as Name writes it, or null when the text is no such name.
        // name: the text.
        public static IofColor FromName(string name)
        {
            IofColor named = new IofColor[] { White, OliveGreen, DarkGreen }.FirstOrDefault(color => color.Name == name);
            if (named != null)
                return named;

            List<IofColorPart> parts = new List<IofColorPart>();
            foreach (string text in (name ?? "").Split(PartSeparator)) {
                int space = text.LastIndexOf(' ');
                Colorant baseColor = (space > 0) ? Colorant.IofBaseColors.FirstOrDefault(candidate => candidate.Name == text.Substring(0, space)) : null;
                if (baseColor == null || !text.EndsWith("%", StringComparison.Ordinal) || parts.Exists(part => part.BaseColor == baseColor)
                    || !int.TryParse(text.Substring(space + 1, text.Length - space - 2), NumberStyles.None, CultureInfo.InvariantCulture, out int percentage) || percentage < 1 || percentage > 100)
                    return null;
                parts.Add(new IofColorPart(baseColor, percentage));
            }
            return new IofColor(parts);
        }

        public bool Equals(IofColor other)
        {
            return other is not null && parts.SequenceEqual(other.parts);
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as IofColor);
        }

        public override int GetHashCode()
        {
            HashCode hashCode = new HashCode();
            foreach (IofColorPart part in parts)
                hashCode.Add(part);
            return hashCode.ToHashCode();
        }

        public override string ToString()
        {
            return Name;
        }
    }
}
