using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

using PurplePen.MapModel;

namespace PurplePen
{
    // Reads which IOF color the name of a palette color means: "Brown 50%", "Yellow100%/Green 50%", "Vihreä 100% + 50% Musta
    // Viivakohde", "PMS471_Ruskea", "White over green". It knows the names of the base colors in English and in Finnish, the
    // languages of the color tables of the test maps, and their PMS numbers.
    public static class MapColorName
    {
        // The words for the base colors, in lowercase and without diacritics, and their PMS numbers.
        private static readonly Dictionary<string, Colorant> baseColors = new Dictionary<string, Colorant> {
            { "black", Colorant.IofBlack }, { "musta", Colorant.IofBlack },
            { "brown", Colorant.IofBrown }, { "ruskea", Colorant.IofBrown }, { "471", Colorant.IofBrown },
            { "yellow", Colorant.IofYellow }, { "keltainen", Colorant.IofYellow }, { "136", Colorant.IofYellow },
            { "blue", Colorant.IofBlue }, { "sininen", Colorant.IofBlue }, { "299", Colorant.IofBlue },
            { "green", Colorant.IofGreen }, { "vihrea", Colorant.IofGreen }, { "361", Colorant.IofGreen },
            { "grey", Colorant.IofGrey }, { "gray", Colorant.IofGrey }, { "harmaa", Colorant.IofGrey }, { "428", Colorant.IofGrey },
            { "354", Colorant.IofGreenForSkiO },
            { "purple", Colorant.IofPurple }, { "violet", Colorant.IofPurple }, { "violetti", Colorant.IofPurple },
            { "orange", Colorant.IofOrange }, { "oranssi", Colorant.IofOrange },
        };

        // The names of the mixtures, which replace them in the text.
        private static readonly (Regex Name, string Mixture)[] mixtures = {
            (new Regex(@"\b(green for ski\S*|hiihtosuunnistuksen vihrea)"), "354"),
            (new Regex(@"\b(olive( green)?|oliivinvihrea)\b"), "yellow 100% + green 50%"),
            (new Regex(@"\b(dark green|tumma vihrea|tummanvihrea)\b"), "green 100% + black 50%"),
        };

        private static readonly string[] wordsForWhite = { "white", "whiteout", "valkoinen" };

        // The words before a color that do not change which color it is.
        private static readonly string[] neutralWords = {
            "pms", "process", "prozess", "spot", "color", "colour", "layout", "opaque", "covering", "peittava", "transparent", "upper", "lower", "ylempi", "alempi" };

        // A color of a logo is no IOF color.
        private static readonly Regex logo = new Regex(@"\blogo\b");

        // What ends the color in a name: the place, the purpose or another explanation follows.
        private static readonly Regex explanation = new Regex(@"\(|-\s|[.:;]|\b(over|above|below|under|on|for|in|to)\b");

        // The percentages, the numbers, the words and the marks that join the parts of a mixture.
        private static readonly Regex token = new Regex(@"(?<percentages>\d+\s*(/\s*\d+\s*)?%)|(?<number>\d+)|(?<word>[a-z]+)|(?<join>[/+,&])");
        private static readonly Regex range = new Regex(@"\d+\s*-\s*\d+\s*%");

