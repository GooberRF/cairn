using System.Globalization;
using System.IO.Enumeration;
using Cairn.Formats;

namespace Cairn.Automation.Commands;

/// <summary>Finds the files a command is given: a path, an entry of a packfile, a folder's files.</summary>
public static class InputFiles
{
    /// <summary>The file at <c>path</c>, or its entry named by <c>--entry</c>.</summary>
    /// <exception cref="AutomationException">There is no such file or entry, or <c>path</c> is not a packfile or archive.</exception>
    public static FileInput Open(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var file = FileInput.FromDisk(context.Arguments.Path("path")!);
        if (context.Arguments.Text("entry") is not { } name) return file;
        var entry = OpenContainer(context, file).Find(name)
            ?? throw AutomationException.File($"'{file.Name}' has no entry named '{name}'. Use list to see its entries.");
        return entry.ToInput();
    }

    /// <summary>The packfile or archive in <paramref name="file"/>.</summary>
    /// <exception cref="AutomationException">It is not one.</exception>
    public static IContainer OpenContainer(CommandContext context, FileInput file)
    {
        ArgumentNullException.ThrowIfNull(context);
        var handler = context.Handlers.ContainerFor(file) ?? throw AutomationException.Failed($"'{file.Name}' is not a packfile or archive, so it has no entries.");
        return handler.OpenContainer(file);
    }

    /// <summary>The entries of <paramref name="file"/> when it is a packfile or archive that opens, else none (checking or listing the file itself says why).</summary>
    public static IReadOnlyList<ContainerEntry> EntriesOrNone(CommandContext context, FileInput file)
    {
        ArgumentNullException.ThrowIfNull(context);
        try { return context.Handlers.ContainerFor(file)?.OpenContainer(file).Entries ?? []; }
        catch (Exception ex) when (ex is AssetFormatException or InvalidDataException or IOException or UnauthorizedAccessException) { return []; }
    }

    /// <summary>The same for a file met while going through a folder: none, too, when the entries are not to be taken in with it (<see cref="IContainerHandler.IsSearchedInFolder"/>).</summary>
    /// <param name="context">The command's context.</param>
    /// <param name="file">The file.</param>
    /// <param name="folderFiles">The full paths of all files gone through.</param>
    public static IReadOnlyList<ContainerEntry> EntriesInFolder(CommandContext context, FileInput file, IReadOnlySet<string> folderFiles)
    {
        ArgumentNullException.ThrowIfNull(context);
        try { if (context.Handlers.ContainerFor(file)?.IsSearchedInFolder(file, folderFiles) != true) return []; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
        return EntriesOrNone(context, file);
    }

    /// <summary>
    /// The entries that <c>--entries</c> names, each with the other copies of its name, in stored order. The container says
    /// which entries are copies of one, as a packfile takes fewer names for the same than a folder does.
    /// </summary>
    /// <param name="container">What they are in.</param>
    /// <param name="asked">What <see cref="IContainer.Find"/> gives for the names.</param>
    internal static List<IReadOnlyList<ContainerEntry>> Named(IContainer container, IEnumerable<ContainerEntry> asked)
    {
        var meant = asked.ToHashSet();
        var names = meant.Select(e => e.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. container.Entries.Where(e => names.Contains(e.Name)).GroupBy(e => container.Find(e.Name)!).Where(g => meant.Contains(g.Key)).Select(g => g.ToList())];
    }

    /// <summary>The same for the entries that match a <c>--filter</c>.</summary>
    internal static List<IReadOnlyList<ContainerEntry>> Matching(IContainer container, string filter) =>
        Named(container, container.Entries.Where(e => Matches(filter, e.Name)).Select(e => container.Find(e.Name)!));

    /// <summary>Of entries with one name, the one to work on, and the finding that says so when there are several.</summary>
    /// <param name="container">What they are in.</param>
    /// <param name="copies">The entries of that name, in stored order.</param>
    /// <param name="done">What is done with it ("extracted").</param>
    internal static (ContainerEntry Used, IReadOnlyList<Finding> Findings) UsedCopy(IContainer container, IReadOnlyList<ContainerEntry> copies, string done)
    {
        var used = container.Find(copies[0].Name) ?? copies[^1];
        if (copies.Count == 1) return (used, []);
        string which = ReferenceEquals(used, copies[^1]) ? $"The last one is {done}: the game uses the last one loaded." : $"The first one is {done}, which is the one Cairn reads.";
        return (used, Finding.Attach([new Finding(CommonRules.RepeatedName, Severity.Warning,
            string.Create(CultureInfo.InvariantCulture, $"{copies.Count:N0} entries are named '{used.Name}'. {which}"))], used.ToInput()));
    }

    /// <summary>
    /// The paths of a folder's files, sorted ignoring case so the order is the same everywhere. Folders that may not be
    /// read are passed over, and links to other folders are not followed.
    /// </summary>
    public static IReadOnlyList<string> InFolder(string folder, bool recursive)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = recursive, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        return [.. Directory.EnumerateFiles(folder, "*", options).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ThenBy(p => p, StringComparer.Ordinal)];
    }

    /// <summary>A path below <paramref name="folder"/> as the output shows it: "textures/rock02.tga".</summary>
    public static string RelativeName(string folder, string path) => JsonOutput.Path(Path.GetRelativePath(folder, path));

    /// <summary>Whether a name matches a <c>--filter</c>: with * or ? as wildcards over the whole name, else anywhere in it. Case is ignored.</summary>
    public static bool Matches(string? filter, string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (string.IsNullOrEmpty(filter)) return true;
        return filter.AsSpan().ContainsAny('*', '?')
            ? FileSystemName.MatchesSimpleExpression(filter, name, ignoreCase: true)
            : name.Contains(filter, StringComparison.OrdinalIgnoreCase);
    }
}
