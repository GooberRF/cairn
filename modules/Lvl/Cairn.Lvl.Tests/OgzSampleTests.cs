using System.Collections.Concurrent;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;
using Cairn.Workspace;
using Xunit.Abstractions;

namespace Cairn.Lvl.Tests;

/// <summary>
/// The Sauerbraten (<see cref="LocalPaths.SauerbratenDirectories"/>: maps in the first folder's <c>packages/base</c>) and
/// Tesseract (<see cref="LocalPaths.TesseractDirectory"/>: <c>media/map</c>) sample maps; each test returns early when its
/// samples are not there. Expected counts come from a separate parser written while working out the format, so the two
/// readers check each other (Sauerbraten: nodes = every node; Tesseract: nodes = nodes with children).
/// </summary>
public sealed class OgzSampleTests(ITestOutputHelper output)
{
    private static string? SauerMaps =>
        LocalPaths.SauerbratenDirectories.Count > 0 && Directory.Exists(Path.Combine(LocalPaths.SauerbratenDirectories[0], "packages", "base"))
            ? Path.Combine(LocalPaths.SauerbratenDirectories[0], "packages", "base") : null;

    private static string? TesseractMaps =>
        LocalPaths.TesseractDirectory is { } t && Directory.Exists(Path.Combine(t, "media", "map")) ? Path.Combine(t, "media", "map") : null;

    private bool Skip(string? folder, string variable, string key)
    {
        if (folder is not null) return false;
        output.WriteLine("Skipped: " + LocalPaths.HowToSet(variable, key));
        return true;
    }

    private bool SkipSauer() => Skip(SauerMaps, LocalPaths.SauerbratenDirectoryVariable, "sauerbratenDirectory");
    private bool SkipTesseract() => Skip(TesseractMaps, LocalPaths.TesseractDirectoryVariable, "tesseractDirectory");

    private static OgzMap Read(string path) => OgzReader.Read(File.ReadAllBytes(path), Path.GetFileName(path));

