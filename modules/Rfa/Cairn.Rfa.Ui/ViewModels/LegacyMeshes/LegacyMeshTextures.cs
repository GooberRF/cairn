using Cairn.Rfa.Formats.Legacy;

namespace Cairn.Rfa.Ui.ViewModels;

/// <summary>
/// <see cref="LegacyMeshResolvers"/> over the shell's <see cref="IAssetSiblings"/>: where a legacy mesh's tab, packfile
/// preview and conversions find its textures.
/// </summary>
internal static class LegacyMeshTextures
{
    /// <summary>
    /// The resolver of a legacy mesh tab: for a Red Faction II mesh its <c>.peg</c> textures (and the rest of its
    /// packfile, for a work copy) first, then <paramref name="under"/>; for an N-Gage scene its textures as its conversion
    /// writes them; null for any other mesh (the tab's usual resolver applies).
    /// </summary>
    public static AssetResolver? ResolverFor(LegacyMeshSource source, string meshName, string? filePath, IAssetSiblings? siblings, AssetResolver under) =>
        LegacyMeshResolvers.ResolverFor(source, meshName, filePath, siblings.ForMesh(), under);

    /// <summary>The texture packs of a tab's Red Faction II mesh (for conversions), or null for any other mesh.</summary>
    public static PegTextureSet? PacksForTab(LegacyMeshSource source, string meshName, string? filePath, IAssetSiblings? siblings) =>
        LegacyMeshResolvers.PacksFor(source, meshName, filePath, siblings.ForMesh());

    /// <summary>
    /// The resolver of a packfile preview of <paramref name="fileName"/>: for a Red Faction II mesh the textures in the
    /// <c>.peg</c> entries beside it and the other entries, then <paramref name="under"/>; otherwise the siblings over
    /// <paramref name="under"/>, as every preview does.
    /// </summary>
    public static AssetResolver? PreviewResolver(byte[] bytes, string fileName, IAssetSiblings? siblings, AssetResolver? under) =>
        LegacyMeshResolvers.PreviewResolver(bytes, fileName, siblings.ForMesh(), under);

    /// <summary>The packs beside a packfile entry for a batch conversion, from the packfile's entries.</summary>
    public static PegTextureSet PacksForEntry(string entryName, IReadOnlyCollection<ArchiveBatchEntry> entries, string archiveName)
    {
        var byName = new Dictionary<string, ArchiveBatchEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in entries) byName.TryAdd(e.Name, e);
        bool character = entryName.EndsWith(".rfc", StringComparison.OrdinalIgnoreCase);
        return LegacyMeshSupport.TexturePacksFor(entryName, character, byName.Keys, n => byName.TryGetValue(n, out var e) ? e.Read() : null, LegacyMeshResolvers.Label(entryName, archiveName));
    }

    /// <summary>
    /// The resolver of a packfile preview of an N-Gage scene: the files its conversion makes (the colours of untextured
    /// parts), then the siblings, then <paramref name="under"/>.
    /// </summary>
    public static AssetResolver? PreviewResolver(LegacyMesh mesh, IAssetSiblings? siblings, AssetResolver? under) =>
        LegacyMeshResolvers.PreviewResolver(mesh, siblings.ForMesh(), under);

    /// <summary>The siblings as the module's Core takes them.</summary>
    public static MeshSiblings? ForMesh(this IAssetSiblings? siblings) =>
        siblings is null ? null : new MeshSiblings(siblings.Label, () => siblings.Names, siblings.Contains, siblings.Read, siblings.ReadHead);
}
