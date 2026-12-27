using System.Globalization;
using System.Text;
using Cairn.Formats.Audio;
using Cairn.Formats.Imaging;
using Cairn.Rfa.Formats.Legacy;
using Cairn.Snd;
using Cairn.Vfx.Rfe;

namespace Cairn.Automation.Tests;

/// <summary><c>convert</c> with <c>--entries</c> or <c>--filter</c>: many files of a packfile or folder to one target.</summary>
public sealed class BatchConversionTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    // ── Helpers ─────────────────────────────────────────────────────────────

    private CliRun Raw(string path, string to, params string[] more) =>
        _bench.Run(["convert", path, "--to", to, "--out", _bench.File("out"), .. more]);

    private JsonObject Batch(int exit, string path, string to, params string[] more)
    {
        var run = Raw(path, to, ["--json", "--max-chars", "10000000", .. more]);
        Assert.True(run.ExitCode == exit, $"exit {run.ExitCode}: {run.Output}");
        Assert.DoesNotContain("unexpectedly", run.Output, StringComparison.Ordinal);
        return run.Json;
    }

    private string Refused(int exit, string path, string to, params string[] more)
    {
        var before = Written();
        var run = Raw(path, to, more);
        Assert.True(run.ExitCode == exit, $"exit {run.ExitCode}: {run.Error}{run.Output}");
        Assert.Equal(before, Written());
        return run.Error;
    }

    /// <summary>Each result as "status name: files".</summary>
    private static string[] Results(JsonObject json) =>
        [.. json["results"]!.AsArray().Select(r => $"{r!["status"]} {r["name"]}: {string.Join(' ', r["files"]!.AsArray().Select(f => Path.GetFileName(f!["path"]!.ToString())))}".TrimEnd())];

    private static JsonObject Result(JsonObject json, string name) => json["results"]!.AsArray().Single(r => r!["name"]!.ToString() == name)!.AsObject();

    private string[] Written(string folder = "out") => Directory.Exists(_bench.File(folder))
        ? [.. Directory.GetFiles(_bench.File(folder), "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(_bench.File(folder), f)).Order(StringComparer.Ordinal)] : [];

    private static BgraImage Picture(int width, int height, byte shade)
    {
        var image = new BgraImage(width, height);
        for (int i = 0; i < image.Pixels.Length; i++) image.Pixels[i] = (byte)(i * 7 + shade);
        return image;
    }

    private static byte[] Tga(byte shade = 0) => TgaWriter.Write(Picture(16, 16, shade), includeAlpha: true);

    /// <summary>Images, two of which make the same file, one that is damaged, and a table.</summary>
    private string Mixed(string name = "mixed.vpp") => _bench.Packfile(name,
        ("rock.tga", Tga()), ("rock.png", PngEncoder.Encode(Picture(16, 16, 9))), ("wall.tga", Tga(3)), ("broken.tga", Tga()[..200]),
        ("weapons.tbl", Samples.Read("tbl", "weapons.tbl")));

    // ── A packfile ──────────────────────────────────────────────────────────

    [Fact]
    public void One_failure_leaves_the_whole_batch_unwritten()
    {
        var json = Batch(ExitCodes.Failed, Mixed(), "dds", "--filter", "*");
        Assert.Equal(["failed broken.tga:", "notWritten rock.tga:", "notWritten wall.tga:", "skipped rock.png:", "skipped weapons.tbl:"], Results(json));
        Assert.Equal((5, 0, 2, 1, 2, 0), ((int)json["sources"]!, (int)json["converted"]!, (int)json["skipped"]!, (int)json["failed"]!, (int)json["notWritten"]!, (int)json["total"]!));
        Assert.Contains("broken.tga", Result(json, "broken.tga")["reason"]!.ToString());
        Assert.Contains("'rock.tga' makes rock.dds too", Result(json, "rock.png")["reason"]!.ToString());
        Assert.Contains("weapons", Result(json, "weapons.tbl")["name"]!.ToString());
        Assert.Empty(Written());
        Assert.Contains("nothing was written (--keep-going writes the rest)", Raw(Mixed(), "dds", "--filter", "*").Output);
    }

    [Fact]
    public void Keep_going_writes_the_rest_and_still_fails()
    {
        string pack = Mixed();
        var json = Batch(ExitCodes.Failed, pack, "dds", "--filter", "*", "--keep-going");
        Assert.Equal(["failed broken.tga:", "converted rock.tga: rock.dds", "converted wall.tga: wall.dds", "skipped rock.png:", "skipped weapons.tbl:"], Results(json));
        Assert.Null(json["notWritten"]);
        Assert.Equal(["rock.dds", "wall.dds"], Written());
        Assert.Equal(json["bytes"]!.GetValue<long>(), Directory.GetFiles(_bench.File("out")).Sum(f => new FileInfo(f).Length));
        // each is what converting it alone makes
        Assert.Equal(ExitCodes.Success, _bench.Run("convert", pack, "--entry", "wall.tga", "--to", "dds", "--out", _bench.File("one")).ExitCode);
        Assert.Equal(File.ReadAllBytes(_bench.File("one/wall.dds")), File.ReadAllBytes(_bench.File("out/wall.dds")));
    }

    [Fact]
    public void A_filter_or_names_choose_the_files()
    {
        string pack = Mixed();
        Assert.Equal(["converted wall.tga: wall.dds"], Results(Batch(ExitCodes.Success, pack, "dds", "--filter", "w*.tga")));
        Assert.Equal(["converted rock.png: rock.dds"], Results(Batch(ExitCodes.Success, pack, "dds", "--entries", "ROCK.PNG")));
        // a file that is named is expected to convert, one that matches is not
        Assert.Equal(["failed weapons.tbl:", "notWritten wall.tga:"], Results(Batch(ExitCodes.Failed, pack, "dds", "--entries", "wall.tga", "--entries", "weapons.tbl", "--overwrite")));
        Assert.Contains("'gone.tga'", Refused(ExitCodes.FileError, pack, "dds", "--entries", "wall.tga", "--entries", "gone.tga"));
        Assert.Contains("matches 'zz*'", Refused(ExitCodes.Failed, pack, "dds", "--filter", "zz*"));
        Assert.Contains("The targets are", Refused(ExitCodes.BadCommandLine, pack, "nonsense", "--filter", "*.tga"));
    }

    [Fact]
    public void The_packfile_says_which_entry_a_name_means()
    {
        // a packfile tells these apart, Windows does not
        string pack = _bench.Packfile("a.vpp", ("\u00DCber.tga", Tga()), ("\u00FCber.tga", Tga(3)), ("rock.tga", Tga(1)), ("ROCK.TGA", Tga(2)));
        foreach (var (name, shade) in (IEnumerable<(string, byte)>)[("\u00DCber.tga", 0), ("\u00FCber.tga", 3)])
        {
            var json = Batch(ExitCodes.Success, pack, "dds", "--entries", name, "--overwrite");
            Assert.Equal([$"converted {name}: {Path.ChangeExtension(name, ".dds")}"], Results(json));
            Assert.DoesNotContain(Result(json, name)["findings"]!.AsArray(), f => f!["code"]!.ToString() == "CLI021");
            string alone = _bench.Write($"alone{shade}/x.tga", Tga(shade));
            Assert.Equal(ExitCodes.Success, _bench.Run("convert", alone, "--to", "dds", "--out", _bench.File($"alone{shade}/")).ExitCode);
            Assert.Equal(File.ReadAllBytes(_bench.File($"alone{shade}/x.dds")), File.ReadAllBytes(_bench.File("out/\u00FCber.dds")));
        }
        // one that is not there is missing, though the other case is
        string one = _bench.Packfile("one.vpp", ("\u00DCber.tga", Tga()));
        Assert.Contains("'\u00FCber.tga'", Refused(ExitCodes.FileError, one, "dds", "--entries", "\u00DCber.tga", "--entries", "\u00FCber.tga", "--overwrite"));
        // both make one file: the second is left out and said, as for any two files that do
        var both = Batch(ExitCodes.Success, pack, "dds", "--entries", "\u00FCber.tga", "--entries", "\u00DCber.tga", "--overwrite");
        Assert.Equal(["converted \u00DCber.tga: \u00DCber.dds", "skipped \u00FCber.tga:"], Results(both));
        Assert.Contains("'\u00DCber.tga' makes", Result(both, "\u00FCber.tga")["reason"]!.ToString());
        // a filter tells them apart too
        var filtered = Batch(ExitCodes.Success, pack, "dds", "--filter", "*ber.tga", "--overwrite");
        Assert.Equal(Results(both), Results(filtered));
        Assert.DoesNotContain(Result(filtered, "\u00DCber.tga")["findings"]!.AsArray(), f => f!["code"]!.ToString() == "CLI021");
        Assert.Equal(["converted ROCK.TGA: ROCK.dds"], Results(Batch(ExitCodes.Success, pack, "dds", "--filter", "rock.*", "--overwrite")));
        File.Delete(_bench.File("out/ROCK.dds"));

        // of a repeated name the last copy is the one
        var repeated = Batch(ExitCodes.Success, pack, "dds", "--entries", "rock.tga");
        Assert.Equal(["converted ROCK.TGA: ROCK.dds"], Results(repeated));
        var finding = Assert.Single(Result(repeated, "ROCK.TGA")["findings"]!.AsArray(), f => f!["code"]!.ToString() == "CLI021")!;
        Assert.Contains("the game uses the last one", finding["message"]!.ToString());
        string last = _bench.Write("last/x.tga", Tga(2));
        Assert.Equal(ExitCodes.Success, _bench.Run("convert", last, "--to", "dds", "--out", _bench.File("last/")).ExitCode);
        Assert.Equal(File.ReadAllBytes(_bench.File("last/x.dds")), File.ReadAllBytes(_bench.File("out/ROCK.dds")));
    }

    [Fact]
    public void An_entry_whose_name_holds_a_slash_is_named_with_either_kind()
    {
        string pack = _bench.Packfile("slash.vpp", ("xyzup.tga", Tga()));
        byte[] bytes = File.ReadAllBytes(pack);
        Assert.Equal("xyzup.tga", Encoding.ASCII.GetString(bytes, 2048, 9));
        "sb\\"u8.CopyTo(bytes.AsSpan(2048));
        File.WriteAllBytes(pack, bytes);
        // found, and then refused for its name
        foreach (string name in (string[])["sb\\up.tga", "SB/up.tga"])
            Assert.Equal(["failed sb\\up.tga:"], Results(Batch(ExitCodes.Failed, pack, "dds", "--entries", name)));
    }

    [Fact]
    public void Half_a_batch_is_a_bad_command_line()
    {
        string pack = Mixed();
        foreach (string[] wrong in (string[][])[["--entries", "wall.tga", "--filter", "*"], ["--entry", "wall.tga", "--filter", "*"], ["--recursive"], ["--keep-going", "--entry", "wall.tga"]])
            Refused(ExitCodes.BadCommandLine, pack, "dds", wrong);
        Assert.Contains("--filter *", Refused(ExitCodes.BadCommandLine, _bench.Folder, "dds"));
        Assert.Contains("--entries or --filter", Refused(ExitCodes.Failed, pack, "dds"));
        Refused(ExitCodes.BadCommandLine, pack, "dds", "--filter", "*.tga", "--options", """{"nonsense":1}""");
    }

    [Fact]
    public void A_dry_run_shows_the_final_names_and_writes_nothing()
    {
        string pack = Mixed();
        string[] call = ["--filter", "*", "--keep-going"];
        var dry = Batch(ExitCodes.Failed, pack, "dds", [.. call, "--dry-run"]);
        Assert.Empty(Written());
        Assert.Contains("Would convert rock.tga", Raw(pack, "dds", [.. call, "--dry-run"]).Output);
        var run = Batch(ExitCodes.Failed, pack, "dds", call);
        dry["dryRun"] = false;
        Assert.Equal(run.ToJsonString(), dry.ToJsonString());
    }

    [Fact]
    public void Files_that_exist_and_the_size_limit_hold_for_the_whole_batch()
    {
        string pack = Mixed();
        _bench.Write("out/wall.dds", [1]);
        // as for one file, what is there already is a matter of files and not of the conversion
        Assert.Equal(["failed wall.tga:", "notWritten rock.tga:"], Results(Batch(ExitCodes.FileError, pack, "dds", "--entries", "rock.tga", "--entries", "wall.tga")));
        Assert.Equal(["wall.dds"], Written());
        Assert.Equal(["converted rock.tga: rock.dds", "converted wall.tga: wall.dds"], Results(Batch(ExitCodes.Success, pack, "dds", "--entries", "rock.tga", "--entries", "wall.tga", "--overwrite")));
        Assert.True(new FileInfo(_bench.File("out/wall.dds")).Length > 1);

        long one = new FileInfo(_bench.File("out/wall.dds")).Length;
        Directory.Delete(_bench.File("out"), recursive: true);
        Refused(ExitCodes.Failed, pack, "dds", "--entries", "rock.tga", "--entries", "wall.tga", "--max-output-bytes", $"{one}");
        Assert.Equal(["failed wall.tga:", "converted rock.tga: rock.dds"],
            Results(Batch(ExitCodes.Failed, pack, "dds", "--entries", "rock.tga", "--entries", "wall.tga", "--max-output-bytes", $"{one}", "--keep-going")));
        Assert.Equal(["rock.dds"], Written());
    }

    [Fact]
    public void An_unsafe_entry_name_fails_and_is_not_written()
    {
        // the packfile writer refuses the name, so it goes into the table afterwards
        string pack = _bench.Packfile("unsafe.vpp", ("wall.tga", Tga()), ("xyzup.tga", Tga()));
        byte[] bytes = File.ReadAllBytes(pack);
        Assert.Equal("xyzup.tga", Encoding.ASCII.GetString(bytes, 2048 + 64, 9));
        "..\\"u8.CopyTo(bytes.AsSpan(2048 + 64));
        File.WriteAllBytes(pack, bytes);
        var json = Batch(ExitCodes.Failed, pack, "dds", "--filter", "*", "--keep-going");
        Assert.Equal(1, (int)json["failed"]!);
        Assert.Equal(["wall.dds"], Written());
        Assert.False(File.Exists(_bench.File("up.dds")));
    }

    // ── A folder ────────────────────────────────────────────────────────────

    [Fact]
    public void A_folder_is_searched_with_its_sub_folders_and_packfiles_only_when_asked()
    {
        _bench.Write("in/a.tga", Tga());
        _bench.Write("in/sub/b.tga", Tga(1));
        _bench.Packfile("in/sub/c.vpp", ("c.tga", Tga(2)), ("d.png", PngEncoder.Encode(Picture(8, 8, 1))));
        string folder = _bench.File("in");
        Assert.Equal(["converted a.tga: a.dds"], Results(Batch(ExitCodes.Success, folder, "dds", "--filter", "*.tga")));
        var all = Batch(ExitCodes.Success, folder, "dds", "--filter", "*.tga", "--recursive", "--overwrite");
        Assert.Equal(["converted a.tga: a.dds", "converted sub/b.tga: b.dds", "converted c.tga: c.dds"], Results(all));
        Assert.EndsWith("c.vpp", Result(all, "c.tga")["archive"]!.ToString());
        Assert.Null(Result(all, "a.tga")["archive"]);
        Assert.Equal(["a.dds", "b.dds", "c.dds"], Written());
        Assert.Equal(["converted sub/b.tga: b.dds"], Results(Batch(ExitCodes.Success, folder, "dds", "--entries", "sub/b.tga", "--recursive", "--overwrite")));
    }

    [Fact]
    public void A_source_is_never_overwritten()
    {
        byte[] wav = SyntheticSounds.OneShotVse();
        _bench.Write("in/shot.vse", wav);
        byte[] kept = SyntheticSounds.Wav24(SyntheticSounds.Sine(400), 1, 22050);
        _bench.Write("in/shot.wav", kept);
        var run = _bench.Run("convert", _bench.File("in"), "--to", "wav", "--filter", "*", "--out", _bench.File("in"), "--overwrite", "--json");
        Assert.NotEqual(ExitCodes.Success, run.ExitCode);
        Assert.Equal(kept, File.ReadAllBytes(_bench.File("in/shot.wav")));
        Assert.Equal(wav, File.ReadAllBytes(_bench.File("in/shot.vse")));
    }

    // ── Name clashes, as each module has them ───────────────────────────────

    [Fact]
    public void Levels_and_effects_of_one_name_get_numbered_names()
    {
        byte[] rfe = SyntheticRfe.Write(SyntheticRfe.Sample());
        _bench.Write("in/blast.rfe", rfe);
        _bench.Write("in/sub/blast.rfe", rfe);
        var effects = Batch(ExitCodes.Success, _bench.File("in"), "vfx", "--filter", "*.rfe", "--recursive", "--dry-run");
        Assert.StartsWith("converted blast.rfe: blast.vfx", Results(effects)[0], StringComparison.Ordinal);
        string renamed = Result(effects, "sub/blast.rfe")["files"]![0]!["path"]!.ToString();
        Assert.NotEqual("blast.vfx", Path.GetFileName(renamed));
        Assert.Contains(Result(effects, "sub/blast.rfe")["findings"]!.AsArray(), f => f!["message"]!.ToString().StartsWith($"Named {Path.GetFileName(renamed)}, because 'blast.rfe' makes blast.vfx too", StringComparison.Ordinal));

        _bench.Write("levels/a.rfg", LevelHandlerTests.Bytes("group.rfg"));
        _bench.Write("levels/sub/a.rfg", LevelHandlerTests.Bytes("group.rfg"));
        var levels = Batch(ExitCodes.Success, _bench.File("levels"), "obj", "--filter", "*", "--recursive");
        Assert.Contains("a (2).obj", Written());
        Assert.Equal(2, (int)levels["converted"]!);
        // the .mtl the second names is its own
        Assert.Contains("mtllib a (2).mtl", File.ReadAllText(_bench.File("out/a (2).obj")));
    }

    [Fact]
    public void A_source_file_comes_before_the_compiled_one_as_in_the_window()
    {
        // the exporter's .v3d is the better source of the two, wherever it stands
        string pack = _bench.Packfile("meshes.vpp", ("box.rfm", SyntheticRf2Mesh.SampleStatic()), ("box.v3d", SyntheticExporterMesh.SampleStatic()));
        Assert.Equal(["converted box.v3d: box.v3m", "skipped box.rfm:"], [.. Results(Batch(ExitCodes.Success, pack, "v3m", "--filter", "*")).Select(r => string.Join(' ', r.Split(' ').Take(3)))]);
    }

    [Fact]
    public void The_sound_the_game_plays_comes_before_its_other_copies()
    {
        short[] tone = SyntheticSounds.Sine(400);
        string pack = _bench.Packfile("sounds.vpp", ("shot.aif", SyntheticSounds.Aiff(tone, 1, 22050)), ("shot.vse", SyntheticSounds.OneShotVse()), ("shot.wav", SoundWriter.Wav16(tone, 1, 22050)));
        var json = Batch(ExitCodes.Success, pack, "wav", "--entries", "shot.aif", "--entries", "shot.vse");
        Assert.Equal(["converted shot.aif: shot.wav", "skipped shot.vse:"], Results(json));
        if (!OggVorbisWriter.IsAvailable) return;
        json = Batch(ExitCodes.Success, pack, "ogg", "--filter", "*");
        Assert.Equal(["converted shot.wav: shot.ogg", "skipped shot.aif:", "skipped shot.vse:"], Results(json));
        Assert.Contains("'shot.wav' makes shot.ogg too", Result(json, "shot.vse")["reason"]!.ToString());
    }

    [Fact]
    public void What_an_effect_import_leaves_out_is_a_warning()
    {
        string path = _bench.Write("cam.gltf", """{"asset":{"version":"2.0"},"scenes":[{"nodes":[0]}],"nodes":[{"name":"view","extras":{"rf_type":"vfx_camera"}},{"name":"tail","extras":{"rf_type":"vfx_odd"}}]}"""u8.ToArray());
        var run = Raw(path, "vfx", "--json");
        Assert.True(run.ExitCode == ExitCodes.Success, run.Output);
        var warnings = run.Json["findings"]!.AsArray().Where(f => f!["severity"]!.ToString() == "warning").Select(f => f!["message"]!.ToString()).ToList();
        Assert.Contains(warnings, w => w.Contains("'view'", StringComparison.Ordinal) && w.Contains("skipped", StringComparison.Ordinal));
        Assert.DoesNotContain(run.Json["findings"]!.AsArray(), f => f!["severity"]!.ToString() == "info" && f["message"]!.ToString().Contains("skipped", StringComparison.Ordinal));
    }

    // ── Options, and what the budget does ───────────────────────────────────

    [Fact]
    public void An_option_goes_to_the_files_that_have_it()
    {
        // of the two only the clip takes a mesh to be shown on
        string pack = _bench.Packfile("models.vpp", ("a.v3c", Samples.Read("rfa", "sample_figure.v3c")), ("walk.rfa", Samples.Read("rfa", "sample_figure_walk.rfa")));
        var json = Batch(ExitCodes.Success, pack, "gltf", "--filter", "*", "--options", """{"mesh":"a.v3c","textures":false}""");
        Assert.DoesNotContain(Result(json, "walk.rfa")["findings"]!.AsArray(), f => f!["message"]!.ToString().Contains("does not apply", StringComparison.Ordinal));
        Assert.Contains(Result(json, "a.v3c")["findings"]!.AsArray(), f => f!["message"]!.ToString() == "The option 'mesh' does not apply to this file.");
        Refused(ExitCodes.BadCommandLine, pack, "gltf", "--filter", "*", "--options", """{"mesh":5}""");
    }

    [Fact]
    public void A_long_report_is_cut_but_keeps_its_counts_and_failures()
    {
        string pack = _bench.Packfile("many.vpp", [.. Enumerable.Range(0, 300).Select(i => ($"image{i:000}.tga", Tga())), ("zz_broken.tga", Tga()[..100])]);
        var run = Raw(pack, "dds", "--filter", "*", "--dry-run", "--keep-going", "--json");
        Assert.Equal(ExitCodes.Failed, run.ExitCode);
        Assert.InRange(run.Output.TrimEnd().Length, 10_000, 24_000);
        Assert.True(run.Json["truncated"]!.GetValue<bool>());
        Assert.Equal((300, 1), ((int)run.Json["converted"]!, (int)run.Json["failed"]!));
        Assert.Equal("zz_broken.tga", run.Json["results"]![0]!["name"]!.ToString());
    }

    [Fact]
    public void Output_is_the_same_under_every_culture()
    {
        string pack = Mixed();
        string group = _bench.Write("in/a.rfg", LevelHandlerTests.Bytes("group.rfg"));
        Assert.NotNull(group);
        foreach (string[] call in (string[][])[[pack, "dds"], [_bench.File("in"), "obj"]])
        {
            foreach (string[] more in (string[][])[[], ["--json"]])
            {
                var (english, german) = (RunIn("en-US", call, more), RunIn("de-DE", call, more));
                Assert.Equal(english.Run, german.Run);
                Assert.Equal(english.Files, german.Files);
                Assert.NotEmpty(english.Files);
            }
        }

        (CliRun Run, string Files) RunIn(string culture, string[] call, string[] more)
        {
            var before = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
                var run = Raw(call[0], call[1], ["--filter", "*", "--keep-going", .. more]);
                var files = new StringBuilder();
                foreach (string name in Written()) files.Append(name).Append(' ').AppendLine(Convert.ToHexString(File.ReadAllBytes(_bench.File("out/" + name))));
                Directory.Delete(_bench.File("out"), recursive: true);
                return (run, files.ToString());
            }
            finally { CultureInfo.CurrentCulture = before; }
        }
    }

    // ── Conversions that are blocked, one at a time or in a batch ───────────

    [Fact]
    public void A_blocked_conversion_answers_with_its_findings()
    {
        byte[] map = "newmtl m\nmap_Kd a_texture_name_that_is_far_too_long_for_the_format.tga\n"u8.ToArray();
        byte[] obj = "mtllib long.mtl\nv 0 0 0\nv 1 0 0\nv 0 1 0\nvt 0 0\nusemtl m\nf 1/1 2/1 3/1\n"u8.ToArray();
        _bench.Write("in/long.mtl", map);
        string path = _bench.Write("in/long.obj", obj);
        var run = Raw(path, "v3m", "--json");
        Assert.Equal(ExitCodes.Failed, run.ExitCode);
        Assert.Equal(ExitCodes.Failed, (int)run.Json["error"]!["exitCode"]!);
        Assert.Equal((0, "v3m"), ((int)run.Json["total"]!, run.Json["target"]!.ToString()));
        var error = run.Json["findings"]!.AsArray().First(f => f!["severity"]!.ToString() == "error")!;
        Assert.Contains(error["message"]!.ToString(), run.Json["error"]!["message"]!.ToString());
        Assert.StartsWith("MI", error["code"]!.ToString());
        Assert.NotEmpty(error["help"]!.ToString());

        var gltf = Raw(_bench.Write("empty.gltf", """{"asset":{"version":"2.0"}}"""u8.ToArray()), "v3m", "--json");
        Assert.Equal((ExitCodes.Failed, "MI013"), (gltf.ExitCode, gltf.Json["findings"]!.AsArray().First(f => f!["severity"]!.ToString() == "error")!["code"]!.ToString()));

        // in a batch the findings go with the file
        var batch = Batch(ExitCodes.Failed, _bench.File("in"), "v3m", "--filter", "*.obj");
        Assert.Equal(["failed long.obj:"], Results(batch));
        Assert.Contains(Result(batch, "long.obj")["findings"]!.AsArray(), f => f!["code"]!.ToString() == error["code"]!.ToString());
        Assert.Empty(Written());
    }

    [Fact]
    public void A_level_with_nothing_to_convert_answers_with_its_findings()
    {
        string path = _bench.Write("none.rfg", new Cairn.Lvl.Tests.LvlBytes(300).U32(Cairn.Lvl.Reading.RfgReader.Magic).I32(300).I32(0).ToArray());
        var run = Raw(path, "obj", "--json");
        Assert.Equal(ExitCodes.Failed, run.ExitCode);
        Assert.Contains(run.Json["findings"]!.AsArray(), f => f!["severity"]!.ToString() == "error");
        Assert.NotNull(run.Json["error"]!["message"]);
    }

    [Fact]
    public void Every_handler_lists_its_conversions_with_the_same_fields()
    {
        string[] fields = ["target", "title", "lossy", "options"];
        foreach (string path in Directory.GetFiles(Samples.Folder, "*", SearchOption.AllDirectories)
            .Concat([_bench.Write("a.rfm", SyntheticRf2Mesh.SampleStatic()), _bench.Write("b.vse", SyntheticSounds.OneShotVse()), _bench.Write("c.rfg", LevelHandlerTests.Bytes("group.rfg")),
                _bench.Write("d.rfe", SyntheticRfe.Write(SyntheticRfe.Sample())), _bench.Write("e.peg", Cairn.Vpp.Ps2.SyntheticPeg.Sample())]))
        {
            var run = _bench.Run("conversions", path, "--json", "--max-chars", "10000000");
            Assert.True(run.ExitCode == ExitCodes.Success, path + run.Output);
            foreach (var conversion in run.Json["conversions"]!.AsArray().Select(c => c!.AsObject()))
            {
                Assert.Equal(fields, conversion.Select(p => p.Key).Where(k => k != "unavailable"));
                if (conversion["unavailable"] is { } why) Assert.NotEmpty(why.ToString());
                foreach (var option in conversion["options"]!.AsArray()) Assert.All((string[])["name", "type"], k => Assert.NotNull(option![k]));
            }
        }
    }
}