    /// <summary>Reads every map in parallel; returns failures and the maps that read.</summary>
    private static (List<string> Failures, ConcurrentDictionary<string, OgzMap> Maps) ReadAll(IEnumerable<string> files, bool keep)
    {
        var failures = new ConcurrentBag<string>();
        var maps = new ConcurrentDictionary<string, OgzMap>();
        Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, file =>
        {
            try
            {
                var map = Read(file);
                if (map.TrailingBytes != 0) failures.Add($"{Path.GetFileName(file)}: {map.TrailingBytes} bytes left");
                else if (keep) maps[Path.GetFileName(file)] = map;
            }
            catch (Exception ex)
            {
                failures.Add($"{Path.GetFileName(file)}: {ex.Message}");
            }
        });
        return ([.. failures.Order()], maps);
    }

    [Fact]
    public void Every_Sauerbraten_map_reads_to_its_last_byte()
    {
        if (SkipSauer()) return;
        var files = Directory.GetFiles(SauerMaps!, "*.ogz");
        var (failures, _) = ReadAll(files, keep: false);
        output.WriteLine($"{files.Length} maps, {failures.Count} failures");
        Assert.Equal(335, files.Length);
        Assert.Empty(failures);
    }

    [Fact]
    public void Every_Tesseract_map_reads_to_its_last_byte()
    {
        if (SkipTesseract()) return;
        var files = Directory.GetFiles(TesseractMaps!, "*.ogz").Concat(Directory.GetFiles(TesseractMaps!, "*.BAK")).ToArray();
        var (failures, _) = ReadAll(files, keep: false);
        output.WriteLine($"{files.Length} maps, {failures.Count} failures");
        Assert.Equal(14, files.Length);
        Assert.Empty(failures);
    }

    // map, version, all nodes, empty, solid, deformed, entities (from the separate parser)
    public static TheoryData<string, int, int, int, int, int, int> SauerCounts => new()
    {
        { "box_demo", 24, 72, 49, 10, 5, 184 },
        { "firstevermap", 6, 21680, 16219, 0, 2752, 1 },
        { "secondevermap", 7, 6568, 949, 4766, 33, 2 },
        { "sauerbraten", 8, 3864, 1223, 2159, 0, 1 },
        { "ladder", 21, 488, 213, 132, 83, 2 },
        { "katrez_d", 26, 51288, 11349, 27279, 6250, 275 },
        { "shindou", 29, 27208, 6986, 13206, 3616, 99 },
        { "canyon", 31, 16488, 4590, 4706, 5132, 2 },
        { "asteroids", 32, 53432, 27042, 9106, 10606, 170 },
        { "ztn", 33, 184040, 54953, 67432, 38651, 399 },
        { "waltz", 33, 118752, 44077, 38012, 21820, 1400 },
    };

    [Theory]
    [MemberData(nameof(SauerCounts))]
    public void Sauerbraten_maps_match_the_separate_parser(string name, int version, int nodes, int empty, int solid, int deformed, int entities)
    {
        if (SkipSauer()) return;
        var map = Read(Path.Combine(SauerMaps!, name + ".ogz"));
        Assert.Equal(CubeGame.Sauerbraten, map.Game);
        Assert.Equal("OCTA", map.Magic);
        Assert.Equal(version, map.Version);
        Assert.Equal(nodes, map.Octree.NodeCount);
        Assert.Equal(empty, map.Octree.Count(OgzLeafKind.Empty));
        Assert.Equal(solid, map.Octree.Count(OgzLeafKind.Solid));
        Assert.Equal(deformed, map.Octree.Count(OgzLeafKind.Deformed));
        Assert.Equal(entities, map.Entities.Length);
        Assert.Equal(0, map.TrailingBytes);
        output.WriteLine($"{name}: {map.Octree.LeafCount} leaves, world {map.WorldSize}, sky '{map.Skybox}', notes: {string.Join(" | ", map.Notes)}");
    }

    [Fact]
    public void Sauerbraten_entity_kinds_match_the_separate_parser()
    {
        if (SkipSauer()) return;
        var ztn = Read(Path.Combine(SauerMaps!, "ztn.ogz"));
        Assert.Equal(222, ztn.Entities.Count(e => e.Kind == CubeEntityKind.Light));
        Assert.Equal(82, ztn.Entities.Count(e => e.Kind == CubeEntityKind.MapModel));
        Assert.Equal(47, ztn.Entities.Count(e => e.Kind == CubeEntityKind.Particles));
        Assert.Equal(1, ztn.Entities.Count(e => e.Kind == CubeEntityKind.Carrot));
        Assert.Equal(2, ztn.Entities.Count(e => e.Kind == CubeEntityKind.TeleDest));
        // an old map, through the type renumbering of version 24
        var box = Read(Path.Combine(SauerMaps!, "box_demo.ogz"));
        Assert.Equal(117, box.Entities.Count(e => e.Kind == CubeEntityKind.Barrel));
        Assert.Equal(58, box.Entities.Count(e => e.Kind == CubeEntityKind.Box));
        Assert.Equal(8, box.Entities.Count(e => e.Kind == CubeEntityKind.Rockets));
        Assert.Equal(1, box.Entities.Count(e => e.Kind == CubeEntityKind.PlayerStart));
        // a large map (about 48 MB inflated)
        var harbor = Read(Path.Combine(SauerMaps!, "harbor.ogz"));
        Assert.Equal(2124480, harbor.Octree.NodeCount);
        Assert.Equal(694846, harbor.Octree.Count(OgzLeafKind.Deformed));
        Assert.Equal(152, harbor.Entities.Length);
    }

    // map, magic, nodes with children, empty, solid, deformed, entities (from the separate parser)
    public static TheoryData<string, string, int, int, int, int, int> TesseractCounts => new()
    {
        { "alphacorp", "TMAP", 33821, 60214, 131214, 45327, 591 },
        { "complex", "TMAP", 8869, 24256, 23564, 14271, 387 },
        { "ot", "OCTA", 1157, 1767, 3125, 3215, 31 },
        { "reflection", "TMAP", 78314, 268638, 118984, 160584, 627 },
        { "test_grass", "TMAP", 0, 4, 4, 0, 0 },
        { "test_model", "OCTA", 59, 230, 164, 27, 28 },
        { "turbine", "OCTA", 692, 2555, 1224, 1073, 32 },
        { "waterworks", "TMAP", 78887, 215900, 145498, 190819, 286 },
    };

    [Theory]
    [MemberData(nameof(TesseractCounts))]
    public void Tesseract_maps_match_the_separate_parser(string name, string magic, int branches, int empty, int solid, int deformed, int entities)
    {
        if (SkipTesseract()) return;
        var map = Read(Path.Combine(TesseractMaps!, name + ".ogz"));
        Assert.Equal(CubeGame.Tesseract, map.Game);
        Assert.Equal(magic, map.Magic);
        Assert.Equal(branches, map.Octree.BranchCount);
        Assert.Equal(empty, map.Octree.Count(OgzLeafKind.Empty));
        Assert.Equal(solid, map.Octree.Count(OgzLeafKind.Solid));
        Assert.Equal(deformed, map.Octree.Count(OgzLeafKind.Deformed));
        Assert.Equal(entities, map.Entities.Length);
        Assert.Equal(0, map.TrailingBytes);
    }

    [Fact]
    public void Tesseract_entity_kinds_match_the_separate_parser()
    {
        if (SkipTesseract()) return;
        var alphacorp = Read(Path.Combine(TesseractMaps!, "alphacorp.ogz"));
        Assert.Equal(221, alphacorp.Entities.Count(e => e.Kind == CubeEntityKind.Light));
        Assert.Equal(256, alphacorp.Entities.Count(e => e.Kind == CubeEntityKind.MapModel));
        Assert.Equal(5, alphacorp.Entities.Count(e => e.Kind == CubeEntityKind.Decal));
        Assert.Equal(12, alphacorp.Entities.Count(e => e.Kind == CubeEntityKind.Teleport));
        Assert.Equal(2, alphacorp.Entities.Count(e => e.Kind == CubeEntityKind.Flag));
        Assert.Equal(1399, alphacorp.VSlots.Length);
        // an OCTA map saved by early Tesseract: ids from 8 up are shifted past the decal
        var ot = Read(Path.Combine(TesseractMaps!, "ot.ogz"));
        Assert.Equal(2, ot.Entities.Count(e => e.Kind == CubeEntityKind.Teleport));
        Assert.Equal(2, ot.Entities.Count(e => e.Kind == CubeEntityKind.TeleDest));
        Assert.Equal(1, ot.Entities.Count(e => e.Kind == CubeEntityKind.JumpPad));
        Assert.Equal(0, ot.Entities.Count(e => e.Kind is CubeEntityKind.Decal or CubeEntityKind.Unknown));
    }

    /// <summary>Texture indices on the faces of every non-empty leaf that may be drawn, resolved through the configs: how many reach an existing image through their own slot.</summary>
    private static (long Faces, long Resolved, long Fallback, long Missing, CubeTextures Textures) ResolveRate(OgzMap map, CubeFiles files, IReadOnlyList<string> configs)
    {
        var textures = CubeTextures.Run(map.Game, map.HasFileVSlots ? map.VSlots : [], files, configs);
        var exists = new Dictionary<int, (bool Ok, bool Fallback)>();
        long faces = 0, resolved = 0, fallback = 0, missing = 0;
        foreach (var leaf in map.Octree.Leaves)
        {
            if (leaf.Kind == OgzLeafKind.Empty) continue;
            for (int f = 0; f < 6; f++)
            {
                if (Hidden(map, leaf, f)) continue;
                int index = leaf.Texture(f);
                if (!exists.TryGetValue(index, out var r))
                {
                    var t = textures.Resolve(index);
                    r = (t.Image is { } image && files.Exists(image), t.Source != CubeTextureSource.Slot);
                    exists[index] = r;
                }
                faces++;
                if (r.Fallback) fallback++;
                else if (r.Ok) resolved++;
                else missing++;
            }
        }
        return (faces, resolved, fallback, missing, textures);
    }

    /// <summary>
    /// A conservative hidden-face test (it never hides a face the game draws): the face lies on the cube's side and the
    /// cube across it is a solid leaf at least as large; Sauerbraten also leaves faces on the world's edge undrawn.
    /// </summary>
    private static bool Hidden(OgzMap map, OgzLeaf leaf, int face)
    {
        int d = face >> 1;
        var e = leaf.Edges;
        for (int k = 0; k < 4; k++)
            if ((face & 1) != 0 ? e[4 * d + k] >> 4 != 8 : (e[4 * d + k] & 0x0F) != 0) return false;
        int[] p = [leaf.X, leaf.Y, leaf.Z];
        p[d] += (face & 1) != 0 ? leaf.Size : -1;
        if (!map.Octree.Locate(p[0], p[1], p[2], leaf.Size, out int n, out _, out _, out _, out _)) return map.Game == CubeGame.Sauerbraten;
        return n >= 0 && map.Octree[n].Kind == OgzLeafKind.Solid;
    }

    [Fact]
    public void Tesseract_texture_indices_resolve_to_existing_images()
    {
        if (SkipTesseract()) return;
        string root = LocalPaths.TesseractDirectory!;
        var files = CubeFiles.FromFolders([root]);
        long faces = 0, resolved = 0;
        foreach (string path in Directory.GetFiles(TesseractMaps!, "*.ogz").Order())
        {
            var map = Read(path);
            var install = CubeInstall.Find(path, map.Game);
            Assert.True(install.HasDefaultSettings, path);
            Assert.Equal(Path.GetFullPath(root), install.Root, ignoreCase: true);
            var r = ResolveRate(map, files, install.Configs(path));
            output.WriteLine($"{Path.GetFileName(path)}: {r.Resolved}/{r.Faces} faces resolve, {r.Fallback} fall back, {r.Missing} missing; slots {r.Textures.SlotCount}, " +
                             $"run {r.Textures.Script.Commands}, skipped {r.Textures.Script.SkippedCount} ({string.Join(", ", r.Textures.Script.Skipped.Select(k => $"{k.Key} {k.Value}"))}), missing files {r.Textures.Script.Missing.Count}");
            faces += r.Faces;
            resolved += r.Resolved;
        }
        output.WriteLine($"all: {resolved}/{faces} = {100.0 * resolved / faces:F3} %");
        Assert.Equal(faces, resolved);
    }

    [Fact]
    public void Sauerbraten_texture_indices_resolve_to_existing_images()
    {
        if (SkipSauer()) return;
        var files = CubeFiles.FromFolders(LocalPaths.SauerbratenDirectories);
        long faces = 0, resolved = 0, fallback = 0;
        int noConfig = 0;
        var lines = new ConcurrentBag<string>();
        foreach (string path in Directory.GetFiles(SauerMaps!, "*.ogz").Order())
        {
            var map = Read(path);
            string mapConfig = "packages/base/" + Path.GetFileNameWithoutExtension(path) + ".cfg";
            if (!files.Exists(mapConfig)) noConfig++;
            var r = ResolveRate(map, files, [CubeInstall.DefaultSettings(CubeGame.Sauerbraten), mapConfig]);
            faces += r.Faces;
            resolved += r.Resolved;
            fallback += r.Fallback;
            if (r.Resolved < r.Faces)
                lines.Add($"{Path.GetFileName(path)} v{map.Version}: {r.Resolved}/{r.Faces} resolve, {r.Fallback} fall back, {r.Missing} missing image; skipped {r.Textures.Script.SkippedCount}");
        }
        foreach (string line in lines.Order()) output.WriteLine(line);
        output.WriteLine($"all: {resolved}/{faces} = {100.0 * resolved / faces:F3} % resolve, {fallback} fall back; {noConfig} maps without a cfg");
        // 99.70 % when written: the rest are indices the game itself draws with slot 1 or "no texture" (stale indices
        // left by an older slot list), and a few images missing from the samples
        Assert.True(resolved >= faces * 0.995, $"{resolved}/{faces}");
    }
}
