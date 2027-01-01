// ProofDescription.cs
//
// What the proof in the main window simulates, and how well the parts of the simulation are known.

using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// A part of the simulation of a print: the screen, the spread of its dots on the paper, or the colors.
    /// </summary>
    /// <param name="Name">The name of the part.</param>
    /// <param name="Certainty">How well it is known.</param>
    /// <param name="Description">What it is.</param>
    /// <param name="Summary">The name and the certainty in one text.</param>
    public sealed record ProofPart(TextReference Name, Certainty Certainty, TextReference Description, TextReference Summary)
    {
        /// <summary>The certainty in words.</summary>
        public TextReference CertaintyName => RecipeNames.Of(Certainty);
    }

    /// <summary>
    /// Tells what the proof simulates. The proof of what a printer prints has the printer, a paper and the parts of the simulation, and another one has an
    /// explanation.
    /// </summary>
    /// <param name="Name">The device, or what the end product is.</param>
    /// <param name="Paper">The paper on which the device prints, or null.</param>
    /// <param name="Explanation">Why the proof has no printer, or null.</param>
    /// <param name="Parts">The parts of the simulation. Empty for a proof without a printer.</param>
    /// <param name="Summary">The description in one line.</param>
    public sealed record ProofDescription(TextReference Name, TextReference? Paper, TextReference? Explanation, IReadOnlyList<ProofPart> Parts, TextReference Summary)
    {
        /// <summary>
        /// Describes the proof of a recipe.
        /// </summary>
        /// <param name="recipe">The recipe.</param>
        /// <param name="targetDevice">The model of the printer, when a printer prints its output.</param>
        internal static ProofDescription Of(Recipe recipe, DeviceProfile targetDevice)
        {
            if (recipe.Content != PrintContent.CourseMaps)
                return WithoutPrinter(RecipeNames.OfContent(recipe.Content), "proofOfSheets");
            if (recipe.PresentationDevice == PresentationDevice.Display)
                return WithoutPrinter(RecipeNames.OfDevice(recipe.PresentationDevice), "proofOfDisplay");
            if (recipe.PresentationDevice == PresentationDevice.PrintingPress)
                return WithoutPrinter(RecipeNames.OfDevice(recipe.PresentationDevice), (recipe.Look.Colorants == PresentationColorants.SpotColors) ? "proofOfSpotColors" : "proofOfPress");

            TextReference device = TextReference.Literal(targetDevice.Name);
            ProofPart[] parts = {
                (recipe.Look.Rasterizer == PresentationRasterizer.NotPurplePen) ? CreatePart("proofScreen", Certainty.Known, RecipeNames.Of("screenOfNotPurplePen")) : DescribeOwnScreens(targetDevice.OwnScreens),
                CreatePart("proofSpread", targetDevice.CertaintyOfSpread, DescribeSpread(targetDevice.Paper)),
                CreatePart("proofColors", Certainty.Guessed, RecipeNames.Of("colorsOfOffsetPaper")),
            };
            return new ProofDescription(device, TextReference.Literal(targetDevice.Paper.Name), null, parts, TextReference.Line(parts.Select(part => part.Summary).Prepend(device)));
        }

        private static ProofDescription WithoutPrinter(TextReference name, string explanation)
        {
            return new ProofDescription(name, null, RecipeNames.Of(explanation), Array.Empty<ProofPart>(), TextReference.Line(new[] { name, RecipeNames.Of(explanation + "InSummary") }));
        }

        private static ProofPart CreatePart(string name, Certainty certainty, TextReference description)
        {
            return new ProofPart(RecipeNames.Of(name), certainty, description, RecipeNames.Of(name + "InSummary", RecipeNames.Of(certainty)));
        }

        private static ProofPart DescribeOwnScreens(DeviceScreens screens)
        {
            return CreatePart("proofScreen", screens.Certainty, RecipeNames.Of((screens.Certainty == Certainty.Guessed) ? "screensOfLaserPrinters" : "screensOfDevice",
                                                                             MathF.Round(screens.LowestFrequency), MathF.Round(screens.HighestFrequency)));
        }

        // The spread is a distance at each edge, from the smallest one to the largest one.
        private static TextReference DescribeSpread(DevicePaper paper)
        {
            float[] distances = MapModel.Colorant.ProcessColorants.Select(paper.GetSpread).SelectMany(spread => new[] { spread.Across, spread.Down }).ToArray();
            return (distances.Min() == distances.Max()) ? RecipeNames.Of("spreadAtEdges", distances.Min()) : RecipeNames.Of("spreadBetween", distances.Min(), distances.Max());
        }
    }
}
