using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit.Abstractions;

namespace Cairn.Automation.Tests;

/// <summary>The repairs of tables and animated textures through the program.</summary>
public sealed class FixCommandTests(ITestOutputHelper output) : IDisposable
{
    private const string Ammo = "#Ammo\r\n$Name: \"rivets\"\r\n$HUD Icon Filename: \"\"\r\n#End\r\n";

    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    private static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));

    private string Table(string text, string name = "ammo.tbl") => _bench.Write(name, Encoding.Latin1.GetBytes(text));

    private CliRun Fix(string path, params string[] more) => _bench.Run(["fix", path, "--if-hash", Hash(path), "--json", "--max-chars", "10000000", .. more]);

    private List<JsonNode> Findings(string path, HandlerRegistry? handlers = null) =>
        [.. _bench.Run(handlers, "check", path, "--json", "--max-chars", "10000000").Json["findings"]!.AsArray().Select(f => f!)];

    private static readonly string Sample = Encoding.Latin1.GetString(Samples.Read("tbl", "weapons.tbl"));

    private static string Weapon(string more, string flags = "()") =>
        $"#Primary Weapons\r\n$Name: \"w\"\r\n$V3D Filename: \"\"\r\n$Flags: {flags}\r\n$Damage Type: \"bullet\"\r\n{more}#End\r\n";

    /// <summary>A case of each repair the table linter has: the finding, how the repair's title starts, the table.</summary>
    public static TheoryData<string, string, string, string> TableCases => new()
    {
        { "TBL001", "Add the closing quote", "ammo.tbl", Ammo.Replace("rivets\"", "rivets", StringComparison.Ordinal) },
        { "TBL004", "Remove the bracket", "ammo.tbl", Ammo.Replace("$HUD", ")\r\n$HUD", StringComparison.Ordinal) },
        { "TBL005", "Add #End", "ammo.tbl", Ammo.Replace("#End\r\n", "", StringComparison.Ordinal) },
        { "TBL006", "Remove #End", "ammo.tbl", Ammo + "#End\r\n" },
        { "TBL007", "Add the colon", "ammo.tbl", Ammo.Replace("$Name:", "$Name", StringComparison.Ordinal) },
        { "TBL008", "Replace with a space", "ammo.tbl", Ammo.Replace("$Name: ", "$Name:\u00A0", StringComparison.Ordinal) },
        { "TBL008", "Comment it out", "ammo.tbl", Ammo.Replace("#Ammo\r\n", "#Ammo\r\nstray words\r\n", StringComparison.Ordinal) },
        { "TBL009", "Convert line endings to CRLF", "ammo.tbl", Ammo.Replace("#Ammo\r\n", "#Ammo\n// x\n", StringComparison.Ordinal) },
        { "TBL010", "Save without byte-order mark", "ammo.tbl", "\u00EF\u00BB\u00BF" + Ammo },
        { "TBL010", "Save without byte-order mark", "ammo.tbl", "\u00EF\u00BB\u00BF// \u00E9\r\n" + Ammo },
        { "TBL101", "Change to #Ammo", "ammo.tbl", Ammo.Replace("#Ammo", "#Amo", StringComparison.Ordinal) },
        { "TBL103", "Change to $HUD Icon Filename:", "ammo.tbl", Ammo.Replace("Filename:", "Filenam:", StringComparison.Ordinal) },
        { "TBL107", "Change to \"metal\"", "foley.tbl", "#Entity Sounds\r\n$Name: \"a\"\r\n$Material: \"metl\"\r\n$Sound: \"\"\r\n#End\r\n" },
        { "TBL108", "Insert +Inner Radius:", "weapons.tbl", Sample.Replace("    +Inner Radius:       0.5\r\n", "", StringComparison.Ordinal) },
        { "TBL111", "Add a value", "weapons.tbl", Weapon("$Mass:\r\n") },
        { "TBL117", "Remove $Cycle Position:", "weapons.tbl", Weapon("", flags: "(\"autoaim\")\r\n$Cycle Position: 3") },
        { "TBL118", "Remove +radius:", "clutter.tbl", "#Clutter\r\n$Class Name: \"a\"\r\n$V3D Filename: \"\"\r\n$Material: \"metal\"\r\n$Life: 1.0\r\n$Flags: ()\r\n$Use: \"none\"\r\n+radius: 1\r\n#End\r\n" },
        { "TBL120", "Change to #Start", "af_client.tbl", "#start\r\n$Sniper Rifle Scope Color: FF0000FF\r\n#End\r\n" },
        { "TBL120", "Change to $Sniper Rifle Scope Color:", "af_client.tbl", "#Start\r\n$sniper rifle scope color: FF0000FF\r\n#End\r\n" },
        { "TBL202", "Change to \"rivets\"", "weapons.tbl", Weapon("$Ammo Type: \"rivetz\"\r\n") },
    };

    [Theory]
    [MemberData(nameof(TableCases))]
    public void Each_repair_of_a_table_removes_its_finding(string code, string title, string name, string text)
    {
        if (code == "TBL202") _bench.Packfile("game/tables.vpp", ("ammo.tbl", Encoding.Latin1.GetBytes(Ammo)));
        string path = Table(text, name);
        var finding = Assert.Single(Findings(path), f => f["code"]!.ToString() == code && f["fixes"] is JsonArray { Count: 1 } fixes && fixes[0]!["title"]!.ToString().StartsWith(title, StringComparison.Ordinal));
        string id = finding["fixes"]![0]!["id"]!.ToString();
        Assert.Equal(finding["id"] + "/0", id);
        byte[] before = File.ReadAllBytes(path);

        // the finding's own id and its code do the same
        var results = new List<byte[]>();
        foreach (string[] choice in (string[][])[["--fix", id], ["--fix", finding["id"]!.ToString()], ["--codes", code.ToLowerInvariant()]])
        {
            File.WriteAllBytes(path, before);
            var run = Fix(path, choice);
            Assert.True(run.ExitCode == ExitCodes.Success, run.Output);
            Assert.Equal(id, Assert.Single(run.Json["applied"]!.AsArray())!["id"]!.ToString());
            Assert.Empty(run.Json["notApplied"]!.AsArray());
            Assert.DoesNotContain(run.Json["added"]!.AsArray(), f => f!["severity"]!.ToString() == "error");
            Assert.Contains(run.Json["removed"]!.AsArray(), f => f!["code"]!.ToString() == code);
            Assert.Equal(before, File.ReadAllBytes(run.Json["backup"]!.ToString()));
            Assert.Equal(Hash(path), run.Json["sha256"]!.ToString());
            Assert.DoesNotContain(Findings(path), f => f["code"]!.ToString() == code);
            results.Add(File.ReadAllBytes(path));
        }
        Assert.Equal(results[0], results[1]);
        Assert.Equal(results[0], results[2]);
    }

    /// <summary>Every text of the modules' test cases, as the kind of file it is.</summary>
    private static IEnumerable<(string Name, byte[] Data)> ModuleTexts()
    {
        static IEnumerable<string> Strings(Assembly assembly) => assembly.GetTypes().SelectMany(t => t.GetMethods()).SelectMany(m => m.GetCustomAttributes<InlineDataAttribute>().SelectMany(a => a.GetData(m)))
            .SelectMany(row => row.OfType<string>()).Distinct(StringComparer.Ordinal);
        var tables = Strings(typeof(Cairn.Tbl.Tests.LintTests).Assembly).Where(s => s.Contains('$') || s.Contains('#')).ToList();
        foreach (string text in tables)
        {
            byte[] data = TableBytes(text);
            // the cases are written for a table of the tests' own; as these they still have everything that is no table's own
            foreach (string name in (string[])["items.tbl", "mystery.tbl"]) yield return (name, data);
            yield return ("weapons.tbl", TableBytes(Weapon(text)));
        }
        foreach (string text in Strings(typeof(Cairn.Atx.Tests.LinterTests).Assembly).Where(s => s.Contains("[[frame]]", StringComparison.Ordinal) || s.Contains("[header]", StringComparison.Ordinal) || s.Contains("frame = ", StringComparison.Ordinal)))
            yield return ("a.atx", Encoding.UTF8.GetBytes(text));
        foreach (object[] row in TblHandlerTests.KnownFindings) yield return ((string)row[1], Encoding.Latin1.GetBytes((string)row[2]));
        yield return ("weapons.tbl", Samples.Read("tbl", "weapons.tbl"));
        yield return ("a.atx", Samples.Read("atx", "hazard_strip.atx"));
        yield return ("a.atx", Samples.Read("atx", "broken_example.atx"));

        static byte[] TableBytes(string text) => (text.Any(c => c > 0xFF) ? Encoding.UTF8 : Encoding.Latin1).GetBytes(text);
    }

    [Fact]
    public void Every_missing_field_of_an_entry_is_put_in_at_once()
    {
        string path = Table(Weapon("$Mass 1.0\r\n") + "#Secondary Weapons\r\n#End\r\n", "weapons.tbl");
        int missing = Findings(path).Count(f => f["code"]!.ToString() == "TBL108");
        Assert.True(missing > 10);
        var run = Fix(path, "--codes", "TBL007,TBL108");
        Assert.True(run.ExitCode == ExitCodes.Success, run.Output);
        // one is no longer missing once it has its colon, or the other way round
        Assert.Equal(missing + 1, run.Json["applied"]!.AsArray().Count + run.Json["notApplied"]!.AsArray().Count);
        Assert.DoesNotContain(Findings(path), f => f["code"]!.ToString() is "TBL007" or "TBL108");
        Assert.Single(_bench.BackupFiles);
    }

    [Fact]
    public void Every_repair_in_the_modules_test_cases_works_or_is_refused()
    {
        foreach (string image in Directory.GetFiles(Samples.File("atx")).Where(p => Path.GetExtension(p) != ".atx")) _bench.Write(Path.GetFileName(image), File.ReadAllBytes(image));
        var worked = new HashSet<string>(StringComparer.Ordinal);
        var wrong = new List<string>();
        int done = 0, refused = 0;
        foreach (var (name, data) in ModuleTexts())
        {
            string path = _bench.Write(name, data);
            foreach (var finding in Findings(path))
                foreach (var fix in finding["fixes"]?.AsArray() ?? [])
                {
                    File.WriteAllBytes(path, data);
                    var run = Fix(path, "--fix", fix!["id"]!.ToString());
                    if (run.ExitCode == ExitCodes.Success)
                    {
                        done++;
                        worked.Add(finding["code"]!.ToString());
                        // the finding is gone, or one fewer when it was there several times, and no error is new
                        Assert.Contains(run.Json["removed"]!.AsArray(), f => f!["code"]!.ToString() == finding["code"]!.ToString());
                        Assert.DoesNotContain(run.Json["added"]!.AsArray(), f => f!["severity"]!.ToString() == "error");
                        continue;
                    }
                    // the texts are made for another table, so under some repairs an error comes to light; that is refused
                    refused++;
                    string message = run.Json["error"]!["message"]!.ToString();
                    if (!data.AsSpan().SequenceEqual(File.ReadAllBytes(path)) || run.Json["failedFix"] is null || (!message.Contains("it adds an error", StringComparison.Ordinal) && fix["title"]!.ToString() != "Change to +Length:"))
                        wrong.Add($"{name} {fix["id"]} {fix["title"]}: {message}\n{Encoding.UTF8.GetString(data)}");
                }
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count}\n{string.Join("\n--\n", wrong)}");
        output.WriteLine($"{done} repairs done, {refused} refused: {string.Join(' ', worked.Order(StringComparer.Ordinal))}");
        Assert.True(done > 5 * refused, $"{done} done, {refused} refused");
        Assert.Superset(
            new HashSet<string>(["TBL001", "TBL004", "TBL005", "TBL006", "TBL008", "TBL009", "ATX005", "ATX006", "ATX020", "ATX021", "ATX023", "ATX026", "ATX030", "ATX033", "ATX034", "ATX037"]),
            worked);
    }

    [Fact]
    public void Repairs_of_an_animated_texture_that_need_its_images_work()
    {
        _bench.Write("dxt.dds", Samples.Read("atx", "dxt_pulse_00.dds"));
        _bench.Write("mask.tga", Samples.Read("atx", "hazard_strip_mask.tga"));
        foreach (var (code, text) in ((string, string)[])
        [
            ("ATX015", "[header]\nformat = \"8888\"\n[[frame]]\nfile = \"dxt.dds\"\n"),
            ("ATX015", "[header]\nalpha_mask = \"mask.tga\"\n[[frame]]\nfile = \"dxt.dds\"\n"),
            ("ATX007", "frame = [{ file = \"dxt.dds\" }, 3]\n"),
        ])
        {
            string path = _bench.Write("a.atx", Encoding.UTF8.GetBytes(text));
            var run = Fix(path, "--codes", code);
            Assert.True(run.ExitCode == ExitCodes.Success, $"{run.Output}\n{string.Join('\n', Findings(path).Select(f => f.ToJsonString()))}");
            Assert.Single(run.Json["applied"]!.AsArray());
            Assert.DoesNotContain(Findings(path), f => f["code"]!.ToString() == code);
        }
    }

    [Fact]
    public void Several_repairs_are_done_in_one_call()
    {
        string path = _bench.Write("a.atx", Samples.Read("atx", "broken_example.atx"));
        var all = Findings(path).Where(f => f["fixes"] is JsonArray { Count: 1 }).ToList();
        Assert.True(all.Count >= 5);
        var run = Fix(path, [.. all.SelectMany(f => (string[])["--fix", f["fixes"]![0]!["id"]!.ToString()])]);
        Assert.True(run.ExitCode == ExitCodes.Success, run.Output);
        Assert.Equal(all.Count, run.Json["applied"]!.AsArray().Count + run.Json["notApplied"]!.AsArray().Count);
        Assert.Single(_bench.BackupFiles);
        var left = Findings(path);
        Assert.DoesNotContain(left, f => all.Any(a => a["code"]!.ToString() == f["code"]!.ToString() && a["message"]!.ToString() == f["message"]!.ToString()));

        // the same rule several times, with the lines moving under it
        string table = Table("#Ammo\r\nstray one\r\n$Name: \"a\"\r\n$HUD Icon Filenam: \"\"\r\n$Name: \"b\"\r\n$HUD Icon Filenam: \"\"\r\n#End\r\n#End\r\n#End\r\n");
        var fixedTable = Fix(table, "--codes", "TBL103,TBL006", "--codes", "TBL008");
        Assert.True(fixedTable.ExitCode == ExitCodes.Success, fixedTable.Output);
        Assert.Equal(5, fixedTable.Json["applied"]!.AsArray().Count);
        Assert.Equal("#Ammo\r\n// stray one\r\n$Name: \"a\"\r\n$HUD Icon Filename: \"\"\r\n$Name: \"b\"\r\n$HUD Icon Filename: \"\"\r\n#End\r\n\r\n\r\n", File.ReadAllText(table));
    }

    [Fact]
    public void What_was_not_checked_is_said_as_check_says_it()
    {
        string path = Table("\u00EF\u00BB\u00BF" + Ammo);
        string[] notes = [.. _bench.Run("check", path, "--json").Json["notes"]!.AsArray().Select(n => n!.ToString())];
        Assert.NotEmpty(notes);
        Assert.Equal(notes, Fix(path, "--codes", "TBL010", "--dry-run").Json["notes"]!.AsArray().Select(n => n!.ToString()));
        string dry = _bench.Run("fix", path, "--force", "--codes", "TBL010", "--dry-run").Output;
        Assert.Contains("Note: " + notes[0], dry);
        Assert.Contains("Would fix", dry);
        Assert.DoesNotContain("Fixed", dry);
        // also when there is nothing to repair
        Assert.Contains("Note: " + notes[0], _bench.Run("fix", path, "--force", "--codes", "TBL001").Output);
        Assert.Contains("Fixed", _bench.Run("fix", path, "--force", "--codes", "TBL010").Output);
    }

    [Fact]
    public void A_misspelt_field_is_listed_before_the_field_it_leaves_out()
    {
        string path = Table(Ammo.Replace("Filename:", "Filenam:", StringComparison.Ordinal));
        var findings = Findings(path);
        string[] titles = [.. findings.SelectMany(f => f["fixes"]?.AsArray() ?? []).Select(f => f!["title"]!.ToString())];
        int change = Array.FindIndex(titles, t => t.StartsWith("Change to $HUD Icon Filename:", StringComparison.Ordinal));
        int insert = Array.FindIndex(titles, t => t.StartsWith("Insert $HUD Icon Filename:", StringComparison.Ordinal));
        Assert.True(change >= 0 && insert > change, string.Join(" | ", titles));
        // the ids still name the repairs they are listed with
        var fix = findings.SelectMany(f => f["fixes"]?.AsArray() ?? []).ElementAt(change)!;
        Assert.Equal(ExitCodes.Success, Fix(path, "--fix", fix["id"]!.ToString()).ExitCode);
        Assert.Equal(Ammo, File.ReadAllText(path, Encoding.Latin1));
    }

    [Fact]
    public void What_needs_a_person_is_refused_and_said()
    {
        string path = _bench.Write("a.atx", "[[frame]]\nfile = \"missing.tga\"\n"u8.ToArray());
        byte[] before = File.ReadAllBytes(path);
        var finding = Findings(path).Single(f => f["code"]!.ToString() == "ATX010");
        foreach (string id in (string[])[finding["id"]!.ToString(), finding["id"] + "/0", "ATX001@a.atx:9:9/0", "nonsense"])
        {
            var named = Fix(path, "--fix", id);
            Assert.Equal(ExitCodes.Failed, named.ExitCode);
            Assert.Contains(id, named.Json["error"]!["message"]!.ToString());
        }
        Assert.Contains("needs a person", Fix(path, "--fix", finding["id"]!.ToString()).Json["error"]!["message"]!.ToString());
        var byCode = Fix(path, "--codes", "ATX010");
        Assert.Equal(ExitCodes.Failed, byCode.ExitCode);
        Assert.Contains("Locate the missing file", Assert.Single(byCode.Json["notApplied"]!.AsArray())!["reason"]!.ToString());
        Assert.Contains("Nothing was repaired", _bench.Run("fix", path, "--force", "--codes", "ATX010").Output);
        // a rule that finds nothing is no failure
        Assert.Equal(ExitCodes.Success, Fix(path, "--codes", "ATX021").ExitCode);
        Assert.Equal(ExitCodes.BadCommandLine, Fix(path).ExitCode);
        Assert.Equal(ExitCodes.BadCommandLine, Fix(path, "--fix", "x", "--codes", "ATX021").ExitCode);
        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Empty(_bench.BackupFiles);
    }

    [Fact]
    public void A_dry_run_and_a_stale_hash_leave_the_file()
    {
        string path = Table(Ammo.Replace("Filename:", "Filenam:", StringComparison.Ordinal));
        byte[] before = File.ReadAllBytes(path);
        var run = Fix(path, "--codes", "TBL103", "--dry-run");
        Assert.Equal(ExitCodes.Success, run.ExitCode);
        Assert.Equal(["-3: $HUD Icon Filenam: \"\"", "+3: $HUD Icon Filename: \"\""], run.Json["diff"]!.AsArray().Select(l => l!.ToString()));
        Assert.Equal(ExitCodes.FileError, _bench.Run("fix", path, "--codes", "TBL103").ExitCode);
        Assert.Equal(ExitCodes.FileError, _bench.Run("fix", path, "--codes", "TBL103", "--if-hash", new string('0', 64)).ExitCode);
        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Empty(_bench.BackupFiles);
    }

    /// <summary>A format whose findings are the letters of the file: 'e' an error, 'w' a warning; repairs do what the test says.</summary>
    private static HandlerRegistry Letters(Func<string, int, int, string> fix, int fixes = 1) => new([new FakeHandler
    {
        OnCheck = (file, _) => [.. Encoding.ASCII.GetString(file.ReadAll()).Select((c, i) => (c, i)).Where(p => p.c is 'e' or 'w').Select(p => new Finding(p.c == 'e' ? "FAK001" : "FAK002", p.c == 'e' ? Severity.Error : Severity.Warning, "A letter")
        {
            Location = new JsonObject { ["line"] = p.i + 1, ["column"] = 1 },
            Fixes = [.. Enumerable.Range(0, fixes).Select(n => new FindingFix($"{n}", $"Repair {n}"))],
        })],
        OnFix = (file, finding, n) => Encoding.ASCII.GetBytes(fix(Encoding.ASCII.GetString(file.ReadAll()), finding, n)),
    }]);

    [Fact]
    public void A_repair_that_does_wrong_changes_nothing()
    {
        string path = _bench.Write("a.fake", "w.w"u8.ToArray());
        foreach (var (fix, says) in (( Func<string, int, int, string>, string)[])
        [
            ((text, _, _) => text, "is still there"),
            ((text, _, _) => text + ".", "is still there"),
            ((_, _, _) => "e.w", "adds an error"),
            // the second of the two only
            ((text, _, _) => text == "w.w" ? "w.." : "e..", "adds an error"),
        ])
        {
            var run = _bench.Run(Letters(fix), "fix", path, "--force", "--codes", "FAK002", "--json");
            Assert.Equal(ExitCodes.Failed, run.ExitCode);
            Assert.Contains(says, run.Json["error"]!["message"]!.ToString());
            Assert.Contains("FAK002@a.fake:", run.Json["failedFix"]!.ToString());
            Assert.Equal("w.w", File.ReadAllText(path));
            Assert.Empty(_bench.BackupFiles);
        }
        // a repair that fails altogether
        var broken = _bench.Run(Letters((_, _, _) => throw new Cairn.Formats.AssetFormatException("no such thing")), "fix", path, "--force", "--codes", "FAK002");
        Assert.NotEqual(ExitCodes.Success, broken.ExitCode);
        Assert.Equal("w.w", File.ReadAllText(path));
        Assert.Empty(_bench.BackupFiles);
    }

    [Fact]
    public void A_choice_of_repairs_is_left_to_the_caller()
    {
        string path = _bench.Write("a.fake", "w"u8.ToArray());
        var handlers = Letters((_, _, n) => new string('.', n + 1), fixes: 2);
        string id = Findings(path, handlers).Single()["id"]!.ToString();
        var byCode = _bench.Run(handlers, "fix", path, "--force", "--codes", "FAK002", "--json");
        Assert.Equal(ExitCodes.Failed, byCode.ExitCode);
        Assert.Contains("--fix", Assert.Single(byCode.Json["notApplied"]!.AsArray())!["reason"]!.ToString());
        var open = _bench.Run(handlers, "fix", path, "--force", "--fix", id);
        Assert.Equal(ExitCodes.BadCommandLine, open.ExitCode);
        Assert.Contains(id + "/1", open.Error);
        Assert.Equal(ExitCodes.BadCommandLine, _bench.Run(handlers, "fix", path, "--force", "--fix", id + "/0", "--fix", id + "/1").ExitCode);
        Assert.Equal("w", File.ReadAllText(path));
        Assert.Equal(ExitCodes.Success, _bench.Run(handlers, "fix", path, "--force", "--fix", id + "/1").ExitCode);
        Assert.Equal("..", File.ReadAllText(path));
    }

    [Fact]
    public void A_finding_another_repair_took_away_is_said()
    {
        string path = _bench.Write("a.fake", "we"u8.ToArray());
        // the repair of the error, done first, clears all
        var run = _bench.Run(Letters((_, _, _) => ".."), "fix", path, "--force", "--codes", "FAK001,FAK002", "--json");
        Assert.True(run.ExitCode == ExitCodes.Success, run.Output);
        Assert.Contains("gone already", Assert.Single(run.Json["notApplied"]!.AsArray())!["reason"]!.ToString());
        Assert.Equal("..", File.ReadAllText(path));
    }
}
