// RecipeMenuEntry.cs
//
// An entry of the menu of the toolbar that selects a recipe.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;

namespace PurplePen.ViewModels
{
    /// <summary>
    /// An entry of the menu of the recipes: the default view or a recipe, which the user selects, the heading of a group of recipes, a
    /// command, or a line between them. Two entries are equal when they show and do the same.
    /// </summary>
    public sealed class RecipeMenuEntry : IEquatable<RecipeMenuEntry>
    {
        private RecipeMenuEntry(TextReference name, ICommand? command, object? parameter)
        {
            Name = name;
            Command = command;
            Parameter = parameter;
        }

        /// <summary>The name.</summary>
        public TextReference Name { get; }

        /// <summary>What the entry does, or null for a heading and a line.</summary>
        public ICommand? Command { get; }

        /// <summary>Whether the user can select the entry.</summary>
        public bool HasCommand => Command != null;

        /// <summary>The parameter of the command: the recipe, or null.</summary>
        public object? Parameter { get; }

        /// <summary>What the default view shows, or the decisions of the recipe. The other entries have none.</summary>
        public IReadOnlyList<TextReference> Description { get; private init; } = Array.Empty<TextReference>();

        /// <summary>That the recipe has changes that the user has not saved, or null.</summary>
        public TextReference? Mark { get; private init; }

        /// <summary>Whether the entry selects the default view or a recipe.</summary>
        public bool IsSelectable => Description.Count > 0;

        /// <summary>Whether the default view or the recipe is selected.</summary>
        public bool IsSelected { get; private init; }

        /// <summary>Whether the entry is the heading of a group.</summary>
        public bool IsHeading { get; private init; }

        /// <summary>Whether the entry is a line.</summary>
        public bool IsLine { get; private init; }

        /// <summary>
        /// Makes the entry of the default view or of a recipe.
        /// </summary>
        /// <param name="name">Its name.</param>
        /// <param name="description">What it shows or has decided.</param>
        /// <param name="mark">That it has changes that the user has not saved, or null.</param>
        /// <param name="isSelected">Whether it is selected.</param>
        /// <param name="command">Selects a recipe, which is its parameter, or the default view.</param>
        /// <param name="recipe">The recipe, or null for the default view.</param>
        public static RecipeMenuEntry Selecting(TextReference name, IEnumerable<TextReference> description, TextReference? mark, bool isSelected, ICommand command, Recipe? recipe)
        {
            return new RecipeMenuEntry(name, command, recipe) { Description = description.ToArray(), Mark = mark, IsSelected = isSelected };
        }

        /// <summary>
        /// Makes the heading of a group.
        /// </summary>
        /// <param name="name">Its name.</param>
        public static RecipeMenuEntry Heading(TextReference name)
        {
            return new RecipeMenuEntry(name, null, null) { IsHeading = true };
        }

        /// <summary>
        /// Makes a line.
        /// </summary>
        public static RecipeMenuEntry Line()
        {
            return new RecipeMenuEntry(TextReference.Literal(""), null, null) { IsLine = true };
        }

        /// <summary>
        /// Makes the entry of a command.
        /// </summary>
        /// <param name="name">Its name.</param>
        /// <param name="command">The command.</param>
        public static RecipeMenuEntry Of(TextReference name, ICommand command)
        {
            return new RecipeMenuEntry(name, command, null);
        }

        /// <inheritdoc/>
        public bool Equals(RecipeMenuEntry? other)
        {
            return other != null && Name.Equals(other.Name) && Command == other.Command && Equals(Parameter, other.Parameter) && Description.SequenceEqual(other.Description)
                   && Equals(Mark, other.Mark) && IsSelected == other.IsSelected && IsHeading == other.IsHeading && IsLine == other.IsLine;
        }

        /// <inheritdoc/>
        public override bool Equals(object? obj)
        {
            return Equals(obj as RecipeMenuEntry);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            return HashCode.Combine(Name, IsSelected);
        }
    }
}
