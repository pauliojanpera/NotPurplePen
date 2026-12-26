using System;
using System.Collections.Generic;
using System.Linq;

using PurplePen.MapModel;

namespace PurplePen
{
    // A paper on which a device prints: its name, and the spread of each process colorant on it (ColorantSpread). The spread belongs to the
    // pair of the device and the paper. A paper does not change after it is made, and two are equal when they tell the same.
    public sealed class DevicePaper : IEquatable<DevicePaper>
    {
        // The most that a colorant can spread, in micrometers.
        public const float MaxSpread = 100;

        // The paper on which the MFC-L9550CDW was measured. The edges are the means of its lines and gaps. The blur agrees with its lines and dots, and
        // its gaps close alike with each colorant.
        public static readonly DevicePaper MultiCopy = new DevicePaper("MultiCopy 100 g/m²", new[] { (10, 12), (11, 14), (3, 7), (6, 10) }
            .Select(((int Across, int Down) edges) => new ColorantSpread(edges.Across, edges.Down, 17, new GapClosing(54, 254, 423))).ToArray());

        // The paper of a device that is not measured, with the spread of the generic laser printer: that of the printers of 600 samples to an inch
        // that are known is about this large, and their blur is the usual one.
        public static readonly DevicePaper Plain = new DevicePaper(null, Enumerable.Repeat(new ColorantSpread(10, 10), Colorant.ProcessColorants.Count).ToArray());

        private readonly string name;               // Null for plain paper.
        private readonly ColorantSpread[] spreads;  // In the order of the process colorants.

        // Make a paper on which a device was measured.
        // name: the name of the paper.
        // spreads: the spread of the process colorants, up to MaxSpread. A colorant that it lacks has its spread on plain paper.
        public DevicePaper(string name, IReadOnlyDictionary<Colorant, ColorantSpread> spreads)
            : this(name, Colorant.ProcessColorants.Select(colorant => spreads.TryGetValue(colorant, out ColorantSpread spread) ? spread : Plain.GetSpread(colorant)).ToArray())
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("A paper has a name.", nameof(name));
            if (!spreads.Values.All(IsSpread))
                throw new ArgumentException("The spread of a colorant is from 0 to " + MaxSpread + " micrometers.", nameof(spreads));
        }

        private DevicePaper(string name, ColorantSpread[] spreads)
        {
            this.name = name;
            this.spreads = spreads;
        }

        // Are the distances of a spread in their ranges? The gaps and the ink beside them can be wider than a colorant spreads.
        private static bool IsSpread(ColorantSpread spread)
        {
            return new[] { spread.Across, spread.Down, spread.Blur ?? 0, spread.GapClosing.Largest }.All(distance => distance >= 0 && distance <= MaxSpread)
                && new[] { spread.GapClosing.WidestGap, spread.GapClosing.WideInk }.All(distance => distance >= 0 && distance <= 10 * MaxSpread);
        }

        // The name of the paper. Plain paper has its name in the language of the user interface.
        public string Name
        {
            get { return name ?? MiscText.PlainPaper; }
        }

        // The spread of a process colorant on the paper.
        // colorant: the process colorant.
        public ColorantSpread GetSpread(Colorant colorant)
        {
            return spreads[Colorant.ProcessColorants.IndexOf(colorant)];
        }

        public bool Equals(DevicePaper other)
        {
            return other != null && name == other.name && spreads.SequenceEqual(other.spreads);
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as DevicePaper);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(name, spreads[0], spreads[1], spreads[2], spreads[3]);
        }
    }
}