        // Read the IOF color that a name means, or null when the name does not tell one. A color without a percentage is at
        // full tone.
        // name: the name of a palette color, or null.
        public static IofColor Read(string name)
        {
            string text = Normalize(name);
            if (range.IsMatch(text) || logo.IsMatch(text))
                return null;
            foreach ((Regex mixtureName, string mixture) in mixtures)
                text = mixtureName.Replace(text, mixture);

            List<(Colorant BaseColor, int? Percentage)> parts = new List<(Colorant, int?)>();     // The base color is null for white.
            int? percentageBefore = null;       // The percentage that the next color gets: "50% black".
            bool afterColor = false, afterComma = false, inExplanation = false;
            foreach (Match match in token.Matches(RemoveExplanation(text))) {
                if (match.Groups["join"].Success) {
                    afterColor = inExplanation = false;
                    afterComma = (match.Value == ",");
                }
                else if (match.Groups["percentages"].Success) {
                    int[] percentages = Regex.Matches(match.Value, @"\d+").Select(number => int.Parse(number.Value, CultureInfo.InvariantCulture)).ToArray();
                    if (percentages.Length == 2 && parts.Count == 2 && parts.TrueForAll(part => part.Percentage == null))
                        parts = parts.Select((part, index) => (part.BaseColor, (int?)percentages[index])).ToList();
                    else if (percentages.Length == 2)
                        return null;
                    else if (afterColor)
                        parts[parts.Count - 1] = (parts[parts.Count - 1].BaseColor, percentages[0]);
                    else if (!inExplanation)
                        percentageBefore = percentages[0];
                    inExplanation = inExplanation || afterColor;
                    afterColor = false;
                }
                else if (!inExplanation) {
                    Colorant baseColor;
                    bool isColor = baseColors.TryGetValue(match.Value, out baseColor) || wordsForWhite.Contains(match.Value);
                    if (isColor && afterColor) {
                        // The name says the color twice: "471 ruskea".
                        if (parts[parts.Count - 1].BaseColor != baseColor)
                            return null;
                    }
                    else if (isColor) {
                        parts.Add((baseColor, percentageBefore));
                        percentageBefore = null;
                        afterColor = true;
                    }
                    else if ((afterColor || (afterComma && parts.Count > 0)) && match.Groups["word"].Success) {
                        afterColor = false;
                        inExplanation = true;
                    }
                    else if (!neutralWords.Contains(match.Value)) {
                        return null;
                    }
                }
            }

            if (parts.Count == 0 || percentageBefore != null || parts.Exists(part => part.Percentage < 1 || part.Percentage > 100) || parts.Select(part => part.BaseColor).Distinct().Count() != parts.Count)
                return null;
            if (parts.Exists(part => part.BaseColor == null))
                return (parts.Count == 1) ? IofColor.White : null;
            return new IofColor(parts.Select(part => new IofColorPart(part.BaseColor, part.Percentage ?? 100)));
        }

        // Select the IOF color that a name means from several, or null when the name does not tell them apart. The name can also
        // tell only the base color, or only the percentage: "Street infill 30%".
        // name: the name of a palette color, or null.
        // colors: the IOF colors from which one is selected.
        public static IofColor Select(string name, IReadOnlyCollection<IofColor> colors)
        {
            IofColor read = Read(name);
            if (read is not null && colors.Contains(read))
                return read;

            string text = Normalize(name);
            string[] words = Regex.Matches(RemoveExplanation(text), "[a-z]+").Concat(Regex.Matches(text, "[a-z]+")).Select(word => word.Value).ToArray();
            string firstColor = words.FirstOrDefault(word => baseColors.ContainsKey(word) || wordsForWhite.Contains(word));
            int[] percentages = range.IsMatch(text) ? new int[0] : Regex.Matches(text, @"(\d+)\s*%").Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)).ToArray();

            IEnumerable<IofColor> selected = colors;
            if (firstColor != null)
                selected = selected.Where(color => wordsForWhite.Contains(firstColor) ? color.Parts.Count == 0 : color.Parts.Any(part => part.BaseColor == baseColors[firstColor]));
            if (percentages.Length > 0)
                selected = selected.Where(color => color.Parts.Any(part => percentages.Contains(part.Percentage)));
            List<IofColor> left = selected.ToList();
            return (left.Count == 1 && (firstColor != null || percentages.Length > 0)) ? left[0] : null;
        }

        // The text of a name in lowercase, without diacritics, and with spaces in place of underscores.
        private static string Normalize(string name)
        {
            IEnumerable<char> letters = (name ?? "").Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
            return new string(letters.ToArray()).ToLowerInvariant().Replace('_', ' ');
        }

        // The text up to the explanation of the color.
        private static string RemoveExplanation(string text)
        {
            Match match = explanation.Match(text);
            return match.Success ? text.Substring(0, match.Index) : text;
        }
    }
}
