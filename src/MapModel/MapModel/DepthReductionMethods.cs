using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen.MapModel
{
    // The depth reduction methods of a drawing. A pixel gets the method of the topmost use of an ink in it, and without one
    // the method of each process colorant.
    public interface IDepthReductionMethodSource
    {
        // The method of the ink of a palette color for one of its uses, or null for none.
        // use: the palette color and the use.
        DepthReductionMethod GetMethodOfUse(PaletteColorUse use);

        // The method of a process colorant, the default of the export for it, or null for none.
        // colorant: the process colorant.
        DepthReductionMethod GetMethodOfProcessColorant(Colorant colorant);
    }

    // The depth reduction methods that the user gives to the points, the lines and the areas of all the maps, to the uses of
    // single IOF colors as exceptions to them, and to the process colorants as the defaults of the export. They do not change
    // after they are made, and two are equal when they give the same methods.
    public sealed class DepthReductionMethods : IEquatable<DepthReductionMethods>
    {
        // No methods.
        public static readonly DepthReductionMethods None = new DepthReductionMethods(null, null);

        private readonly Dictionary<InkUse, DepthReductionMethod> methodsOfUses;
        private readonly Dictionary<IofColorUse, DepthReductionMethod> methodsOfIofColors;
        private readonly Dictionary<Colorant, DepthReductionMethod> methodsOfProcessColorants;

        // Make the methods.
        // methodsOfUses: the methods of the uses, each Points, Lines or Areas, or null for none.
        // methodsOfProcessColorants: the methods of the process colorants, or null for none.
        // methodsOfIofColors: the methods of the uses of IOF colors, or null for none.
        public DepthReductionMethods(IReadOnlyDictionary<InkUse, DepthReductionMethod> methodsOfUses, IReadOnlyDictionary<Colorant, DepthReductionMethod> methodsOfProcessColorants,
                                     IReadOnlyDictionary<IofColorUse, DepthReductionMethod> methodsOfIofColors = null)
        {
            this.methodsOfUses = CopyMethods(methodsOfUses, InkUses.All.Contains, nameof(methodsOfUses));
            this.methodsOfProcessColorants = CopyMethods(methodsOfProcessColorants, Colorant.ProcessColorants.Contains, nameof(methodsOfProcessColorants));
            this.methodsOfIofColors = CopyMethods(methodsOfIofColors, use => use.IofColor is not null && InkUses.All.Contains(use.Use), nameof(methodsOfIofColors));
        }

        // Whether nothing has a method.
        public bool IsEmpty
        {
            get { return methodsOfUses.Count == 0 && methodsOfIofColors.Count == 0 && methodsOfProcessColorants.Count == 0; }
        }

        // The method of a use, or null for none.
        // use: Points, Lines or Areas.
        public DepthReductionMethod GetMethodOfUse(InkUse use)
        {
            return methodsOfUses.GetValueOrDefault(use);
        }

        // The methods of the uses of IOF colors, in the order given. Each is an exception to the method of its use.
        public IReadOnlyDictionary<IofColorUse, DepthReductionMethod> MethodsOfIofColors
        {
            get { return methodsOfIofColors; }
        }

        // The method of a process colorant, or null for none.
        // colorant: the process colorant.
        public DepthReductionMethod GetMethodOfProcessColorant(Colorant colorant)
        {
            return methodsOfProcessColorants.GetValueOrDefault(colorant);
        }

        // The methods for the palette colors of a drawing. The use of a palette color that is an IOF color has the method of the
        // IOF color for that use, and otherwise the method of the use.
        // iofInks: the IOF inks of the palette colors.
        public IDepthReductionMethodSource ForInks(IIofInkSource iofInks)
        {
            return new MethodsOfInks(this, iofInks);
        }

        public bool Equals(DepthReductionMethods other)
        {
            return other != null && HaveSameMethods(methodsOfUses, other.methodsOfUses) && HaveSameMethods(methodsOfIofColors, other.methodsOfIofColors)
                && HaveSameMethods(methodsOfProcessColorants, other.methodsOfProcessColorants);
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as DepthReductionMethods);
        }

        public override int GetHashCode()
        {
            HashCode hash = new HashCode();
            foreach (InkUse use in InkUses.All)
                hash.Add(GetMethodOfUse(use));
            foreach (Colorant colorant in Colorant.ProcessColorants)
                hash.Add(GetMethodOfProcessColorant(colorant));
            hash.Add(methodsOfIofColors.Aggregate(0, (sum, pair) => sum ^ HashCode.Combine(pair.Key, pair.Value)));
            return hash.ToHashCode();
        }

        private static bool HaveSameMethods<TKey>(Dictionary<TKey, DepthReductionMethod> methods, Dictionary<TKey, DepthReductionMethod> others)
        {
            return methods.Count == others.Count && methods.All(pair => object.Equals(pair.Value, others.GetValueOrDefault(pair.Key)));
        }

        // Copy methods, and check that each has a key that can have one.
        // methods: the methods by their keys, or null for none.
        // canHaveMethod: tells whether a key can have a method.
        // parameterName: the name of the parameter that gives the methods.
        private static Dictionary<TKey, DepthReductionMethod> CopyMethods<TKey>(IReadOnlyDictionary<TKey, DepthReductionMethod> methods, Predicate<TKey> canHaveMethod, string parameterName)
        {
            Dictionary<TKey, DepthReductionMethod> copy = new Dictionary<TKey, DepthReductionMethod>();
            foreach (KeyValuePair<TKey, DepthReductionMethod> pair in methods ?? copy) {
                if (!canHaveMethod(pair.Key) || pair.Value == null)
                    throw new ArgumentException(pair.Key + " cannot have a method, or its method is null.", parameterName);
                copy.Add(pair.Key, pair.Value);
            }
            return copy;
        }

        // The methods for the palette colors of a drawing.
        private sealed class MethodsOfInks : IDepthReductionMethodSource
        {
            private readonly DepthReductionMethods methods;
            private readonly IIofInkSource iofInks;

            public MethodsOfInks(DepthReductionMethods methods, IIofInkSource iofInks)
            {
                this.methods = methods;
                this.iofInks = iofInks;
            }

            public DepthReductionMethod GetMethodOfUse(PaletteColorUse use)
            {
                Ink iofInk = iofInks.GetIofInk(use.Color);
                DepthReductionMethod methodOfIofColor = (iofInk != null) ? methods.methodsOfIofColors.GetValueOrDefault(new IofColorUse(IofColor.FromInk(iofInk), use.Use)) : null;
                return methodOfIofColor ?? methods.GetMethodOfUse(use.Use);
            }

            public DepthReductionMethod GetMethodOfProcessColorant(Colorant colorant)
            {
                return methods.GetMethodOfProcessColorant(colorant);
            }
        }
    }
}
