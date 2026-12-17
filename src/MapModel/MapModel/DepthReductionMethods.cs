using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace PurplePen.MapModel
{
    // The depth reduction methods of a drawing: the method of the ink of the CMYK process colorants of laser printing of
    // each palette color, and the method of each process colorant, which is the default of the export for the colorant.
    public interface IDepthReductionMethodSource
    {
        // The method of the ink of the CMYK process colorants of laser printing of a palette color, or null for none.
        // color: the palette color.
        DepthReductionMethod GetMethodOfPaletteColor(SymColor color);

        // The method of a process colorant, the default of the export for it, or null for none.
        // colorant: the process colorant.
        DepthReductionMethod GetMethodOfProcessColorant(Colorant colorant);
    }

    // The method that an event gives to the ink of the CMYK process colorants of laser printing of a palette color of its
    // map, by the name and the OCAD id of the palette color.
    public sealed class PaletteColorMethod : IEquatable<PaletteColorMethod>
    {
        // Make the method of a palette color.
        // name: the name of the palette color, or null for a palette color without a name.
        // ocadId: the OCAD id of the palette color.
        // method: the method.
        public PaletteColorMethod(string name, short ocadId, DepthReductionMethod method)
        {
            if (method == null)
                throw new ArgumentNullException(nameof(method));
            Name = name ?? "";
            OcadId = ocadId;
            Method = method;
        }

        // The name of the palette color, empty for a palette color without a name.
        public string Name { get; }

        // The OCAD id of the palette color.
        public short OcadId { get; }

        // The method of the ink of the palette color.
        public DepthReductionMethod Method { get; }

        // Whether this is the method of a palette color with a name and an OCAD id.
        // name: the name, or null for none.
        // ocadId: the OCAD id.
        public bool IsOf(string name, short ocadId)
        {
            return OcadId == ocadId && string.Equals(Name, name ?? "", StringComparison.Ordinal);
        }

        public bool Equals(PaletteColorMethod other)
        {
            return other != null && IsOf(other.Name, other.OcadId) && Method.Equals(other.Method);
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as PaletteColorMethod);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Name, OcadId, Method);
        }
    }

    // The depth reduction methods that an event gives in the color definition dialog: to palette colors of the map of
    // the event by their name and OCAD id, and to the process colorants as the defaults of an export. The course file
    // keeps them. They do not change after they are made, and two are equal when they give the same methods.
    public sealed class DepthReductionMethods : IEquatable<DepthReductionMethods>
    {
        // The methods of an event that gives none.
        public static readonly DepthReductionMethods None = new DepthReductionMethods(null, null);

        private readonly ReadOnlyCollection<PaletteColorMethod> methodsOfPaletteColors;
        private readonly ReadOnlyCollection<KeyValuePair<Colorant, DepthReductionMethod>> methodsOfProcessColorants;

        // Make the methods of an event.
        // methodsOfPaletteColors: the methods of palette colors, each name and OCAD id once, or null for none.
        // methodsOfProcessColorants: the methods of process colorants, each process colorant once, or null for none.
        public DepthReductionMethods(IEnumerable<PaletteColorMethod> methodsOfPaletteColors, IEnumerable<KeyValuePair<Colorant, DepthReductionMethod>> methodsOfProcessColorants)
        {
            List<PaletteColorMethod> paletteColors = new List<PaletteColorMethod>();
            foreach (PaletteColorMethod method in methodsOfPaletteColors ?? Enumerable.Empty<PaletteColorMethod>()) {
                if (method == null)
                    throw new ArgumentException("A method of a palette color is not null.", nameof(methodsOfPaletteColors));
                if (paletteColors.Exists(existing => existing.IsOf(method.Name, method.OcadId)))
                    throw new ArgumentException(string.Format("The palette color '{0}' ({1}) has more than one method.", method.Name, method.OcadId), nameof(methodsOfPaletteColors));
                paletteColors.Add(method);
            }

            Dictionary<Colorant, DepthReductionMethod> processColorants = new Dictionary<Colorant, DepthReductionMethod>();
            foreach (KeyValuePair<Colorant, DepthReductionMethod> pair in methodsOfProcessColorants ?? Enumerable.Empty<KeyValuePair<Colorant, DepthReductionMethod>>()) {
                if (pair.Key == null || !pair.Key.IsProcessColorant)
                    throw new ArgumentException("A method of a process colorant is given to a process colorant.", nameof(methodsOfProcessColorants));
                if (pair.Value == null)
                    throw new ArgumentException("A method of a process colorant is not null.", nameof(methodsOfProcessColorants));
                if (processColorants.ContainsKey(pair.Key))
                    throw new ArgumentException(string.Format("The process colorant {0} has more than one method.", pair.Key), nameof(methodsOfProcessColorants));
                processColorants.Add(pair.Key, pair.Value);
            }

            this.methodsOfPaletteColors = paletteColors.AsReadOnly();
            this.methodsOfProcessColorants = Colorant.ProcessColorants.Where(processColorants.ContainsKey)
                .Select(colorant => new KeyValuePair<Colorant, DepthReductionMethod>(colorant, processColorants[colorant])).ToList().AsReadOnly();
        }

        // The methods of palette colors, in the order given.
        public IReadOnlyList<PaletteColorMethod> MethodsOfPaletteColors
        {
            get { return methodsOfPaletteColors; }
        }

        // The methods of process colorants, in the order of the process colorants.
        public IReadOnlyList<KeyValuePair<Colorant, DepthReductionMethod>> MethodsOfProcessColorants
        {
            get { return methodsOfProcessColorants; }
        }

        // Whether the event gives no methods.
        public bool IsEmpty
        {
            get { return methodsOfPaletteColors.Count == 0 && methodsOfProcessColorants.Count == 0; }
        }

        // The method of the palette color with a name and an OCAD id, or null for none.
        // name: the name of the palette color, or null for none.
        // ocadId: the OCAD id of the palette color.
        public DepthReductionMethod GetMethodOfPaletteColor(string name, short ocadId)
        {
            PaletteColorMethod method = methodsOfPaletteColors.FirstOrDefault(candidate => candidate.IsOf(name, ocadId));
            return (method != null) ? method.Method : null;
        }

        // The method of a process colorant, or null for none.
        // colorant: the process colorant.
        public DepthReductionMethod GetMethodOfProcessColorant(Colorant colorant)
        {
            foreach (KeyValuePair<Colorant, DepthReductionMethod> pair in methodsOfProcessColorants) {
                if (pair.Key == colorant)
                    return pair.Value;
            }
            return null;
        }

        // The methods of a drawing of the map of the event: a palette color of the map gets the method of its name and
        // OCAD id, and a palette color that takes the inks of a palette color of the map (SymColor.InksOf), as the purple
        // of the courses takes those of the purple of the map, gets the method of that one. The palette colors of other
        // maps get none.
        // map: the map of the event, or null for a drawing without one.
        public IDepthReductionMethodSource ForMap(Map map)
        {
            return new MethodsOfMap(this, map);
        }

        public bool Equals(DepthReductionMethods other)
        {
            return other != null && methodsOfPaletteColors.SequenceEqual(other.methodsOfPaletteColors)
                && methodsOfProcessColorants.Count == other.methodsOfProcessColorants.Count
                && methodsOfProcessColorants.Zip(other.methodsOfProcessColorants, (first, second) => first.Key == second.Key && first.Value.Equals(second.Value)).All(equal => equal);
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as DepthReductionMethods);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(methodsOfPaletteColors.Count, methodsOfProcessColorants.Count);
        }

        // The methods of an event for a drawing of its map.
        private sealed class MethodsOfMap : IDepthReductionMethodSource
        {
            private readonly DepthReductionMethods methods;
            private readonly Map map;

            public MethodsOfMap(DepthReductionMethods methods, Map map)
            {
                this.methods = methods;
                this.map = map;
            }

            public DepthReductionMethod GetMethodOfPaletteColor(SymColor color)
            {
                SymColor named = color.InksOf ?? color;
                if (map == null || named.ContainingMap != map)
                    return null;
                return methods.GetMethodOfPaletteColor(named.Name, named.OcadId);
            }

            public DepthReductionMethod GetMethodOfProcessColorant(Colorant colorant)
            {
                return methods.GetMethodOfProcessColorant(colorant);
            }
        }
    }
}
