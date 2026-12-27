using System.Buffers.Binary;
using System.Numerics;
using Cairn.Formats;
using Cairn.Rfa.Formats.Legacy;
using Cairn.Rfa.Formats.V3d;
using Cairn.Rfa.Linting;

namespace Cairn.Automation.Tests;

public sealed class MeshHandlerTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    private static string FigurePath => Samples.File("rfa", "sample_figure.v3c");

    private static V3dFile Figure() => V3dReader.ReadFile(FigurePath);

    private static string[] Expected(IEnumerable<Diagnostic> problems) =>
        MediaTestSupport.Expected(problems, p => (p.Code, p.Severity.ToString(), p.Message, null));

    private static V3dFile EditBones(V3dFile mesh, Func<V3dBoneSection, V3dBoneSection> edit)
    {
        int at = mesh.Sections.IndexOf(mesh.Sections.OfType<V3dBoneSection>().Single());
        return mesh with { Sections = mesh.Sections.SetItem(at, edit((V3dBoneSection)mesh.Sections[at])) };
    }

    private static V3dFile EditLod(V3dFile mesh, Func<V3dLod, V3dLod> edit)
    {
        var submesh = mesh.Submeshes.First();
        return mesh with { Sections = mesh.Sections.SetItem(mesh.Sections.IndexOf(submesh), submesh with { Lods = submesh.Lods.SetItem(0, edit(submesh.Lods[0])) }) };
    }

    [Fact]
    public void Check_says_what_the_linter_says_of_every_sample()
    {
        foreach (string path in MeshClipVfxTestSupport.SampleFiles(".v3c", ".v3m"))
        {
            var context = new MeshLintContext { FileName = Path.GetFileName(path), Resolver = MeshClipVfxTestSupport.Resolver(path) };
            _bench.AssertFindings(Expected(MeshLinter.Analyze(V3dReader.ReadFile(path), context)), path);
        }
    }

    [Fact]
    public void Known_mistakes_are_found()
    {
        JsonObject Has(V3dFile mesh, string code)
        {
            string path = _bench.Write("bad.v3c", V3dWriter.Write(mesh));
            var context = new MeshLintContext { FileName = "bad.v3c", Resolver = MeshClipVfxTestSupport.Resolver(path) };
            return _bench.AssertFindings(Expected(MeshLinter.Analyze(V3dReader.ReadFile(path), context)), path).With(code);
        }
        var parent = Has(EditBones(Figure(), s => s with { Bones = s.Bones.SetItem(3, s.Bones[3] with { ParentIndex = 77 }) }), MeshRules.BadParent);
        Assert.NotNull(parent["location"]!["node"]);
        Has(EditBones(Figure(), s => s with { Bones = s.Bones.SetItem(3, s.Bones[3] with { Name = s.Bones[2].Name }) }), MeshRules.DuplicateBoneName);
        Has(EditLod(Figure(), l => l with { Batches = l.Batches.SetItem(0, l.Batches[0] with { Positions = l.Batches[0].Positions.SetItem(0, new Vector3(float.NaN)) }) }), MeshRules.NonFinite);
    }

    [Fact]
    public void A_texture_is_looked_for_where_the_mesh_is_and_where_the_search_says()
    {
        byte[] mesh = Samples.Read("rfa", "sample_figure.v3c"), texture = Samples.Read("rfa", "sample_figure.tga");
        string loose = _bench.Write("mod/figure.v3c", mesh);
        var missing = _bench.Findings(loose).With(MeshRules.MissingTexture);
        Assert.Contains("sample_figure.tga", missing["message"]!.ToString());
        Assert.Contains("Locate the missing file: sample_figure.tga", missing["manual"]!.ToJsonString());
        Assert.DoesNotContain(_bench.Findings(loose, "--search", Samples.File("rfa")), f => f["code"]!.ToString() == MeshRules.MissingTexture);

        // an entry finds what is in its own packfile
        string with = _bench.Packfile("with.vpp", ("figure.v3c", mesh), ("sample_figure.tga", texture)), without = _bench.Packfile("without.vpp", ("figure.v3c", mesh));
        Assert.DoesNotContain(_bench.Findings(with, "--entry", "figure.v3c"), f => f["code"]!.ToString() == MeshRules.MissingTexture);
        Assert.StartsWith("V3C021@figure.v3c", _bench.Findings(without, "--entry", "figure.v3c").With(MeshRules.MissingTexture)["id"]!.ToString());
    }

    [Fact]
    public void Inspect_says_more_at_each_level()
    {
        var mesh = Figure();
        var brief = _bench.Details(FigurePath, "brief");
        Assert.Equal("Character mesh", brief["kind"]!.ToString());
        Assert.False(brief["readOnly"]!.GetValue<bool>());
        Assert.Equal((15, 3, 1), (brief["bones"]!.GetValue<int>(), brief["collisionSpheres"]!.GetValue<int>(), brief["submeshes"]!.GetValue<int>()));
        Assert.Equal(mesh.Submeshes.Sum(s => s.Lods[0].Batches.Sum(b => b.TriangleCount)), brief["triangles"]!.GetValue<int>());
        Assert.False(brief.ContainsKey("references"));

        var normal = _bench.Details(FigurePath, "normal");
        Assert.Equal(["sample_figure.tga"], normal["references"]!.AsArray().Select(r => r!.ToString()));
        Assert.Equal("sample_figure.tga", normal["submeshList"]![0]!["materials"]![0]!["texture"]!.ToString());
        Assert.False(normal.ContainsKey("boneList"));

        var full = _bench.Details(FigurePath, "full");
        Assert.Equal(mesh.Bones.Select(b => b.Name.Text), full["boneList"]!.AsArray().Select(b => b!["name"]!.ToString()));
        Assert.Equal(["head", "torso", "legs"], full["collisionSphereList"]!.AsArray().Select(b => b!["name"]!.ToString()));
        Assert.Equal("hand_grip", full["submeshList"]![0]!["lods"]![0]!["propPoints"]![0]!["name"]!.ToString());
    }

    public static TheoryData<string, string, string> ReadOnlyMeshes => new()
    {
        { "box.v3d", ".v3m", "v3d" }, { "body.vcm", ".v3c", "vcm" }, { "crate.rfm", ".v3m", "rfm" }, { "arm.rfc", ".v3c", "rfc" },
        { "model.xff", ".v3m", "xff" }, { "figure.xff", ".v3c", "xff" },
    };

    private static byte[] ReadOnlyMesh(string name) => name switch
    {
        "box.v3d" => SyntheticExporterMesh.SampleStatic(),
        "body.vcm" => SyntheticExporterMesh.SampleCharacter(),
        "crate.rfm" => SyntheticRf2Mesh.SampleStatic(),
        "arm.rfc" => SyntheticRf2Mesh.SampleCharacter(),
        "model.xff" => SyntheticXffMesh.SampleModel(),
        _ => SyntheticXffMesh.SampleCharacter(),
    };

    [Theory]
    [MemberData(nameof(ReadOnlyMeshes))]
    public void Other_formats_are_read_and_converted_only(string name, string becomes, string format)
    {
        byte[] bytes = ReadOnlyMesh(name);
        string path = _bench.Write(name, bytes);
        var details = _bench.Details(path, "full");
        Assert.True(details["readOnly"]!.GetValue<bool>());
        Assert.Equal(becomes, details["convertsTo"]!.ToString());
        Assert.EndsWith($"(.{format})", details["kind"]!.ToString());
        Assert.True(details["triangles"]!.GetValue<int>() > 0);
        Assert.NotEmpty(details["references"]!.AsArray());

        // checked as the mesh the conversion makes, with the module's own notes before it
        var (source, compiled) = LegacyMeshSource.Open(bytes, name);
        var under = MeshClipVfxTestSupport.Resolver(path);
        var context = new MeshLintContext
        {
            FileName = Path.ChangeExtension(name, becomes),
            Resolver = LegacyMeshResolvers.ResolverFor(source, name, path, null, under) ?? under,
        };
        var found = _bench.AssertFindings(Expected(source.Diagnostics(name).Concat(source.Lint(compiled, context))), path);
        Assert.All(found, f => Assert.Empty(f["fixes"] as JsonArray ?? []));

        // the same from a packfile
        string pack = _bench.Packfile("other.vpp", (name, bytes));
        Assert.Equal(details["kind"]!.ToString(), _bench.Details(pack, "brief", "--entry", name)["kind"]!.ToString());
        _bench.Findings(pack, "--entry", name);
    }

    [Fact]
    public void An_n_gage_level_is_no_mesh()
    {
        string path = _bench.Write("level.xff", SyntheticXffMesh.SampleLevel());
        Assert.NotEqual("mesh", FormatOf(path));
        Assert.Equal("mesh", FormatOf(_bench.Write("figure.bin", Samples.Read("rfa", "sample_figure.v3c"))));

        string? FormatOf(string file) => _bench.Run("inspect", file, "--json") is { ExitCode: 0 } run ? run.Json["format"]?.ToString() : null;
    }

    [Fact]
    public void Check_says_when_textures_were_only_looked_for_beside_the_mesh()
    {
        string path = _bench.Write("bad.v3c", V3dWriter.Write(EditLod(Figure(), l => l with { Textures = l.Textures.SetItem(0, l.Textures[0] with { FileName = "in_the_game.tga" }) })));
        JsonArray? Notes(params string[] more) => Workbench.Cli(["check", path, "--json", "--settings", _bench.SettingsPath, .. more]).Json["notes"] as JsonArray;
        string note = Assert.Single(Notes()!)!.ToString();
        Assert.Contains(MeshRules.MissingTexture, note);
        Assert.Contains("--game-dir or --search", note);
        Assert.Null(Notes("--search", _bench.Folder));
        // nothing was missing: nothing to say
        _bench.Write("in_the_game.tga", Samples.Read("atx", "hazard_strip_00.tga"));
        foreach (string texture in Figure().Submeshes.SelectMany(s => s.Lods).SelectMany(l => l.Textures).Select(t => t.FileName).Distinct()) _bench.Write(texture, Samples.Read("atx", "hazard_strip_00.tga"));
        Assert.Null(Notes());
    }

    [Fact]
    public void Files_that_cannot_be_read_are_refused()
    {
        _bench.AssertRefused(_bench.Write("text.v3c", "not a mesh at all"u8.ToArray()), "CLI001", "text.v3c");
        _bench.AssertRefused(_bench.Write("empty.v3m", []), "CLI001", "empty.v3m");
        _bench.AssertRefused(_bench.Write("text.rfm", "not a mesh at all"u8.ToArray()), LegacyMeshSource.UnreadableCode, "text.rfm");

        // a submesh count no file of the size can hold
        byte[] huge = Samples.Read("rfa", "sample_figure.v3c");
        BinaryPrimitives.WriteInt32LittleEndian(huge.AsSpan(8), int.MaxValue);
        string path = _bench.Write("huge.v3c", huge);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.NotEmpty(_bench.Findings(path));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10));
    }

    [Fact]
    public void Damaged_meshes_end_in_a_finding()
    {
        _bench.AssertSurvivesDamage(Samples.Read("rfa", "sample_figure.v3c"), ".v3c");
        _bench.AssertSurvivesDamage(SyntheticExporterMesh.SampleCharacter(), ".vcm");
        _bench.AssertSurvivesDamage(SyntheticRf2Mesh.SampleCharacter(), ".rfc");
        _bench.AssertSurvivesDamage(SyntheticXffMesh.SampleCharacter(), ".xff");
    }

    [Fact]
    public void Output_is_the_same_in_every_culture()
    {
        _bench.AssertSameInEveryCulture(FigurePath);
        _bench.AssertSameInEveryCulture(_bench.Write("arm.rfc", SyntheticRf2Mesh.SampleCharacter()));
    }

    [Fact]
    public void Rules_lists_the_modules_rules()
    {
        Assert.Equal(MeshRules.All.Select(r => r.Code).Concat(LegacyMeshSource.Rules.Select(r => r.Code)), new MeshHandler().Rules.Select(r => r.Code));
        string listed = _bench.Run("rules", "V3C", "--json", "--max-chars", "10000000").Output + _bench.Run("rules", "LEG", "--json").Output;
        Assert.All(new MeshHandler().Rules, r => Assert.Contains($"\"{r.Code}\"", listed));
    }
}
