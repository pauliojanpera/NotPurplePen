using System;
using System.Collections.Generic;
using System.IO;

namespace PurplePen
{
    // The device profiles of the user. Each is a file of its own in a folder beside the file of the user settings, which
    // name the file of the target device (UserSettings.TargetDeviceProfile).
    public static class DeviceProfiles
    {
        private const string FileExtension = ".json";

        // The folder of the device profiles, which exists when the user has defined a device.
        public static string Folder
        {
            get { return Path.Combine(Path.GetDirectoryName(UserSettings.SettingsPath), "DeviceProfiles"); }
        }

        // Read the device profiles of the folder, by the names of their files. A file that holds no device profile is left
        // out.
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

        // Read the target device of the user settings. It is the default device when they name no file, or a file that holds
        // no device profile.
        public static DeviceProfile ReadTargetDevice()
        {
            string fileName = UserSettings.Current.TargetDeviceProfile;
            return ((fileName != null) ? TryRead(fileName) : null) ?? DeviceProfile.Default;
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
