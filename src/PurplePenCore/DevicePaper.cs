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

        // The measured spread of the MFC-L9550CDW, the mean of its lines and gaps, in the order of the process colorants.
        private static readonly ColorantSpread[] spreadsOfMfcL9550Cdw = { new ColorantSpread(10, 12), new ColorantSpread(11, 14), new ColorantSpread(3, 7), new ColorantSpread(6, 10) };

        // The paper on which the MFC-L9550CDW was measured.
        public static readonly DevicePaper MultiCopy = new DevicePaper("MultiCopy 100 g/m²", spreadsOfMfcL9550Cdw);

        // The paper of a device whose spread is not measured, with the spread of a generic laser printer. It has the values of the only
        // printer that is measured.
        public static readonly DevicePaper Plain = new DevicePaper(null, spreadsOfMfcL9550Cdw);

        private readonly string name;               // Null for plain paper.
        private readonly ColorantSpread[] spreads;  // In the order of the process colorants.

        // Make a paper on which a device was measured.
        // name: the name of the paper.
        // spreads: the spread of the process colorants, from 0 to MaxSpread. A colorant that it lacks has its spread on plain paper.
        public DevicePaper(string name, IReadOnlyDictionary<Colorant, ColorantSpread> spreads)
            : this(name, Colorant.ProcessColorants.Select(colorant => spreads.TryGetValue(colorant, out ColorantSpread spread) ? spread : Plain.GetSpread(colorant)).ToArray())
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("A paper has a name.", nameof(name));
            if (!spreads.Values.All(spread => IsSpread(spread.Across) && IsSpread(spread.Down)))
                throw new ArgumentException("The spread of a colorant is from 0 to " + MaxSpread + " micrometers.", nameof(spreads));
        }

        private DevicePaper(string name, ColorantSpread[] spreads)
        {
            this.name = name;
            this.spreads = spreads;
        }

        private static bool IsSpread(float distance)
        {
            return distance >= 0 && distance <= MaxSpread;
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
