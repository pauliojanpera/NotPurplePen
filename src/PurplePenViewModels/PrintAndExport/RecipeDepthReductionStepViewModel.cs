// RecipeDepthReductionStepViewModel.cs
//
// The step of the depth reduction methods of a recipe.

using CommunityToolkit.Mvvm.Input;
using PurplePen.MapModel;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// The depth reduction methods, by which NotPurplePen makes the dots. The user changes them in a dialog of their own.
    /// </summary>
    public sealed partial class RecipeDepthReductionStepViewModel : RecipeStepViewModel
    {
        /// <summary>
        /// Creates the step.
        /// </summary>
        /// <param name="panel">The panel.</param>
        internal RecipeDepthReductionStepViewModel(RecipePanelViewModel panel) : base(panel, RecipeStep.DepthReduction)
        {
            Questions = new[] { MethodsQuestion = new RecipeQuestionViewModel(panel, RecipeQuestion.DepthReduction, DescribeMethods) };
        }

        /// <summary>By which methods NotPurplePen makes the dots.</summary>
        public RecipeQuestionViewModel MethodsQuestion { get; }

        /// <inheritdoc/>
        public override TextReference? Note => IsConcerned ? base.Note : RecipeNames.Of((Recipe.Content == PrintContent.CourseMaps) ? "deviceRasterizes" : "stepIsNotConcerned");

        /// <summary>The methods of the uses, of the IOF colors and of the process colorants, each in a line, or the default screens.</summary>
        public IReadOnlyList<TextReference> Methods => DescribeMethods().ToArray();

        /// <summary>
        /// Changes the methods in their dialog.
        /// </summary>
        [RelayCommand]
        private async Task EditMethods()
        {
            Recipe edited = Recipe;
            DepthReductionMethodsDialogViewModel dialog = new DepthReductionMethodsDialogViewModel(edited.DepthReductionMethods, DeviceProfiles.Find(edited.RouteSettings.TargetDevice));
            if (await Services.DialogService.ShowDialogAsync(dialog))
                Choose(RecipeQuestion.DepthReduction, edited with { DepthReductionMethods = dialog.Methods });
        }

        private IEnumerable<TextReference> DescribeMethods()
        {
            DepthReductionMethods methods = Recipe.DepthReductionMethods;
            if (methods.IsEmpty) {
                yield return RecipeNames.Of("defaultScreens");
                yield break;
            }

            foreach (InkUse use in InkUses.All) {
                if (methods.GetMethodOfUse(use) is DepthReductionMethod method)
                    yield return RecipeNames.Of("methodOf", NameOf(use), DepthReductionMethodRow.NameOf(method));
            }
            foreach ((IofColorUse use, DepthReductionMethod method) in methods.MethodsOfIofColors)
                yield return RecipeNames.Of("methodOf", RecipeNames.Of("useOfIofColor", NameOf(use.Use), MapColorAnswerOption.NameOf(use.IofColor)), DepthReductionMethodRow.NameOf(method));
            foreach (Colorant colorant in Colorant.ProcessColorants) {
                if (methods.GetMethodOfProcessColorant(colorant) is DepthReductionMethod method)
                    yield return RecipeNames.Of("methodOf", TextReference.Literal(colorant.Name), DepthReductionMethodRow.NameOf(method));
            }
        }

        private static TextReference NameOf(InkUse use)
        {
            return new TextReference("DepthReductionMethodsDialog_" + use);
        }

        /// <inheritdoc/>
        internal override void ShowQuestions()
        {
            base.ShowQuestions();
            OnPropertyChanged(nameof(Note));
            OnPropertyChanged(nameof(Methods));
        }
    }
}
