using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Cairn.Vpp.Alpine;
using Cairn.Vpp.Model;
using Cairn.Vpp.Validation;
using Cairn.Vpp.XForge;
using Microsoft.Win32.SafeHandles;

namespace Cairn.Automation.Tests;

/// <summary><c>pack</c>: a packfile from files or from another packfile, and what it refuses.</summary>
public sealed class PackCommandTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    private CliRun Pack(string target, params string[] more) => _bench.Run(["pack", "--out", _bench.File(target), "--json", "--max-chars", "10000000", .. more]);

    private JsonObject Packed(string target, params string[] more)
    {
        var run = Pack(target, more);
        Assert.True(run.ExitCode == ExitCodes.Success, run.Output + run.Error);
        return run.Json;
    }

    private string Refused(int exit, string target, params string[] more)
    {
        var run = Pack(target, more);
        Assert.True(run.ExitCode == exit, $"exit {run.ExitCode}: {run.Output}{run.Error}");
        string message = run.Json["error"]!["message"]!.ToString();
        Assert.Contains("othing was written", message);
        Assert.DoesNotContain("unexpectedly", message);
        return message;
    }

    private static byte[] Bytes(string text) => System.Text.Encoding.ASCII.GetBytes(text);

    private string File_(string name, string text) => _bench.Write(name, Bytes(text));

    private static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));

    /// <summary>The entries of a packfile, as "name=content".</summary>
    private static string[] Entries(string path) => [.. VppPackage.Open(path).Items.Select(i => $"{i.Name}={System.Text.Encoding.ASCII.GetString(i.Source.ReadAll())}")];

    private static string[] Names(JsonNode? list) => [.. list!.AsArray().Select(e => (e is JsonObject o ? o["name"] : e)!.ToString())];

    /// <summary>All files below the bench's folder with their content, to see that nothing changed.</summary>
    private string Everything() => string.Join('\n', Directory.GetFiles(_bench.Folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal).Select(f => $"{f} {Hash(f)}"));

    [Fact]
    public void A_packfile_holds_the_files_it_is_made_of()
    {
        string weapons = _bench.Write("in/weapons.tbl", Samples.Read("tbl", "weapons.tbl"));
        string tga = _bench.Write("in/sub/deeper/hazard.tga", Samples.Read("atx", "hazard_strip_00.tga"));
        string single = File_("other/readme.txt", "hello");
        // the same file twice is one file
        var json = Packed("new/mod.vpp", "--add", _bench.File("in"), "--add", single, "--add", tga);

        string path = _bench.File("new/mod.vpp");
        var package = VppPackage.Open(path);
        Assert.Equal(["hazard.tga", "weapons.tbl", "readme.txt"], package.Items.Select(i => i.Name));
        Assert.Equal([File.ReadAllBytes(tga), File.ReadAllBytes(weapons), Bytes("hello")], package.Items.Select(i => i.Source.ReadAll()));
        Assert.False(VppValidator.HasErrors(VppValidator.Validate(package)));
        Assert.Equal((3, true, true, false), (json["entries"]!.GetValue<int>(), json["changed"]!.GetValue<bool>(), json["created"]!.GetValue<bool>(), json["dryRun"]!.GetValue<bool>()));
        Assert.Equal((new FileInfo(path).Length, Hash(path)), (json["bytes"]!.GetValue<long>(), json["sha256"]!.ToString()));
        Assert.Equal(["hazard.tga", "weapons.tbl", "readme.txt"], Names(json["added"]));
        Assert.Equal(tga.Replace('\\', '/'), json["added"]![0]!["from"]!.ToString());
        Assert.Null(json["backup"]);
        Assert.Empty(_bench.BackupFiles);
        // it warns as the window does, and check says the same of the file
        Assert.Equal(["VPP009"], json["findings"]!.AsArray().Select(f => f!["code"]!.ToString()));
        Assert.Equal(_bench.Findings(path).Select(f => f.ToJsonString()), json["findings"]!.AsArray().Select(f => f!.ToJsonString()));

        // the other commands agree
        Assert.Equal(["hazard.tga", "weapons.tbl", "readme.txt"], _bench.Run("list", path, "--json").Json["entries"]!.AsArray().Select(e => e!["name"]!.ToString()));
        Assert.Equal(ExitCodes.Success, _bench.Run("extract", path, "--filter", "*", "--out", _bench.File("back")).ExitCode);
        Assert.Equal(File.ReadAllBytes(tga), File.ReadAllBytes(_bench.File("back/hazard.tga")));
        Assert.Equal(3, Directory.GetFiles(_bench.File("back")).Length);
    }

    [Fact]
    public void Entries_are_added_replaced_and_removed()
    {
        string start = _bench.Packfile("base.vpp", ("a.tbl", Bytes("1")), ("b.tbl", Bytes("2")), ("c.tbl", Bytes("3")));
        byte[] before = File.ReadAllBytes(start);
        string b = File_("in/B.tbl", "new"), d = File_("in/d.tbl", "4");
        var json = Packed("mod.vpp", "--base", start, "--add", b, "--add", d, "--remove", "A.TBL", "--clash", "replace");
        Assert.Equal(["b.tbl=new", "c.tbl=3", "d.tbl=4"], Entries(_bench.File("mod.vpp")));
        Assert.Equal((["d.tbl"], ["b.tbl"], ["a.tbl"], ["c.tbl"]), (Names(json["added"]), Names(json["replaced"]), Names(json["removed"]), Names(json["kept"])), Lists);
        Assert.Equal(before, File.ReadAllBytes(start));

        // removed first, so a removed name can be added
        Packed("two.vpp", "--base", start, "--add", b, "--remove", "b.tbl");
        Assert.Equal(["a.tbl=1", "c.tbl=3", "B.tbl=new"], Entries(_bench.File("two.vpp")));
        // nothing but the base is a copy of it
        Packed("copy.vpp", "--base", start);
        Assert.Equal(before, File.ReadAllBytes(_bench.File("copy.vpp")));

        Assert.Contains("no entry named 'gone.tbl'", Refused(ExitCodes.FileError, "x.vpp", "--base", start, "--remove", "gone.tbl"));
        Refused(ExitCodes.BadCommandLine, "x.vpp");
        Refused(ExitCodes.BadCommandLine, "x.vpp", "--add", b, "--remove", "a.tbl");
        Assert.Equal(ExitCodes.FileError, Pack("x.vpp", "--add", _bench.File("gone.tbl")).ExitCode);
        Assert.Equal(ExitCodes.FileError, Pack("x.vpp", "--base", _bench.File("gone.vpp"), "--add", b).ExitCode);
        Assert.False(File.Exists(_bench.File("x.vpp")));
    }

    private static readonly IEqualityComparer<(string[], string[], string[], string[])> Lists =
        EqualityComparer<(string[] A, string[] B, string[] C, string[] D)>.Create((x, y) => x.A.SequenceEqual(y.A) && x.B.SequenceEqual(y.B) && x.C.SequenceEqual(y.C) && x.D.SequenceEqual(y.D), _ => 0);

    [Fact]
    public void Two_files_of_one_name_follow_clash()
    {
        string start = _bench.Packfile("base.vpp", ("a.tbl", Bytes("base")));
        string one = File_("one/A.tbl", "one"), two = File_("two/a.tbl", "two"), b1 = File_("one/b.tbl", "b1"), b2 = File_("two/B.TBL", "b2");
        string[] inputs = ["--base", start, "--add", one, "--add", b1, "--add", two, "--add", b2];

        var fail = Pack("mod.vpp", inputs);
        Assert.Equal(ExitCodes.Failed, fail.ExitCode);
        Assert.Equal(["A.tbl", "a.tbl", "B.TBL"], Names(fail.Json["clashes"]));
        Assert.Equal(b1.Replace('\\', '/'), fail.Json["clashes"]![2]!["with"]!.ToString());
        Assert.Contains("in 'base.vpp' already", Refused(ExitCodes.Failed, "mod.vpp", [.. inputs, "--clash", "fail"]));
        Assert.False(File.Exists(_bench.File("mod.vpp")));

        var replace = Packed("mod.vpp", [.. inputs, "--clash", "replace"]);
        Assert.Equal(["a.tbl=two", "b.tbl=b2"], Entries(_bench.File("mod.vpp")));
        Assert.Equal(["b.tbl"], Names(replace["added"]));
        Assert.Equal(["a.tbl"], Names(replace["replaced"]));
        Assert.Equal(b2.Replace('\\', '/'), replace["added"]![0]!["from"]!.ToString());

        var keep = Packed("keep.vpp", [.. inputs, "--clash", "keep"]);
        Assert.Equal(["a.tbl=base", "b.tbl=b1"], Entries(_bench.File("keep.vpp")));
        Assert.Equal(["A.tbl", "a.tbl", "B.TBL"], Names(keep["leftOut"]));
        Assert.Equal(["a.tbl"], Names(keep["kept"]));

        // two in one folder tree
        Assert.Contains("one/A.tbl", Refused(ExitCodes.Failed, "x.vpp", "--add", _bench.File("one"), "--add", _bench.File("two")));
    }

    [Fact]
    public void Of_a_repeated_name_the_last_is_replaced_as_the_game_uses_it()
    {
        // the copies differ, so the packfile cannot be saved with both: as in the window
        string start = _bench.Packfile("base.vpp", ("a.tbl", Bytes("first")), ("b.tbl", Bytes("b")), ("A.TBL", Bytes("last")));
        string a = File_("in/a.tbl", "first"), c = File_("in/c.tbl", "c");
        Assert.Contains("VPP005", Refused(ExitCodes.Failed, "mod.vpp", "--base", start, "--add", c));
        // the last one becomes the same as the first, which is allowed
        Packed("mod.vpp", "--base", start, "--add", a, "--clash", "replace");
        Assert.Equal(["a.tbl=first", "b.tbl=b", "A.TBL=first"], Entries(_bench.File("mod.vpp")));
        // removing takes every copy
        var json = Packed("one.vpp", "--base", start, "--add", a, "--remove", "a.tbl");
        Assert.Equal(["b.tbl=b", "a.tbl=first"], Entries(_bench.File("one.vpp")));
        Assert.Equal(["a.tbl", "A.TBL"], Names(json["removed"]));
    }

    [Fact]
    public void Names_that_cannot_be_used_are_refused_or_warned_of_as_in_the_window()
    {
        foreach (var (name, code) in ((string, string)[])[(new string('x', 56) + ".tga", "VPP002"), ("\u0414.tga", "VPP003")])
        {
            string path = File_("in/" + name, "x");
            var run = Pack("mod.vpp", "--add", path);
            Assert.Equal(ExitCodes.Failed, run.ExitCode);
            Assert.Contains(code, run.Json["error"]!["message"]!.ToString());
            Assert.Contains(run.Json["findings"]!.AsArray(), f => f!["code"]!.ToString() == code);
            Assert.Equal([name], Names(run.Json["added"]));
            Assert.False(File.Exists(_bench.File("mod.vpp")));
        }
        // the game would not find it, but the window saves it
        string longName = new string('y', 28) + ".tga";
        var json = Packed("mod.vpp", "--add", File_("long/" + longName, "x"));
        Assert.Contains(json["findings"]!.AsArray(), f => f!["code"]!.ToString() == "VPP027" && f["location"]!["entry"]!.ToString() == longName);
        // a name that is stored otherwise is said
        var composed = Packed("nfc.vpp", "--add", File_("nfd/cafe\u0301.tga", "x"));
        Assert.Equal(["caf\u00E9.tga"], Names(composed["added"]));
        Assert.Contains("is packed as 'caf\u00E9.tga'", composed["notes"]![0]!.ToString());
        // the packfile's own name
        Assert.Contains(Packed(new string('z', 30) + ".vpp", "--add", File_("in/a.tbl", "x"))["findings"]!.AsArray(), f => f!["code"]!.ToString() == "VPP024");
    }

    [Fact]
    public void A_packfile_can_become_empty_but_an_empty_folder_is_no_input()
    {
        string start = _bench.Packfile("base.vpp", ("a.tbl", Bytes("1")));
        var json = Packed("empty.vpp", "--base", start, "--remove", "a.tbl");
        Assert.Equal((0, "VPP013"), (json["entries"]!.GetValue<int>(), json["findings"]![0]!["code"]!.ToString()));
        Assert.Empty(Entries(_bench.File("empty.vpp")));
        Directory.CreateDirectory(_bench.File("nothing/below"));
        Assert.Contains("no files", Refused(ExitCodes.Failed, "x.vpp", "--add", _bench.File("nothing")));
    }

    [Fact]
    public void A_packfile_is_changed_in_place_only_by_its_hash_and_is_kept()
    {
        string path = _bench.Packfile("mod.vpp", ("a.tbl", Bytes("1")), ("b.tbl", Bytes("2")));
        byte[] before = File.ReadAllBytes(path);
        string a = File_("in/a.tbl", "new");
        string[] edit = ["--base", path, "--add", a, "--clash", "replace"];
        Assert.Contains("--if-hash", Refused(ExitCodes.FileError, "mod.vpp", edit));
        Assert.Contains("has changed", Refused(ExitCodes.FileError, "mod.vpp", [.. edit, "--if-hash", new string('0', 64)]));
        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Empty(_bench.BackupFiles);

        var json = Packed("mod.vpp", [.. edit, "--if-hash", Hash(path)]);
        Assert.Equal(["a.tbl=new", "b.tbl=2"], Entries(path));
        Assert.Equal((true, false), (json["changed"]!.GetValue<bool>(), json["created"]!.GetValue<bool>()));
        Assert.Equal(before, File.ReadAllBytes(json["backup"]!.ToString()));
        Assert.Equal(json["backup"]!.ToString(), Assert.Single(_bench.BackupFiles).Replace('\\', '/'));
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(before)), json["sha256Before"]!.ToString());
        Assert.Equal(Hash(path), json["sha256"]!.ToString());

        // the same again changes nothing, and says so before too
        foreach (string[] more in (string[][])[["--dry-run"], []])
        {
            var again = Packed("mod.vpp", [.. edit, "--if-hash", Hash(path), .. more]);
            Assert.False(again["changed"]!.GetValue<bool>());
            Assert.Null(again["backup"]);
            Assert.Equal((0, 0, 0), (again["added"]!.AsArray().Count, again["replaced"]!.AsArray().Count, again["removed"]!.AsArray().Count));
            Assert.Equal(["a.tbl", "b.tbl"], Names(again["kept"]));
            string text = _bench.Run(["pack", "--out", path, .. edit, "--if-hash", Hash(path), .. more]).Output;
            Assert.Contains("Nothing to change", text);
            Assert.DoesNotContain("Replaced", text);
        }
        Assert.Single(_bench.BackupFiles);

        // without a base the old packfile's files do not go over, which is said
        var fresh = Packed("mod.vpp", "--add", a, "--force");
        Assert.Contains("has 2 entries, and none is taken over", fresh["notes"]![0]!.ToString());
        Assert.Equal(["a.tbl=new"], Entries(path));
        Assert.Equal(2, _bench.BackupFiles.Length);
        Assert.Empty(Directory.GetFiles(_bench.Folder, "*.tmp"));
    }

    [Fact]
    public void A_dry_run_plans_what_a_real_run_does()
    {
        string start = _bench.Packfile("base.vpp", ("a.tbl", Bytes("1")), ("b.tbl", Bytes("2")), ("c.tbl", Bytes("3")));
        string old = _bench.Packfile("old.vpp", ("z.tbl", Bytes("9")));
        File_("in/a.tbl", "new");
        File_("in/notes.txt", "n");
        foreach (string target in (string[])["new.vpp", "old.vpp"])
        {
            string[] call = ["--base", start, "--add", _bench.File("in"), "--remove", "b.tbl", "--clash", "replace", "--force"];
            string everything = Everything();
            var dry = Packed(target, [.. call, "--dry-run"]);
            Assert.Equal(everything, Everything());
            Assert.True(dry["dryRun"]!.GetValue<bool>());
            string text = _bench.Run(["pack", "--out", _bench.File(target), .. call, "--dry-run"]).Output;
            Assert.Contains($"Would {(target == "new.vpp" ? "create" : "change")}", text);
            Assert.Contains("Removed b.tbl", text);
            Assert.Contains("Kept c.tbl", text);
            Assert.Equal(everything, Everything());

            var real = Packed(target, call);
            foreach (string key in (string[])["path", "changed", "created", "bytes", "entries", "dataBytes", "added", "replaced", "removed", "kept", "findings"])
                Assert.Equal(real[key]!.ToJsonString(), dry[key]!.ToJsonString());
            Assert.Equal(dry.Select(p => p.Key), real.Select(p => p.Key).Where(k => k != "sha256Before"));
        }
        Assert.True(File.Exists(old));
    }

    [Fact]
    public void The_games_folder_and_archives_that_are_only_read_are_refused()
    {
        _bench.Write("game/RF.exe", [1]);
        string stock = _bench.Packfile("game/tables.vpp", ("a.tbl", Bytes("1")));
        byte[] before = File.ReadAllBytes(stock);
        string a = File_("in/a.tbl", "x");
        foreach (string target in (string[])["game/tables.vpp", "game/new.vpp", "game/mods/x/new.vpp"])
            Assert.Contains("the game's folder", Refused(ExitCodes.FileError, target, "--add", a, "--force"));
        Assert.Equal(before, File.ReadAllBytes(stock));
        // it can be the start of another, there or elsewhere
        Packed("game/user_maps/mine.vpp", "--base", stock, "--add", a, "--clash", "replace");
        Assert.Equal(["a.tbl=x"], Entries(_bench.File("game/user_maps/mine.vpp")));

        foreach (string kind in (string[])["x.cache", "x.toc_group", "x.packfile", "x.cfl", "x.peg"])
            foreach (string[] more in (string[][])[[], ["--force"], ["--dry-run"]])
                Assert.Contains("reads and never writes", Refused(ExitCodes.Failed, kind, ["--add", a, .. more]));
        Refused(ExitCodes.BadCommandLine, "x.zip", "--add", a);
        Refused(ExitCodes.BadCommandLine, "x", "--add", a);

        // the PlayStation 2 version's packfiles have the same name and layout: what they hold tells
        string ps2 = _bench.Packfile("ps2.vpp", ("a.tbl", Bytes("1")), ("maps.peg", Bytes("p")));
        Assert.Contains("does not write", Refused(ExitCodes.Failed, "ps2.vpp", "--base", ps2, "--remove", "maps.peg", "--force"));
        Assert.Contains("maps.peg", Refused(ExitCodes.Failed, "new.vpp", "--base", ps2));
        Assert.Contains("body.rfc", Refused(ExitCodes.Failed, "new.vpp", "--add", File_("in2/body.rfc", "x")));
        Packed("pc.vpp", "--base", ps2, "--remove", "maps.peg");
        Assert.False(File.Exists(_bench.File("new.vpp")));

        // something else under a packfile's name
        string fake = File_("fake.vpp", "not a packfile");
        Refused(ExitCodes.Failed, "fake.vpp", "--add", a, "--force");
        Assert.Equal("not a packfile", File.ReadAllText(fake));
        Assert.Equal(ExitCodes.Failed, Pack("new.vpp", "--base", fake, "--add", a).ExitCode);
        Assert.Empty(_bench.BackupFiles);
    }

    [Fact]
    public void An_archive_that_is_only_read_is_no_base()
    {
        string[] archives =
        [
            _bench.Write("game.cfl", SyntheticNgage.Archive()),
            _bench.Write("thumbs.cache", SyntheticCachePack.Build(1, ("dm01.rfl", 1, SyntheticCachePack.JpegHead()))),
            _bench.Write("pc_media/Levels.toc_group", VppHandlerTests.Toc("Levels", ("a.tga", 1, 0))),
        ];
        _bench.Write("pc_media/Levels/Levels.packfile", [1]);
        foreach (string archive in archives)
        {
            string message = Refused(ExitCodes.Failed, "new.vpp", "--base", archive);
            Assert.Contains("extract", message);
            Assert.Contains("--add", message);
        }
    }

    [Fact]
    public void A_packfile_is_not_put_into_itself()
    {
        string a = File_("mod/a.tbl", "x");
        Packed("mod/mod.vpp", "--add", _bench.File("mod"));
        Assert.Contains("is the packfile to write", Refused(ExitCodes.BadCommandLine, "mod/mod.vpp", "--add", _bench.File("mod"), "--force"));
        Assert.Contains("also given to --add", Refused(ExitCodes.BadCommandLine, "mod/mod.vpp", "--add", a, "--add", _bench.File("mod/mod.vpp"), "--force"));
    }

    [Fact]
    public void A_large_file_is_streamed()
    {
        const long Size = 300L << 20;
        string big = _bench.File("big.bik");
        using (var stream = File.Create(big)) stream.SetLength(Size);
        // on this thread: other tests run beside this one
        long before = GC.GetAllocatedBytesForCurrentThread();
        Packed("big.vpp", "--add", big);
        Packed("dry.vpp", "--base", _bench.File("big.vpp"), "--dry-run");
        long used = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(used < 64 << 20, $"{used:N0} bytes");
        Assert.Equal(Size, VppPackage.Open(_bench.File("big.vpp")).Items.Single().Size);
    }

    [Fact]
    public void More_than_the_format_holds_is_refused_before_anything_is_written()
    {
        // sparse, so that it takes no room: one entry larger than the game takes, and together more than a packfile holds
        var paths = new List<string>();
        for (int i = 0; i < 3; i++)
        {
            string path = _bench.File($"huge/{i}.bik");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var stream = File.Create(path);
            // a drive without such files would need the room
            if (!DeviceIoControl(stream.SafeFileHandle, 0x900C4, 0, 0, 0, 0, out _, 0)) return;
            stream.SetLength(0x60000001);
            paths.Add(path);
        }
        var run = Pack("huge.vpp", [.. paths.SelectMany(p => (string[])["--add", p])]);
        Assert.Equal(ExitCodes.Failed, run.ExitCode);
        string[] codes = [.. run.Json["findings"]!.AsArray().Select(f => f!["code"]!.ToString())];
        Assert.Contains("VPP006", codes);
        Assert.Contains("VPP007", codes);
        Assert.Contains("VPP008", codes);
        Assert.False(File.Exists(_bench.File("huge.vpp")));
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(SafeFileHandle file, uint code, nint input, uint inputSize, nint output, uint outputSize, out uint returned, nint overlapped);

    [Fact]
    public void A_table_is_taken_out_changed_and_put_back()
    {
        string pack = _bench.Packfile("mod.vpp", ("ammo.tbl", Bytes("#Ammo\r\n$Name: \"rivets\"\r\n$HUD Icon Filename: \"\"\r\n#End\r\n")), ("other.txt", Bytes("kept")));
        byte[] before = File.ReadAllBytes(pack);
        CliRun Ok(params string[] args)
        {
            var run = _bench.Run([.. args, "--json"]);
            Assert.True(run.ExitCode == ExitCodes.Success, string.Join(' ', args) + run.Output + run.Error);
            return run;
        }
        Ok("extract", pack, "--entries", "ammo.tbl", "--out", _bench.File("work"));
        string table = _bench.File("work/ammo.tbl");
        var read = Ok("read", table).Json;
        Ok("write", table, "--if-hash", read["sha256"]!.ToString(), "--edits", """[{"start":2,"count":1,"lines":["$Name: \"bolts\""]}]""");
        Assert.Empty(Ok("check", table, "--min-severity", "error").Json["findings"]!.AsArray());
        string sha = Ok("check", pack).Json["sha256"]!.ToString();
        string[] call = ["pack", "--out", pack, "--base", pack, "--add", table, "--clash", "replace", "--if-hash", sha];
        Assert.Equal(["ammo.tbl"], Names(Ok([.. call, "--dry-run"]).Json["replaced"]));
        Assert.Equal(before, File.ReadAllBytes(pack));
        var done = Ok(call).Json;
        Assert.Equal(before, File.ReadAllBytes(done["backup"]!.ToString()));
        Assert.Equal(["ammo.tbl=#Ammo\r\n$Name: \"bolts\"\r\n$HUD Icon Filename: \"\"\r\n#End\r\n", "other.txt=kept"], Entries(pack));
        Assert.Contains("bolts", Ok("read", pack, "--entry", "ammo.tbl").Output);
    }

    [Fact]
    public void Output_is_the_same_in_every_culture()
    {
        string start = _bench.Packfile("base.vpp", ("a.tbl", new byte[12345]), ("b.txt", Bytes("2")));
        string a = _bench.Write("in/a.tbl", new byte[54321]);
        string Run(string culture)
        {
            var before = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            try
            {
                string[] call = ["pack", "--out", _bench.File("new.vpp"), "--base", start, "--add", a, "--clash", "replace"];
                return _bench.Run([.. call, "--dry-run"]).Output + _bench.Run([.. call, "--dry-run", "--json"]).Output + _bench.Run(call[..^2]).Error;
            }
            finally { CultureInfo.CurrentCulture = before; }
        }
        Assert.Equal(Run("en-US"), Run("de-DE"));
    }

    [Fact]
    public void The_codes_of_a_mesh_import_are_explained()
    {
        MediaTestSupport.AssertRulesCover(new ModelHandler(), @"MI\d{3}", "modules/Rfa/Cairn.Rfa.Core/Interchange");
        var rule = _bench.Run("rules", "MI001", "--json").Json["rules"]![0]!;
        Assert.Equal(("model", "error"), (Assert.Single(rule["formats"]!.AsArray())!.ToString(), rule["severity"]!.ToString()));
        Assert.Contains("50 bones", rule["title"]!.ToString());
        Assert.NotNull(rule["help"]);
    }
}
