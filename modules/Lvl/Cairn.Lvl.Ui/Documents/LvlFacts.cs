using Cairn.Assets;
using Cairn.Formats.Rfl;
using Cairn.Lvl.Facts;
using Cairn.Lvl.Ui.Preview;
using Cairn.Previews;
using Cairn.Ui.Modules;

namespace Cairn.Lvl.Ui.Documents;

/// <summary>
/// The facts beside a level or group file's preview (<see cref="LvlFactRows"/>), and where the files it names are found.
/// </summary>
internal static class LvlFacts
{
    /// <summary>Where a referenced name is found: beside the file (its packfile), in the game data, or nowhere.</summary>
    internal static Func<string, AssetPresence>? Presence(IAssetSiblings? siblings, AssetResolver? resolver)
    {
        bool canResolve = resolver is not null && (resolver.Options.GameDirectory is not null || resolver.Options.SearchFolders.Count > 0);
        if (siblings is null && !canResolve) return null;
        var known = new Dictionary<string, AssetPresence>(StringComparer.OrdinalIgnoreCase);
        return name =>
        {
            // the names the engine asks for: an .mvf animation loads as .rfa, an exporter mesh as the saved mesh
            var candidates = AssetLookup.EngineNames(name);
            if (candidates.Count == 0) return AssetPresence.Unknown;
            string key = candidates[0];
            if (known.TryGetValue(key, out var cached)) return cached;
            AssetPresence found;
            if (siblings is not null && candidates.Any(c => siblings.Find(c) is not null)) found = AssetPresence.SamePackfile;
            else if (!canResolve) found = AssetPresence.Unknown;
            else
            {
                bool any = false;
                foreach (var candidate in candidates)
                {
                    try { any = resolver!.Resolve(candidate) is not null; }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                    if (any) break;
                }
                found = any ? AssetPresence.GameData : AssetPresence.Missing;
            }
            return known[key] = found;
        };
    }

    /// <summary>
    /// Where a texture a Red Faction II level names is found: in its own <c>.peg</c> packs (beside it, or in its packfile)
    /// or in its install's shared packs. Anything else (meshes, sounds and animations live in RF2's other packfiles), and a
    /// texture in neither, is left without a location rather than called missing. Null when there are no packs to search.
    /// </summary>
    /// <param name="packs">The level's packs in search order (see <see cref="LvlTexturePacks.PacksFor"/>), or null.</param>
    /// <param name="sharedPackNames">The names of the install's shared packs among them.</param>
    internal static Func<string, AssetPresence>? Rf2Presence(PegTextureSet? packs, IEnumerable<string> sharedPackNames)
    {
        if (packs is null || packs.IsEmpty) return null;
        var shared = new HashSet<string>(sharedPackNames, StringComparer.OrdinalIgnoreCase);
        var known = new Dictionary<string, AssetPresence>(StringComparer.OrdinalIgnoreCase);
        return name =>
        {
            string bare = Path.GetFileName(name.Trim());
            if (bare.Length == 0 || !AssetResolver.IsTextureName(bare)) return AssetPresence.Unknown;
            if (known.TryGetValue(bare, out var cached)) return cached;
            var hit = packs.Find(bare);
            return known[bare] = hit is null ? AssetPresence.Unknown : shared.Contains(hit.Pack) ? AssetPresence.GameData : AssetPresence.SamePackfile;
        };
    }

    /// <summary>The details of <paramref name="source"/> (pool thread; cancellable between groups of rows).</summary>
    public static AssetDetails Build(LvlSource source, Func<string, AssetPresence>? presence, CancellationToken ct)
    {
        var facts = LvlFactRows.Build(source, presence, PreviewUi.Size(source.Bytes.LongLength), null, ct);
        return new AssetDetails(source.Name, [.. facts.Rows.Select(r => new AssetDetailRow(r.Section, r.Label, r.Value, r.Flagged))], facts.Warnings);
    }
}
