using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PurplePen
{
    // The device profiles: those that the application has, and those of the user. Each of the user is a file of its own in a folder beside the
    // file of the user settings. The settings of a route name the target device by the identifier of a device of the application, or by the
    // file of one of the user (RouteSettings.TargetDevice).
    public static class DeviceProfiles
    {
        // The identifiers of the devices of the application.
        public const string DefaultId = "generic-laser-printer", BrotherMfcL9550CdwId = "brother-mfc-l9550cdw";

        private const string FileExtension = ".json";

        // The devices of the application by their identifiers, the default device first.
        public static IReadOnlyList<KeyValuePair<string, DeviceProfile>> OfApplication { get; } = new[] {
            KeyValuePair.Create(DefaultId, DeviceProfile.Default), KeyValuePair.Create(BrotherMfcL9550CdwId, DeviceProfile.BrotherMfcL9550Cdw),
        };

        // The folder of the device profiles, which exists when the user has defined a device.
        public static string Folder
        {
            get { return Path.Combine(Path.GetDirectoryName(UserSettings.SettingsPath), "DeviceProfiles"); }
        }

        // Read the device profiles of the user, by the names of their files. A file that holds no device profile is left out.
        public static Dictionary<string, DeviceProfile> ReadAll()
        {
            Dictionary<string, DeviceProfile> profiles = new Dictionary<string, DeviceProfile>();
            if (Directory.Exists(Folder)) {
                foreach (string path in Directory.EnumerateFiles(Folder, "*" + FileExtension)) {
                    DeviceProfile profile = TryRead(Path.GetFileName(path));
                    if (profile != null)
                        profiles.Add(Path.GetFileName(path), profile);
                }
            }
            return profiles;
        }

        // Find a device by its identifier, or by the name of its file. Returns null when there is no such device.
        // id: the identifier or the name of the file, or null for the default device.
        public static DeviceProfile Find(string id)
        {
            return OfApplication.FirstOrDefault(device => device.Key == (id ?? DefaultId)).Value ?? TryRead(id);
        }

        // Write a device profile into the folder. Returns the name of its file.
        // profile: the device profile.
        // fileName: the name of the file, or null for a new file with the name of the device.
        public static string Write(DeviceProfile profile, string fileName = null)
        {
            fileName ??= MakeFileName(profile.Name);
            profile.Write(Path.Combine(Folder, fileName));
            return fileName;
        }

        // Delete a device profile from the folder.
        // fileName: the name of its file.
        public static void Delete(string fileName)
        {
            File.Delete(Path.Combine(Folder, fileName));
        }

        // Read a device profile of the folder, or null when the file does not exist or holds none.
        // fileName: the name of the file.
        private static DeviceProfile TryRead(string fileName)
        {
            try {
                return DeviceProfile.Read(Path.Combine(Folder, fileName));
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException) {
                return null;
            }
        }

        // Make the name of a new file from the name of its device, with a number when the folder has a file of that name.
        // deviceName: the name of the device.
        private static string MakeFileName(string deviceName)
        {
            string name = Util.FilterInvalidPathChars(deviceName).Trim();
            string fileName = name + FileExtension;
            for (int number = 2; File.Exists(Path.Combine(Folder, fileName)); ++number)
                fileName = name + " " + number + FileExtension;
            return fileName;
        }
    }
}
