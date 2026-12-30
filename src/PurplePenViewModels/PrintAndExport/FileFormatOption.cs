// FileFormatOption.cs
//
// The formats of the map files that the step Format of the recipe panel offers.

using System.Collections.Generic;
using System.Linq;
using PurplePen.MapModel;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// A format of the map files.
    /// </summary>
    /// <param name="DisplayName">Its name: the program and its version, and the extension when the program has several.</param>
    /// <param name="Format">The format.</param>
    public sealed record FileFormatOption(string DisplayName, MapFileFormat Format)
    {
        /// <summary>
        /// Creates the formats, with their names in the present language.
        /// </summary>
        /// <param name="program">The program whose formats they are, or None for all the programs.</param>
        public static IReadOnlyList<FileFormatOption> CreateAll(MapFileFormatKind program)
        {
            IEnumerable<FileFormatOption> ofOcad = new[] { 6, 7, 8, 9, 10, 11, 12, 2018 }
                .Select(version => new FileFormatOption(MiscText.OCAD + " " + version, new MapFileFormat(MapFileFormatKind.OCAD, version)));
            IEnumerable<FileFormatOption> ofMapper =
                from version in new[] { (Name: "0.7", OfFile: 6), (Name: "0.8", OfFile: 7), (Name: "0.9", OfFile: 9) }
                from extension in new[] { (Name: ".omap", Kind: OpenMapperSubKind.OMap), (Name: ".xmap", Kind: OpenMapperSubKind.XMap) }
                select new FileFormatOption($"{MiscText.OpenOrienteeringMapper} {version.Name} ({extension.Name})", new MapFileFormat(MapFileFormatKind.OpenMapper, extension.Kind, version.OfFile));
            return ofOcad.Concat(ofMapper).Where(option => program == MapFileFormatKind.None || option.Format.kind == program).ToArray();
        }

        /// <summary>The name, which a list shows.</summary>
        public override string ToString() => DisplayName;
    }
}
