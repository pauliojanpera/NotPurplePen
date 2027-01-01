// RecipeFolderTests.cs
//
// Tests of the folder of the files in the recipe panel: the base folder and the path from it.

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Selects the folder of a recipe as the user does, runs the recipe, and reads where its files went. The recipe exports a GPX file, whose name is that
    /// of the event.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class RecipeFolderTests : RecipePanelTestBase
    {
        private OutputFolderTabViewModel Folder => Panel.DestinationTab.Files.Folder;

        // The path of the first file, which the step tells.
        private string FirstFile => Panel.DestinationTab.Files.FirstFile;

        // The folder that has the folder of the event.
        private string FolderAbove => Path.GetDirectoryName(openEvent.Folder)!;

        /// <summary>
        /// The same recipe writes the files of two events into a folder beside that of each event, and then beside the folder of the map of each.
        /// </summary>
        [Test]
        public async Task SameRecipeWritesBesideEachEvent()
        {
            SelectRecipe(PrintContent.CourseData, PrintFormat.Gpx, Array.Empty<RecipeQuestion>());
            foreach ((BaseFolder baseFolder, string path) in new[] { (BaseFolder.EventFile, "../Print/GPS"), (BaseFolder.MapFile, "../Print of maps") }) {
                Panel.EditCommand.Execute(null);
                Folder.BaseFolderIndex = (int)baseFolder;
                Folder.FolderPath = path;
                Panel.SaveCommand.Execute(null);
                await OpenEventAsync(openEvent.Folder);
                await RunAsync();
                await OpenAutumnAsync();
                await RunAsync();
            }
            Assert.That(ExportedFiles, Is.EqualTo(new[] { "Autumn/Events/Print/GPS/Autumn.gpx", "Autumn/Maps/Print of maps/Autumn.gpx", "Print of maps/GRC.gpx", "Print/GPS/GRC.gpx" }));
        }

        /// <summary>
        /// Between the folders of the event and of the map, the path stays and the files go to another place. To another folder and from it, the path changes and
        /// the files go where they went. The list of the steps tells the path before the base folder.
        /// </summary>
        [Test]
        public async Task ChangeOfTheBaseFolderKeepsThePathOrThePlace()
        {
            SelectRecipe(PrintContent.CourseData, PrintFormat.Gpx, Array.Empty<RecipeQuestion>());
            await OpenAutumnAsync();
            string ofEvent = Path.Combine(FolderAbove, "Autumn", "Events", "Print"), ofMap = Path.Combine(FolderAbove, "Autumn", "Maps", "Print"), fromEventToMap = Path.Combine("..", "..", "Maps", "Print");
            Panel.EditCommand.Execute(null);
            Folder.FolderPath = Path.Combine("..", "Print");
            await AssertGoesToAsync(ofEvent, Folder.FolderPath, "PrintAndExport_eventFileFolder");

            await ChangeAsync(BaseFolder.MapFile, ofMap, Path.Combine("..", "Print"), "PrintAndExport_mapFileFolder");
            await ChangeAsync(BaseFolder.Other, ofMap, ofMap);
            await ChangeAsync(BaseFolder.EventFile, ofMap, fromEventToMap, "PrintAndExport_eventFileFolder");
            await ChangeAsync(BaseFolder.Other, ofMap, ofMap);
            await ChangeAsync(BaseFolder.MapFile, ofMap, Path.Combine("..", "Print"), "PrintAndExport_mapFileFolder");
            await ChangeAsync(BaseFolder.EventFile, ofEvent, Path.Combine("..", "Print"), "PrintAndExport_eventFileFolder");

            async Task ChangeAsync(BaseFolder baseFolder, string place, params string[] answer)
            {
                Panel.EditCommand.Execute(null);
                Folder.BaseFolderIndex = (int)baseFolder;
                await AssertGoesToAsync(place, answer);
            }

            async Task AssertGoesToAsync(string place, params string[] answer)
            {
                Assert.That(Folder.FolderPath, Is.EqualTo(answer[0]));
                Assert.That(Folder.FolderQuestion.DescribeAnswer().Select(text => text.ToString()), Is.EqualTo(answer));
                await RunAsync();
                Assert.That(Panel.Notice, Is.EqualTo(new TextReference("Recipe_fileIsWritten", Path.Combine(place, "Autumn.gpx"))));
                File.Delete(Path.Combine(place, "Autumn.gpx"));
            }
        }

        /// <summary>
        /// The user selects a folder in the base folder, beside it and the base folder itself, as the folder picker gives them, and the path starts from the base
        /// folder. On another drive, the folder is another one. The picker opens in the base folder, or in the present path of another folder.
        /// </summary>
        [Test]
        public async Task SelectedFolderGivesAPathFromTheBaseFolder()
        {
            SelectRecipe(PrintContent.CourseData, PrintFormat.Gpx, Array.Empty<RecipeQuestion>());
            Panel.EditCommand.Execute(null);
            foreach (BaseFolder baseFolder in new[] { BaseFolder.EventFile, BaseFolder.MapFile }) {
                Folder.BaseFolderIndex = (int)baseFolder;
                await SelectAsync(Path.Combine(openEvent.Folder, "Exported"), baseFolder, "Exported", "Event/Exported/GRC.gpx");
                await SelectAsync(Path.Combine(FolderAbove, "Print"), baseFolder, Path.Combine("..", "Print"), "Print/GRC.gpx");
                await SelectAsync(openEvent.Folder, baseFolder, "", "Event/GRC.gpx");
                Assert.That(Folder.FindFolderToOpen(), Is.EqualTo(openEvent.Folder));
            }

            string onAnotherDrive = OperatingSystem.IsWindows() ? "Q:\\Print" : Path.Combine(FolderAbove, "Print");
            if (!OperatingSystem.IsWindows())
                Folder.BaseFolderIndex = (int)BaseFolder.Other;     // The folders of Linux and macOS have one root.
            Folder.FolderPath = onAnotherDrive;
            Folder.SettlePath();
            Assert.That((Folder.BaseFolderIndex, Folder.FolderPath), Is.EqualTo(((int)BaseFolder.Other, onAnotherDrive)));
            Assert.That(Panel.Recipe.RouteSettings.OutputFolder, Is.EqualTo(new OutputFolder(BaseFolder.Other, onAnotherDrive)));

            await SelectAsync(Path.Combine(FolderAbove, "Print"), BaseFolder.Other, Path.Combine(FolderAbove, "Print"), "Print/GRC.gpx");
            Assert.That(Folder.FindFolderToOpen(), Is.EqualTo(Path.Combine(FolderAbove, "Print")));
            Folder.FolderPath = Path.Combine(FolderAbove, "Print", "missing", "too");
            Assert.That(Folder.FindFolderToOpen(), Is.EqualTo(Path.Combine(FolderAbove, "Print")), "the nearest one above it");
            foreach (string path in new[] { "", "Print" }) {
                Folder.FolderPath = path;
                Assert.That(Folder.FindFolderToOpen(), Is.Null);
            }

            async Task SelectAsync(string selected, BaseFolder baseFolder, string path, string file)
            {
                Folder.FolderPath = selected;
                Folder.SettlePath();
                Assert.That((Folder.BaseFolderIndex, Folder.FolderPath), Is.EqualTo(((int)baseFolder, path)));
                await RunAsync();
                Assert.That(ExportedFiles, Is.EqualTo(new[] { file }));
                File.Delete(Path.Combine(FolderAbove, file));
                Panel.EditCommand.Execute(null);
            }
        }

        /// <summary>
        /// The panel tells the whole path of the first file, and that the export makes the folder. The export makes it. A missing path prevents the export, and so
        /// does one that is not absolute, and the panel then tells neither of them.
        /// </summary>
        [Test]
        public async Task ExportMakesTheFolderAndAMissingPathPreventsIt()
        {
            SelectRecipe(PrintContent.CourseData, PrintFormat.Gpx, Array.Empty<RecipeQuestion>());
            Panel.EditCommand.Execute(null);
            Assert.That(FirstFile, Is.Empty, "the user sees another step");
            Panel.SelectedStep = Step(RecipeStep.Destination);
            Assert.That((FirstFile, Folder.IsNew, Folder.PathPlaceholder?.Key), Is.EqualTo((Path.Combine(openEvent.Folder, "GRC.gpx"), false, "PrintAndExport_optionalPath")));
            Folder.FolderPath = "../Print/GPS";
            string folder = Path.Combine(FolderAbove, "Print", "GPS"), file = Path.Combine(folder, "GRC.gpx");
            Assert.That((FirstFile, Folder.IsNew, Directory.Exists(folder)), Is.EqualTo((file, true, false)));

            Folder.BaseFolderIndex = (int)BaseFolder.Other;
            Assert.That((Folder.FolderPath, FirstFile, Folder.IsNew, Folder.PathPlaceholder), Is.EqualTo((folder, file, true, (TextReference?)null)));
            await RunAsync();
            Assert.That(ExportedFiles, Is.EqualTo(new[] { "Print/GPS/GRC.gpx" }));
            Panel.EditCommand.Execute(null);
            Assert.That((FirstFile, Folder.IsNew, Panel.DestinationTab.Files.ExistingFiles.Single()), Is.EqualTo((file, false, "GRC.gpx")));

            foreach ((string path, string obstacle) in new[] { ("", MiscText.NoFolderSelected), ("Print", string.Format(MiscText.FolderPathIsNotAbsolute, openEvent.Folder)) }) {
                Folder.FolderPath = path;
                Assert.That((FirstFile, Folder.IsNew), Is.EqualTo(("", false)));
                await RunAsync();
                Assert.That((Panel.IsShown, Panel.IsAsking, Panel.RunCommand.CanExecute(null)), Is.EqualTo((true, true, false)));
                Assert.That(Panel.Findings, Is.EqualTo(new[] { new OutputFinding(TextReference.Literal(obstacle), IsObstacle: true, IsOfMapColorIdentification: false) }));
                Panel.HideCommand.Execute(null);
                Panel.EditCommand.Execute(null);
            }
            Folder.FolderPath = "";
            Assert.That(Folder.FolderQuestion.DescribeAnswer().Select(text => text.ToString()), Is.EqualTo(new[] { "PrintAndExport_noFolder" }));
            UserInterfaceTexts.AssertExist(Folder.FolderQuestion.DescribeAnswer());
        }

        /// <summary>
        /// The panel follows the path while the user writes it. An obstacle goes away as soon as the path is absolute, and the files go to the absolute path also
        /// before it becomes one from the base folder.
        /// </summary>
        [Test]
        public async Task PanelFollowsThePathThatTheUserWrites()
        {
            SelectRecipe(PrintContent.CourseData, PrintFormat.Gpx, new[] { RecipeQuestion.Folder });
            await RunAsync();
            Folder.BaseFolderIndex = (int)BaseFolder.Other;
            string folder = Path.Combine(FolderAbove, "Print");
            foreach ((string written, bool canRun) in new[] { ("", false), ("P", false), (folder, true) }) {
                Folder.FolderPath = written;
                Assert.That((Panel.RunCommand.CanExecute(null), Folder.IsNew, Step(RecipeStep.Destination).Obstacle == null), Is.EqualTo((canRun, canRun, canRun)), written);
            }

            Folder.FolderPath = "";
            Folder.BaseFolderIndex = (int)BaseFolder.EventFile;
            Folder.FolderPath = folder;
            Assert.That((Folder.FolderPath, FirstFile), Is.EqualTo((folder, Path.Combine(folder, "GRC.gpx"))));
            await Panel.RunCommand.ExecuteAsync(null);
            Assert.That(ExportedFiles, Is.EqualTo(new[] { "Print/GRC.gpx" }));
            Folder.SettlePath();
            Assert.That(Folder.FolderPath, Is.EqualTo(Path.Combine("..", "Print")));
        }

        /// <summary>
        /// A recipe asks the folder without the connection. The base folder and the path have one flag, and the step Destination has no other question at the
        /// run. The answer is no change of the recipe, which suggests it at the next run.
        /// </summary>
        [Test]
        public async Task RecipeAsksTheFolderWithoutTheConnection()
        {
            SelectRecipe(PrintContent.CourseData, PrintFormat.Gpx, Array.Empty<RecipeQuestion>());
            Panel.EditCommand.Execute(null);
            Assert.That((Folder.FolderQuestion.FollowsMainQuestion, Folder.FolderQuestion.IsAsked), Is.EqualTo((true, false)));
            Folder.FolderQuestion.IsAsked = true;
            Panel.SaveCommand.Execute(null);
            Assert.That(Step(RecipeStep.Destination).Summary.Select(text => text.ToString()), Is.EqualTo(new[] { "Recipe_questionsAreAsked(RecipeQuestion_Folder)", "PrintAndExport_device_None", "PrintAndExport_connection_File", "Recipe_SingleFileInSummary", "GRC" }));

            await RunAsync();
            Assert.That(ShownQuestions, Is.EqualTo(new[] { RecipeQuestion.Folder }));
            Assert.That((Panel.SelectedStep, Panel.DestinationTab.ConnectionQuestion.IsShown, Panel.DestinationTab.PartOfConnectionAlone), Is.EqualTo(((RecipePanelStepViewModel)Step(RecipeStep.Destination), false, (PrintAndExportTabViewModel?)Panel.DestinationTab.Files)));
            Folder.FolderPath = "../Print";
            Folder.BaseFolderIndex = (int)BaseFolder.MapFile;
            await Panel.RunCommand.ExecuteAsync(null);
            Assert.That(ExportedFiles, Is.EqualTo(new[] { "Print/GRC.gpx" }));
            Assert.That((Panel.IsShown, IsChanged), Is.EqualTo((false, false)));

            openEvent.RestartUserSettings();
            Assert.That(Saved("user:" + Name).RouteSettings.OutputFolder, Is.EqualTo(new OutputFolder(BaseFolder.MapFile, "../Print")));
            await RunAsync();
            Assert.That((Folder.BaseFolderIndex, Folder.FolderPath), Is.EqualTo(((int)BaseFolder.MapFile, "../Print")));
        }

        /// <summary>A new recipe has no folder before the user has selected files as the connection, and a direct connection has none.</summary>
        [Test]
        public void FolderComesWithTheFiles()
        {
            Window.NewRecipeCommand.Execute(null);
            Assert.That(Folder.IsShown, Is.False);
            Panel.Find(DeviceConnection.File).Select();
            Assert.That((Folder.IsShown, Folder.FolderQuestion.IsAsked), Is.EqualTo((true, false)));
            Panel.Find(DeviceConnection.Direct).Select();
            Assert.That(Folder.IsShown, Is.False);
        }

        // ===== Helpers =====

        // The GPX files, by their paths from the folder above that of the event.
        private string[] ExportedFiles => Directory.GetFiles(FolderAbove, "*.gpx", SearchOption.AllDirectories).Select(file => Path.GetRelativePath(FolderAbove, file).Replace('\\', '/')).Order(StringComparer.Ordinal).ToArray();

        private async Task RunAsync()
        {
            Panel.HideCommand.Execute(null);
            await Window.RunRecipeCommand.ExecuteAsync(null);
        }

        // Opens the first event of a folder.
        private async Task OpenEventAsync(string folder)
        {
            Assert.That(await openEvent.Controller.LoadNewFile(Directory.GetFiles(folder, "*.ppen").Single()), Is.True);
            Window.UpdateStateOnIdle();
        }

        // Opens another event, whose map is in another folder.
        private async Task OpenAutumnAsync()
        {
            string folder = Path.Combine(FolderAbove, "Autumn", "Events", "Autumn"), maps = Path.Combine(FolderAbove, "Autumn", "Maps", "Autumn");
            if (!Directory.Exists(folder)) {
                Directory.CreateDirectory(folder);
                Directory.CreateDirectory(maps);
                File.Copy(Path.Combine(openEvent.Folder, "GRC-Jan2017.ocd"), Path.Combine(maps, "GRC-Jan2017.ocd"));
                File.WriteAllText(Path.Combine(folder, "Autumn.ppen"), File.ReadAllText(Path.Combine(openEvent.Folder, "GRC.ppen")).Replace(">GRC-Jan2017.ocd<", ">../../Maps/Autumn/GRC-Jan2017.ocd<"));
            }
            await OpenEventAsync(folder);
        }
    }
}
