using System.IO;
using Cairn.Assets;

namespace Cairn.Vfx.Rfe;

/// <summary>Where an effect's files are: the names beside it, how to read them, and the Red Faction II install, if known.</summary>
/// <param name="Label">Where the siblings are ("Botmatch_vfx.toc_group", a folder).</param>
/// <param name="Names">The sibling names.</param>
/// <param name="Read">Reads the first bytes (int.MaxValue: all) of a sibling, or null.</param>
/// <param name="Install">The Red Faction II game folder, or null.</param>
/// <param name="Source">The full path of the folder or packfile the siblings are, or null when not known (their texture index is then not kept).</param>
public sealed record RfeSurroundings(string Label, IReadOnlyList<string> Names, Func<string, int, byte[]?> Read, string? Install, string? Source = null)
{
    /// <summary>Nothing beside the effect.</summary>
    public static RfeSurroundings None { get; } = new("", [], (_, _) => null, null);

    /// <summary>The files of the folder of <paramref name="path"/>.</summary>
    public static RfeSurroundings ForFolder(string path)
    {
        string folder = Path.GetDirectoryName(Path.GetFullPath(path)) ?? "";
        IReadOnlyList<string> names = [];
        try { names = [.. Directory.EnumerateFiles(folder).Select(f => Path.GetFileName(f))]; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
        return new(Path.GetFileName(folder), names, (n, c) => ReadFile(Path.Combine(folder, Path.GetFileName(n)), c), RfeTextures.InstallOf(path), folder);
    }

    /// <summary>The <c>.peg</c> packs of an effect's textures here (see <see cref="RfeTextures.PacksFor"/>). Reads files: call off the UI thread.</summary>
    public PegTextureSet PacksFor(string effectName, RfeFile effect)
    {
        ArgumentNullException.ThrowIfNull(effect);
        return RfeTextures.PacksFor(effectName, [.. effect.Textures.Where(t => t.Length > 0)], Names, Read, Label.Length > 0 ? Label : "nothing beside it", Install, Source);
    }

    private static byte[]? ReadFile(string path, int count)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var buffer = new byte[(int)Math.Min(stream.Length, count)];
            stream.ReadExactly(buffer);
            return buffer;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return null; }
    }
}
