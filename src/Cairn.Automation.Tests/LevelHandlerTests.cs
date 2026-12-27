using System.Globalization;
using Cairn.Lvl.Conversion;
using Cairn.Lvl.Facts;
using Cairn.Lvl.Reading;
using Cairn.Lvl.Tests;

namespace Cairn.Automation.Tests;

public sealed class LevelHandlerTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    /// <summary>A file of every kind the level module reads, with the finding <c>check</c> gives it.</summary>
    public static TheoryData<string, string> Kinds => new()
    {
        { "stock.rfl", "LVL001" }, { "alpine.rfl", "LVL001" }, { "group.rfg", "LVL001" },
        { "second.rfl", "LVL002" }, { "level_01.xff", "LVL002" }, { "octa.ogz", "LVL002" }, { "assault.cgz", "LVL002" },
    };

    internal static byte[] Bytes(string name) => name switch
    {
        "stock.rfl" => RflReaderTests.StockLevel(0xC8),
        "alpine.rfl" => RflReaderTests.AlpineLevel(306),
        "group.rfg" => GroupFile(),
        "second.rfl" => Rf2LevelTestData.Level(),
        "level_01.xff" => XffLevelTests.Level(out _),
        "octa.ogz" => OctaMap(),
        "assault.cgz" => AssaultMap(),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    private static byte[] GroupFile()
    {
        var w = new LvlBytes(300);
        w.U32(RfgReader.Magic).I32(300).I32(1);
        RfgReaderTests.Group(w, "door", moving: true, brushes: 2, lights: l => l.I32(1).Light(1, System.Numerics.Vector3.One, 0x18, 3));
        return w.ToArray();
    }

    private static byte[] OctaMap() => new OgzTestWriter { WorldSize = 32 }
        .StringVar("maptitle", "A \fs\f2map = one: two").StringVar("skybox", "skyboxes/test").IntVar("fog", 2000).FloatVar("sunlightscale", 1.5f)
        .Entity(8, 8, 8, 1, 64, 255, 255, 255).Entity(4, 4, 4, 3)
        .Leaves(OgzTestWriter.Solid, 7).Leaf(OgzTestWriter.Empty).Bytes();

    private static byte[] AssaultMap() => new CgzTestWriter { Title = "Small map", WaterLevel = -3 }
        .Entity(8, 8, 0, 1, 16, 255).Solid(2).Open(5, 0, 8, 3, 4, 5).FillSolid().Build();

    private string WriteFile(string name) => _bench.Write(name, Bytes(name));

    private JsonObject Details(string path, string detail, params string[] more)
    {
        var run = _bench.Run(["inspect", path, "--detail", detail, "--json", .. more]);
        Assert.True(run.ExitCode == 0, run.Error + run.Output);
        Assert.Equal("level", (string?)run.Json["format"]);
        return run.Json["details"]!.AsObject();
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Inspect_grows_with_the_detail(string name, string code)
    {
        string path = WriteFile(name);
        var brief = Details(path, "brief");
        var normal = Details(path, "normal");
        var full = Details(path, "full");
        Assert.NotNull(brief["kind"]);
        Assert.Null(brief["references"]);
        Assert.NotNull(normal["references"]);
        // what the shorter answer says, the longer one says too
        foreach (var (key, value) in brief) Assert.True(JsonNode.DeepEquals(value, normal[key]), key);
        foreach (var (key, _) in normal) Assert.True(full.ContainsKey(key), key);
        Assert.Equal(code == "LVL001", (string?)brief["game"] == "Red Faction");
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Check_gives_one_finding(string name, string code)
    {
        var json = _bench.Run("check", WriteFile(name), "--json").Json;
        var finding = Assert.Single(json["findings"]!.AsArray())!;
        Assert.Equal((code, "info"), ((string)finding["code"]!, (string)finding["severity"]!));
        Assert.Equal(code == "LVL001", ((string)finding["message"]!).Contains("glacier-cli lint", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("stock.rfl")]
    [InlineData("alpine.rfl")]
    [InlineData("group.rfg")]
    [InlineData("second.rfl")]
    [InlineData("level_01.xff")]
    public void Facts_are_the_rows_of_the_window(string name)
    {
        var expected = InCulture("", () => LvlFactRows.Build(LvlSource.Read(Bytes(name), name), null, null, TimeZoneInfo.Utc, CancellationToken.None));
        // an N-Gage level is read with the files beside it, and none are
        if (name.EndsWith(".xff", StringComparison.Ordinal))
            expected = InCulture("", () => LvlFactRows.Build(LvlSource.Read(Bytes(name), name, new XffLevelReadOptions { ReadFile = _ => null }), null, null, TimeZoneInfo.Utc, CancellationToken.None));
        var details = Details(WriteFile(name), "full");
        Assert.NotEmpty(expected.Rows);
        Assert.Equal(expected.Rows.Select(r => (r.Section, r.Label, r.Value, r.Flagged)),
            details["facts"]!.AsArray().Select(r => ((string)r!["section"]!, (string)r["label"]!, (string)r["value"]!, r["flagged"] is not null)));
        Assert.Equal(expected.Warnings, details["warnings"]?.AsArray().Select(w => (string)w!) ?? []);
    }

    [Theory]
    [InlineData("stock.rfl")]
    [InlineData("alpine.rfl")]
    [InlineData("second.rfl")]
    public void References_are_the_ones_the_level_reader_finds(string name)
    {
        var expected = Cairn.Formats.Rfl.RflReader.ReadSummary(Bytes(name), name).References;
        var listed = Details(WriteFile(name), "normal")["references"]!.AsArray();
        Assert.NotEmpty(expected);
        Assert.Equal(expected.Select(r => (r.Name, r.Kind.ToString().ToLowerInvariant())), listed.Select(r => ((string)r!["name"]!, (string)r["kind"]!)));
    }

    [Theory]
    [InlineData("octa.ogz")]
    [InlineData("assault.cgz")]
    public void Level_information_is_the_text_the_import_writes(string name)
    {
        string path = WriteFile(name);
        var options = new LvlConvertOptions();
        var prepared = name.EndsWith(".ogz", StringComparison.Ordinal) ? CubeLevelConversion.PrepareOgz(Bytes(name), path, options) : CubeLevelConversion.PrepareCgz(Bytes(name), path, options);
        // what depends on the conversion is left out: its own section, and where the map's middle went
        var expected = CubeLevelInfo.Sections(prepared.Info!).Where(s => s.Name != "Conversion").ToList();
        var actual = Details(path, "full")["levelInformation"]!.AsArray();
        Assert.Equal(expected.Select(s => s.Name), actual.Select(s => (string)s!["section"]!));
        foreach (var (section, json) in expected.Zip(actual))
        {
            var items = section.Items.Where(i => section.Name != "Source" || !(i.Name ?? "").StartsWith("Map point", StringComparison.Ordinal) && !(i.Name ?? i.Value).StartsWith("A map point", StringComparison.Ordinal));
            Assert.Equal(items.Select(i => (i.Name, i.Value)), json!["items"]!.AsArray().Select(i => ((string?)i!["name"], (string)(i["value"] ?? i["text"])!)));
        }
    }

    [Fact]
    public void Cube_maps_say_what_they_are()
    {
        var octa = Details(WriteFile("octa.ogz"), "full");
        Assert.Equal(("Sauerbraten", "A map = one: two", 32, 2), ((string)octa["game"]!, (string)octa["title"]!, (int)octa["worldSize"]!, (int)octa["entityCount"]!));
        Assert.Equal((7, 1), ((int)octa["cubes"]!["solid"]!, (int)octa["cubes"]!["empty"]!));
        Assert.Contains(octa["references"]!.AsArray(), r => (string)r!["kind"]! == "sky" && (string)r["name"]! == "skyboxes/test");
        var title = octa["levelInformation"]!.AsArray().First(s => (string)s!["section"]! == "Title")!["items"]!.AsArray()[0]!;
        Assert.Equal(("maptitle", "\"A map = one: two\""), ((string)title["name"]!, (string)title["value"]!));
        var assault = Details(WriteFile("assault.cgz"), "normal");
        Assert.Equal(("AssaultCube", "Small map", 64), ((string)assault["game"]!, (string)assault["title"]!, (int)assault["worldSize"]!));
        Assert.Null(assault["levelInformation"]);
    }

    [Fact]
    public void Texture_names_come_from_the_install_given()
    {
        _bench.Write("cube/data/default_map_settings.cfg", "texture 0 sky.png\ntexture 0 brick/wall.png\ntexture 0 brick/floor.png\n"u8.ToArray());
        string map = WriteFile("octa.ogz");
        Assert.DoesNotContain(Details(map, "normal")["references"]!.AsArray(), r => (string)r!["kind"]! == "texture");
        var found = Details(map, "normal", "--install", _bench.File("cube"));
        Assert.Equal(3, (int)found["configs"]!["textureSlots"]!);
        Assert.Contains(found["references"]!.AsArray(), r => (string)r!["kind"]! == "texture" && ((string)r["name"]!).EndsWith("brick/wall.png", StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void An_entry_reads_as_the_file_does(string name, string code)
    {
        string packfile = _bench.Packfile("pack.vpp", ("other.txt", [1]), (name, Bytes(name)));
        string file = WriteFile(name);
        foreach (string detail in (string[])["brief", "full"])
        {
            JsonObject loose = Details(file, detail), entry = Details(packfile, detail, "--entry", name);
            // only a loose map has a config beside it to look for
            if (loose.Remove("configs")) Assert.Empty(entry["configs"]!["missing"]!.AsArray());
            entry.Remove("configs");
            Assert.Equal(loose.ToJsonString(), entry.ToJsonString());
        }
        var finding = Assert.Single(_bench.Run("check", packfile, "--entry", name, "--json").Json["findings"]!.AsArray())!;
        Assert.Equal(code, (string)finding["code"]!);
    }

    [Fact]
    public void An_ngage_level_finds_the_door_beside_it()
    {
        string path = _bench.Write("lvl/level_01.xff", Bytes("level_01.xff"));
        Assert.Contains(Details(path, "normal")["references"]!.AsArray(), r => (string)r!["name"]! == "lvl1a_door01.xff" && r["found"] is { } f && !(bool)f);
        _bench.Write("lvl/lvl1a_door01.xff", XffLevelTests.Door());
        Assert.DoesNotContain(Details(path, "normal")["references"]!.AsArray(), r => (string)r!["name"]! == "lvl1a_door01.xff");
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Output_is_the_same_in_every_culture(string name, string code)
    {
        string path = WriteFile(name);
        foreach (string[] args in (string[][])[["inspect", path, "--detail", "full", "--json"], ["inspect", path, "--detail", "full"], ["check", path, "--json"]])
        {
            var english = InCulture("en-US", () => _bench.Run(args));
            Assert.Equal(english, InCulture("de-DE", () => _bench.Run(args)));
            Assert.NotEmpty(english.Output);
        }
        Assert.NotEmpty(code);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void A_file_cut_short_is_read_or_refused_cleanly(string name, string code)
    {
        byte[] whole = Bytes(name);
        int step = Math.Max(1, whole.Length / 24);
        for (int length = 0; length < whole.Length; length += step) AssertClean(_bench.Write(name, whole[..length]), code);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void A_damaged_file_is_read_or_refused_cleanly(string name, string code)
    {
        byte[] whole = Bytes(name);
        var random = new Random(name.Length);
        for (int i = 0; i < 25; i++)
        {
            byte[] copy = [.. whole];
            for (int edit = 0; edit < 4; edit++)
                BitConverter.GetBytes(edit % 2 == 0 ? random.Next() : -1).CopyTo(copy, random.Next(8, copy.Length - 4));
            AssertClean(_bench.Write(name, copy), code);
        }
    }

    [Fact]
    public void Hostile_maps_are_refused()
    {
        // a view cell tree of 16 MB of zeros in a few kilobytes: a reader without a depth cap would take it all
        byte[] raw = new OgzTestWriter().Leaves(OgzTestWriter.Solid, 8).Raw();
        BitConverter.TryWriteBytes(raw.AsSpan(20), 1);
        byte[] deep = new byte[raw.Length + 6 + (16 << 20)];
        raw.CopyTo(deep, 0);
        AssertRefused(_bench.Write("deep.ogz", OgzTestWriter.Gzip(deep)));
        AssertRefused(_bench.Write("counts.ogz", new OgzTestWriter { EntityCountOverride = int.MaxValue }.Leaves(OgzTestWriter.Solid, 8).Bytes()));
        AssertRefused(_bench.Write("counts.cgz", new CgzTestWriter { EntityCountOverride = int.MaxValue }.FillSolid().Build()));
        AssertRefused(_bench.Write("text.rfl", "not a level"u8.ToArray()));
        AssertRefused(_bench.Write("empty.rfg", []));
    }

    [Fact]
    public void A_config_that_never_ends_does_not_hang_inspect()
    {
        _bench.Write("cube/data/default_map_settings.cfg", "loop a 65536 [loop b 65536 []]\ntexture 0 a.png\n"u8.ToArray());
        string map = WriteFile("octa.ogz");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Details(map, "full", "--install", _bench.File("cube"));
        Assert.InRange(watch.Elapsed.TotalSeconds, 0, 60);
    }

    private void AssertRefused(string path)
    {
        Assert.Equal("CLI001", AssertClean(path, "CLI001"));
        Assert.Equal(1, _bench.Run("inspect", path, "--json").ExitCode);
    }

    /// <summary>One finding, either that the file is unreadable or the kind's own, and no trace of an exception.</summary>
    private string AssertClean(string path, string code)
    {
        var run = _bench.Run("check", path, "--json");
        Assert.Equal(0, run.ExitCode);
        var finding = Assert.Single(run.Json["findings"]!.AsArray())!;
        string found = (string)finding["code"]!;
        // a damaged version number can make one game's level another's
        Assert.True(found == "CLI001" || found == code || found.StartsWith("LVL", StringComparison.Ordinal), run.Output);
        var inspect = _bench.Run("inspect", path, "--detail", "full", "--json");
        Assert.Contains(inspect.ExitCode, new[] { 0, 1 });
        foreach (string text in new[] { run.Output, run.Error, inspect.Output, inspect.Error })
        {
            Assert.DoesNotContain("   at Cairn.", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Exception", text, StringComparison.Ordinal);
        }
        return found;
    }

    private static T InCulture<T>(string culture, Func<T> run)
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            return run();
        }
        finally { CultureInfo.CurrentCulture = saved; }
    }
}
