// ExportFilesTabViewModel.cs
//
// The choices of the files in the step Job and Files of the recipe panel: the division of the courses into files, and their names.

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
                FileNamesQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.FileNames, DescribeFileNames),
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

        // Describes the name of the file, or the prefix of the names.
        private TextReference DescribeFileNames()
        {
            if (HasFileNameChoice)
                return TextReference.Literal(FileName);
            if (PrefixIsEventFileName)
                return new TextReference("CreateImageFiles_prefixIsEventFileName_Text");
            return (FileNamePrefix.Length > 0) ? TextReference.Literal(FileNamePrefix) : ReferToText("noPrefix");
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
    }
}
