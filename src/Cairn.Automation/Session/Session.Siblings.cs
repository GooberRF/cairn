#if CAIRN_MODULE_RFA || CAIRN_MODULE_LVL
using Cairn.Formats;
using Cairn.Rfa.Formats.Legacy;

namespace Cairn.Automation.Sessions;

// The files an entry of a packfile came with.
public sealed partial class Session
{
    /// <summary>The other entries of an entry's packfile, where a mesh, clip or level of another game finds what belongs to it; null for a loose file.</summary>
    internal static MeshSiblings? SiblingsOf(FileInput file)
    {
        if (file.Container is not { } container) return null;
        byte[]? Bytes(string name, Func<FileInput, byte[]> read)
        {
            if (string.IsNullOrEmpty(name) || container.Find(Path.GetFileName(name)) is not { } entry) return null;
            try { return read(entry.ToInput()); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or AssetFormatException or InvalidDataException) { return null; }
        }
        return new MeshSiblings(Path.GetFileName(container.Path), () => [.. container.Entries.Select(e => e.Name)],
            name => !string.IsNullOrEmpty(name) && container.Find(Path.GetFileName(name)) is not null,
            name => Bytes(name, f => f.ReadAll()), (name, count) => count < 0 ? null : Bytes(name, f => f.Head(count)));
    }
}
#endif
