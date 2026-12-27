using System.Buffers.Binary;
using System.Globalization;
using Cairn.Assets;
using Cairn.Atx.Imaging;
using Cairn.Formats.Audio;
using Cairn.Formats.Imaging;
using Cairn.Snd;
using Cairn.Vbm;
using Cairn.Vf.Formats;
using Cairn.Vf.Model;
using Cairn.Vf.Sheets;
using Cairn.Vpp.Conversion;
using Cairn.Vpp.Model;
using Cairn.Vpp.Ps2;

namespace Cairn.Automation.Tests;

/// <summary><c>conversions</c> and <c>convert</c>: each conversion makes what the app's makes, and nothing is written that should not be.</summary>
public sealed class ConversionTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    private static byte[] Tga(int width = 16, int height = 8)
    {
        var image = new BgraImage(width, height);
        for (int i = 0; i < image.Pixels.Length; i++) image.Pixels[i] = (byte)(i * 7);
        return TgaWriter.Write(image, includeAlpha: true);
    }

    private static byte[] Wave(int blocks = 80) => SoundWriter.Wav16(SyntheticSounds.Sine(blocks), 1, 22_050);

    /// <summary>A bitmap of 16-bit frames with a different picture each.</summary>
    internal static byte[] Vbm(int frames = 3, int size = 8)
    {
        var bytes = new byte[32 + frames * size * size * 2];
        int[] fields = [(int)VbmCodec.Signature, 1, size, size, 2, 15, frames, 0];
        for (int i = 0; i < fields.Length; i++) BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(i * 4), fields[i]);
        for (int i = 32; i < bytes.Length; i++) bytes[i] = (byte)(i * 31);
        return bytes;
    }

    internal static byte[] Font() => VfWriter.Write(VfSamples.Create(VfPixelFormat.Rgba4444));

    private JsonObject Convert(string path, string to, string outName, params string[] more)
    {
        var run = _bench.Run(["convert", path, "--to", to, "--out", _bench.File(outName), "--json", "--max-chars", "10000000", .. more]);
        Assert.True(run.ExitCode == ExitCodes.Success, run.Error + run.Output);
        return run.Json;
    }

    private CliRun Refused(int exit, string says, params string[] args)
    {
        var run = _bench.Run(args);
        Assert.True(run.ExitCode == exit, $"exit {run.ExitCode}: {run.Error}{run.Output}");
        Assert.Contains(says, run.Error);
        Assert.DoesNotContain("unexpectedly", run.Error);
        Assert.DoesNotContain("   at ", run.Error);
        Assert.Empty(run.Output);
        return run;
    }

    /// <summary>A folder's files and their content.</summary>
    private static SortedDictionary<string, string> Files(string folder) => new(Directory.Exists(folder)
        ? Directory.GetFiles(folder, "*", SearchOption.AllDirectories).ToDictionary(f => Path.GetRelativePath(folder, f), f => System.Convert.ToHexString(File.ReadAllBytes(f)))
        : [], StringComparer.Ordinal);

    private static string[] Reported(JsonObject json) => [.. json["files"]!.AsArray().Select(f => Path.GetFileName(f!["path"]!.ToString()))];

    /// <summary>That the program wrote these files with this content, and reported them in this order.</summary>
    private void AssertWritten(JsonObject json, string outName, params (string Name, byte[] Data)[] expected)
    {
        Assert.Equal(expected.Select(e => e.Name), Reported(json));
        Assert.Equal(expected.ToDictionary(e => e.Name, e => System.Convert.ToHexString(e.Data)).OrderBy(e => e.Key, StringComparer.Ordinal), Files(_bench.File(outName)));
        Assert.Equal(expected.Sum(e => (long)e.Data.Length), (long)json["bytes"]!);
    }

    // ── What the app makes ──────────────────────────────────────────────────

    [Fact]
    public void Images_become_the_dds_the_app_makes()
    {
        foreach (var (name, bytes) in ((string, byte[])[])[("rock.tga", Tga()), ("odd.tga", Tga(33, 30)), ("rock.png", PngEncoder.Encode(TgaPicture())), ("hazard.tga", Samples.Read("atx", "hazard_strip_00.tga"))])
        {
            string folder = "dds-" + name;
            var json = Convert(_bench.Write(name, bytes), "dds", folder + "/");
            var direct = DdsConversion.ConvertOne(new VppItem(name, new MemorySource(bytes), VppItemState.Added), new DdsEncodeOptions(), CancellationToken.None);
            AssertWritten(json, folder, (Path.ChangeExtension(name, ".dds"), direct.Result!.Bytes));
            // and what the app writes into a folder
            DdsConversion.WriteToFolder(_bench.File("app-" + folder), [direct], _ => false);
            Assert.Equal(Files(_bench.File("app-" + folder)), Files(_bench.File(folder)));
        }
        string source = _bench.File("rock.tga");
        Convert(source, "dds", "options/", "--options", """{"format":"dxt5","mips":"none"}""");
        Assert.Equal(DdsEncoder.Encode(ImageDecoder.Decode(File.ReadAllBytes(source), "rock.tga"), new DdsEncodeOptions { Format = DdsTargetFormat.Dxt5, Mips = DdsMipMode.None }),
            File.ReadAllBytes(_bench.File("options/rock.dds")));
    }

    private static BgraImage TgaPicture()
    {
        var image = new BgraImage(16, 8);
        for (int i = 0; i < image.Pixels.Length; i++) image.Pixels[i] = (byte)(i * 3);
        return image;
    }

    [Fact]
    public void Texture_packs_become_the_images_the_app_makes()
    {
        byte[] pack = SyntheticPeg.Sample();
        string path = _bench.Write("menu.peg", pack);
        var direct = PegConverter.Convert(pack, "menu.peg", decodeMpeg2: new PegConvertOptions().DecodeMpeg2, blackKey: new PegConvertOptions().BlackKey);
        Assert.NotEmpty(direct.Files);
        AssertWritten(Convert(path, "tga", "all"), "all", [.. direct.Files.Select(f => (f.Name, f.Bytes))]);

        var one = Convert(path, "tga", "one/", "--options", """{"textures":["WALL.tga"]}""");
        AssertWritten(one, "one", [.. direct.Files.Where(f => f.Name == "wall.tga").Select(f => (f.Name, f.Bytes))]);
        Assert.Empty(one["findings"]!.AsArray());

        var left = Convert(path, "tga", "left", "--options", """{"decodeMpeg2":false}""");
        Assert.DoesNotContain("menu_bg.tga", Reported(left));
        Assert.Contains(left["findings"]!.AsArray(), f => f!["code"]!.ToString() == "CLI012" && f["message"]!.ToString().Contains("menu_bg.tga", StringComparison.Ordinal));
        Refused(ExitCodes.BadCommandLine, "no texture named 'none.tga'", "convert", path, "--to", "tga", "--out", _bench.File("x/"), "--options", """{"textures":["none.tga"]}""");
    }

    [Fact]
    public void Sounds_become_what_the_app_makes()
    {
        foreach (var (name, bytes) in ((string, byte[])[])[("loop.vse", SyntheticSounds.LoopingVse()), ("music.vmu", SyntheticSounds.Music()), ("deep.wav", SyntheticSounds.Wav24(SyntheticSounds.Sine(50), 1, 22_050))])
        {
            string path = _bench.Write(name, bytes);
            foreach (var format in new[] { SoundOutputFormat.Wav, SoundOutputFormat.Ogg })
            {
                if (format == SoundOutputFormat.Ogg && !OggVorbisWriter.IsAvailable) continue;
                string to = SoundConversion.ExtensionOf(format).TrimStart('.'), folder = name + "-" + to;
                if (!SoundConversion.TargetsFor(name).Any(t => t.Extension == "." + to))
                {
                    Refused(ExitCodes.BadCommandLine, "does not convert to", "convert", path, "--to", to, "--out", _bench.File(folder));
                    continue;
                }
                var direct = SoundConversion.Convert(name, bytes, new SoundConvertOptions { Format = format });
                // the program does what the app refuses to do in the same words
                if (direct.Bytes is null)
                {
                    Refused(ExitCodes.Failed, direct.Error!, "convert", path, "--to", to, "--out", _bench.File(folder));
                    continue;
                }
                var json = Convert(path, to, folder);
                AssertWritten(json, folder, (direct.OutputName, direct.Bytes));
                Assert.Equal(direct.Notes, json["findings"]!.AsArray().Select(f => f!["message"]!.ToString()));
            }
        }
        var bare = Convert(_bench.File("loop.vse"), "wav", "bare", "--options", """{"writeLoop":false}""");
        AssertWritten(bare, "bare", ("loop.wav", SoundConversion.Convert("loop.vse", SyntheticSounds.LoopingVse(), new SoundConvertOptions { Format = SoundOutputFormat.Wav, WriteLoop = false }).Bytes!));
    }

    [Fact]
    public void Without_the_vorbis_library_ogg_is_listed_as_unavailable_and_refused()
    {
        var handlers = new HandlerRegistry([new SoundHandler { CanWriteOgg = () => false }]);
        string path = _bench.Write("a.vse", SyntheticSounds.OneShotVse());
        var listed = _bench.Run(handlers, "conversions", path, "--json").Json["conversions"]!.AsArray();
        Assert.Contains("cairn-vorbis.dll", listed.Single(c => c!["target"]!.ToString() == "ogg")!["unavailable"]!.ToString());
        Assert.Null(listed.Single(c => c!["target"]!.ToString() == "wav")!["unavailable"]);
        var run = _bench.Run(handlers, "convert", path, "--to", "ogg", "--out", _bench.File("ogg"));
        Assert.Equal(ExitCodes.Failed, run.ExitCode);
        Assert.Contains("does not load", run.Error);
        Assert.False(Directory.Exists(_bench.File("ogg")));
        Assert.Equal(ExitCodes.Success, _bench.Run(handlers, "convert", path, "--to", "wav", "--out", _bench.File("wav")).ExitCode);
    }

    [Fact]
    public void Bitmaps_become_the_animated_texture_the_app_imports()
    {
        byte[] bytes = Vbm();
        string path = _bench.Write("glow.vbm", bytes), app = _bench.File("app");
        var plan = VbmImportPlan.Create(VbmCodec.ReadInfo(bytes, "glow.vbm"), "glow.vbm", app, null, null, new VbmImportOptions());
        Assert.True(VbmImporter.Run(bytes, plan).Succeeded);

        var json = Convert(path, "atx", "cli");
        Assert.Equal(Files(app), Files(_bench.File("cli")));
        Assert.Equal(new[] { plan.AtxFileName }.Concat(plan.FrameFileNames), Reported(json));

        // options reach the import, and an entry is named as the app names it
        var part = Convert(path, "atx", "part", "--options", """{"atxName":"shine","firstFrame":1,"lastFrame":2,"animationMode":"playOnce"}""");
        Assert.Equal("shine.atx", Reported(part)[0]);
        Assert.Equal(3, Reported(part).Length);
        Convert(_bench.Packfile("maps.vpp", ("glow.vbm", bytes)), "atx", "entry", "--entry", "glow.vbm");
        Assert.Equal(Files(app).Keys, Files(_bench.File("entry")).Keys);
        Refused(ExitCodes.BadCommandLine, "it has 3", "convert", path, "--to", "atx", "--out", _bench.File("x"), "--options", """{"firstFrame":3}""");
    }

    [Fact]
    public void Bitmaps_become_the_images_the_app_exports()
    {
        byte[] bytes = Vbm();
        string path = _bench.Write("glow.vbm", bytes);
        foreach (var format in new[] { VbmExportFormat.Tga, VbmExportFormat.Png })
        {
            string to = VbmFrameExport.Extension(format).TrimStart('.'), app = _bench.File("app-" + to);
            Directory.CreateDirectory(app);
            var bitmap = VbmFile.Read(bytes, "glow.vbm").File;
            VbmFrameExport.Write(bitmap, VbmFrameExport.Plan(app, VbmFrameExport.DefaultBaseName("glow.vbm"), Enumerable.Range(0, 3), 3, format), format);
            Convert(path, to, "cli-" + to);
            Assert.Equal(Files(app), Files(_bench.File("cli-" + to)));
        }
        Assert.Single(Reported(Convert(path, "png", "some", "--options", """{"firstFrame":2}""")));
        Refused(ExitCodes.BadCommandLine, "plain file name", "convert", path, "--to", "png", "--out", _bench.File("x"), "--options", """{"baseName":"..\\up"}""");
    }

    [Fact]
    public void Fonts_become_the_sheet_the_app_exports()
    {
        byte[] bytes = Font();
        var (png, sidecar) = VfSheet.ExportFiles(VfReader.Read(bytes, "big.vf"), "big.png");
        AssertWritten(Convert(_bench.Write("big.vf", bytes), "png", "sheet"), "sheet", ("big.png", png), ("big.json", sidecar));
        (png, _) = VfSheet.ExportFiles(VfReader.Read(bytes, "big.vf"), "big.png", new VfSheetOptions(Columns: 8, Guide: null));
        Convert(_bench.File("big.vf"), "png", "narrow", "--options", """{"columns":8,"guide":false}""");
        Assert.Equal(png, File.ReadAllBytes(_bench.File("narrow/big.png")));
    }

    // ── What is offered ─────────────────────────────────────────────────────

    [Fact]
    public void Each_format_lists_its_targets_and_options()
    {
        foreach (var (name, bytes, targets) in ((string, byte[], string[])[])
        [
            ("a.tga", Tga(), ["dds: format mips mipCount mipFilter quality resize rounding premultiplyAlpha"]),
            ("a.png", PngEncoder.Encode(TgaPicture()), ["dds: format mips mipCount mipFilter quality resize rounding premultiplyAlpha"]),
            ("a.dds", DdsEncoder.Encode(TgaPicture(), new DdsEncodeOptions()), []),
            ("a.peg", SyntheticPeg.Sample(), ["tga: textures decodeMpeg2 blackTransparent blackThreshold softEdge"]),
            ("a.wav", Wave(), ["ogg: quality writeLoop"]),
            ("a.vse", SyntheticSounds.OneShotVse(), ["wav: writeLoop", "ogg: quality writeLoop"]),
            ("a.vbm", Vbm(), ["atx: atxName frameName setFormat animationMode firstFrame lastFrame includeComments", "tga: baseName firstFrame lastFrame", "png: baseName firstFrame lastFrame"]),
            ("a.vf", Font(), ["png: columns extraWidth guide mono"]),
            ("a.tbl", "#End"u8.ToArray(), []),
        ])
        {
            string path = _bench.Write(name, bytes);
            var json = _bench.Run("conversions", path, "--json").Json;
            Assert.Equal(targets, json["conversions"]!.AsArray().Select(c => $"{c!["target"]}: {string.Join(' ', c["options"]!.AsArray().Select(o => o!["name"]!.ToString()))}"));
            Assert.Equal(targets.Length, (int)json["total"]!);
            Assert.All(json["conversions"]!.AsArray(), c => Assert.False(string.IsNullOrWhiteSpace(c!["title"]!.ToString())));
            string text = _bench.Run("conversions", path).Output;
            Assert.All(targets, t => Assert.Contains(t[..(t.IndexOf(':') + 1)], text));
        }
        // the defaults are the app's
        var format = _bench.Run("conversions", _bench.File("a.tga"), "--json").Json["conversions"]![0]!["options"]![0]!;
        Assert.Equal(("choice", "auto"), (format["type"]!.ToString(), format["default"]!.ToString()));
        Assert.Contains("dxt1", format["choices"]!.AsArray().Select(c => c!.ToString()));
        Assert.Contains("At least 0.", _bench.Run("conversions", _bench.File("a.vbm")).Output);
    }

    [Fact]
    public void Every_option_takes_its_own_default()
    {
        foreach (var (name, bytes) in ((string, byte[])[])[("a.tga", Tga()), ("a.peg", SyntheticPeg.Sample()), ("a.vse", SyntheticSounds.OneShotVse()), ("a.vbm", Vbm()), ("a.vf", Font())])
        {
            string path = _bench.Write(name, bytes);
            foreach (var conversion in _bench.Run("conversions", path, "--json").Json["conversions"]!.AsArray())
            {
                if (conversion!["unavailable"] is not null) continue;
                var defaults = new JsonObject(conversion["options"]!.AsArray().Where(o => o!["default"] is not null).Select(o => new KeyValuePair<string, JsonNode?>(o!["name"]!.ToString(), o["default"]!.DeepClone())));
                string to = conversion["target"]!.ToString();
                Convert(path, to, $"plain-{name}-{to}");
                Convert(path, to, $"given-{name}-{to}", "--options", defaults.ToJsonString());
                Assert.Equal(Files(_bench.File($"plain-{name}-{to}")), Files(_bench.File($"given-{name}-{to}")));
            }
        }
    }

    [Theory]
    [InlineData("""{"fromat":"dxt1"}""", "Did you mean format?")]
    [InlineData("""{"zzz":1}""", "Its options are format, mips, mipCount")]
    [InlineData("""{"format":"bc7"}""", "one of auto, ")]
    [InlineData("""{"format":3}""", "one of auto, ")]
    [InlineData("""{"mipCount":0}""", "from 1 to 15, not 0")]
    [InlineData("""{"mipCount":16}""", "from 1 to 15, not 16")]
    [InlineData("""{"mipCount":2.5}""", "a whole number from 1 to 15")]
    [InlineData("""{"mipCount":"4"}""", "a whole number from 1 to 15")]
    [InlineData("""{"mipCount":null}""", "not null")]
    [InlineData("""{"premultiplyAlpha":"yes"}""", "true or false")]
    [InlineData("""{"mipCount":1,"mipCount":2}""", "")]
    [InlineData("[1]", "must be a JSON object")]
    [InlineData("{format:1}", "is not JSON")]
    public void Wrong_options_end_the_command(string options, string says)
    {
        string path = _bench.Write("a.tga", Tga());
        Refused(ExitCodes.BadCommandLine, says, "convert", path, "--to", "dds", "--out", _bench.File("out"), "--options", options);
        Assert.False(Directory.Exists(_bench.File("out")));
    }

    [Fact]
    public void Array_and_number_options_are_checked()
    {
        string pack = _bench.Write("a.peg", SyntheticPeg.Sample()), sound = _bench.Write("a.vse", SyntheticSounds.OneShotVse()), bitmap = _bench.Write("a.vbm", Vbm());
        Refused(ExitCodes.BadCommandLine, "an array, each value a text", "convert", pack, "--to", "tga", "--out", _bench.File("out"), "--options", """{"textures":"wall.tga"}""");
        Refused(ExitCodes.BadCommandLine, "an array, each value a text, not 3","convert", pack, "--to", "tga", "--out", _bench.File("out"), "--options", """{"textures":[3]}""");
        Refused(ExitCodes.BadCommandLine, "from -0.1 to 1", "convert", sound, "--to", "ogg", "--out", _bench.File("out"), "--options", """{"quality":1.5}""");
        Refused(ExitCodes.BadCommandLine, "of at least 0", "convert", bitmap, "--to", "png", "--out", _bench.File("out"), "--options", """{"firstFrame":-1}""");
        Refused(ExitCodes.BadCommandLine, "of at least 0", "convert", bitmap, "--to", "png", "--out", _bench.File("out"), "--options", """{"firstFrame":4e9}""");
    }

    [Fact]
    public void A_path_option_is_taken_from_the_current_folder()
    {
        var options = new ConversionOptions<(string? File, int Count)>((null, 2)).Path("palette", "A palette.", o => o.File, (o, v) => (v, o.Count)).Integer("count", "A count.", 0, 9, o => o.Count, (o, v) => (o.File, v!.Value));
        Assert.Equal((Path.GetFullPath("colours.pal"), 2), options.Read(new JsonObject { ["palette"] = "colours.pal" }));
        Assert.Equal((null, 2), options.Read(null));
    }

    [Fact]
    public void Targets_that_do_not_exist_are_refused()
    {
        string path = _bench.Write("a.tga", Tga());
        Refused(ExitCodes.BadCommandLine, "Its targets are dds.", "convert", path, "--to", "bmp", "--out", _bench.File("out"));
        Assert.Equal(["a.dds"], Reported(Convert(path, ".DDS", "out/")));
        Refused(ExitCodes.Failed, "converts to nothing", "convert", _bench.Write("a.tbl", "#End"u8.ToArray()), "--to", "dds", "--out", _bench.File("out"));
        Refused(ExitCodes.FileError, "nothing.tga", "convert", _bench.File("nothing.tga"), "--to", "dds", "--out", _bench.File("out"));
    }

    // ── Where files go ──────────────────────────────────────────────────────

    [Fact]
    public void Out_is_a_folder_or_for_one_file_its_path()
    {
        string path = _bench.Write("rock.tga", Tga()), bitmap = _bench.Write("glow.vbm", Vbm());
        Convert(path, "dds", "named/stone.dds");
        Assert.Equal(["stone.dds"], Files(_bench.File("named")).Keys);
        Convert(path, "dds", "new folder");
        Assert.True(File.Exists(_bench.File("new folder/rock.dds")));
        Directory.CreateDirectory(_bench.File("folder.dds"));
        Convert(path, "dds", "folder.dds");
        Assert.True(File.Exists(_bench.File("folder.dds/rock.dds")));
        Refused(ExitCodes.BadCommandLine, "must be a folder", "convert", bitmap, "--to", "png", "--out", _bench.File("frames.png"));
        Refused(ExitCodes.BadCommandLine, "without the extension .dds", "convert", path, "--to", "dds", "--out", bitmap);
        Refused(ExitCodes.FileError, "device", "convert", path, "--to", "dds", "--out", _bench.File("con.dds"));
        Refused(ExitCodes.FileError, "device", "convert", path, "--to", "dds", "--out", "NUL");
    }

    [Fact]
    public void A_dry_run_lists_what_a_real_run_writes_and_writes_nothing()
    {
        string path = _bench.Write("glow.vbm", Vbm());
        var before = Files(_bench.Folder);
        var dry = Convert(path, "atx", "out", "--dry-run");
        Assert.Equal(before, Files(_bench.Folder));
        Assert.False(Directory.Exists(_bench.File("out")));
        Assert.True((bool)dry["dryRun"]!);
        var real = Convert(path, "atx", "out");
        Assert.Equal(real["files"]!.ToJsonString(), dry["files"]!.ToJsonString());
        Assert.Equal(real["findings"]!.ToJsonString(), dry["findings"]!.ToJsonString());
        Assert.Contains("Would replace", _bench.Run("convert", path, "--to", "atx", "--out", _bench.File("out"), "--dry-run", "--overwrite").Output);
    }

    [Fact]
    public void A_file_that_exists_is_only_replaced_when_told_to()
    {
        string path = _bench.Write("glow.vbm", Vbm());
        _bench.Write("out/glow-02.png", "mine"u8.ToArray());
        string last = Reported(Convert(path, "png", "elsewhere"))[^1];
        _bench.Write("busy/" + last, "mine"u8.ToArray());
        var before = Files(_bench.File("busy"));
        var refused = Refused(ExitCodes.FileError, "Add --overwrite", "convert", path, "--to", "png", "--out", _bench.File("busy"));
        Assert.Contains(last, refused.Error);
        Refused(ExitCodes.FileError, "Add --overwrite", "convert", path, "--to", "png", "--out", _bench.File("busy"), "--dry-run");
        Assert.Equal(before, Files(_bench.File("busy")));

        var json = Convert(path, "png", "busy", "--overwrite");
        Assert.Equal([false, false, true], json["files"]!.AsArray().Select(f => (bool)f!["replaces"]!));
        Assert.Equal(Files(_bench.File("elsewhere")), Files(_bench.File("busy")));
    }

    [Fact]
    public void The_source_is_never_written_over()
    {
        // no conversion of the app keeps the extension, so one that does stands in
        var handlers = new HandlerRegistry([new FakeHandler { Specs = [new("fake", "Same", false, [])], OnConvert = _ => new([new("deep.fake", [2])], []) }]);
        string path = _bench.Write("deep.fake", [1]);
        foreach (string place in new[] { _bench.Folder, _bench.File("DEEP.fake"), Path.Combine(_bench.Folder, "game", "..", "deep.fake") })
        {
            var run = _bench.Run(handlers, "convert", path, "--to", "fake", "--out", place, "--overwrite");
            Assert.Equal(ExitCodes.FileError, run.ExitCode);
            Assert.Contains("is the source", run.Error);
        }
        Assert.Equal([1], File.ReadAllBytes(path));
    }

    [Fact]
    public void A_cap_on_the_output_refuses_before_writing()
    {
        string path = _bench.Write("glow.vbm", Vbm());
        long needed = (long)Convert(path, "tga", "fits")["bytes"]!;
        Refused(ExitCodes.Failed, "--max-output-bytes", "convert", path, "--to", "tga", "--out", _bench.File("out"), "--max-output-bytes", (needed - 1).ToString(CultureInfo.InvariantCulture));
        // sizes that are only known when the files are made
        Refused(ExitCodes.Failed, "--max-output-bytes", "convert", path, "--to", "png", "--out", _bench.File("out"), "--max-output-bytes", "200");
        Assert.False(Directory.Exists(_bench.File("out")));
        Convert(path, "tga", "out", "--max-output-bytes", needed.ToString(CultureInfo.InvariantCulture));

        // a size known beforehand is refused without making the file
        var handlers = new HandlerRegistry([new FakeHandler { Specs = [new("big", "Big", false, [])], OnConvert = _ => new([new("a.big", 1L << 33, () => throw new InvalidOperationException("made"))], []) }]);
        var run = _bench.Run(handlers, "convert", _bench.Write("a.fake", [1]), "--to", "big", "--out", _bench.File("big/"));
        Assert.Equal(ExitCodes.Failed, run.ExitCode);
        Assert.Contains("8,589,934,592", run.Error);
    }

    [Fact]
    public void A_plan_with_an_unsafe_name_or_a_file_that_fails_writes_nothing()
    {
        CliRun Run(params PlannedFile[] files) => _bench.Run(new HandlerRegistry([new FakeHandler { Specs = [new("x", "X", false, [])], OnConvert = _ => new(files, []) }]),
            "convert", _bench.Write("a.fake", [1]), "--to", "x", "--out", _bench.File("out/"));
        foreach (string name in new[] { "../up.x", "a:b.x", "NUL.x", "dot.x.", "" })
        {
            var run = Run(new PlannedFile("ok.x", [1]), new PlannedFile(name, [2]));
            Assert.Equal(ExitCodes.Failed, run.ExitCode);
            Assert.Contains("Nothing was written", run.Error);
        }
        Assert.Contains("two files named", Run(new PlannedFile("a.x", [1]), new PlannedFile("A.x", [2])).Error);
        Assert.Contains("broken", Run(new PlannedFile("a.x", [1]), new PlannedFile("b.x", null, () => throw new InvalidDataException("broken"))).Error);
        Assert.Contains("Nothing in 'a.fake'", Run().Error);
        Assert.False(Directory.Exists(_bench.File("out")));
        Assert.False(File.Exists(_bench.File("up.x")));
    }

    [Fact]
    public void The_games_folder_takes_files_only_under_user_maps()
    {
        string path = _bench.Write("rock.tga", Tga());
        // an install that is not the session's: known by its files
        _bench.Write("other install/tables.vpp", [1]);
        Directory.CreateDirectory(_bench.File("game/user_maps"));
        foreach (string install in new[] { "game", "other install" })
        {
            var before = Files(_bench.File(install));
            foreach (string place in new[] { "", "/", "/rock.dds", "/new/deeper", "/user_maps/../data", "/user_maps2" })
                Refused(ExitCodes.FileError, "game's own files", "convert", path, "--to", "dds", "--out", _bench.File(install + place));
            // the way to go is a folder outside the game
            Refused(ExitCodes.FileError, "outside the game", "convert", path, "--to", "dds", "--out", _bench.File(install));
            Refused(ExitCodes.FileError, "game's own files", "extract", _bench.SamplePackfile(), "--filter", "*", "--out", _bench.File(install + "/data"));
            Assert.Equal(before, Files(_bench.File(install)));
            Convert(path, "dds", install + "/user_maps/textures");
            Assert.True(File.Exists(_bench.File(install + "/user_maps/textures/rock.dds")));
        }
    }

    [Fact]
    public void A_link_into_the_games_folder_is_followed()
    {
        // a junction: unlike a symbolic link, every account may make one
        string link = _bench.File("link");
        using (var made = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{_bench.File("game")}\"") { CreateNoWindow = true, RedirectStandardOutput = true })!)
            made.WaitForExit();
        Assert.True(Directory.Exists(link));
        Refused(ExitCodes.FileError, "game's own files", "convert", _bench.Write("rock.tga", Tga()), "--to", "dds", "--out", link);
        Directory.Delete(link);
        Assert.Empty(Files(_bench.File("game")));
    }

    // ── Entries, damage, cultures ───────────────────────────────────────────

    [Fact]
    public void An_entry_converts_as_the_file_does()
    {
        byte[] image = Tga();
        string pack = _bench.Packfile("maps.vpp", ("rock.tga", image), ("con.tga", image), ("inner.vpp", File.ReadAllBytes(_bench.SamplePackfile())));
        Convert(_bench.Write("rock.tga", image), "dds", "file");
        Convert(pack, "dds", "entry", "--entry", "rock.tga");
        Assert.Equal(Files(_bench.File("file")), Files(_bench.File("entry")));
        // an entry's name becomes a file's: one Windows would not take is refused, unless --out names the file
        Refused(ExitCodes.Failed, "device", "convert", pack, "--entry", "con.tga", "--to", "dds", "--out", _bench.File("bad/"));
        Convert(pack, "dds", "bad/fine.dds", "--entry", "con.tga");
        Refused(ExitCodes.FileError, "no entry named", "convert", pack, "--entry", "none.tga", "--to", "dds", "--out", _bench.File("bad"));
        Refused(ExitCodes.Failed, "converts to nothing", "convert", pack, "--entry", "inner.vpp", "--to", "dds", "--out", _bench.File("bad"));
    }

    [Fact]
    public void Damaged_files_end_in_a_clean_error_and_write_nothing()
    {
        var random = new Random(20261227);
        foreach (var (name, to, good) in ((string, string, byte[])[])
        [
            ("a.tga", "dds", Tga()), ("a.peg", "tga", SyntheticPeg.Sample()), ("a.vse", "wav", SyntheticSounds.OneShotVse()), ("a.wav", "ogg", SyntheticSounds.Wav24(SyntheticSounds.Sine(20), 1, 22_050)),
            ("a.vbm", "atx", Vbm()), ("a.vbm", "png", Vbm()), ("a.vf", "png", Font()),
        ])
        {
            for (int i = 0; i < 24; i++)
            {
                byte[] bytes = i < 8 ? good[..(good.Length * i / 8)] : [.. good];
                if (i >= 8) bytes.AsSpan(random.Next(Math.Min(bytes.Length, 96)), 4).Fill((byte)(i % 3 == 0 ? 0xFF : i % 3 == 1 ? 0x7F : random.Next(256)));
                string path = _bench.Write(name, bytes), folder = _bench.File($"damaged/{to}-{name}-{i}");
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var run = _bench.Run("convert", path, "--to", to, "--out", folder, "--max-output-bytes", "50000000");
                Assert.True(run.ExitCode is ExitCodes.Success or ExitCodes.Failed, $"{name} {i}: exit {run.ExitCode} {run.Error}");
                Assert.False(run.Error.Contains("unexpectedly", StringComparison.Ordinal) || run.Error.Contains("   at ", StringComparison.Ordinal), $"{name} {i}: {run.Error}");
                if (run.ExitCode == ExitCodes.Failed) Assert.False(Directory.Exists(folder), $"{name} {i}");
                Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"{name} {i} took {watch.Elapsed}");
            }
        }
    }

    [Fact]
    public void Output_and_files_are_the_same_in_every_culture()
    {
        string sound = _bench.Write("loop.vse", SyntheticSounds.LoopingVse()), pack = _bench.Write("menu.peg", SyntheticPeg.Sample()), bitmap = _bench.Write("glow.vbm", Vbm()), image = _bench.Write("odd.tga", Tga(33, 30));
        (string[] Printed, List<SortedDictionary<string, string>> Written) Run(string culture)
        {
            var before = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            try
            {
                var printed = new List<string>();
                var written = new List<SortedDictionary<string, string>>();
                foreach (var (path, to) in new[] { (sound, "wav"), (sound, "ogg"), (pack, "tga"), (bitmap, "atx"), (image, "dds") })
                {
                    string folder = _bench.File("culture");
                    if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
                    printed.Add(_bench.Run("conversions", path).Output + _bench.Run("conversions", path, "--json").Output);
                    printed.Add(_bench.Run("convert", path, "--to", to, "--out", folder).Output);
                    printed.Add(_bench.Run("convert", path, "--to", to, "--out", folder, "--dry-run", "--overwrite", "--json").Output);
                    printed.Add(_bench.Run("convert", path, "--to", to, "--out", folder).Error);
                    written.Add(Files(folder));
                }
                return ([.. printed], written);
            }
            finally { CultureInfo.CurrentCulture = before; }
        }
        var (english, englishFiles) = Run("en-US");
        var (german, germanFiles) = Run("de-DE");
        Assert.Equal(english, german);
        Assert.Equal(englishFiles, germanFiles);
        Assert.All(englishFiles.Where((_, i) => i != 1), f => Assert.NotEmpty(f));
    }
}
