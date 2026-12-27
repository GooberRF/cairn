#if CAIRN_MODULE_RFA
using System.Runtime.CompilerServices;
using Cairn.Assets;
using Cairn.Rfa.Formats.Legacy;
using Cairn.Rfa.Formats.Rfa;
using Cairn.Rfa.Formats.V3d;

namespace Cairn.Automation.Sessions;

/// <summary>A mesh to convert, or to convert something with.</summary>
/// <param name="Name">Its file name.</param>
/// <param name="Mesh">The mesh; for a format that is only read, the one its conversion makes.</param>
/// <param name="Source">The read-only format it came from, or null.</param>
/// <param name="Textures">Looks up its textures, as its tab in the window does.</param>
internal sealed record OpenedMesh(string Name, V3dFile Mesh, LegacyMeshSource? Source, AssetResolver? Textures);

// The meshes and clips conversions read and are given.
public sealed partial class Session
{
    // one file is asked what it converts to and then converted
    private readonly ConditionalWeakTable<FileInput, OpenedMesh> _openedMeshes = new();

    /// <summary>A mesh file of any format the module reads.</summary>
    /// <exception cref="Cairn.Formats.AssetFormatException">It cannot be read; the message says why.</exception>
    internal OpenedMesh OpenMesh(FileInput file) => _openedMeshes.GetValue(file, ReadMesh);

    private OpenedMesh ReadMesh(FileInput file)
    {
        byte[] bytes = file.ReadAll();
        if (!LegacyMeshSupport.IsLegacyMesh(bytes, file.Name)) return new(file.Name, V3dReader.Read(bytes, file.Name), null, ResolverFor(file));
        var (source, compiled) = LegacyMeshSource.Open(bytes, file.Name);
        if (source.Mesh is null) throw new Cairn.Formats.AssetFormatException($"{file.Name} could not be read: {source.Error}");
        return new(file.Name, compiled, source, TexturesOf(source, file));
    }

    /// <summary>The texture lookup of a read-only mesh: a Red Faction II or N-Gage mesh has its own places for textures.</summary>
    internal AssetResolver TexturesOf(LegacyMeshSource source, FileInput file)
    {
        var siblings = SiblingsOf(file);
        var under = siblings is null ? ResolverFor(file) : Resolver;
        return LegacyMeshResolvers.ResolverFor(source, file.Name, file.DiskPath, siblings, under) ?? ResolverFor(file);
    }

    /// <summary>
    /// The mesh an option names: a path, else an entry of the converted file's packfile, else a mesh of the search folders
    /// or the game.
    /// </summary>
    /// <exception cref="AutomationException">There is none (exit code 4), or it has no skeleton (exit code 1).</exception>
    internal OpenedMesh FindCharacter(string given, FileInput near)
    {
        var mesh = Named(given, near) is { } file ? OpenMesh(file)
            : ClipLibrary.FindMesh(given) is { } listed ? new OpenedMesh(listed.Name, _previewMeshes.GetValue(listed, ReadMesh), null, TexturesOf(listed.Location))
            : throw NotFound("mesh", given);
        return mesh.Mesh.Bones.Length > 0 ? mesh : throw AutomationException.Failed($"{mesh.Name} has no skeleton: give a character mesh.");
    }

    /// <summary>The clip an option names, looked for as <see cref="FindCharacter"/> does, with its base name.</summary>
    /// <exception cref="AutomationException">There is none (exit code 4).</exception>
    internal (string Name, RfaClip Clip) FindClip(string given, FileInput near)
    {
        if (Named(given, near) is { } file) return (Path.GetFileNameWithoutExtension(file.Name), RfaReader.Read(file.ReadAll(), file.Name));
        return ClipLibrary.FindClip(given) is { } listed ? (listed.BaseName, RfaReader.Read(listed.Location.ReadAllBytes(), listed.Name)) : throw NotFound("clip", given);
    }

    /// <summary>The mesh the window plays a clip on when nobody picked one.</summary>
    /// <exception cref="AutomationException">There is none (exit code 1).</exception>
    internal OpenedMesh PreviewMeshOf(FileInput file, RfaClip clip)
    {
        var (mesh, name, textures, why) = PreviewMeshFor(file, clip, file.DiskPath ?? $"{file.ArchivePath}|{file.Name}");
        return mesh is not null ? new(name!, mesh, null, textures!())
            : throw AutomationException.Failed($"{file.Name} has no preview mesh. A glTF animation needs the skeleton it plays on: name a character mesh with {clip.BoneCount} bones in the option 'mesh'. {why}");
    }

    /// <summary>The library mesh a glTF's animations are most likely for: named like it, else the first with as many bones; null when there is none.</summary>
    internal OpenedMesh? CharacterFor(string fileName, int boneCount)
    {
        string stem = Path.GetFileNameWithoutExtension(fileName);
        var characters = ClipLibrary.Meshes.Where(m => m.HasSkeleton).OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var pick = characters.Find(m => string.Equals(Path.GetFileNameWithoutExtension(m.Name), stem, StringComparison.OrdinalIgnoreCase))
            ?? (boneCount > 0 ? ClipLibrary.Meshes.FirstOrDefault(m => m.BoneCount == boneCount) : null);
        return pick is null ? null : new(pick.Name, _previewMeshes.GetValue(pick, ReadMesh), null, TexturesOf(pick.Location));
    }

    private static FileInput? Named(string given, FileInput near) =>
        File.Exists(given) ? FileInput.FromDisk(given) : near.Container?.Find(given)?.ToInput();

    private static AutomationException NotFound(string what, string given) =>
        AutomationException.File($"There is no {what} '{given}': it is no file, no entry of the packfile the file is in, and not in the search folders or the game. {WhereToLook}");
}
#endif
