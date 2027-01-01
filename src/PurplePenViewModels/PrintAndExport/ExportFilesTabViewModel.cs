// ExportFilesTabViewModel.cs
//
// The choices of the files in the step Destination of the recipe panel, below the connection File: the folder, the number of the files and their
// names. Below them is where the first file goes, and which files the export overwrites.

using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// A division of the courses into files in the list. While the format does not allow it, the list tells with which formats it is available.
    /// </summary>
    public sealed class FileDivisionOption : ObservableObject
    {
        private readonly Func<TextReference?> describeCondition;

        /// <summary>
        /// Creates the division.
        /// </summary>
        /// <param name="value">The division.</param>
        /// <param name="describeCondition">Tells when the division is available, or gives null when it is available now.</param>
        internal FileDivisionOption(CoursePdfSettings.PdfFileCreation value, Func<TextReference?> describeCondition)
        {
            Value = value;
            this.describeCondition = describeCondition;
        }

        /// <summary>The division.</summary>
        public CoursePdfSettings.PdfFileCreation Value { get; }

        /// <summary>Whether the user can select the division.</summary>
        public bool IsAvailable => describeCondition() == null;

        /// <summary>The name, with the condition of a division that the user cannot select.</summary>
        public TextReference Name => (describeCondition() is TextReference condition) ? RecipeNames.Of("when", RecipeNames.Of(Value), condition) : RecipeNames.Of(Value);

        /// <summary>
        /// Shows the division again, after the choices changed.
        /// </summary>
        internal void Refresh()
        {
            OnPropertyChanged(string.Empty);
        }
    }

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
            Folder = new OutputFolderTabViewModel(choices);
            allFileDivisions = PrintRoute.AllFileDivisions.Select(division => new FileDivisionOption(division, () => Choices.DescribeCondition(RecipeQuestion.FileDivision, division))).ToArray();
            FileDivisionQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.FileDivision, () => RecipeNames.Of(FileDivision?.Value + "InSummary"));
            FileNamesQuestion = new RecipeQuestionViewModel(choices, RecipeQuestion.FileNames, DescribeFileNames);
            Questions = Folder.Questions.Append(FileDivisionQuestion).Append(FileNamesQuestion).ToArray();
        }

        /// <summary>The choice of the folder.</summary>
        public OutputFolderTabViewModel Folder { get; }

        // ===== The number =====

        private readonly FileDivisionOption[] allFileDivisions;

        /// <summary>How many files the courses go into.</summary>
        public RecipeQuestionViewModel FileDivisionQuestion { get; }

        /// <summary>The divisions of the courses into files that the formats of the content allow.</summary>
        [ObservableProperty]
        private IReadOnlyList<FileDivisionOption> fileDivisions = Array.Empty<FileDivisionOption>();

        /// <summary>
        /// The division of the courses into files, or null when no courses go into files. The view has no selected item while the list changes, so setting
        /// null changes nothing. Neither does a division that the format does not allow.
        /// </summary>
        public FileDivisionOption? FileDivision
        {
            get => allFileDivisions.FirstOrDefault(division => division.Value.Equals(Choices.Recipe.GetValue(RecipeQuestion.FileDivision)));
            set {
                if (value?.IsAvailable == true)
                    ChangeChoice(FileDivision, value, newValue => Settings.FileDivision = newValue.Value);
            }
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

        // ===== The files =====

        /// <summary>The absolute path of the first file that the export writes, or empty when something prevents the files.</summary>
        [ObservableProperty]
        private string firstFile = "";

        /// <summary>The names of the files that the export overwrites.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasExistingFiles))]
        private IReadOnlyList<string> existingFiles = Array.Empty<string>();

        /// <summary>Whether the export overwrites files.</summary>
        public bool HasExistingFiles => ExistingFiles.Count > 0;

        /// <summary>
        /// Finds the files that the export writes, while the user sees the choices.
        /// </summary>
        internal void ShowFiles()
        {
            IReadOnlyList<string> files = Choices.IsStepShown(RecipeStep.Destination) ? Choices.FindFiles() : Array.Empty<string>();
            FirstFile = files.FirstOrDefault() ?? "";
            ExistingFiles = files.Where(File.Exists).Select(file => Path.GetFileName(file)).ToArray();
        }

        /// <inheritdoc/>
        internal override void ShowRoute()
        {
            Folder.ShowRoute();
            base.ShowRoute();
        }

        /// <inheritdoc/>
        internal override void ShowQuestions()
        {
            base.ShowQuestions();
            Folder.ShowQuestions();
            FileDivisionOption[] listed = allFileDivisions.Where(division => Choices.HasValue(RecipeQuestion.FileDivision, division.Value)).ToArray();
            if (!listed.SequenceEqual(FileDivisions))
                FileDivisions = listed;
            foreach (FileDivisionOption division in listed)
                division.Refresh();
            OnPropertyChanged(nameof(FileDivision));
        }
    }
}
