using Cairn.Formats;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;
using Cairn.Lvl.Writing;
using Cairn.Rfa.Formats.V3d;
using Cairn.Vfx.Formats;
using Cairn.Workspace;

namespace Cairn.Lvl.Conversion;

/// <summary>
/// Names a Cube-engine conversion's side files (texture copies and map model meshes) against the folder they are
/// written to, so that converting several maps (or one map at two scales) into one folder never changes another group
/// file's textures or meshes: a file there with the same bytes is reused; a file there with other bytes is never
/// written over, the side file takes the first free numbered name (<c>wall_2.tga</c>, <c>wall_3.tga</c> ..., within RF's
/// 31 characters, cut from the end of the stem so a name prefix stays whole) whose file is absent or has the same bytes, and the group file and the meshes name it so. Textures go
/// first, since the meshes name them. The result depends only on the folder's files and the conversion.
/// </summary>
internal static class CubeSideFiles
{
    private const string MeshExtension = ".v3m";
    private const string EffectExtension = ".vfx";

    /// <summary>A side file under its final name, and whether the folder already holds it (same bytes, not written again).</summary>
    public readonly record struct Placed(LvlSideFile File, bool Reused);

    /// <summary>Names <paramref name="sides"/> against <paramref name="folder"/>; <c>Renames</c> maps each changed name to its new one.</summary>
    public static (ImmutableArray<Placed> Files, IReadOnlyDictionary<string, string> Renames) Resolve(string folder, ImmutableArray<LvlSideFile> sides, RfGroupFile group)
    {
        var renames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // every name the group file or this conversion already uses stays out of the numbering
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var b in group.AllBrushes) taken.UnionWith(b.Geometry.Textures);
        foreach (var g in group.Groups) taken.UnionWith(g.Objects.AlpineMeshes.Select(m => m.MeshFile));
        taken.UnionWith(sides.Select(s => s.FileName));
        var placed = new Placed[sides.Length];
        foreach (bool meshes in new[] { false, true })
            for (int i = 0; i < sides.Length; i++)
            {
                var side = sides[i];
                if (IsMesh(side) != meshes) continue;
                if (meshes && renames.Count > 0) side = side with { Bytes = Retexture(side.Bytes, side.FileName, renames) };
                var held = Held(folder, side);
                string name = side.FileName;
                if (held == Holds.Other)
                {
                    var tried = new HashSet<string>(taken, StringComparer.OrdinalIgnoreCase);
                    string stem = Path.GetFileNameWithoutExtension(name), extension = Path.GetExtension(name);
                    do (name, _) = CubeTextureSet.UniqueName(stem, tried, extension);
                    while ((held = Held(folder, side with { FileName = name })) == Holds.Other);
                    renames[side.FileName] = name;
                    taken.Add(name);
                }
                placed[i] = new Placed(side with { FileName = name }, held == Holds.Same);
            }
        return ([.. placed], renames);
    }

    /// <summary>A map model's <c>.v3m</c> or a teleporter model's <c>.vfx</c>: the side files that name textures.</summary>
    private static bool IsMesh(LvlSideFile side) => side.FileName.EndsWith(MeshExtension, StringComparison.OrdinalIgnoreCase) || IsEffect(side.FileName);

    private static bool IsEffect(string name) => name.EndsWith(EffectExtension, StringComparison.OrdinalIgnoreCase);

    private enum Holds { Nothing, Same, Other }

    /// <summary>What the folder holds under the side file's name: nothing, the same bytes, or other bytes.</summary>
    private static Holds Held(string folder, LvlSideFile side)
    {
        var info = new FileInfo(Path.Combine(folder, side.FileName));
        if (!info.Exists) return Holds.Nothing;
        return info.Length == side.Bytes.Length && File.ReadAllBytes(info.FullName).AsSpan().SequenceEqual(side.Bytes) ? Holds.Same : Holds.Other;
    }

    /// <summary>
    /// The name the level information file (<see cref="CubeLevelInfo"/>) takes beside a group file: <c>&lt;stem&gt;_info.txt</c>
    /// when the folder has no such file or holds Cairn's own there (its first line is the text's, the header naming Cairn
    /// and the map), which is replaced; otherwise the side-file rule: the first numbered name (<c>&lt;stem&gt;_info_2.txt</c>
    /// ...) that is free or holds Cairn's own. The name is not an asset name: no prefix, no length limit.
    /// </summary>
    public static string InfoName(string folder, string groupPath, byte[] bytes)
    {
        int end = bytes.AsSpan().IndexOfAny((byte)'\r', (byte)'\n');
        var header = end < 0 ? bytes : bytes[..end];
        string stem = Path.GetFileNameWithoutExtension(CubeLevelInfo.FileName(groupPath));
        for (int n = 1; ; n++)
        {
            string name = n == 1 ? stem + ".txt" : $"{stem}_{n}.txt";
            if (IsFreeOrOwn(Path.Combine(folder, name), header)) return name;
        }
    }

    /// <summary>True when there is no file at <paramref name="path"/>, or its first line is <paramref name="header"/>.</summary>
    private static bool IsFreeOrOwn(string path, byte[] header)
    {
        if (!File.Exists(path)) return true;
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var start = new byte[header.Length + 1];
        int read = stream.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
        return read >= header.Length && start.AsSpan(0, header.Length).SequenceEqual(header)
            && (read == header.Length || start[header.Length] is (byte)'\r' or (byte)'\n');
    }

    /// <summary>A mesh with the textures it names renamed (its materials and, in a <c>.v3m</c>, its LODs' texture lists).</summary>
    private static byte[] Retexture(byte[] bytes, string name, IReadOnlyDictionary<string, string> renames)
    {
        bool changed = false;
        string Rename(string texture)
        {
            if (!renames.TryGetValue(texture, out var to)) return texture;
            changed = true;
            return to;
        }
        if (IsEffect(name))
        {
            var effect = VfxReader.Read(bytes, name);
            VfxTexture? Renamed(VfxTexture? t) => t is null ? null : t with { Name = Rename(t.Name) };
            var materials = effect.Sections.Select(s => s is VfxMaterial m
                ? m with { Texture0 = Renamed(m.Texture0), Texture1 = Renamed(m.Texture1), ReflectionTexture = m.ReflectionTexture is { } r ? Rename(r) : null }
                : s).ToImmutableArray();
            return changed ? VfxWriter.Write(effect with { Sections = materials }) : bytes;
        }
        var file = V3dReader.Read(bytes, name);
        var sections = file.Sections.Select(s => s is V3dSubmesh sub
            ? sub with
            {
                Materials = [.. sub.Materials.Select(m => m with { DiffuseMap = FixedString.FromText(Rename(m.DiffuseMap.Text), V3dMaterial.NameSize) })],
                Lods = [.. sub.Lods.Select(l => l with { Textures = [.. l.Textures.Select(t => t with { FileName = Rename(t.FileName) })] })],
            }
            : s).ToImmutableArray();
        return changed ? V3dWriter.Write(file with { Sections = sections }) : bytes;
    }

    /// <summary>The group file with the renamed textures and meshes.</summary>
    public static RfGroupFile Rename(RfGroupFile group, IReadOnlyDictionary<string, string> renames)
    {
        string To(string name) => renames.TryGetValue(name, out var to) ? to : name;
        return group with
        {
            Groups = [.. group.Groups.Select(g => g with
            {
                Brushes = [.. g.Brushes.Select(b => b.Geometry.Textures.Any(renames.ContainsKey)
                    ? b with { Geometry = b.Geometry with { Textures = [.. b.Geometry.Textures.Select(To)] } } : b)],
                Objects = g.Objects with { AlpineMeshes = [.. g.Objects.AlpineMeshes.Select(m => m with { MeshFile = To(m.MeshFile) })] },
            })],
        };
    }
}

