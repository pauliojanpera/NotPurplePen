// PrintAndExportTabViewModel.cs
//
// The base class of the parts of the steps Page, Destination, Format, and Job and Files of the recipe panel (RecipePanelViewModel).

using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// A part of a step (RecipeTabsStepViewModel), which shows some of the choices of the recipe panel and changes them in place. It holds no
    /// choices of its own.
    /// </summary>
    public abstract partial class PrintAndExportTabViewModel : ViewModelBase
    {
        /// <summary>
        /// Creates a part of a step.
        /// </summary>
        /// <param name="choices">The panel, which has the choices.</param>
        protected PrintAndExportTabViewModel(RecipePanelViewModel choices)
        {
            Choices = choices;
        }

        /// <summary>The panel, which has the choices.</summary>
        protected RecipePanelViewModel Choices { get; }

        /// <summary>The step to which the settings of the part belong.</summary>
        internal virtual RecipeStep Step => RecipeStep.JobAndFiles;

        /// <summary>Whether the route has choices for the part. The user sees only the parts that have some.</summary>
        public virtual bool HasChoices => true;

        /// <summary>The current choices of the part in short.</summary>
        [ObservableProperty]
        private IReadOnlyList<TextReference> summary = Array.Empty<TextReference>();

        /// <summary>The settings of the route.</summary>
        protected RouteSettings Settings => Choices.Settings;

        /// <summary>The template of the route, which tells its choices.</summary>
        protected RouteTemplate Template => Choices.Route.Template;

        /// <summary>
        /// Describes the current choices of the part, when it has some.
        /// </summary>
        protected abstract IEnumerable<TextReference> DescribeChoices();

        /// <summary>
        /// Shows the choices of the route, after the route or the event changed.
        /// </summary>
        internal virtual void ShowRoute()
        {
            OnPropertyChanged(string.Empty);
        }

        /// <summary>
        /// Shows the summary of the choices, after a choice changed.
        /// </summary>
        internal virtual void ShowSummary()
        {
            TextReference[] newSummary = HasChoices ? DescribeChoices().ToArray() : Array.Empty<TextReference>();
            if (!newSummary.SequenceEqual(Summary))
                Summary = newSummary;
        }

        /// <summary>
        /// Changes a choice, and tells it to the panel.
        /// </summary>
        /// <param name="oldValue">The value of the choice.</param>
        /// <param name="newValue">The new value.</param>
        /// <param name="change">Sets the new value.</param>
        /// <param name="propertyName">The property of the choice.</param>
        protected void ChangeChoice<T>(T oldValue, T newValue, Action<T> change, [CallerMemberName] string? propertyName = null)
        {
            if (SetProperty(oldValue, newValue, change, propertyName))
                Choices.Update(this);
        }

        /// <summary>
        /// Changes the choice of a list of fixed items by the index of the item. A list without a selected item, which the view
        /// has while it loads, changes nothing.
        /// </summary>
        /// <param name="oldIndex">The index of the choice.</param>
        /// <param name="newIndex">The new index, or -1 for none.</param>
        /// <param name="change">Sets the choice of an index.</param>
        /// <param name="propertyName">The property of the choice.</param>
        protected void ChangeIndex(int oldIndex, int newIndex, Action<int> change, [CallerMemberName] string? propertyName = null)
        {
            if (newIndex >= 0)
                ChangeChoice(oldIndex, newIndex, change, propertyName);
        }

        /// <summary>
        /// Refers to a text of the prints and the exports.
        /// </summary>
        /// <param name="name">The name of the text in its key.</param>
        /// <param name="arguments">The values of its placeholders.</param>
        protected static TextReference ReferToText(string name, params object[] arguments)
        {
            return new TextReference("PrintAndExport_" + name, arguments);
        }

        /// <summary>
        /// Refers to an item of a list of the view.
        /// </summary>
        /// <param name="listKey">The key of the list.</param>
        /// <param name="index">The index of the item.</param>
        protected static TextReference ReferToItem(string listKey, int index)
        {
            return new TextReference(listKey + "_Items" + ((index == 0) ? "" : index));
        }
    }
}
