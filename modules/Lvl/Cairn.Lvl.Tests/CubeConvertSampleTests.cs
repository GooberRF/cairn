using Cairn.Lvl.Conversion;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;
using Cairn.Lvl.Writing;
using Cairn.Workspace;
using Xunit.Abstractions;

namespace Cairn.Lvl.Tests;

/// <summary>
/// The <c>.ogz</c> conversion on the sample maps (<see cref="LocalPaths.SauerbratenDirectories"/>,
/// <see cref="LocalPaths.TesseractDirectory"/>); each test returns early when its samples are not there. Every brush is
/// checked against RED's rules, every face textured invisible is checked to be covered, and the brush counts equal those
/// of a separate model of the merge for the named maps (at detail level 16 the solid and detail counts; the air count
/// follows the textures of collapsed cubes).
/// </summary>
public sealed class CubeConvertSampleTests(ITestOutputHelper output)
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

    /// <summary>Converts one map at a detail level and checks every brush, the air boxes and the counts.</summary>
    private CubePrepared Check(string path, IReadOnlyList<string> roots, int level, (int Air, int Solid, int Detail)? expected, bool copy = false)
    {
        byte[] bytes = File.ReadAllBytes(path);
        var options = new LvlConvertOptions { Cube = new CubeConvertOptions { DetailLevel = level, CopyTextures = copy } };
        var p = CubeLevelConversion.PrepareOgz(bytes, path, options, roots);
        Assert.True(p.Level is not null, string.Join(Environment.NewLine, p.Issues));
        Assert.StartsWith(CubeLevelInfo.Header(Path.GetFileName(path)) + "\r\n", p.Info, StringComparison.Ordinal);
        var map = OgzReader.Read(bytes, Path.GetFileName(path));
        var (builder, plan) = OgzBrushBuilder.Plan(map.Octree, level, CancellationToken.None);
        CubeConvertTests.CheckAir(plan);
        // every face textured invisible is covered by solid or another brush
        var examples = new List<string>();
        var (uncovered, hidden) = CubeConvertTests.HiddenFacesUncovered(builder, plan, examples);
        Assert.True(uncovered == 0, $"{uncovered} of {hidden} faces textured invisible are not covered: {string.Join("; ", examples)}");
        CubeConvertTests.CheckLevel(p.Level!, p.Space!);
        Assert.Equal(plan.Boxes.Count, p.Counts.Air);
        // convex pieces and concave groups are detail brushes: the boolean holds only air boxes
        Assert.Equal(0, p.Counts.Solid);
        Assert.Equal(plan.Pieces.Count + plan.DetailGroups.Count + plan.SeeThroughBoxes.Count, p.Counts.Detail);
        // no face shows the sky (the sky's faces are invisible); every light, point or spot, is steady
        Assert.All(p.Level!.Brushes.SelectMany(b => b.Geometry.Faces), f => Assert.Equal(0, (int)(f.Flags & RfFaceFlags.ShowSky)));
        Assert.All(p.Level.Objects.Lights, l => CubeConvertTests.CheckSteadyLight(l, l.Type == RfLightType.Spot ? RfLightType.Spot : RfLightType.Omni));
        Assert.DoesNotContain(p.SideFiles, s => s.FileName.Equals(CubeTextureSet.SkyTexture, StringComparison.OrdinalIgnoreCase));
        output.WriteLine($"{Path.GetFileName(path)} level {level}: {p.Counts.Air} air, {p.Counts.Solid} solid, {p.Counts.Detail} detail ({plan.Pieces.Count} convex pieces, {plan.SeeThroughBoxes.Count} see-through boxes, {plan.CornerCuts} air cuts, {hidden} detail faces invisible)");
        // The separate model's counts are the air boxes (before the cuts that keep sides within 16 corners), the convex
        // pieces and the concave detail groups. Above detail
        // level 1 a collapsed cube's sides take the textures its small cubes show there (the separate model took every
        // inner face too), which changes where air boxes split by texture: the air count differs from the model's,
        // the pieces and groups do not.
        if (expected is { } e && level > 1)
        {
            output.WriteLine($"  air {p.Counts.Air} (the separate model's {e.Air})");
            Assert.Equal((e.Solid, e.Detail), (plan.Pieces.Count, plan.DetailGroups.Count));
        }
        else if (expected is { } exact) Assert.Equal(exact, (p.Counts.Air - plan.CornerCuts, plan.Pieces.Count, plan.DetailGroups.Count));
        return p;
    }

    // map, air, solid, detail at detail level 16 (the separate model's results)
    public static TheoryData<string, int, int, int> TesseractAt16 => new()
    {
        { "alphacorp", 1640, 679, 0 },
        { "complex", 585, 331, 0 },
        { "ot", 152, 118, 0 },
        { "reflection", 3544, 2539, 0 },
        { "steelribs", 1097, 1131, 0 },
        { "test_anim", 1, 0, 0 },
        { "test_ctf", 1073, 190, 0 },
        { "test_grass", 1, 0, 0 },
        { "test_model", 13, 18, 0 },
        { "turbine", 247, 222, 0 },
        { "waterworks", 2517, 1343, 0 },
    };

    [Theory]
    [MemberData(nameof(TesseractAt16))]
    public void Tesseract_maps_convert_at_detail_level_16(string name, int air, int solid, int detail)
    {
        if (SkipTesseract()) return;
        Check(Path.Combine(TesseractMaps!, name + ".ogz"), [LocalPaths.TesseractDirectory!], 16, (air, solid, detail));
    }

    [Fact]
    public void Every_Tesseract_map_is_in_the_table()
    {
        if (SkipTesseract()) return;
        var names = Directory.GetFiles(TesseractMaps!, "*.ogz").Select(Path.GetFileNameWithoutExtension).Order().ToList();
        Assert.Equal(TesseractAt16.Select(row => (string)row[0]).Order(), names);
    }

    public static TheoryData<string, int, int, int> SauerbratenAt16 => new()
    {
        { "DM_BS1", 791, 457, 0 },
        { "albatross", 1443, 2576, 1 },
        { "asteroids", 1385, 1944, 0 },
        { "breakout", 3176, 831, 0 },
        { "caribbean", 1930, 4846, 0 },
        { "collusion", 2088, 1430, 0 },
        { "curvedm", 760, 959, 0 },
        { "dirtndust", 928, 1604, 0 },
        { "duel8", 876, 410, 0 },
        { "evilness", 2843, 4946, 10 },
        { "ferguson", 677, 1111, 0 },
        { "fragplaza", 705, 235, 0 },
        { "gothic-df", 1342, 728, 0 },
        { "haze", 842, 271, 0 },
        { "idyll3", 578, 144, 0 },
        { "kalking1", 1472, 1313, 0 },
        { "l_ctf", 1331, 2470, 0 },
        { "mach2", 2073, 2919, 0 },
        { "memoria", 1195, 1528, 0 },
        { "mpsp6b", 805, 348, 0 },
        { "nitro", 7160, 2934, 0 },
        { "oldschool", 740, 271, 0 },
        { "pariah", 1515, 2551, 8 },
        { "purgatory", 537, 157, 0 },
        { "river_keep", 2718, 3239, 3 },
        { "sauerbraten", 8, 0, 0 },
        { "shinmei1", 504, 209, 0 },
        { "spcr2", 1270, 1066, 0 },
        { "tatooine", 2398, 2732, 43 },
        { "tubes", 2623, 2740, 7 },
        { "venice", 1511, 1025, 0 },
    };

    [Theory]
    [MemberData(nameof(SauerbratenAt16))]
    public void Sauerbraten_maps_convert_at_detail_level_16(string name, int air, int solid, int detail)
    {
        if (SkipSauer()) return;
        Check(Path.Combine(SauerMaps!, name + ".ogz"), LocalPaths.SauerbratenDirectories, 16, (air, solid, detail));
    }

    // game, map, air, solid, detail at full detail
    public static TheoryData<string, string, int, int, int> SmallAtFullDetail => new()
    {
        { "sauer", "box_demo", 17, 1, 0 },
        { "sauer", "ladder", 32, 27, 0 },
        { "sauer", "secondevermap", 800, 32, 1 },
        { "sauer", "firstevermap", 952, 2447, 305 },
        { "sauer", "canyon", 1231, 4934, 0 },
        { "tess", "turbine", 282, 329, 0 },
        { "tess", "ot", 248, 589, 0 },
        { "tess", "test_ctf", 1930, 1200, 0 },
    };

    [Theory]
    [MemberData(nameof(SmallAtFullDetail))]
    public void Small_maps_convert_at_full_detail(string game, string name, int air, int solid, int detail)
    {
        if (game == "tess" ? SkipTesseract() : SkipSauer()) return;
        var (folder, roots) = game == "tess" ? (TesseractMaps!, (IReadOnlyList<string>)[LocalPaths.TesseractDirectory!]) : (SauerMaps!, LocalPaths.SauerbratenDirectories);
        Check(Path.Combine(folder, name + ".ogz"), roots, 1, (air, solid, detail));
    }

    /// <summary>
    /// With the longest name prefix, every name each sample map's conversion makes keeps within the limit and carries the
    /// prefix (textures named, not copied): every Tesseract map, and the Sauerbraten maps of the tables above (the
    /// install holds over 300).
    /// </summary>
    [Theory]
    [InlineData("sauer")]
    [InlineData("tess")]
    public void With_a_name_prefix_every_name_of_every_map_fits(string game)
    {
        if (game == "tess" ? SkipTesseract() : SkipSauer()) return;
        var (folder, roots) = game == "tess" ? (TesseractMaps!, (IReadOnlyList<string>)[LocalPaths.TesseractDirectory!]) : (SauerMaps!, LocalPaths.SauerbratenDirectories);
        const string prefix = "cairn12_";
        var options = new LvlConvertOptions { Cube = new CubeConvertOptions { DetailLevel = 16, CopyTextures = false, NamePrefix = prefix } };
        var names = game == "tess" ? TesseractAt16.Select(row => (string)row[0])
            : SauerbratenAt16.Select(row => (string)row[0]).Concat(SmallAtFullDetail.Where(row => (string)row[0] == "sauer").Select(row => (string)row[1]));
        var maps = names.Distinct().Order(StringComparer.Ordinal).Select(n => Path.Combine(folder, n + ".ogz")).ToList();
        foreach (string path in maps)
            CubeMapModelTests.CheckNames(CubeLevelConversion.PrepareOgz(File.ReadAllBytes(path), path, options, roots), prefix, copied: false);
        output.WriteLine($"{maps.Count} maps checked");
    }

    [Fact]
    public void A_converted_map_copies_its_textures_and_reads_back()
    {
        if (SkipTesseract()) return;
        string path = Path.Combine(TesseractMaps!, "complex.ogz");
        var p = Check(path, [LocalPaths.TesseractDirectory!], 16, null, copy: true);
        Assert.NotEmpty(p.SideFiles);
        var names = p.Level!.Brushes.SelectMany(b => b.Geometry.Textures).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        Assert.All(names, n => Assert.InRange(n.Length, 5, CubeTextureSet.MaxNameLength));
        // every texture a brush names is copied (the install has them all), except the stock sky texture
        var copied = p.SideFiles.Select(s => s.FileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain(names, n => !copied.Contains(n) && !n.StartsWith("cube_", StringComparison.Ordinal) && n != CubeTextureSet.SkyTexture);
        Assert.DoesNotContain(CubeTextureSet.SkyTexture, copied);
        Assert.DoesNotContain(p.Issues, i => i.Code == LvlConvertCodes.CubeTextures && i.Severity != LvlIssueSeverity.Info);

        var conversion = CubeLevelConversion.ToRfg(p, "complex.ogz", new LvlConvertOptions());
        Assert.True(conversion.HasOutput, conversion.Report.ToText());
        var bytes = RfgWriter.Write((RfGroupFile)conversion.Output!, new RfgWriteOptions { Version = RfgReader.AlpineVersion }).Bytes;
        var read = RfgReader.Read(bytes, "complex.rfg");
        Assert.Empty(read.Problems);
        Assert.Equal(p.Level.Brushes.Length, read.Groups.Sum(g => g.Brushes.Length));
        Assert.Equal(p.Level.Objects.Count, read.Groups.Sum(g => g.Objects.Count));
        Assert.Contains(conversion.PlannedFiles(Path.Combine(Path.GetTempPath(), "complex.rfg")), f => f.EndsWith(".tga", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(conversion.PlannedFiles(Path.Combine(Path.GetTempPath(), "complex.rfg")), f => Path.GetFileName(f).StartsWith("complex_info", StringComparison.Ordinal));
        foreach (var issue in conversion.Report.Issues.Where(i => i.Code.StartsWith("LC10", StringComparison.Ordinal))) output.WriteLine(issue.ToString());
    }

    /// <summary>The level information is made for every sample map, and every map variable the map stores is in it.</summary>
    [Fact]
    public void Every_sample_maps_level_information_lists_every_map_variable()
    {
        var paths = new List<string>();
        if (!SkipSauer()) paths.AddRange(Directory.GetFiles(SauerMaps!, "*.ogz"));
        if (!SkipTesseract()) paths.AddRange(Directory.GetFiles(TesseractMaps!, "*.ogz"));
        int variables = 0;
        foreach (string path in paths.Order(StringComparer.OrdinalIgnoreCase))
        {
            string name = Path.GetFileName(path);
            var map = OgzReader.Read(File.ReadAllBytes(path), name);
            var space = new CubeSpace(map.Game, map.WorldSize, CubeConvertOptions.DefaultScale(map.Game), 8);
            var lines = CubeLevelInfo.Ogz(map, space, null, new CubeBrushCounts(0, 0, 0), RfObjectSet.Empty).Split("\r\n");
            Assert.Equal(CubeLevelInfo.Header(name), lines[0]);
            foreach (var v in map.Variables)
            {
                Assert.True(lines.Any(l => l.StartsWith(v.Name + " = ", StringComparison.Ordinal)), $"{name}: the map variable {v.Name} is not listed");
                variables++;
            }
        }
        output.WriteLine($"{paths.Count} maps, {variables} map variables listed");
    }
}
