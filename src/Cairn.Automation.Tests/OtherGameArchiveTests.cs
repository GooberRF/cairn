using Cairn.Formats.Imaging;
using Cairn.Rfa.Formats.Legacy;
using Cairn.Snd;
using Cairn.Vfx.Rfe;
using Cairn.Vpp.Alpine;
using Cairn.Vpp.Ps2;
using Cairn.Vpp.XForge;

namespace Cairn.Automation.Tests;

/// <summary>The archives of the other games and of Alpine Faction from end to end: listed, their entries' conversions asked for, one converted, all converted.</summary>
public sealed class OtherGameArchiveTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    // ── Helpers ─────────────────────────────────────────────────────────────

    private JsonObject Json(int exit, params string[] args)
    {
        var run = _bench.Run([.. args, "--json", "--max-chars", "10000000"]);
        Assert.True(run.ExitCode == exit, $"exit {run.ExitCode}: {run.Output}");
        return run.Json;
    }

    private JsonObject Listed(string archive, string name) => Json(ExitCodes.Success, "list", archive)["entries"]!.AsArray().Single(e => e!["name"]!.ToString() == name)!.AsObject();

    private string Targets(string archive, string entry) =>
        string.Join(' ', Json(ExitCodes.Success, "conversions", archive, "--entry", entry)["conversions"]!.AsArray().Select(c => c!["target"]!.ToString()));

    /// <summary>That every target each entry has can be made, one entry at a time.</summary>
    private void AssertConverts(string archive, params (string Entry, string Targets)[] entries)
    {
        foreach (var (entry, targets) in entries)
        {
            Assert.Equal((entry, targets), (entry, Targets(archive, entry)));
            foreach (string target in targets.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string folder = _bench.File($"one/{Path.GetFileName(archive)}/{entry}-{target}");
                var json = Json(ExitCodes.Success, "convert", archive, "--entry", entry, "--to", target, "--out", folder);
                Assert.Equal((int)json["total"]!, Directory.GetFiles(folder).Length);
                Assert.True((int)json["total"]! > 0);
            }
        }
    }

    private string[] Batch(int exit, string archive, string target, params string[] more) =>
        [.. Json(exit, ["convert", archive, "--to", target, "--filter", "*", "--out", _bench.File("all-" + target), .. more])["results"]!.AsArray()
            .Where(r => r!["status"]!.ToString() != "skipped").Select(r => $"{r!["status"]} {r["name"]}")];

    private static BgraImage Picture()
    {
        var image = new BgraImage(16, 16);
        for (int i = 0; i < image.Pixels.Length; i++) image.Pixels[i] = (byte)(i * 5);
        return image;
    }

    // ── Red Faction II ──────────────────────────────────────────────────────

    /// <summary>A packed group with one entry of each type, the effect first.</summary>
    private (string Group, string Packfile) Group()
    {
        (string Name, byte[] Data)[] files =
        [
            ("blast.rfe", SyntheticRfe.Write(SyntheticRfe.Sample())), ("crate.rfm", SyntheticRf2Mesh.SampleStatic()), ("arm.rfc", SyntheticRf2Mesh.SampleCharacter()),
            ("swing.rfa", SyntheticRf2Clip.SampleSwing()), ("menu.peg", SyntheticPeg.Sample()),
        ];
        int offset = 0;
        var listed = new List<(string, int, int)>();
        using var data = new MemoryStream();
        foreach (var file in files)
        {
            listed.Add((file.Name, file.Data.Length, offset));
            data.Write(file.Data);
            offset += file.Data.Length;
        }
        return (_bench.Write("pc_media/Things.toc_group", VppHandlerTests.Toc("Things", [.. listed])), _bench.Write("pc_media/Things/Things.packfile", data.ToArray()));
    }

    [Fact]
    public void A_Red_Faction_II_group_converts_from_either_of_its_files()
    {
        var (group, packfile) = Group();
        // the .packfile starts with its first entry, here an effect: it is still an archive
        foreach (string archive in (string[])[group, packfile])
        {
            Assert.Equal(5, (int)Json(ExitCodes.Success, "list", archive)["total"]!);
            Assert.Contains("RF2", Listed(archive, "crate.rfm")["type"]!.ToString());
            AssertConverts(archive, ("blast.rfe", "vfx"), ("menu.peg", "tga"));
        }
        AssertConverts(group, ("crate.rfm", "v3m gltf glb"), ("arm.rfc", "v3c gltf glb"), ("swing.rfa", "rfa gltf glb"));
        Assert.Equal(["converted crate.rfm", "converted arm.rfc", "converted swing.rfa"], Batch(ExitCodes.Success, group, "glb"));
        Assert.Equal(["converted blast.rfe"], Batch(ExitCodes.Success, packfile, "vfx"));
    }

    [Fact]
    public void A_group_in_a_searched_folder_counts_once()
    {
        var (_, packfile) = Group();
        string folder = _bench.File("pc_media");
        string[] Names() => [.. Json(ExitCodes.Success, "list", folder, "--recursive", "--filter", "*.rfe")["entries"]!.AsArray().Select(e => e!["name"]!.ToString())];
        Assert.Single(Names());
        Assert.Equal(["converted blast.rfe"], Batch(ExitCodes.Success, folder, "vfx", "--recursive"));
        // with the group outside the folder the .packfile stands for it
        folder = Path.GetDirectoryName(packfile)!;
        Assert.Single(Names());
    }

    // ── PlayStation 2 ───────────────────────────────────────────────────────

    [Fact]
    public void A_PlayStation_2_packfile_converts()
    {
        string pack = _bench.Packfile("PS2_SUB.VPP", ("ps2_sub.peg", SyntheticPeg.Sample()), ("shot.vse", SyntheticSounds.OneShotVse()), ("song.vmu", SyntheticSounds.Music()));
        AssertConverts(pack, ("ps2_sub.peg", "tga"), ("shot.vse", "wav ogg"), ("song.vmu", "wav ogg"));
        Assert.Equal(["converted shot.vse", "converted song.vmu"], Batch(ExitCodes.Success, pack, "wav"));
        Assert.Equal(["converted ps2_sub.peg"], Batch(ExitCodes.Success, pack, "tga"));
    }

    [Fact]
    public void A_texture_pack_is_a_container_of_its_textures()
    {
        string pack = _bench.Write("in/menu.peg", SyntheticPeg.Sample());
        var names = Json(ExitCodes.Success, "list", pack)["entries"]!.AsArray().Select(e => e!["name"]!.ToString()).ToList();
        // the files its conversion makes: the animation as its frames and the .atx that plays them
        Assert.Equal(ExitCodes.Success, _bench.Run("convert", pack, "--to", "tga", "--out", _bench.File("tga")).ExitCode);
        var made = Directory.GetFiles(_bench.File("tga")).ToDictionary(f => Path.GetFileName(f), File.ReadAllBytes);
        Assert.Equal(made.Keys.Order(StringComparer.Ordinal), names.Order(StringComparer.Ordinal));
        Assert.Contains("wall.tga", names);

        Json(ExitCodes.Success, "extract", pack, "--filter", "*.tga", "--out", _bench.File("extracted"));
        foreach (string file in Directory.GetFiles(_bench.File("extracted"))) Assert.Equal(made[Path.GetFileName(file)], File.ReadAllBytes(file));

        AssertConverts(pack, ("wall.tga", "dds"));
        Assert.Equal((16, 16), ((int)Json(ExitCodes.Success, "inspect", pack, "--entry", "wall.tga")["details"]!["width"]!, (int)Json(ExitCodes.Success, "inspect", pack, "--entry", "wall.tga")["details"]!["height"]!));
        Assert.Contains("converted wall.tga", Batch(ExitCodes.Success, pack, "dds"));
        // itself it is still an image with a conversion, and in a folder one file
        Assert.Equal("image", Json(ExitCodes.Success, "conversions", pack)["format"]!.ToString());
        Assert.Equal(["menu.peg"], Json(ExitCodes.Success, "list", _bench.File("in"), "--recursive")["entries"]!.AsArray().Select(e => e!["name"]!.ToString()));
    }

    [Fact]
    public void A_texture_pack_that_cannot_be_read_ends_in_a_message()
    {
        byte[] bytes = SyntheticPeg.Sample();
        // the third texture gets a pixel format nobody knows
        bytes[32 + 2 * 64 + 4] = 99;
        string pack = _bench.Write("odd.peg", bytes);
        Assert.Equal(0, (int)Listed(pack, "sign.tga")["size"]!);
        var run = _bench.Run("convert", pack, "--entry", "sign.tga", "--to", "dds", "--out", _bench.File("odd"));
        Assert.NotEqual(ExitCodes.Success, run.ExitCode);
        Assert.Contains("sign.tga", run.Error);
        var cut = _bench.Run("list", _bench.Write("cut.peg", bytes[..40]));
        Assert.NotEqual(ExitCodes.Success, cut.ExitCode);
        Assert.DoesNotContain("unexpectedly", cut.Error);

        // inside a packfile it is converted there
        string outer = _bench.Packfile("outer.vpp", ("menu.peg", SyntheticPeg.Sample()));
        Assert.Equal(ExitCodes.Success, _bench.Run("convert", outer, "--entry", "menu.peg", "--to", "tga", "--out", _bench.File("outer")).ExitCode);
    }

    [Fact]
    public void Texture_packs_converted_together_keep_one_copy_of_a_shared_texture()
    {
        string pack = _bench.Packfile("two.vpp", ("a.peg", SyntheticPeg.Sample()), ("b.peg", SyntheticPeg.Sample()));
        var json = Json(ExitCodes.Success, "convert", pack, "--to", "tga", "--filter", "*", "--out", _bench.File("both"));
        Assert.Equal((1, 1), ((int)json["converted"]!, (int)json["skipped"]!));
        Assert.Equal((int)json["total"]!, Directory.GetFiles(_bench.File("both")).Length);
        Assert.Equal(ExitCodes.BadCommandLine, _bench.Run("convert", pack, "--to", "tga", "--filter", "*", "--out", _bench.File("none"), "--options", """{"textures":["gone.tga"]}""").ExitCode);
    }

    // ── N-Gage ──────────────────────────────────────────────────────────────

    [Fact]
    public void An_Ngage_archive_converts()
    {
        string archive = _bench.Write("in/redfaction.cfl", SyntheticNgage.Archive());
        AssertConverts(archive, ("flare.pcx", "dds"), ("item_healthpack.xff", "v3m gltf glb obj"), ("enemy_ug.xff", "v3c gltf glb obj"), ("level_01a.xff", "gltf glb obj v3m rfg"));
        Assert.Contains("converted flare.pcx", Batch(ExitCodes.Success, archive, "dds"));
        Assert.Equal(["converted level_01a.xff", "converted enemy_ug.xff", "converted item_healthpack.xff"], Batch(ExitCodes.Success, archive, "glb"));
        Assert.Equal(string.Empty, Targets(archive, "explosion.pr3"));
        Assert.Contains("13 entries", Listed(_bench.File("in"), "redfaction.cfl")["facts"]!.ToString());
    }

    // ── Alpine Faction ──────────────────────────────────────────────────────

    [Fact]
    public void An_Alpine_cache_pack_converts()
    {
        string cache = _bench.Write("in/map_thumbs.cache", SyntheticCachePack.Build(1, ("dm01.rfl", 1, PngEncoder.Encode(Picture())), ("dm02.rfl", 2, PngEncoder.Encode(Picture()))));
        string first = Json(ExitCodes.Success, "list", cache)["entries"]![0]!["name"]!.ToString();
        AssertConverts(cache, (first, "dds"));
        Assert.Equal(2, Batch(ExitCodes.Success, cache, "dds").Length);
        Assert.Contains("2 entries", Listed(_bench.File("in"), "map_thumbs.cache")["facts"]!.ToString());
    }

    // ── Files of this machine ───────────────────────────────────────────────

    [Fact]
    public void Real_archives_convert_when_they_are_configured()
    {
        var archives = new List<(string Path, string Filter, string Target)>();
        if (LocalPaths.Ps2Directory is { } ps2) archives.Add((Path.Combine(ps2, "PS2_SUB.VPP"), "miner*.rfc", "glb"));
        if (LocalPaths.NgageDirectory is { } ngage) archives.Add((Path.Combine(ngage, "redfaction.cfl"), "f*.pcx", "dds"));
        if (LocalPaths.Rf2GameDirectory is { } rf2) archives.Add((Path.Combine(rf2, "pc_media", "All_Levels", "All_Levels.packfile"), "bird*", "vfx"));
        foreach (var (path, filter, target) in archives.Where(a => File.Exists(a.Path)))
        {
            var json = Json(ExitCodes.Success, "convert", path, "--to", target, "--filter", filter, "--dry-run", "--out", _bench.File("real"));
            Assert.True((int)json["converted"]! > 0, path);
        }
        Assert.False(Directory.Exists(_bench.File("real")));
    }
}
