using Cairn.Assets;
using Cairn.Atx.Editing;
using Cairn.Atx.Linting;
using Cairn.Atx.Model;
using Cairn.Atx.Parsing;
using Cairn.Atx.Playback;
using Cairn.Atx.SampleGen;
using Cairn.Atx.Schema;

namespace Cairn.Atx.Tests;

/// <summary>[normal], [glow], [specular], [height] and the colour of [render]: reading, writing, checking and the pulse.</summary>
public class MapSettingsTests
{
    private const string Frame = "[[frame]]\nfile = \"a.tga\"\n";

    private static AtxModel Model(string text)
    {
        var parse = AtxParser.Parse(text);
        Assert.False(parse.HasSyntaxErrors, string.Join("; ", parse.Diagnostics.Select(d => d.Message)));
        return parse.Model!;
    }

    private static IReadOnlyList<Diagnostic> Lint(string text) => AtxLinter.Analyze(AtxParser.Parse(text));

    private static string[] Codes(string text) => [.. Lint(text).Select(d => d.Code)];

    private static string Set(string text, AtxKeyScope scope, string key, AtxValue value) =>
        AtxEditor.Create(text).SetTableValue(scope, key, value).Apply(text);

    /// <summary>Lints, applies the one fix of the finding and returns the text; the finding has to be gone.</summary>
    private static string Fixed(string text, string code)
    {
        string result = Assert.Single(Assert.Single(Lint(text), d => d.Code == code).QuickFixes).Apply().Apply(text);
        Assert.DoesNotContain(code, Codes(result));
        return result;
    }

    // ── Schema ───────────────────────────────────────────────────────────────

    [Fact]
    public void TheSectionsHaveTheirKeysAndVersion()
    {
        Assert.Equal(["texture", "strength", "enabled"], AtxSchema.KeysOf(AtxKeyScope.Normal).Select(k => k.Name));
        Assert.Equal(["texture", "strength", "color", "pulse_speed", "pulse_color", "enabled"], AtxSchema.KeysOf(AtxKeyScope.Glow).Select(k => k.Name));
        Assert.Equal(["texture", "strength", "gloss", "enabled"], AtxSchema.KeysOf(AtxKeyScope.Specular).Select(k => k.Name));
        Assert.Equal(["texture", "scale", "enabled"], AtxSchema.KeysOf(AtxKeyScope.Height).Select(k => k.Name));
        Assert.Equal(["header", "render", "normal", "glow", "specular", "height", "detail"], AtxSchema.TableScopes.Select(AtxSchema.TableName));
        foreach (var scope in AtxSchema.MapScopes)
        {
            Assert.All(AtxSchema.KeysOf(scope), k => Assert.Equal(AtxSchema.AlpineSince(scope), k.AlpineSince));
            Assert.Equal(scope == AtxKeyScope.Detail ? "1.5.0" : "1.6.0", AtxSchema.AlpineSince(scope));
            Assert.Equal(scope != AtxKeyScope.Specular, AtxSchema.FindKey(scope, "texture")!.Required);
        }
    }

    [Fact]
    public void ModelAndSchemaAgreeOnTheDefaults()
    {
        var none = Model(Frame);
        Assert.All(none.Maps, m => Assert.False(m.IsPresent || m.IsUsed || m.IsDropped));
        Assert.Equal(AtxSchema.MapScopes, none.Maps.Select(m => m.Scope));
        (AtxKeyScope, string, AtxValue)[] values =
        [
            (AtxKeyScope.Render, "color", AtxValue.Color(none.Render.EffectiveColor)),
            (AtxKeyScope.Normal, "strength", AtxValue.Real(none.Normal.EffectiveStrength)),
            (AtxKeyScope.Glow, "strength", AtxValue.Real(none.Glow.EffectiveStrength)),
            (AtxKeyScope.Glow, "color", AtxValue.Color(none.Glow.EffectiveColor)),
            (AtxKeyScope.Glow, "pulse_speed", AtxValue.Real(none.Glow.EffectivePulseSpeed)),
            (AtxKeyScope.Glow, "pulse_color", AtxValue.Color(none.Glow.EffectivePulseColor)),
            (AtxKeyScope.Specular, "strength", AtxValue.Real(none.Specular.EffectiveStrength)),
            (AtxKeyScope.Specular, "gloss", AtxValue.Real(none.Specular.EffectiveGloss)),
            (AtxKeyScope.Height, "scale", AtxValue.Real(none.Height.EffectiveScale)),
        ];
        Assert.All(values, v => Assert.True(AtxSchema.IsDefault(v.Item1, v.Item2, v.Item3), v.Item2));
        Assert.Equal((20.0, 0.04), (none.Specular.EffectiveGloss, none.Height.EffectiveScale));
        Assert.True(AtxSchema.IsDefault(AtxKeyScope.Render, "color", AtxValue.String("ffFFff")));
    }

