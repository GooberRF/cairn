namespace Cairn.Automation.Handlers;

/// <summary>One entry of a packfile or archive.</summary>
/// <param name="Container">What it is in.</param>
/// <param name="Name">Its name as stored. It can hold anything: never use it as a path.</param>
/// <param name="Size">Its size as listed.</param>
/// <param name="Open">Opens its data.</param>
public sealed record ContainerEntry(IContainer Container, string Name, long Size, Func<Stream> Open)
{
    /// <summary>The entry as a file for a handler. Each call makes a new one, so nothing read is kept.</summary>
    public FileInput ToInput() => FileInput.FromEntry(Container, Name, Size, Open);
}

/// <summary>An open packfile or archive. Entries are read from the disk as they are needed; there is nothing to close.</summary>
public interface IContainer
{
    /// <summary>The full path of the packfile or archive.</summary>
    string Path { get; }

    /// <summary>The entries in stored order. Names may repeat.</summary>
    IReadOnlyList<ContainerEntry> Entries { get; }

    /// <summary>The entry with this name (exactly, else ignoring case), or null. Of several, the one that is used.</summary>
    ContainerEntry? Find(string name);
}

/// <summary>A handler whose files hold other files.</summary>
public interface IContainerHandler : IFormatHandler
{
    /// <summary>Opens the packfile or archive.</summary>
    /// <exception cref="Cairn.Formats.AssetFormatException">It cannot be read.</exception>
    IContainer OpenContainer(FileInput file);

    /// <summary>Whether this file is one of the handler's that hold others.</summary>
    bool IsContainer(FileInput file) => true;

    /// <summary>
    /// Whether going through a folder and all it holds takes in the entries of this file: not when another file of the
    /// folder gives the same entries, or when the file is converted and checked as a whole.
    /// </summary>
    /// <param name="file">A file of the folder for which <see cref="IsContainer"/> is true.</param>
    /// <param name="folderFiles">The full paths of all files gone through.</param>
    bool IsSearchedInFolder(FileInput file, IReadOnlySet<string> folderFiles) => true;
}
