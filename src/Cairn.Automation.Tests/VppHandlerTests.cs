using System.Security.Cryptography;
using System.Text;
using Cairn.Vpp.Alpine;
using Cairn.Vpp.Model;
using Cairn.Vpp.Rf2;
using Cairn.Vpp.Validation;
using Cairn.Vpp.XForge;

namespace Cairn.Automation.Tests;

/// <summary>Packfiles and the archives read like them, through the commands and compared with the packfile module called directly.</summary>
public sealed class VppHandlerTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    private static string[] Codes(CliRun run) => [.. run.Json["findings"]!.AsArray().Select(f => f!["code"]!.ToString()).Order()];

    private static string[] Codes(IEnumerable<VppProblem> problems) => [.. problems.Select(p => p.Code).Order()];

    private static string[] Names(CliRun run) => [.. run.Json["entries"]!.AsArray().Select(e => e!["name"]!.ToString())];

    [Fact]
    public void Check_gives_the_validators_findings()
    {
        string pack = _bench.SamplePackfile();
        var problems = VppValidator.Validate(VppPackage.Open(pack));
        var run = _bench.Run("check", pack, "--json");
        Assert.NotEmpty(problems);
        Assert.Equal(Codes(problems), Codes(run));
        Assert.Equal(problems.Count(p => p.Severity == VppSeverity.Error), run.Json["counts"]!["error"]!.GetValue<int>());
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(pack))), run.Json["sha256"]!.ToString());
        Assert.Equal("vpp", run.Json["format"]!.ToString());

        var twice = run.Json["findings"]!.AsArray().Single(f => f!["code"]!.ToString() == "VPP005")!;
        Assert.Equal("VPP005@sample.vpp:WEAPONS.TBL", twice["id"]!.ToString());
        Assert.Equal("WEAPONS.TBL", twice["location"]!["entry"]!.ToString());
        Assert.Equal("sample.vpp", twice["file"]!.ToString());
        Assert.Null(twice["archive"]);
        Assert.Equal(problems.Single(p => p.Code == "VPP005").Message, twice["message"]!.ToString());
        // worst first
        Assert.Equal("error", run.Json["findings"]![0]!["severity"]!.ToString());
    }

    [Fact]
    public void A_damaged_packfile_is_a_finding_and_a_failed_inspect()
    {
        string pack = _bench.Write("damaged.vpp", File.ReadAllBytes(_bench.SamplePackfile())[..3000]);
        var check = _bench.Run("check", pack, "--json", "--fail-on", "error");
        Assert.Equal(ExitCodes.FindingsFound, check.ExitCode);
        Assert.Equal([CommonRules.Unreadable], Codes(check));
        Assert.Equal(ExitCodes.Failed, _bench.Run("inspect", pack).ExitCode);
        Assert.Equal(ExitCodes.Failed, _bench.Run("list", pack).ExitCode);
    }

    [Fact]
    public void A_folder_is_checked_with_its_packfiles_and_their_entries()
    {
        _bench.SamplePackfile("mod/a.vpp");
        _bench.SamplePackfile("mod/sub/b.vpp");
        _bench.Write("mod/readme.txt", "x"u8.ToArray());
        string folder = _bench.File("mod");
        var flat = _bench.Run("check", folder, "--json").Json;
        Assert.Equal(1, flat["files"]!.GetValue<int>());
        Assert.Null(flat["sha256"]);

        // entries of the same type as a taken file are found inside both packfiles
        var handlers = new HandlerRegistry([new VppHandler(), new FakeHandler { OnClaim = f => f.Extension == ".tbl" ? 5 : 0, OnCheck = (_, _) => [new("FAKE1", Severity.Info, "seen")] }]);
        var deep = _bench.Run(handlers, "check", folder, "--recursive", "--codes", "fake1", "--json").Json;
        Assert.Equal(6, deep["files"]!.GetValue<int>());
        var seen = deep["findings"]!.AsArray();
        Assert.Equal(["weapons.tbl", "WEAPONS.TBL", "weapons.tbl", "WEAPONS.TBL"], seen.Select(f => f!["file"]!.ToString()));
        Assert.EndsWith("/mod/a.vpp", seen[0]!["archive"]!.ToString());
        Assert.EndsWith("/mod/sub/b.vpp", seen[3]!["archive"]!.ToString());
        Assert.Contains(deep["notChecked"]!.AsArray(), n => n!["extension"]!.ToString() == ".txt" && n["files"]!.GetValue<int>() == 3);
        // a file in a sub-folder is named from the folder that was given
        var all = _bench.Run("check", folder, "--recursive", "--json").Json["findings"]!.AsArray();
        Assert.Contains(all, f => f!["file"]!.ToString() == "sub/b.vpp" && f["id"]!.ToString() == "VPP005@sub/b.vpp:WEAPONS.TBL");
    }

    [Fact]
    public void No_two_findings_of_a_check_have_one_id()
    {
        byte[] table = Encoding.Latin1.GetBytes("#Ammo\r\n$Name: \"a\"\r\n$HUD Icon Filenam: \"\"\r\n#End\r\n");
        _bench.Write("mod/one/ammo.tbl", table);
        _bench.Write("mod/two/ammo.tbl", table);
        _bench.Packfile("mod/a.vpp", ("ammo.tbl", table), ("ammo.tbl", table));
        var found = _bench.Run("check", _bench.File("mod"), "--recursive", "--codes", "TBL103", "--json").Json["findings"]!.AsArray();
        Assert.Equal(["TBL103@a.vpp/ammo.tbl:3:1", "TBL103@a.vpp/ammo.tbl:3:1#2", "TBL103@one/ammo.tbl:3:1", "TBL103@two/ammo.tbl:3:1"], found.Select(f => f!["id"]!.ToString()));

        // fix takes such an id for the file it is about, and for no other
        string path = _bench.File("mod/two/ammo.tbl"), id = found[3]!["fixes"]![0]!["id"]!.ToString();
        Assert.Equal("TBL103@two/ammo.tbl:3:1/0", id);
        Assert.Equal(ExitCodes.Failed, _bench.Run("fix", _bench.File("mod/one/ammo.tbl"), "--force", "--fix", id).ExitCode);
        Assert.Equal(ExitCodes.Success, _bench.Run("fix", path, "--force", "--fix", id).ExitCode);
        Assert.Contains("Filename", File.ReadAllText(path));
    }

    [Fact]
    public void A_packfile_inside_a_packfile_is_checked()
    {
        byte[] inner = File.ReadAllBytes(_bench.SamplePackfile("inner.vpp"));
        string outer = _bench.Packfile("outer.vpp", ("inner.vpp", inner), ("cut.vpp", inner[..3000]), ("pack.cache", "x"u8.ToArray()));
        var run = _bench.Run("check", outer, "--recursive", "--json");
        var found = run.Json["findings"]!.AsArray();
        string[] Of(string file) => [.. found.Where(f => f!["file"]!.ToString() == file).Select(f => f!["id"]!.ToString())];
        Assert.Contains("VPP005@inner.vpp:WEAPONS.TBL", Of("inner.vpp"));
        Assert.Contains(found, f => f!["file"]!.ToString() == "cut.vpp" && f["severity"]!.ToString() == "error");
        Assert.Equal(["MED002@pack.cache"], Of("pack.cache"));
        Assert.Contains(run.Json["notes"]!.AsArray(), n => n!.ToString().StartsWith("A packfile inside a packfile", StringComparison.Ordinal));
        Assert.Equal(6, _bench.Run("inspect", outer, "--entry", "inner.vpp", "--json").Json["details"]!["entries"]!.GetValue<int>());
    }

    [Fact]
    public void List_shows_a_packfiles_entries()
    {
        string pack = _bench.SamplePackfile();
        var package = VppPackage.Open(pack);
        var run = _bench.Run("list", pack, "--json");
        Assert.Equal(package.Items.Select(i => i.Name), Names(run));
        var image = run.Json["entries"]![0]!;
        Assert.Equal("64x64, 24-bit, uncompressed", image["facts"]!.ToString());
        Assert.Equal("Targa image", image["type"]!.ToString());
        Assert.Equal(package.Items[0].Size, image["size"]!.GetValue<long>());

        Assert.Equal(["weapons.tbl", "WEAPONS.TBL"], Names(_bench.Run("list", pack, "--json", "--filter", "*.TBL")));
        Assert.Equal(["hazard_strip_00.tga"], Names(_bench.Run("list", pack, "--json", "--filter", "STRIP")));
        var page = _bench.Run("list", pack, "--json", "--offset", "2", "--limit", "3");
        Assert.Equal(["sample_figure.v3c", "notes.txt", "WEAPONS.TBL"], Names(page));
        Assert.Equal(6, page.Json["total"]!.GetValue<int>());
        Assert.Equal("--offset 5", page.Json["next"]!.ToString());
        Assert.Empty(Names(_bench.Run("list", pack, "--json", "--offset", "99")));
    }

    [Fact]
    public void List_shows_a_folder()
    {
        _bench.SamplePackfile("mod/a.vpp");
        _bench.Write("mod/sub/b.txt", "x"u8.ToArray());
        string folder = _bench.File("mod");
        Assert.Equal(["sub", "a.vpp"], Names(_bench.Run("list", folder, "--json")));
        var deep = _bench.Run("list", folder, "--recursive", "--json");
        Assert.Equal(["a.vpp", "hazard_strip_00.tga", "weapons.tbl", "sample_figure.v3c", "notes.txt", "WEAPONS.TBL", "empty.wav", "sub/b.txt"], Names(deep));
        Assert.Equal("vpp", deep.Json["entries"]![0]!["format"]!.ToString());
        Assert.Equal("packfile, 6 entries", deep.Json["entries"]![0]!["facts"]!.ToString());
        Assert.EndsWith("/mod/a.vpp", deep.Json["entries"]![1]!["archive"]!.ToString());
        Assert.Equal(ExitCodes.Failed, _bench.Run("list", _bench.File("mod/sub/b.txt")).ExitCode);
    }

    [Fact]
    public void An_entry_goes_to_the_handler_that_claims_it()
    {
        string pack = _bench.SamplePackfile();
        FileInput? given = null;
        var handlers = new HandlerRegistry([new VppHandler(), new FakeHandler
        {
            OnClaim = f => f.Extension == ".v3c" && Encoding.ASCII.GetString(f.Head(4)) == "MCFR" ? Claims.Recognised : 0,
            OnCheck = (f, s) =>
            {
                given = f;
                // the other entries of the packfile come first in the lookup
                Assert.Equal("sample.vpp", s.ResolverFor(f).Resolve("notes.txt")?.DisplayLocation);
                Assert.Equal("not loaded"u8.ToArray(), s.ResolverFor(f).Resolve("notes.txt")!.ReadAllBytes());
                return [new("FAKE1", Severity.Warning, "one") { Location = new() { ["bone"] = 2, ["key"] = null } }, new("FAKE1", Severity.Warning, "two") { Location = new() { ["bone"] = 2 } }];
            },
        }]);
        var inspect = _bench.Run(handlers, "inspect", pack, "--entry", "SAMPLE_FIGURE.v3c", "--detail", "brief", "--json").Json;
        Assert.Equal("fake", inspect["format"]!.ToString());
        Assert.Equal("Brief", inspect["details"]!["detail"]!.ToString());
        Assert.Equal("sample_figure.v3c", inspect["name"]!.ToString());
        byte[] bytes = Samples.Read("rfa", "sample_figure.v3c");
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), inspect["sha256"]!.ToString());

        var check = _bench.Run(handlers, "check", pack, "--entry", "sample_figure.v3c", "--json").Json;
        Assert.Equal(bytes, given!.ReadAll());
        Assert.Equal(pack, given.ArchivePath);
        Assert.Null(given.DiskPath);
        Assert.Equal(["FAKE1@sample_figure.v3c:2", "FAKE1@sample_figure.v3c:2#2"], check["findings"]!.AsArray().Select(f => f!["id"]!.ToString()));
        Assert.Equal("sample_figure.v3c", check["entry"]!.ToString());
        Assert.EndsWith("/sample.vpp", check["findings"]![0]!["archive"]!.ToString());
    }

    [Fact]
    public void An_entry_no_handler_takes_still_has_its_facts()
    {
        string pack = _bench.SamplePackfile();
        var inspect = _bench.Run("inspect", pack, "--entry", "notes.txt", "--json").Json;
        Assert.Null(inspect["format"]);
        Assert.Equal("Text", inspect["type"]!.ToString());
        Assert.Equal("Not loaded by the game", inspect["details"]!["Game"]!.ToString());
        Assert.Equal(ExitCodes.Failed, _bench.Run("check", pack, "--entry", "notes.txt").ExitCode);
    }

    [Fact]
    public void Of_two_entries_with_one_name_the_last_is_used_as_in_the_game()
    {
        string pack = _bench.SamplePackfile();
        var inspect = _bench.Run("inspect", pack, "--entry", "weapons.tbl", "--json").Json;
        Assert.Equal("WEAPONS.TBL", inspect["name"]!.ToString());
        Assert.Equal(7, inspect["size"]!.GetValue<int>());
    }

    [Fact]
    public void An_archive_in_a_packfile_has_to_be_extracted()
    {
        string pack = _bench.Packfile("outer.vpp", ("inner.cache", File.ReadAllBytes(_bench.SamplePackfile())[4..]));
        var run = _bench.Run("inspect", pack, "--entry", "inner.cache");
        Assert.Equal(ExitCodes.Failed, run.ExitCode);
        Assert.Contains("Extract it first", run.Error);
        Assert.Equal(["MED002", "VPP009"], Codes(_bench.Run("check", pack, "--recursive", "--json")).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Inspect_describes_a_packfile()
    {
        string pack = _bench.SamplePackfile();
        var brief = _bench.Run("inspect", pack, "--detail", "brief", "--json").Json["details"]!.AsObject();
        Assert.Equal("packfile", brief["kind"]!.ToString());
        Assert.Equal(6, brief["entries"]!.GetValue<int>());
        Assert.Null(brief["types"]);
        var full = _bench.Run("inspect", pack, "--detail", "full", "--json").Json["details"]!;
        Assert.Equal(6, full["contents"]!.AsArray().Count);
        Assert.Contains(full["types"]!.AsArray(), t => t!["extension"]!.ToString() == ".tbl" && t["count"]!.GetValue<int>() == 2);
    }

    [Fact]
    public void Cache_packs_are_read()
    {
        string path = _bench.Write("map_thumbs.cache", SyntheticCachePack.Build(1, ("dm01.rfl", 1, SyntheticCachePack.JpegHead()), ("empty", 2, [])));
        Assert.Equal(["dm01.rfl.jpg", "empty"], Names(_bench.Run("list", path, "--json")));
        Assert.Equal(Codes(CachePacks.Validate(CachePacks.Open(path))), Codes(_bench.Run("check", path, "--json")));
        var details = _bench.Run("inspect", path, "--json").Json["details"]!;
        Assert.Equal("Alpine Faction cache pack", details["kind"]!.ToString());
        Assert.True(details["readOnly"]!.GetValue<bool>());
        Assert.Equal("2", details["facts"]!["Entries"]!.ToString());
    }

    [Fact]
    public void Ngage_archives_are_read()
    {
        string path = _bench.Write("redfaction.cfl", SyntheticNgage.Archive());
        var package = CflArchives.Open(path);
        Assert.Equal(package.Items.Select(i => i.Name), Names(_bench.Run("list", path, "--json")));
        Assert.Equal(Codes(CflArchives.Validate(package)), Codes(_bench.Run("check", path, "--json")));
        var entry = _bench.Run("inspect", path, "--entry", "flare.pcx", "--json").Json;
        Assert.Equal(package.Find("flare.pcx")!.Size, entry["size"]!.GetValue<long>());
        Assert.Equal("N-Gage archive", _bench.Run("inspect", path, "--json").Json["details"]!["kind"]!.ToString());
    }

    [Fact]
    public void Red_Faction_II_groups_are_read_from_either_file()
    {
        byte[] data = Samples.Read("atx", "wrong_size_32.tga");
        string group = _bench.Write("pc_media/Levels.toc_group", Toc("Levels", ("a.tga", data.Length, 0), ("empty.peg", 0, data.Length)));
        string packfile = _bench.Write("pc_media/Levels/Levels.packfile", data);
        foreach (string path in (string[])[group, packfile])
        {
            Assert.Equal(["a.tga", "empty.peg"], Names(_bench.Run("list", path, "--json")));
            Assert.Equal(Codes(Rf2Packfiles.Validate(Rf2Packfiles.Open(group))), Codes(_bench.Run("check", path, "--json")));
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(data)), _bench.Run("inspect", path, "--entry", "a.tga", "--json").Json["sha256"]!.ToString());
        }
        File.Delete(group);
        Assert.Contains("Levels.toc_group", _bench.Run("list", packfile).Error);
    }

    /// <summary>A packed group's list file.</summary>
    internal static byte[] Toc(string group, params (string Name, int Size, int Offset)[] files)
    {
        using var stream = new MemoryStream();
        void Text(string s) => stream.Write([.. Encoding.ASCII.GetBytes(s), 0]);
        void U32(int v) => stream.Write(BitConverter.GetBytes(v));
        Text(group);
        Text($@"pc_media\{group}\");
        U32(2);
        U32(1);
        Text($@"pc_media\{group}\{group}.packfile");
        U32(files.Length);
        foreach (var (name, size, offset) in files)
        {
            Text(name);
            U32(size);
            U32(offset);
        }
        return stream.ToArray();
    }

    [Fact]
    public void Every_rule_the_packfile_module_has_is_explained()
    {
        var rules = _bench.Run("rules", "--json", "--max-chars", "1000000").Json["rules"]!.AsArray().ToDictionary(r => r!["code"]!.ToString(), r => r!);
        foreach (var (code, title) in VppValidator.Rules.Concat(Rf2Packfiles.Rules).Concat(CachePacks.Rules).Concat(CflArchives.Rules))
            Assert.Equal(title, rules[code]["title"]!.ToString());
        Assert.Equal("error", rules["VPP006"]["severity"]!.ToString());
        Assert.Equal("warning", rules["CFL002"]["severity"]!.ToString());
        Assert.Contains("1.5 GB", rules["VPP006"]["help"]!.ToString());
        Assert.Contains(CommonRules.Unreadable, rules.Keys);
        Assert.Equal(1, _bench.Run("rules", "vpp005", "--json").Json["total"]!.GetValue<int>());
        Assert.Equal(ExitCodes.Failed, _bench.Run("rules", "NONE").ExitCode);
    }
}
