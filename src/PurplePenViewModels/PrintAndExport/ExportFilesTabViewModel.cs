// ExportFilesTabViewModel.cs
//
// The tab Files of the print and export dialog: the files of the courses, their names and their folder.

using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The tab of the files that a route writes.
    /// </summary>
    public partial class ExportFilesTabViewModel : PrintAndExportTabViewModel
    {
        /// <summary>
        /// Creates the tab of an empty dialog, for the designer.
        /// </summary>
        public ExportFilesTabViewModel() : this(new PrintAndExportDialogViewModel())
        {
        }

        /// <summary>
        /// Creates the tab.
        /// </summary>
        /// <param name="dialog">The dialog.</param>
        internal ExportFilesTabViewModel(PrintAndExportDialogViewModel dialog) : base(dialog, "filesTab")
        {
        }

        /// <inheritdoc/>
        public override bool HasChoices => Settings.Folder != null;

        // ===== The names =====

        /// <summary>Whether the route divides the courses into files.</summary>
        public bool HasFileDivisionChoice => Settings.FileDivision != null;

        /// <summary>Whether each part and each variation of a course can have a file of its own.</summary>
        public bool HasFilePerPart => HasFileDivisionChoice && Template.Handoff != PrintHandoff.Data;

        /// <summary>The division of the courses into files, an index of CoursePdfSettings.PdfFileCreation.</summary>
        public int FileDivisionIndex
        {
            get => (int)(Settings.FileDivision ?? default);
            set => ChangeIndex(FileDivisionIndex, value, newIndex => Settings.FileDivision = (CoursePdfSettings.PdfFileCreation)newIndex);
        }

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

        /// <summary>The name of the file, without its extension.</summary>
        public string FileName
        {
            get => Settings.FileName ?? "";
            set => ChangeChoice(FileName, value ?? "", newValue => Settings.FileName = newValue);
        }

        // ===== The folder =====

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
                    Settings.OtherFolder = Path.GetDirectoryName(Dialog.Controller?.FileName) ?? "";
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
            Dialog.Update();
        }

        // ===== The files that exist =====

        /// <summary>The names of the files that the request would overwrite.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasExistingFiles))]
        private IReadOnlyList<string> existingFiles = Array.Empty<string>();

        /// <summary>Whether the request would overwrite files.</summary>
        public bool HasExistingFiles => ExistingFiles.Count > 0;

        /// <summary>
        /// Finds the files that the request would overwrite, while the tab is open.
        /// </summary>
        internal void ShowExistingFiles()
        {
            ExistingFiles = (Dialog.SelectedTab == this) ? Dialog.FindExistingFiles().Select(file => Path.GetFileName(file)).ToArray() : Array.Empty<string>();
        }

        /// <inheritdoc/>
        protected override IEnumerable<TextReference> DescribeChoices()
        {
            if (HasFileDivisionChoice)
                yield return ReferToItem("CreatePdfCourses_comboBoxFileFormat", FileDivisionIndex);
            if (HasFileNameChoice)
                yield return TextReference.Literal(FileName);
            yield return Settings.Folder switch {
                OutputFolder.MapFile => ReferToText("mapFileFolder"),
                OutputFolder.Other => TextReference.Literal(OtherFolder),
                _ => ReferToText("eventFileFolder"),
            };
        }
    }
}
