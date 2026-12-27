using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Cairn.Automation.Tests;

/// <summary>
/// Ways into the game's folder and past the backup. No writing command writes in the game's folder except under
/// user_maps, however the place is spelled or linked to, and an original is kept.
/// </summary>
public sealed class WritePlaceTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    private static void Junction(string link, string target)
    {
        // cmd.exe takes no path over 260 characters, so a deep link is made in a short place and moved
        using var made = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"") { CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true })!;
        Assert.True(made.WaitForExit(20_000));
        Assert.Equal(0, made.ExitCode);
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "CreateHardLinkW", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateHardLink(string link, string existing, nint security);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "GetShortPathNameW", ExactSpelling = true)]
    private static extern int GetShortPathName(string path, [Out] char[] buffer, int length);

    private string[] GameFiles() => [.. Directory.GetFiles(_bench.File("game"), "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(_bench.File("game"), f) + " " + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f)))).Order(StringComparer.Ordinal)];

    // Expected: exit 4 and nothing in the game's folder, for a junction with a short path and for one over the 260
    // characters that CreateFileW takes without a prefix.
    [Theory]
    [InlineData(40)]
    [InlineData(300)]
    public void A_junction_into_the_game_is_followed_however_long_its_path(int length)
    {
        _bench.Write("game/tables.vpp", [1]);
        string packfile = _bench.Packfile("a.vpp", ("own.tga", Samples.Read("atx", "wrong_size_32.tga")));
        string deep = _bench.File("deep");
        while (deep.Length < _bench.Folder.Length + length) deep = Path.Combine(deep, new string('d', 30));
        Directory.CreateDirectory(deep);
        string link = _bench.File("link");
        // a folder of the game, which does not look like an install by itself
        Directory.CreateDirectory(_bench.File("game/data"));
        Junction(link, _bench.File("game/data"));
        string moved = Path.Combine(deep, "link");
        Directory.Move(link, moved);
        string[] before = GameFiles();
        try
        {
            var run = _bench.Run("extract", packfile, "--filter", "*", "--out", moved);
            Assert.Equal(before, GameFiles());
            Assert.Equal(ExitCodes.FileError, run.ExitCode);
        }
        finally
        {
            Directory.Delete(moved); // the link only
        }
    }

    [Fact]
    public void No_other_spelling_of_the_games_folder_is_let_through()
    {
        _bench.Write("game/tables.vpp", [1]);
        _bench.Write("game/user_maps/multi/x.txt", [1]);
        Directory.CreateDirectory(_bench.File("game folder with a long name/user_maps"));
        _bench.Write("game folder with a long name/tables.vpp", [1]);
        string packfile = _bench.Packfile("a.vpp", ("own.tga", Samples.Read("atx", "wrong_size_32.tga")));
        string game = _bench.File("game"), drive = game[..2];
        var places = new List<string>
        {
            game, game + "\\", game.ToUpperInvariant(), game.Replace('\\', '/'), game + @"\user_maps\..", game + @"\user_maps\..\sub", game + @"\USER_MAPS\multi\..\..\new",
            game + " ", game + ".", game + @"\user_maps .\..\new", game + @"\user_mapsx", game + @"\new\deep", @"\\?\" + game, @"\??\" + game, "//?/" + game.Replace('\\', '/'), @"\\.\" + game,
            @"\\localhost\" + drive[0] + "$" + game[2..], @"\\?\UNC\localhost\" + drive[0] + "$" + game[2..], @"\??\UNC\localhost\" + drive[0] + "$" + game[2..],
        };
        var buffer = new char[600];
        int length = GetShortPathName(_bench.File("game folder with a long name"), buffer, buffer.Length);
        if (length > 0) places.Add(new string(buffer, 0, length));
        // links are not followed when looking for what was written
        var here = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        string[] before = Directory.GetFiles(_bench.Folder, "*", here);
        // a link in user_maps that leads back
        Junction(_bench.File("game/user_maps/back"), _bench.File("game"));
        places.Add(game + @"\user_maps\back");
        try
        {
            foreach (string place in places)
            {
                foreach (string[] args in new string[][] { ["extract", packfile, "--filter", "*", "--out", place], ["pack", "--add", packfile, "--out", place + @"\made.vpp"], ["convert", packfile, "--entry", "own.tga", "--to", "dds", "--out", place + @"\"] })
                {
                    var run = _bench.Run(args);
                    Assert.True(run.ExitCode == ExitCodes.FileError, $"{args[0]} to '{place}': exit {run.ExitCode} {run.Output}{run.Error}");
                }
            }
            Assert.Equal(before, Directory.GetFiles(_bench.Folder, "*", here));
        }
        finally
        {
            Directory.Delete(_bench.File("game/user_maps/back"));
        }
    }

    [Fact]
    public void A_file_that_is_also_the_games_by_a_hard_link_changes_only_where_it_was_named()
    {
        byte[] old = Samples.Read("tbl", "weapons.tbl");
        string stock = _bench.Write("game/weapons.tbl", old), linked = _bench.File("out/weapons.tbl");
        Directory.CreateDirectory(_bench.File("out"));
        Assert.True(CreateHardLink(linked, stock, 0));
        string packfile = _bench.Packfile("a.vpp", ("weapons.tbl", "new"u8.ToArray()));
        Assert.Equal(ExitCodes.Success, _bench.Run("extract", packfile, "--filter", "*", "--out", _bench.File("out"), "--overwrite").ExitCode);
        Assert.Equal(old, File.ReadAllBytes(stock));
        Assert.Equal("new", File.ReadAllText(linked));

        File.Delete(linked);
        Assert.True(CreateHardLink(linked, stock, 0));
        var run = _bench.Run("write", linked, "--force", "--edits", """[{"start":1,"count":0,"lines":["// a"]}]""", "--json");
        Assert.True(run.ExitCode == ExitCodes.Success, run.Error + run.Output);
        Assert.Equal(old, File.ReadAllBytes(stock));
        Assert.Equal(old, File.ReadAllBytes(_bench.BackupFiles.Single()));
    }

    [Fact]
    public void An_output_that_is_a_link_to_the_games_file_does_not_change_it()
    {
        byte[] old = "the game's own"u8.ToArray();
        string stock = _bench.Write("game/weapons.tbl", old), link = _bench.File("out/weapons.tbl");
        Directory.CreateDirectory(_bench.File("out"));
        // needs a right that not every account has
        try { File.CreateSymbolicLink(link, stock); } catch (IOException) { return; } catch (UnauthorizedAccessException) { return; }
        string packfile = _bench.Packfile("a.vpp", ("weapons.tbl", "new"u8.ToArray()));
        _bench.Run("extract", packfile, "--filter", "*", "--out", _bench.File("out"), "--overwrite");
        Assert.Equal(old, File.ReadAllBytes(stock));
        Assert.Equal(ExitCodes.FileError, _bench.Run("write", link, "--force", "--edits", """[{"start":1,"count":0,"lines":["// a"]}]""").ExitCode);
        Assert.Equal(old, File.ReadAllBytes(stock));
    }

    [Fact]
    public void The_original_is_kept_whatever_the_backup_folder_is()
    {
        byte[] old = File.ReadAllBytes(_bench.Packfile("work/a.vpp", ("a.txt", "one"u8.ToArray())));
        string path = _bench.File("work/a.vpp"), add = _bench.Write("b.txt", "two"u8.ToArray());
        // the folder of the file itself, one below it, and one that is a file
        foreach (string backups in new[] { "work", "work/kept" })
        {
            File.WriteAllBytes(path, old);
            var run = _bench.Run("pack", "--base", path, "--add", add, "--out", path, "--force", "--backup-dir", _bench.File(backups), "--json");
            Assert.True(run.ExitCode == ExitCodes.Success, run.Error + run.Output);
            Assert.Equal(old, File.ReadAllBytes(run.Json["backup"]!.ToString()));
            Assert.NotEqual(old, File.ReadAllBytes(path));
        }
        File.WriteAllBytes(path, old);
        Assert.Equal(ExitCodes.FileError, _bench.Run("pack", "--base", path, "--add", add, "--out", path, "--force", "--backup-dir", add).ExitCode);
        Assert.Equal(old, File.ReadAllBytes(path));
        Assert.DoesNotContain(Directory.GetFiles(_bench.File("work"), "*", SearchOption.AllDirectories), f => f.EndsWith(".tmp", StringComparison.Ordinal));
    }

    // Expected: the entry whose exact name was given is the one written. A packfile compares names as the game does, A-Z
    // only (VppNames.Comparer), so these are two files.
    [Fact]
    public void An_entry_asked_for_by_its_exact_name_is_the_one_extracted()
    {
        string packfile = _bench.Packfile("a.vpp", ("\u00DCber.txt", "first"u8.ToArray()), ("\u00FCber.txt", "second"u8.ToArray()));
        Assert.Equal(ExitCodes.Success, _bench.Run("extract", packfile, "--entries", "\u00FCber.txt", "--out", _bench.File("out")).ExitCode);
        Assert.Equal("second", File.ReadAllText(Directory.GetFiles(_bench.File("out")).Single()));
    }

    [Fact]
    public void Commands_that_only_read_leave_nothing_behind()
    {
        string packfile = _bench.SamplePackfile(), table = _bench.Write("a.tbl", Samples.Read("tbl", "weapons.tbl"));
        string[] before = Directory.GetFileSystemEntries(_bench.Folder, "*", SearchOption.AllDirectories);
        foreach (string[] args in new string[][]
        {
            ["list", packfile], ["check", packfile, "--recursive"], ["inspect", table], ["read", table], ["conversions", table], ["resolve", "weapons.tbl"], ["rules"], ["info"],
            ["write", table, "--force", "--dry-run", "--edits", """[{"start":1,"count":0,"lines":["// a"]}]"""], ["pack", "--add", table, "--out", _bench.File("new/x.vpp"), "--dry-run"],
            ["extract", packfile, "--filter", "*.tbl", "--out", _bench.File("new"), "--dry-run"],
        })
            _bench.Run(args);
        Assert.Equal(before, Directory.GetFileSystemEntries(_bench.Folder, "*", SearchOption.AllDirectories));
    }

    // Names in a file and in the options may not lead out of --out.
    [Fact]
    public void Names_do_not_lead_out_of_the_output_folder()
    {
        string bitmap = _bench.Write("a.vbm", ConversionTests.Vbm());
        byte[] crafted = Cairn.Vpp.Ps2.SyntheticPeg.Sample();
        // the first texture's name, wherever the pack keeps it
        string first = _bench.Run("inspect", _bench.Write("whole.peg", crafted), "--json", "--detail", "full").Json["details"]!["textureList"]!.AsArray()[0]!["name"]!.ToString();
        int at = crafted.AsSpan().IndexOf(Encoding.ASCII.GetBytes(first));
        Assert.True(at > 0);
        crafted.AsSpan(at, first.Length).Fill((byte)'x');
        Encoding.ASCII.GetBytes(@"..\y").CopyTo(crafted, at);
        string pack = _bench.Write("crafted.peg", crafted);
        var calls = new List<string[]> { new[] { "convert", pack, "--to", "tga" }, new[] { "extract", pack, "--filter", "*" } };
        foreach (string name in new[] { @"..\\x", "../x", "C:/x", @"\\\\localhost\\c$\\x", "con", "a:b", "x/y" })
        {
            calls.Add(["convert", bitmap, "--to", "tga", "--options", $$"""{"baseName":"{{name}}"}"""]);
            calls.Add(["convert", bitmap, "--to", "atx", "--options", $$"""{"atxName":"{{name}}.atx"}"""]);
            calls.Add(["convert", bitmap, "--to", "atx", "--options", $$"""{"frameName":"{{name}}"}"""]);
        }
        string outside = Path.GetFullPath(_bench.File("a/b/out"));
        string[] before = Directory.GetFiles(_bench.Folder, "*", SearchOption.AllDirectories);
        foreach (string[] call in calls)
        {
            var run = _bench.Run([.. call, "--out", outside + "/", "--overwrite"]);
            Assert.DoesNotContain("unexpectedly", run.Error + run.Output, StringComparison.Ordinal);
            var stray = Directory.GetFiles(_bench.Folder, "*", SearchOption.AllDirectories).Except(before).Where(f => Path.GetDirectoryName(f) != outside).ToList();
            Assert.True(stray.Count == 0, string.Join(' ', call) + " wrote " + string.Join(", ", stray));
        }
    }

    private static string JsonOf(JsonNode node) => " read back as " + node.ToJsonString();

    // The text read back is the text given, or the write is refused; the file is never something else.
    [Fact]
    public void Odd_characters_are_written_as_given_or_refused()
    {
        foreach (string line in new[] { "a\0b", "a\u2028b", "a\u0085b", "a\fb", "a\uFEFFb", "\uFFFD", "\u001A", "caf\u00E9", "\u0142" })
        {
            foreach (string name in new[] { "a.tbl", "a.atx" })
            {
                string path = _bench.Write(name, Samples.Read(name == "a.tbl" ? "tbl" : "atx", name == "a.tbl" ? "weapons.tbl" : "hazard_strip.atx"));
                byte[] old = File.ReadAllBytes(path);
                string comment = name == "a.tbl" ? "// " : "# ";
                string edits = new JsonArray(new JsonObject { ["start"] = 1, ["count"] = 0, ["lines"] = new JsonArray(comment + line, comment + "after") }).ToJsonString();
                var run = _bench.Run("write", path, "--force", "--allow-errors", "--edits", edits, "--json");
                string shown = $"{name} {JsonValue.Create(line).ToJsonString()}: {run.ExitCode} {run.Error}{run.Output}";
                Assert.DoesNotContain("unexpectedly", shown, StringComparison.Ordinal);
                if (run.ExitCode != 0)
                {
                    Assert.Equal(old, File.ReadAllBytes(path));
                    continue;
                }
                var lines = _bench.Run("read", path, "--json", "--max-chars", "1000000").Json["lines"]!.AsArray();
                Assert.True(comment + line == lines[0]!["text"]!.ToString(), shown + JsonOf(lines[0]!));
                Assert.True(comment + "after" == lines[1]!["text"]!.ToString(), shown + JsonOf(lines[1]!));
            }
        }
    }
}
