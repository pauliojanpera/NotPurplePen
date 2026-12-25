using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PurplePen
{
    // Something that the application has and the user can change, or that the user saves by a name: a recipe, a preset of the print and
    // export dialog, or a presentation.
    public interface ISavedItem
    {
        // The identifier of an item of the application, whose name is a text of the user interface, or null for an item of the user.
        string Id { get; }

        // The name of an item of the user, or null for an item of the application.
        string Name { get; }

        // What tells the item from all the other items of its kind.
        string Key { get; }

        // Does the item have what each item of its kind has? One that another version or a person wrote may lack something.
        bool IsComplete();
    }

    // The items of a kind: those of the application, and those of the user. The user settings keep the items of the user, and
    // those of the application that the user has changed. Each is read by itself, and one that cannot be read stays in the
    // settings as it is.
    public abstract class SavedItems<TItem> where TItem : class, ISavedItem
    {
        // What the settings have, each with the item that it is, or null for one that cannot be read.
        private readonly List<(JsonNode Node, TItem Item)> saved = new List<(JsonNode Node, TItem Item)>();

        // Read the items that user settings keep.
        // settings: the setting that keeps them (ToJson), or null.
        protected SavedItems(JsonNode settings)
        {
            if (settings is JsonArray nodes)
                saved.AddRange(nodes.Select(node => (node?.DeepClone(), Read(node))));
        }

        // The items of the application, as it has them.
        protected abstract IEnumerable<TItem> CreateApplicationItems();

        // All the items: first those of the application, and then those of the user in the order in which they were saved.
        public IReadOnlyList<TItem> All {
            get {
                TItem[] items = saved.Select(entry => entry.Item).Where(item => item != null).ToArray();
                return CreateApplicationItems().Select(original => items.FirstOrDefault(item => item.Key == original.Key) ?? original)
                    .Concat(items.Where(item => item.Id == null).DistinctBy(item => item.Key)).ToArray();
            }
        }

        // The item that has a key (ISavedItem.Key), or null.
        // key: the key.
        public TItem Find(string key)
        {
            return All.FirstOrDefault(item => item.Key == key);
        }

        // Do the user settings have an item? If not, an item of the application is as the application has it.
        // item: the item.
        public bool IsSaved(TItem item)
        {
            return FindSaved(item) >= 0;
        }

        // Save an item, in place of the one that has the same name or identifier.
        // item: the item.
        // former: the item as it was saved, when the user has given it another name, or null.
        public void Save(TItem item, TItem former = null)
        {
            JsonNode node = JsonSerializer.SerializeToNode(item, PrintAndExportJson.Options);
            int index = FindSaved(former ?? item);
            if (index >= 0)
                saved[index] = (node, Read(node));
            else
                saved.Add((node, Read(node)));
        }

        // Delete an item of the user, or make an item of the application again as the application has it.
        // item: the item.
        public void Delete(TItem item)
        {
            saved.RemoveAll(entry => entry.Item?.Key == item.Key);
        }

        // The items as the setting that keeps them.
        protected JsonArray ToJson()
        {
            return new JsonArray(saved.Select(entry => entry.Node?.DeepClone()).ToArray());
        }

        // The place of an item in what the settings have, or -1.
        private int FindSaved(TItem item)
        {
            return saved.FindIndex(entry => entry.Item?.Key == item.Key);
        }

        private static TItem Read(JsonNode node)
        {
            try {
                TItem item = node.Deserialize<TItem>(PrintAndExportJson.Options);
                return (item?.IsComplete() == true) ? item : null;
            }
            catch (JsonException) {
                return null;
            }
        }
    }
}