public sealed partial class LvlConversion
{
    /// <summary>
    /// The same conversion with a Cube-engine preparation's entries leading the report and its side files written beside
    /// the group file under the names <see cref="CubeSideFiles"/> resolves against the folder there (the group file then
    /// written again with those names when any changed), and the level information text, when there is one, beside them
    /// (<see cref="CubeSideFiles.InfoName"/>).
    /// </summary>
    internal LvlConversion WithCubeSideFiles(ImmutableArray<LvlConvertIssue> issues, ImmutableArray<LvlSideFile> sides, string? info = null)
    {
        var prepared = WithPreparation(issues, []);
        if (prepared.Output is not RfGroupFile group || prepared._write is null || (sides.IsEmpty && info is null)) return prepared;
        var write = prepared._write;
        static string FolderOf(string path) => Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".";
        byte[]? infoBytes = info is null ? null : CubeLevelInfo.Bytes(info);
        IEnumerable<string> Info(string path) => infoBytes is null ? [] : [Path.Combine(FolderOf(path), CubeSideFiles.InfoName(FolderOf(path), path, infoBytes))];
        return new LvlConversion(Target, prepared.Report, group,
            path =>
            {
                string folder = FolderOf(path);
                var (placed, renames) = CubeSideFiles.Resolve(folder, sides, group);
                var files = new List<string>();
                if (renames.Count == 0) files.AddRange(write(path));
                else
                {
                    string full = Path.GetFullPath(path);
                    Directory.CreateDirectory(folder);
                    AtomicFile.WriteAllBytes(full, RfgWriter.Write(CubeSideFiles.Rename(group, renames), new RfgWriteOptions { Version = RfgReader.AlpineVersion }).Bytes);
                    files.Add(full);
                }
                Directory.CreateDirectory(folder);
                foreach (var (side, reused) in placed)
                {
                    string target = Path.Combine(folder, side.FileName);
                    if (!reused) AtomicFile.WriteAllBytes(target, side.Bytes);
                    files.Add(target);
                }
                foreach (string target in Info(path))
                {
                    AtomicFile.WriteAllBytes(target, infoBytes!);
                    files.Add(target);
                }
                return files;
            },
            path =>
            {
                string folder = FolderOf(path);
                return [Path.GetFullPath(path), .. CubeSideFiles.Resolve(folder, sides, group).Files.Select(p => Path.Combine(folder, p.File.FileName)), .. Info(path)];
            });
    }
}
