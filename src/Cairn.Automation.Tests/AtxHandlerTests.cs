using System.Globalization;
using System.Text;
using Cairn.Assets;
using Cairn.Atx.Linting;
using Cairn.Atx.Parsing;
using Cairn.Atx.Text;
using Cairn.Atx.Workspace;

namespace Cairn.Automation.Tests;

/// <summary>Animated textures through the program, compared with the module's own linters.</summary>
public sealed class AtxHandlerTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    private string Texture(string text, string name = "test.atx") => _bench.Write(name, Encoding.UTF8.GetBytes(text));

    /// <summary>What the module says about a loose file that has only its own folder to look in.</summary>
    private static List<string> Direct(string path)
    {
        string text = AtxTextFiles.Read(path).Text;
        var parse = AtxParser.Parse(text);
        var map = new LineMap(text);
        var options = new LintOptions { DocumentPath = path };
        var resolver = new AssetResolver(new AssetResolverOptions()).WithDocumentFolder(Path.GetDirectoryName(path));
        return [.. AtxLinter.Analyze(parse, options).Concat(AtxAssetLinter.Analyze(parse, resolver, options).Diagnostics)
            .Select(d => $"{d.Code} {Severities.From(d.Severity).ToText()} {map.LineColumn(d.Span.Start)} {d.Message}").Order(StringComparer.Ordinal)];
    }

    private static List<string> Listed(JsonObject json) =>
        [.. json["findings"]!.AsArray().Select(f => $"{f!["code"]} {f["severity"]} ({f["location"]!["line"]}, {f["location"]!["column"]}) {f["message"]}").Order(StringComparer.Ordinal)];

    /// <summary>"# Привет" in Windows-1251 before a texture without frames' images.</summary>
    private static byte[] Cyrillic => [.. "# "u8, 0xCF, 0xF0, 0xE8, 0xE2, 0xE5, 0xF2, .. "\r\n[[frame]]\r\nfile = \"a.tga\"\r\n"u8];

    [Fact]
    public void A_code_page_can_be_chosen_and_is_named()
    {
        string path = _bench.Write("a.atx", Cyrillic);
        var read = _bench.Run("read", path, "--codepage", "1251", "--json").Json;
        Assert.Equal(("ANSI (Windows-1251)", "# Привет"), (read["encoding"]!.ToString(), read["lines"]![0]!["text"]!.ToString()));
        Assert.Contains("Windows-1251", _bench.Run("inspect", path, "--codepage", "1251").Output);
        Assert.Contains(_bench.Run("check", path, "--codepage", "1251", "--json").Json["notes"]!.AsArray(), n => n!.ToString().Contains("ANSI (Windows-1251)", StringComparison.Ordinal));

        // the choice is of one run, and UTF-8 needs none
        Assert.DoesNotContain("1251", _bench.Run("read", path).Output);
        string plain = Texture("[[frame]]\nfile = \"a.tga\"\n");
        Assert.Equal("UTF-8", _bench.Run("read", plain, "--codepage", "1251", "--json").Json["encoding"]!.ToString());
        Assert.DoesNotContain("--codepage", _bench.Run("check", plain).Output);

        foreach (string bad in (string[])["65001", "1200", "7", "37", "0", "x"])
            Assert.Equal(ExitCodes.BadCommandLine, _bench.Run("read", path, "--codepage", bad).ExitCode);
    }

    [Fact]
    public void A_change_keeps_the_code_page()
    {
        string path = _bench.Write("a.atx", Cyrillic);
        const string Edit = """[{"start":2,"count":0,"lines":["# TEXT"]}]""";
        var written = _bench.Run("write", path, "--force", "--codepage", "1251", "--edits", Edit.Replace("TEXT", "мир", StringComparison.Ordinal));
        Assert.Equal(ExitCodes.Success, written.ExitCode);
        Assert.Contains("Encoding: ANSI (Windows-1251), as before.", written.Output);
        byte[] changed = [.. Cyrillic[..10], .. "# "u8, 0xEC, 0xE8, 0xF0, .. "\r\n"u8, .. Cyrillic[10..]];
        Assert.Equal(changed, File.ReadAllBytes(path));

        // an e with an accent is no letter of it, and must not become a plain one
        var refused = _bench.Run("write", path, "--force", "--codepage", "1251", "--edits", Edit.Replace("TEXT", "caf\u00E9", StringComparison.Ordinal));
        Assert.Equal(ExitCodes.Failed, refused.ExitCode);
        Assert.Contains("ANSI (Windows-1251), which cannot hold these characters: '\u00E9' (U+00E9) on line 2", refused.Error);
        Assert.Equal(changed, File.ReadAllBytes(path));

        // a repair keeps it too
        string wrong = _bench.Write("b.atx", [.. Cyrillic[..10], .. "[header]\r\nframe_tme = 80\r\n"u8, .. Cyrillic[10..]]);
        var finding = _bench.Findings(wrong, "--codepage", "1251").First(f => f["fixes"] is JsonArray { Count: 1 });
        var fix = _bench.Run("fix", wrong, "--force", "--codepage", "1251", "--fix", finding["id"]!.ToString());
        Assert.True(fix.ExitCode == ExitCodes.Success, fix.Error);
        Assert.Equal(Cyrillic[..10], File.ReadAllBytes(wrong)[..10]);
        Assert.Equal("ANSI (Windows-1251)", _bench.Run("read", wrong, "--codepage", "1251", "--json").Json["encoding"]!.ToString());
    }

    [Fact]
    public void A_file_whose_bytes_the_code_page_does_not_hold_is_not_changed()
    {
        // half of a character of two bytes: Japanese has nothing for it, and Western European has
        byte[] bytes = [.. "# "u8, 0x83, .. "\r\n[[frame]]\r\nfile = \"a.tga\"\r\n"u8];
        string path = _bench.Write("a.atx", bytes);
        string[] call = ["write", path, "--force", "--edits", """[{"start":3,"count":1,"lines":["file = \"b.tga\""]}]"""];
        var refused = _bench.Run([.. call, "--codepage", "932"]);
        Assert.Equal(ExitCodes.Failed, refused.ExitCode);
        Assert.Contains("--codepage", refused.Error);
        Assert.Equal(bytes, File.ReadAllBytes(path));
        Assert.Equal(ExitCodes.Success, _bench.Run([.. call, "--codepage", "1252"]).ExitCode);
        Assert.Equal(0x83, File.ReadAllBytes(path)[2]);
    }

    private CliRun CheckAlone(string path, params string[] more) =>
        Workbench.Cli(["check", path, "--json", "--max-chars", "10000000", "--settings", _bench.SettingsPath, .. more]);

    [Fact]
    public void The_samples_give_the_linters_findings()
    {
        string[] samples = Directory.GetFiles(Samples.File("atx"), "*.atx");
        Assert.Equal(4, samples.Length);
        foreach (string path in samples)
        {
            var run = CheckAlone(path);
            Assert.Equal(ExitCodes.Success, run.ExitCode);
            Assert.Equal(Direct(path), Listed(run.Json));
        }
        Assert.Empty(CheckAlone(Samples.File("atx", "hazard_strip.atx"), "--min-severity", "warning").Json["findings"]!.AsArray());
        Assert.Empty(CheckAlone(Samples.File("atx", "hazard_flicker.atx")).Json["findings"]!.AsArray());
        Assert.Empty(CheckAlone(Samples.File("atx", "lamp_panel.atx")).Json["findings"]!.AsArray());
        // what the broken sample says of itself
        string[] codes = [.. CheckAlone(Samples.File("atx", "broken_example.atx")).Json["findings"]!.AsArray().Select(f => f!["code"]!.ToString()).Distinct()];
        Assert.All((string[])["ATX004", "ATX005", "ATX006", "ATX010", "ATX011", "ATX020", "ATX021", "ATX022", "ATX023", "ATX026", "ATX027", "ATX030", "ATX037"], c => Assert.Contains(c, codes));
    }

    public static TheoryData<string, string> KnownFindings => new()
    {
        { "ATX001", "[header]\nframe_time = \n" },
        { "ATX002", "[header]\nframe_time = 80\n" },
        { "ATX003", "[[frame]]\nframe_time = 80\n" },
        { "ATX007", "header = 3\n[[frame]]\nfile = \"a.tga\"\n" },
        { "ATX007", "frame = [1, 2]\n" },
        { "ATX008", "[[frame]]\nfile = \"test.tga\"\n" },
        { "ATX024", "[other]\na = 1\n[[frame]]\nfile = \"a.tga\"\n" },
        { "ATX028", "[[frame]]\nfile = \"a.txt\"\n" },
        { "ATX031", "[header]\nanimation_mode = 2\n[[frame]]\nfile = \"a.tga\"\n" },
        { "ATX033", "[header]\nframe_time = 80\n[[frame]]\nfile = \"a.tga\"\nframe_time = 80\n" },
        { "ATX034", "[header]\nmaterial = \"metal\"\n[[frame]]\nfile = \"a.tga\"\nmaterial = \"metal\"\n" },
        { "ATX012", "[header]\nalpha_mask = \"m.tga\"\n[[frame]]\nfile = \"a.tga\"\n" },
        { "ATX036", "[header]\nformat = \"1555\"\nalpha_mask = \"m.tga\"\n[[frame]]\nfile = \"a.tga\"\n" },
        { "ATX017", "[detail]\ntexture = \"n.tga\"\n[[frame]]\nfile = \"a.tga\"\n" },
        { "ATX038", "[header]\nrandom_start = true\n[[frame]]\nfile = \"a.tga\"\n" },
        { "ATX039", "[render]\nfilter = \"default\"\n[[frame]]\nfile = \"a.tga\"\n" },
        { "ATX040", "[render]\nscroll_u = 1000\n[[frame]]\nfile = \"a.tga\"\n" },
        { "ATX041", "[render]\nscroll_u = inf\n[[frame]]\nfile = \"a.tga\"\n" },
        { "ATX042", "[render]\nwrap_u = \"clmp\"\n[[frame]]\nfile = \"a.tga\"\n" },
        { "ATX043", "[detail]\nscale = 4\n[[frame]]\nfile = \"a.tga\"\n" },
        { "ATX018", "[normal]\ntexture = \"n.tga\"\n[[frame]]\nfile = \"a.tga\"\n" },
        { "ATX019", "[glow]\ntexture = \"test.tga\"\n[[frame]]\nfile = \"a.tga\"\n" },
        { "ATX044", "[height]\nscale = 0.05\n[[frame]]\nfile = \"a.tga\"\n" },
        { "ATX045", "[render]\ncolor = \"#FF8000\"\n[[frame]]\nfile = \"a.tga\"\n" },
        { "ATX053", "[glow]\ntexture = \"g.tga\"\npulse_color = \"FF8000\"\n[[frame]]\nfile = \"a.tga\"\n" },
        { "ATX054", "[height]\ntexture = \"h.tga\"\nscale = 0.2\n[[frame]]\nfile = \"a.tga\"\n" },
        { "ATX055", "[specular]\n[[frame]]\nfile = \"a.tga\"\n" },
        { "ATX050", "[render]\nwrap_u = \"clamp\"\nscroll_u = 1\n[[frame]]\nfile = \"a.tga\"\n" },
        { "ATX052", "[render]\nscroll_u = 1\n[detail]\ntexture = \"n.tga\"\nscale = 1.5\n[[frame]]\nfile = \"a.tga\"\n" },
    };

    [Theory]
    [MemberData(nameof(KnownFindings))]
    public void The_modules_known_findings_are_reported(string code, string text)
    {
        string path = Texture(text);
        var run = CheckAlone(path);
        Assert.Equal(Direct(path), Listed(run.Json));
        Assert.Contains(run.Json["findings"]!.AsArray(), f => f!["code"]!.ToString() == code);
    }

    [Fact]
    public void Repairs_and_what_a_person_has_to_do_are_kept_apart()
    {
        var found = CheckAlone(Samples.File("atx", "broken_example.atx")).Json["findings"]!.AsArray();
        var time = found.First(f => f!["code"]!.ToString() == "ATX021")!;
        Assert.Equal("Set to 1", time["fixes"]![0]!["title"]!.ToString());
        Assert.Null(time["manual"]);
        var missing = found.First(f => f!["code"]!.ToString() == "ATX010")!;
        Assert.Null(missing["fixes"]);
        Assert.StartsWith("Locate the missing file: ", missing["manual"]![0]!.ToString());

        // offered where the window offers it: when there is another layout to convert
        var layout = CheckAlone(Texture("frame = [{ file = \"a.tga\" }, 3]\n"), "--codes", "ATX007").Json["findings"]![0]!;
        Assert.Equal("Convert to standard layout", layout["fixes"]![0]!["title"]!.ToString());
        Assert.Null(CheckAlone(Texture("header = 3\n[[frame]]\nfile = \"a.tga\"\n"), "--codes", "ATX007").Json["findings"]![0]!["fixes"]);
        var none = CheckAlone(Texture("[header]\nframe_time = 80\n"), "--codes", "ATX002").Json["findings"]![0]!;
        Assert.Null(none["fixes"]);
        Assert.Single(none["manual"]!.AsArray());
    }

    [Fact]
    public void Images_are_found_in_the_packfile_of_the_entry()
    {
        const string text = "[[frame]]\nfile = \"wrong_size_32.tga\"\n";
        string alone = Texture(text);
        var run = CheckAlone(alone);
        Assert.Contains(run.Json["findings"]!.AsArray(), f => f!["code"]!.ToString() == "ATX010");
        Assert.Contains("no game folder", Assert.Single(run.Json["notes"]!.AsArray())!.ToString());
        string pack = _bench.Packfile("mod.vpp", ("test.atx", Encoding.UTF8.GetBytes(text)), ("wrong_size_32.tga", Samples.Read("atx", "wrong_size_32.tga")));
        var entry = CheckAlone(pack, "--entry", "test.atx");
        Assert.Empty(entry.Json["findings"]!.AsArray());
        Assert.Null(entry.Json["notes"]);
        var frame = _bench.Run("inspect", pack, "--entry", "test.atx", "--detail", "full", "--json").Json["details"]!["frameList"]![0]!;
        Assert.Equal("mod.vpp", frame["foundIn"]!.ToString());
        Assert.Equal(32, frame["width"]!.GetValue<int>());
    }

    [Fact]
    public void Inspect_shows_as_much_as_asked()
    {
        string path = Samples.File("atx", "hazard_strip.atx");
        JsonObject Details(string detail) => _bench.Run("inspect", path, "--detail", detail, "--json").Json["details"]!.AsObject();

        var brief = Details("brief");
        Assert.Equal(8, brief["frames"]!.GetValue<int>());
        Assert.True(brief["cycleMs"]!.GetValue<long>() > 0);
        Assert.Null(brief["references"]);
        var normal = Details("normal");
        Assert.Contains("hazard_strip_07.tga", normal["references"]!.AsArray().Select(r => r!.ToString()));
        Assert.Null(normal["frameList"]);
        var full = Details("full");
        Assert.Equal(8, full["frameList"]!.AsArray().Count);
        Assert.All(full["frameList"]!.AsArray(), f => Assert.Equal(64, f!["width"]!.GetValue<int>()));
        // a file the game cannot read still says what it is
        var broken = _bench.Run("inspect", Texture("[header\n"), "--json").Json["details"]!;
        Assert.Equal("LF", broken["newLine"]!.ToString());
        Assert.NotEmpty(broken["error"]!.ToString());
    }

    [Fact]
    public void Inspect_shows_the_render_and_detail_settings_a_file_has()
    {
        string path = Samples.File("atx", "hazard_flicker.atx");
        JsonObject Details(string file, string detail = "normal") => _bench.Run("inspect", file, "--detail", detail, "--json").Json["details"]!.AsObject();

        var brief = Details(path, "brief");
        Assert.Equal(("Random", 360), (brief["animationMode"]!.ToString(), brief["allFramesMs"]!.GetValue<int>()));
        Assert.Null(brief["cycleMs"]);
        var normal = Details(path);
        Assert.True(normal["randomStart"]!.GetValue<bool>());
        Assert.Equal("""{"wrapU":"repeat","wrapV":"repeat","filter":"nearest","scrollU":0.25,"scrollV":0,"selfIllumination":0.5,"alphaTest":0.5,"color":"FFFFFF"}""", normal["render"]!.ToJsonString());
        Assert.Equal("""{"enabled":true,"texture":"hazard_strip_mask.tga","scale":4,"strength":0.5}""", normal["detail"]!.ToJsonString());
        Assert.Equal(64, Details(path, "full")["detail"]!["image"]!["width"]!.GetValue<int>());

        var dropped = Details(Texture("[detail]\ntexture = \"x.atx\"\n[[frame]]\nfile = \"a.tga\"\n"));
        Assert.Equal("""{"enabled":true,"ignored":true}""", dropped["detail"]!.ToJsonString());
        Assert.Equal(["a.tga"], dropped["references"]!.AsArray().Select(r => r!.ToString()));
        Assert.Equal(["a.tga", "n.tga"], Details(Texture("[detail]\ntexture = \"n.tga\"\n[[frame]]\nfile = \"a.tga\"\n"))["references"]!.AsArray().Select(r => r!.ToString()));

        // a file without them looks as it always has
        var older = Details(Samples.File("atx", "hazard_strip.atx"));
        Assert.All((string[])["randomStart", "render", "normal", "glow", "specular", "height", "detail", "allFramesMs"], k => Assert.False(older.ContainsKey(k)));
    }

    [Fact]
    public void Inspect_shows_the_maps_a_file_has()
    {
        JsonObject Details(string file, string detail = "normal") => _bench.Run("inspect", file, "--detail", detail, "--json").Json["details"]!.AsObject();

        var lamp = Details(Samples.File("atx", "lamp_panel.atx"));
        Assert.Equal("DCE6FF", lamp["render"]!["color"]!.ToString());
        Assert.Equal("""{"enabled":true,"texture":"lamp_panel_n.tga","strength":1.2}""", lamp["normal"]!.ToJsonString());
        Assert.Equal("""{"enabled":true,"texture":"lamp_panel_g.tga","strength":1,"color":"FF7A1E","pulseSpeed":0.5,"pulseColor":"401004"}""", lamp["glow"]!.ToJsonString());
        Assert.Equal("""{"enabled":true,"texture":"lamp_panel_s.tga","strength":0.6,"gloss":32}""", lamp["specular"]!.ToJsonString());
        Assert.Equal("""{"enabled":true,"texture":"lamp_panel_h.tga","scale":0.03}""", lamp["height"]!.ToJsonString());
        Assert.Equal(["lamp_panel_c.tga", "lamp_panel_n.tga", "lamp_panel_g.tga", "lamp_panel_s.tga", "lamp_panel_h.tga"], lamp["references"]!.AsArray().Select(r => r!.ToString()));
        var full = Details(Samples.File("atx", "lamp_panel.atx"), "full");
        Assert.All((string[])["normal", "glow", "specular", "height"], s => Assert.True(full[s]!["image"]!["width"]!.GetValue<int>() > 0));

        // highlights need no image, and the others are nothing without one
        var even = Details(Texture("[normal]\nenabled = false\n[glow]\nstrength = 2\n[specular]\n[[frame]]\nfile = \"a.tga\"\n"));
        Assert.Equal("""{"enabled":false}""", even["normal"]!.ToJsonString());
        Assert.Equal("""{"enabled":true,"ignored":true}""", even["glow"]!.ToJsonString());
        Assert.Equal("""{"enabled":true,"strength":1,"gloss":20}""", even["specular"]!.ToJsonString());
    }

    [Fact]
    public void The_new_sections_can_be_written_and_repaired()
    {
        string path = Texture("[[frame]]\r\nfile = \"a.tga\"\r\n");
        var written = _bench.Run("write", path, "--force", "--edits", """[{"start":1,"count":0,"lines":["[render]","scroll_u = 500","glow = 1","","[detail]","texture = \"n.tga\"","enabled = true",""]}]""");
        Assert.True(written.ExitCode == ExitCodes.Success, written.Error);
        foreach (string code in (string[])["ATX040", "ATX039"])
        {
            var finding = _bench.Findings(path).Single(f => f["code"]!.ToString() == code);
            var fix = _bench.Run("fix", path, "--force", "--fix", finding["id"]!.ToString());
            Assert.True(fix.ExitCode == ExitCodes.Success, fix.Error);
        }
        Assert.Equal("[render]\r\nscroll_u = 100\r\nglow = 1\r\n\r\n[detail]\r\ntexture = \"n.tga\"\r\n\r\n[[frame]]\r\nfile = \"a.tga\"\r\n", File.ReadAllText(path));
    }

    [Fact]
    public void A_hostile_file_ends_in_findings_or_a_clean_error()
    {
        byte[] sample = Samples.Read("atx", "hazard_strip.atx");
        byte[][] hostile =
        [
            [],
            [0],
            [0xFF, 0xFE, 0x00],
            [0xFF, 0xFE, 0x00, 0xD8, 0x41, 0x00],
            sample[..(sample.Length / 2)],
            [.. Enumerable.Range(0, 5000).Select(i => (byte)(i * 73))],
            Encoding.ASCII.GetBytes("a = " + new string('[', 100_000)),
            Encoding.ASCII.GetBytes("[[frame]]\nfile = \"..\\\\..\\\\con\\u0000|.tga\"\n"),
            Encoding.ASCII.GetBytes("[header]\n\"\\u001b[31m\" = 1\n"),
        ];
        foreach (byte[] bytes in hostile)
        {
            string path = _bench.Write("test.atx", bytes);
            foreach (string command in (string[])["check", "inspect", "read"])
            {
                var run = _bench.Run(command, path);
                Assert.True(run.ExitCode == ExitCodes.Success, $"{command}: {run.Error}");
                Assert.DoesNotContain("   at ", run.Output + run.Error);
                Assert.DoesNotContain(CommonRules.CheckFailed, run.Output);
                Assert.DoesNotContain('\x1b', run.Output);
                Assert.NotEmpty(_bench.Run(command, path, "--json").Json);
            }
        }
        using (var file = File.Create(_bench.File("test.atx"))) file.SetLength(AtxTextFiles.MaxFileBytes + 1);
        Assert.Contains("too large", _bench.Run("read", _bench.File("test.atx")).Error);
        Assert.Equal(CommonRules.Unreadable, _bench.Run("check", _bench.File("test.atx"), "--json").Json["findings"]![0]!["code"]!.ToString());
    }

    [Fact]
    public void Output_is_the_same_under_english_and_german()
    {
        string path = Samples.File("atx", "broken_example.atx");
        string[][] calls = [["check", path], ["check", path, "--json"], ["inspect", path, "--detail", "full"], ["read", path], ["rules", "ATX"],
            ["inspect", Samples.File("atx", "hazard_flicker.atx"), "--json"], ["schema", "atx"], ["schema", "atx", "--json"]];
        var before = CultureInfo.CurrentCulture;
        try
        {
            foreach (string[] call in calls)
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
                var english = _bench.Run(call);
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
                Assert.Equal(english, _bench.Run(call));
                Assert.Equal(ExitCodes.Success, english.ExitCode);
            }
        }
        finally { CultureInfo.CurrentCulture = before; }
    }

    [Fact]
    public void Every_rule_is_explained()
    {
        var rules = Workbench.Cli(["rules", "ATX", "--json"]).Json["rules"]!.AsArray();
        Assert.Equal(AtxRules.All.Select(r => r.Code), rules.Select(r => r!["code"]!.ToString()));
        Assert.All(rules, r => Assert.NotEmpty(r!["help"]!.ToString()));
    }
}
