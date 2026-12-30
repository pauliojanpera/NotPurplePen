using System.IO;

namespace PurplePen
{
    // The folder from which the path of the files starts: that of the event file, that of the map file or another one.
    public enum BaseFolder { EventFile, MapFile, Other }

    // The folder into which a request writes its files: a base folder, and the path from it to the files. The path may begin with "..", and an
    // empty one is the base folder itself. It goes with the event, as another event has other folders. With BaseFolder.Other, the path is
    // absolute. An absolute path that EventFolders.ChangePath has not changed leads to the same place with each base folder.
    public sealed record OutputFolder(BaseFolder BaseFolder, string Path)
    {
        // User settings that another version or a person wrote may lack the path.
        public string Path { get; init; } = Path ?? "";
    }

    // The folders of an event. They tell where an output folder is, and give one a path that goes with the event.
    public sealed class EventFolders
    {
        private readonly string folderOfEventFile, folderOfMapFile;

        // eventFile: the event file.
        // mapFile: the map file, or null for an event without a map, which has the folder of the event file in place of that of the map file.
        public EventFolders(string eventFile, string mapFile)
        {
            folderOfEventFile = Path.GetDirectoryName(Path.GetFullPath(eventFile));
            folderOfMapFile = Path.GetDirectoryName(Path.GetFullPath(mapFile ?? eventFile));
        }

        // The absolute path of a base folder, or null for BaseFolder.Other.
        // baseFolder: the base folder.
        public string Find(BaseFolder baseFolder)
        {
            return baseFolder switch {
                BaseFolder.EventFile => folderOfEventFile,
                BaseFolder.MapFile => folderOfMapFile,
                _ => null,
            };
        }

        // The absolute path of an output folder, or null when BaseFolder.Other has a path that is not absolute.
        // folder: the output folder.
        public string Find(OutputFolder folder)
        {
            if (Find(folder.BaseFolder) is string baseFolder)
                return Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder.Path, baseFolder));
            return Path.IsPathFullyQualified(folder.Path) ? Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder.Path)) : null;
        }

        // An output folder with another path. An absolute path becomes one from the base folder. When it is on another drive, there is no such path,
        // and the base folder is then BaseFolder.Other.
        // folder: the output folder.
        // path: the path, which the user writes or selects.
        public OutputFolder ChangePath(OutputFolder folder, string path)
        {
            OutputFolder changed = folder with { Path = path.Trim() };
            if (Find(folder.BaseFolder) is not string baseFolder || !Path.IsPathRooted(changed.Path))
                return changed;

            string related = Path.GetRelativePath(baseFolder, Find(changed));
            return Path.IsPathRooted(related) ? new OutputFolder(BaseFolder.Other, related) : changed with { Path = (related == ".") ? "" : related };
        }

        // An output folder with another base folder. The path stays the same between the folders of the event and of the map. To BaseFolder.Other and
        // from it, the path changes so that the files go where they went, and is empty when there is no such path.
        // folder: the output folder.
        // baseFolder: the base folder.
        public OutputFolder ChangeBaseFolder(OutputFolder folder, BaseFolder baseFolder)
        {
            if (folder.BaseFolder == baseFolder || (folder.BaseFolder != BaseFolder.Other && baseFolder != BaseFolder.Other))
                return folder with { BaseFolder = baseFolder };

            OutputFolder empty = new OutputFolder(baseFolder, ""), changed = ChangePath(empty, Find(folder) ?? "");
            return (changed.BaseFolder == baseFolder) ? changed : empty;
        }
    }
}
