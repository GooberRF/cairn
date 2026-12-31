using System.Globalization;
using Cairn.Assets;
using Cairn.Formats.Gltf;
using Cairn.Formats.Obj;
using Cairn.Lvl.Conversion;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;
using Cairn.Lvl.Tests;
using Cairn.Lvl.Writing;
using Cairn.Rfa.Formats.V3d;

namespace Cairn.Automation.Tests;

/// <summary>
/// The conversions of levels, group files and Cube engine maps, and those of meshes, glTF and OBJ files to group files:
/// each writes what the module's converter writes with the window's defaults, byte for byte.
/// </summary>
public sealed class LevelConversionTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    // ── Helpers ─────────────────────────────────────────────────────────────

    private string[] Arguments(string path, string to, string outName, params string[] more) =>
        ["convert", path, "--to", to, "--out", _bench.File(outName) + "/", "--json", "--max-chars", "10000000", .. more];

    private JsonObject Convert(string path, string to, string outName, params string[] more)
    {
        var run = _bench.Run(Arguments(path, to, outName, more));
        Assert.True(run.ExitCode == ExitCodes.Success, run.Error + run.Output);
        return run.Json;
    }

    private string Refused(int exit, string path, string to, string outName, params string[] more)
    {
        var before = Files(_bench.File(outName));
        // the message is on standard error when the output is not JSON
        var run = _bench.Run([.. Arguments(path, to, outName, more).Where(a => a != "--json")]);
        Assert.True(run.ExitCode == exit, $"exit {run.ExitCode}: {run.Error}{run.Output}");
        AssertPlain(run);
        Assert.Equal(before, Files(_bench.File(outName)));
        return run.Error;
    }

    private static void AssertPlain(CliRun run)
    {
        foreach (string text in new[] { run.Output, run.Error })
        {
            Assert.DoesNotContain("unexpectedly", text, StringComparison.Ordinal);
            Assert.DoesNotContain("   at Cairn.", text, StringComparison.Ordinal);
        }
    }

    private static SortedDictionary<string, string> Files(string folder) => new(Directory.Exists(folder)
        ? Directory.GetFiles(folder, "*", SearchOption.AllDirectories).ToDictionary(f => Path.GetRelativePath(folder, f), f => System.Convert.ToHexString(File.ReadAllBytes(f)))
        : [], StringComparer.Ordinal);

    private static string[] Reported(JsonObject json) => [.. json["files"]!.AsArray().Select(f => Path.GetFileName(f!["path"]!.ToString()))];

    private static string[] ReusedNames(JsonObject json) => [.. json["files"]!.AsArray().Where(f => f!["reused"] is not null).Select(f => Path.GetFileName(f!["path"]!.ToString())).Order(StringComparer.Ordinal)];

    /// <summary>What the module writes itself into a folder of its own: the converter called directly, then its writer.</summary>
    private SortedDictionary<string, string> Direct(string folder, string mainName, LvlConversion conversion)
    {
        Assert.True(conversion.HasOutput, conversion.Report.ToText());
        string path = _bench.File($"{folder}/{mainName}");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var written = conversion.WriteTo(path);
        Assert.Equal(written.Select(Path.GetFileName).Order(StringComparer.Ordinal), Directory.GetFiles(Path.GetDirectoryName(path)!).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        return Files(_bench.File(folder));
    }

    private static (string Code, string Message)[] Findings(JsonObject json) => [.. json["findings"]!.AsArray().Select(f => (f!["code"]!.ToString(), f["message"]!.ToString()))];

    private static (string Code, string Message)[] Findings(LvlConversion conversion) => [.. conversion.Report.Issues.Select(i => (i.Code, i.Message))];

    private AssetResolver Resolver(string file) => new(new AssetResolverOptions { DocumentFolder = Path.GetDirectoryName(file), GameDirectory = _bench.File("game") });

    // ── What each file converts to ──────────────────────────────────────────

    [Theory]
    [InlineData("stock.rfl", "gltf glb obj v3m rfg")]
    [InlineData("second.rfl", "gltf glb obj v3m rfg")]
    [InlineData("level_01.xff", "gltf glb obj v3m rfg")]
    [InlineData("group.rfg", "gltf glb obj v3m")]
    [InlineData("octa.ogz", "rfg")]
    [InlineData("assault.cgz", "rfg")]
    public void The_targets_are_the_windows(string name, string targets)
    {
        var listed = _bench.Run("conversions", _bench.Write(name, LevelHandlerTests.Bytes(name)), "--json").Json["conversions"]!.AsArray();
        Assert.Equal(targets, string.Join(' ', listed.Select(c => c!["target"]!.ToString())));
        // no route writes a level
        Assert.DoesNotContain(listed, c => c!["target"]!.ToString() is "rfl" or "xff" or "ogz" or "cgz");
    }

    [Fact]
    public void The_options_show_the_defaults_of_the_kind_of_file()
    {
        JsonObject[] Options(string name, string target, byte[]? bytes = null)
        {
            var listed = _bench.Run("conversions", _bench.Write(name, bytes ?? LevelHandlerTests.Bytes(name)), "--json", "--max-chars", "1000000").Json["conversions"]!.AsArray();
            return [.. listed.Single(c => c!["target"]!.ToString() == target)!["options"]!.AsArray().Select(o => o!.AsObject())];
        }
        static string Names(JsonObject[] options) => string.Join(' ', options.Select(o => o["name"]!.ToString()));
        static JsonObject Named(JsonObject[] options, string name) => options.Single(o => o["name"]!.ToString() == name);

        Assert.Equal("geometry movers leaveOutFaces ordinaryFaces objects textures brushTransforms lightmapUvs", Names(Options("stock.rfl", "gltf")));
        Assert.Equal("geometry movers leaveOutFaces ordinaryFaces textures triangulate metadata", Names(Options("stock.rfl", "obj")));
        Assert.Equal("leaveOutFaces ordinaryFaces submeshes", Names(Options("group.rfg", "v3m")));
        Assert.Contains("clutterAsMeshes", Names(Options("second.rfl", "rfg")), StringComparison.Ordinal);
        Assert.DoesNotContain("clutterAsMeshes", Names(Options("stock.rfl", "rfg")), StringComparison.Ordinal);
        Assert.EndsWith("scale copyTextures", Names(Options("level_01.xff", "rfg")), StringComparison.Ordinal);

        var octa = Options("octa.ogz", "rfg");
        Assert.Equal("scale detailLevel copyTextures materialMaps namePrefix objects", Names(octa));
        Assert.True((bool)Named(octa, "materialMaps")["default"]!);
        Assert.Equal(CubeConvertOptions.DefaultNamePrefix("octa.ogz"), Named(octa, "namePrefix")["default"]!.ToString());
        Assert.Equal(CubeConvertOptions.DefaultScale(CubeGame.Sauerbraten), (float)Named(octa, "scale")["default"]!);
        var assault = Options("assault.cgz", "rfg");
        Assert.Equal("scale copyTextures namePrefix objects", Names(assault));
        Assert.Equal(CubeConvertOptions.DefaultScale(CubeGame.AssaultCube), (float)Named(assault, "scale")["default"]!);
        // Tesseract and Cube have scales and objects of their own
        var tesseract = Options("tess.ogz", "rfg", TesseractRoom());
        Assert.Equal(CubeConvertOptions.DefaultScale(CubeGame.Tesseract), (float)Named(tesseract, "scale")["default"]!);
    }

    // ── Levels and group files ──────────────────────────────────────────────

    public static TheoryData<string, string> LevelTargets
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (string name in new[] { "stock.rfl", "alpine.rfl", "second.rfl", "level_01.xff", "group.rfg" })
            {
                foreach (string target in new[] { "gltf", "glb", "obj", "v3m", "rfg" })
                {
                    if (name != "group.rfg" || target != "rfg") data.Add(name, target);
                }
            }
            return data;
        }
    }

    /// <summary>A level converted as the window did it before the job was shared: the reader, the textures, the converter.</summary>
    private LvlConversion Level(string path, string target, Func<LvlConvertOptions, LvlConvertOptions>? change = null)
    {
        string name = Path.GetFileName(path);
        var resolver = Resolver(path);
        var options = new LvlConvertOptions { Target = LvlConvertOptions.TargetOf("." + target)!.Value };
        if (change is not null) options = change(options);
        var level = LvlSource.Read(File.ReadAllBytes(path), name, LvlSource.IsXffName(name)
            ? new XffLevelReadOptions { Scale = options.Xff.Scale, ReadFile = f => File.Exists(Path.Combine(Path.GetDirectoryName(path)!, f)) ? File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(path)!, f)) : null }
            : null);
        options = options with { TextureResolver = LvlTextureSources.ForConversion(level, path, null, resolver, null) };
        if (level.Level?.IsRf2 == true) options = options with { Rf2 = LvlTextureSources.Complete(options.Rf2, name, path, null, null) };
        return LvlConverter.Convert(level.Input, options, LvlConvertJobs.MainName(name, options.Target));
    }

    [Theory]
    [MemberData(nameof(LevelTargets))]
    public void A_level_becomes_what_the_converter_makes(string name, string target)
    {
        string path = _bench.Write("in/" + name, LevelHandlerTests.Bytes(name));
        if (name == "level_01.xff") _bench.Write("in/lvl1a_door01.xff", XffLevelTests.Door());
        var direct = Level(path, target);
        var json = Convert(path, target, "out");
        Assert.Equal(Direct("direct", LvlConvertJobs.MainName(name, direct.Target), direct), Files(_bench.File("out")));
        Assert.Equal(Findings(direct), Findings(json));
        Assert.Equal(LvlConvertJobs.MainName(name, direct.Target), Reported(json)[0]);
    }

    [Fact]
    public void A_level_with_nothing_to_convert_is_refused_in_the_converters_words()
    {
        // a group file with no groups
        string path = _bench.Write("in/none.rfg", new LvlBytes(300).U32(RfgReader.Magic).I32(300).I32(0).ToArray());
        var direct = Level(path, "obj");
        Assert.False(direct.HasOutput);
        Assert.Contains(direct.Report.Issues.First(i => i.Severity == LvlIssueSeverity.Error).Message, Refused(ExitCodes.Failed, path, "obj", "out"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_options_reach_the_converter()
    {
        string path = _bench.Write("in/level_01.xff", LevelHandlerTests.Bytes("level_01.xff"));
        Convert(path, "obj", "obj", "--options", """{"scale":2,"triangulate":true,"metadata":false,"textures":false}""");
        Assert.Equal(Direct("direct-obj", "level_01.obj", Level(path, "obj", o => o with { Xff = o.Xff with { Scale = 2 }, ObjTriangulate = true, ObjMetadata = false, ExportTextures = false })), Files(_bench.File("obj")));
        Assert.NotEqual(Direct("default-obj", "level_01.obj", Level(path, "obj")), Files(_bench.File("obj")));

        string second = _bench.Write("in/second.rfl", LevelHandlerTests.Bytes("second.rfl"));
        Convert(second, "rfg", "rfg", "--options", """{"lightScale":2.5,"fillLights":false,"keepCoronas":false}""");
        Assert.Equal(Direct("direct-rfg", "second.rfg", Level(second, "rfg", o => o with { Rf2 = o.Rf2 with { LightScale = 2.5f, FillLights = false, KeepCoronas = false } })), Files(_bench.File("rfg")));
    }

    [Fact]
    public void Textures_come_from_beside_the_level_then_the_search_folders()
    {
        string path = _bench.Write("in/group.rfg", LevelHandlerTests.Bytes("group.rfg"));
        string texture = _bench.Run("inspect", path, "--detail", "normal", "--json").Json["details"]!["references"]!.AsArray().First(r => r!["kind"]!.ToString() == "texture")!["name"]!.ToString();
        string image = Path.ChangeExtension(texture, ".tga");
        Assert.DoesNotContain(Reported(Convert(path, "gltf", "none")), n => n.EndsWith(".png", StringComparison.Ordinal));

        _bench.Write("search/" + image, CubeModelTestWriter.Image());
        Assert.Contains(Reported(Convert(path, "gltf", "searched", "--search", _bench.File("search"))), n => n.EndsWith(".png", StringComparison.Ordinal));

        _bench.Write("in/" + image, CubeModelTestWriter.Image());
        Assert.Contains(Reported(Convert(path, "gltf", "beside")), n => n.EndsWith(".png", StringComparison.Ordinal));
        Assert.Equal(Direct("direct", "group.gltf", Level(path, "gltf")), Files(_bench.File("beside")));

        // a level in a packfile finds the packfile's
        string packfile = _bench.Packfile("levels.vpp", ("group.rfg", LevelHandlerTests.Bytes("group.rfg")), (image, CubeModelTestWriter.Image()));
        Convert(packfile, "gltf", "entry", "--entry", "group.rfg");
        Assert.Equal(Files(_bench.File("beside")), Files(_bench.File("entry")));
    }

    [Theory]
    [InlineData("alpine.rfl", "rfg")]
    [InlineData("second.rfl", "rfg")]
    [InlineData("level_01.xff", "v3m")]
    [InlineData("group.rfg", "obj")]
    [InlineData("octa.ogz", "rfg")]
    [InlineData("assault.cgz", "rfg")]
    public void An_entry_of_a_packfile_converts_as_the_file_does(string name, string target)
    {
        string packfile = _bench.Packfile("pack.vpp", ("other.txt", [1]), (name, LevelHandlerTests.Bytes(name)));
        Convert(_bench.Write(name, LevelHandlerTests.Bytes(name)), target, "file");
        Convert(packfile, target, "entry", "--entry", name);
        Assert.Equal(Files(_bench.File("file")), Files(_bench.File("entry")));
    }

    // ── Meshes, glTF and OBJ to group files ─────────────────────────────────

    [Fact]
    public void Meshes_gltf_and_obj_files_become_the_group_file_the_converter_makes()
    {
        string source = _bench.Write("in/box.rfg", LevelHandlerTests.Bytes("group.rfg"));
        foreach (string to in new[] { "gltf", "glb", "obj", "v3m" }) Convert(source, to, "models-" + to);
        foreach (string to in new[] { "gltf", "glb", "obj", "v3m" })
        {
            string path = _bench.File($"models-{to}/box.{to}");
            byte[] bytes = File.ReadAllBytes(path);
            string folder = Path.GetDirectoryName(path)!;
            LvlConversion Make(RfgImportOptions options)
            {
                if (to == "v3m") return LvlConverter.MeshToRfg(V3dReader.Read(bytes, "box.v3m"), "box.v3m", options);
                if (to != "obj") return LvlConverter.GltfToRfg(GltfReader.Read(bytes, "box." + to, f => File.Exists(Path.Combine(folder, f)) ? File.ReadAllBytes(Path.Combine(folder, f)) : null), "box." + to, options);
                var obj = ObjReader.Read(bytes, "box.obj");
                return LvlConverter.ObjToRfg(obj, ObjReader.ReadMaterialLibraries(obj, folder).Materials, "box.obj", options);
            }
            var json = Convert(path, "rfg", "group-" + to);
            Assert.Equal(Direct("direct-" + to, "box.rfg", Make(new RfgImportOptions())), Files(_bench.File("group-" + to)));
            Assert.Equal(Findings(Make(new RfgImportOptions())), Findings(json));

            Convert(path, "rfg", "detail-" + to, "--options", """{"brushKind":"detail"}""");
            Assert.Equal(Direct("direct-detail-" + to, "box.rfg", Make(new RfgImportOptions { BrushKind = RfgBrushKind.Detail })), Files(_bench.File("detail-" + to)));

            var options = _bench.Run("conversions", path, "--json", "--max-chars", "1000000").Json["conversions"]!.AsArray().Single(c => c!["target"]!.ToString() == "rfg")!["options"]!.AsArray();
            Assert.Equal(to is "gltf" or "glb" ? "brushKind lod objects" : "brushKind lod", string.Join(' ', options.Select(o => o!["name"]!.ToString())));
        }

        // the entries beside one in a packfile are its buffers
        string packfile = _bench.Packfile("models.vpp", [.. Directory.GetFiles(_bench.File("models-gltf")).Select(f => (Path.GetFileName(f), File.ReadAllBytes(f)))]);
        Convert(packfile, "rfg", "entry", "--entry", "box.gltf");
        Assert.Equal(Files(_bench.File("group-gltf")), Files(_bench.File("entry")));
        Assert.Contains("'lod'", Refused(ExitCodes.BadCommandLine, _bench.File("models-v3m/box.v3m"), "rfg", "refused", "--options", """{"lod":9}"""), StringComparison.Ordinal);
    }

    // ── Cube engine maps ────────────────────────────────────────────────────

    /// <summary>A room with two of the first map model, a pair of teleporters and a light.</summary>
    private static byte[] SauerbratenRoom() => Room(new OgzTestWriter { WorldSize = 16 }.StringVar("maptitle", "A test map"))
        .Entity(4, 4, 4, 2, 90, 0).Entity(5, 4, 4, 2).Entity(2, 2, 1, 19, 5).Entity(4, 6, 1, 20, 90, 5).Entity(4, 4, 4, 1, 64, 255, 255, 255).Bytes();

    private static byte[] TesseractRoom() => Room(new OgzTestWriter { Magic = "TMAP", Version = 1, GameIdent = "Tesseract", WorldSize = 16 }).Entity(4, 4, 4, 2).Bytes();

    private static OgzTestWriter Room(OgzTestWriter w) => w.Leaf(OgzTestWriter.Empty).Leaves(OgzTestWriter.Solid, 7);

    /// <summary>A Sauerbraten folder with two textures, a map model and the teleporter's.</summary>
    private string Install(string name = "sauer")
    {
        _bench.Write(name + "/data/default_map_settings.cfg", "texture 0 sky.tga\ntexture 0 a/stone01b.tga\ntexture 0 a/floor.tga\nmmodel \"box\"\n"u8.ToArray());
        foreach (string image in new[] { "packages/sky.tga", "packages/a/stone01b.tga", "packages/a/floor.tga", "packages/models/box/skin.tga", "packages/models/teleporter/skin.tga" }) _bench.Write($"{name}/{image}", CubeModelTestWriter.Image());
        _bench.Write(name + "/packages/models/box/tris.md2", CubeModelTestWriter.Triangle());
        _bench.Write(name + "/packages/models/box/md2.cfg", "md2skin * skin.tga\n"u8.ToArray());
        _bench.Write(name + "/packages/models/teleporter/tris.md2", CubeModelTestWriter.Triangle());
        return _bench.File(name);
    }

    private static LvlConvertOptions CubeDefaults(string mapName) => new() { Target = LvlConvertTarget.Rfg, Cube = new CubeConvertOptions { NamePrefix = CubeConvertOptions.DefaultNamePrefix(mapName) } };

    [Fact]
    public void A_sauerbraten_map_becomes_the_converters_group_file_side_files_and_information()
    {
        string install = Install(), map = _bench.Write("in/room.ogz", SauerbratenRoom());
        var direct = CubeLevelConversion.ConvertOgz(File.ReadAllBytes(map), map, CubeDefaults("room.ogz"), [install]);
        var json = Convert(map, "rfg", "out", "--install", install);
        var written = Files(_bench.File("out"));
        Assert.Equal(Direct("direct", "room.rfg", direct), written);
        Assert.Equal(System.Convert.ToHexString(RfgWriter.Write((RfGroupFile)direct.Output!, new RfgWriteOptions { Version = RfgReader.AlpineVersion }).Bytes), written["room.rfg"]);
        Assert.Contains("room_info.txt", written.Keys);
        string prefix = CubeConvertOptions.DefaultNamePrefix("room.ogz");
        Assert.All(written.Keys.Where(n => n is not ("room.rfg" or "room_info.txt")), n => Assert.StartsWith(prefix, n, StringComparison.Ordinal));
        foreach (string extension in new[] { ".v3m", ".vfx", ".tga" }) Assert.Contains(written.Keys, n => n.EndsWith(extension, StringComparison.Ordinal));
        Assert.Equal("room.rfg", Reported(json)[0]);

        // the report's codes are the findings, and all of them are explained
        Assert.Equal(Findings(direct), Findings(json));
        Assert.NotEmpty(Findings(json));
        var known = new LevelHandler().Rules.Select(r => r.Code).ToHashSet(StringComparer.Ordinal);
        Assert.All(Findings(json), f => Assert.Contains(f.Code, known));
    }

    [Fact]
    public void A_map_inside_its_install_needs_no_install_option()
    {
        string install = Install();
        _bench.Write("sauer/packages/base/room.ogz", SauerbratenRoom());
        string inside = _bench.File("sauer/packages/base/room.ogz"), outside = _bench.Write("in/room.ogz", SauerbratenRoom());
        Assert.Contains(Reported(Convert(inside, "rfg", "inside")), n => n.EndsWith(".v3m", StringComparison.Ordinal));
        Assert.DoesNotContain(Reported(Convert(outside, "rfg", "outside")), n => n.EndsWith(".v3m", StringComparison.Ordinal));
        Assert.Equal(Direct("direct", "room.rfg", CubeLevelConversion.ConvertOgz(File.ReadAllBytes(inside), inside, CubeDefaults("room.ogz"), null)), Files(_bench.File("inside")));

        // folders given in order are searched as one
        Directory.CreateDirectory(_bench.File("empty"));
        Convert(outside, "rfg", "two", "--install", _bench.File("empty"), "--install", install);
        Assert.Equal(Direct("direct-two", "room.rfg", CubeLevelConversion.ConvertOgz(File.ReadAllBytes(outside), outside, CubeDefaults("room.ogz"), [_bench.File("empty"), install])), Files(_bench.File("two")));
    }

    [Fact]
    public void Tesseract_and_AssaultCube_maps_become_what_the_converter_makes()
    {
        _bench.Write("tess/config/default_map_settings.cfg", "texture 0 sky.tga\ntexture 0 a/wall.tga\nmapmodel \"box\"\n"u8.ToArray());
        _bench.Write("tess/media/texture/a/wall.tga", CubeModelTestWriter.Image());
        _bench.Write("tess/media/model/mapmodel/box/obj.cfg", "objload box.obj\nobjskin * skin.tga\n"u8.ToArray());
        _bench.Write("tess/media/model/mapmodel/box/box.obj", "v 0 0 0\nv 0 0 8\nv -8 0 0\nvt 0 0\nvt 1 0\nvt 0 1\nf 1/1 2/2 3/3\n"u8.ToArray());
        _bench.Write("tess/media/model/mapmodel/box/skin.tga", CubeModelTestWriter.Image());
        string tess = _bench.Write("in/hall.ogz", TesseractRoom());
        Convert(tess, "rfg", "tess-out", "--install", _bench.File("tess"));
        Assert.Equal(Direct("tess-direct", "hall.rfg", CubeLevelConversion.ConvertOgz(File.ReadAllBytes(tess), tess, CubeDefaults("hall.ogz"), [_bench.File("tess")])), Files(_bench.File("tess-out")));
        Assert.Contains(Files(_bench.File("tess-out")).Keys, n => n.EndsWith(".v3m", StringComparison.Ordinal));

        string assault = _bench.Write("in/yard.cgz", LevelHandlerTests.Bytes("assault.cgz"));
        Convert(assault, "rfg", "assault-out");
        Assert.Equal(Direct("assault-direct", "yard.rfg", CubeLevelConversion.ConvertCgz(File.ReadAllBytes(assault), assault, CubeDefaults("yard.cgz"), null)), Files(_bench.File("assault-out")));
        Assert.Contains("yard_info.txt", Files(_bench.File("assault-out")).Keys);
    }

    [Fact]
    public void The_name_prefix_and_the_other_choices_are_used_and_checked()
    {
        string install = Install(), map = _bench.Write("in/room.ogz", SauerbratenRoom());
        Convert(map, "rfg", "mine", "--install", install, "--options", """{"namePrefix":"zz_"}""");
        var names = Files(_bench.File("mine")).Keys.Where(n => n is not ("room.rfg" or "room_info.txt")).ToList();
        Assert.NotEmpty(names);
        Assert.All(names, n => Assert.StartsWith("zz_", n, StringComparison.Ordinal));
        Convert(map, "rfg", "bare", "--install", install, "--options", """{"namePrefix":""}""");
        Assert.Contains("box.v3m", Files(_bench.File("bare")).Keys);

        var options = CubeDefaults("room.ogz");
        options = options with { Cube = options.Cube with { Scale = 0.25f, DetailLevel = 8, CopyTextures = false, Objects = CubeObjectChoices.With(options.Cube.Objects, CubeObjectKinds.Lights, CubeGame.Sauerbraten) } };
        Convert(map, "rfg", "chosen", "--install", install, "--options", """{"scale":0.25,"detailLevel":8,"copyTextures":false,"objects":["lights"]}""");
        Assert.Equal(Direct("chosen-direct", "room.rfg", CubeLevelConversion.ConvertOgz(File.ReadAllBytes(map), map, options, [install])), Files(_bench.File("chosen")));

        foreach (var (text, says) in new[]
        {
            ("""{"namePrefix":"a b"}""", CubeConvertOptions.NamePrefixRule), ("""{"namePrefix":"../x"}""", CubeConvertOptions.NamePrefixRule), ("""{"namePrefix":"waytoolongprefix_"}""", CubeConvertOptions.NamePrefixRule),
            ("""{"detailLevel":3}""", "'detailLevel'"), ("""{"detailLevel":64}""", "'detailLevel'"), ("""{"scale":0}""", "'scale'"), ("""{"objects":["cars"]}""", "'objects'"), ("""{"colour":1}""", "'colour'"),
        })
            Assert.Contains(says, Refused(ExitCodes.BadCommandLine, map, "rfg", "refused", "--options", text), StringComparison.Ordinal);
        Assert.Contains("'detailLevel'", Refused(ExitCodes.BadCommandLine, _bench.Write("in/yard.cgz", LevelHandlerTests.Bytes("assault.cgz")), "rfg", "refused", "--options", """{"detailLevel":4}"""), StringComparison.Ordinal);
        Assert.Contains("'lightScale'", Refused(ExitCodes.BadCommandLine, _bench.Write("in/second.rfl", LevelHandlerTests.Bytes("second.rfl")), "rfg", "refused", "--options", """{"lightScale":0}"""), StringComparison.Ordinal);
        // several files need a folder
        var one = _bench.Run("convert", map, "--to", "rfg", "--out", _bench.File("one.rfg"));
        Assert.Equal(ExitCodes.BadCommandLine, one.ExitCode);
        Assert.False(File.Exists(_bench.File("one.rfg")));
    }

    [Fact]
    public void Material_maps_become_atx_files_unless_the_option_is_off()
    {
        string install = Install(), map = _bench.Write("in/room.ogz", SauerbratenRoom());
        _bench.Write("sauer/data/default_map_settings.cfg", "setshader bumpworld\ntexture 0 sky.tga\ntexture 0 a/stone01b.tga\ntexture n a/stone_n.tga\ntexture 0 a/floor.tga\ntexscroll 1 0\n"u8.ToArray());
        _bench.Write("sauer/packages/a/stone_n.tga", CubeModelTestWriter.Image());
        Convert(map, "rfg", "on", "--install", install);
        var files = Files(_bench.File("on"));
        Assert.Equal(Direct("on-direct", "room.rfg", CubeLevelConversion.ConvertOgz(File.ReadAllBytes(map), map, CubeDefaults("room.ogz"), [install])), files);
        string prefix = CubeConvertOptions.DefaultNamePrefix("room.ogz");
        Assert.Contains(prefix + "stone01b_fx.atx", files.Keys);
        Assert.Contains(prefix + "stone_n.tga", files.Keys);
        var checkedFiles = _bench.Run("check", _bench.File("on/" + prefix + "stone01b_fx.atx"), "--json", "--min-severity", "warning").Json;
        Assert.Empty(checkedFiles["findings"]!.AsArray());

        Convert(map, "rfg", "off", "--install", install, "--options", """{"materialMaps":false}""");
        Assert.DoesNotContain(Files(_bench.File("off")).Keys, n => n.EndsWith(".atx", StringComparison.Ordinal) || n.Contains("stone_n", StringComparison.Ordinal));
        // the older games' textures are images only
        Assert.Contains("'materialMaps'", Refused(ExitCodes.BadCommandLine, _bench.Write("in/yard.cgz", LevelHandlerTests.Bytes("assault.cgz")), "rfg", "refused", "--options", """{"materialMaps":true}"""), StringComparison.Ordinal);
    }

    [Fact]
    public void A_rerun_reuses_its_files_and_replaces_only_its_own_information()
    {
        string install = Install(), map = _bench.Write("in/room.ogz", SauerbratenRoom());
        Convert(map, "rfg", "out", "--install", install);
        var first = Files(_bench.File("out"));
        string[] side = [.. first.Keys.Where(n => n is not ("room.rfg" or "room_info.txt"))];

        // the group file is the author's to replace
        Assert.Contains("room.rfg", Refused(ExitCodes.FileError, map, "rfg", "out", "--install", install), StringComparison.Ordinal);

        var old = new DateTime(2001, 2, 3, 4, 5, 6, DateTimeKind.Utc);
        foreach (string name in first.Keys) File.SetLastWriteTimeUtc(_bench.File("out/" + name), old);
        var again = Convert(map, "rfg", "out", "--install", install, "--overwrite");
        Assert.Equal(first, Files(_bench.File("out")));
        Assert.Equal(side.Order(StringComparer.Ordinal), ReusedNames(again));
        Assert.All(side, n => Assert.Equal(old, File.GetLastWriteTimeUtc(_bench.File("out/" + n))));
        Assert.All(new[] { "room.rfg", "room_info.txt" }, n => Assert.NotEqual(old, File.GetLastWriteTimeUtc(_bench.File("out/" + n))));

        // without the group file nothing needs --overwrite: its own information file is replaced, the rest is reused
        File.Delete(_bench.File("out/room.rfg"));
        Convert(map, "rfg", "out", "--install", install);
        Assert.Equal(first, Files(_bench.File("out")));
    }

    [Fact]
    public void A_file_that_is_not_the_conversions_is_never_overwritten()
    {
        string install = Install(), map = _bench.Write("in/room.ogz", SauerbratenRoom());
        Convert(map, "rfg", "clean", "--install", install);
        string taken = Files(_bench.File("clean")).Keys.First(n => n.EndsWith("skin.tga", StringComparison.Ordinal));
        byte[] mine = [1, 2, 3], notes = "my own notes"u8.ToArray();
        foreach (string folder in new[] { "out", "direct" })
        {
            _bench.Write($"{folder}/{taken}", mine);
            _bench.Write($"{folder}/room_info.txt", notes);
        }

        var planned = Convert(map, "rfg", "out", "--install", install, "--dry-run");
        Assert.Equal([taken, "room_info.txt"], Files(_bench.File("out")).Keys.OrderBy(k => k == "room_info.txt"));
        string next = Path.GetFileNameWithoutExtension(taken) + "_2.tga";
        Assert.Contains(next, Reported(planned));
        Assert.DoesNotContain(taken, Reported(planned));
        Assert.DoesNotContain("room_info.txt", Reported(planned));

        // not even with --overwrite, which is about the group file
        var json = Convert(map, "rfg", "out", "--install", install, "--overwrite");
        Assert.Equal(Reported(planned), Reported(json));
        Assert.Equal(mine, File.ReadAllBytes(_bench.File("out/" + taken)));
        Assert.Equal(notes, File.ReadAllBytes(_bench.File("out/room_info.txt")));
        CubeLevelConversion.ConvertOgz(File.ReadAllBytes(map), map, CubeDefaults("room.ogz"), [install]).WriteTo(_bench.File("direct/room.rfg"));
        Assert.Equal(Files(_bench.File("direct")), Files(_bench.File("out")));
    }

    [Fact]
    public void A_dry_run_lists_what_a_real_run_writes()
    {
        string install = Install(), map = _bench.Write("in/room.ogz", SauerbratenRoom());
        foreach (string[] more in (string[][])[[], ["--overwrite"]])
        {
            var before = Files(_bench.File("out"));
            var planned = Convert(map, "rfg", "out", ["--install", install, "--dry-run", .. more]);
            Assert.Equal(before, Files(_bench.File("out")));
            var real = Convert(map, "rfg", "out", ["--install", install, .. more]);
            Assert.Equal(planned["files"]!.ToJsonString(), real["files"]!.ToJsonString());
            Assert.Equal(Reported(real).Order(StringComparer.Ordinal), Files(_bench.File("out")).Keys);
            Assert.All(real["files"]!.AsArray(), f => Assert.Equal(new FileInfo(f!["path"]!.ToString()).Length, (long)f["bytes"]!));
        }
    }

    // ── Cultures and hostile files ──────────────────────────────────────────

    [Theory]
    [InlineData("alpine.rfl", "rfg")]
    [InlineData("second.rfl", "obj")]
    [InlineData("level_01.xff", "gltf")]
    [InlineData("octa.ogz", "rfg")]
    [InlineData("assault.cgz", "rfg")]
    public void The_output_is_the_same_in_every_culture(string name, string target)
    {
        string path = _bench.Write("in/" + name, LevelHandlerTests.Bytes(name));
        CliRun Run(string culture, params string[] args)
        {
            var saved = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
                return _bench.Run(args);
            }
            finally { CultureInfo.CurrentCulture = saved; }
        }
        Assert.Equal(Run("en-US", "conversions", path, "--json"), Run("de-DE", "conversions", path, "--json"));
        var english = Run("en-US", Arguments(path, target, "out"));
        Assert.True(english.ExitCode == 0, english.Error);
        var files = Files(_bench.File("out"));
        Directory.Delete(_bench.File("out"), true);
        Assert.Equal(english, Run("de-DE", Arguments(path, target, "out")));
        Assert.Equal(files, Files(_bench.File("out")));
    }

    [Fact]
    public void Hostile_maps_are_refused_with_nothing_written()
    {
        // a view cell tree of 16 MB of zeros in a few kilobytes
        byte[] raw = new OgzTestWriter().Leaves(OgzTestWriter.Solid, 8).Raw();
        BitConverter.TryWriteBytes(raw.AsSpan(20), 1);
        byte[] deep = new byte[raw.Length + 6 + (16 << 20)];
        raw.CopyTo(deep, 0);
        foreach (var (name, bytes) in new (string, byte[])[]
        {
            ("deep.ogz", OgzTestWriter.Gzip(deep)),
            ("counts.ogz", new OgzTestWriter { EntityCountOverride = int.MaxValue }.Leaves(OgzTestWriter.Solid, 8).Bytes()),
            ("slots.ogz", new OgzTestWriter { VSlotCountOverride = int.MaxValue }.Leaves(OgzTestWriter.Solid, 8).Bytes()),
            ("counts.cgz", new CgzTestWriter { EntityCountOverride = int.MaxValue }.FillSolid().Build()),
            ("text.ogz", "not a map"u8.ToArray()), ("empty.cgz", []), ("text.rfl", "not a level"u8.ToArray()), ("empty.rfg", []),
        })
        {
            string path = _bench.Write("bad/" + name, bytes);
            Refused(ExitCodes.Failed, path, name.EndsWith(".rfg", StringComparison.Ordinal) ? "obj" : "rfg", "refused");
        }
    }

    [Fact]
    public void Slot_links_and_configs_that_never_end_convert()
    {
        // links that go round, and a config of 4 billion empty runs that then loads itself
        _bench.Write("cube/data/default_map_settings.cfg", "texture 0 a.png\ntexture 0 b.png\ntexture 0 c.png\ntexturereset 2\ntexturereset 0\nloop a 65536 [loop b 65536 []]\nexec data/default_map_settings.cfg\n"u8.ToArray());
        string map = _bench.Write("in/links.ogz", Room(new OgzTestWriter { WorldSize = 16 }.DefaultVSlots(2).VSlot(0, 0)).Bytes());
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.Contains("links.rfg", Reported(Convert(map, "rfg", "out", "--install", _bench.File("cube"))));
        Assert.InRange(watch.Elapsed.TotalSeconds, 0, 120);
    }

    [Theory]
    [InlineData("octa.ogz")]
    [InlineData("assault.cgz")]
    [InlineData("second.rfl")]
    [InlineData("level_01.xff")]
    public void A_damaged_file_converts_or_is_refused_cleanly(string name)
    {
        byte[] whole = LevelHandlerTests.Bytes(name);
        var random = new Random(name.Length);
        for (int i = 0; i < 30; i++)
        {
            byte[] copy = i < 10 ? whole[..(whole.Length * i / 10)] : [.. whole];
            for (int edit = 0; i >= 10 && edit < 4; edit++) BitConverter.GetBytes(edit % 2 == 0 ? random.Next() : -1).CopyTo(copy, random.Next(8, copy.Length - 4));
            string path = _bench.Write("bad/" + name, copy);
            var run = _bench.Run(Arguments(path, "rfg", "damaged", "--dry-run"));
            Assert.True(run.ExitCode is ExitCodes.Success or ExitCodes.Failed, $"{i}: exit {run.ExitCode}: {run.Error}");
            AssertPlain(run);
        }
    }

    // ── Real maps ───────────────────────────────────────────────────────────

    /// <summary>One small map of each game of the sample installs: file, install folders.</summary>
    private static IEnumerable<(string Map, IReadOnlyList<string> Install)> RealMaps()
    {
        foreach (var (roots, folder, pattern) in new (IReadOnlyList<string?>, string, string)[]
        {
            (LocalPaths.SauerbratenDirectories, "packages/base", "*.ogz"), ([LocalPaths.TesseractDirectory], "media/map", "*.ogz"),
            ([LocalPaths.AssaultCubeDirectory], "packages/maps/official", "*.cgz"), ([LocalPaths.AssaultCube13Directory], "packages/maps/official", "*.cgz"),
            ([LocalPaths.Cube1Directory], "packages/base", "*.cgz"),
        })
        {
            string[] there = [.. roots.OfType<string>()];
            if (there.Length == 0 || !Directory.Exists(Path.Combine(there[0], folder))) continue;
            if (new DirectoryInfo(Path.Combine(there[0], folder)).GetFiles(pattern).OrderBy(f => f.Length).ThenBy(f => f.Name, StringComparer.Ordinal).FirstOrDefault() is { } map) yield return (map.FullName, there);
        }
    }

    [Fact]
    public void A_real_map_of_each_game_becomes_what_the_converter_makes()
    {
        foreach (var (map, install) in RealMaps())
        {
            string name = Path.GetFileName(map), folder = Guid.NewGuid().ToString("N");
            var direct = LvlConvertJobs.CubeMapToRfg(File.ReadAllBytes(map), map, CubeDefaults(name), install);
            var json = Convert(map, "rfg", folder, [.. install.SelectMany(i => new[] { "--install", i })]);
            Assert.Equal(Direct(folder + "-direct", Path.ChangeExtension(name, ".rfg"), direct), Files(_bench.File(folder)));
            Assert.Equal(Findings(direct), Findings(json));
        }
    }
}
