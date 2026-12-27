using System.Text;
using Cairn.Formats;
using Cairn.Formats.Vpp;

namespace Cairn.Vpp.Model;

/// <summary>Size and timestamp of a packfile when it was opened, so a save can tell that it changed underneath.</summary>
public sealed record VppArchiveStamp(long Length, DateTime LastWriteUtc)
{
    public static VppArchiveStamp Of(string path)
    {
        var info = new FileInfo(path);
        return new VppArchiveStamp(info.Length, info.LastWriteTimeUtc);
    }
}

/// <summary>
/// An immutable packfile: an ordered list of named entries whose data lives in the original archive,
/// in files on disk or in memory. Edits (<see cref="Editing.VppEdit"/>) return new packages, so a
/// document can keep them in an undo history. Names are compared ignoring case, as the game does.
/// </summary>
public sealed class VppPackage
{
    private Dictionary<string, int>? _index;
    private Dictionary<string, List<int>>? _named;

    /// <summary>Creates a package from parts. <paramref name="path"/> is null for a packfile that was never saved.</summary>
    public VppPackage(string? path, ImmutableArray<VppItem> items, VppArchiveStamp? stamp = null)
    {
        Path = path;
        Items = items.IsDefault ? [] : items;
        Stamp = stamp;
    }

    /// <summary>An empty, never-saved packfile.</summary>
    public static VppPackage Empty { get; } = new(null, []);

    /// <summary>The packfile on disk this package was opened from or last saved to; null when new.</summary>
    public string? Path { get; }

    /// <summary>The entries in directory order.</summary>
    public ImmutableArray<VppItem> Items { get; }

    /// <summary>Length and timestamp of <see cref="Path"/> when it was read; null for a new package.</summary>
    public VppArchiveStamp? Stamp { get; }

    /// <summary>Number of entries.</summary>
    public int Count => Items.Length;

    /// <summary>Total data bytes (without padding).</summary>
    public long DataBytes => Items.Sum(i => i.Size);

    /// <summary>The size the packfile will have when written: header, directory and data, each padded to 2048 bytes.</summary>
    public long ArchiveBytes => ComputeArchiveBytes(Items.Select(i => i.Size), Items.Length);

    /// <summary>True when any entry was added, replaced, renamed, removed or moved since the package was read.</summary>
    public bool IsModified
    {
        get
        {
            if (Path is null) return true;
            for (int i = 0; i < Items.Length; i++)
            {
                if (Items[i].State != VppItemState.Original || Items[i].OriginalIndex != i) return true;
            }
            return OriginalCount != Items.Length;
        }
    }

    /// <summary>Entry count of the directory on disk when the package was read.</summary>
    public int OriginalCount { get; init; }

    /// <summary>
    /// Finds an entry by name (ignoring case); -1 when absent. Of a packfile's entries with one name it is the last, the one
    /// the game uses; of a read-only archive's (<see cref="IsReadOnly"/>) the first.
    /// </summary>
    public int IndexOf(string name)
    {
        var index = _index;
        if (index is null)
        {
            index = new Dictionary<string, int>(Items.Length, Editing.VppNames.Comparer);
            for (int i = 0; i < Items.Length; i++)
            {
                // of a packfile's entries with one name the game uses the last (VPP005); of an archive that is only read, the first counts
                if (IsReadOnly) index.TryAdd(Items[i].Name, i);
                else index[Items[i].Name] = i;
            }
            _index = index;
        }
        return index.TryGetValue(name, out int at) ? at : -1;
    }

    /// <summary>
    /// Finds an entry taken from this package or an earlier snapshot of it (a selected row); -1 when it is gone. A name can
    /// be there twice, so the name alone counts only where a single entry has it.
    /// </summary>
    public int IndexOf(VppItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var named = Named(item.Name);
        int at = named.FindIndex(i => ReferenceEquals(Items[i], item));
        if (at < 0) at = named.Count == 1 ? 0 : named.FindIndex(i => Items[i] == item);
        return at < 0 ? -1 : named[at];
    }

