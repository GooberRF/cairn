using System.Collections.Concurrent;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;
using Cairn.Workspace;
using Xunit.Abstractions;

namespace Cairn.Lvl.Tests;

/// <summary>
/// The Cube 1 (<see cref="LocalPaths.Cube1Directory"/>), AssaultCube 1.0 to 1.2 (<see cref="LocalPaths.AssaultCubeDirectory"/>:
/// <c>packages/maps</c> and older maps under <c>code</c>) and AssaultCube 1.3 (<see cref="LocalPaths.AssaultCube13Directory"/>)
/// sample maps; each test returns early when its samples are not there. Expected counts come from a separate parser written while working out the
/// format, so the two readers check each other.
/// </summary>
public sealed class CgzSampleTests(ITestOutputHelper output)
{
    private const string Cube1 = "cube1", Ac12 = "ac12", Ac13 = "ac13";

    private static string? Root(string install) => install switch
    {
        Cube1 => LocalPaths.Cube1Directory,
        Ac12 => LocalPaths.AssaultCubeDirectory,
        _ => LocalPaths.AssaultCube13Directory,
    } is { } d && Directory.Exists(d) ? d : null;

    private bool Skip(string install)
    {
        if (Root(install) is not null) return false;
        output.WriteLine("Skipped: " + install switch
        {
            Cube1 => LocalPaths.HowToSet(LocalPaths.Cube1DirectoryVariable, "cube1Directory"),
            Ac12 => LocalPaths.HowToSet(LocalPaths.AssaultCubeDirectoryVariable, "assaultCubeDirectory"),
            _ => LocalPaths.HowToSet(LocalPaths.AssaultCube13DirectoryVariable, "assaultCube13Directory"),
        });
        return true;
    }

    private static CgzMap Read(string path) => CgzReader.Read(File.ReadAllBytes(path), Path.GetFileName(path));

    /// <summary>The maps of an install: Cube 1's under <c>packages</c>; AssaultCube 1.2's anywhere (the source snapshots hold older maps); 1.3's under <c>packages/maps</c>.</summary>
    private static string[] Maps(string install)
    {
        string root = Root(install)!;
        string folder = install switch { Cube1 => Path.Combine(root, "packages"), Ac12 => root, _ => Path.Combine(root, "packages", "maps") };
        return [.. Directory.GetFiles(folder, "*.cgz", SearchOption.AllDirectories).Order(StringComparer.OrdinalIgnoreCase)];
    }

