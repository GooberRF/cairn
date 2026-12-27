using Cairn.Assets;
using Cairn.Lvl.Conversion;
using Cairn.Rfa.Formats.Legacy;
using Cairn.Ui.Modules;

namespace Cairn.Lvl.Ui.Preview;

/// <summary><see cref="LvlTextureSources"/> over the shell's <see cref="IAssetSiblings"/>: where a level's tab, preview and conversions find its textures.</summary>
internal static class LvlTexturePacks
{
    /// <summary>
    /// The resolver for <paramref name="source"/>: for a Red Faction II level the textures in its packs and the files
    /// beside it, then <paramref name="under"/>; for any other level <paramref name="under"/> itself (which already
    /// looks beside the file).
    /// </summary>
    /// <param name="source">The level.</param>
    /// <param name="filePath">The level's file on disk, or null.</param>
    /// <param name="siblings">The files beside it (its packfile's other entries), or null.</param>
    /// <param name="under">The resolver used otherwise (the document's or the preview's).</param>
    /// <param name="rf2Install">The Red Faction II install the level belongs to (see <see cref="Rf2InstallOf"/>), or null.</param>
    public static AssetResolver? ResolverFor(LvlSource source, string? filePath, IAssetSiblings? siblings, AssetResolver? under, string? rf2Install = null) =>
        LvlTextureSources.ResolverFor(source, filePath, siblings.ForLevel(), under, rf2Install);

    /// <inheritdoc cref="LvlTextureSources.PacksFor"/>
    public static PegTextureSet? PacksFor(string levelName, string? filePath, IAssetSiblings? siblings, string? rf2Install = null) =>
        LvlTextureSources.PacksFor(levelName, filePath, siblings.ForLevel(), rf2Install);

    /// <inheritdoc cref="LvlTextureSources.Rf2InstallOf"/>
    public static string? Rf2InstallOf(string? path) => LvlTextureSources.Rf2InstallOf(path);

    /// <inheritdoc cref="LvlTextureSources.SharedPacks"/>
    public static IReadOnlyList<PegPack> SharedPacks(string rf2Install) => LvlTextureSources.SharedPacks(rf2Install);

    /// <summary>The siblings as the module's Core takes them.</summary>
    public static MeshSiblings? ForLevel(this IAssetSiblings? siblings) =>
        siblings is null ? null : new MeshSiblings(siblings.Label, () => siblings.Names, siblings.Contains, siblings.Read, siblings.ReadHead);
}
