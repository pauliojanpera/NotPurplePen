// ExportFilesTabViewModel.cs
//
// The choices of the files in the step Job and Files of the recipe panel: the division of the courses into files, their names and their folder.

using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The choices of the files that a route writes.
    /// </summary>
    public partial class ExportFilesTabViewModel : PrintAndExportTabViewModel
    {
        /// <summary>
        /// Creates the choices of an empty panel, for the designer.
        /// </summary>
        public ExportFilesTabViewModel() : this(new RecipePanelViewModel())
        {
        }

        /// <summary>
        /// Creates the choices.
        /// </summary>
        /// <param name="choices">The panel.</param>
        internal ExportFilesTabViewModel(RecipePanelViewModel choices) : base(choices)
        {
            Questions = new[] {
                FileDivisionQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.FileDivision, () => ReferToItem("CreatePdfCourses_comboBoxFileFormat", FileDivisionIndex)),
                FileNamesQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.FileNames, () => HasFileNameChoice ? TextReference.Literal(FileName) : null),
                FolderQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.Folder, () => DescribeFolder(Settings, Choices.EventSubfolderName)),
            };
        }

        // ===== The division =====

        /// <summary>How many files the courses go into.</summary>
        public RecipeQuestionViewModel FileDivisionQuestion { get; }

        /// <summary>Whether each part and each variation of a course can have a file of its own.</summary>
        public bool HasFilePerPart => Template.Handoff != PrintHandoff.Data;

        /// <summary>The division of the courses into files, an index of CoursePdfSettings.PdfFileCreation.</summary>
        public int FileDivisionIndex
        {
            get => (int)(Settings.FileDivision ?? default);
            set => ChangeIndex(FileDivisionIndex, value, newIndex => Settings.FileDivision = (CoursePdfSettings.PdfFileCreation)newIndex);
        }

        // ===== The names =====

        /// <summary>The names of the files.</summary>
        public RecipeQuestionViewModel FileNamesQuestion { get; }

        /// <summary>Whether the names of the files have a prefix before the names of the courses.</summary>
        public bool HasPrefixChoice => Settings.FileNamePrefix != null;

        /// <summary>The prefix.</summary>
        public string FileNamePrefix
        {
            get => Settings.FileNamePrefix ?? "";
            set => ChangeChoice(FileNamePrefix, value ?? "", newValue => Settings.FileNamePrefix = newValue);
        }

        /// <summary>Whether the prefix can be the name of the event file.</summary>
        public bool HasEventFilePrefixChoice => Settings.PrefixIsEventFileName != null;

        /// <summary>Whether the prefix is the name of the event file, in place of FileNamePrefix.</summary>
        public bool PrefixIsEventFileName
        {
            get => Settings.PrefixIsEventFileName == true;
            set {
                ChangeChoice(PrefixIsEventFileName, value, newValue => Settings.PrefixIsEventFileName = newValue);
                OnPropertyChanged(nameof(IsPrefixEnabled));
            }
        }

        /// <summary>Whether the user gives the prefix.</summary>
        public bool IsPrefixEnabled => !PrefixIsEventFileName;

        /// <summary>Whether the route writes one file, or files with one name, which the user gives.</summary>
        public bool HasFileNameChoice => Settings.FileName != null;

        /// <summary>The name that the file has when the user writes none.</summary>
        public string DefaultFileName => Choices.CreateDefaultSettings().FileName ?? "";

        /// <summary>The name of the file, without its extension. A name that the user writes belongs to the event, and an empty one takes it away.</summary>
        public string FileName
        {
            get => Settings.FileName ?? "";
            set => ChangeChoice(FileName, value ?? "", newValue => Settings.FileName = newValue);
        }

        // ===== The folder =====

        /// <summary>The folder of the files.</summary>
        public RecipeQuestionViewModel FolderQuestion { get; }

        /// <summary>Whether the folder is the one of the event file. Setting true selects it.</summary>
        public bool IsEventFileFolder
        {
            get => Settings.Folder == OutputFolder.EventFile;
            set => SelectFolder(OutputFolder.EventFile, value);
        }

        /// <summary>Whether the folder is the one of the map file. Setting true selects it.</summary>
        public bool IsMapFileFolder
        {
            get => Settings.Folder == OutputFolder.MapFile;
            set => SelectFolder(OutputFolder.MapFile, value);
        }

        /// <summary>Whether the folder is another one. Setting true selects it, at first the one of the event file.</summary>
        public bool IsOtherFolder
        {
            get => Settings.Folder == OutputFolder.Other;
            set {
                if (value && string.IsNullOrEmpty(Settings.OtherFolder))
                    Settings.OtherFolder = Path.GetDirectoryName(Choices.Controller?.FileName) ?? "";
                SelectFolder(OutputFolder.Other, value);
            }
        }

        /// <summary>The other folder.</summary>
        public string OtherFolder
        {
            get => Settings.OtherFolder ?? "";
            set => ChangeChoice(OtherFolder, value ?? "", newValue => Settings.OtherFolder = newValue);
        }

        // Selects a folder, when the view sets its button.
        // folder: the folder.
        // isSelected: whether the button is on. A button goes off when another one goes on.
        private void SelectFolder(OutputFolder folder, bool isSelected)
        {
            if (!isSelected || Settings.Folder == folder)
                return;

            Settings.Folder = folder;
            OnPropertyChanged(nameof(IsEventFileFolder));
            OnPropertyChanged(nameof(IsMapFileFolder));
            OnPropertyChanged(nameof(IsOtherFolder));
            OnPropertyChanged(nameof(OtherFolder));
            Choices.Update(this);
        }

        /// <summary>The path from the selected folder to the files, or empty.</summary>
        public string Subfolder
        {
            get => Settings.Subfolder ?? "";
            set => ChangeChoice(Subfolder, value?.Trim() ?? "", newValue => Settings.Subfolder = newValue);
        }

        /// <summary>Whether the files are in a folder named after the event file, in the selected folder or in its subfolder.</summary>
        public bool HasEventSubfolder
        {
            get => Settings.HasEventSubfolder == true;
            set => ChangeChoice(HasEventSubfolder, value, newValue => Settings.HasEventSubfolder = newValue);
        }

        /// <summary>The choice of the folder named after the event file, with its name.</summary>
        public TextReference EventSubfolderChoice => ReferToText("eventSubfolder", Choices.EventSubfolderName);

        /// <summary>The whole path of the folder of the files, or nothing when the user has not selected a folder.</summary>
        public TextReference FolderPath
        {
            get {
                string folder = (IsOtherFolder && string.IsNullOrWhiteSpace(OtherFolder)) ? "" : Choices.FindOutputFolder();
                return (folder.Length == 0) ? TextReference.Literal("") : ReferToText(Directory.Exists(folder) ? "folderPath" : "newFolderPath", folder);
            }
        }

        /// <summary>
        /// Describes the folder of the files of a route.
        /// </summary>
        /// <param name="settings">The settings of the route.</param>
        /// <param name="eventSubfolderName">The name of the folder named after the event file.</param>
        internal static IEnumerable<TextReference> DescribeFolder(RouteSettings settings, string eventSubfolderName)
        {
            string subfolder = Path.Combine(settings.Subfolder ?? "", (settings.HasEventSubfolder == true) ? eventSubfolderName : "");
            if (settings.Folder == OutputFolder.Other) {
                yield return TextReference.Literal(Path.Combine(settings.OtherFolder ?? "", subfolder));
                yield break;
            }

            yield return ReferToText((settings.Folder == OutputFolder.MapFile) ? "mapFileFolder" : "eventFileFolder");
            if (subfolder.Length > 0)
                yield return TextReference.Literal(subfolder);
        }

        // ===== The files that exist =====

        /// <summary>The names of the files that the request would overwrite.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasExistingFiles))]
        private IReadOnlyList<string> existingFiles = Array.Empty<string>();

        /// <summary>Whether the request would overwrite files.</summary>
        public bool HasExistingFiles => ExistingFiles.Count > 0;

        /// <summary>
        /// Finds the files that the request would overwrite, while the user sees the choices.
        /// </summary>
        internal void ShowExistingFiles()
        {
            ExistingFiles = (Choices.IsOpen(this)) ? Choices.FindExistingFiles().Select(file => Path.GetFileName(file)).ToArray() : Array.Empty<string>();
        }

        /// <inheritdoc/>
        internal override void ShowQuestions()
        {
            base.ShowQuestions();
            OnPropertyChanged(nameof(FolderPath));
        }
    }
}
