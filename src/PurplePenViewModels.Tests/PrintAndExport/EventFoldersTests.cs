// EventFoldersTests.cs
//
// Tests of the paths from the folders of an event to the folder of the files.

using System;
using System.IO;
using NUnit.Framework;
using PurplePen;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Gives a folder paths and base folders as the user does, and reads where the files then go. The folders need not exist. The paths of the
    /// tests have the separators of Linux, and on Windows an absolute one is on the drive C.
    /// </summary>
    [TestFixture]
    public class EventFoldersTests
    {
        private static readonly EventFolders folders = new EventFolders(Native("/Events/Lord Hill/Lord Hill.ppen"), Native("/Maps/Lord Hill/Lord Hill.ocd"));

        /// <summary>
        /// The user writes or selects a path. A path from the base folder stays as it is, and an absolute one becomes one from the base folder. An empty path is
        /// the base folder itself.
        /// </summary>
        /// <param name="written">What the user writes.</param>
        /// <param name="path">The path of the folder.</param>
        /// <param name="place">Where the files go.</param>
        [TestCase("", "", "/Events/Lord Hill")]
        [TestCase("Exported/PDF", "Exported/PDF", "/Events/Lord Hill/Exported/PDF")]
        [TestCase("./Exported/", "./Exported/", "/Events/Lord Hill/Exported")]
        [TestCase(" ../Press ", "../Press", "/Events/Press")]
        [TestCase("../../../..", "../../../..", "/")]
        [TestCase("/Events/Lord Hill", "", "/Events/Lord Hill")]
        [TestCase("/Events/Lord Hill/Exported/PDF/", "Exported/PDF", "/Events/Lord Hill/Exported/PDF")]
        [TestCase("/Events/Press", "../Press", "/Events/Press")]
        [TestCase("/Events/Lord Hill 2", "../Lord Hill 2", "/Events/Lord Hill 2")]
        [TestCase("/Maps/Press", "../../Maps/Press", "/Maps/Press")]
        [TestCase("/", "../..", "/")]
        public void PathStartsFromTheBaseFolder(string written, string path, string place)
        {
            OutputFolder folder = folders.ChangePath(new OutputFolder(BaseFolder.EventFile, "former"), Native(written));
            Assert.That((folder.BaseFolder, folder.Path, folders.Find(folder)), Is.EqualTo((BaseFolder.EventFile, Native(path), Native(place))));
            Assert.That(folders.Find(new OutputFolder(BaseFolder.EventFile, Native(written.Trim()))), Is.EqualTo(Native(place)), "the change of the path does not move the files");
        }

        /// <summary>
        /// On another drive or on a server, there is no path from the folder of the event or of the map, so the path is that of another folder. On the drive
        /// of the base folder, the letter case has no meaning, and a path from the root of the drive is absolute.
        /// </summary>
        /// <param name="written">What the user writes or selects.</param>
        /// <param name="baseFolder">The base folder after it.</param>
        /// <param name="path">The path after it.</param>
        /// <param name="place">Where the files go.</param>
        [Platform("Win")]
        [TestCase(@"D:\Print\", BaseFolder.Other, @"D:\Print", @"D:\Print")]
        [TestCase(@"D:\", BaseFolder.Other, @"D:\", @"D:\")]
        [TestCase(@"\\server\maps\Print", BaseFolder.Other, @"\\server\maps\Print", @"\\server\maps\Print")]
        [TestCase(@"c:\events\LORD HILL\Exported", BaseFolder.EventFile, "Exported", @"C:\Events\Lord Hill\Exported")]
        [TestCase(@"\Maps\Press", BaseFolder.EventFile, @"..\..\Maps\Press", @"C:\Maps\Press")]
        [TestCase("Exported/PDF", BaseFolder.EventFile, "Exported/PDF", @"C:\Events\Lord Hill\Exported\PDF")]
        public void FolderOnAnotherDriveIsAnotherFolder(string written, BaseFolder baseFolder, string path, string place)
        {
            OutputFolder folder = folders.ChangePath(new OutputFolder(BaseFolder.EventFile, "former"), written);
            Assert.That((folder, folders.Find(folder)), Is.EqualTo((new OutputFolder(baseFolder, path), place)));
        }

        /// <summary>The path of another folder stays as the user writes it. The files go nowhere when it is not absolute.</summary>
        /// <param name="written">What the user writes.</param>
        /// <param name="place">Where the files go, or null.</param>
        [TestCase("/Maps/../Print/", "/Print")]
        [TestCase("/Events/Lord Hill", "/Events/Lord Hill")]
        [TestCase("Print", null)]
        [TestCase("../Print", null)]
        [TestCase("", null)]
        public void PathOfAnotherFolderIsAbsolute(string written, string? place)
        {
            OutputFolder folder = folders.ChangePath(new OutputFolder(BaseFolder.Other, ""), Native(written));
            Assert.That((folder.BaseFolder, folder.Path, folders.Find(folder)), Is.EqualTo((BaseFolder.Other, Native(written), (place != null) ? Native(place) : null)));
        }

        /// <summary>
        /// The path stays the same between the folders of the event and of the map, so the files go beside the other one. To another folder and from it, the path
        /// changes, and the files go where they went.
        /// </summary>
        [Test]
        public void BaseFolderChangesThePathOrThePlace()
        {
            OutputFolder folder = new OutputFolder(BaseFolder.EventFile, Native("../Press"));
            Change(BaseFolder.EventFile, "../Press", "/Events/Press");
            Change(BaseFolder.MapFile, "../Press", "/Maps/Press");
            Change(BaseFolder.Other, "/Maps/Press", "/Maps/Press");
            Change(BaseFolder.EventFile, "../../Maps/Press", "/Maps/Press");
            Change(BaseFolder.Other, "/Maps/Press", "/Maps/Press");
            Change(BaseFolder.MapFile, "../Press", "/Maps/Press");
            Change(BaseFolder.EventFile, "../Press", "/Events/Press");

            folder = new OutputFolder(BaseFolder.EventFile, "");
            Change(BaseFolder.Other, "/Events/Lord Hill", "/Events/Lord Hill");
            Change(BaseFolder.EventFile, "", "/Events/Lord Hill");

            void Change(BaseFolder baseFolder, string path, string place)
            {
                folder = folders.ChangeBaseFolder(folder, baseFolder);
                Assert.That((folder.BaseFolder, folder.Path, folders.Find(folder)), Is.EqualTo((baseFolder, Native(path), Native(place))));
            }
        }

        /// <summary>The path becomes empty when the other folder has no place, or one that is on another drive. The same base folder changes nothing.</summary>
        [Test]
        public void PathBecomesEmptyWhenThereIsNone()
        {
            foreach (string path in OperatingSystem.IsWindows() ? new[] { "", "Print", @"\Print", @"D:\Print" } : new[] { "", "Print", "../Print" }) {
                OutputFolder other = new OutputFolder(BaseFolder.Other, path);
                Assert.That(folders.ChangeBaseFolder(other, BaseFolder.Other), Is.EqualTo(other));
                Assert.That(folders.ChangeBaseFolder(other, BaseFolder.EventFile), Is.EqualTo(new OutputFolder(BaseFolder.EventFile, "")), path);
                Assert.That(folders.ChangeBaseFolder(other, BaseFolder.MapFile), Is.EqualTo(new OutputFolder(BaseFolder.MapFile, "")), path);
            }
        }

        /// <summary>An event without a map has its own folder in place of that of the map.</summary>
        [Test]
        public void FolderOfTheEventStandsForThatOfAMissingMap()
        {
            EventFolders withoutMap = new EventFolders(Native("/Events/Lord Hill/Lord Hill.ppen"), null);
            Assert.That((withoutMap.Find(BaseFolder.MapFile), withoutMap.Find(BaseFolder.Other)), Is.EqualTo((Native("/Events/Lord Hill"), (string?)null)));
            Assert.That(withoutMap.Find(new OutputFolder(BaseFolder.MapFile, "Print")), Is.EqualTo(Native("/Events/Lord Hill/Print")));
        }

        // Gives a path the separators of the platform, and an absolute one the drive C on Windows.
        private static string Native(string path)
        {
            return (OperatingSystem.IsWindows() && path.StartsWith('/') ? "C:" : "") + path.Replace('/', Path.DirectorySeparatorChar);
        }
    }
}
