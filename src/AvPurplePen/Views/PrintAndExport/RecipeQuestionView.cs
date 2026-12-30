// RecipeQuestionView.cs
//
// A question of a step in the recipe panel. Its appearance comes from its ControlTheme in RecipePanel.axaml.

using System;
using Avalonia;
using Avalonia.Controls;
using PurplePen.ViewModels;

namespace AvPurplePen.Views
{
    /// <summary>
    /// A question of the recipe panel: the main question in words or the heading, the flag, and the choices, which are the content. A question
    /// whose control tells what it asks has no heading, and the flag is beside the control. The view shows itself while the panel has the
    /// question.
    /// </summary>
    public class RecipeQuestionView : ContentControl
    {
        /// <summary>Avalonia property backing <see cref="Question"/>.</summary>
        public static readonly StyledProperty<RecipeQuestionViewModel?> QuestionProperty = AvaloniaProperty.Register<RecipeQuestionView, RecipeQuestionViewModel?>(nameof(Question));

        /// <summary>The question. The DataContext stays that of the view around it, which has the choices.</summary>
        public RecipeQuestionViewModel? Question
        {
            get => GetValue(QuestionProperty);
            set => SetValue(QuestionProperty, value);
        }

        /// <inheritdoc/>
        protected override Type StyleKeyOverride => typeof(RecipeQuestionView);
    }
}
