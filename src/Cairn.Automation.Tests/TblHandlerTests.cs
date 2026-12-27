using System.Globalization;
using System.Text;
using Cairn.Assets;
using Cairn.Tbl.Index;
using Cairn.Tbl.Linting;
using Cairn.Tbl.Model;
using Cairn.Tbl.Schema;
using Cairn.Tbl.Text;

namespace Cairn.Automation.Tests;

/// <summary>Tables through the program, compared with the module's own linter.</summary>
public sealed class TblHandlerTests : IDisposable
{
    private const string Ammo = "#Ammo\r\n$Name: \"rivets\"\r\n$HUD Icon Filename: \"icon.tga\"\r\n#End\r\n";

    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    private string Table(string name, string text) => _bench.Write(name, Encoding.Latin1.GetBytes(text));

    private static string Weapon(string more = "") =>
        "#Primary Weapons\r\n$Name: \"w\"\r\n$V3D Filename: \"\"\r\n$Flags: ()\r\n$Damage Type: \"bullet\"\r\n$Ammo Type: \"rivets\"\r\n" + more + "#End\r\n";

    /// <summary>What the module says about a loose table when it has only the table's folder and <paramref name="search"/> to look in.</summary>
    private static List<string> Direct(string path, params string[] search)
    {
        var file = TblTextFiles.Decode(File.ReadAllBytes(path));
        var schema = TblSchemaSet.Default.Find(Path.GetFileName(path));
        var table = TblDocument.Parse(file.Text, schema);
        var resolver = new AssetResolver(new AssetResolverOptions { SearchFolders = search });
        var index = TblIndex.Build(resolver);
        if (index.Sources.Count > 0) index.Update(TblSource.ForPath(path), table);
        var context = TblLintContext.ForResolver(resolver.WithDocumentFolder(Path.GetDirectoryName(path)), index) with { Encoding = file.Encoding, NewLine = file.LineEnding.ToText() };
        // nowhere to look means nothing is looked up
        if (search.Length == 0) context = context with { FileExists = null };
        if (index.Sources.Count == 0) context = context with { Index = null };
        return Listed(TblLinter.Lint(table, schema, context), table);
    }

    private static List<string> Listed(IEnumerable<TblDiagnostic> found, TblDocument table) =>
        [.. found.Select(d => $"{d.Code} {Severities.From(d.Severity).ToText()} {table.Lines.PositionOf(d.Span.Start)} {d.Message}").Order(StringComparer.Ordinal)];

    private static List<string> Listed(JsonObject json) =>
        [.. json["findings"]!.AsArray().Select(f => $"{f!["code"]} {f["severity"]} ({f["location"]!["line"]}, {f["location"]!["column"]}) {f["message"]}").Order(StringComparer.Ordinal)];

    /// <summary>Checks a table with no game folder at all.</summary>
    private CliRun CheckAlone(string path, params string[] more) =>
        Workbench.Cli(["check", path, "--json", "--max-chars", "10000000", "--settings", _bench.SettingsPath, .. more]);

    [Fact]
    public void The_samples_give_the_linters_findings()
    {
        foreach (string path in Directory.GetFiles(Samples.File("tbl"), "*.tbl"))
        {
            var alone = CheckAlone(path);
            Assert.Equal(Direct(path), Listed(alone.Json));
            string[] search = [Samples.File("tbl"), Samples.File("atx"), Samples.File("rfa")];
            var found = CheckAlone(path, [.. search.SelectMany(s => (string[])["--search", s])]);
            Assert.Equal(Direct(path, search), Listed(found.Json));
        }
    }

    public static TheoryData<string, string, string> KnownFindings => new()
    {
        { "TBL001", "ammo.tbl", "#Ammo\r\n$Name: \"a\r\n\r\n#End\r\n" },
        { "TBL002", "ammo.tbl", Ammo + "/* open" },
        { "TBL003", "weapons.tbl", Weapon("$Impact Vclips: (\"a\"\r\n") },
        { "TBL005", "ammo.tbl", "#Ammo\r\n$Name: \"a\"\r\n$HUD Icon Filename: \"x.tga\"\r\n#Ammo End\r\n" },
        { "TBL009", "ammo.tbl", "#Ammo\n// x\n$Name: \"a\"\r$HUD Icon Filename: \"x.tga\"\r\n#End\n" },
        { "TBL010", "ammo.tbl", "\u00EF\u00BB\u00BF" + Ammo },
        { "TBL103", "ammo.tbl", "#Ammo\r\n$Name: \"a\"\r\n$HUD Icon Filenam: \"x.tga\"\r\n#End\r\n" },
        { "TBL108", "weapons.tbl", Weapon("$Glow: true\r\n+Inner Radius: 1.0\r\n+Outer Radius: 2.0\r\n") },
        { "TBL115", "ammo.tbl", $"#Ammo\r\n$Name: \"a\"\r\n$HUD Icon Filename: \"{new string('a', 300)}.tga\"\r\n#End\r\n" },
        { "TBL120", "af_client.tbl", "#start\r\n$Sniper Rifle Scope Color: FF0000\r\n#End\r\n" },
    };

