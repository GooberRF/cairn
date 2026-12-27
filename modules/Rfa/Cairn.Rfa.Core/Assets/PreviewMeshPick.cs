using System.Globalization;

namespace Cairn.Rfa.Assets;

/// <summary>
/// The mesh a clip previews on, and so is checked against (<see cref="Linting.RuleContext.PreviewMesh"/>), when nobody
/// picks one: shared by the clip tab, the read-only clip preview and the command line.
/// </summary>
public static class PreviewMeshPick
{
    /// <summary>The settings entry with the mesh picked for each clip, by its lower-case path.</summary>
    public const string ByClipKey = "rfa.previewMeshByClip";

    /// <summary>The settings entry with the mesh last used for each bone count.</summary>
    public const string ByBonesKey = "rfa.previewMeshByBones";

    /// <summary>The preview mesh the user picked for this clip before, or null.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="clipPath">The clip's path, or its <see cref="Linting.ClipLintContextBuilder.ArchivedDocumentPath"/>.</param>
    public static string? RememberedFor(AppSettings settings, string? clipPath)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (string.IsNullOrWhiteSpace(clipPath)) return null;
        var map = settings.Get<Dictionary<string, string>>(ByClipKey);
        return map is not null && map.TryGetValue(clipPath.ToLowerInvariant(), out string? mesh) ? mesh : null;
    }

    /// <summary>The mesh last used for clips with this bone count, or null.</summary>
    public static string? LastUsedFor(AppSettings settings, int boneCount)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var map = settings.Get<Dictionary<string, string>>(ByBonesKey);
        return map is not null && map.TryGetValue(boneCount.ToString(CultureInfo.InvariantCulture), out string? mesh) ? mesh : null;
    }

    /// <summary>
    /// The library mesh a clip previews on: the one remembered for it, else the library's default (tables, then
    /// <paramref name="lastUsed"/>, then a mesh with the clip's bone count); null when nothing fits.
    /// </summary>
    public static LibraryMesh? FromLibrary(LibrarySnapshot library, ClipUsageIndex usage, string clipName, int boneCount, string? remembered, string? lastUsed)
    {
        ArgumentNullException.ThrowIfNull(library);
        LibraryMesh? pick = remembered is null ? null : library.FindMesh(remembered);
        pick ??= library.DefaultPreviewMesh(clipName, usage, lastUsed);
        // DefaultPreviewMesh takes the clip's bone count from the library's copy of the clip; a clip that
        // is not in the library (a new one, or a renamed copy) falls back to its own count here.
        if (pick is null || (library.FindClip(clipName) is null && pick.BoneCount != boneCount))
            pick = library.CompatibleMeshes(boneCount).FirstOrDefault(m => m.HasSkeleton) ?? pick;
        return pick;
    }

    /// <summary>
    /// <see cref="FromLibrary(LibrarySnapshot, ClipUsageIndex, string, int, string?, string?)"/>, but a library mesh that does
    /// not fit gives way to <paramref name="fromPackfile"/>, unless it was picked for this clip.
    /// </summary>
    /// <param name="library">The library.</param>
    /// <param name="usage">What the tables say.</param>
    /// <param name="clipName">The clip's file name.</param>
    /// <param name="boneCount">Its bones.</param>
    /// <param name="remembered">The mesh picked for the clip before, or null.</param>
    /// <param name="lastUsed">The mesh last used for the bone count, or null.</param>
    /// <param name="fromPackfile">A character of a packfile with the clip's bones (<see cref="FittingCharacter"/>), or null.</param>
    public static LibraryMesh? Choose(LibrarySnapshot library, ClipUsageIndex usage, string clipName, int boneCount, string? remembered, string? lastUsed, LibraryMesh? fromPackfile)
    {
        var pick = FromLibrary(library, usage, clipName, boneCount, remembered, lastUsed);
        bool pickedForClip = pick is not null && string.Equals(pick.Name, remembered, StringComparison.OrdinalIgnoreCase);
        return !pickedForClip && (pick is null || pick.BoneCount != boneCount) && fromPackfile is not null ? fromPackfile : pick;
    }

    /// <summary>The first Red Faction character of <paramref name="packfiles"/> with a clip's bone count, or null.</summary>
    public static LibraryMesh? FittingCharacter(IEnumerable<PackfileLibrary> packfiles, int boneCount)
    {
        ArgumentNullException.ThrowIfNull(packfiles);
        return packfiles.SelectMany(s => s.CharactersFor(boneCount, false)).FirstOrDefault(m => m.BoneCount == boneCount);
    }

    /// <summary>
    /// The mesh remembered for a clip as one of <paramref name="packfiles"/> has it, when it is of the clip's game; null for
    /// a Red Faction clip whose pick the library has (it is the library's).
    /// </summary>
    public static LibraryMesh? RememberedIn(IEnumerable<PackfileLibrary> packfiles, LibrarySnapshot library, string? remembered, bool redFactionII)
    {
        ArgumentNullException.ThrowIfNull(packfiles);
        ArgumentNullException.ThrowIfNull(library);
        if (remembered is null || (!redFactionII && library.FindMesh(remembered) is not null)) return null;
        foreach (var source in packfiles)
        {
            if (source.FindMesh(remembered) is { HasSkeleton: true } mesh && source.IsRedFactionII(mesh) == redFactionII) return mesh;
        }
        return null;
    }
}
