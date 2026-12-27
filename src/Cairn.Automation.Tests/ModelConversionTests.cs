using System.Globalization;
using System.Text;
using Cairn.Assets;
using Cairn.Formats.Gltf;
using Cairn.Rfa.Animation;
using Cairn.Rfa.Assets;
using Cairn.Rfa.Formats.Legacy;
using Cairn.Rfa.Formats.Rfa;
using Cairn.Rfa.Formats.V3d;
using Cairn.Rfa.Interchange;
using Cairn.Vfx.Editing;
using Cairn.Vfx.Formats;
using Cairn.Vfx.Interchange;
using Cairn.Vfx.Rfe;

namespace Cairn.Automation.Tests;

/// <summary>The conversions of clips, meshes, effects, glTF and OBJ: each makes what the app's Core function makes with the app's defaults.</summary>
public sealed class ModelConversionTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    // ── Helpers ─────────────────────────────────────────────────────────────

    /// <summary>A copy of the sample character with its texture and clips beside it.</summary>
    private string Figure(string folder = "figure")
    {
        foreach (string file in Directory.GetFiles(Samples.File("rfa"), "sample_figure*")) _bench.Write($"{folder}/{Path.GetFileName(file)}", File.ReadAllBytes(file));
        return _bench.File($"{folder}/sample_figure.v3c");
    }

    private JsonObject Convert(string path, string to, string outName, params string[] more)
    {
        var run = _bench.Run(["convert", path, "--to", to, "--out", _bench.File(outName) + "/", "--json", "--max-chars", "10000000", .. more]);
        Assert.True(run.ExitCode == ExitCodes.Success, run.Error + run.Output);
        return run.Json;
    }

    private string Refused(int exit, string path, string to, params string[] more)
    {
        var run = _bench.Run(["convert", path, "--to", to, "--out", _bench.File("refused") + "/", .. more]);
        Assert.True(run.ExitCode == exit, $"exit {run.ExitCode}: {run.Error}{run.Output}");
        Assert.DoesNotContain("unexpectedly", run.Error);
        Assert.DoesNotContain("   at ", run.Error);
        Assert.False(Directory.Exists(_bench.File("refused")), "something was written");
        return run.Error;
    }

    private static SortedDictionary<string, string> Files(string folder) =>
        new(Directory.GetFiles(folder).ToDictionary(f => Path.GetFileName(f), f => System.Convert.ToHexString(File.ReadAllBytes(f))), StringComparer.Ordinal);

    private void AssertWritten(string outName, params (string Name, byte[] Data)[] expected) =>
        Assert.Equal(expected.OrderBy(e => e.Name, StringComparer.Ordinal).Select(e => (e.Name, System.Convert.ToHexString(e.Data))), Files(_bench.File(outName)).Select(f => (f.Key, f.Value)));

    /// <summary>That the program wrote the files the app's own writer writes to a folder.</summary>
    private void AssertSameFolder(string outName, Action<string> write)
    {
        string app = _bench.File("app-" + outName);
        Directory.CreateDirectory(app);
        write(app);
        Assert.NotEmpty(Files(app));
        Assert.Equal(Files(app), Files(_bench.File(outName)));
    }

    private static string[] Codes(JsonObject json) => [.. json["findings"]!.AsArray().Select(f => f!["code"]!.ToString())];

    private static string[] Messages(JsonObject json) => [.. json["findings"]!.AsArray().Select(f => f!["message"]!.ToString())];

    private AssetResolver Resolver(string file, params string[] search) =>
        new(new AssetResolverOptions { DocumentFolder = Path.GetDirectoryName(file), SearchFolders = [.. search], GameDirectory = _bench.File("game") });

    private static string Escape(string path) => path.Replace('\\', '/');

    // ── What each file converts to ──────────────────────────────────────────

    [Fact]
    public void Every_target_of_the_window_is_listed_with_its_options()
    {
        string clip = Samples.File("rfa", "sample_figure_walk.rfa");
        var files = new (string Path, string Targets)[]
        {
            (Samples.File("rfa", "sample_figure.v3c"), "gltf glb obj vfx"),
            (clip, "gltf glb"),
            (_bench.Write("swing.rfa", SyntheticRf2Clip.SampleSwing()), "rfa gltf glb"),
            (_bench.Write("box.v3d", SyntheticExporterMesh.SampleStatic()), "v3m gltf glb"),
            (_bench.Write("body.vcm", SyntheticExporterMesh.SampleCharacter()), "v3c gltf glb"),
            (_bench.Write("crate.rfm", SyntheticRf2Mesh.SampleStatic()), "v3m gltf glb"),
            (_bench.Write("arm.rfc", SyntheticRf2Mesh.SampleCharacter()), "v3c gltf glb"),
            (_bench.Write("model.xff", SyntheticXffMesh.SampleModel()), "v3m gltf glb obj"),
            (_bench.Write("man.xff", SyntheticXffMesh.SampleCharacter()), "v3c gltf glb obj"),
            (_bench.Write("cube.obj", Encoding.UTF8.GetBytes(Obj("wall.tga"))), "v3m v3c gltf glb"),
            (_bench.Write("scene.gltf", """{"asset":{"version":"2.0"}}"""u8.ToArray()), "v3m v3c rfa obj vfx"),
            (MeshClipVfxTestSupport.SampleFiles(".vfx")[0], "gltf glb"),
            (_bench.Write("blast.rfe", SyntheticRfe.Write(SyntheticRfe.Sample())), "vfx"),
        };
        foreach (var (path, targets) in files)
        {
            var run = _bench.Run("conversions", path, "--json", "--max-chars", "10000000");
            Assert.True(run.ExitCode == ExitCodes.Success, run.Error);
            var listed = run.Json["conversions"]!.AsArray();
            // the levels module adds the group file to some of these
            Assert.Equal(targets, string.Join(' ', listed.Select(c => c!["target"]!.ToString()).Where(t => t != "rfg")));
            // the window's own list, where it has one for the name and content
            byte[] bytes = File.ReadAllBytes(path);
            foreach (var target in RfaConversions.TargetsFor(Path.GetFileName(path), bytes).Concat(VfxConversions.TargetsFor(Path.GetFileName(path))))
            {
                var one = listed.Single(c => "." + c!["target"] == target.Extension)!;
                Assert.Equal(target.Title, one["title"]!.ToString());
                Assert.Equal(target.Lossy, (bool)one["lossy"]!);
            }
        }
        Assert.Equal(["geometry", "lods", "collisionSpheres", "propPoints", "textures", "textureFormat", "clips", "keyExtras"], Options(files[0].Path, "gltf"));
        Assert.Equal(["geometry", "lods", "collisionSpheres", "propPoints", "textures", "clips", "keyExtras"], Options(files[0].Path, "glb"));
        Assert.Equal(["allLods", "lod", "textures", "metadata"], Options(files[0].Path, "obj"));
        Assert.Equal(["submesh", "lod", "additive"], Options(files[0].Path, "vfx"));
        Assert.Equal("mesh", Options(clip, "gltf")[0]);
        Assert.Empty(Options(files[2].Path, "rfa"));
        Assert.Empty(Options(files[3].Path, "v3m"));
        Assert.Equal(["textureNames"], Options(files[5].Path, "v3m"));
        Assert.Equal(["scale", "textures"], Options(files[7].Path, "v3m"));
        Assert.Equal(["scale", "zUp", "textureNames", "lodDistances", "useMetadata"], Options(files[9].Path, "v3m"));
        Assert.Equal(["scale", "zUp", "textureNames", "lodDistances", "useMetadata", "keepSkeletonFrom"], Options(files[9].Path, "v3c"));
        Assert.Equal(["scale", "textureNames", "lodDistances", "keepSkeletonFrom"], Options(files[10].Path, "v3c"));
        Assert.Equal(["mesh", "animations", "referenceClip", "weight", "startTick", "sampleStepTicks", "version", "rampIn", "rampOut", "reduceKeys", "rotationTolerance", "positionTolerance", "useKeyExtras"], Options(files[10].Path, "rfa"));
        Assert.Equal(["textureNames"], Options(files[12].Path, "vfx"));
        // defaults are Core's, written as a person would
        Assert.Equal("0.1", Option(files[10].Path, "rfa", "rotationTolerance")["default"]!.ToJsonString());
        Assert.Equal("[0,10,50]", Option(files[10].Path, "v3m", "lodDistances")["default"]!.ToJsonString());
        Assert.Equal("2.35", Option(files[7].Path, "v3m", "scale")["default"]!.ToJsonString());
    }

    private JsonObject[] OptionList(string path, string target) => [.. _bench.Run("conversions", path, "--json", "--max-chars", "10000000").Json["conversions"]!.AsArray()
        .Single(c => c!["target"]!.ToString() == target)!["options"]!.AsArray().Select(o => o!.AsObject())];

    private string[] Options(string path, string target) => [.. OptionList(path, target).Select(o => o["name"]!.ToString())];

    private JsonObject Option(string path, string target, string name) => OptionList(path, target).Single(o => o["name"]!.ToString() == name);

    // ── Meshes ──────────────────────────────────────────────────────────────

    [Fact]
    public void A_mesh_becomes_the_gltf_obj_and_effect_the_app_writes()
    {
        string path = Figure();
        var mesh = V3dReader.ReadFile(path);
        var resolver = Resolver(path);
        Convert(path, "gltf", "gltf");
        AssertSameFolder("gltf", f => GltfExport.ExportToFile(Path.Combine(f, "sample_figure.gltf"), mesh, null, new GltfExportOptions { TextureResolver = resolver }));
        Assert.Equal(["sample_figure.bin", "sample_figure.gltf", "sample_figure.png"], Files(_bench.File("gltf")).Keys);
        Convert(path, "glb", "glb");
        AssertSameFolder("glb", f => GltfExport.ExportToFile(Path.Combine(f, "sample_figure.glb"), mesh, null, new GltfExportOptions { TextureResolver = resolver }));
        var obj = Convert(path, "obj", "obj");
        AssertSameFolder("obj", f => ObjMeshExport.ExportToFile(Path.Combine(f, "sample_figure.obj"), mesh, new ObjMeshExportOptions { TextureResolver = resolver, SourceName = "sample_figure.v3c" }));
        Assert.Contains(Messages(obj), m => m.Contains("OBJ holds geometry only", StringComparison.Ordinal));
        Convert(path, "vfx", "vfx");
        AssertWritten("vfx", ("sample_figure.vfx", VfxWriter.Write(VfxFromV3d.CreateFile(mesh, new VfxFromV3dOptions()))));

        // options
        Convert(path, "gltf", "bare", "--options", """{"geometry":false,"collisionSpheres":false,"propPoints":false,"textures":false}""");
        AssertSameFolder("bare", f => GltfExport.ExportToFile(Path.Combine(f, "sample_figure.gltf"), mesh, null, new GltfExportOptions { IncludeMesh = false, IncludeCollisionSpheres = false, IncludePropPoints = false }));
        Convert(path, "gltf", "tga", "--options", """{"lods":[0],"textureFormat":"tga"}""");
        AssertSameFolder("tga", f => GltfExport.ExportToFile(Path.Combine(f, "sample_figure.gltf"), mesh, null, new GltfExportOptions { Lods = [0], TextureFormat = GltfTextureFormat.Tga, TextureResolver = resolver }));
        Convert(path, "obj", "plain", "--options", """{"allLods":true,"textures":false,"metadata":false}""");
        AssertSameFolder("plain", f => ObjMeshExport.ExportToFile(Path.Combine(f, "sample_figure.obj"), mesh, new ObjMeshExportOptions { Lod = null, WriteMetadata = false, SourceName = "sample_figure.v3c" }));
        Convert(path, "vfx", "flash", "--options", """{"submesh":0,"additive":true}""");
        AssertWritten("flash", ("sample_figure.vfx", VfxWriter.Write(VfxFromV3d.CreateFile(mesh, new VfxFromV3dOptions { SubmeshIndex = 0, Additive = true }))));
    }

    [Fact]
    public void Wrong_options_are_refused_before_anything_is_written()
    {
        string path = Figure();
        Assert.Contains("no option 'geometri'. Did you mean geometry?", Refused(ExitCodes.BadCommandLine, path, "gltf", "--options", """{"geometri":true}"""));
        Assert.Contains("no option 'textureFormat'", Refused(ExitCodes.BadCommandLine, path, "glb", "--options", """{"textureFormat":"tga"}"""));
        Assert.Contains("'lods' must be an array", Refused(ExitCodes.BadCommandLine, path, "gltf", "--options", """{"lods":0}"""));
        Assert.Contains("a whole number of at least 0", Refused(ExitCodes.BadCommandLine, path, "gltf", "--options", """{"lods":[-1]}"""));
        Assert.Contains("at least one level of detail", Refused(ExitCodes.BadCommandLine, path, "gltf", "--options", """{"lods":[]}"""));
        Assert.Contains("no level of detail 9", Refused(ExitCodes.BadCommandLine, path, "gltf", "--options", """{"lods":[0,9]}"""));
        Assert.Contains("no submesh 7", Refused(ExitCodes.Failed, path, "vfx", "--options", """{"submesh":7}"""));
        Assert.Contains("There is no clip 'none.rfa'", Refused(ExitCodes.FileError, path, "gltf", "--options", """{"clips":["none.rfa"]}"""));
        string obj = _bench.Write("cube.obj", Encoding.UTF8.GetBytes(Obj("wall.tga")));
        Assert.Contains("'scale' must be a number greater than 0 and at most 1000000", Refused(ExitCodes.BadCommandLine, obj, "v3m", "--options", """{"scale":0}"""));
        Assert.Contains("There is no mesh 'none.v3c'", Refused(ExitCodes.FileError, obj, "v3c", "--options", """{"keepSkeletonFrom":"none.v3c"}"""));
        Assert.Contains("does not convert to 'v3d'. .v3d is a format that is read and converted from, never written.", Refused(ExitCodes.BadCommandLine, path, "v3d"));
        string crate = _bench.Write("crate.v3m", LegacyMeshSupport.Convert(SyntheticExporterMesh.SampleStatic(), "crate.v3d").Bytes);
        Assert.Contains("without a skeleton", Refused(ExitCodes.Failed, crate, "gltf", "--options", """{"geometry":false}"""));
        Assert.Contains("carries no animations", Refused(ExitCodes.Failed, crate, "gltf", "--options", """{"clips":["x.rfa"]}"""));
        Assert.Contains("has no skeleton", Refused(ExitCodes.Failed, obj, "v3c", "--options", $$"""{"keepSkeletonFrom":"{{Escape(crate)}}"}"""));
    }

    [Theory]
    [InlineData("box.v3d")]
    [InlineData("body.vcm")]
    [InlineData("crate.rfm")]
    [InlineData("arm.rfc")]
    [InlineData("model.xff")]
    [InlineData("man.xff")]
    public void A_read_only_mesh_becomes_the_mesh_the_app_makes(string name)
    {
        byte[] bytes = name switch
        {
            "box.v3d" => SyntheticExporterMesh.SampleStatic(),
            "body.vcm" => SyntheticExporterMesh.SampleCharacter(),
            "crate.rfm" => SyntheticRf2Mesh.SampleStatic(),
            "arm.rfc" => SyntheticRf2Mesh.SampleCharacter(),
            "model.xff" => SyntheticXffMesh.SampleModel(),
            _ => SyntheticXffMesh.SampleCharacter(),
        };
        string path = _bench.Write(name, bytes);
        var direct = LegacyMeshSupport.Convert(bytes, name, MeshSiblings.ForFolder(_bench.Folder).Read);
        string to = Path.GetExtension(direct.OutputName).TrimStart('.');
        var json = Convert(path, to, "mesh");
        AssertWritten("mesh", [.. direct.AllFiles.Select(f => (f.Name, f.Bytes))]);
        Assert.Equal(direct.Report, Messages(json));
        if (name == "man.xff") Assert.Contains(direct.AllFiles, f => f.Name.EndsWith(".rfa", StringComparison.Ordinal));

        // the same from a packfile, with nothing else in it
        string pack = _bench.Packfile("pack.vpp", (name, bytes));
        Convert(pack, to, "entry", "--entry", name);
        Assert.Equal(Files(_bench.File("mesh")), Files(_bench.File("entry")));

        // and as glTF: the mesh the conversion makes, with its textures as its tab finds them
        var (source, compiled) = LegacyMeshSource.Open(bytes, name);
        var resolver = LegacyMeshResolvers.ResolverFor(source, name, path, null, Resolver(path)) ?? Resolver(path);
        Convert(path, "gltf", "gltf");
        AssertSameFolder("gltf", f => GltfExport.ExportToFile(Path.Combine(f, Path.ChangeExtension(name, ".gltf")), compiled, null, new GltfExportOptions { TextureResolver = resolver }));
    }

    [Fact]
    public void A_red_faction_2_mesh_finds_its_textures_beside_it_and_in_its_packfile()
    {
        byte[] mesh = SyntheticRf2Mesh.SampleStatic(), peg = SyntheticRf2Mesh.SamplePeg(("crate_side.tga", 8, 8, 0xFF2040FF), ("crate_top.tga", 8, 8, 0xFF40FF20));
        string path = _bench.Write("rf2/crate.rfm", mesh);
        _bench.Write("rf2/crate_v3d.peg", peg);
        Convert(path, "v3m", "loose", "--options", """{"textureNames":"keepOriginals"}""");
        Assert.Equal(["crate.v3m", "crate_side.tga", "crate_top.tga"], Files(_bench.File("loose")).Keys);
        string pack = _bench.Packfile("rf2.vpp", ("crate.rfm", mesh), ("crate_v3d.peg", peg));
        Convert(pack, "v3m", "entry", "--entry", "crate.rfm", "--options", """{"textureNames":"keepOriginals"}""");
        Assert.Equal(Files(_bench.File("loose")), Files(_bench.File("entry")));
        Convert(pack, "gltf", "gltf", "--entry", "crate.rfm");
        Assert.Equal(["crate.bin", "crate.gltf", "crate_side.png", "crate_top.png"], Files(_bench.File("gltf")).Keys);
    }

    [Fact]
    public void A_red_faction_2_character_over_the_texture_limit_gets_its_atlas()
    {
        string[] names = [.. Enumerable.Range(0, 9).Select(i => $"part{i}.tga")];
        byte[] mesh = SyntheticRf2Mesh.SampleManyTextures(names), peg = SyntheticRf2Mesh.SamplePeg([.. names.Select((n, i) => (n, 16, 16, 0xFF000000u | (uint)(i * 20)))]);
        string path = _bench.Write("atlas/boss.rfc", mesh);
        _bench.Write("atlas/boss_vcm.peg", peg);
        var source = LegacyMeshSource.Open(mesh, "boss.rfc").Source;
        var direct = LegacyMeshSupport.Convert(mesh, "boss.rfc", null, new LegacyConvertOptions { TexturePacks = LegacyMeshResolvers.PacksFor(source, "boss.rfc", path, null) });
        Assert.NotEmpty(direct.Textures);
        Convert(path, "v3c", "out");
        AssertWritten("out", [.. direct.AllFiles.Select(f => (f.Name, f.Bytes))]);
        Assert.Single(V3dReader.ReadFile(_bench.File("out/boss.v3c")).Submeshes);
    }

    // ── Clips ───────────────────────────────────────────────────────────────

    [Fact]
    public void A_clip_becomes_gltf_on_its_mesh()
    {
        string mesh = Figure(), clip = _bench.File("figure/sample_figure_walk.rfa"), folder = _bench.File("figure");
        var read = RfaReader.ReadFile(clip);
        void Expect(string outName) => AssertSameFolder(outName, f => GltfExport.ExportToFile(Path.Combine(f, "sample_figure_walk.gltf"), V3dReader.ReadFile(mesh), [new("sample_figure_walk", read)],
            new GltfExportOptions { TextureResolver = Resolver(mesh) }));

        Assert.Contains("has no preview mesh", Refused(ExitCodes.Failed, clip, "gltf"));
        Assert.Contains("The clip is on the mesh sample_figure.v3c.", Messages(Convert(clip, "gltf", "found", "--search", folder)));
        Expect("found");
        Convert(clip, "gltf", "named", "--options", $$"""{"mesh":"{{Escape(mesh)}}"}""");
        Expect("named");
        string pack = _bench.Packfile("figure.vpp", [.. new[] { "sample_figure.v3c", "sample_figure_walk.rfa", "sample_figure_idle.rfa", "sample_figure.tga" }.Select(n => (n, File.ReadAllBytes(_bench.File("figure/" + n))))]);
        Convert(pack, "gltf", "entry", "--entry", "sample_figure_walk.rfa");
        Expect("entry");

        // more clips, by path and by name in the packfile
        Convert(pack, "glb", "two", "--entry", "sample_figure_walk.rfa", "--options", """{"mesh":"sample_figure.v3c","clips":["sample_figure_idle.rfa"]}""");
        Assert.Equal(["sample_figure_walk", "sample_figure_idle"], GltfReader.ReadFile(_bench.File("two/sample_figure_walk.glb")).Animations.Select(a => a.Name));
        string other = _bench.Write("other.rfa", RfaWriter.Write(Rf2AnimationConverter.Convert(SyntheticRf2Clip.SampleSwing(), "other.rfa").Clip));
        Assert.Contains("do not belong together", Refused(ExitCodes.Failed, mesh, "gltf", "--options", $$"""{"clips":["{{Escape(other)}}"]}"""));
    }

    [Fact]
    public void A_red_faction_2_clip_becomes_a_clip_and_gltf()
    {
        byte[] bytes = SyntheticRf2Clip.SampleSwing(morph: true);
        string path = _bench.Write("rf2/arm_swing.rfa", bytes);
        var direct = Rf2AnimationConverter.Convert(bytes, "arm_swing.rfa");
        var json = Convert(path, "rfa", "clip");
        AssertWritten("clip", (direct.OutputName, direct.Bytes));
        Assert.Equal(direct.Report, Messages(json));
        Assert.Equal(8, RfaReader.ReadFile(_bench.File("clip/" + direct.OutputName)).Version);
        // never over the source
        var over = _bench.Run("convert", path, "--to", "rfa", "--out", _bench.File("rf2") + "/", "--overwrite");
        Assert.NotEqual(ExitCodes.Success, over.ExitCode);
        Assert.Equal(bytes, File.ReadAllBytes(path));

        _bench.Write("rf2/arm.rfc", SyntheticRf2Mesh.SampleCharacter());
        _bench.Write("rf2/arm_vcm.peg", SyntheticRf2Mesh.SamplePeg(("guard_body.tga", 8, 8, 0xFF2040FF)));
        Assert.Contains("The clip is on the mesh arm.rfc.", Messages(Convert(path, "gltf", "gltf")));
        Assert.Contains("guard_body.png", Files(_bench.File("gltf")).Keys);
    }

    // ── Effects ─────────────────────────────────────────────────────────────

    [Fact]
    public void Effects_become_the_gltf_the_app_writes_and_come_back()
    {
        foreach (string path in MeshClipVfxTestSupport.SampleFiles(".vfx"))
        {
            string stem = Path.GetFileNameWithoutExtension(path);
            var effect = VfxReader.Read(File.ReadAllBytes(path), Path.GetFileName(path));
            foreach (string to in new[] { "gltf", "glb" })
            {
                string outName = $"{stem}-{to}";
                Convert(path, to, outName);
                AssertSameFolder(outName, f => VfxGltfExport.Save(effect, Path.Combine(f, stem + "." + to), to == "glb"));
                string made = _bench.File($"{outName}/{stem}.{to}");
                Convert(made, "vfx", outName + "-back");
                AssertWritten(outName + "-back", (stem + ".vfx", VfxWriter.Write(VfxGltfImport.Import(made).File)));
            }
        }
    }

    [Fact]
    public void A_red_faction_2_effect_becomes_the_effect_the_app_makes()
    {
        var effect = SyntheticRfe.Sample();
        byte[] bytes = SyntheticRfe.Write(effect), peg = SyntheticRf2Mesh.SamplePeg([.. effect.Textures.Select(t => (t, 8, 8, 0xFF2040FFu))]);
        string path = _bench.Write("rfe/blast.rfe", bytes);
        _bench.Write("rfe/blast_vfx.peg", peg);
        var read = RfeReader.Read(bytes, "blast.rfe");
        foreach (var (mode, options) in new[] { (Rf2TextureMode.Translate, "{}"), (Rf2TextureMode.KeepOriginals, """{"textureNames":"keepOriginals"}""") })
        {
            var direct = RfeToVfx.Convert(read, "blast.rfe", new RfeConvertOptions { Textures = mode, TexturePacks = RfeSurroundings.ForFolder(path).PacksFor("blast.rfe", read) });
            var json = Convert(path, "vfx", "rfe-" + mode, "--options", options);
            AssertWritten("rfe-" + mode, [.. direct.AllFiles.Select(f => (f.Name, f.Bytes))]);
            Assert.Equal(direct.Notes.Select(n => n.ToString()), Messages(json));
            Assert.All(Codes(json), c => Assert.StartsWith("RFE00", c));
        }
        Assert.True(Files(_bench.File("rfe-KeepOriginals")).Count > 1);
        string pack = _bench.Packfile("rfe.vpp", ("blast.rfe", bytes), ("blast_vfx.peg", peg));
        Convert(pack, "vfx", "entry", "--entry", "blast.rfe", "--options", """{"textureNames":"keepOriginals"}""");
        Assert.Equal(Files(_bench.File("rfe-KeepOriginals")), Files(_bench.File("entry")));
    }

    // ── glTF and OBJ ────────────────────────────────────────────────────────

    [Fact]
    public void Gltf_becomes_the_meshes_clips_and_obj_the_app_makes()
    {
        string mesh = Figure(), folder = _bench.File("figure");
        Convert(mesh, "gltf", "source", "--options", $$"""{"clips":["{{Escape(folder)}}/sample_figure_walk.rfa","{{Escape(folder)}}/sample_figure_idle.rfa"]}""");
        string gltf = _bench.File("source/sample_figure.gltf");
        var doc = GltfReader.ReadFile(gltf);

        var character = GltfMeshImport.Import(doc, new GltfMeshImportOptions { Kind = V3dKind.Character }, "sample_figure.gltf");
        Convert(gltf, "v3c", "v3c");
        AssertWritten("v3c", ("sample_figure.v3c", V3dWriter.Write(character.Mesh!)));
        // what the module's own round trip tests hold on to
        var (before, after) = (V3dReader.ReadFile(mesh), V3dReader.ReadFile(_bench.File("v3c/sample_figure.v3c")));
        Assert.Equal(Skeleton.FromFile(before).Names.ToArray(), Skeleton.FromFile(after).Names.ToArray());
        Assert.Equal(before.CollisionSpheres.Count(), after.CollisionSpheres.Count());
        Assert.Equal(Triangles(before), Triangles(after));

        var still = GltfMeshImport.Import(doc, new GltfMeshImportOptions { Kind = V3dKind.StaticMesh, Scale = 2, TextureNames = TextureNamePolicy.Keep, DefaultLodDistances = [0, 5, 9] }, "sample_figure.gltf");
        var json = Convert(gltf, "v3m", "v3m", "--options", """{"scale":2,"textureNames":"keep","lodDistances":[0,5,9]}""");
        AssertWritten("v3m", ("sample_figure.v3m", V3dWriter.Write(still.Mesh!)));
        Assert.Superset(still.Issues.Select(i => i.Code).ToHashSet(), Codes(json).ToHashSet());

        Convert(gltf, "obj", "obj");
        AssertSameFolder("obj", f => ObjMeshExport.ExportToFile(Path.Combine(f, "sample_figure.obj"), GltfMeshImport.Import(doc, null, "sample_figure.gltf").Mesh!,
            new ObjMeshExportOptions { TextureResolver = Resolver(gltf), SourceName = "sample_figure.gltf" }));

        // the clips come back byte for byte
        Assert.Contains("No character mesh", Refused(ExitCodes.Failed, gltf, "rfa"));
        Convert(gltf, "rfa", "clips", "--search", folder);
        AssertWritten("clips", [.. new[] { "sample_figure_walk.rfa", "sample_figure_idle.rfa" }.Select(n => (n, File.ReadAllBytes(_bench.File("figure/" + n))))]);
        Convert(gltf, "rfa", "one", "--options", $$"""{"mesh":"{{Escape(mesh)}}","animations":["sample_figure_idle"],"useKeyExtras":false,"reduceKeys":true}""");
        var one = GltfAnimationImport.Import(doc, Skeleton.FromFile(before), new GltfAnimationImportOptions { AnimationIndex = 1, UseKeyExtras = false, Reduce = new() }, "sample_figure.gltf").Single();
        AssertWritten("one", ("sample_figure_idle.rfa", RfaWriter.Write(one.Clip)));
        Assert.Contains("no animation named 'run'", Refused(ExitCodes.BadCommandLine, gltf, "rfa", "--options", """{"animations":["run"]}"""));

        // from a packfile, with its .bin beside it there
        string pack = _bench.Packfile("models.vpp", ("sample_figure.gltf", File.ReadAllBytes(gltf)), ("sample_figure.bin", File.ReadAllBytes(_bench.File("source/sample_figure.bin"))));
        Convert(pack, "v3c", "entry", "--entry", "sample_figure.gltf");
        Assert.Equal(Files(_bench.File("v3c")), Files(_bench.File("entry")));
    }

    private static List<int> Triangles(V3dFile mesh) => [.. mesh.Submeshes.SelectMany(s => s.Lods).Select(l => l.Batches.Sum(b => b.TriangleCount))];

    [Fact]
    public void Animations_with_one_name_become_files_of_their_own()
    {
        string mesh = Figure();
        Convert(mesh, "glb", "source", "--options", $$"""{"clips":["{{Escape(_bench.File("figure"))}}/sample_figure_walk.rfa","{{Escape(_bench.File("figure"))}}/sample_figure_walk.rfa"]}""");
        Convert(_bench.File("source/sample_figure.glb"), "rfa", "clips", "--options", $$"""{"mesh":"{{Escape(mesh)}}"}""");
        Assert.Equal(["sample_figure_walk (2).rfa", "sample_figure_walk.rfa"], Files(_bench.File("clips")).Keys);
    }

    private static string Obj(string texture, string materials = "") => $"""
        {materials}
        o wall
        v 0 0 0
        v 1 0 0
        v 1 1 0
        v 0 1 0
        vt 0 0
        vt 1 0
        vt 1 1
        vt 0 1
        vn 0 0 1
        usemtl {texture}
        f 1/1/1 2/2/1 3/3/1 4/4/1

        """;

    [Fact]
    public void Obj_becomes_the_meshes_and_gltf_the_app_makes()
    {
        byte[] obj = Encoding.UTF8.GetBytes(Obj("stone", "mtllib wall.mtl")), mtl = "newmtl stone\nmap_Kd rock.png\n"u8.ToArray();
        string path = _bench.Write("model/wall.obj", obj);
        _bench.Write("model/wall.mtl", mtl);
        var source = ObjMeshImport.ReadFile(path);
        var direct = ObjMeshImport.Import(source, new ObjMeshImportOptions { Kind = V3dKind.StaticMesh }, "wall.obj");
        var json = Convert(path, "v3m", "v3m");
        AssertWritten("v3m", ("wall.v3m", V3dWriter.Write(direct.Mesh!)));
        Assert.Equal("rock.tga", V3dReader.ReadFile(_bench.File("v3m/wall.v3m")).Submeshes.Single().Lods[0].Textures.Single().FileName);
        // the mesh rules say what they say of the tab the import opens
        Assert.Contains("V3C021", Codes(json));

        Convert(path, "v3m", "scaled", "--options", """{"scale":0.5,"zUp":true,"useMetadata":false}""");
        AssertWritten("scaled", ("wall.v3m", V3dWriter.Write(ObjMeshImport.Import(source, new ObjMeshImportOptions { Kind = V3dKind.StaticMesh, Scale = 0.5f, ZUp = true, UseMetadata = false }, "wall.obj").Mesh!)));
        Convert(path, "glb", "glb");
        AssertSameFolder("glb", f => GltfExport.ExportToFile(Path.Combine(f, "wall.glb"), ObjMeshImport.Import(source, new ObjMeshImportOptions(), "wall.obj").Mesh!, null,
            new GltfExportOptions { TextureResolver = Resolver(path), Generator = "Cairn" }));

        string figure = Figure();
        Convert(path, "v3c", "v3c", "--options", $$"""{"keepSkeletonFrom":"{{Escape(figure)}}"}""");
        AssertWritten("v3c", ("wall.v3c", V3dWriter.Write(ObjMeshImport.Import(source, new ObjMeshImportOptions { Kind = V3dKind.Character, KeepSkeletonFrom = V3dReader.ReadFile(figure) }, "wall.obj").Mesh!)));
        var bare = Convert(path, "v3c", "bare");
        var warned = bare["findings"]!.AsArray().Single(f => f!["code"]!.ToString() == "MI017")!;
        Assert.Contains("keepSkeletonFrom", warned["help"]!.ToString());

        string pack = _bench.Packfile("models.vpp", ("wall.obj", obj), ("wall.mtl", mtl));
        Convert(pack, "v3m", "entry", "--entry", "wall.obj");
        Assert.Equal(Files(_bench.File("v3m")), Files(_bench.File("entry")));
    }

    [Fact]
    public void The_scale_is_listed_as_a_number_above_0()
    {
        string path = _bench.Write("wall.obj", Encoding.UTF8.GetBytes(Obj("wall.tga")));
        var scale = _bench.Run("conversions", path, "--json").Json["conversions"]![0]!["options"]!.AsArray().Single(o => o!["name"]!.ToString() == "scale")!;
        Assert.Equal(("0", "true", "1000000"), (scale["min"]!.ToJsonString(), scale["aboveMin"]!.ToJsonString(), scale["max"]!.ToJsonString()));
        string text = _bench.Run("conversions", path).Output;
        Assert.Contains("Greater than 0 and at most 1000000.", text);
        Assert.DoesNotContain("E-", text);
    }

    [Fact]
    public void A_character_exported_as_obj_becomes_a_mesh_without_errors()
    {
        Convert(Figure(), "obj", "obj");
        foreach (string to in new[] { "v3m", "v3c" })
        {
            var json = Convert(_bench.File("obj/sample_figure.obj"), to, to);
            Assert.DoesNotContain(json["findings"]!.AsArray(), f => f!["severity"]!.ToString() == "error");
            Assert.Null(json["resultErrors"]);
            Assert.Contains(Messages(json), m => m.Contains("'hand_grip'", StringComparison.Ordinal));
            Assert.Equal(0, (int)_bench.Run("check", _bench.File($"{to}/sample_figure.{to}"), "--json").Json["counts"]!["error"]!);
        }
    }

    [Fact]
    public void Problems_of_the_result_name_the_file_made_so_that_fix_takes_their_ids()
    {
        // a sphere on a bone that is not there comes along with the skeleton
        string figure = Figure();
        var mesh = V3dReader.ReadFile(figure);
        var sphere = mesh.Sections.OfType<V3dCollisionSphere>().First();
        File.WriteAllBytes(figure, V3dWriter.Write(mesh with { Sections = mesh.Sections.SetItem(mesh.Sections.IndexOf(sphere), sphere with { BoneIndex = 99 }) }));
        string obj = _bench.Write("in/wall.obj", Encoding.UTF8.GetBytes(Obj("wall.tga"))), options = $$"""{"keepSkeletonFrom":"{{Escape(figure)}}"}""";

        string made = _bench.File("renamed.v3c");
        string[] call = ["convert", obj, "--to", "v3c", "--out", made, "--options", options, "--overwrite"];
        var run = _bench.Run([.. call, "--json"]);
        Assert.Equal(ExitCodes.Success, run.ExitCode);
        int errors = (int)run.Json["resultErrors"]!;
        Assert.True(errors > 0);
        Assert.Contains($"The result has {errors} error", _bench.Run(call).Output);
        static string[] Ids(JsonObject json) => [.. json["findings"]!.AsArray().Where(f => f!["code"]!.ToString().StartsWith("V3C", StringComparison.Ordinal)).Select(f => f!["id"]!.ToString()).Order(StringComparer.Ordinal)];
        Assert.Equal(Ids(_bench.Run("check", made, "--json").Json), Ids(run.Json));
        // what is about the source still names it
        Assert.All(run.Json["findings"]!.AsArray().Where(f => f!["code"]!.ToString().StartsWith("MI", StringComparison.Ordinal)), f => Assert.Equal("wall.obj", f!["file"]!.ToString()));

        var error = run.Json["findings"]!.AsArray().First(f => f!["severity"]!.ToString() == "error")!;
        Assert.Equal("renamed.v3c", error["file"]!.ToString());
        Assert.Equal(ExitCodes.Success, _bench.Run("fix", made, "--force", "--fix", error["fixes"]![0]!["id"]!.ToString()).ExitCode);
        Assert.Equal(errors - 1, (int)_bench.Run("check", made, "--json").Json["counts"]!["error"]!);

        // in a batch too
        var batch = _bench.Run("convert", _bench.File("in"), "--filter", "*.obj", "--to", "v3c", "--out", _bench.File("batch"), "--options", options, "--json").Json["results"]![0]!.AsObject();
        Assert.Equal(errors, (int)batch["resultErrors"]!);
        Assert.Equal(Ids(_bench.Run("check", _bench.File("batch/wall.v3c"), "--json").Json), Ids(batch));
    }

    [Theory]
    [InlineData("v3m")]
    [InlineData("rfg")]
    public void A_missing_material_library_is_reported(string to)
    {
        string path = _bench.Write("wall.obj", Encoding.UTF8.GetBytes(Obj("stone", "mtllib wall.mtl")));
        var missing = Convert(path, to, "without")["findings"]!.AsArray().Single(f => f!["code"]!.ToString() == "MI021")!;
        Assert.Equal(("warning", "wall.obj"), (missing["severity"]!.ToString(), missing["file"]!.ToString()));
        Assert.Contains("'wall.mtl'", missing["message"]!.ToString());
        Assert.NotNull(missing["help"]);
        _bench.Write("wall.mtl", "newmtl stone\nmap_Kd rock.png\n"u8.ToArray());
        Assert.DoesNotContain("MI021", Codes(Convert(path, to, "with")));
    }

    [Fact]
    public void An_import_the_app_blocks_is_refused_with_its_finding()
    {
        string path = _bench.Write("long.obj", Encoding.UTF8.GetBytes(Obj("a_texture_name_that_is_far_too_long_for_the_format.tga")));
        var issue = ObjMeshImport.Import(ObjMeshImport.ReadFile(path), new ObjMeshImportOptions { Kind = V3dKind.StaticMesh }, "long.obj").Issues.First(i => i.Severity == MeshImportSeverity.Error);
        string said = Refused(ExitCodes.Failed, path, "v3m");
        Assert.Contains($"{issue.Code}: {issue.Message}", said);
        Assert.Contains("MI013", Refused(ExitCodes.Failed, _bench.Write("empty.gltf", """{"asset":{"version":"2.0"}}"""u8.ToArray()), "v3m"));
        Assert.Contains("has no animations", Refused(ExitCodes.Failed, _bench.File("empty.gltf"), "rfa"));
    }

    // ── Every conversion ────────────────────────────────────────────────────

    [Fact]
    public void A_dry_run_names_what_a_run_writes_and_writes_nothing()
    {
        string mesh = Figure();
        foreach (var (path, to) in new[] { (mesh, "gltf"), (mesh, "obj"), (_bench.Write("man.xff", SyntheticXffMesh.SampleCharacter()), "v3c"), (_bench.Write("blast.rfe", SyntheticRfe.Write(SyntheticRfe.Sample())), "vfx") })
        {
            var dry = Convert(path, to, "dry-" + to, "--dry-run");
            Assert.False(Directory.Exists(_bench.File("dry-" + to)));
            var real = Convert(path, to, "dry-" + to);
            Assert.Equal(real["files"]!.AsArray().Select(f => (f!["path"]!.ToString(), (long)f["bytes"]!)), dry["files"]!.AsArray().Select(f => (f!["path"]!.ToString(), (long)f["bytes"]!)));
            Assert.Equal(real["findings"]!.ToJsonString(), dry["findings"]!.ToJsonString());
        }
    }

    [Fact]
    public void The_result_does_not_depend_on_the_culture()
    {
        string mesh = Figure(), folder = _bench.File("figure"), obj = _bench.Write("cube.obj", Encoding.UTF8.GetBytes(Obj("wall.tga")));
        (string Path, string To)[] all = [(mesh, "gltf"), (mesh, "obj"), (mesh, "vfx"), (Path.Combine(folder, "sample_figure_walk.rfa"), "glb"), (obj, "v3m"), (obj, "gltf"),
            (_bench.Write("arm.rfc", SyntheticRf2Mesh.SampleCharacter()), "v3c"), (_bench.Write("blast.rfe", SyntheticRfe.Write(SyntheticRfe.Sample())), "vfx")];
        var before = CultureInfo.CurrentCulture;
        var said = new Dictionary<string, List<string>>();
        try
        {
            foreach (string culture in new[] { "en-US", "de-DE" })
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
                said[culture] = [.. all.Select((a, i) => Convert(a.Path, a.To, $"{culture}-{i}", "--search", folder)["findings"]!.ToJsonString() + _bench.Run("conversions", a.Path).Output)];
            }
        }
        finally { CultureInfo.CurrentCulture = before; }
        Assert.Equal(said["en-US"], said["de-DE"]);
        for (int i = 0; i < all.Length; i++) Assert.Equal(Files(_bench.File($"en-US-{i}")), Files(_bench.File($"de-DE-{i}")));
    }

    [Fact]
    public void Damaged_files_are_converted_or_refused_cleanly()
    {
        string mesh = Figure();
        Convert(mesh, "glb", "source", "--options", $$"""{"clips":["{{Escape(_bench.File("figure"))}}/sample_figure_walk.rfa"]}""");
        Convert(mesh, "obj", "source");
        (string Extension, byte[] Good)[] sources =
        [
            (".v3c", File.ReadAllBytes(mesh)), (".rfa", File.ReadAllBytes(_bench.File("figure/sample_figure_walk.rfa"))), (".rfa", SyntheticRf2Clip.SampleSwing(morph: true)),
            (".vcm", SyntheticExporterMesh.SampleCharacter()), (".rfc", SyntheticRf2Mesh.SampleCharacter()), (".xff", SyntheticXffMesh.SampleCharacter()),
            (".glb", File.ReadAllBytes(_bench.File("source/sample_figure.glb"))), (".obj", File.ReadAllBytes(_bench.File("source/sample_figure.obj"))),
            (".vfx", File.ReadAllBytes(MeshClipVfxTestSupport.SampleFiles(".vfx")[0])), (".rfe", SyntheticRfe.Write(SyntheticRfe.Sample())),
        ];
        var random = new Random(20261227);
        foreach (var (extension, good) in sources)
        {
            for (int i = 0; i < 14; i++)
            {
                byte[] bytes = i < 4 ? good[..(good.Length * i / 4)] : [.. good];
                if (i >= 4) bytes.AsSpan(random.Next(bytes.Length - 8), 1 + (i % 8)).Fill((byte)(i % 3 == 0 ? 0xFF : i % 3 == 1 ? 0x7F : random.Next(256)));
                string path = _bench.Write($"damaged{i}{extension}", bytes);
                var listed = _bench.Run("conversions", path, "--json", "--max-chars", "10000000");
                Clean(listed, $"{extension} {i} conversions");
                if (listed.ExitCode != ExitCodes.Success) continue;
                foreach (string to in listed.Json["conversions"]!.AsArray().Select(c => c!["target"]!.ToString()))
                    Clean(_bench.Run("convert", path, "--to", to, "--out", _bench.File("damaged-out") + "/", "--overwrite", "--json", "--search", _bench.File("figure")), $"{extension} {i} to {to}");
            }
        }
    }

    private static void Clean(CliRun run, string what)
    {
        Assert.True(run.ExitCode is ExitCodes.Success or ExitCodes.Failed, $"{what}: exit {run.ExitCode} {run.Error}");
        Assert.False((run.Output + run.Error).Contains("unexpectedly", StringComparison.Ordinal) || run.Error.Contains("   at ", StringComparison.Ordinal), $"{what}: {run.Error}");
    }

    [Theory]
    [InlineData("../secret.bin")]
    [InlineData("C:/Windows/win.ini")]
    [InlineData("%2e%2e/secret.bin")]
    public void A_gltf_never_reads_outside_its_folder(string uri)
    {
        _bench.Write("secret.bin", new byte[12]);
        string path = _bench.Write("inner/model.gltf", Encoding.UTF8.GetBytes($$"""{"asset":{"version":"2.0"},"buffers":[{"byteLength":12,"uri":"{{uri}}"}]}"""));
        foreach (string to in new[] { "v3m", "obj", "vfx", "rfa" }) Refused(ExitCodes.Failed, path, to);
    }

    [Fact]
    public void A_name_from_the_file_cannot_leave_the_output_folder()
    {
        string mesh = Figure();
        var doc = GltfExport.Export(V3dReader.ReadFile(mesh), [new("../../escaped", RfaReader.ReadFile(_bench.File("figure/sample_figure_walk.rfa")))]).Document;
        string glb = _bench.Write("names.glb", GltfWriter.ToGlb(doc));
        Convert(glb, "rfa", "deep/er", "--options", $$"""{"mesh":"{{Escape(mesh)}}"}""");
        Assert.Equal(["_.._escaped.rfa"], Files(_bench.File("deep/er")).Keys);
        Assert.Single(Directory.GetFileSystemEntries(_bench.File("deep")));
        Assert.DoesNotContain(Directory.GetFiles(_bench.Folder, "*escaped*", SearchOption.AllDirectories), f => Path.GetDirectoryName(f) != Path.GetFullPath(_bench.File("deep/er")));
    }
}