    /// <summary>
    /// The entry that <paramref name="item"/> of the snapshot <paramref name="before"/> is in this one: the item itself, or
    /// (a save and a replacement make new items) the one in its place among as many entries of its name. When the number
    /// changed, the one of its name if it was the only one; else null.
    /// </summary>
    public VppItem? SameEntry(VppPackage before, VppItem item)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(item);
        List<int> old = before.Named(item.Name), now = Named(item.Name);
        if (now.Exists(i => ReferenceEquals(Items[i], item))) return item;
        int place = old.FindIndex(i => ReferenceEquals(before.Items[i], item));
        return place >= 0 && old.Count == now.Count ? Items[now[place]] : old.Count <= 1 ? Find(item.Name) : null;
    }

    /// <summary>The positions of the entries with this name (ignoring case), in order.</summary>
    private List<int> Named(string name)
    {
        _named ??= Enumerable.Range(0, Items.Length).GroupBy(i => Items[i].Name, Editing.VppNames.Comparer).ToDictionary(g => g.Key, g => g.ToList(), Editing.VppNames.Comparer);
        return _named.GetValueOrDefault(name) ?? [];
    }

    /// <summary>True when an entry has this name (ignoring case).</summary>
    public bool Contains(string name) => IndexOf(name) >= 0;

    /// <summary>The entry with this name (ignoring case), or null.</summary>
    public VppItem? Find(string name) => IndexOf(name) is int i and >= 0 ? Items[i] : null;

    /// <summary>A package with other entries and the same path and stamp; this instance when the list is the same.</summary>
    public VppPackage WithItems(ImmutableArray<VppItem> items)
    {
        if (items == Items) return this;
        if (items.Length == Items.Length)
        {
            bool same = true;
            for (int i = 0; i < items.Length && same; i++) same = ReferenceEquals(items[i], Items[i]) || items[i] == Items[i];
            if (same) return this;
        }
        return new VppPackage(Path, items, Stamp) { OriginalCount = OriginalCount, HeaderArchiveSize = HeaderArchiveSize, Rf2 = Rf2, Cache = Cache, Cfl = Cfl };
    }

    /// <summary>The size a packfile with these entry sizes occupies on disk.</summary>
    public static long ComputeArchiveBytes(IEnumerable<long> sizes, int count)
    {
        long total = VppArchive.BlockSize + AlignUp((long)count * VppArchive.EntryBytes);
        foreach (long size in sizes) total += AlignUp(size);
        return total;
    }

    /// <summary>Rounds up to the 2048-byte block size.</summary>
    public static long AlignUp(long value) => (value + VppArchive.BlockSize - 1) / VppArchive.BlockSize * VppArchive.BlockSize;

    /// <summary>
    /// Opens a packfile's directory (no file data is read). Names are taken byte for byte (Latin-1) so
    /// that an unmodified packfile writes back identically.
    /// </summary>
    /// <exception cref="AssetFormatException">The file is not a readable RF1 packfile.</exception>
    /// <exception cref="IOException">The file cannot be read.</exception>
    public static VppPackage Open(string path)
    {
        string full = System.IO.Path.GetFullPath(path);
        using var stream = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096);
        return Read(stream, full, full, VppArchiveStamp.Of(full), e => new ArchiveSource(full, e.Offset, e.Size));
    }

    /// <summary>
    /// The same for a packfile stored inside another. It has no <see cref="Path"/>, so it is looked at and never saved in place.
    /// </summary>
    /// <param name="open">Opens the packfile's data as a stream that can seek.</param>
    /// <param name="name">What messages call it.</param>
    /// <param name="length">Its size in bytes.</param>
    /// <exception cref="AssetFormatException">It is not a readable RF1 packfile.</exception>
    public static VppPackage OpenInside(Func<Stream> open, string name, long length)
    {
        ArgumentNullException.ThrowIfNull(open);
        using var stream = open();
        return Read(stream, name, null, new VppArchiveStamp(length, default), e => new NestedSource(open, name, e.Offset, e.Size));
    }

    private static VppPackage Read(Stream stream, string shownAs, string? path, VppArchiveStamp stamp, Func<VppEntry, VppSource> source)
    {
        var archive = VppArchive.Read(stream, shownAs);
        var names = ReadRawNames(stream, archive.Entries.Count, shownAs);
        stream.Position = 12;
        var sizeField = new byte[4];
        stream.ReadExactly(sizeField);
        var items = ImmutableArray.CreateBuilder<VppItem>(archive.Entries.Count);
        for (int i = 0; i < archive.Entries.Count; i++)
        {
            var entry = archive.Entries[i];
            string name = names[i];
            items.Add(new VppItem(name, source(entry), VppItemState.Original)
            {
                OriginalName = name,
                OriginalIndex = i,
            });
        }
        int count = items.Count;
        return new VppPackage(path, items.MoveToImmutable(), stamp)
        {
            OriginalCount = count,
            HeaderArchiveSize = BitConverter.ToUInt32(sizeField),
        };
    }

    /// <summary>The archive-size field of the header when the package was read (the game never checks it).</summary>
    public long? HeaderArchiveSize { get; init; }

    /// <summary>
    /// For a Red Faction II packfile group (<c>.toc_group</c>): what the group says and where its data is. Such a
    /// package is read only (<see cref="IsReadOnly"/>); null for an RF1 packfile.
    /// </summary>
    public Rf2.Rf2GroupInfo? Rf2 { get; init; }

    /// <summary>
    /// For an Alpine Faction cache pack (<c>.cache</c>): what the pack says. Such a package is read only
    /// (<see cref="IsReadOnly"/>); null for a packfile.
    /// </summary>
    public Alpine.CachePackInfo? Cache { get; init; }

    /// <summary>
    /// For an X-Forge CFL archive (<c>.cfl</c>, Red Faction for N-Gage): what the archive says. Such a package is read
    /// only (<see cref="IsReadOnly"/>); null for a packfile.
    /// </summary>
    public XForge.CflArchiveInfo? Cfl { get; init; }

    /// <summary>True when the package may not be edited or saved (a Red Faction II packfile group, an Alpine Faction cache pack or a CFL archive).</summary>
    public bool IsReadOnly => Rf2 is not null || Cache is not null || Cfl is not null;

    /// <summary>
    /// True when the entry list is exactly the packfile's on disk (same entries, names, sizes and order),
    /// so the writer may copy the original directory slack and keep the file byte-identical.
    /// </summary>
    public bool HasOriginalDirectory
    {
        get
        {
            if (Path is null || Items.Length != OriginalCount) return false;
            for (int i = 0; i < Items.Length; i++)
            {
                var item = Items[i];
                if (item.State != VppItemState.Original || item.OriginalIndex != i || item.Source is not ArchiveSource a
                    || !string.Equals(a.ArchivePath, Path, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }
            return true;
        }
    }

    /// <summary>
    /// The shared reader decodes names as trimmed ASCII; the editor needs them exactly as stored
    /// (Latin-1, untrimmed) so they survive a re-save. The directory is small, so it is read again.
    /// </summary>
    private static string[] ReadRawNames(Stream stream, int count, string path)
    {
        stream.Position = VppArchive.BlockSize;
        var directory = new byte[count * VppArchive.EntryBytes];
        int read = 0;
        while (read < directory.Length)
        {
            int n = stream.Read(directory, read, directory.Length - read);
            if (n <= 0) throw new VppFormatException($"'{path}' ends before its directory does.");
            read += n;
        }
        var names = new string[count];
        for (int i = 0; i < count; i++)
        {
            int at = i * VppArchive.EntryBytes;
            int nul = Array.IndexOf(directory, (byte)0, at, VppArchive.NameBytes);
            int length = nul < 0 ? VppArchive.NameBytes : nul - at;
            names[i] = Encoding.Latin1.GetString(directory, at, length);
        }
        return names;
    }
}