    [Theory]
    [InlineData("FF8000", "FF8000")]
    [InlineData("0a0b0c", "0A0B0C")]
    [InlineData("FF800", null)]
    [InlineData("FF80000", null)]
    [InlineData("#FF8000", null)]
    [InlineData(" FF8000", null)]
    [InlineData("GG8000", null)]
    [InlineData("+12345", null)]
    [InlineData("\uFF11\uFF12\uFF13456", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void AColourIsSixHexadecimalDigits(string? text, string? read) => Assert.Equal(read, AtxColor.Parse(text)?.ToString());

    // ── Reading ──────────────────────────────────────────────────────────────

    /// <summary>Every section and every key, each at a value that is not its default.</summary>
    private const string Everything = """
        # a wall screen
        [header]
        frame_time = 200
        animation_mode = 2
        material = "glass"

        [render]
        wrap_v = "clamp"
        self_illumination = 0.2
        color = "ffe8d0"            # warm

        [normal]
        texture = "screen_n.tga"
        strength = 1.5

        [glow]
        texture = "screen_g.tga"
        strength = 2
        color = "20C0FF"
        pulse_speed = 0.25
        pulse_color = "083040"

        [specular]
        texture = "screen_s.tga"
        strength = 0.4
        gloss = 60

        [height]
        texture = "screen_h.tga"
        scale = 0.02

        [detail]
        texture = "screen_d.tga"
        scale = 4
        strength = 0.5

        [[frame]]
        file = "screen_1.tga"

        [[frame]]
        file = "screen_2.tga"
        frame_time = 900

        """;

    [Fact]
    public void EverySettingIsRead()
    {
        var model = Model(Everything);
        Assert.Equal(new AtxColor(0xFF, 0xE8, 0xD0), model.Render.EffectiveColor);
        Assert.Equal(("screen_n.tga", 1.5), (model.Normal.EffectiveTexture, model.Normal.EffectiveStrength));
        Assert.Equal(("screen_g.tga", 2.0, "20C0FF", 0.25, "083040"), (model.Glow.EffectiveTexture, model.Glow.EffectiveStrength,
            model.Glow.EffectiveColor.ToString(), model.Glow.EffectivePulseSpeed, model.Glow.EffectivePulseColor.ToString()));
        Assert.Equal(("screen_s.tga", 0.4, 60.0), (model.Specular.EffectiveTexture, model.Specular.EffectiveStrength, model.Specular.EffectiveGloss));
        Assert.Equal(("screen_h.tga", 0.02), (model.Height.EffectiveTexture, model.Height.EffectiveScale));
        Assert.All(model.Maps, m => Assert.True(m.IsUsed));
        Assert.Contains("tint FFE8D0", model.Render.Describe(), StringComparison.Ordinal);
        Assert.Equal("screen_g.tga, strength 2, color 20C0FF, pulse 0.25 per second with 083040", model.Glow.Describe());
        Assert.Equal(["screen_1.tga", "screen_2.tga", "screen_d.tga", "screen_n.tga", "screen_g.tga", "screen_s.tga", "screen_h.tga"], model.ReferencedImages);
        Assert.Empty(Lint(Everything));
        Assert.True(AtxParser.Parse(Everything).IsCanonical);
        Assert.True(AtxEditor.Create(Everything).Normalize().IsEmpty);
    }

    [Theory]
    [InlineData("[[frame]]\nfile = \"floor.tga\"\n")]
    [InlineData("[header]\nframe_time = 60\nanimation_mode = 1\n\n[[frame]]\nfile = \"rotor_a.tga\"\n\n[[frame]]\nfile = \"rotor_b.tga\"\n")]
    [InlineData("[normal]\ntexture = \"floor_n.tga\"\n\n[specular]\nstrength = 0.5\ngloss = 40\n\n[[frame]]\nfile = \"floor.tga\"\n")]
    [InlineData("[glow]\ntexture = \"beacon_g.tga\"\ncolor = \"FF2000\"\npulse_speed = 2\n\n[[frame]]\nfile = \"beacon.tga\"\n")]
    [InlineData("[normal]\nenabled = false\n\n[detail]\nenabled = false\n\n[[frame]]\nfile = \"poster.tga\"\n")]
    public void FilesOfTheUsualKindsHaveNoFindings(string text) => Assert.Empty(Lint(text));

    [Fact]
    public void HighlightsNeedNoTexture()
    {
        var even = Model("[specular]\n\n" + Frame).Specular;
        Assert.Equal((true, false, null), (even.IsUsed, even.IsDropped, even.EffectiveTexture));
        Assert.Equal("even shine, strength 1, gloss 20", even.Describe());
        // a name the game cannot take is not the same as none
        foreach (string bad in (string[])["\"\"", "3", "\"b.atx\"", "\"a_name_that_is_far_too_long_for_it.tga\""])
            Assert.True(Model($"[specular]\ntexture = {bad}\n\n{Frame}").Specular.IsDropped, bad);
        Assert.Equal("turned off", Model("[specular]\nenabled = false\n\n" + Frame).Specular.Describe());
    }

    [Theory]
    [InlineData("[normal]\nstrength = 1\n")]
    [InlineData("[glow]\ntexture = \"\"\n")]
    [InlineData("[height]\ntexture = \"b.atx\"\n")]
    public void TheOtherMapsAreLeftOutWithoutOne(string section)
    {
        var map = Assert.Single(Model(section + "\n" + Frame).Maps, m => m.IsPresent);
        Assert.True(map.IsDropped && !map.IsUsed);
        Assert.Equal("ignored, no usable texture", map.Describe());
    }

    [Fact]
    public void NumbersAreBroughtIntoRangeOrIgnored()
    {
        var high = Model("[normal]\nstrength = 9\n[glow]\npulse_speed = 21\n[specular]\ngloss = 500\n[height]\nscale = 1\n" + Frame);
        Assert.Equal((8.0, 20.0, 128.0, 0.25), (high.Normal.EffectiveStrength, high.Glow.EffectivePulseSpeed, high.Specular.EffectiveGloss, high.Height.EffectiveScale));
        var low = Model("[normal]\nstrength = -1\n[glow]\npulse_speed = -1\n[specular]\ngloss = 0\n[height]\nscale = -1\n" + Frame);
        Assert.Equal((0.0, 0.0, 1.0, 0.0), (low.Normal.EffectiveStrength, low.Glow.EffectivePulseSpeed, low.Specular.EffectiveGloss, low.Height.EffectiveScale));
        var odd = Model("[normal]\nstrength = true\n[specular]\ngloss = nan\n[height]\nscale = \"0.1\"\n" + Frame);
        Assert.Equal((1.0, 20.0, 0.04), (odd.Normal.EffectiveStrength, odd.Specular.EffectiveGloss, odd.Height.EffectiveScale));
        Assert.False(Model("[glow]\nenabled = 0\n" + Frame).Glow.EffectiveEnabled);
        Assert.True(Model("[glow]\nenabled = \"false\"\n" + Frame).Glow.EffectiveEnabled);
    }

    // ── Writing ──────────────────────────────────────────────────────────────

    [Fact]
    public void SectionsGoInOrderAmongTheOnesThatAreThere()
    {
        string text = "[detail]\nenabled = false\n\n" + Frame;
        text = Set(text, AtxKeyScope.Glow, "texture", AtxValue.String("g.tga"));
        text = Set(text, AtxKeyScope.Height, "texture", AtxValue.String("h.tga"));
        text = Set(text, AtxKeyScope.Render, "color", AtxValue.String("ff8000"));
        text = Set(text, AtxKeyScope.Normal, "texture", AtxValue.String("n.tga"));
        text = AtxEditor.Create(text).AddTable(AtxKeyScope.Specular).Apply(text);
        Assert.Equal("[render]\ncolor = \"FF8000\"\n\n[normal]\ntexture = \"n.tga\"\n\n[glow]\ntexture = \"g.tga\"\n\n[specular]\n\n"
            + "[height]\ntexture = \"h.tga\"\n\n[detail]\nenabled = false\n\n" + Frame, text);
        Assert.True(AtxEditor.Create(text).AddTable(AtxKeyScope.Specular).IsEmpty);
        Assert.True(AtxEditor.Create("specular = 3\n\n" + Frame).AddTable(AtxKeyScope.Specular).IsEmpty);
    }

    [Fact]
    public void AnEmptySpecularSectionStaysUntilItIsRemoved()
    {
        const string empty = "[specular]\n\n" + Frame;
        string text = Set(empty, AtxKeyScope.Specular, "gloss", AtxValue.Real(40));
        Assert.Equal("[specular]\ngloss = 40\n\n" + Frame, text);
        Assert.Equal(empty, Set(text, AtxKeyScope.Specular, "gloss", AtxValue.Real(20)));
        Assert.Equal(Frame, AtxEditor.Create(text).RemoveTable(AtxKeyScope.Specular).Apply(text));
        Assert.True(AtxEditor.Create(Frame).RemoveTable(AtxKeyScope.Specular).IsEmpty);
    }

    [Fact]
    public void ATextureSetToNothingIsRemoved()
    {
        Assert.Equal("[specular]\ngloss = 40\n\n" + Frame,
            Set("[specular]\ntexture = \"s.tga\"\ngloss = 40\n\n" + Frame, AtxKeyScope.Specular, "texture", AtxValue.String("")));
        Assert.Equal(Frame, Set("[glow]\ntexture = \"g.tga\"\n\n" + Frame, AtxKeyScope.Glow, "texture", AtxValue.String("")));
    }

    [Fact]
    public void AnEditKeepsCommentsAndWhatCairnDoesNotKnow()
    {
        const string text = "# top\r\n[glow]  # lamp\r\n# the picture\r\ntexture = \"g.tga\"   # white where it shines\r\nhalo = 3\r\ncolor   =   \"FF0000\" # red\r\n\r\n"
            + "[specular] # shine\r\nfresnel = \"later\"\r\n\r\n[[frame]]\r\nfile = \"a.tga\"\r\n";
        Assert.Equal(text.Replace("FF0000", "00FF00", StringComparison.Ordinal), Set(text, AtxKeyScope.Glow, "color", AtxValue.String("00ff00")));
        Assert.Equal(text.Replace("color   =", "strength = 2\r\ncolor   =", StringComparison.Ordinal), Set(text, AtxKeyScope.Glow, "strength", AtxValue.Real(2)));

        string dotted = "glow.halo = 3 # odd\nglow.pulse_speed = 1\nglow.texture = \"g.tga\"\n\n" + Frame;
        Assert.Equal("[glow]\ntexture = \"g.tga\"\npulse_speed = 1\nhalo = 3 # odd\n\n" + Frame, AtxEditor.Create(dotted).Normalize().Apply(dotted));
    }

    // ── Checking the text ────────────────────────────────────────────────────

    [Theory]
    [InlineData("[normal]\nstrength = 2\n", "no bumps")]
    [InlineData("[glow]\ntexture = \"\"\n", "remove the section")]
    [InlineData("[height]\ntexture = 3\n", "remove the section")]
    [InlineData("[specular]\nstrength = 0.5\ntexture = \"b.atx\"\n", "plain image")]
    [InlineData("[glow]\ntexture = \"a_name_that_is_far_too_long_for_it.tga\"\n", "31 characters")]
    public void Atx044ASectionTheGameLeavesOut(string section, string help)
    {
        var finding = Assert.Single(Lint(section + "\n" + Frame), d => d.Code == AtxRules.MapUnusable);
        Assert.Equal(DiagnosticSeverity.Warning, finding.Severity);
        Assert.Contains(help, finding.Help, StringComparison.Ordinal);
        Assert.StartsWith(AtxSchema.SectionText(finding.Scope), section, StringComparison.Ordinal);
        Assert.DoesNotContain(AtxRules.MapUnusable, Codes(section + "enabled = false\n\n" + Frame));
    }

    [Fact]
    public void Atx044AnEmptyTextureOfSpecularIsTakenOut() =>
        Assert.Equal("[specular]\nstrength = 0.5\n\n" + Frame, Fixed("[specular]\ntexture = \"\"\nstrength = 0.5\n\n" + Frame, AtxRules.MapUnusable));

    [Theory]
    [InlineData("\"#FF8000\"", "FF8000")]
    [InlineData("\"0xff8000\"", "FF8000")]
    [InlineData("\"f80\"", "FF8800")]
    [InlineData("123456", "123456")]
    [InlineData("\"orange\"", null)]
    [InlineData("\"\"", null)]
    [InlineData("\"FF8000FF\"", null)]
    [InlineData("123", null)]
    [InlineData("true", null)]
    [InlineData("[255, 128, 0]", null)]
    public void Atx045AColourTheGameCannotRead(string value, string? meant)
    {
        foreach (var (section, key, usual) in (( string, string, string)[])[("[render]\n", "color", "FFFFFF"), ("[glow]\ntexture = \"g.tga\"\npulse_speed = 1\n", "pulse_color", "000000")])
        {
            string text = $"{section}{key} = {value}\n\n{Frame}";
            var finding = Assert.Single(Lint(text));
            Assert.Equal((AtxRules.InvalidColor, DiagnosticSeverity.Warning, key), (finding.Code, finding.Severity, finding.Key));
            Assert.Contains($"uses \"{usual}\" instead", finding.Message, StringComparison.Ordinal);
            if (meant is null) Assert.Empty(finding.QuickFixes);
            else Assert.Equal($"{section}{key} = \"{meant}\"\n\n{Frame}", Fixed(text, AtxRules.InvalidColor));
        }
    }

    [Theory]
    [InlineData("FF8000")]
    [InlineData("008000")]
    public void AColourWithoutQuotesCanMakeTheFileUnreadable(string value) =>
        Assert.Contains(AtxRules.Syntax, Codes($"[render]\ncolor = {value}\n\n{Frame}"));

    [Theory]
    [InlineData("[normal]\ntexture = \"n.tga\"\nstrength = 8.5\n", "strength = 8\n")]
    [InlineData("[glow]\ntexture = \"g.tga\"\npulse_speed = 50\n", "pulse_speed = 20\n")]
    [InlineData("[specular]\nstrength = 0.5\ngloss = 0.5\n", "gloss = 1\n")]
    [InlineData("[height]\ntexture = \"h.tga\"\nscale = 0.5\n", "scale = 0.25\n")]
    public void NumbersOutOfRangeAreBroughtBack(string section, string after)
    {
        var finding = Assert.Single(Lint(section + "\n" + Frame));
        Assert.Equal(AtxRules.NumberOutOfRange, finding.Code);
        Assert.Contains(after, Fixed(section + "\n" + Frame, AtxRules.NumberOutOfRange), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("[render]\ncolor = \"ffffff\"\n", Frame)]
    [InlineData("[glow]\ntexture = \"g.tga\"\ncolor = \"FFFFFF\"\n", "[glow]\ntexture = \"g.tga\"\n\n" + Frame)]
    [InlineData("[specular]\nstrength = 0.5\ngloss = 20\n", "[specular]\nstrength = 0.5\n\n" + Frame)]
    [InlineData("[height]\ntexture = \"h.tga\"\nscale = 0.04\n", "[height]\ntexture = \"h.tga\"\n\n" + Frame)]
    public void AKeyAtItsDefaultIsRemoved(string section, string after)
    {
        Assert.Equal([AtxRules.RedundantDefault], Codes(section + "\n" + Frame));
        Assert.Equal(after, Fixed(section + "\n" + Frame, AtxRules.RedundantDefault));
    }

    [Theory]
    [InlineData("pulse_color = \"FF0000\"\n", 1)]
    [InlineData("pulse_color = \"000000\"\n", 1)]
    [InlineData("pulse_speed = -1\npulse_color = \"FF0000\"\n", 1)]
    [InlineData("pulse_speed = 1\npulse_color = \"FF0000\"\n", 0)]
    [InlineData("enabled = false\npulse_color = \"FF0000\"\n", 0)]
    [InlineData("color = \"FF0000\"\n", 0)]
    public void Atx053APulseColourWithoutAPulse(string lines, int count)
    {
        string text = "[glow]\ntexture = \"g.tga\"\n" + lines + "\n" + Frame;
        var found = Lint(text).Where(d => d.Code == AtxRules.PulseColorWithoutPulse).ToList();
        Assert.Equal(count, found.Count);
        Assert.All(found, d => Assert.Equal(DiagnosticSeverity.Info, d.Severity));
        if (count == 1) Assert.DoesNotContain("pulse_color", Fixed(text, AtxRules.PulseColorWithoutPulse), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("scale = 0.12\n", 1)]
    [InlineData("scale = 0.25\n", 1)]
    [InlineData("scale = 0.1\n", 0)]
    [InlineData("scale = 0.5\n", 0)]
    [InlineData("scale = 0.2\nenabled = false\n", 0)]
    public void Atx054ADeepHeightScale(string lines, int count) =>
        Assert.Equal(count, Codes("[height]\ntexture = \"h.tga\"\n" + lines + "\n" + Frame).Count(c => c == AtxRules.HeightScaleDeep));

    [Theory]
    [InlineData("", 1)]
    [InlineData("strength = 1\n", 1)]
    [InlineData("strength = 3\ngloss = 9\n", 1)]
    [InlineData("strength = 0.9\n", 0)]
    [InlineData("strength = 50\n", 0)]
    [InlineData("enabled = false\n", 0)]
    [InlineData("texture = \"b.atx\"\n", 0)]
    public void Atx055StrongHighlights(string lines, int count)
    {
        var found = Lint("[specular]\n" + lines + "\n" + Frame);
        Assert.Equal(count, found.Count(d => d.Code == AtxRules.SpecularStrong));
        if (count == 1) Assert.Equal((DiagnosticSeverity.Info, AtxKeyScope.Specular), (Assert.Single(found).Severity, found[0].Scope));
    }

    [Fact]
    public void AFindingNamesItsSection()
    {
        var found = Lint("[normal]\ntexture = \"n.tga\"\nstrength = 9\n\n[glow]\ntexture = \"g.tga\"\nstrength = 9\n\n" + Frame);
        Assert.Equal([AtxKeyScope.Normal, AtxKeyScope.Glow], found.Select(d => d.Scope));
        Assert.Equal("[normal]\ntexture = \"n.tga\"\nstrength = 9\n\n[glow]\ntexture = \"g.tga\"\nstrength = 8\n\n" + Frame,
            found[1].QuickFixes.Single().Apply().Apply("[normal]\ntexture = \"n.tga\"\nstrength = 9\n\n[glow]\ntexture = \"g.tga\"\nstrength = 9\n\n" + Frame));
    }

    [Fact]
    public void AMisspeltKeyIsRenamedAndASectionThatIsNoneIsIgnored()
    {
        Assert.Contains("pulse_speed = 1", Fixed("[glow]\ntexture = \"g.tga\"\npuls_speed = 1\n\n" + Frame, AtxRules.UnknownKey), StringComparison.Ordinal);
        foreach (var scope in AtxSchema.MapScopes)
            Assert.Equal([AtxRules.BadStructure], Codes($"{AtxSchema.TableName(scope)} = 3\n\n{Frame}"));
    }

    [Theory]
    [InlineData("a23456789012345678901234567.atx", 0)]
    [InlineData("a234567890123456789012345678.atx", 1)]
    [InlineData("\u00e4\u00e4\u00e4\u00e4\u00e4\u00e4\u00e4\u00e4\u00e4\u00e4\u00e4\u00e4\u00e4\u00e4.atx", 1)]
    public void Atx027TheFilesOwnNameIsCountedWithItsExtension(string name, int count) =>
        Assert.Equal(count, AtxLinter.Analyze(AtxParser.Parse(Frame), new LintOptions { DocumentPath = name }).Count(d => d.Code == AtxRules.NameTooLong));

    [Theory]
    [InlineData("wall.atx", "wall.tga", true)]
    [InlineData("C:/x/Wall.ATX", "sub/wAll.dds", true)]
    [InlineData("wall.atx", "wall_00.tga", false)]
    [InlineData(null, "wall.tga", false)]
    public void Atx008AnImageWithTheFilesOwnName(string? path, string image, bool found)
    {
        string text = $"[header]\nalpha_mask = \"{image}\"\n\n[[frame]]\nfile = \"a.tga\"\n\n[[frame]]\nfile = \"{image}\"\n";
        var findings = AtxLinter.Analyze(AtxParser.Parse(text), new LintOptions { DocumentPath = path }).Where(d => d.Code == AtxRules.OwnName).ToList();
        Assert.Equal(found ? 2 : 0, findings.Count);
        if (!found) return;
        Assert.All(findings, d => Assert.Equal(DiagnosticSeverity.Error, d.Severity));
        Assert.Equal([(null, "alpha_mask"), (1, "file")], findings.Select(d => (d.FrameIndex, d.Key!)));
    }

    [Fact]
    public void Atx004AMaskThatIsAnAtx()
    {
        const string text = "[header]\nalpha_mask = \"M.ATX\"\n\n" + Frame;
        var finding = Assert.Single(AtxLinter.Analyze(AtxParser.Parse(text), new LintOptions { DocumentPath = "m.atx" }));
        Assert.Equal((AtxRules.NestedAtx, DiagnosticSeverity.Error, "alpha_mask"), (finding.Code, finding.Severity, finding.Key));
        // it is not looked for as well
        using var temp = WithFrame();
        Assert.Empty(Look(temp, text).Diagnostics);
    }

    [Fact]
    public void Atx024SuggestsASectionInSmallLetters()
    {
        const string wrong = "[ \"Normal\" ] # bumps\ntexture = \"n.tga\"\n\n" + Frame;
        Assert.Contains("Did you mean [normal]?", Assert.Single(AtxLinter.Analyze(AtxParser.Parse(wrong))).Message, StringComparison.Ordinal);
        Assert.Equal(wrong.Replace("Normal", "normal", StringComparison.Ordinal), Fixed(wrong, AtxRules.UnknownTopLevel));
        Assert.Equal("[[frame]]\nfile = \"b.tga\"\n\n" + Frame, Fixed("[[FRAME]]\nfile = \"b.tga\"\n\n" + Frame, AtxRules.UnknownTopLevel));

        // no rename that would not help: the section is there, or the brackets are wrong
        foreach (string text in (string[])["[glow]\ntexture = \"g.tga\"\n[Glow]\nstrength = 2\n", "[[Glow]]\ntexture = \"g.tga\"\n"])
        {
            var finding = Assert.Single(AtxLinter.Analyze(AtxParser.Parse(text + Frame)), d => d.Code == AtxRules.UnknownTopLevel);
            Assert.Contains("[glow]", finding.Message, StringComparison.Ordinal);
            Assert.Empty(finding.QuickFixes);
        }
        Assert.DoesNotContain("Did you mean", Assert.Single(AtxLinter.Analyze(AtxParser.Parse("[normals]\n" + Frame))).Message, StringComparison.Ordinal);
    }

    // ── Checking the images ──────────────────────────────────────────────────

    [Theory]
    [InlineData(3, 1)]
    [InlineData(4, 0)]
    public void Atx047ADetailTextureTooDarkToUse(byte grey, int count)
    {
        using var temp = WithFrame();
        temp.Write("m.tga", Plain(grey, grey, grey));
        var found = Look(temp, "[detail]\ntexture = \"m.tga\"\n\n" + Frame).Diagnostics;
        Assert.Equal(count, found.Count);
        Assert.All(found, d => Assert.Equal((AtxRules.DetailTextureDark, DiagnosticSeverity.Warning, AtxKeyScope.Detail), (d.Code, d.Severity, d.Scope)));
        Assert.Empty(Look(temp, "[glow]\ntexture = \"m.tga\"\n\n" + Frame).Diagnostics);
    }

    /// <summary>A 16 x 16 image of one colour.</summary>
    private static byte[] Plain(byte red = 90, byte green = 90, byte blue = 90) =>
        TinyImageWriter.Tga24(16, 16, [.. Enumerable.Repeat((byte[])[blue, green, red], 256).SelectMany(p => p)]);

    private static AssetAnalysis Look(TempFolder temp, string text, string? path = null) => AtxAssetLinter.Analyze(
        AtxParser.Parse(text), new AssetResolver(new AssetResolverOptions { DocumentFolder = temp.Path }), new LintOptions { DocumentPath = path });

    private static TempFolder WithFrame()
    {
        var temp = new TempFolder();
        temp.Write("a.tga", Plain());
        return temp;
    }

    [Theory]
    [InlineData("normal")]
    [InlineData("glow")]
    [InlineData("specular")]
    [InlineData("height")]
    public void Atx018AMissingMap(string section)
    {
        using var temp = WithFrame();
        string text = $"[{section}]\ntexture = \"m.tga\"\n\n{Frame}";
        var finding = Assert.Single(Look(temp, text).Diagnostics);
        Assert.Equal((AtxRules.MapNotFound, DiagnosticSeverity.Warning, section), (finding.Code, finding.Severity, AtxSchema.TableName(finding.Scope)));
        Assert.Contains("still loads", finding.Help, StringComparison.Ordinal);
        Assert.Contains(finding.QuickFixes, f => f is { Kind: QuickFixKind.LocateFile, Payload: "m.tga" });
        Assert.Empty(Look(temp, text.Replace("texture", "enabled = false\ntexture", StringComparison.Ordinal)).Diagnostics);

        // of any size
        temp.Write("m.tga", TinyImageWriter.Tga24(8, 4, [.. Enumerable.Repeat((byte[])[255, 128, 128], 32).SelectMany(p => p)]));
        var found = Look(temp, text);
        Assert.Empty(found.Diagnostics);
        Assert.Equal(8, Assert.Single(found.Maps).Value.Info!.Width);

        temp.Write("m.tga", [1, 2, 3]);
        Assert.Equal(AtxRules.ImageUnreadable, Assert.Single(Look(temp, text).Diagnostics).Code);
    }

    [Theory]
    [InlineData("[glow]\ntexture = \"m.tga\"\n")]
    [InlineData("[detail]\ntexture = \"m.tga\"\n")]
    public void Atx019AMapWithTheNameOfAnAnimatedTexture(string section)
    {
        using var temp = WithFrame();
        temp.Write("m.tga", Plain());
        string text = section + "\n" + Frame;
        Assert.Empty(Look(temp, text, temp.File("other.atx")).Diagnostics);
        Assert.Contains("this one", Assert.Single(Look(temp, text, temp.File("M.atx")).Diagnostics).Message, StringComparison.Ordinal);
        temp.Write("m.atx", Frame);
        var finding = Assert.Single(Look(temp, text).Diagnostics);
        Assert.Equal((AtxRules.MapIsAtx, DiagnosticSeverity.Warning), (finding.Code, finding.Severity));
        // the frames are looked for differently
        Assert.Empty(Look(temp, "[[frame]]\nfile = \"m.tga\"\n").Diagnostics);
    }

    [Fact]
    public void Atx046AnotherFileTypeOfTheSameName()
    {
        using var temp = WithFrame();
        temp.Write("m.tga", Plain());
        temp.Write("m.dds", TinyImageWriter.DdsBgra32(16, 16, new byte[16 * 16 * 4]));
        const string text = "[glow]\ntexture = \"m.tga\"\n\n" + Frame;
        var finding = Assert.Single(Look(temp, text).Diagnostics);
        Assert.Equal((AtxRules.ImageSuperseded, DiagnosticSeverity.Warning), (finding.Code, finding.Severity));
        Assert.Contains("does not load 'm.tga' but 'm.dds'", finding.Message, StringComparison.Ordinal);
        string after = Assert.Single(finding.QuickFixes).Apply().Apply(text);
        Assert.Equal(text.Replace("m.tga", "m.dds", StringComparison.Ordinal), after);
        Assert.Empty(Look(temp, after).Diagnostics);

        File.Delete(temp.File("m.tga"));
        Assert.Contains("there is no 'm.tga'", Assert.Single(Look(temp, text).Diagnostics).Message, StringComparison.Ordinal);

        var frame = Assert.Single(Look(temp, "[[frame]]\nfile = \"m.tga\"\n").Diagnostics);
        Assert.Equal((AtxRules.ImageSuperseded, 0), (frame.Code, frame.FrameIndex));
    }

    [Theory]
    [InlineData(128, 128, 255, 0)]
    [InlineData(140, 110, 220, 0)]
    [InlineData(128, 128, 0, 1)] // two channels only
    [InlineData(90, 90, 90, 1)]
    [InlineData(200, 128, 255, 1)]
    public void Atx056AnImageThatIsNoUsualNormalMap(byte red, byte green, byte blue, int count)
    {
        using var temp = WithFrame();
        temp.Write("m.tga", Plain(red, green, blue));
        var found = Look(temp, "[normal]\ntexture = \"m.tga\"\n\n" + Frame).Diagnostics;
        Assert.Equal(count, found.Count);
        Assert.All(found, d => Assert.Equal((AtxRules.NormalMapUnusual, DiagnosticSeverity.Info), (d.Code, d.Severity)));
        Assert.Empty(Look(temp, "[height]\ntexture = \"m.tga\"\n\n" + Frame).Diagnostics);
    }

    [Fact]
    public void AnExactNameIsLookedForWithoutItsSiblings()
    {
        using var temp = new TempFolder();
        temp.Write("m.dds", TinyImageWriter.DdsBgra32(4, 4, new byte[4 * 4 * 4]));
        temp.Write("packed.vpp", VppWriter.Build([("n.tga", Plain())]));
        var resolver = new AssetResolver(new AssetResolverOptions { DocumentFolder = temp.Path, SearchFolders = [temp.Path] });
        Assert.NotNull(resolver.Resolve("m.tga"));
        Assert.Null(resolver.ResolveExact("m.tga"));
        Assert.Equal("m.dds", resolver.ResolveExact("M.DDS")!.ResolvedName, ignoreCase: true);
        Assert.Equal(resolver.Resolve("n.tga") is null, resolver.ResolveExact("n.tga") is null);
    }

    // ── The pulse ────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(0.25, 1, 0.5)]
    [InlineData(0.5, 1, 1)]
    [InlineData(0.75, 1, 0.5)]
    [InlineData(1, 1, 0)]
    [InlineData(1, 0.5, 1)]
    [InlineData(7.125, 2, 0.5)]
    [InlineData(3, 0, 0)]
    public void ThePulseStartsAtItsColourAndIsBackAfterACycle(double seconds, double speed, double share) =>
        Assert.Equal(share, SurfacePixels.PulseShare(seconds, speed), 9);

    [Fact]
    public void TheGlowGoesBetweenItsTwoColours()
    {
        var glow = Model("[glow]\ntexture = \"g.tga\"\nstrength = 2\ncolor = \"FF0000\"\npulse_speed = 1\npulse_color = \"0000FF\"\n\n" + Frame).Glow;
        Assert.Equal((2.0, 0.0, 0.0), SurfacePixels.GlowTint(glow, 0));
        Assert.Equal((0.0, 0.0, 2.0), SurfacePixels.GlowTint(glow, 0.5));
        Assert.Equal((1.0, 0.0, 1.0), SurfacePixels.GlowTint(glow, 0.25));
        var steady = Model("[glow]\ntexture = \"g.tga\"\n\n" + Frame).Glow;
        Assert.Equal((1.0, 1.0, 1.0), SurfacePixels.GlowTint(steady, 12.3));
    }
}
