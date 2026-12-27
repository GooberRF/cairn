using System.Numerics;
using Cairn.Assets;
using Cairn.Formats.Maths;
using Cairn.Rfa.Assets;
using Cairn.Rfa.Formats.Legacy;
using Cairn.Rfa.Formats.Rfa;
using Cairn.Rfa.Formats.Tbl;
using Cairn.Rfa.Formats.V3d;
using Cairn.Rfa.Linting;

namespace Cairn.Automation.Tests;

public sealed class ClipHandlerTests : IDisposable
{
    private const string Figure = "sample_figure.v3c";

    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    private static string RfaSamples => Samples.File("rfa");

    private static string[] Expected(RfaClip clip, ClipLintContext context) => Expected(ClipLinter.Analyze(clip, context));

    private static string[] Expected(IEnumerable<Diagnostic> problems) =>
        MediaTestSupport.Expected(problems, p => (p.Code, p.Severity.ToString(), p.Message, null));

    private static RfaRotKey Turn(int time, float angle = 0f) => RfaRotKey.Quantize(time, Quat.Conj(Quat.FromAxisAngle(Vector3.UnitY, angle)));

    private static RfaBoneTrack Track(float weight = 10f, float height = 0.2f)
    {
        var at = new Vector3(0, height, 0);
        return new RfaBoneTrack(weight, [Turn(160), Turn(480, 0.3f), Turn(800, 0.6f)], [RfaPosKey.Constant(160, at), RfaPosKey.Constant(800, at)]);
    }

    /// <summary>A healthy three-bone clip.</summary>
    private static RfaClip Good() => new()
    {
        Version = 8, StartTime = 160, EndTime = 800, RampIn = 160, RampOut = 160, Bones = [Track(height: 1), Track(), Track()],
    };

    private static RfaClip WithBone(int bone, Func<RfaBoneTrack, RfaBoneTrack> edit) => Good() with { Bones = Good().Bones.SetItem(bone, edit(Good().Bones[bone])) };

    [Fact]
    public async Task Check_says_what_the_linter_says_of_every_sample()
    {
        var mesh = V3dReader.ReadFile(Path.Combine(RfaSamples, Figure));
        foreach (string path in MeshClipVfxTestSupport.SampleFiles(".rfa"))
        {
            string name = Path.GetFileName(path);
            var clip = RfaReader.ReadFile(path);

            // with the samples to search: the figure is the mesh, the other clips are the library
            var resolver = new AssetResolver(new AssetResolverOptions { SearchFolders = [RfaSamples] });
            var library = await new AssetLibrary(resolver).BuildAsync();
            var context = ClipLintContextBuilder.Build(name, path, mesh, Figure, library, ClipUsageIndex.Load(resolver));
            _bench.AssertFindings(Expected(clip, context), path, "--search", RfaSamples);

            // without: no mesh to check it on
            _bench.AssertFindings(Expected(clip, new ClipLintContext { FileName = name }), path);
        }
    }

