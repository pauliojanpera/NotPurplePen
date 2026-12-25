// PrintAndExportTabViewModel.cs
//
// The base class of the tabs of the print and export dialog (PrintAndExportDialogViewModel), some of which the steps of the recipe panel
// show too (RecipePanelViewModel).

using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// A tab of the print and export dialog, or a part of a step of the recipe panel. A tab shows a part of the choices and changes them
    /// in place, so it holds no choices of its own.
    /// </summary>
    public abstract partial class PrintAndExportTabViewModel : ViewModelBase
    {
        /// <summary>
        /// Creates a tab.
        /// </summary>
        /// <param name="choices">The choices.</param>
        /// <param name="name">The name of the tab in the keys of the texts of the view.</param>
        protected PrintAndExportTabViewModel(IOutputChoices choices, string name)
        {
            Choices = choices;
            Title = ReferToText(name);
        }

        /// <summary>The choices that the tab shows and changes.</summary>
        public IOutputChoices Choices { get; }

        /// <summary>The name of the tab.</summary>
        public TextReference Title { get; }

        /// <summary>Whether the route has choices for the tab. The user sees only the tabs that have some.</summary>
        public virtual bool HasChoices => true;

        /// <summary>The current choices of the tab, which the dialog shows below its name.</summary>
        [ObservableProperty]
        private IReadOnlyList<TextReference> summary = Array.Empty<TextReference>();

        /// <summary>Whether a choice on another tab has changed the choices of the tab since the user saw it.</summary>
        [ObservableProperty]
        private bool hasUnseenChange;

        /// <summary>The settings of the route.</summary>
        protected RouteSettings Settings => Choices.Settings;

        /// <summary>The template of the route, which tells its choices.</summary>
        protected RouteTemplate Template => Choices.Route.Template;

        /// <summary>
        /// Describes the current choices of the tab, when it has some.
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
        /// <param name="isOpening">Whether the dialog opens, so that the user has seen no choice yet.</param>
        internal virtual void ShowSummary(bool isOpening)
        {
            TextReference[] newSummary = HasChoices ? DescribeChoices().ToArray() : Array.Empty<TextReference>();
            if (newSummary.SequenceEqual(Summary))
                return;

            Summary = newSummary;
            HasUnseenChange = !isOpening && HasChoices && !Choices.IsOpen(this);
        }

        /// <summary>
        /// Changes a choice, and tells it to what has the choices.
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
        /// Refers to a text of the dialog.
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
