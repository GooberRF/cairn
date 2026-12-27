namespace Cairn.Rfa.Formats.Legacy;

/// <summary>
/// The files beside a mesh or clip (the rest of its packfile, or its folder), by bare name: where a Red Faction II or
/// N-Gage mesh finds its textures and a Red Faction II clip its character. The functions are called from any thread and
/// give false or null for a name that is gone.
/// </summary>
/// <param name="label">Where the files are, for messages ("maps.vpp").</param>
/// <param name="names">Lists the names (asked for only when they are needed).</param>
/// <param name="contains">True when there is a file of the name.</param>
/// <param name="read">A whole file, or null.</param>
/// <param name="readHead">The first bytes of a file (all of a shorter one), or null.</param>
public sealed class MeshSiblings(string label, Func<IReadOnlyList<string>> names, Func<string, bool> contains, Func<string, byte[]?> read, Func<string, int, byte[]?> readHead)
{
    /// <summary>Where the files are, for messages.</summary>
    public string Label => label;

    /// <summary>The names.</summary>
    public IReadOnlyList<string> Names => names();

    /// <summary>True when there is a file named <paramref name="name"/>.</summary>
    public bool Contains(string name) => contains(name);

    /// <summary>The whole file named <paramref name="name"/>, or null.</summary>
    public byte[]? Read(string name) => read(name);

    /// <summary>The first <paramref name="count"/> bytes of the file named <paramref name="name"/> (all of a shorter one), or null.</summary>
    public byte[]? ReadHead(string name, int count) => readHead(name, count);

    /// <summary>
    /// A resolver that looks among <paramref name="siblings"/> first, then as <paramref name="under"/> does; <paramref name="under"/>
    /// itself without siblings.
    /// </summary>
    public static AssetResolver? Layer(MeshSiblings? siblings, AssetResolver? under) =>
        siblings is null ? under
            : (under ?? new AssetResolver(new AssetResolverOptions())).WithOverlay(siblings.Label, siblings.Contains,
                name => siblings.Read(name) is { } bytes ? new MemoryStream(bytes, writable: false) : null);

    /// <summary>The characters and texture packs of a folder (a loose Red Faction II clip's neighbours).</summary>
    public static MeshSiblings ForFolder(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        var names = new Lazy<IReadOnlyList<string>>(() =>
        {
            try { return [.. Directory.EnumerateFiles(folder, "*.rfc").Concat(Directory.EnumerateFiles(folder, "*.peg")).Select(Path.GetFileName).OfType<string>()]; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
        });
        bool Contains(string name) => !string.IsNullOrEmpty(name) && File.Exists(Path.Combine(folder, Path.GetFileName(name)));
        byte[]? Read(string name)
        {
            try { return Contains(name) ? File.ReadAllBytes(Path.Combine(folder, Path.GetFileName(name))) : null; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        }
        // only the first bytes of the file (a character's skeleton comes first)
        byte[]? ReadHead(string name, int count)
        {
            if (count < 0 || !Contains(name)) return null;
            try
            {
                using var stream = new FileStream(Path.Combine(folder, Path.GetFileName(name)), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                var buffer = new byte[(int)Math.Min(stream.Length, count)];
                stream.ReadExactly(buffer);
                return buffer;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        }
        return new MeshSiblings(folder, () => names.Value, Contains, Read, ReadHead);
    }
}
