using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

using PurplePen.MapModel;

namespace PurplePen
{
    // The device profile of a target device, a printer that takes samples of 1 bit: its name, its resolution in samples to
    // an inch, across and down, and the process colorants that it prints. The device profile is a file of its own, as it
    // belongs to the device and not to a map or an event. It does not change after it is made, and two are equal when they
    // tell the same.
    public sealed class DeviceProfile : IEquatable<DeviceProfile>
    {
        // The device whose TIFFs the print queue of orienteering-tools takes (ExportBitmap), which is the target device until the
        // user defines one.
        public static readonly DeviceProfile Default =
            new DeviceProfile("CMYK 1200 × 600", ExportBitmap.QueueSamplesPerInchAcross, ExportBitmap.QueueSamplesPerInchDown, Colorant.ProcessColorants);

        private static readonly JsonSerializerOptions jsonOptions = new JsonSerializerOptions {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };

        // Make a device profile.
        // name: the name of the device.
        // samplesPerInchAcross, samplesPerInchDown: the resolution. The higher of the two is a multiple of the other, so
        //   that the samples divide squares.
        // colorants: the process colorants that the device prints, each once.
        public DeviceProfile(string name, int samplesPerInchAcross, int samplesPerInchDown, IEnumerable<Colorant> colorants)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("A device has a name.", nameof(name));
            if (samplesPerInchAcross <= 0 || samplesPerInchDown <= 0 || (samplesPerInchAcross % samplesPerInchDown != 0 && samplesPerInchDown % samplesPerInchAcross != 0))
                throw new ArgumentException("The higher of the resolutions across and down is a multiple of the other.");
            List<Colorant> given = colorants.ToList();
            if (given.Count == 0 || given.Any(colorant => !colorant.IsProcessColorant) || given.Distinct().Count() != given.Count)
                throw new ArgumentException("A device prints process colorants, each once.", nameof(colorants));

            Name = name;
            SamplesPerInchAcross = samplesPerInchAcross;
            SamplesPerInchDown = samplesPerInchDown;
            Colorants = Colorant.ProcessColorants.Where(given.Contains).ToList().AsReadOnly();
        }

        // The name of the device.
        public string Name { get; }

        // The samples to an inch, across and down.
        public int SamplesPerInchAcross { get; }
        public int SamplesPerInchDown { get; }

        // The process colorants that the device prints, in the order of the process colorants.
        public IReadOnlyList<Colorant> Colorants { get; }

        // Read a device profile from its file. Throws InvalidDataException for a file that holds none.
        // fileName: the file.
        public static DeviceProfile Read(string fileName)
        {
            try {
                Content content = JsonSerializer.Deserialize<Content>(File.ReadAllText(fileName), jsonOptions);
                return new DeviceProfile(content.Name, content.SamplesPerInchAcross, content.SamplesPerInchDown,
                                         content.Colorants.Select(entry => Colorant.ProcessColorants.First(colorant => colorant.Name == entry.Name)));
            }
            catch (Exception e) when (e is JsonException || e is ArgumentException || e is InvalidOperationException || e is NullReferenceException) {
                throw new InvalidDataException(string.Format("'{0}' is not a device profile.", fileName), e);
            }
        }

        // Write the device profile into a file, whose folder is made when it does not exist.
        // fileName: the file.
        public void Write(string fileName)
        {
            Content content = new Content {
                Name = Name,
                SamplesPerInchAcross = SamplesPerInchAcross,
                SamplesPerInchDown = SamplesPerInchDown,
                Colorants = Colorants.Select(colorant => new ColorantContent { Name = colorant.Name }).ToList()
            };
            Directory.CreateDirectory(Path.GetDirectoryName(fileName));
            File.WriteAllText(fileName, JsonSerializer.Serialize(content, jsonOptions));
        }

        public bool Equals(DeviceProfile other)
        {
            return other != null && Name == other.Name && SamplesPerInchAcross == other.SamplesPerInchAcross && SamplesPerInchDown == other.SamplesPerInchDown
                && Colorants.SequenceEqual(other.Colorants);
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as DeviceProfile);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Name, SamplesPerInchAcross, SamplesPerInchDown, Colorants.Count);
        }

        // The content of the file of a device profile.
        private sealed class Content
        {
            public string Name { get; set; }
            public int SamplesPerInchAcross { get; set; }
            public int SamplesPerInchDown { get; set; }
            public List<ColorantContent> Colorants { get; set; }
        }

        // A colorant in the file of a device profile.
        private sealed class ColorantContent
        {
            public string Name { get; set; }
        }
    }
}