    [Fact]
    public void The_broken_sample_has_the_problems_its_readme_lists()
    {
        string[] documented = [.. File.ReadAllLines(Path.Combine(RfaSamples, "README.md")).Where(l => l.StartsWith("| RFA", StringComparison.Ordinal)).Select(l => l[2..8]).Order(StringComparer.Ordinal)];
        Assert.NotEmpty(documented);
        var found = _bench.Findings(Path.Combine(RfaSamples, "sample_figure_broken.rfa"), "--search", RfaSamples);
        Assert.Equal(documented, found.Select(f => f["code"]!.ToString()).Distinct().Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Known_mistakes_are_found_where_they_are()
    {
        JsonObject Has(RfaClip clip, string code)
        {
            string path = _bench.Write("bad.rfa", RfaWriter.Write(clip));
            var read = RfaReader.ReadFile(path);
            return _bench.AssertFindings(Expected(read, new ClipLintContext { FileName = "bad.rfa" }), path).With(code);
        }
        Assert.Empty(_bench.Findings(_bench.Write("good.rfa", RfaWriter.Write(Good()))));

        var noKeys = Has(WithBone(1, b => b with { PositionKeys = [] }), ClipRules.NoPositionKeys);
        Assert.Equal("""{"bone":1}""", noKeys["location"]!.ToJsonString());

        var keys = Good().Bones[1].RotationKeys;
        var order = Has(WithBone(1, b => b with { RotationKeys = [keys[1], keys[0], keys[2]] }), ClipRules.KeyTimesNotIncreasing);
        Assert.Equal((1, "rotation"), (order["location"]!["bone"]!.GetValue<int>(), order["location"]!["track"]!.ToString()));
        Assert.NotNull(order["location"]!["key"]);

        Has(Good() with { EndTime = 640 }, ClipRules.KeyOutsideRange);
        Has(Good() with { Bones = [.. Enumerable.Repeat(Track(), 51)] }, ClipRules.TooManyBones);
    }

    [Fact]
    public void Repairs_that_need_nobody_are_fixes_and_the_others_are_by_hand()
    {
        foreach (string path in MeshClipVfxTestSupport.SampleFiles(".rfa"))
        {
            var problems = ClipLinter.Analyze(RfaReader.ReadFile(path), new ClipLintContext { FileName = Path.GetFileName(path) })
                .OrderByDescending(p => p.Severity).ToList();
            var found = _bench.Findings(path);
            for (int i = 0; i < problems.Count; i++)
            {
                var edits = problems[i].QuickFixes.Where(f => f.Kind == QuickFixKind.Edit).Select(f => f.Title);
                Assert.Equal(edits, (found[i]["fixes"] as JsonArray ?? []).Select(f => f!["title"]!.ToString()));
            }
        }
        var tooMany = _bench.Findings(_bench.Write("many.rfa", RfaWriter.Write(Good() with { Bones = [.. Enumerable.Repeat(Track(), 51)] }))).With(ClipRules.TooManyBones);
        Assert.Contains("Conform the clip to the skeleton", tooMany["manual"]!.ToJsonString());
    }

    [Fact]
    public void The_mesh_the_settings_remember_for_a_clip_is_used()
    {
        // picked for the clip, so it is the mesh although its bones do not match
        string clip = Path.GetFullPath(_bench.Write("mod/three.rfa", RfaWriter.Write(Good())));
        _bench.Write("search/" + Figure, Samples.Read("rfa", Figure));
        string search = _bench.File("search");
        File.WriteAllText(_bench.SettingsPath, new JsonObject { ["values"] = new JsonObject { [PreviewMeshPick.ByClipKey] = new JsonObject { [clip.ToLowerInvariant()] = Figure } } }.ToJsonString());
        string before = File.ReadAllText(_bench.SettingsPath);

        Assert.Equal(Figure, _bench.Details(clip, "full", "--search", search)["checkedOn"]!.ToString());
        var found = _bench.Findings(clip, "--search", search).With(ClipRules.BoneCountMismatch);
        Assert.Contains("Choose another preview mesh.", found["manual"]!.ToJsonString());
        Assert.Equal(before, File.ReadAllText(_bench.SettingsPath));
    }

    [Fact]
    public void An_entry_is_checked_on_a_character_of_its_own_packfile()
    {
        string pack = _bench.Packfile("figure.vpp", (Figure, Samples.Read("rfa", Figure)), ("walk.rfa", Samples.Read("rfa", "sample_figure_walk.rfa")),
            ("broken.rfa", Samples.Read("rfa", "sample_figure_broken.rfa")));
        var details = _bench.Details(pack, "full", "--entry", "walk.rfa");
        Assert.Equal(Figure, details["checkedOn"]!.ToString());
        Assert.Equal("pelvis", details["boneTracks"]![0]!["name"]!.ToString());
        Assert.DoesNotContain(_bench.Findings(pack, "--entry", "walk.rfa"), f => f["severity"]!.ToString() != "info");

        var broken = _bench.Findings(pack, "--entry", "broken.rfa");
        Assert.Contains(broken, f => f["code"]!.ToString() == ClipRules.NoPositionKeys && f["id"]!.ToString().StartsWith("RFA003@broken.rfa:", StringComparison.Ordinal));
    }

    [Fact]
    public void Inspect_says_more_at_each_level()
    {
        string path = Path.Combine(RfaSamples, "sample_figure_walk.rfa");
        var clip = RfaReader.ReadFile(path);
        var brief = _bench.Details(path, "brief");
        Assert.Equal("Red Faction clip", brief["kind"]!.ToString());
        Assert.False(brief["readOnly"]!.GetValue<bool>());
        Assert.Equal(15, brief["bones"]!.GetValue<int>());
        Assert.Equal(32, brief["frames"]!.GetValue<double>());
        Assert.Equal(clip.Bones.Sum(b => b.RotationKeys.Length), brief["rotationKeys"]!.GetValue<int>());
        Assert.False(brief.ContainsKey("ticks"));

        var normal = _bench.Details(path, "normal");
        Assert.Equal(clip.EndTime, normal["ticks"]!["end"]!.GetValue<int>());
        Assert.False(normal.ContainsKey("boneTracks"));

        // without a mesh the rules that need one are named, with the reason
        var full = _bench.Details(path, "full");
        Assert.Null(full["checkedOn"]);
        Assert.Equal(15, full["boneTracks"]!.AsArray().Count);
        var unchecked_ = full["notChecked"]!.AsArray().SelectMany(n => n!["rules"]!.AsArray()).Select(r => r!.ToString()).ToList();
        Assert.Contains(ClipRules.BoneCountMismatch, unchecked_);
        Assert.Contains(ClipRules.NameCollision, unchecked_);
        Assert.Contains("--search", full["notChecked"]!.ToJsonString());
        Assert.Equal(Figure, _bench.Details(path, "full", "--search", RfaSamples)["checkedOn"]!.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_red_faction_2_clip_is_read_and_converted_only(bool morph)
    {
        byte[] bytes = SyntheticRf2Clip.SampleSwing(morph);
        string path = _bench.Write("swing.rfa", bytes);
        _bench.Write("arm.rfc", SyntheticRf2Mesh.SampleCharacter());
        var details = _bench.Details(path, "full");
        Assert.Equal("Red Faction II clip", details["kind"]!.ToString());
        Assert.True(details["readOnly"]!.GetValue<bool>());
        Assert.NotNull(details["convertsTo"]);
        // the character beside it
        Assert.Equal("arm.rfc", details["checkedOn"]!.ToString());

        var clip = RfaReader.Read(bytes, "swing.rfa");
        var mesh = LegacyMeshSupport.ReadCompiled(SyntheticRf2Mesh.SampleCharacter(), "arm.rfc").Compiled;
        var context = ClipLintContextBuilder.Build("swing.rfa", path, mesh, "arm.rfc", null, null);
        var found = _bench.AssertFindings(Expected(ClipLinter.Analyze(clip, context).Concat(Rf2AnimationConverter.Diagnostics(clip, "swing.rfa"))), path);
        Assert.All(found, f => Assert.Empty(f["fixes"] as JsonArray ?? []));
    }

    [Fact]
    public void Check_says_which_rules_did_not_run_and_why()
    {
        string path = _bench.Write("walk.rfa", Samples.Read("rfa", "sample_figure_walk.rfa"));
        string[] Notes(params string[] more) => [.. (_bench.Run(["check", path, "--json", "--max-chars", "10000000", .. more]).Json["notes"] as JsonArray ?? []).Select(n => n!.ToString())];

        string[] alone = Notes();
        Assert.Contains(alone, n => n.StartsWith($"Clips: {ClipRules.BoneCountMismatch}, {ClipRules.MorphIndexBeyondMesh}, {ClipRules.ProportionsDiffer} did not run. No character mesh", StringComparison.Ordinal));
        Assert.Contains(alone, n => n.StartsWith($"Clips: {ClipRules.TableMeshBoneCount} did not run.", StringComparison.Ordinal));
        Assert.Contains(alone, n => n.StartsWith($"Clips: {ClipRules.NameCollision} did not run.", StringComparison.Ordinal));
        // the same as inspect says
        Assert.Equal(_bench.Details(path, "full")["notChecked"]!.AsArray().Select(n => $"Clips: {string.Join(", ", n!["rules"]!.AsArray())} did not run. {n["why"]}"), alone);

        // with the figure to check it on, only the tables are missing
        Assert.StartsWith($"Clips: {ClipRules.TableMeshBoneCount} ", Assert.Single(Notes("--search", RfaSamples)));
    }

    [Fact]
    public void A_clip_is_recognised_by_what_it_holds()
    {
        string path = _bench.Write("walk.bin", Samples.Read("rfa", "sample_figure_walk.rfa"));
        Assert.Equal("clip", _bench.Run("inspect", path, "--json").Json["format"]!.ToString());
        _bench.AssertRefused(_bench.Write("text.rfa", "not a clip at all"u8.ToArray()), "CLI001", "text.rfa");
        _bench.AssertRefused(_bench.Write("empty.rfa", []), "CLI001", "empty.rfa");
    }

    [Fact]
    public void Damaged_clips_end_in_a_finding()
    {
        _bench.AssertSurvivesDamage(RfaWriter.Write(Good()), ".rfa");
        _bench.AssertSurvivesDamage(SyntheticRf2Clip.SampleSwing(morph: true), ".rfa");
    }

    [Fact]
    public void Output_is_the_same_in_every_culture() => _bench.AssertSameInEveryCulture(Path.Combine(RfaSamples, "sample_figure_broken.rfa"));

    [Fact]
    public void Rules_lists_the_modules_rules()
    {
        Assert.Equal(ClipRules.All.Select(r => r.Code).Concat(LegacyMeshSource.Rules.Select(r => r.Code)), new ClipHandler().Rules.Select(r => r.Code));
        string listed = _bench.Run("rules", "RFA", "--json", "--max-chars", "10000000").Output;
        Assert.All(ClipRules.All, r => Assert.Contains($"\"{r.Code}\"", listed));
    }
}
