// OutputFolderTabViewModel.cs
//
// The choice of the folder of the files in the step Destination of the recipe panel, below the destination File: the base folder, and the path
// from it.

using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.Generic;
using System.IO;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The folder of the files. The base folder and the path are the answer to one question, so a change of the one can change the other
    /// (EventFolders).
    /// </summary>
    public partial class OutputFolderTabViewModel : PrintAndExportTabViewModel
    {
        /// <summary>
        /// Creates the choice of an empty recipe panel, for the designer.
        /// </summary>
        public OutputFolderTabViewModel() : this(new RecipePanelViewModel())
        {
        }

        /// <summary>
        /// Creates the choice.
        /// </summary>
        /// <param name="choices">The panel.</param>
        internal OutputFolderTabViewModel(RecipePanelViewModel choices) : base(choices)
        {
            Questions = new[] { FolderQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.Folder, DescribeFolder) };
        }

        /// <summary>Into which folder the files go.</summary>
        public RecipeQuestionViewModel FolderQuestion { get; }

        // The folder. A printer has none, and the view then does not show this part.
        private OutputFolder Folder => Settings.OutputFolder ?? new OutputFolder(BaseFolder.EventFile, "");

        /// <summary>The base folder, an index of BaseFolder.</summary>
        public int BaseFolderIndex
        {
            get => (int)Folder.BaseFolder;
            set => ChangeIndex(BaseFolderIndex, value, newIndex => Settings.OutputFolder = Choices.Folders.ChangeBaseFolder(Folder, (BaseFolder)newIndex));
        }

        /// <summary>
        /// The path from the base folder to the files, or an absolute path with BaseFolder.Other. While the user writes it, it is as it is written, and the
        /// files go there already.
        /// </summary>
        public string FolderPath
        {
            get => Folder.Path;
            set => ChangeChoice(FolderPath, value ?? "", newPath => Settings.OutputFolder = Folder with { Path = newPath });
        }

        /// <summary>
        /// Makes the path one from the base folder, after the user has written it or selected a folder. The files go where they went.
        /// </summary>
        public void SettlePath()
        {
            ChangeChoice(Folder, Choices.Folders.ChangePath(Folder, FolderPath), newFolder => Settings.OutputFolder = newFolder);
        }

        // Is the path one from the folder of the event or of the map? It can be empty, as the files then go to that folder itself.
        private bool HasRelativePath => Folder.BaseFolder != BaseFolder.Other;

        /// <summary>What an empty field of the path tells, or null.</summary>
        public TextReference? PathPlaceholder => HasRelativePath ? ReferToText("optionalPath") : null;

        /// <summary>Whether the field of the view cuts the path. The view tells it.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(WholePath))]
        private bool isPathCut;

        /// <summary>The absolute path of the folder, or empty when the field shows it.</summary>
        public string WholePath => (HasRelativePath || IsPathCut) ? Choices.Folders.Find(Folder) ?? "" : "";

        /// <summary>Whether the folder does not exist, so that the export makes it.</summary>
        public bool IsNew => !Choices.HasObstacle(RecipeQuestion.Folder) && Choices.Folders.Find(Folder) is string path && !Directory.Exists(path);

        /// <summary>
        /// Finds the folder in which the folder picker opens: the base folder, or the path with BaseFolder.Other. The nearest folder above it takes
        /// the place of one that does not exist.
        /// </summary>
        /// <returns>The folder, or null when there is none.</returns>
        public string? FindFolderToOpen()
        {
            string? folder = Choices.Folders.Find(Folder.BaseFolder) ?? Choices.Folders.Find(Folder);
            while (folder != null && !Directory.Exists(folder))
                folder = Path.GetDirectoryName(folder);
            return folder;
        }

        // Describes the folder by the path and the base folder. BaseFolder.Other needs no name beside an absolute path.
        private IEnumerable<TextReference> DescribeFolder()
        {
            if (Folder.Path.Length > 0)
                yield return TextReference.Literal(Folder.Path);
            if (HasRelativePath)
                yield return ReferToText((Folder.BaseFolder == BaseFolder.MapFile) ? "mapFileFolder" : "eventFileFolder");
            else if (Folder.Path.Length == 0)
                yield return ReferToText("noFolder");
        }

        /// <inheritdoc/>
        internal override void ShowQuestions()
        {
            OnPropertyChanged(string.Empty);
        }
    }
}
