using Cairn.Vfx.Editing;
using Cairn.Vfx.Formats;
using Cairn.Vfx.Linting;
using Cairn.Vfx.Rfe;

namespace Cairn.Automation.Tests;

public sealed class VfxHandlerTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    private static string FountainPath => Samples.File("vfx", "Particle_fountain.vfx");

    private static string[] Expected(string path) => MediaTestSupport.Expected(
        VfxLinter.Lint(VfxReader.Read(File.ReadAllBytes(path), Path.GetFileName(path)), new VfxLintContext(Path.GetFileName(path), MeshClipVfxTestSupport.Resolver(path))),
        p => (p.Code, p.Severity.ToString(), p.Message, null));

    /// <summary>A plane, particles and the image both use.</summary>
    private static VfxFile Effect()
    {
        var file = VfxEdit.AddSection(VfxBuilder.NewFile(), VfxBuilder.ImageMaterial("cairn_placeholder.tga"));
        file = VfxEdit.AddSection(file, VfxPrimitives.Plane("Plane01"));
        return VfxEdit.AddSection(file, VfxBuilder.ParticleSystem("Sparks", 0));
    }

    private static VfxFile Edit<T>(Func<T, T> edit) where T : VfxSection
    {
        var file = Effect();
        int at = file.Sections.IndexOf(file.Sections.OfType<T>().First());
        return file with { Sections = file.Sections.SetItem(at, edit((T)file.Sections[at])) };
    }

    private static VfxFile EditFace(Func<VfxFace, VfxFace> edit) => Edit<VfxMesh>(m => m with { Faces = m.Faces.SetItem(0, edit(m.Faces[0])) });

    [Fact]
    public void Check_says_what_the_linter_says_of_every_sample()
    {
        foreach (string path in MeshClipVfxTestSupport.SampleFiles(".vfx")) _bench.AssertFindings(Expected(path), path);
    }

    [Fact]
    public void Known_mistakes_are_found_where_they_are()
    {
        JsonObject Has(VfxFile file, string code)
        {
            string path = _bench.Write("bad.vfx", VfxWriter.Write(file));
            return _bench.AssertFindings(Expected(path), path).With(code);
        }
        _bench.Write("cairn_placeholder.tga", Samples.Read("vfx", "cairn_placeholder.tga"));
        var face = Has(EditFace(f => f with { MaterialIndex = 99 }), VfxRules.FaceMaterialOutOfRange);
        int mesh = Effect().Sections.Select((s, i) => (s, i)).Single(p => p.s is VfxMesh).i;
        Assert.Equal((mesh, 0), (face["location"]!["section"]!.GetValue<int>(), face["location"]!["face"]!.GetValue<int>()));
        Has(EditFace(f => f with { V1 = f.V0, V2 = f.V0 }), VfxRules.ZeroAreaFace);
        Has(Edit<VfxMaterial>(m => m with { Texture0 = m.Texture0! with { Name = "fire.png" } }), VfxRules.TextureExtension);
        Has(Edit<VfxMesh>(m => m with { Parent = "thruster_01" }), VfxRules.ParentNotInFile);
        Has(Edit<VfxParticleSystem>(p => p with { MaterialIndex = 9999 }), VfxRules.ParticleMaterialOutOfRange);
        Has(Edit<VfxParticleSystem>(p => p with { ParticleCount = 5000 }), VfxRules.ParticleRange);

        var unused = Has(Effect() with { Sections = Effect().Sections.Add(VfxBuilder.ImageMaterial("cairn_placeholder.tga")) }, VfxRules.UnusedMaterial);
        var fixes = VfxLinter.Lint(VfxReader.Read(File.ReadAllBytes(_bench.File("bad.vfx")), "bad.vfx")).First(d => d.Code == VfxRules.UnusedMaterial).QuickFixes;
        Assert.NotEmpty(fixes);
        Assert.Equal(fixes.Select((f, i) => $"{unused["id"]}/{i} {f.Label}"), unused["fixes"]!.AsArray().Select(f => $"{f!["id"]} {f["title"]}"));
    }

    [Fact]
    public void A_texture_is_looked_for_where_the_effect_is()
    {
        byte[] effect = VfxWriter.Write(Effect()), texture = Samples.Read("vfx", "cairn_placeholder.tga");
        string loose = _bench.Write("mod/a.vfx", effect);
        Assert.Contains(_bench.Findings(loose), f => f["code"]!.ToString() == VfxRules.TextureNotFound);
        Assert.DoesNotContain(_bench.Findings(loose, "--search", Samples.File("vfx")), f => f["code"]!.ToString() == VfxRules.TextureNotFound);

        string with = _bench.Packfile("with.vpp", ("a.vfx", effect), ("cairn_placeholder.tga", texture)), without = _bench.Packfile("without.vpp", ("a.vfx", effect));
        Assert.DoesNotContain(_bench.Findings(with, "--entry", "a.vfx"), f => f["code"]!.ToString() == VfxRules.TextureNotFound);
        Assert.Contains(_bench.Findings(without, "--entry", "a.vfx"), f => f["code"]!.ToString() == VfxRules.TextureNotFound);
    }

    [Fact]
    public void Inspect_says_more_at_each_level()
    {
        var file = VfxReader.Read(File.ReadAllBytes(FountainPath), "Particle_fountain.vfx");
        var brief = _bench.Details(FountainPath, "brief");
        Assert.Equal("Red Faction effect", brief["kind"]!.ToString());
        Assert.False(brief["readOnly"]!.GetValue<bool>());
        Assert.Equal("0x40006", brief["version"]!.ToString());
        Assert.Equal(file.EndFrame, brief["endFrame"]!.GetValue<int>());
        Assert.Equal(file.Sections.OfType<VfxParticleSystem>().Count(), brief["particlesCount"]!.GetValue<int>());
        Assert.False(brief.ContainsKey("references"));

        var normal = _bench.Details(FountainPath, "normal");
        Assert.Equal(["cairn_placeholder.tga"], normal["references"]!.AsArray().Select(r => r!.ToString()));
        Assert.Equal(Enumerable.Range(0, file.Sections.Length), normal["sectionList"]!.AsArray().Select(s => s!["section"]!.GetValue<int>()));
        Assert.DoesNotContain("emitterType", normal.ToJsonString());
        Assert.Contains("emitterType", _bench.Details(FountainPath, "full").ToJsonString());

        // a name the game fills in is no file
        var filled = _bench.Details(_bench.Write("sign.vfx", VfxWriter.Write(Edit<VfxMaterial>(m => m with { Texture0 = m.Texture0! with { Name = "$original_map" } }))), "normal");
        Assert.Empty(filled["references"]!.AsArray());
        Assert.Equal("$original_map", filled["filledInByTheGame"]![0]!.ToString());
    }

    [Fact]
    public void A_red_faction_2_effect_is_read_and_converted_only()
    {
        string path = _bench.Write("blast.rfe", SyntheticRfe.Write(SyntheticRfe.Sample()));
        var details = _bench.Details(path, "full");
        Assert.Equal("Red Faction II effect", details["kind"]!.ToString());
        Assert.True(details["readOnly"]!.GetValue<bool>());
        Assert.Equal(".vfx", details["convertsTo"]!.ToString());
        Assert.Equal(["crate_side.tga", "glow.tga", "spark.tga"], details["references"]!.AsArray().Select(r => r!.ToString()));
        Assert.Empty(_bench.Findings(path));
        Assert.Equal("Red Faction II effect", _bench.Details(_bench.Packfile("rf2.vpp", ("blast.rfe", File.ReadAllBytes(path))), "brief", "--entry", "blast.rfe")["kind"]!.ToString());

        // the layout of its early files is refused with the reason
        _bench.AssertRefused(_bench.Write("old.rfe", SyntheticRfe.OldLayout()), "CLI001", "old.rfe");
    }

    [Fact]
    public void Check_says_what_was_not_checked()
    {
        JsonArray? Notes(string path, params string[] more) => Workbench.Cli(["check", path, "--json", "--settings", _bench.SettingsPath, .. more]).Json["notes"] as JsonArray;
        Assert.Contains("there are no rules", Assert.Single(Notes(_bench.Write("blast.rfe", SyntheticRfe.Write(SyntheticRfe.Sample())))!)!.ToString());

        string path = _bench.Write("plane.vfx", VfxWriter.Write(Effect()));
        string note = Assert.Single(Notes(path)!)!.ToString();
        Assert.Contains(VfxRules.TextureNotFound, note);
        Assert.Contains("--game-dir or --search", note);
        Assert.Null(Notes(path, "--search", _bench.Folder));
        _bench.Write("cairn_placeholder.tga", Samples.Read("vfx", "cairn_placeholder.tga"));
        Assert.Null(Notes(path));
    }

    [Fact]
    public void Files_that_cannot_be_read_are_refused()
    {
        _bench.AssertRefused(_bench.Write("text.vfx", "not an effect at all"u8.ToArray()), "CLI001", "text.vfx");
        _bench.AssertRefused(_bench.Write("empty.vfx", []), "CLI001", "empty.vfx");
        Assert.Equal("vfx", _bench.Run("inspect", _bench.Write("a.bin", VfxWriter.Write(Effect())), "--json").Json["format"]!.ToString());
    }

    [Fact]
    public void Damaged_effects_end_in_a_finding()
    {
        _bench.AssertSurvivesDamage(VfxWriter.Write(Effect()), ".vfx");
        _bench.AssertSurvivesDamage(SyntheticRfe.Write(SyntheticRfe.Sample()), ".rfe");
    }

    [Fact]
    public void Output_is_the_same_in_every_culture()
    {
        _bench.AssertSameInEveryCulture(FountainPath);
        _bench.AssertSameInEveryCulture(_bench.Write("blast.rfe", SyntheticRfe.Write(SyntheticRfe.Sample())));
    }

    [Fact]
    public void Rules_lists_the_modules_rules()
    {
        // and the codes of a conversion's report
        Assert.Equal([.. VfxRules.All.Select(r => r.Code), "RFE001", "RFE002", "RFE003"], new VfxHandler().Rules.Select(r => r.Code));
        string listed = _bench.Run("rules", "VFX", "--json", "--max-chars", "10000000").Output;
        Assert.All(VfxRules.All, r => Assert.Contains($"\"{r.Code}\"", listed));
    }
}
