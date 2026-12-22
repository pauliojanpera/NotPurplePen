// FailedOutputsDialogViewModel.cs
//
// ViewModel for the dialog that tells which outputs of a preset did not succeed in the print and export dialog.

using System;
using System.Collections.Generic;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// ViewModel for the dialog that tells which outputs of a preset did not succeed, and why. The other outputs did.
    /// </summary>
    public sealed class FailedOutputsDialogViewModel : ViewModelBase
    {
        /// <summary>The outputs, each with the reason.</summary>
        public IReadOnlyList<TextReference> Failures { get; init; } = Array.Empty<TextReference>();
    }
}
