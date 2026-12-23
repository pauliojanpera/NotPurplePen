// OpenPreset.cs
//
// A preset that the print and export dialog has opened, with the changes of the user.

using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The outputs of a preset for the open event, which the tabs of the dialog change in place. The changes are for the runs of the
    /// dialog until the user saves them.
    /// </summary>
    internal sealed class OpenPreset
    {
        // The settings of each output: those of the preset, and what the open event made of them.
        private readonly Dictionary<PrintAndExportOutput, (RouteSettings OfPreset, RouteSettings Loaded)> originalSettings = new();
        private readonly PrintAndExportPreset loadedPreset;

        /// <summary>
        /// Opens a preset.
        /// </summary>
        /// <param name="preset">The preset.</param>
        /// <param name="createOutput">Makes an output of the preset for the open event.</param>
        public OpenPreset(PrintAndExportPreset preset, Func<RouteUse, PrintAndExportOutput> createOutput)
        {
            Original = preset;
            foreach (RouteUse use in preset.Outputs) {
                PrintAndExportOutput output = createOutput(use);
                Outputs.Add(output);
                originalSettings.Add(output, (use.Settings, output.Settings.Clone()));
            }
            ShownOutput = Outputs[0];
            loadedPreset = CreatePreset(preset.Id, preset.Name);
        }

        /// <summary>The preset without the changes.</summary>
        public PrintAndExportPreset Original { get; }

        /// <summary>The outputs.</summary>
        public List<PrintAndExportOutput> Outputs { get; } = new List<PrintAndExportOutput>();

        /// <summary>The output that the tabs show.</summary>
        public PrintAndExportOutput ShownOutput { get; set; }

        /// <summary>The courses of the outputs, or null before the user selects the preset.</summary>
        public CourseSelection? Courses { get; set; }

        /// <summary>Whether all the controls are among the courses.</summary>
        public bool HasAllControls => Courses?.HasAllControls ?? Original.HasAllControls;

        /// <summary>Whether the user has changed the preset.</summary>
        public bool IsChanged => !CreatePreset(Original.Id, Original.Name).HasSameOutputs(loadedPreset);

        /// <summary>
        /// Makes a preset of the outputs as the user has changed them.
        /// </summary>
        /// <param name="id">The identifier of the preset of the application, or null.</param>
        /// <param name="name">The name of the preset of the user, or null.</param>
        public PrintAndExportPreset CreatePreset(string? id, string? name)
        {
            return new PrintAndExportPreset { Id = id, Name = name, HasAllControls = HasAllControls, Outputs = Outputs.Select(CreateUse).ToArray() };
        }

        // The use of a route that a preset keeps of an output. A setting that the user has not changed is that of the preset, also
        // when the open event cannot take it. One that the preset lacks is the default that the user saw.
        // output: the output.
        private RouteUse CreateUse(PrintAndExportOutput output)
        {
            (RouteSettings ofPreset, RouteSettings loaded) = originalSettings[output];
            RouteUse use = RouteUse.Of(output.CreateRequest(null!));
            use.Settings = use.Settings.TakeUnchangedFrom(loaded, ofPreset);
            return use;
        }
    }
}