    [Theory]
    [MemberData(nameof(KnownFindings))]
    public void The_modules_known_findings_are_reported(string code, string name, string text)
    {
        string path = Table(name, text);
        var run = CheckAlone(path);
        Assert.Equal(ExitCodes.Success, run.ExitCode);
        Assert.Equal(Direct(path), Listed(run.Json));
        Assert.Contains(run.Json["findings"]!.AsArray(), f => f!["code"]!.ToString() == code);
        // the same text as an entry of a packfile, where the packfile itself is somewhere to look
        string pack = _bench.Packfile("mod.vpp", (name, File.ReadAllBytes(path)));
        var entry = CheckAlone(pack, "--entry", name);
        Assert.Contains(entry.Json["findings"]!.AsArray(), f => f!["code"]!.ToString() == code);
        Assert.Equal(run.Json["sha256"]!.ToString(), entry.Json["sha256"]!.ToString());
    }

    [Fact]
    public void Repairs_are_listed_with_their_finding()
    {
        var mark = CheckAlone(Table("ammo.tbl", "\u00EF\u00BB\u00BF" + Ammo), "--codes", "TBL010").Json["findings"]![0]!;
        Assert.Equal("TBL010@ammo.tbl:1:1/0", mark["fixes"]![0]!["id"]!.ToString());
        Assert.Equal(TblQuickFixes.SaveWithoutBomTitle, mark["fixes"]![0]!["title"]!.ToString());
        Assert.Equal("TBL010@ammo.tbl:1:1", mark["id"]!.ToString());
        Assert.Contains("byte-order mark", mark["help"]!.ToString());
    }

    [Fact]
    public void Names_are_looked_up_in_the_games_tables()
    {
        _bench.Packfile("game/tables.vpp", ("ammo.tbl", Encoding.Latin1.GetBytes(Ammo)), ("icon.tga", Samples.Read("atx", "wrong_size_32.tga")));
        string good = Table("weapons.tbl", Weapon());
        Assert.DoesNotContain(_bench.Run("check", good, "--json").Json["findings"]!.AsArray(), f => f!["code"]!.ToString() == "TBL202");
        string bad = Table("other/weapons.tbl", Weapon().Replace("rivets", "rivetz", StringComparison.Ordinal));
        var finding = Assert.Single(_bench.Run("check", bad, "--codes", "TBL202", "--json").Json["findings"]!.AsArray())!;
        Assert.Equal("warning", finding["severity"]!.ToString());
        Assert.Contains("rivets", finding["message"]!.ToString());
        Assert.Equal(6, finding["location"]!["line"]!.GetValue<int>());

        // an entry of a packfile is checked against the same tables
        string pack = _bench.Packfile("mod.vpp", ("weapons.tbl", File.ReadAllBytes(bad)));
        Assert.Single(_bench.Run("check", pack, "--entry", "weapons.tbl", "--codes", "TBL202", "--json").Json["findings"]!.AsArray());
        // and so is a table that itself replaces the one it was looked up in
        var ammo = _bench.Run("check", Table("ammo.tbl", Ammo.Replace("icon.tga", "icom.tga", StringComparison.Ordinal)), "--json").Json;
        Assert.Contains(ammo["findings"]!.AsArray(), f => f!["code"]!.ToString() == "TBL201");
        Assert.Null(ammo["notes"]);
    }

    [Fact]
    public void What_the_games_own_table_leaves_open_is_information()
    {
        byte[] stock = Encoding.Latin1.GetBytes(Weapon());
        _bench.Packfile("game/tables.vpp", ("weapons.tbl", stock), ("ammo.tbl", Encoding.Latin1.GetBytes(Ammo.Replace("rivets", "cells", StringComparison.Ordinal))));
        var finding = Assert.Single(_bench.Run("check", _bench.Write("weapons.tbl", stock), "--codes", "TBL202", "--json").Json["findings"]!.AsArray())!;
        Assert.Equal("info", finding["severity"]!.ToString());
    }

