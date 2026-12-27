using System.Diagnostics;
using System.Globalization;
using System.Text;
using Cairn.Automation.Output;
using Cairn.Cli;

namespace Cairn.Automation.Tests;

/// <summary>The program as a whole: exit codes, what goes to which stream, cultures, the character budget, the settings.</summary>
public sealed class CliTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    /// <summary>A call of every command that works, over a sample packfile and its folder.</summary>
    private string[][] Calls()
    {
        string pack = _bench.SamplePackfile("mod/sample.vpp");
        string folder = Path.GetDirectoryName(pack)!;
        _bench.Write("mod/broken.vpp", "no packfile"u8.ToArray());
        return
        [
            ["info"],
            ["list", folder],
            ["list", folder, "--recursive"],
            ["list", pack, "--filter", "*.tga"],
            ["inspect", pack, "--detail", "full"],
            ["inspect", pack, "--entry", "sample_figure.v3c"],
            ["check", pack],
            ["check", folder, "--recursive"],
            ["conversions", pack],
            ["rules"],
            ["rules", "VPP005"],
            ["help"],
            ["help", "check"],
        ];
    }

    [Theory]
    [InlineData("chekc", "Did you mean 'check'")]
    [InlineData("check", "<path> is missing")]
    [InlineData("check x --recursiv", "Did you mean --recursive")]
    [InlineData("check x -r", "no option")]
    [InlineData("check x y", "one value too many")]
    [InlineData("check x --fail-on bad", "one of info, warning, error")]
    [InlineData("check x --fail-on", "needs a value")]
    [InlineData("check x --recursive=yes", "takes no value")]
    [InlineData("check x --codes ,", "is empty")]
    [InlineData("list x --limit many", "whole number from 1")]
    [InlineData("list x --limit 0", "whole number from 1")]
    [InlineData("list x --limit 5 --limit 6", "only once")]
    [InlineData("list x --max-chars 10", "from 1000")]
    [InlineData("convert x --to dds --out y --options {", "is not JSON")]
    [InlineData("--recursive check", "The command comes first")]
    public void A_wrong_command_line_ends_with_2(string line, string says)
    {
        var run = Workbench.Cli(line.Split(' '));
        Assert.Equal(ExitCodes.BadCommandLine, run.ExitCode);
        Assert.Contains(says, run.Error);
        Assert.Empty(run.Output);
    }

    [Fact]
    public void Values_can_be_given_with_an_equals_sign_and_after_two_dashes()
    {
        var call = CommandLine.Parse(["check", "--entry=--odd.tga", "--codes", "VPP001,VPP002", "--codes=VPP003", "--", "--path"]);
        Assert.Equal("--odd.tga", call.Arguments.Text("entry"));
        Assert.Equal(["VPP001", "VPP002", "VPP003"], call.Arguments.All("codes"));
        Assert.Equal(Path.GetFullPath("--path"), call.Arguments.Path("path"));
        Assert.Equal("info", call.Arguments.Text("min-severity"));
        Assert.Throws<ArgumentException>(() => call.Arguments.Text("limit"));
    }

    [Theory]
    [InlineData("inspect")]
    [InlineData("check")]
    [InlineData("list")]
    [InlineData("conversions")]
    public void A_missing_file_ends_with_4(string command)
    {
        var run = _bench.Run(command, _bench.File("missing.vpp"));
        Assert.Equal(ExitCodes.FileError, run.ExitCode);
        Assert.Contains("does not exist", run.Error);
        Assert.Empty(run.Output);
    }

    [Fact]
    public void A_missing_entry_folder_or_settings_file_ends_with_4()
    {
        string pack = _bench.SamplePackfile();
        Assert.Equal(ExitCodes.FileError, _bench.Run("inspect", pack, "--entry", "missing.tga").ExitCode);
        Assert.Equal(ExitCodes.FileError, Workbench.Cli(["info", "--settings", _bench.File("missing.json")]).ExitCode);
        Assert.Equal(ExitCodes.FileError, Workbench.Cli(["info", "--settings", _bench.SettingsPath, "--game-dir", _bench.File("missing")]).ExitCode);
    }

    /// <summary>A call that works of every command that takes a settings file and a game folder. Those that write do so below "out".</summary>
    private string[][] SessionCalls()
    {
        string pack = _bench.SamplePackfile("mod/sample.vpp"), folder = Path.GetDirectoryName(pack)!;
        string texture = _bench.Write("mod/wall.tga", Samples.Read("atx", "hazard_strip_00.tga"));
        string table = _bench.Write("ammo.tbl", "\uFEFF#Ammo\r\n#End\r\n"u8.ToArray());
        string Out(string name) => _bench.File("out/" + name);
        return
        [
            ["info"],
            ["list", folder],
            ["list", folder, "--recursive"],
            ["list", pack],
            ["inspect", pack],
            ["check", pack],
            ["check", folder],
            ["check", folder, "--recursive"],
            ["resolve", "wall.tga", "--from", folder],
            ["conversions", texture],
            ["convert", texture, "--to", "dds", "--out", Out("single")],
            ["convert", folder, "--filter", "*.tga", "--to", "dds", "--out", Out("batch")],
            ["convert", folder, "--filter", "*.tga", "--to", "dds", "--out", Out("going"), "--keep-going"],
            ["extract", pack, "--filter", "*.tga", "--out", Out("extracted")],
            ["write", Out("new.tbl"), "--text-file", _bench.Write("text.txt", "#Ammo\r\n#End\r\n"u8.ToArray())],
            ["fix", table, "--codes", "TBL010", "--force"],
            ["pack", "--add", texture, "--out", Out("new.vpp")],
        ];
    }

    [Theory]
    [InlineData("settings", ExitCodes.FileError, "The settings file")]
    [InlineData("game-dir", ExitCodes.FileError, "The folder")]
    [InlineData("search", ExitCodes.FileError, "The folder")]
    [InlineData("install", ExitCodes.FileError, "The folder")]
    [InlineData("mod", ExitCodes.FileError, "There is no mod")]
    [InlineData("mod", ExitCodes.BadCommandLine, "--mod takes the name of a folder")]
    public void A_wrong_place_to_look_assets_up_ends_every_command_as_it_ends_info(string argument, int exitCode, string says)
    {
        string missing = argument != "mod" ? _bench.File("missing") : exitCode == ExitCodes.FileError ? "missing" : "a/b";
        var given = new Dictionary<string, string> { ["settings"] = _bench.SettingsPath, ["game-dir"] = _bench.File("game"), [argument] = missing };
        string[] wrong = [.. given.SelectMany(g => (string[])["--" + g.Key, g.Value])];
        Directory.CreateDirectory(_bench.File("out"));
        string[][] calls = SessionCalls();
        Assert.Equal(CommandCatalog.All.Where(c => c.ResolvesAssets).Select(c => c.Name).Order(), calls.Select(c => c[0]).Distinct().Order());
        byte[] table = File.ReadAllBytes(_bench.File("ammo.tbl"));
        var info = Workbench.Cli(["info", .. wrong]);
        string json = Workbench.Cli(["info", "--json", .. wrong]).Output;
        Assert.StartsWith("Error: " + says, info.Error);
        foreach (string[] call in calls)
        {
            Assert.Equal(new CliRun(exitCode, string.Empty, info.Error), Workbench.Cli([.. call, .. wrong]));
            var run = Workbench.Cli([.. call, "--json", .. wrong]);
            Assert.Equal(new CliRun(exitCode, json, string.Empty), run);
            Assert.Equal(["error"], run.Json.Select(p => p.Key));
        }
        Assert.Empty(Directory.GetFileSystemEntries(_bench.File("out")));
        Assert.Equal(table, File.ReadAllBytes(_bench.File("ammo.tbl")));
        // nothing else was wrong with the calls
        foreach (string[] call in calls)
        {
            var run = _bench.Run(call);
            Assert.True(run.ExitCode == ExitCodes.Success, $"{string.Join(' ', call)}: {run.Error}{run.Output}");
        }
    }

    [Fact]
    public void A_backup_folder_that_is_a_file_ends_with_4_also_in_a_dry_run()
    {
        string table = _bench.Write("ammo.tbl", "\uFEFF#Ammo\r\n#End\r\n"u8.ToArray()), pack = _bench.Packfile("a.vpp", ("a.txt", [1]));
        string text = _bench.Write("text.txt", "#Ammo\r\n// new\r\n#End\r\n"u8.ToArray());
        string[][] calls =
        [
            ["write", table, "--text-file", text, "--force"],
            ["fix", table, "--codes", "TBL010", "--force"],
            ["pack", "--base", pack, "--add", text, "--out", pack, "--force"],
        ];
        Assert.Equal(CommandCatalog.All.Where(c => c.Arguments.Any(a => a.Name == "backup-dir")).Select(c => c.Name).Order(), calls.Select(c => c[0]).Order());
        foreach (string[] call in calls)
        {
            var run = _bench.Run([.. call, "--dry-run", "--backup-dir", text]);
            Assert.Equal(ExitCodes.FileError, run.ExitCode);
            Assert.Contains("is a file, not a folder", run.Error);
            // one that does not exist yet is made when it is needed
            Assert.Equal(ExitCodes.Success, _bench.Run([.. call, "--backup-dir", _bench.File("kept/" + call[0])]).ExitCode);
            Assert.Single(Directory.GetFiles(_bench.File("kept/" + call[0])));
        }
    }

    [Fact]
    public void A_locked_file_ends_with_4()
    {
        string pack = _bench.SamplePackfile();
        using var locked = new FileStream(pack, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.Equal(ExitCodes.FileError, _bench.Run("check", pack).ExitCode);
        // among others it is one finding, and the rest are still checked
        _bench.SamplePackfile("other.vpp");
        var run = _bench.Run("check", _bench.Folder, "--json");
        Assert.Equal(ExitCodes.Success, run.ExitCode);
        Assert.Contains(run.Json["findings"]!.AsArray(), f => f!["code"]!.ToString() == CommonRules.NotOpened && f["file"]!.ToString() == "sample.vpp");
        Assert.Contains(run.Json["findings"]!.AsArray(), f => f!["code"]!.ToString() == "VPP005");
    }

    [Theory]
    [InlineData("error", "VPP005", ExitCodes.FindingsFound)]
    [InlineData("error", "VPP017", ExitCodes.Success)]
    [InlineData("warning", "VPP017", ExitCodes.FindingsFound)]
    [InlineData("info", "VPP006", ExitCodes.Success)]
    public void Fail_on_ends_with_5_from_that_severity_up(string failOn, string code, int expected)
    {
        string pack = _bench.SamplePackfile();
        Assert.Equal(expected, _bench.Run("check", pack, "--codes", code, "--fail-on", failOn).ExitCode);
        // what is listed does not change what is found
        var quiet = _bench.Run("check", pack, "--codes", code, "--fail-on", failOn, "--min-severity", "error", "--json");
        Assert.Equal(expected, quiet.ExitCode);
        Assert.All(quiet.Json["findings"]!.AsArray(), f => Assert.Equal("error", f!["severity"]!.ToString()));
    }

    [Fact]
    public void Json_is_one_object_on_standard_output_and_nothing_else()
    {
        foreach (string[] call in Calls())
        {
            var run = _bench.Run([.. call, "--json"]);
            string what = string.Join(' ', call);
            Assert.True(run.ExitCode == ExitCodes.Success, $"{what}: {run.ExitCode} {run.Output} {run.Error}");
            Assert.Empty(run.Error);
            Assert.EndsWith("}\n", run.Output);
            Assert.Equal(1, run.Output.Count(c => c == '\n'));
            Assert.NotEmpty(run.Json);
        }
        // failures too
        foreach (string[] call in (string[][])[["check"], ["nothing"], ["check", _bench.File("missing")], ["schema", "x"]])
        {
            var run = Workbench.Cli([.. call, "--json"]);
            Assert.Equal(run.ExitCode, run.Json["error"]!["exitCode"]!.GetValue<int>());
            Assert.NotEqual(ExitCodes.Success, run.ExitCode);
            Assert.Empty(run.Error);
        }
    }

    [Fact]
    public void Output_is_the_same_under_every_culture()
    {
        foreach (string[] call in Calls().SelectMany(c => (string[][])[c, [.. c, "--json"]]))
        {
            var (english, german) = (RunIn("en-US", call), RunIn("de-DE", call));
            Assert.Equal(english, german);
            Assert.NotEmpty(english.Output);
        }

        CliRun RunIn(string culture, string[] call)
        {
            var before = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
                var run = _bench.Run(call);
                Assert.Equal(culture, CultureInfo.CurrentCulture.Name);
                return run;
            }
            finally { CultureInfo.CurrentCulture = before; }
        }
    }

    [Fact]
    public void Numbers_are_written_as_in_english()
    {
        string pack = _bench.Packfile("numbers.vpp", ("a.txt", new byte[123456]));
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            Assert.Contains("123,456", _bench.Run("inspect", pack, "--entry", "a.txt").Output);
        }
        finally { CultureInfo.CurrentCulture = before; }
    }

    [Fact]
    public void A_long_result_is_cut_and_says_so()
    {
        string pack = _bench.Packfile("many.vpp", [.. Enumerable.Range(0, 2000).Select(i => ($"file{i:0000}.txt", (byte[])[]))]);
        var check = _bench.Run("check", pack, "--json");
        Assert.InRange(check.Output.TrimEnd().Length, 20_000, 24_000);
        Assert.True(check.Json["truncated"]!.GetValue<bool>());
        Assert.Equal(4000, check.Json["total"]!.GetValue<int>());
        Assert.Contains("--min-severity", check.Json["hint"]!.ToString());
        Assert.InRange(check.Json["findings"]!.AsArray().Count, 1, 3999);

        // a page that was cut goes on where it stopped, without a gap
        var first = _bench.Run("list", pack, "--limit", "1000", "--max-chars", "3000", "--json").Json;
        int shown = first["entries"]!.AsArray().Count;
        Assert.Equal(shown, first["returned"]!.GetValue<int>());
        Assert.Equal(2000, first["total"]!.GetValue<int>());
        Assert.Equal($"--offset {shown}", first["next"]!.ToString());
        var second = _bench.Run("list", pack, "--offset", $"{shown}", "--limit", "1", "--json").Json;
        Assert.Equal($"file{shown:0000}.txt", second["entries"]![0]!["name"]!.ToString());

        Assert.Contains("Cut to fit --max-chars: findings", _bench.Run("check", pack).Output);
        Assert.Null(_bench.Run("list", pack, "--limit", "5", "--json").Json["truncated"]);
        Assert.Equal(4000, _bench.Run("check", pack, "--json", "--max-chars", "10000000").Json["findings"]!.AsArray().Count);
    }

    [Fact]
    public void Notes_are_cut_before_findings()
    {
        JsonObject Result() => new()
        {
            ["notes"] = JsonOutput.Array(Enumerable.Range(0, 10).Select(i => $"note {i} {new string('n', 200)}")),
            ["total"] = 5,
            ["findings"] = JsonOutput.Array(Enumerable.Range(0, 5).Select(i => $"finding {i} {new string('f', 200)}")),
        };
        // the findings are kept whole while cutting notes is enough
        var json = Result();
        OutputBudget.Fit(json, 1600, "Ask for less.");
        Assert.InRange(JsonOutput.Serialize(json).Length, 1000, 1600);
        Assert.Equal(5, json["findings"]!.AsArray().Count);
        Assert.StartsWith("notes: ", Assert.Single(json["cut"]!.AsArray())!.ToString());
        Assert.Equal("Ask for less.", json["hint"]!.ToString());
        // then they are cut as well, and both are said
        json = Result();
        json.Remove("total");
        OutputBudget.Fit(json, 1000, "Ask for less.");
        Assert.InRange(json["findings"]!.AsArray().Count, 1, 4);
        Assert.Equal("notes: 0 of 10 kept", json["cut"]![0]!.ToString());
        Assert.StartsWith("findings: ", json["cut"]![1]!.ToString());
        Assert.Equal(5, (int)json["total"]!);
    }

    [Fact]
    public void A_known_file_without_checks_is_no_failure()
    {
        string obj = _bench.Write("crate.obj", "v 0 0 0\n"u8.ToArray());
        var run = _bench.Run("check", obj, "--json", "--fail-on", "info");
        Assert.Equal(ExitCodes.Success, run.ExitCode);
        Assert.Equal((0, 0, "model"), ((int)run.Json["files"]!, (int)run.Json["total"]!, run.Json["format"]!.ToString()));
        Assert.Equal("Cairn has no checks for this kind of file (3D model).", Assert.Single(run.Json["notes"]!.AsArray())!.ToString());
        Assert.Contains("Note: Cairn has no checks for this kind of file (3D model).", _bench.Run("check", obj).Output);
        // one Cairn does not know still is
        var unknown = _bench.Run("check", _bench.Write("a.zzz", "?"u8.ToArray()));
        Assert.Equal(ExitCodes.Failed, unknown.ExitCode);
        Assert.Contains("Nothing in this build checks 'a.zzz'", unknown.Error);
    }

    [Fact]
    public void Info_says_what_can_be_done_with_each_extension()
    {
        var formats = _bench.Run("info", "--json").Json["formats"]!.AsArray();
        string Can(string extension, string id) => string.Join(' ', formats.Single(f => f!["id"]!.ToString() == id && f["extensions"]!.AsArray().Any(e => e!.ToString() == extension))!["can"]!.AsArray().Select(c => c!.ToString()));
        Assert.Equal("inspect check save container", Can(".vpp", "vpp"));
        foreach (string readOnly in new[] { ".toc_group", ".packfile", ".cache", ".cfl" }) Assert.Equal("inspect check container", Can(readOnly, "vpp"));
        foreach (string written in new[] { ".v3m", ".v3c" }) Assert.Equal("inspect check fix convert save", Can(written, "mesh"));
        foreach (string readOnly in new[] { ".v3d", ".vcm", ".rfm", ".rfc", ".xff" }) Assert.Equal("inspect check convert", Can(readOnly, "mesh"));
        Assert.Equal("inspect check fix convert save", Can(".vfx", "vfx"));
        Assert.Equal("inspect check convert", Can(".rfe", "vfx"));
        Assert.Equal("inspect check convert container", Can(".peg", "image"));
        Assert.Equal("inspect check convert", Can(".tga", "image"));
        Assert.Equal("inspect check", Can(".dds", "image"));
    }

    [Fact]
    public void A_rule_that_formats_share_is_listed_once_with_all_of_them()
    {
        foreach (var (code, formats) in ((string, string)[])[("MED001", "vf vbm sound image"), ("MED002", "vpp vf vbm sound image"), ("LEG001", "clip mesh"), ("VPP005", "vpp")])
        {
            var rule = Assert.Single(_bench.Run("rules", code, "--json").Json["rules"]!.AsArray())!;
            Assert.Equal(formats, string.Join(' ', rule["formats"]!.AsArray().Select(f => f!.ToString())));
            Assert.Contains($"({formats.Replace(" ", ", ", StringComparison.Ordinal)})", _bench.Run("rules", code).Output);
        }
        Assert.Null(_bench.Run("rules", "CLI001", "--json").Json["rules"]![0]!["formats"]);
    }

    [Fact]
    public void The_budget_cuts_the_longest_list_and_keeps_a_lone_item()
    {
        var json = new JsonObject
        {
            ["short"] = JsonOutput.Array(["a", "b"]),
            ["one"] = new JsonArray(new JsonObject { ["name"] = "kept", ["lines"] = JsonOutput.Array(Enumerable.Range(0, 1000).Select(i => $"line {i}")) }),
        };
        OutputBudget.Fit(json, 2000, "Ask for less.");
        Assert.InRange(JsonOutput.Serialize(json).Length, 1000, 2000);
        Assert.Equal("kept", json["one"]![0]!["name"]!.ToString());
        Assert.Equal(2, json["short"]!.AsArray().Count);
        Assert.Equal(1000, json["total"]!.GetValue<int>());
        Assert.Equal("Ask for less.", json["hint"]!.ToString());
        Assert.StartsWith("one.lines: ", json["cut"]![0]!.ToString());
    }

    [Fact]
    public void A_defect_is_a_clean_error_unless_verbose()
    {
        string file = _bench.Write("a.fake", [1]);
        var handlers = new HandlerRegistry([new FakeHandler { OnClaim = _ => Claims.ByName, OnCheck = (_, _) => throw new IndexOutOfRangeException("boom") }]);
        // in check, one finding and exit code 1
        var check = _bench.Run(handlers, "check", file, "--json");
        Assert.Equal(ExitCodes.Failed, check.ExitCode);
        Assert.Equal(CommonRules.CheckFailed, check.Json["findings"]![0]!["code"]!.ToString());

        var broken = new HandlerRegistry([new BrokenHandler()]);
        var run = _bench.Run(broken, "inspect", file);
        Assert.Equal(ExitCodes.Failed, run.ExitCode);
        Assert.Contains("boom", run.Error);
        Assert.DoesNotContain("   at ", run.Error);
        Assert.Empty(run.Output);
        Assert.Contains("   at ", _bench.Run(broken, "inspect", file, "--verbose").Error);
        var json = _bench.Run(broken, "inspect", file, "--verbose", "--json");
        Assert.NotNull(json.Json["error"]);
        Assert.Contains("   at ", json.Error);
    }

    private sealed class BrokenHandler : IFormatHandler
    {
        public string Id => "broken";
        public string Title => "Broken";
        public IReadOnlyList<string> Extensions => [];
        public FormatCapabilities Capabilities => FormatCapabilities.Inspect;
        public int Claim(FileInput file) => Claims.ByName;
        public JsonObject Inspect(FileInput file, Session session, DetailLevel detail) => throw new IndexOutOfRangeException("boom");
    }

    [Fact]
    public void The_settings_file_is_never_written()
    {
        byte[] before = File.ReadAllBytes(_bench.SettingsPath);
        var time = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(_bench.SettingsPath, time);
        foreach (string[] call in Calls())
        {
            _bench.Run(call);
            Assert.Equal(before, File.ReadAllBytes(_bench.SettingsPath));
            Assert.Equal(time, File.GetLastWriteTimeUtc(_bench.SettingsPath));
        }
    }

    [Fact]
    public void The_program_itself_writes_utf8_without_a_mark()
    {
        string exe = Path.Combine(AppContext.BaseDirectory, "cairn-cli.exe");
        string pack = _bench.Packfile("gr\u00FC\u00DFe.vpp", ("\u00FC.tga", Samples.Read("atx", "wrong_size_32.tga")));
        var (code, output, error) = Start(exe, "list", pack, "--settings", _bench.SettingsPath, "--game-dir", _bench.File("game"));
        Assert.True(code == ExitCodes.Success, error);
        Assert.StartsWith("        3,090  \u00FC.tga", output);
        (code, output, _) = Start(exe, "check", pack, "--json", "--fail-on", "warning", "--settings", _bench.SettingsPath, "--game-dir", _bench.File("game"));
        Assert.Equal(ExitCodes.FindingsFound, code);
        Assert.Equal('{', output[0]);
        Assert.EndsWith("gr\u00FC\u00DFe.vpp", JsonNode.Parse(output)!["path"]!.ToString());
    }

    private static (int Code, string Output, string Error) Start(string exe, params string[] args)
    {
        var start = new ProcessStartInfo(exe, args)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = new UTF8Encoding(false),
            StandardErrorEncoding = new UTF8Encoding(false),
        };
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(60_000))
        {
            process.Kill();
            throw new TimeoutException("cairn-cli did not end within a minute.");
        }
        return (process.ExitCode, output.Result, error.Result);
    }
}
