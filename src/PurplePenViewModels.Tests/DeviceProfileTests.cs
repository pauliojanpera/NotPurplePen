// DeviceProfileTests.cs
//
// Tests the device profile of a target device: what a device can have, its file, and the folder of the files of the
// user.

using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Tests DeviceProfile and DeviceProfiles. Each test has user settings of its own, in a settings file in a folder of
    /// its own, beside which the device profiles are.
    /// </summary>
    [TestFixture, NonParallelizable]
    public class DeviceProfileTests
    {
        private UserSettingsOfTest settings = null!;

        /// <summary>Makes the user settings of the test.</summary>
        [SetUp]
        public void Initialize()
        {
            settings = new UserSettingsOfTest();
        }

        /// <summary>Puts the user settings of the other tests back.</summary>
        [TearDown]
        public void CleanUp()
        {
            settings.Dispose();
        }

        /// <summary>The device profile that is read from a file is the one that was written into it.</summary>
        [Test]
        public void FileGivesTheDeviceProfileThatWasWritten()
        {
            DeviceProfile profile = new DeviceProfile("Kirjuri \"4\" × 1", 2400, 600, new[] { Colorant.Black, Colorant.Cyan });
            string fileName = Path.Combine(settings.Folder, "new folder", "profile.json");
            profile.Write(fileName);

            DeviceProfile read = DeviceProfile.Read(fileName);
            Assert.That(read, Is.EqualTo(profile));
            Assert.That(read.GetHashCode(), Is.EqualTo(profile.GetHashCode()));
            Assert.That(read.Name, Is.EqualTo("Kirjuri \"4\" × 1"));
            Assert.That((read.SamplesPerInchAcross, read.SamplesPerInchDown), Is.EqualTo((2400, 600)));
            Assert.That(read.Colorants, Is.EqualTo(new[] { Colorant.Cyan, Colorant.Black }), "in the order of the process colorants");
        }

        /// <summary>The file has the name, the resolution and the colorants, and a field that is not known is left out.</summary>
        [Test]
        public void FileHasTheNameTheResolutionAndTheColorants()
        {
            string fileName = Path.Combine(settings.Folder, "profile.json");
            File.WriteAllText(fileName, "{\n" +
                "  \"name\": \"Device\",\n" +
                "  \"samplesPerInchAcross\": 600,\n" +
                "  \"samplesPerInchDown\": 1200,\n" +
                "  \"colorants\": [ { \"name\": \"Black\", \"transferCurve\": [ 0, 1 ] } ],\n" +
                "  \"margins\": 4.2\n" +
                "}\n");
            Assert.That(DeviceProfile.Read(fileName), Is.EqualTo(new DeviceProfile("Device", 600, 1200, new[] { Colorant.Black })));
        }

        /// <summary>A file that holds no device profile is an error that names the file.</summary>
        /// <param name="content">The content of the file.</param>
        [TestCase("", TestName = "InvalidFile(empty)")]
        [TestCase("null", TestName = "InvalidFile(null)")]
        [TestCase("{", TestName = "InvalidFile(cut)")]
        [TestCase("{ \"name\": \"Device\" }", TestName = "InvalidFile(name only)")]
        [TestCase("{ \"samplesPerInchAcross\": 600, \"samplesPerInchDown\": 600, \"colorants\": [ { \"name\": \"Black\" } ] }", TestName = "InvalidFile(no name)")]
        [TestCase("{ \"name\": \"Device\", \"samplesPerInchAcross\": 600, \"samplesPerInchDown\": 600 }", TestName = "InvalidFile(no colorants)")]
        [TestCase("{ \"name\": \"Device\", \"samplesPerInchAcross\": 600, \"samplesPerInchDown\": 600, \"colorants\": [] }", TestName = "InvalidFile(empty colorants)")]
        [TestCase("{ \"name\": \"Device\", \"samplesPerInchAcross\": 600, \"samplesPerInchDown\": 600, \"colorants\": [ { \"name\": \"Purple\" } ] }", TestName = "InvalidFile(unknown colorant)")]
        [TestCase("{ \"name\": \"Device\", \"samplesPerInchAcross\": 1200, \"samplesPerInchDown\": 700, \"colorants\": [ { \"name\": \"Black\" } ] }", TestName = "InvalidFile(resolutions)")]
        public void InvalidFile(string content)
        {
            string fileName = Path.Combine(settings.Folder, "profile.json");
            File.WriteAllText(fileName, content);
            Assert.That(() => DeviceProfile.Read(fileName), Throws.TypeOf<InvalidDataException>().With.Message.Contains(fileName));
        }

        /// <summary>
        /// The folder gives the device profiles by the names of their files, without the files that hold none. A new file has
        /// the name of its device, and a number when there is a file of that name.
        /// </summary>
        [Test]
        public void FolderGivesTheDeviceProfilesByTheirFiles()
        {
            Assert.That(DeviceProfiles.ReadAll(), Is.Empty, "the folder does not exist");

            DeviceProfile first = new DeviceProfile("A/B", 600, 600, Colorant.ProcessColorants), second = new DeviceProfile("A/B", 1200, 600, Colorant.ProcessColorants);
            string firstFile = DeviceProfiles.Write(first), secondFile = DeviceProfiles.Write(second);
            Assert.That((firstFile, secondFile), Is.EqualTo(("A_B.json", "A_B 2.json")));
            File.WriteAllText(Path.Combine(DeviceProfiles.Folder, "other.json"), "{}");
            Assert.That(DeviceProfiles.ReadAll(), Is.EquivalentTo(new Dictionary<string, DeviceProfile> { { firstFile, first }, { secondFile, second } }));

            Assert.That(DeviceProfiles.Write(second, firstFile), Is.EqualTo(firstFile));
            DeviceProfiles.Delete(secondFile);
            Assert.That(DeviceProfiles.ReadAll(), Is.EquivalentTo(new Dictionary<string, DeviceProfile> { { firstFile, second } }));
        }

        /// <summary>The target device is the one that the user settings name, and otherwise the default device.</summary>
        [Test]
        public void TargetDeviceIsThatOfTheUserSettings()
        {
            Assert.That(DeviceProfiles.ReadTargetDevice(), Is.EqualTo(DeviceProfile.Default), "no target device in the settings");

            DeviceProfile profile = new DeviceProfile("Device", 600, 600, Colorant.ProcessColorants);
            UserSettings.Current.TargetDeviceProfile = DeviceProfiles.Write(profile);
            Assert.That(DeviceProfiles.ReadTargetDevice(), Is.EqualTo(profile));

            File.WriteAllText(Path.Combine(DeviceProfiles.Folder, UserSettings.Current.TargetDeviceProfile), "{}");
            Assert.That(DeviceProfiles.ReadTargetDevice(), Is.EqualTo(DeviceProfile.Default), "a file without a device profile");
            DeviceProfiles.Delete(UserSettings.Current.TargetDeviceProfile);
            Assert.That(DeviceProfiles.ReadTargetDevice(), Is.EqualTo(DeviceProfile.Default), "a file that does not exist");
        }
    }
}
