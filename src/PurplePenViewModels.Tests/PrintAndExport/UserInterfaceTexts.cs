// UserInterfaceTexts.cs
//
// The texts of the user interface, which the view models name by their keys.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using NUnit.Framework;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Reads the texts of a language from the sources of the application.
    /// </summary>
    internal static class UserInterfaceTexts
    {
        /// <summary>The files of the languages in which the texts of NotPurplePen are.</summary>
        public static readonly string[] Files = { "UIText.resx", "UIText.fi.resx" };

        private static readonly Lazy<Dictionary<string, string>> english = new Lazy<Dictionary<string, string>>(() => Read("UIText.resx"));

        /// <summary>Reads the texts of a language by their keys.</summary>
        /// <param name="file">The file of the language.</param>
        public static Dictionary<string, string> Read(string file)
        {
            return XDocument.Load(Path.Combine(OpenEvent.FindSources(), "AvPurplePen", file)).Root!.Elements("data")
                .ToDictionary(data => data.Attribute("name")!.Value, data => data.Element("value")!.Value);
        }

        /// <summary>Makes a text of a reference, as the view does it.</summary>
        /// <param name="text">The reference.</param>
        /// <param name="language">The texts of the language by their keys.</param>
        public static string Compose(TextReference text, IReadOnlyDictionary<string, string> language)
        {
            object[] values = text.Arguments.Select(value => (value is TextReference reference) ? Compose(reference, language) : value).ToArray();
            return (text.Key == null) ? string.Join(" · ", values) : string.Format(language[text.Key], values);
        }

        /// <summary>Makes a text of a reference in English, or gives null for none.</summary>
        /// <param name="text">The reference, or null.</param>
        public static string? InEnglish(TextReference? text)
        {
            return (text != null) ? Compose(text, english.Value) : null;
        }

        /// <summary>Checks that each text is among those of each language, with a place for each of its values.</summary>
        /// <param name="texts">The texts, of which some have other texts as their values.</param>
        public static void AssertExist(IEnumerable<TextReference> texts)
        {
            HashSet<TextReference> all = new HashSet<TextReference>();
            for (TextReference[] added = texts.ToArray(); added.Length > 0; added = added.SelectMany(text => text.Arguments).OfType<TextReference>().ToArray())
                all.UnionWith(added);

            foreach (string file in Files) {
                Dictionary<string, string> language = Read(file);
                foreach (TextReference text in all.Where(text => text.Key != null)) {
                    Assert.That(language, Does.ContainKey(text.Key!), file);
                    Assert.That(Regex.Matches(language[text.Key!], @"\{\d\}").Select(match => match.Value).Distinct().Count(), Is.EqualTo(text.Arguments.Count), text.Key);
                }
            }
        }
    }
}
