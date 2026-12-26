using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

using PurplePen.MapModel;

namespace PurplePen
{
    // The device profile of a target device, a printer that takes samples of 1 bit: its name, its resolution in samples to
    // an inch, across and down, the process colorants that it prints, and its paper with their spread on it. The device
    // profile is a file of its own, as it belongs to the device and not to a map or an event. It does not change after it is
    // made, and two are equal when they tell the same.
    public sealed class DeviceProfile : IEquatable<DeviceProfile>
    {
        // The generic laser printer, which is the target device until the user selects another one.
        public static readonly DeviceProfile Default = new DeviceProfile(null, 600, 600, DevicePaper.Plain, Colorant.ProcessColorants);

        // The printer of the print queue of orienteering-tools, whose TIFFs the queue takes (ExportBitmap).
        public static readonly DeviceProfile BrotherMfcL9550Cdw =
            new DeviceProfile("Brother MFC-L9550CDW", ExportBitmap.QueueSamplesPerInchAcross, ExportBitmap.QueueSamplesPerInchDown, Colorant.ProcessColorants, DevicePaper.MultiCopy);

        private static readonly JsonSerializerOptions jsonOptions = new JsonSerializerOptions {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            WriteIndented = true
        };

        private readonly string name;       // Null for the generic laser printer.
        private readonly Lazy<SpreadModel[]> spreadModels;
        private readonly Lazy<ColorantDiffusion[]> diffusions;

        // Make a device profile.
        // name: the name of the device.
        // samplesPerInchAcross, samplesPerInchDown: the resolution. The higher of the two is a multiple of the other, so
        //   that the samples divide squares.
        // colorants: the process colorants that the device prints, each once.
        // paper: the paper on which the spread of the device was measured, or null for a device that is not measured, which has the spread of
        //   the generic laser printer on plain paper.
        public DeviceProfile(string name, int samplesPerInchAcross, int samplesPerInchDown, IEnumerable<Colorant> colorants, DevicePaper paper = null)
            : this(name, samplesPerInchAcross, samplesPerInchDown, paper ?? DevicePaper.Plain, colorants.ToList())
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("A device has a name.", nameof(name));
        }

        private DeviceProfile(string name, int samplesPerInchAcross, int samplesPerInchDown, DevicePaper paper, IReadOnlyCollection<Colorant> colorants)
        {
            if (samplesPerInchAcross <= 0 || samplesPerInchDown <= 0 || (samplesPerInchAcross % samplesPerInchDown != 0 && samplesPerInchDown % samplesPerInchAcross != 0))
                throw new ArgumentException("The higher of the resolutions across and down is a multiple of the other.");
            if (colorants.Count == 0 || colorants.Any(colorant => !colorant.IsProcessColorant) || colorants.Distinct().Count() != colorants.Count)
                throw new ArgumentException("A device prints process colorants, each once.", nameof(colorants));

            this.name = name;
            SamplesPerInchAcross = samplesPerInchAcross;
            SamplesPerInchDown = samplesPerInchDown;
            Colorants = Colorant.ProcessColorants.Where(colorants.Contains).ToList().AsReadOnly();
            Paper = paper;

            spreadModels = new Lazy<SpreadModel[]>(() => Colorant.ProcessColorants.Select(colorant => new SpreadModel(paper.GetSpread(colorant), samplesPerInchAcross, samplesPerInchDown)).ToArray());
            diffusions = new Lazy<ColorantDiffusion[]>(() => Colorant.ProcessColorants.Select((colorant, k) =>
                new ColorantDiffusion(SpreadModels[k], PaperColorConverter.Instance.GetCoverages(colorant), (double)k / Colorant.ProcessColorants.Count)).ToArray());
        }

        // The name of the device. The generic laser printer has its name in the language of the user interface.
        public string Name
        {
            get { return name ?? MiscText.GenericLaserPrinter; }
        }

        // The samples to an inch, across and down.
        public int SamplesPerInchAcross { get; }
        public int SamplesPerInchDown { get; }

        // The process colorants that the device prints, in the order of the process colorants.
        public IReadOnlyList<Colorant> Colorants { get; }

        // The paper, with the spread of the process colorants on it.
        public DevicePaper Paper { get; }

