using System.Collections.Concurrent;
using Cairn.Lvl.Conversion;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;
using Cairn.Lvl.Writing;
using Cairn.Workspace;
using Xunit.Abstractions;

namespace Cairn.Lvl.Tests;

/// <summary>
/// The <c>.cgz</c> conversion on the sample maps (<see cref="LocalPaths.Cube1Directory"/>,
/// <see cref="LocalPaths.AssaultCubeDirectory"/>, <see cref="LocalPaths.AssaultCube13Directory"/>); each test returns
/// early when its samples are not there. Every brush of every map is checked against RED's rules, and every cell's
/// visible floor, ceiling and wall textures against the cell carved alone, with and without split walls; the installed
/// AssaultCube 1.2 maps' brush counts are pinned and never above the counts before footprints were joined.
/// </summary>
public sealed class CgzConvertSampleTests(ITestOutputHelper output)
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

    /// <summary>The maps of an install: Cube 1's under <c>packages</c>; the installed maps of AssaultCube 1.2 and 1.3 under <c>packages/maps</c>.</summary>
    private static string[] Maps(string install)
    {
        string root = Root(install)!;
        string folder = install == Cube1 ? Path.Combine(root, "packages") : Path.Combine(root, "packages", "maps");
        return [.. Directory.GetFiles(folder, "*.cgz", SearchOption.AllDirectories).Order(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>
    /// Converts one map (no textures), with or without split walls, and checks the plan's air, volumes and textures
    /// (every cell shows what it shows when carved alone) and every brush.
    /// </summary>
    private static CubePrepared Check(string path, bool split = false)
    {
        byte[] bytes = File.ReadAllBytes(path);
        var p = CubeLevelConversion.PrepareCgz(bytes, path, new LvlConvertOptions { Cube = new CubeConvertOptions { CopyTextures = false, SplitWalls = split } }, []);
        Assert.True(p.Level is not null, string.Join(Environment.NewLine, p.Issues));
        Assert.StartsWith(CubeLevelInfo.Header(Path.GetFileName(path)) + "\r\n", p.Info, StringComparison.Ordinal);
        var map = CgzReader.Read(bytes, Path.GetFileName(path));
        var plan = CgzBrushBuilder.Plan(map, split);
        CgzConvertTests.CheckAir(plan);
        CgzConvertTests.CheckLevel(p.Level!, new CubeSpace(map.Game, map.Grid.Size, CubeConvertOptions.DefaultScale(map.Game), 4));
        Assert.Equal(plan.Air.Count, p.Counts.Air);
        Assert.Equal(plan.Prisms.Count, p.Counts.Solid);
        Assert.Equal(0, p.Counts.Detail);
        Assert.Equal(0, CgzConvertTests.WrongTextures(map, plan));
        // no face shows the sky (the sky's faces are invisible); every light is steady
        Assert.All(p.Level!.Brushes.SelectMany(b => b.Geometry.Faces), f => Assert.Equal(0, (int)(f.Flags & RfFaceFlags.ShowSky)));
        Assert.All(p.Level.Objects.Lights, l => CubeConvertTests.CheckSteadyLight(l, RfLightType.Omni));
        return p;
    }

    /// <summary>With the longest name prefix, every name each installed map's conversion makes keeps within the limit and carries the prefix (textures named, not copied).</summary>
    [Theory]
    [InlineData(Cube1)]
    [InlineData(Ac12)]
    [InlineData(Ac13)]
    public void With_a_name_prefix_every_name_of_every_map_fits(string install)
    {
        if (Skip(install)) return;
        const string prefix = "cairn12_";
        var options = new LvlConvertOptions { Cube = new CubeConvertOptions { CopyTextures = false, NamePrefix = prefix } };
        var maps = Maps(install);
        foreach (string path in maps)
            CubeMapModelTests.CheckNames(CubeLevelConversion.PrepareCgz(File.ReadAllBytes(path), path, options, null), prefix, copied: false);
        output.WriteLine($"{maps.Length} maps checked");
    }

    [Theory]
    [InlineData(Cube1, 120, false)]
    [InlineData(Ac12, 44, false)]
    [InlineData(Ac13, 44, false)]
    [InlineData(Cube1, 120, true)]
    [InlineData(Ac12, 44, true)]
    [InlineData(Ac13, 44, true)]
    public void Every_installed_map_converts_with_every_brush_as_RED_needs_it(string install, int count, bool split)
    {
        if (Skip(install)) return;
        var maps = Maps(install);
        Assert.Equal(count, maps.Length);
        var failures = new ConcurrentBag<string>();
        var brushes = new ConcurrentBag<int>();
        Parallel.ForEach(maps, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, path =>
        {
            try
            {
                brushes.Add(Check(path, split).Counts.Total);
            }
            catch (Exception ex)
            {
                failures.Add($"{Path.GetFileName(path)}: {ex.Message}");
            }
        });
        var sorted = brushes.Order().ToList();
        output.WriteLine($"{install}{(split ? " (split walls)" : "")}: {maps.Length} maps, brushes min {sorted.FirstOrDefault()}, median {sorted.ElementAtOrDefault(sorted.Count / 2)}, max {sorted.LastOrDefault()}");
        Assert.True(failures.IsEmpty, string.Join(Environment.NewLine, failures.Take(10)));
    }

    // map; air and solid brushes before footprints were joined (rectangles, single corner prisms, heightfield runs
    // along rows); air and solid brushes now
    public static TheoryData<string, int, int, int, int> AssaultCube12 => new()
    {
        { "ac_aqueous", 3282, 2368, 2898, 1825 },
        { "ac_arabian", 6797, 5551, 6110, 4593 },
        { "ac_arctic", 2468, 2926, 2359, 2616 },
        { "ac_arid", 2737, 2011, 2672, 1841 },
        { "ac_avenue", 3211, 2016, 3041, 1241 },
        { "ac_cavern", 7328, 2447, 7151, 2117 },
        { "ac_coal", 4631, 907, 4422, 749 },
        { "ac_complex", 1889, 521, 1755, 441 },
        { "ac_coony", 2217, 1575, 1845, 985 },
        { "ac_depot", 2692, 242, 1755, 49 },
        { "ac_desert", 2724, 1054, 2575, 765 },
        { "ac_desert2", 2277, 1279, 2035, 760 },
        { "ac_desert3", 1644, 516, 1540, 237 },
        { "ac_douze", 997, 437, 840, 121 },
        { "ac_edifice", 3437, 1498, 2953, 1104 },
        { "ac_elevation", 2715, 2040, 2351, 1699 },
        { "ac_gothic", 1863, 1207, 1613, 961 },
        { "ac_iceroad", 4773, 4044, 4441, 3156 },
        { "ac_industrial", 4494, 2927, 3939, 2006 },
        { "ac_ingress", 2082, 989, 1928, 852 },
        { "ac_keller", 5261, 4554, 4937, 3617 },
        { "ac_lainio", 3318, 3648, 3104, 3141 },
        { "ac_metl2", 1290, 690, 1247, 326 },
        { "ac_mines", 6006, 4262, 5889, 4010 },
        { "ac_outpost", 5842, 3819, 5685, 3427 },
        { "ac_port", 1038, 831, 975, 545 },
        { "ac_power", 2221, 502, 1765, 179 },
        { "ac_rattrap", 1408, 396, 1192, 254 },
        { "ac_scaffold", 1650, 952, 1425, 800 },
        { "ac_shine", 3409, 3517, 3256, 3165 },
        { "ac_snow", 1785, 1324, 1655, 1229 },
        { "ac_stellar", 10098, 2648, 9604, 2462 },
        { "ac_sunset", 4876, 4554, 4570, 4287 },
        { "ac_swamp", 3898, 3172, 3544, 2705 },
        { "ac_terros", 5228, 3600, 4828, 2963 },
        { "ac_toxic", 2077, 909, 1710, 826 },
        { "ac_urban", 2119, 606, 1546, 492 },
        { "ac_venison", 7545, 11477, 7270, 9660 },
        { "ac_wasteland", 2004, 990, 1915, 807 },
        { "ac_werk", 3132, 2170, 2985, 1956 },
        { "GEMA_CUBES", 2014, 167, 1554, 90 },
        { "new_content", 256, 76, 247, 65 },
        { "notanothercampermap", 341, 159, 330, 34 },
        { "TwinTowers_SuperCubes_1.2", 165, 0, 103, 0 },
    };

    [Theory]
    [MemberData(nameof(AssaultCube12))]
    public void AssaultCube_1_2_brush_counts_drop_and_stay_put(string name, int oldAir, int oldSolid, int air, int solid)
    {
        if (Skip(Ac12)) return;
        string path = Maps(Ac12).Single(p => Path.GetFileNameWithoutExtension(p).Equals(name, StringComparison.OrdinalIgnoreCase));
        var p = Check(path);
        output.WriteLine($"{name}: {p.Counts.Air} air (was {oldAir}), {p.Counts.Solid} solid (was {oldSolid})");
        Assert.InRange(air, 1, oldAir);
        Assert.InRange(solid, 0, oldSolid);
        Assert.Equal(new CubeBrushCounts(air, solid, 0), p.Counts);
    }

    [Fact]
    public void Every_AssaultCube_1_2_installed_map_is_in_the_table()
    {
        if (Skip(Ac12)) return;
        Assert.Equal(AssaultCube12.Select(row => (string)row[0]).Order(StringComparer.OrdinalIgnoreCase),
            Maps(Ac12).Select(Path.GetFileNameWithoutExtension).Order(StringComparer.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(Ac13, "packages/maps/official/ac_gothic.cgz")]
    [InlineData(Cube1, "packages/base/tut1.cgz")]
    public void A_converted_map_copies_its_textures_and_reads_back(string install, string relative)
    {
        if (Skip(install)) return;
        string path = Path.Combine(Root(install)!, relative);
        var conversion = CubeLevelConversion.ConvertCgz(File.ReadAllBytes(path), path);
        Assert.True(conversion.HasOutput, conversion.Report.ToText());
        foreach (var issue in conversion.Report.Issues.Where(i => i.Code.StartsWith("LC10", StringComparison.Ordinal))) output.WriteLine(issue.ToString());
        Assert.DoesNotContain(conversion.Report.Issues, i => i.Code == LvlConvertCodes.CubeTextures && i.Severity != LvlIssueSeverity.Info);
        var file = (RfGroupFile)conversion.Output!;
        var bytes = RfgWriter.Write(file, new RfgWriteOptions { Version = RfgReader.AlpineVersion }).Bytes;
        var read = RfgReader.Read(bytes, Path.ChangeExtension(Path.GetFileName(path), ".rfg"));
        Assert.Empty(read.Problems);
        var brushes = read.Groups.SelectMany(g => g.Brushes).ToList();
        Assert.NotEmpty(brushes);
        // the sky's faces are invisible, without show sky
        Assert.DoesNotContain(brushes, b => b.Geometry.Faces.Any(f => (f.Flags & RfFaceFlags.ShowSky) != 0));
        Assert.Contains(brushes, b => b.Geometry.Faces.Any(f => b.Geometry.TextureOf(f) == CubeTextureSet.SkyTexture));
        // every texture a brush names is copied beside the group file (the install has them all), except the stock sky texture
        var planned = conversion.PlannedFiles(Path.Combine(Path.GetTempPath(), "x.rfg")).Select(Path.GetFileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var names = brushes.SelectMany(b => b.Geometry.Textures).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        Assert.DoesNotContain(CubeTextureSet.SkyTexture, planned);
        Assert.All(names.Where(n => n != CubeTextureSet.SkyTexture), n => Assert.Contains(n, planned));
        Assert.All(read.Groups.SelectMany(g => g.Objects.Lights), l => CubeConvertTests.CheckSteadyLight(l, RfLightType.Omni));
        Assert.All(names, n => Assert.InRange(n.Length, 5, CubeTextureSet.MaxNameLength));
        Assert.NotEmpty(read.Groups.SelectMany(g => g.Objects.All()));
    }
}
