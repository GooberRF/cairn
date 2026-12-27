using System.Security.Cryptography;
using Cairn.Formats;

namespace Cairn.Automation.Handlers;

/// <summary>
/// One file a handler works on: a loose file, or one entry of a packfile or archive. Nothing is read until it is asked
/// for, and what was read is kept, so make a new one for each use rather than holding many.
/// </summary>
public sealed class FileInput
{
    /// <summary>The largest file <see cref="ReadAll"/> takes into memory. A size a file states is never trusted.</summary>
    public const int MaxBytes = 256 << 20;

    private readonly Func<Stream> _open;
    private byte[]? _head;
    private byte[]? _all;

    private FileInput(string name, long size, Func<Stream> open)
    {
        Name = name;
        Size = size;
        _open = open;
    }

    /// <summary>The bare file or entry name. An entry's name comes from the packfile and can hold anything.</summary>
    public string Name { get; }

    /// <summary>The size in bytes; for an entry, as the packfile lists it.</summary>
    public long Size { get; }

    /// <summary>The full path of a loose file; null for an entry.</summary>
    public string? DiskPath { get; private init; }

    /// <summary>The container an entry is in; null for a loose file.</summary>
    public IContainer? Container { get; private init; }

    /// <summary>The full path of the packfile or archive an entry is in; null for a loose file.</summary>
    public string? ArchivePath => Container?.Path;

    /// <summary>The lower-case extension with its dot, or "".</summary>
    public string Extension
    {
        get
        {
            int dot = Name.LastIndexOf('.');
            return dot < 0 || dot == Name.Length - 1 ? string.Empty : Name[dot..].ToLowerInvariant();
        }
    }

    /// <summary>A file on disk.</summary>
    /// <exception cref="AutomationException">It does not exist, is a folder, or cannot be looked at (exit code 4).</exception>
    public static FileInput FromDisk(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        string full = Path.GetFullPath(path);
        var info = new FileInfo(full);
        if (!info.Exists)
            throw AutomationException.File(Directory.Exists(full) ? $"'{JsonOutput.Path(full)}' is a folder, not a file." : $"'{JsonOutput.Path(full)}' does not exist.");
        // others may be writing or replacing the file, as the app's own readers allow
        return new FileInput(info.Name, info.Length, () => new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { DiskPath = full };
    }

    /// <summary>What the file at <paramref name="path"/> would be with other content: it is looked at as that file, and nothing on disk is read.</summary>
    public static FileInput FromMemory(string path, byte[] data)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(data);
        string full = Path.GetFullPath(path);
        return new FileInput(Path.GetFileName(full), data.LongLength, () => new MemoryStream(data, writable: false)) { DiskPath = full, _all = data };
    }

    /// <summary>The same for content that is in another file, such as one about to replace it.</summary>
    internal static FileInput FromContentOf(string path, string contentPath)
    {
        string full = Path.GetFullPath(path);
        return new FileInput(Path.GetFileName(full), new FileInfo(contentPath).Length, () => new FileStream(contentPath, FileMode.Open, FileAccess.Read, FileShare.Read)) { DiskPath = full };
    }

    /// <summary>An entry of <paramref name="container"/>.</summary>
    public static FileInput FromEntry(IContainer container, string name, long size, Func<Stream> open)
    {
        ArgumentNullException.ThrowIfNull(container);
        return new FileInput(name, size, open) { Container = container };
    }

    /// <summary>A fresh stream over the data.</summary>
    public Stream Open() => _all is null ? _open() : new MemoryStream(_all, writable: false);

    /// <summary>The first <paramref name="count"/> bytes, or fewer when the file is shorter.</summary>
    public byte[] Head(int count)
    {
        if (_all is not null) return _all.Length <= count ? _all : _all[..count];
        if (_head is null || (_head.Length < count && _head.Length < Size))
        {
            using var stream = Open();
            // several handlers look at the start in turn, most of them at a few bytes: one read serves them
            _head = FileBytes.ReadPrefix(stream, (int)Math.Min(Math.Max(count, 64), Math.Max(0, Size)));
        }
        return _head.Length <= count ? _head : _head[..count];
    }

    /// <summary>The whole file.</summary>
    /// <exception cref="AssetFormatException">It is larger than <see cref="MaxBytes"/>, or ends before its listed size.</exception>
    /// <exception cref="IOException">It cannot be read.</exception>
    public byte[] ReadAll()
    {
        if (_all is not null) return _all;
        if (Size > MaxBytes) throw new AssetFormatException($"'{Name}' is too large to read into memory ({Size:N0} bytes; at most {MaxBytes:N0}).");
        using var stream = Open();
        using var memory = new MemoryStream();
        var buffer = new byte[81920];
        for (int read; (read = stream.Read(buffer, 0, buffer.Length)) > 0;)
        {
            if (memory.Length + read > MaxBytes) throw new AssetFormatException($"'{Name}' is too large to read into memory (more than {MaxBytes:N0} bytes).");
            memory.Write(buffer, 0, read);
        }
        if (Container is not null && memory.Length < Size) throw new AssetFormatException($"'{Name}' ends after {memory.Length:N0} of its {Size:N0} bytes.");
        return _all = memory.ToArray();
    }

    /// <summary>The SHA-256 of the data, in lower-case hexadecimal.</summary>
    public string Sha256()
    {
        using var stream = Open();
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }
}