    [Fact]
    public void The_index_is_built_once_and_only_for_tables()
    {
        _bench.Packfile("game/tables.vpp", ("ammo.tbl", Encoding.Latin1.GetBytes(Ammo)));
        var session = new Session(new SessionOptions { SettingsPath = _bench.SettingsPath, GameDirectory = _bench.File("game") });
        var handler = new TblHandler();
        handler.Inspect(FileInput.FromDisk(Table("weapons.tbl", Weapon())), session, DetailLevel.Full);
        Assert.False(session.AreTablesBuilt);
        var first = handler.Check(FileInput.FromDisk(_bench.File("weapons.tbl")), session);
        var index = session.Tables;
        int sources = index.Sources.Count;
        var again = handler.Check(FileInput.FromDisk(_bench.File("weapons.tbl")), session);
        Assert.Same(index, session.Tables);
        // a checked table does not stay in the index, where it would change what the next one sees
        Assert.Equal(sources, index.Sources.Count);
        Assert.Equal(first.Select(f => f.Message), again.Select(f => f.Message));
    }

    [Fact]
    public void Without_a_game_folder_a_packed_table_gives_what_a_loose_one_gives()
    {
        string text = Weapon("$HUD Icon Filename: \"missing.tga\"\r\n");
        var loose = CheckAlone(Table("weapons.tbl", text));
        string pack = _bench.Packfile("mod.vpp", ("weapons.tbl", Encoding.Latin1.GetBytes(text)));
        var packed = CheckAlone(pack, "--entry", "weapons.tbl");
        Assert.Equal(Listed(loose.Json), Listed(packed.Json));
        Assert.DoesNotContain(packed.Json["findings"]!.AsArray(), f => f!["code"]!.ToString() == "TBL201");
        foreach (var run in (CliRun[])[loose, packed, CheckAlone(pack, "--recursive")])
            Assert.Contains(run.Json["notes"]!.AsArray(), n => n!.ToString().StartsWith("Tables:", StringComparison.Ordinal) && n.ToString().Contains("no game folder", StringComparison.Ordinal));
        // with the game known it is reported, and a file of the packfile itself is not
        _bench.Packfile("game/tables.vpp", ("ammo.tbl", Encoding.Latin1.GetBytes(Ammo)));
        Assert.Single(_bench.Run("check", pack, "--entry", "weapons.tbl", "--codes", "TBL201", "--json").Json["findings"]!.AsArray());
        string whole = _bench.Packfile("whole.vpp", ("weapons.tbl", Encoding.Latin1.GetBytes(text)), ("missing.tga", Samples.Read("atx", "wrong_size_32.tga")));
        Assert.Empty(_bench.Run("check", whole, "--entry", "weapons.tbl", "--codes", "TBL201", "--json").Json["findings"]!.AsArray());
    }

    [Fact]
    public void What_was_not_checked_is_said()
    {
        string path = Table("weapons.tbl", Weapon());
        var alone = CheckAlone(path);
        Assert.Contains("no game folder", Assert.Single(alone.Json["notes"]!.AsArray())!.ToString());
        Assert.DoesNotContain(alone.Json["findings"]!.AsArray(), f => f!["code"]!.ToString() is "TBL201" or "TBL202");
        Assert.Contains("hold no tables", Assert.Single(_bench.Run("check", path, "--json").Json["notes"]!.AsArray())!.ToString());
        Assert.Contains("Note: Tables:", _bench.Run("check", path).Output);

        var unknown = _bench.Run("check", Table("mystery.tbl", "$Name: \"a\"\r\n"), "--json").Json;
        Assert.Contains(unknown["notes"]!.AsArray(), n => n!.ToString().Contains("'mystery.tbl' is not a table", StringComparison.Ordinal));
        // once for all the tables of a folder
        Table("ammo.tbl", Ammo);
        var folder = Workbench.Cli(["check", _bench.Folder, "--json", "--settings", _bench.SettingsPath]).Json["notes"]!.AsArray().Select(n => n!.ToString()).ToList();
        Assert.Single(folder, n => n.StartsWith("Tables:", StringComparison.Ordinal));
    }