        // The spread models and the model-based error diffusions of all the process colorants on the paper, in the order of the process colorants.
        // The diffusions keep what they calculate, so those of a device profile are used for all its pages.
        internal IReadOnlyList<SpreadModel> SpreadModels
        {
            get { return spreadModels.Value; }
        }

        internal IReadOnlyList<ColorantDiffusion> Diffusions
        {
            get { return diffusions.Value; }
        }

        // Is the spread of the device measured? The spread of the generic laser printer on plain paper stands in for one that is not.
        public bool IsMeasured
        {
            get { return Paper != DevicePaper.Plain; }
        }

        // Read a device profile from its file. Throws InvalidDataException for a file that holds none.
        // fileName: the file.
        public static DeviceProfile Read(string fileName)
        {
            try {
                Content content = JsonSerializer.Deserialize<Content>(File.ReadAllText(fileName), jsonOptions);
                return new DeviceProfile(content.Name, content.SamplesPerInchAcross, content.SamplesPerInchDown, content.Colorants.Select(entry => FindColorant(entry.Name)),
                                         (content.Paper != null) ? new DevicePaper(content.Paper.Name, content.Paper.Spread.ToDictionary(entry => FindColorant(entry.Colorant), entry => new ColorantSpread(entry.Across, entry.Down, entry.Blur, entry.GapClosing ?? default))) : null);
            }
            catch (Exception e) when (e is JsonException || e is ArgumentException || e is InvalidOperationException || e is NullReferenceException) {
                throw new InvalidDataException(string.Format("'{0}' is not a device profile.", fileName), e);
            }
        }

        private static Colorant FindColorant(string name)
        {
            return Colorant.ProcessColorants.First(colorant => colorant.Name == name);
        }

        // Write the device profile into a file, whose folder is made when it does not exist.
        // fileName: the file.
        public void Write(string fileName)
        {
            Content content = new Content {
                Name = Name,
                SamplesPerInchAcross = SamplesPerInchAcross,
                SamplesPerInchDown = SamplesPerInchDown,
                Colorants = Colorants.Select(colorant => new ColorantContent { Name = colorant.Name }).ToList(),
                Paper = !IsMeasured ? null : new PaperContent {
                    Name = Paper.Name,
                    Spread = Colorants.Select(colorant => (Name: colorant.Name, Spread: Paper.GetSpread(colorant))).Select(entry => new SpreadContent {
                        Colorant = entry.Name, Across = entry.Spread.Across, Down = entry.Spread.Down, Blur = entry.Spread.Blur, GapClosing = (entry.Spread.GapClosing != default) ? entry.Spread.GapClosing : null
                    }).ToList()
                }
            };
            Directory.CreateDirectory(Path.GetDirectoryName(fileName));
            File.WriteAllText(fileName, JsonSerializer.Serialize(content, jsonOptions));
        }

        public bool Equals(DeviceProfile other)
        {
            return other != null && name == other.name && SamplesPerInchAcross == other.SamplesPerInchAcross && SamplesPerInchDown == other.SamplesPerInchDown
                && Colorants.SequenceEqual(other.Colorants) && Paper.Equals(other.Paper);
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as DeviceProfile);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(name, SamplesPerInchAcross, SamplesPerInchDown, Colorants.Count, Paper);
        }

        // The content of the file of a device profile.
        private sealed class Content
        {
            public string Name { get; set; }
            public int SamplesPerInchAcross { get; set; }
            public int SamplesPerInchDown { get; set; }
            public List<ColorantContent> Colorants { get; set; }
            public PaperContent Paper { get; set; }         // Null when the spread of the device is not measured.
        }

        // A colorant in the file of a device profile.
        private sealed class ColorantContent
        {
            public string Name { get; set; }
        }

        // A paper in the file of a device profile, and the spread of a colorant on it, in micrometers.
        private sealed class PaperContent
        {
            public string Name { get; set; }
            public List<SpreadContent> Spread { get; set; }
        }

        private sealed class SpreadContent
        {
            public string Colorant { get; set; }
            public float Across { get; set; }
            public float Down { get; set; }
            public float? Blur { get; set; }                // Null for the usual blur.
            public GapClosing? GapClosing { get; set; }     // Null when the gaps close by the spread of their edges only.
        }
    }
}
