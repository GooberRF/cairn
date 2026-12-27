using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Cairn.Automation.Writing;
using Cairn.Tbl.Text;

namespace Cairn.Automation.Tests;

/// <summary>New text for tables and animated textures through the program.</summary>
public sealed class WriteCommandTests : IDisposable
{
    private const string Ammo = "#Ammo\r\n$Name: \"rivets\"\r\n$HUD Icon Filename: \"\"\r\n#End\r\n";

    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    private static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));

    private string Table(string text, string name = "ammo.tbl") => _bench.Write(name, Encoding.Latin1.GetBytes(text));

    private string Text(string text) => _bench.Write("new.txt", Encoding.UTF8.GetBytes(text));

    private CliRun Write(string path, params string[] more) => _bench.Run(["write", path, "--if-hash", Hash(path), "--json", .. more]);

    private CliRun Edit(string path, string edits, params string[] more) => Write(path, ["--edits", edits, .. more]);

    /// <summary>Runs a call that must be refused, with the file and the backups as they were.</summary>
    private string Refused(int exitCode, string path, params string[] call)
    {
        byte[] before = File.ReadAllBytes(path);
        int backups = _bench.BackupFiles.Length;
        var run = _bench.Run(call);
        Assert.True(run.ExitCode == exitCode, $"{run.ExitCode}: {run.Output} {run.Error}");
        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Equal(backups, _bench.BackupFiles.Length);
        return call.Contains("--json") ? run.Json["error"]!["message"]!.ToString() : run.Error;
    }

    public static TheoryData<string, byte[]> Texts()
    {
        const string Accented = "#Ammo\r\n// caf\u00E9 \u0080\u0099\r\n$Name: \"rivets\"\r\n$HUD Icon Filename: \"\"\r\n#End";
        var data = new TheoryData<string, byte[]>
        {
            { "ammo.tbl", Encoding.Latin1.GetBytes(Accented) },
            { "ammo.tbl", Encoding.UTF8.GetBytes(Accented) },
            { "ammo.tbl", Encoding.Latin1.GetBytes(Ammo) },
            { "ammo.tbl", Encoding.Latin1.GetBytes(Ammo.ReplaceLineEndings("\n")) },
            { "ammo.tbl", Encoding.Latin1.GetBytes(Ammo.ReplaceLineEndings("\r")) },
            { "ammo.tbl", Encoding.Latin1.GetBytes("#Ammo\n$Name: \"rivets\"\r\n$HUD Icon Filename: \"\"\r#End\r\n\r\n") },
            { "ammo.tbl", [0xEF, 0xBB, 0xBF, .. Encoding.Latin1.GetBytes(Ammo)] },
            { "ammo.tbl", [0xEF, 0xBB, 0xBF, 0xE9, .. Encoding.Latin1.GetBytes(Ammo)] },
            { "ammo.tbl", [] },
            { "weapons.tbl", Samples.Read("tbl", "weapons.tbl") },
            { "a.atx", Samples.Read("atx", "hazard_strip.atx") },
            { "a.atx", Samples.Read("atx", "broken_example.atx") },
            { "a.atx", "[[frame]]\nfile = \"a.tga\""u8.ToArray() },
            { "a.atx", [.. "# caf"u8, 0xE9, .. "\r\n[[frame]]\r\nfile = \"a.tga\"\r\n"u8] },
        };
        return data;
    }

    [Theory]
    [MemberData(nameof(Texts))]
    public void The_text_read_written_back_is_the_same_file(string name, byte[] bytes)
    {
        string path = _bench.Write(name, bytes);
        var read = _bench.Run("read", path, "--json", "--max-chars", "10000000").Json;
        Assert.Equal(Hash(path), read["sha256"]!.ToString());
        string lines = string.Join('\n', Lines(read));
        foreach (byte[] mark in (byte[][])[[], [0xEF, 0xBB, 0xBF]])
        {
            var run = Write(path, "--text-file", _bench.Write("new.txt", [.. mark, .. Encoding.UTF8.GetBytes(lines)]));
            Assert.True(run.ExitCode == ExitCodes.Success, run.Output);
            Assert.False(run.Json["changed"]!.GetValue<bool>());
            Assert.Equal(read["sha256"]!.ToString(), run.Json["sha256"]!.ToString());
            Assert.Equal(bytes, File.ReadAllBytes(path));
        }
        Assert.Empty(_bench.BackupFiles);
        Assert.Contains("Nothing to change", _bench.Run("write", path, "--if-hash", Hash(path), "--text-file", _bench.File("new.txt")).Output);
    }

    [Theory]
    [MemberData(nameof(Texts))]
    public void A_changed_line_changes_only_its_own_bytes(string name, byte[] bytes)
    {
        // where the first line is a comment put there, every other byte stays, whatever the encoding
        string path = _bench.Write(name, bytes);
        bool marked = bytes is [0xEF, 0xBB, 0xBF, ..];
        string newLine = _bench.Run("read", path, "--json").Json["newLine"]!.ToString() switch { "LF" => "\n", "CR" => "\r", _ => "\r\n" };
        string comment = name == "a.atx" ? "# new" : "/* new */";
        var run = Edit(path, new JsonArray(new JsonObject { ["start"] = 1, ["count"] = 0, ["lines"] = new JsonArray(comment) }).ToJsonString(), "--allow-errors");
        Assert.True(run.ExitCode == ExitCodes.Success, run.Output);
        byte[] rest = marked ? bytes[3..] : bytes;
        byte[] expected = [.. marked ? bytes[..3] : [], .. Encoding.ASCII.GetBytes(comment + newLine), .. rest];
        Assert.Equal(expected, File.ReadAllBytes(path));
        Assert.Null(run.Json["encodingBefore"]);
        Assert.Equal(bytes, File.ReadAllBytes(Assert.Single(_bench.BackupFiles)));
        Assert.Equal(Hash(path), run.Json["sha256"]!.ToString());
    }

    private static List<string> Lines(JsonObject read) => [.. read["lines"]!.AsArray().Select(l => l is JsonObject o ? o["text"]!.ToString() : l!.ToString())];

    [Fact]
    public void A_change_is_reported_with_its_backup_and_findings()
    {
        string path = Table(Ammo);
        string before = Hash(path);
        var run = Write(path, "--text-file", Text(Ammo.Replace("rivets", "bolts", StringComparison.Ordinal)));
        Assert.Equal(ExitCodes.Success, run.ExitCode);
        Assert.Equal(Ammo.Replace("rivets", "bolts", StringComparison.Ordinal), File.ReadAllText(path));
        Assert.Equal((Hash(path), before), (run.Json["sha256"]!.ToString(), run.Json["sha256Before"]!.ToString()));
        Assert.Equal(Ammo, File.ReadAllText(run.Json["backup"]!.ToString()));
        Assert.Equal(0, run.Json["after"]!["error"]!.GetValue<int>());

        // the new hash is what the next change takes
        Assert.Equal(ExitCodes.Success, _bench.Run("write", path, "--if-hash", run.Json["sha256"]!.ToString().ToUpperInvariant(), "--text-file", Text(Ammo)).ExitCode);
        Assert.Equal(["1-ammo.tbl", "2-ammo.tbl"], _bench.BackupFiles.Select(Path.GetFileName));

        // without --backup-dir the user's folder is meant, which the tests put elsewhere
        var plain = Workbench.Cli(["write", path, "--force", "--text-file", Text(Ammo + "// x\r\n"), "--settings", _bench.SettingsPath, "--game-dir", _bench.File("game")]);
        Assert.Contains("cairn-cli-tests/default-backups-", plain.Output.Replace('\\', '/'));
    }

    [Fact]
    public void A_file_changes_only_with_the_hash_it_has()
    {
        string path = Table(Ammo), text = Text(Ammo + "// more\r\n");
        Assert.Contains("needs --if-hash", Refused(ExitCodes.FileError, path, "write", path, "--text-file", text));
        Assert.Contains("has changed since", Refused(ExitCodes.FileError, path, "write", path, "--text-file", text, "--if-hash", new string('0', 64), "--json"));
        foreach (string hash in (string[])["", "abc", Hash(path)[1..], Hash(path) + "0", new string('g', 64)])
            Refused(ExitCodes.BadCommandLine, path, "write", path, "--text-file", text, "--if-hash", hash);
        // a stale hash is refused before the edits are looked at
        Refused(ExitCodes.FileError, path, "write", path, "--edits", """[{"start":1,"count":1}]""", "--if-hash", new string('0', 64));
        Assert.Equal(ExitCodes.Success, _bench.Run("write", path, "--text-file", text, "--force").ExitCode);
    }

    [Fact]
    public void Read_check_and_inspect_give_the_hash()
    {
        foreach (string path in (string[])[Table(Ammo), _bench.Write("a.atx", Samples.Read("atx", "broken_example.atx"))])
            foreach (string command in (string[])["read", "check", "inspect"])
                Assert.Equal(Hash(path), _bench.Run(command, path, "--json").Json["sha256"]!.ToString());
    }

    [Fact]
    public void A_new_file_is_made_in_the_games_own_way()
    {
        string path = _bench.File("made/ammo.tbl");
        Assert.Contains("--text-file", _bench.Run("write", path, "--edits", """[{"start":1,"count":0,"lines":["x"]}]""").Error);
        Directory.CreateDirectory(_bench.File("made"));
        var run = _bench.Run("write", path, "--text-file", Text("#Ammo\n// caf\u00E9\n$Name: \"a\"\n$HUD Icon Filename: \"\"\n#End\n"), "--json");
        Assert.True(run.ExitCode == ExitCodes.Success, run.Output);
        Assert.True(run.Json["created"]!.GetValue<bool>());
        Assert.Null(run.Json["backup"]);
        Assert.Equal(Encoding.Latin1.GetBytes("#Ammo\r\n// caf\u00E9\r\n$Name: \"a\"\r\n$HUD Icon Filename: \"\"\r\n#End\r\n"), File.ReadAllBytes(path));
        Assert.Empty(_bench.BackupFiles);
    }

    [Fact]
    public void A_new_error_is_refused_unless_it_is_meant()
    {
        string path = Table(Ammo), bad = Text(Ammo.Replace("$Name:", "$Nome:", StringComparison.Ordinal));
        var refused = Write(path, "--text-file", bad);
        Assert.Equal(ExitCodes.Failed, refused.ExitCode);
        Assert.Contains("--allow-errors", refused.Json["error"]!["message"]!.ToString());
        Assert.Contains("(line 2)", refused.Json["error"]!["message"]!.ToString());
        Assert.Contains(refused.Json["added"]!.AsArray(), f => f!["severity"]!.ToString() == "error");
        Assert.Equal(Hash(path), refused.Json["sha256"]!.ToString());
        Assert.Equal(Ammo, File.ReadAllText(path));
        Assert.Empty(_bench.BackupFiles);

        var allowed = Write(path, "--text-file", bad, "--allow-errors");
        Assert.Equal(ExitCodes.Success, allowed.ExitCode);
        Assert.NotEmpty(allowed.Json["added"]!.AsArray());
        // errors that were there already do not stop a change, wherever it moves them
        Assert.Equal(ExitCodes.Success, Edit(path, """[{"start":1,"count":0,"lines":["// one","// two"]}]""").ExitCode);
        // and one that takes errors away may bring a warning
        var better = Write(path, "--text-file", Text(Ammo + "#End\r\n"));
        Assert.True(better.ExitCode == ExitCodes.Success, better.Output);
        Assert.Contains(better.Json["added"]!.AsArray(), f => f!["code"]!.ToString() == "TBL006");
        Assert.Contains(better.Json["removed"]!.AsArray(), f => f!["severity"]!.ToString() == "error");
    }

    [Fact]
    public void Text_the_file_cannot_hold_is_refused_by_name()
    {
        string path = Table("// caf\u00E9\r\n" + Ammo);
        string message = Refused(ExitCodes.Failed, path, "write", path, "--force", "--text-file", Text("// caf\u00E9\r\n" + Ammo + "// \u0416 \u0416\r\n"));
        Assert.Contains("U+0416", message);
        Assert.Contains("line 6", message);
        // half of a character that takes two, in a table and an animated texture
        foreach (string file in (string[])[path, _bench.Write("a.atx", "[[frame]]\nfile = \"a.tga\"\n"u8.ToArray()), _bench.Write("utf8/ammo.tbl", Encoding.UTF8.GetBytes("// \u0416\r\n" + Ammo))])
            Refused(ExitCodes.BadCommandLine, file, "write", file, "--force", "--edits", """[{"start":1,"count":0,"lines":["# \ud83d x"]}]""", "--allow-errors");
        // a table saved in one byte a character must not read as UTF-8 afterwards
        string plain = Table(Ammo, "plain/ammo.tbl");
        Assert.Contains("would not read back", Refused(ExitCodes.Failed, plain, "write", plain, "--force", "--edits", """[{"start":1,"count":0,"lines":["// \u00c3\u00a9"]}]"""));
        Assert.Contains("is not UTF-8", Refused(ExitCodes.Failed, path, "write", path, "--force", "--text-file", _bench.Write("new.txt", [0x61, 0xE9])));
    }

    [Fact]
    public void A_byte_order_mark_and_an_open_comment_cannot_be_brought_in()
    {
        const string Commented = "#Ammo\n// a comment\n$Name: \"a\" // another\n$HUD Icon Filename: \"\"\n#End\n";
        byte[] mark = [0xEF, 0xBB, 0xBF];
        foreach (string newLine in (string[])["\r\n", "\n", "\r"])
            foreach (bool utf8 in (bool[])[false, true])
            {
                var encoding = utf8 ? Encoding.UTF8 : Encoding.Latin1;
                string old = (Ammo + "/* caf\u00E9 */\r\n").ReplaceLineEndings(newLine);
                foreach (byte[] text in (byte[][])[Encoding.UTF8.GetBytes(Commented), [.. mark, .. Encoding.UTF8.GetBytes(Commented)]])
                {
                    // whatever the flags
                    string path = _bench.Write("ammo.tbl", encoding.GetBytes(old));
                    var run = Write(path, "--allow-errors", "--text-file", _bench.Write("new.txt", text));
                    Assert.True(run.ExitCode == ExitCodes.Success, run.Output);
                    Assert.False(File.ReadAllBytes(path) is [0xEF, 0xBB, 0xBF, ..]);
                    Assert.DoesNotContain(_bench.Run("check", path, "--json").Json["findings"]!.AsArray(), f => f!["code"]!.ToString() is "TBL009" or "TBL010");

                    _bench.Write("ammo.tbl", encoding.GetBytes(old));
                    run = Edit(path, """[{"start":2,"count":0,"lines":["// x","  // y"]}]""", "--allow-errors");
                    Assert.True(run.ExitCode == ExitCodes.Success, run.Output);
                    Assert.DoesNotContain(_bench.Run("check", path, "--json").Json["findings"]!.AsArray(), f => f!["code"]!.ToString() is "TBL009" or "TBL010");
                }
                // two marks: one is dropped, the other would be saved
                string twice = _bench.Write("ammo.tbl", encoding.GetBytes(old));
                Refused(ExitCodes.Failed, twice, "write", twice, "--force", "--allow-errors", "--text-file", _bench.Write("new.txt", [.. mark, .. mark, .. Encoding.UTF8.GetBytes(Commented)]));
                Refused(ExitCodes.Failed, twice, "write", twice, "--force", "--allow-errors", "--edits", """[{"start":1,"count":0,"lines":["\ufeff"]}]""");
            }
    }

    [Theory]
    [InlineData("""[{"start":2,"count":2,"lines":["B"]}]""", "a|B|d|")]
    [InlineData("""[{"start":2,"count":1,"lines":["B","C","D"]}]""", "a|B|C|D|c|d|")]
    [InlineData("""[{"start":1,"count":0,"lines":["0"]}]""", "0|a|b|c|d|")]
    [InlineData("""[{"start":5,"count":0,"lines":["e"]}]""", "a|b|c|d|e|")]
    [InlineData("""[{"start":6,"count":0,"lines":["e"]}]""", "a|b|c|d||e")]
    [InlineData("""[{"start":2,"count":2}]""", "a|d|")]
    [InlineData("""[{"start":2,"count":2,"lines":[]}]""", "a|d|")]
    [InlineData("""[{"start":1,"count":5}]""", "")]
    [InlineData("""[{"start":4,"count":1,"lines":["D"]},{"start":1,"count":1,"lines":["A","A2"]},{"start":3,"count":0,"lines":["n"]}]""", "A|A2|b|n|c|D|")]
    [InlineData("""[{"start":2,"count":1,"lines":["B"]},{"start":2,"count":0,"lines":["n"]}]""", "a|n|B|c|d|")]
    [InlineData("""[{"start":2,"count":1},{"start":3,"count":1}]""", "a|d|")]
    public void Edits_replace_insert_and_delete_lines(string edits, string expected)
    {
        foreach (string newLine in (string[])["\r\n", "\n", "\r"])
        {
            var old = LineEdits.Split("a|b|c|d|".Replace("|", newLine, StringComparison.Ordinal));
            Assert.Equal(expected.Replace("|", newLine, StringComparison.Ordinal), LineEdits.Join(old, LineEdits.Apply(old, JsonNode.Parse(edits)), newLine));
        }
    }

    [Theory]
    [InlineData("""[{"start":2,"count":2,"lines":["x"]},{"start":3,"count":1,"lines":["y"]}]""", "overlap at line 3")]
    [InlineData("""[{"start":2,"count":0,"lines":["x"]},{"start":2,"count":0,"lines":["y"]}]""", "overlap at line 2")]
    [InlineData("""[{"start":1,"count":3},{"start":2,"count":0,"lines":["y"]}]""", "overlap at line 2")]
    [InlineData("""[{"start":0,"count":1}]""", "does not have")]
    [InlineData("""[{"start":5,"count":2}]""", "It has 5")]
    [InlineData("""[{"start":7,"count":0,"lines":["x"]}]""", "does not have")]
    [InlineData("""[{"start":1,"count":2147483647}]""", "does not have")]
    [InlineData("""[{"start":-1,"count":1}]""", "\"start\"")]
    [InlineData("""[{"start":1.5,"count":1}]""", "\"start\"")]
    [InlineData("""[{"start":"1","count":1}]""", "\"start\"")]
    [InlineData("""[{"start":1,"lines":["x"]}]""", "\"count\"")]
    [InlineData("""[{"start":1,"count":0}]""", "changes nothing")]
    [InlineData("""[{"start":1,"count":1,"text":"x"}]""", "'text'")]
    [InlineData("""[{"start":1,"count":1,"lines":"x"}]""", "not an array")]
    [InlineData("""[{"start":1,"count":1,"lines":[1]}]""", "not text")]
    [InlineData("""[{"start":1,"count":1,"lines":["a\nb"]}]""", "line break")]
    [InlineData("""[]""", "at least one edit")]
    [InlineData("""{"start":1,"count":1}""", "array")]
    [InlineData("""[null]""", "not an edit")]
    [InlineData("""[{"start":1,"count":1""", "is not JSON")]
    public void Wrong_edits_are_refused(string edits, string says)
    {
        // Ammo has 5 lines, the last of them empty
        string path = Table(Ammo);
        Assert.Contains(says, Refused(ExitCodes.BadCommandLine, path, "write", path, "--if-hash", Hash(path), "--edits", edits));
    }

    [Theory]
    [InlineData("""[{start:2,count:1,lines:[x]}]""", true)]
    [InlineData("""'[{start:2,count:0,lines:[x]}]'""", true)]
    [InlineData("""[{"start":1,"count":1""", false)]
    [InlineData("nonsense", false)]
    public void Edits_whose_quotes_the_shell_took_out_get_a_hint(string edits, bool hint)
    {
        string path = Table(Ammo);
        string error = Refused(ExitCodes.BadCommandLine, path, "write", path, "--if-hash", Hash(path), "--edits", edits);
        Assert.Contains("is not JSON", error);
        foreach (string says in (string[])["without its quotes", "--text-file"]) Assert.Equal(hint, error.Contains(says, StringComparison.Ordinal));
    }

    [Fact]
    public void What_was_not_checked_is_said_as_check_says_it()
    {
        string path = Table(Ammo);
        string[] notes = [.. _bench.Run("check", path, "--json").Json["notes"]!.AsArray().Select(n => n!.ToString())];
        Assert.NotEmpty(notes);
        const string Change = """[{"start":2,"count":1,"lines":["$Name: \"bolts\""]}]""";
        foreach (string[] more in (string[][])[["--dry-run"], []])
            Assert.Equal(notes, Edit(path, Change, more).Json["notes"]!.AsArray().Select(n => n!.ToString()));
        Assert.Contains("Note: " + notes[0], _bench.Run("write", path, "--force", "--dry-run", "--edits", """[{"start":2,"count":1,"lines":["$Name: \"nuts\""]}]""").Output);
    }

    [Fact]
    public void The_lines_two_texts_share_are_found()
    {
        var random = new Random(5);
        for (int round = 0; round < 400; round++)
        {
            string[] before = Lines(random.Next(12)), after = Lines(random.Next(12));
            var match = LineDiff.Match(before, after);
            int last = -1;
            for (int i = 0; i < after.Length; i++)
            {
                if (match[i] is not { } at) continue;
                Assert.True(at > last);
                Assert.Equal(before[at], after[i]);
                last = at;
            }
            Assert.Equal(Longest(before, after), match.Count(m => m is not null));
        }

        string[] Lines(int count) => [.. Enumerable.Range(0, count).Select(_ => $"{(char)('a' + random.Next(4))}")];
        static int Longest(string[] a, string[] b)
        {
            var best = new int[a.Length + 1, b.Length + 1];
            for (int i = 1; i <= a.Length; i++)
                for (int j = 1; j <= b.Length; j++)
                    best[i, j] = a[i - 1] == b[j - 1] ? best[i - 1, j - 1] + 1 : Math.Max(best[i - 1, j], best[i, j - 1]);
            return best[a.Length, b.Length];
        }
    }

    [Fact]
    public void Texts_with_nothing_in_common_end_soon()
    {
        string[] before = [.. Enumerable.Range(0, 50_000).Select(i => $"a{i}")], after = [.. Enumerable.Range(0, 50_000).Select(i => $"b{i}")];
        before[^1] = after[^1] = "end";
        var match = LineDiff.Match(before, after);
        Assert.Equal(49_999, match[^1]);
        Assert.Single(match, m => m is not null);
    }

    [Fact]
    public void A_dry_run_says_what_would_change_and_changes_nothing()
    {
        string path = Table(Ammo);
        string[] listing = Directory.GetFileSystemEntries(_bench.Folder, "*", SearchOption.AllDirectories);
        byte[] before = File.ReadAllBytes(path);
        string[] call = ["--dry-run", "--edits", """[{"start":2,"count":1,"lines":["$Name: \"bolts\"","// new"]},{"start":5,"count":0,"lines":["// end"]}]"""];
        var run = Write(path, call);
        Assert.Equal(ExitCodes.Success, run.ExitCode);
        Assert.Equal(["-2: $Name: \"rivets\"", "+2: $Name: \"bolts\"", "+3: // new", "+6: // end"], run.Json["diff"]!.AsArray().Select(l => l!.ToString()));
        // the hash is still the file's, for the change itself
        Assert.Equal(Hash(path), run.Json["sha256"]!.ToString());
        Assert.Null(run.Json["backup"]);
        Assert.Contains("nothing was written (--dry-run)", _bench.Run(["write", path, "--if-hash", Hash(path), .. call]).Output);
        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Equal(listing, Directory.GetFileSystemEntries(_bench.Folder, "*", SearchOption.AllDirectories));

        // it refuses what the change would be refused for
        Refused(ExitCodes.Failed, path, "write", path, "--force", "--dry-run", "--edits", """[{"start":2,"count":1}]""");
        Refused(ExitCodes.FileError, path, "write", path, "--dry-run", "--edits", """[{"start":2,"count":1}]""");
        // a long one is cut like any result
        var many = Write(path, "--dry-run", "--allow-errors", "--text-file", Text(string.Join('\n', Enumerable.Range(0, 5000).Select(i => $"// line {i}"))));
        Assert.True(many.Json["truncated"]!.GetValue<bool>());
        Assert.InRange(many.Output.Length, 1000, 25_000);
    }

    [Fact]
    public void Other_places_and_formats_are_refused()
    {
        string text = Text(Ammo);
        // the game's folder, apart from user_maps
        string game = Table(Ammo, "game/ammo.tbl"), own = Table(Ammo + "// x\r\n", "game/user_maps/ammo.tbl");
        Assert.Contains("is in the game's folder", Refused(ExitCodes.FileError, game, "write", game, "--force", "--text-file", text));
        Assert.Equal(ExitCodes.Success, _bench.Run("write", own, "--force", "--text-file", text).ExitCode);
        Assert.Contains("is in the game's folder", Refused(ExitCodes.FileError, own, "write", own, "--force", "--text-file", Text(Ammo + "// y"), "--backup-dir", _bench.File("game/backups")));

        // a packfile and what is in it
        string pack = _bench.SamplePackfile();
        foreach (string[] call in (string[][])[["write", pack, "--entry", "weapons.tbl", "--force", "--text-file", text], ["write", pack, "--force", "--text-file", text], ["fix", pack, "--entry", "weapons.tbl", "--force", "--codes", "TBL001"], ["fix", pack, "--force", "--codes", "VPP005"]])
        {
            string message = Refused(ExitCodes.BadCommandLine, pack, call);
            Assert.Contains("extract", message);
            Assert.Contains("pack", message);
        }

        foreach (string name in (string[])["a.v3d", "a.vcm", "a.tga", "a.txt", "sample.vfx"])
        {
            string path = _bench.Write(name, name == "a.tga" ? Samples.Read("atx", "wrong_size_32.tga") : "content"u8.ToArray());
            Refused(ExitCodes.Failed, path, "write", path, "--force", "--allow-errors", "--text-file", text);
            Refused(ExitCodes.Failed, path, "fix", path, "--force", "--codes", "ANY001");
        }
        string both = Table(Ammo);
        Refused(ExitCodes.BadCommandLine, both, "write", both, "--force");
        Refused(ExitCodes.BadCommandLine, both, "write", both, "--force", "--text-file", text, "--edits", "[]");
    }

    [Fact]
    public void Output_is_the_same_under_english_and_german_and_the_settings_stay()
    {
        byte[] settings = File.ReadAllBytes(_bench.SettingsPath);
        var before = CultureInfo.CurrentCulture;
        try
        {
            foreach (string[] more in (string[][])[[], ["--json"], ["--dry-run"], ["--dry-run", "--json"]])
                Assert.Equal(Run("en-US", more), Run("de-DE", more));
        }
        finally { CultureInfo.CurrentCulture = before; }
        Assert.Equal(settings, File.ReadAllBytes(_bench.SettingsPath));

        (CliRun, CliRun) Run(string culture, string[] more)
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            if (Directory.Exists(_bench.Backups)) Directory.Delete(_bench.Backups, recursive: true);
            string path = Table(Ammo.Replace("$HUD Icon Filename", "$HUD Icon Filenam", StringComparison.Ordinal) + string.Concat(Enumerable.Repeat("// long\r\n", 1500)));
            var write = _bench.Run(["write", path, "--force", "--edits", """[{"start":1200,"count":1,"lines":["// \u00e9"]}]""", .. more]);
            var fix = _bench.Run(["fix", path, "--force", "--codes", "TBL103", .. more]);
            Assert.Equal((ExitCodes.Success, ExitCodes.Success), (write.ExitCode, fix.ExitCode));
            return (write, fix);
        }
    }
}
