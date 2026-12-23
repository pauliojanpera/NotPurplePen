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

    // The depth reduction methods that the user gives to the points, the lines and the areas of all the maps, and to the
    // process colorants as the defaults of the export. They do not change after they are made, and two are equal when they
    // give the same methods.
    public sealed class DepthReductionMethods : IDepthReductionMethodSource, IEquatable<DepthReductionMethods>
    {
        // No methods.
        public static readonly DepthReductionMethods None = new DepthReductionMethods(null, null);

        private readonly Dictionary<InkUse, DepthReductionMethod> methodsOfUses;
        private readonly Dictionary<Colorant, DepthReductionMethod> methodsOfProcessColorants;

        // Make the methods.
        // methodsOfUses: the methods of the uses, each Points, Lines or Areas, or null for none.
        // methodsOfProcessColorants: the methods of the process colorants, or null for none.
        public DepthReductionMethods(IReadOnlyDictionary<InkUse, DepthReductionMethod> methodsOfUses, IReadOnlyDictionary<Colorant, DepthReductionMethod> methodsOfProcessColorants)
        {
            this.methodsOfUses = CopyMethods(methodsOfUses, InkUses.All, nameof(methodsOfUses));
            this.methodsOfProcessColorants = CopyMethods(methodsOfProcessColorants, Colorant.ProcessColorants, nameof(methodsOfProcessColorants));
        }

        // Whether no use and no process colorant has a method.
        public bool IsEmpty
        {
            get { return methodsOfUses.Count == 0 && methodsOfProcessColorants.Count == 0; }
        }

        // The method of a use, or null for none.
        // use: Points, Lines or Areas.
        public DepthReductionMethod GetMethodOfUse(InkUse use)
        {
            return methodsOfUses.GetValueOrDefault(use);
        }

        DepthReductionMethod IDepthReductionMethodSource.GetMethodOfUse(PaletteColorUse use)
        {
            return GetMethodOfUse(use.Use);
        }

        public DepthReductionMethod GetMethodOfProcessColorant(Colorant colorant)
        {
            return methodsOfProcessColorants.GetValueOrDefault(colorant);
        }

        public bool Equals(DepthReductionMethods other)
        {
            return other != null && InkUses.All.All(use => object.Equals(GetMethodOfUse(use), other.GetMethodOfUse(use)))
                && Colorant.ProcessColorants.All(colorant => object.Equals(GetMethodOfProcessColorant(colorant), other.GetMethodOfProcessColorant(colorant)));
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
            return hash.ToHashCode();
        }

        // Copy methods, and check that each has a key that can have one.
        // methods: the methods by their keys, or null for none.
        // keys: the keys that can have a method.
        // parameterName: the name of the parameter that gives the methods.
        private static Dictionary<TKey, DepthReductionMethod> CopyMethods<TKey>(IReadOnlyDictionary<TKey, DepthReductionMethod> methods, IEnumerable<TKey> keys, string parameterName)
        {
            Dictionary<TKey, DepthReductionMethod> copy = new Dictionary<TKey, DepthReductionMethod>();
            foreach (KeyValuePair<TKey, DepthReductionMethod> pair in methods ?? copy) {
                if (!keys.Contains(pair.Key) || pair.Value == null)
                    throw new ArgumentException(pair.Key + " cannot have a method, or its method is null.", parameterName);
                copy.Add(pair.Key, pair.Value);
            }
            return copy;
        }
    }
}