    [Fact]
    public void Inspect_shows_as_much_as_asked()
    {
        string path = Samples.File("tbl", "weapons.tbl");
        var table = TblDocument.Parse(TblTextFiles.Decode(File.ReadAllBytes(path)).Text, TblSchemaSet.Default.Find("weapons.tbl"));
        JsonObject Details(string detail) => _bench.Run("inspect", path, "--detail", detail, "--json").Json["details"]!.AsObject();

        var brief = Details("brief");
        Assert.Equal("weapons.tbl", brief["schema"]!.ToString());
        Assert.Equal(table.Entries.Count(), brief["entries"]!.GetValue<int>());
        Assert.Equal(table.Lines.LineCount, brief["lines"]!.GetValue<int>());
        Assert.Null(brief["sectionList"]);
        var normal = Details("normal");
        Assert.Equal(table.Sections.Length, normal["sectionList"]!.AsArray().Count);
        Assert.Contains(normal["sectionList"]!.AsArray(), s => s!["name"]?.ToString() == "#Primary Weapons");
        Assert.Null(normal["references"]);
        var full = Details("full");
        Assert.Equal(table.Entries.Select(e => e.Name), full["entryList"]!.AsArray().Select(e => e!["name"]!.ToString()));
        Assert.Contains("hazard_strip_00.tga", full["references"]!.AsArray().Select(r => r!.ToString()));
    }

    [Fact]
    public void A_hostile_table_ends_in_findings_or_a_clean_error()
    {
        byte[] sample = Samples.Read("tbl", "weapons.tbl");
        byte[][] hostile =
        [
            [],
            [0],
            [0xEF, 0xBB, 0xBF],
            [0xEF, 0xBB, 0xBF, 0xFF, 0x00],
            sample[..(sample.Length / 2)],
            [.. Enumerable.Range(0, 5000).Select(i => (byte)(i * 73))],
            Encoding.ASCII.GetBytes("#Primary Weapons\r\n$Flags: " + new string('(', 100_000)),
            Encoding.ASCII.GetBytes("$Name: \"\x1b[31mred\"\r\n"),
        ];
        foreach (byte[] bytes in hostile)
        {
            string path = _bench.Write("weapons.tbl", bytes);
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
    }

    [Fact]
    public void A_table_too_large_for_the_editor_is_refused()
    {
        string path = _bench.File("weapons.tbl");
        using (var file = File.Create(path)) file.SetLength(TblTextFiles.MaxFileBytes + 1);
        Assert.Contains("too large", _bench.Run("inspect", path).Error);
        Assert.Contains("too large", _bench.Run("read", path).Error);
        Assert.Equal(CommonRules.Unreadable, _bench.Run("check", path, "--json").Json["findings"]![0]!["code"]!.ToString());
    }

    [Fact]
    public void Output_is_the_same_under_english_and_german()
    {
        string path = Table("weapons.tbl", Weapon("$Mass: 1.5.5\r\n$Damage: 99999999999\r\n"));
        string[][] calls = [["check", path], ["check", path, "--json"], ["inspect", path, "--detail", "full"], ["read", path], ["schema", "weapons.tbl"], ["schema", "weapons.tbl", "--json"], ["rules", "TBL"]];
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
        var rules = Workbench.Cli(["rules", "TBL", "--json"]).Json["rules"]!.AsArray();
        Assert.Equal(TblRules.All.Select(r => r.Code).Order(StringComparer.Ordinal), rules.Select(r => r!["code"]!.ToString()));
        Assert.All(rules, r => Assert.False(string.IsNullOrWhiteSpace(r!["help"]?.ToString()), r!["code"]!.ToString()));
    }

    /// <summary>The game's own tables, when configured (<see cref="LocalPaths.StockTables"/>), in a packfile of a temporary game folder.</summary>
    [Fact]
    public void The_games_own_tables_have_no_errors_or_warnings()
    {
        if (LocalPaths.StockTables is not { } folder) return;
        string pack = _bench.Packfile("game/tables.vpp", [.. Directory.GetFiles(folder, "*.tbl").Order(StringComparer.OrdinalIgnoreCase).Select(p => (Path.GetFileName(p), File.ReadAllBytes(p)))]);
        // what they name but do not define is information: they are the game's own
        var run = _bench.Run("check", pack, "--recursive", "--json", "--min-severity", "warning", "--codes", string.Join(',', TblRules.All.Select(r => r.Code)));
        Assert.Equal(ExitCodes.Success, run.ExitCode);
        Assert.Equal(1 + Directory.GetFiles(folder, "*.tbl").Length, run.Json["files"]!.GetValue<int>());
        Assert.True(run.Json["findings"]!.AsArray().Count == 0, run.Output);
    }
}
