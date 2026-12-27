#if CAIRN_MODULE_RFA
using System.Runtime.CompilerServices;
using Cairn.Assets;
using Cairn.Formats;
using Cairn.Formats.Rf2;
using Cairn.Rfa.Assets;
using Cairn.Rfa.Formats.Legacy;
using Cairn.Rfa.Formats.Rfa;
using Cairn.Rfa.Formats.Tbl;
using Cairn.Rfa.Formats.V3d;
using Cairn.Rfa.Linting;

namespace Cairn.Automation.Sessions;

/// <summary>What a clip is checked against, and what could not be checked.</summary>
/// <param name="Lint">What the linter gets.</param>
/// <param name="NotChecked">The rules that did not run, and why.</param>
public sealed record ClipCheckContext(ClipLintContext Lint, IReadOnlyList<(IReadOnlyList<string> Rules, string Why)> NotChecked);

// What the clip rules need besides the clip: the clips, meshes and tables of the search folders and the game, and the mesh
// a clip plays on. Read when the first clip is checked and kept for the others.
public sealed partial class Session
{
    private const string WhereToLook = "Give --search or --game-dir.";

    private readonly ConditionalWeakTable<IContainer, PackfileLibrary> _packfileLibraries = new();
    private readonly ConditionalWeakTable<LibraryMesh, V3dFile> _previewMeshes = new();
    private LibrarySnapshot? _clipLibrary;
    private ClipUsageIndex? _clipUsage;

    // in memory only: the app's library cache is not read, and nothing is written
    private LibrarySnapshot ClipLibrary => _clipLibrary ??= new AssetLibrary(Resolver).BuildAsync().GetAwaiter().GetResult();

    private ClipUsageIndex ClipUsage => _clipUsage ??= ClipUsageIndex.Load(Resolver);

    /// <summary>
    /// What a clip is checked against, chosen as the window chooses it for a clip nobody picked a mesh for: the mesh the
    /// settings remember for it, else the library's default, else a character of its own packfile; for a Red Faction II clip
    /// the best character beside it or in its install.
    /// </summary>
    internal ClipCheckContext ClipContextFor(FileInput file, RfaClip clip)
    {
        string path = file.DiskPath ?? $"{file.ArchivePath}|{file.Name}";
        var (mesh, meshName, _, whyNoMesh) = PreviewMeshFor(file, clip, path);
        var context = ClipLintContextBuilder.Build(file.Name, path, mesh, meshName, ClipLibrary, ClipUsage);

        var notChecked = new List<(IReadOnlyList<string>, string)>();
        if (mesh is null)
            notChecked.Add(([ClipRules.BoneCountMismatch, ClipRules.MorphIndexBeyondMesh, ClipRules.ProportionsDiffer], whyNoMesh!));
        else if (context.ReferenceClip is null)
            notChecked.Add(([ClipRules.ProportionsDiffer], $"No other clip of {meshName} was found to compare the bone lengths with."));
        if (ClipUsage.TableSources.IsEmpty)
            notChecked.Add(([ClipRules.TableMeshBoneCount], $"None of the tables that name clips was found. {WhereToLook}"));
        if (ClipLibrary.Clips.IsEmpty)
            notChecked.Add(([ClipRules.NameCollision], $"No clips were found in the search folders or the game. {WhereToLook}"));
        return new ClipCheckContext(context, notChecked);
    }

    /// <summary>The mesh a clip plays on with where its textures are looked up, or why there is none.</summary>
    private (V3dFile? Mesh, string? Name, Func<AssetResolver?>? Textures, string? WhyNot) PreviewMeshFor(FileInput file, RfaClip clip, string path)
    {
        string? remembered = PreviewMeshPick.RememberedFor(Settings, path);
        var own = file.Container is { } container ? _packfileLibraries.GetValue(container, ReadPackfileLibrary) : null;
        IReadOnlyList<PackfileLibrary> packfiles = own is null ? [] : [own];
        var pick = PreviewMeshPick.RememberedIn(packfiles, ClipLibrary, remembered, clip.IsRedFactionII);
        if (pick is null && clip.IsRedFactionII)
        {
            var siblings = SiblingsOf(file) ?? MeshSiblings.ForFolder(Path.GetDirectoryName(file.DiskPath!)!);
            var known = own?.Meshes.Where(m => own.Rf2Bones(m.Name) is not null).Select(m => (m.Name, (IReadOnlyList<V3dBone>)own.Rf2Bones(m.Name)!.Value)).ToList();
            if (Rf2PreviewMeshes.Find(clip, file.Name, siblings, Rf2PreviewMeshes.InstallOf(file.DiskPath ?? file.ArchivePath), Resolver, CancellationToken.None, known: known) is { } character)
                return (character.Mesh, character.Name, () => character.Textures ?? ResolverFor(file), null);
            // a Red Faction mesh would play it mangled: only one picked for the clip is taken
            pick = remembered is not null && ClipLibrary.FindMesh(remembered) is { HasSkeleton: true } picked ? picked : null;
        }
        else
        {
            pick ??= PreviewMeshPick.Choose(ClipLibrary, ClipUsage, file.Name, clip.BoneCount, remembered,
                PreviewMeshPick.LastUsedFor(Settings, clip.BoneCount), PreviewMeshPick.FittingCharacter(packfiles, clip.BoneCount));
        }
        if (pick is null)
        {
            return (null, null, null, clip.IsRedFactionII
                ? "No Red Faction II character with the clip's bones was found beside it or in its install."
                : $"No character mesh with {clip.BoneCount} bones was found in the search folders, the game or the clip's packfile. {WhereToLook}");
        }
        try
        {
            return (_previewMeshes.GetValue(pick, ReadMesh), pick.Name, () => own?.Contains(pick) == true
                ? LegacyMeshResolvers.PreviewResolver(pick.Location.ReadAllBytes(), pick.Name, SiblingsOf(file), Resolver)
                : TexturesOf(pick.Location), null);
        }
        catch (Exception ex) when (ex is AssetFormatException or IOException or UnauthorizedAccessException)
        {
            return (null, null, null, $"{pick.Name}, the mesh to check it against, could not be read: {ex.Message}");
        }
    }

    // a loose mesh's own folder first
    private AssetResolver TexturesOf(AssetLocation mesh) => mesh.FilePath is { } path ? Resolver.WithDocumentFolder(Path.GetDirectoryName(path)) : Resolver;

    private static V3dFile ReadMesh(LibraryMesh mesh)
    {
        byte[] bytes = mesh.Location.ReadAllBytes();
        return LegacyMeshSupport.IsLegacyMesh(bytes, mesh.Name) ? LegacyMeshSupport.ReadCompiled(bytes, mesh.Name).Compiled : V3dReader.Read(bytes, mesh.Name);
    }

    private static PackfileLibrary ReadPackfileLibrary(IContainer container)
    {
        var siblings = SiblingsOf(FileInput.FromEntry(container, string.Empty, 0, () => Stream.Null))!;
        return PackfileLibrary.Build(new PackfileContents(container.Path, siblings.Label, container.Path, siblings.Names, siblings.ReadHead, siblings.Read)
        {
            IsRedFactionII = Path.GetExtension(container.Path).Equals(Rf2TocGroup.Extension, StringComparison.OrdinalIgnoreCase),
        });
    }
}
#endif