    private (List<string> Failures, Dictionary<string, int> Versions) ReadAll(string[] files)
    {
        var failures = new ConcurrentBag<string>();
        var versions = new ConcurrentDictionary<string, int>();
        Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, file =>
        {
            try
            {
                var map = Read(file);
                if (map.TrailingBytes != 0) failures.Add($"{file}: {map.TrailingBytes} bytes left");
                versions.AddOrUpdate($"{map.Game} {map.Magic} {map.Version}", 1, (_, n) => n + 1);
            }
            catch (Exception ex)
            {
                failures.Add($"{file}: {ex.Message}");
            }
        });
        foreach (var v in versions.OrderBy(v => v.Key)) output.WriteLine($"{v.Key}: {v.Value}");
        return ([.. failures.Order()], new Dictionary<string, int>(versions));
    }

    [Theory]
    [InlineData(Cube1, 120)]
    [InlineData(Ac12, 652)]
    [InlineData(Ac13, 44)]
    public void Every_map_reads_to_its_last_byte(string install, int count)
    {
        if (Skip(install)) return;
        var files = Maps(install);
        var (failures, versions) = ReadAll(files);
        output.WriteLine($"{files.Length} maps, {failures.Count} failures");
        foreach (string f in failures) output.WriteLine(f);
        Assert.Equal(count, files.Length);
        Assert.Empty(failures);
        if (install == Cube1) Assert.Equal(new Dictionary<string, int> { ["Cube1 CUBE 3"] = 2, ["Cube1 CUBE 4"] = 5, ["Cube1 CUBE 5"] = 113 }, versions);
        if (install == Ac12) Assert.Equal(new Dictionary<string, int> { ["AssaultCube ACMP 6"] = 117, ["AssaultCube ACMP 8"] = 384, ["AssaultCube ACMP 9"] = 56, ["AssaultCube CUBE 6"] = 45, ["AssaultCube CUBE 8"] = 50 }, versions);
        if (install == Ac13) Assert.Equal(new Dictionary<string, int> { ["AssaultCube ACMP 10"] = 44 }, versions);
    }

    // install, map, "magic version", cubes by type (solid corner fhf chf space semisolid),
    // "entities tagged-cubes not-converted solid-records open-records runs run-cubes" (from the separate parser)
    public static TheoryData<string, string, string, string, string> Counts => new()
    {
        { Cube1, "packages/base/bhouse.cgz", "CUBE 3", "43014 285 291 625 21321 0", "318 0 0 1122 5705 3402 58709" },
        { Cube1, "packages/base/gib.cgz", "CUBE 3", "10280 65 211 0 5808 20", "54 0 0 1086 2275 1913 13023" },
        { Cube1, "packages/base/metl1.cgz", "CUBE 4", "57109 2 275 528 7622 0", "77 0 0 877 2929 2312 61730" },
        { Cube1, "packages/base/b2k.cgz", "CUBE 5", "59614 128 137 567 5090 0", "112 0 0 593 2974 1865 61969" },
        { Cube1, "packages/base/rampage.cgz", "CUBE 5", "1000027 2179 2737 1167 42466 0", "480 357 0 3587 15252 12427 1029737" },
        { Cube1, "packages/dcp_the_core/enter.cgz", "CUBE 5", "40497 1025 3967 974 19073 0", "873 256 0 2987 12240 6094 50309" },
        { Ac12, "code/tags/v00_92_01/ac/packages/maps/ac_complex.cgz", "CUBE 6", "53953 108 681 228 10566 0", "355 0 0 1284 4975 3585 59277" },
        { Ac12, "packages/maps/ac_port.cgz", "ACMP 6", "6720 29 887 367 8381 0", "110 0 0 871 2860 1901 12653" },
        { Ac12, "packages/maps/official/ac_complex.cgz", "CUBE 8", "53887 108 687 228 10626 0", "377 0 0 1289 4983 3614 59264" },
        { Ac12, "packages/maps/official/ac_arid.cgz", "ACMP 8", "57452 63 1113 607 6301 0", "287 0 0 1145 5257 2071 59134" },
        { Ac12, "packages/maps/ac_metl2.cgz", "ACMP 8", "255850 48 399 1327 4520 0", "206 0 0 1090 2960 3043 258094" },
        { Ac12, "packages/maps/TwinTowers_SuperCubes_1.2.cgz", "ACMP 9", "6644 18 1 1792 7929 0", "339 0 0 328 993 1145 15063" },
        { Ac12, "packages/maps/official/ac_venison.cgz", "ACMP 9", "228444 249 7529 3870 22052 0", "979 0 0 4179 18459 8835 239506" },
        { Ac12, "packages/maps/ac_coal.cgz", "ACMP 9", "42943 277 825 188 21303 0", "767 0 5 2552 9032 5874 53952" },
        { Ac12, "packages/maps/GEMA_CUBES.cgz", "ACMP 9", "242026 446 584 296 18792 0", "305 0 1 3038 7098 6669 252008" },
        { Ac13, "packages/maps/official/ac_werk.cgz", "ACMP 10", "55077 155 1953 264 8087 0", "505 550 0 830 6080 2431 58626" },
        { Ac13, "packages/maps/official/ac_africa.cgz", "ACMP 10", "58726 163 743 75 5829 0", "283 292 0 452 2757 1552 62327" },
    };

    [Theory]
    [MemberData(nameof(Counts))]
    public void Maps_match_the_separate_parser(string install, string relative, string magicVersion, string cubes, string counts)
    {
        if (Skip(install)) return;
        var map = Read(Path.Combine(Root(install)!, relative));
        int[] t = [.. cubes.Split(' ').Select(int.Parse)], c = [.. counts.Split(' ').Select(int.Parse)];
        Assert.Equal(magicVersion, $"{map.Magic} {map.Version}");
        Assert.Equal(install == Cube1 ? CubeGame.Cube1 : CubeGame.AssaultCube, map.Game);
        Assert.Equal(t, Enumerable.Range(0, 6).Select(i => map.Grid.CountOf((CgzCubeType)i)));
        int tagged = 0;
        for (int k = 0; k < map.Grid.Count; k++) if (map.Grid.Tags[k] != 0 && map.Grid.Types[k] != CgzCubeType.Solid) tagged++;
        int[] actual = [map.Entities.Length, tagged, map.EntitiesNotConverted, map.Records.Solid, map.Records.Open + map.Records.FullSolid, map.Records.Runs, map.Records.RunCubes];
        Assert.Equal(c, actual);
        Assert.Equal(0, map.TrailingBytes);
        output.WriteLine($"{relative}: {map.Grid.Size}x{map.Grid.Size}, title '{map.Title}', water {map.WaterLevel}, notes: {string.Join(" | ", map.Notes)}");
    }

    [Fact]
    public void Entity_kinds_match_the_separate_parser()
    {
        if (!Skip(Cube1))
        {
            // Cube 1's own entities: monsters, triggers and teleports
            var nsp4 = Read(Path.Combine(Root(Cube1)!, "packages", "base", "nsp4.cgz"));
            Assert.Equal((1131, 303, 29, 18, 17, 191), (Count(nsp4, CubeEntityKind.Light), Count(nsp4, CubeEntityKind.Monster), Count(nsp4, CubeEntityKind.Carrot),
                Count(nsp4, CubeEntityKind.Teleport), Count(nsp4, CubeEntityKind.TeleDest), Count(nsp4, CubeEntityKind.MapModel)));
            Assert.Equal(0, nsp4.EntitiesNotConverted);
        }
        if (!Skip(Ac12))
        {
            var coal = Read(Path.Combine(Root(Ac12)!, "packages", "maps", "ac_coal.cgz"));
            Assert.Equal((251, 66, 7, 24, 4, 2), (Count(coal, CubeEntityKind.MapModel), Count(coal, CubeEntityKind.Clip), Count(coal, CubeEntityKind.PlayerClip),
                Count(coal, CubeEntityKind.Sound), Count(coal, CubeEntityKind.Clips), Count(coal, CubeEntityKind.Helmet)));
            // version 6: ids from 7 shifted past the helmet
            var port = Read(Path.Combine(Root(Ac12)!, "packages", "maps", "ac_port.cgz"));
            Assert.Equal((20, 2, 1, 1), (Count(port, CubeEntityKind.MapModel), Count(port, CubeEntityKind.Flag), Count(port, CubeEntityKind.Armour), Count(port, CubeEntityKind.Clip)));
        }
        if (!Skip(Ac13))
        {
            var werk = Read(Path.Combine(Root(Ac13)!, "packages", "maps", "official", "ac_werk.cgz"));
            Assert.Equal((114, 203, 9, 27), (Count(werk, CubeEntityKind.Clip), Count(werk, CubeEntityKind.MapModel), Count(werk, CubeEntityKind.PlayerClip), Count(werk, CubeEntityKind.Sound)));
            Assert.Equal([CgzHeaderExtra.VantagePoint, CgzHeaderExtra.Config, CgzHeaderExtra.MapInfo], werk.Extras.Select(x => x.Type));
            Assert.True(werk.AutoMapConfig);
            Assert.Single(werk.EmbeddedConfigs);
            Assert.Equal(5658, werk.EntityOffset);
            output.WriteLine($"ac_werk: licence '{werk.License}', comment '{werk.Comment}', vantage {werk.VantagePoint}");
        }

        static int Count(CgzMap map, CubeEntityKind kind) => map.Entities.Count(e => e.Kind == kind);
    }

    /// <summary>
    /// Texture indices in use (every open cube's wall, upper, floor and ceiling texture, and the wall texture of each solid
    /// cube next to an open one; the sky index 0 left out), resolved through the configs: how many reach an existing image.
    /// </summary>
    private static (long Uses, long Resolved, long NoSlot, long Missing, CgzTextures Textures, SortedSet<string> MissingImages) ResolveRate(string path)
    {
        var map = Read(path);
        var install = CubeInstall.Find(path, map.Game);
        var files = CubeFiles.FromFolders([install.Root]);
        var textures = CgzTextures.ForMap(map, path, install, files);
        var g = map.Grid;
        var cache = new Dictionary<int, (bool Ok, bool NoSlot)>();
        long uses = 0, resolved = 0, noSlot = 0, missing = 0;
        var missingImages = new SortedSet<string>(StringComparer.Ordinal);
        void Use(int index)
        {
            if (index == 0) return;
            if (!cache.TryGetValue(index, out var r))
            {
                var t = textures.Resolve(index);
                r = (t.Image is { } image && files.Exists(image), t.Source != CubeTextureSource.Slot);
                if (!r.Ok && !r.NoSlot) missingImages.Add($"{index}: {t.Image ?? "(no name)"}");
                cache[index] = r;
            }
            uses++;
            if (r.NoSlot) noSlot++;
            else if (r.Ok) resolved++;
            else missing++;
        }
        int size = g.Size;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int k = y * size + x;
                if (g.Types[k] != CgzCubeType.Solid)
                {
                    Use(g.WallTextures[k]);
                    Use(g.UpperTextures[k]);
                    Use(g.FloorTextures[k]);
                    Use(g.CeilingTextures[k]);
                }
                else if ((x > 0 && g.Types[k - 1] != CgzCubeType.Solid) || (x < size - 1 && g.Types[k + 1] != CgzCubeType.Solid)
                         || (y > 0 && g.Types[k - size] != CgzCubeType.Solid) || (y < size - 1 && g.Types[k + size] != CgzCubeType.Solid))
                    Use(g.WallTextures[k]);
            }
        }
        return (uses, resolved, noSlot, missing, textures, missingImages);
    }

    // When written: Cube 1 and AssaultCube 1.3 100 %; AssaultCube 1.2 99.98 % (indices past their map's slot list, which
    // the game draws with its "no texture" image, and one image missing from the samples)
    [Theory]
    [InlineData(Cube1, 1.0)]
    [InlineData(Ac12, 0.9995)]
    [InlineData(Ac13, 1.0)]
    public void Texture_indices_in_use_resolve_to_existing_images(string install, double minimum)
    {
        if (Skip(install)) return;
        // AssaultCube 1.2: the installed maps (the source snapshots' maps belong to other configs)
        var files = install == Ac12 ? Maps(install).Where(f => !f.Contains(Path.DirectorySeparatorChar + "code" + Path.DirectorySeparatorChar)).ToArray() : Maps(install);
        long uses = 0, resolved = 0, noSlot = 0;
        int skipped = 0;
        foreach (string path in files)
        {
            var r = ResolveRate(path);
            uses += r.Uses;
            resolved += r.Resolved;
            noSlot += r.NoSlot;
            skipped += r.Textures.Script.SkippedCount;
            if (r.Resolved < r.Uses)
                output.WriteLine($"{Path.GetRelativePath(Root(install)!, path)}: {r.Resolved}/{r.Uses} resolve, {r.NoSlot} without a slot, {r.Missing} missing image; " +
                                 $"slots {r.Textures.SlotCount}, configs {string.Join(", ", r.Textures.Script.FilesRun)}{(r.MissingImages.Count > 0 ? "; missing " + string.Join(", ", r.MissingImages) : "")}");
        }
        output.WriteLine($"{install}: {files.Length} maps, {resolved}/{uses} = {100.0 * resolved / uses:F3} % resolve, {noSlot} without a slot; {skipped} commands skipped");
        Assert.True(resolved >= uses * minimum, $"{resolved}/{uses}");
    }
}
