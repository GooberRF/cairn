#if CAIRN_MODULE_VPP
using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using Cairn.Formats;
using Cairn.Formats.Alpine;
using Cairn.Formats.Rf2;
using Cairn.Formats.Vpp;
using Cairn.Formats.XForge;
using Cairn.Vpp.Alpine;
using Cairn.Vpp.Editing;
using Cairn.Vpp.Model;
using Cairn.Vpp.Ps2;
using Cairn.Vpp.Rf2;
using Cairn.Vpp.Validation;
using Cairn.Vpp.XForge;

namespace Cairn.Automation.Handlers;

/// <summary>
/// Packfiles (.vpp, the PlayStation 2 version's included) and the archives read like them: Red Faction II groups
/// (.toc_group with its .packfile), Alpine Faction cache packs (.cache) and N-Gage archives (.cfl).
/// </summary>
public sealed class VppHandler : IContainerHandler
{
    private const string CacheKind = "Alpine Faction cache pack", CflKind = "N-Gage archive";

    // the package of a file is asked for by several members in turn, and opening an archive can mean unpacking all of it
    private readonly ConditionalWeakTable<FileInput, VppPackage> _packages = new();

    public string Id => "vpp";

    public string Title => "Packfile";

    public IReadOnlyList<string> Extensions { get; } =
        [".vpp", Rf2TocGroup.Extension, Rf2TocGroup.PackfileExtension, CachePack.Extension, CflArchive.Extension];

    public FormatCapabilities Capabilities => FormatCapabilities.Inspect | FormatCapabilities.Check | FormatCapabilities.Save | FormatCapabilities.Container;

    public FormatCapabilities CapabilitiesOf(string extension) => extension == ".vpp" ? Capabilities : Capabilities & ~FormatCapabilities.Save;

    public int Claim(FileInput file)
    {
        // it has no header: what it starts with is its first entry, which another handler may recognise
        if (file.Extension == Rf2TocGroup.PackfileExtension) return Claims.Recognised + 1;
        byte[] head = file.Head(4);
        uint signature = head.Length == 4 ? BinaryPrimitives.ReadUInt32LittleEndian(head) : 0;
        // a cache pack or a CFL archive is opened by its extension, so only a packfile is taken under any name
        bool recognised = signature == VppArchive.Signature
            || (signature == CachePack.Signature && CachePacks.IsCachePack(file.Name))
            || (signature == CflArchive.Signature && CflArchives.IsCflArchive(file.Name));
        return recognised ? Claims.Recognised : Extensions.Contains(file.Extension) ? Claims.ByName : Claims.NotMine;
    }

    public JsonObject Inspect(FileInput file, Session session, DetailLevel detail)
    {
        var package = Open(file);
        var json = new JsonObject
        {
            ["kind"] = KindOf(package),
            ["readOnly"] = package.IsReadOnly,
            ["entries"] = package.Count,
            ["dataBytes"] = package.DataBytes,
        };
        if (!package.IsReadOnly) json["playStation2"] = Ps2Packfiles.IsPs2(package);
        if (detail == DetailLevel.Brief) return json;

        var facts = package.Rf2?.Facts(package.Items) ?? package.Cache?.Facts(package.Items) ?? package.Cfl?.Facts(package.Items);
        if (facts is not null) json["facts"] = FileFacts.Rows(facts);
        json["types"] = new JsonArray([.. package.Items
            .GroupBy(i => VppNames.ExtensionOf(i.Name), StringComparer.Ordinal)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new JsonObject { ["extension"] = g.Key, ["count"] = g.Count(), ["bytes"] = g.Sum(i => i.Size) })]);
        if (detail == DetailLevel.Full)
            json["contents"] = new JsonArray([.. package.Items.Select(i => new JsonObject { ["name"] = i.Name, ["size"] = i.Size })]);
        return json;
    }

    public string Describe(FileInput file, Session session)
    {
        static string Line(string kind, int count) => $"{kind}, {count:N0} {(count == 1 ? "entry" : "entries")}";
        try
        {
            // opening a cache pack or a CFL archive checks all of it: for one line of a list its index is enough
            if (file.DiskPath is { } path && CachePacks.IsCachePack(file.Name)) return Line(CacheKind, CachePack.Open(path).Entries.Count);
            if (file.DiskPath is { } archive && CflArchives.IsCflArchive(file.Name)) return Line(CflKind, CflArchive.Open(archive).Entries.Count);
            var package = Open(file);
            return Line(KindOf(package), package.Count);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return $"unreadable: {ex.Message}";
        }
    }

    public IReadOnlyList<Finding> Check(FileInput file, Session session)
    {
        // nothing is wrong with an archive that is only opened from the disk
        if (file.DiskPath is null && !OpensInside(file)) return [MediaRules.Unchecked(NotOnDisk(file).Message)];
        return [.. VppValidator.Validate(Open(file)).Select(From)];
    }

    public IReadOnlyList<string> CheckNotes(FileInput file, IReadOnlyList<Finding> findings, Session session)
    {
        ArgumentNullException.ThrowIfNull(file);
        return file.DiskPath is null && OpensInside(file) ? ["A packfile inside a packfile is checked as a whole, and its entries are not. The game does not load it from there. Extract it and check it on its own to have its entries checked."] : [];
    }

    /// <summary>One problem as a finding.</summary>
    internal static Finding From(VppProblem problem) => new(problem.Code, Severities.From(problem.Severity), problem.Message)
    {
        Help = ReferenceRules.Find(problem.Code)?.Help,
        Location = problem.EntryName is null ? null : new JsonObject { ["entry"] = problem.EntryName },
    };

    /// <summary>Only a packfile that is one, and not the PlayStation 2 version's, which has the same layout: what it holds tells.</summary>
    public bool CanChange(FileInput file)
    {
        if (file.Extension != ".vpp" || !IsPackfile(file)) return false;
        try
        {
            using var stream = file.Open();
            return !VppArchive.Read(stream, file.Name).Entries.Any(e => Ps2Packfiles.IsPs2Name(e.Name));
        }
        catch (Exception ex) when (ex is AssetFormatException or InvalidDataException or EndOfStreamException) { return false; }
    }

    public IReadOnlyList<RuleInfo> Rules { get; } =
        [.. RuleInfo.FromTitles([.. VppValidator.Rules, .. Rf2Packfiles.Rules, .. CachePacks.Rules, .. CflArchives.Rules]), .. MediaRules.All.Where(r => r.Code == MediaRules.NotChecked)];

    // entries are named by the packfile on the disk that holds them, which one inside another is not
    public IContainer OpenContainer(FileInput file) => new VppContainer(Open(file), file.DiskPath ?? throw NotOnDisk(file));

    // a .packfile's entries are its group's
    public bool IsSearchedInFolder(FileInput file, IReadOnlySet<string> folderFiles) =>
        file.Extension != Rf2TocGroup.PackfileExtension || file.DiskPath is not { } path || !GroupsOf(path).Any(folderFiles.Contains);

    private VppPackage Open(FileInput file) => _packages.GetValue(file, static f => OpenPackage(f));

    private static VppPackage OpenPackage(FileInput file)
    {
        if (file.DiskPath is not { } path) return OpensInside(file) ? OpenInside(file) : throw NotOnDisk(file);
        if (file.Extension == Rf2TocGroup.PackfileExtension)
        {
            path = GroupsOf(path).FirstOrDefault(File.Exists)
                ?? throw new AssetFormatException($"'{file.Name}' holds only data: the list of its files is in {Path.ChangeExtension(file.Name, Rf2TocGroup.Extension)}, which is neither beside it nor in the folder above. Give the {Rf2TocGroup.Extension} file.");
        }
        if (Rf2Packfiles.IsGroupFile(path)) return Rf2Packfiles.Open(path);
        if (CachePacks.IsCachePack(path)) return CachePacks.Open(path);
        if (CflArchives.IsCflArchive(path)) return CflArchives.Open(path);
        return VppPackage.Open(path);
    }

    private static VppPackage OpenInside(FileInput file)
    {
        // an entry that is unpacked as it is read cannot be read from any place: from memory it can
        using (var stream = file.Open())
            if (!stream.CanSeek) file.ReadAll();
        return VppPackage.OpenInside(file.Open, file.Name, file.Size);
    }

    private static AssetFormatException NotOnDisk(FileInput file) =>
        new($"'{file.Name}' is stored inside {Path.GetFileName(file.ArchivePath)}. Extract it first: an archive is read from the disk.");

    /// <summary>Whether an entry of a packfile or archive is opened where it is: a packfile, and not an archive of another kind.</summary>
    private static bool OpensInside(FileInput file) => file.Extension == ".vpp" || IsPackfile(file);

    private static bool IsPackfile(FileInput file) => file.Head(4) is { Length: 4 } head && BinaryPrimitives.ReadUInt32LittleEndian(head) == VppArchive.Signature;

    /// <summary>Where the group with the list of a .packfile's files can be: beside it, or in the folder above, where the game keeps it.</summary>
    private static IEnumerable<string> GroupsOf(string packfile)
    {
        string group = Path.ChangeExtension(Path.GetFileName(packfile), Rf2TocGroup.Extension), folder = Path.GetDirectoryName(packfile)!;
        return new[] { folder, Path.GetDirectoryName(folder) }.OfType<string>().Select(f => Path.Combine(f, group));
    }

    private static string KindOf(VppPackage package) =>
        package.Rf2 is not null ? "Red Faction II packfile group"
        : package.Cache is not null ? CacheKind
        : package.Cfl is not null ? CflKind
        : "packfile";
}

/// <summary>An open packfile as a container.</summary>
public sealed class VppContainer : IContainer
{
    private readonly bool _lastWins;
    private readonly Dictionary<string, ContainerEntry> _exact = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ContainerEntry> _byName = new(VppNames.Comparer);

    /// <param name="package">The package as opened.</param>
    /// <param name="path">The file it was opened from.</param>
    public VppContainer(VppPackage package, string path)
    {
        ArgumentNullException.ThrowIfNull(package);
        Package = package;
        Path = path;
        Entries = [.. package.Items.Select(i => new ContainerEntry(this, i.Name, i.Size, i.Source.Open))];
        // of entries with one name the game uses the last (VPP005); of an archive's, Cairn reads the first (CFL003)
        _lastWins = !package.IsReadOnly;
        foreach (var entry in Entries)
        {
            Add(_exact, entry);
            Add(_byName, entry);
        }
    }

    /// <summary>The package itself, for what only a packfile has.</summary>
    public VppPackage Package { get; }

    public string Path { get; }

    public IReadOnlyList<ContainerEntry> Entries { get; }

    public ContainerEntry? Find(string name) =>
        _lastWins ? _byName.GetValueOrDefault(name) : _exact.GetValueOrDefault(name) ?? _byName.GetValueOrDefault(name);

    private void Add(Dictionary<string, ContainerEntry> index, ContainerEntry entry)
    {
        if (_lastWins) index[entry.Name] = entry;
        else index.TryAdd(entry.Name, entry);
    }
}
#endif
