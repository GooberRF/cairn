using Cairn.Atx.Editing;
using Cairn.Atx.Linting;
using Cairn.Atx.Model;
using Cairn.Atx.Parsing;
using Cairn.Atx.Playback;
using Cairn.Atx.Schema;
using Cairn.Atx.Text;
using Cairn.Atx.Workspace;

namespace Cairn.Atx.Tests;

/// <summary>The Random mode, random_start and the [render] and [detail] sections: reading and checking.</summary>
public class RenderSettingsTests
{
    private const string Frames = "[[frame]]\nfile = \"a.tga\"\n\n[[frame]]\nfile = \"b.tga\"\n";

    private static AtxModel Model(string text)
    {
        var parse = AtxParser.Parse(text);
        Assert.False(parse.HasSyntaxErrors, string.Join("; ", parse.Diagnostics.Select(d => d.Message)));
        return parse.Model!;
    }

    private static AtxRender Render(string lines) => Model("[render]\n" + lines + "\n" + Frames).Render;

    private static AtxDetail Detail(string lines) => Model("[detail]\n" + lines + "\n" + Frames).Detail;

    private static IReadOnlyList<Diagnostic> Lint(string text) => AtxLinter.Analyze(AtxParser.Parse(text));

    private static string[] Codes(string text) => [.. Lint(text).Select(d => d.Code)];

    /// <summary>Lints, applies the one fix of the finding and returns the text; the finding has to be gone.</summary>
    private static string Fixed(string text, string code)
    {
        var finding = Assert.Single(Lint(text), d => d.Code == code);
        string result = Assert.Single(finding.QuickFixes).Apply().Apply(text);
        Assert.DoesNotContain(code, Codes(result));
        Assert.DoesNotContain(Lint(result), d => d.Severity == DiagnosticSeverity.Error);
        return result;
    }

    // ── Schema ───────────────────────────────────────────────────────────────

    [Fact]
    public void EveryKeyHasItsTextsAndEveryNewOneItsVersion()
    {
        Assert.All(AtxSchema.Keys, k => Assert.False(
            string.IsNullOrWhiteSpace(k.Label) || string.IsNullOrWhiteSpace(k.Summary) || string.IsNullOrWhiteSpace(k.Details), k.Name));
        Assert.All(AtxSchema.RenderKeys, k => Assert.Equal("1.6.0", k.AlpineSince));
        Assert.All(AtxSchema.DetailKeys, k => Assert.Equal("1.5.0", k.AlpineSince));
        Assert.Equal("1.6.0", AtxSchema.FindKey(AtxKeyScope.Header, "random_start")!.AlpineSince);
        Assert.Equal("1.6.0", AtxSchema.AnimationModes.Single(m => m.Mode == AtxAnimationMode.Random).AlpineSince);
        Assert.Equal(5, AtxSchema.AnimationModes.Count);
        Assert.Equal(["wrap_u", "wrap_v", "filter", "scroll_u", "scroll_v", "self_illumination", "alpha_test", "color"], AtxSchema.RenderKeys.Select(k => k.Name));
        Assert.Equal(["texture", "scale", "strength", "enabled"], AtxSchema.DetailKeys.Select(k => k.Name));
        Assert.Equal(Enum.GetValues<AtxWrapMode>().Length, AtxSchema.WrapOptions.Count);
        Assert.Equal(Enum.GetValues<AtxFilterMode>().Length, AtxSchema.FilterOptions.Count);
    }

    [Fact]
    public void ModelAndSchemaAgreeOnTheDefaults()
    {
        var none = Model(Frames);
        Assert.False(none.Render.IsPresent || none.Detail.IsPresent || none.Header.EffectiveRandomStart || none.Render.Scrolls);
        var render = none.Render;
        (string, AtxValue)[] values =
        [
            ("wrap_u", AtxValue.String(AtxSchema.WrapToken(render.EffectiveWrapU))), ("wrap_v", AtxValue.String(AtxSchema.WrapToken(render.EffectiveWrapV))),
            ("filter", AtxValue.String(AtxSchema.FilterToken(render.EffectiveFilter))),
            ("scroll_u", AtxValue.Real(render.EffectiveScrollU)), ("scroll_v", AtxValue.Real(render.EffectiveScrollV)),
            ("self_illumination", AtxValue.Real(render.EffectiveSelfIllumination)), ("alpha_test", AtxValue.Real(render.EffectiveAlphaTest)),
        ];
        Assert.All(values, v => Assert.True(AtxSchema.IsDefault(AtxKeyScope.Render, v.Item1, v.Item2), v.Item1));
        Assert.True(AtxSchema.IsDefault(AtxKeyScope.Detail, "scale", AtxValue.Real(none.Detail.EffectiveScale)));
        Assert.True(AtxSchema.IsDefault(AtxKeyScope.Detail, "strength", AtxValue.Real(none.Detail.EffectiveStrength)));
        Assert.True(AtxSchema.IsDefault(AtxKeyScope.Detail, "enabled", AtxValue.Boolean(none.Detail.EffectiveEnabled)));
        // a whole number is the same with and without a point
        Assert.True(AtxSchema.IsDefault(AtxKeyScope.Detail, "scale", AtxValue.Integer(8)));
        Assert.False(AtxSchema.IsDefault(AtxKeyScope.Detail, "texture", AtxValue.String("")));
    }

    [Fact]
    public void TheCommentedTemplateNamesEveryMode()
    {
        string text = NewFileTemplates.Commented();
        Assert.All(AtxSchema.AnimationModes, m => Assert.Contains($"# {(int)m.Mode} = {m.Label}", text, StringComparison.Ordinal));
    }

    // ── Reading ──────────────────────────────────────────────────────────────

    [Fact]
    public void EverySettingIsReadWithItsPlace()
    {
        const string text = "[header]\nanimation_mode = 4\nrandom_start = true\n\n[render]\nwrap_u = \"Clamp\"\nwrap_v = \"MIRROR\"\nfilter = \"nearest\"\n"
            + "scroll_u = 0.25\nscroll_v = -2\nself_illumination = 1\nalpha_test = 0.5\n\n[detail]\ntexture = \"noise.tga\"\nscale = 4\nstrength = 0.5\nenabled = true\n\n" + Frames;
        var model = Model(text);
        Assert.Equal((AtxAnimationMode.Random, true), (model.Header.EffectiveAnimationMode, model.Header.EffectiveRandomStart));
        var render = model.Render;
        Assert.Equal((AtxWrapMode.Clamp, AtxWrapMode.Mirror, AtxFilterMode.Nearest), (render.EffectiveWrapU, render.EffectiveWrapV, render.EffectiveFilter));
        Assert.Equal((0.25, -2.0, 1.0, 0.5), (render.EffectiveScrollU, render.EffectiveScrollV, render.EffectiveSelfIllumination, render.EffectiveAlphaTest));
        Assert.Equal("0.25", render.ScrollU!.ValueSpan.GetText(text));
        Assert.Equal("[render]", render.TableHeaderSpan!.Value.GetText(text).Trim());
        Assert.Equal(("noise.tga", 4.0, 0.5, true), (model.Detail.EffectiveTexture, model.Detail.EffectiveScale, model.Detail.EffectiveStrength, model.Detail.EffectiveEnabled));
        Assert.Equal("clamp across, mirror down, nearest filter, scroll 0.25 across, scroll -2 down, self-illumination 1, alpha cutoff 0.5", render.Describe());
        Assert.Equal("noise.tga, scale 4, strength 0.5", model.Detail.Describe());
        Assert.Equal(["ATX050", "ATX039"], Codes(text).Order(StringComparer.Ordinal).Reverse());
    }

    [Theory]
    [InlineData("scroll_u = 100.5", 100)]
    [InlineData("scroll_u = -1000", -100)]
    [InlineData("scroll_u = 1e300", 100)]
    [InlineData("scroll_u = nan", 0)]
    [InlineData("scroll_u = inf", 0)]
    [InlineData("scroll_u = -inf", 0)]
    [InlineData("scroll_u = \"3\"", 0)]
    [InlineData("scroll_u = true", 0)]
    [InlineData("scroll_u = 9007199254740992", 100)]
    [InlineData("scroll_u = 9007199254740993", 0)]
    [InlineData("scroll_u = 1_0", 10)]
    public void NumbersAreBroughtIntoRangeOrIgnored(string line, double expected) =>
        Assert.Equal(expected, Render(line).EffectiveScrollU);

    [Fact]
    public void EachRangeHasItsOwnLimits()
    {
        var high = Render("self_illumination = 2\nalpha_test = 9");
        Assert.Equal((1.0, 1.0), (high.EffectiveSelfIllumination, high.EffectiveAlphaTest));
        var low = Render("self_illumination = -1\nalpha_test = -0.1");
        Assert.Equal((0.0, 0.0), (low.EffectiveSelfIllumination, low.EffectiveAlphaTest));
        Assert.Equal((0.01, 0.0), (Detail("scale = 0\nstrength = -1").EffectiveScale, Detail("scale = 0\nstrength = -1").EffectiveStrength));
        Assert.Equal((1024.0, 8.0), (Detail("scale = 5000\nstrength = 9").EffectiveScale, Detail("scale = 5000\nstrength = 9").EffectiveStrength));
    }

    [Theory]
    [InlineData("texture = \"noise.tga\"", "noise.tga", false)]
    [InlineData("scale = 4", null, true)]
    [InlineData("texture = \"\"", null, true)]
    [InlineData("texture = \"Other.ATX\"", null, true)]
    [InlineData("texture = \"a234567890123456789012345678901.tga\"", null, true)]
    [InlineData("texture = \"a23456789012345678901234567.tga\"", "a23456789012345678901234567.tga", false)]
    // 16 letters of two bytes each
    [InlineData("texture = \"\u00e4\u00e4\u00e4\u00e4\u00e4\u00e4\u00e4\u00e4\u00e4\u00e4\u00e4\u00e4\u00e4\u00e4.tga\"", null, true)]
    [InlineData("enabled = false", null, false)]
    [InlineData("texture = \"noise.tga\"\nenabled = false", null, false)]
    public void ADetailSectionWithoutAUsableTextureIsLeftOut(string lines, string? texture, bool dropped)
    {
        var detail = Detail(lines);
        Assert.Equal((texture, dropped), (detail.EffectiveTexture, detail.IsDropped));
        Assert.Equal(dropped ? 1 : 0, Codes("[detail]\n" + lines + "\n" + Frames).Count(c => c == AtxRules.DetailTextureUnusable));
    }

    [Theory]
    [InlineData("render = { wrap_u = \"clamp\", scroll_v = 1 }\n")]
    [InlineData("render.wrap_u = \"clamp\"\nrender.scroll_v = 1\n")]
    public void TheOtherFormsOfASectionAreReadAndCanBeConverted(string lines)
    {
        string text = lines + "\n" + Frames;
        var parse = AtxParser.Parse(text);
        Assert.False(parse.IsCanonical);
        Assert.Equal((AtxWrapMode.Clamp, 1.0), (parse.Model!.Render.EffectiveWrapU, parse.Model.Render.EffectiveScrollV));

        string standard = new AtxEditor(text, parse).Normalize().Apply(text);
        Assert.Equal("[render]\nwrap_u = \"clamp\"\nscroll_v = 1\n\n" + Frames, standard);
        Assert.True(AtxParser.Parse(standard).IsCanonical);
    }

    [Fact]
    public void ASectionThatIsNoSectionIsIgnored()
    {
        foreach (string name in (string[])["render", "detail"])
        {
            string text = $"{name} = 3\n\n{Frames}";
            var finding = Assert.Single(Lint(text));
            Assert.Equal((AtxRules.BadStructure, DiagnosticSeverity.Warning), (finding.Code, finding.Severity));
            Assert.Equal(2, Model(text).Frames.Count);
        }
    }

    // ── Checking ─────────────────────────────────────────────────────────────

    [Fact]
    public void TheNewSettingsAreNotReportedAsUnknown()
    {
        const string text = "[header]\nanimation_mode = 4\nrandom_start = true\n\n[render]\nwrap_u = \"mirror\"\nscroll_u = 0.5\n\n[detail]\ntexture = \"noise.tga\"\nscale = 4\n\n" + Frames;
        Assert.Empty(Lint(text));
    }

    [Theory]
    [InlineData("[render]\nwrapu = \"clamp\"\n", "wrap_u")]
    [InlineData("[detail]\nenabled = false\ntexure = \"n.tga\"\n", "texture")]
    [InlineData("[header]\nrandom_strt = true\n", "random_start")]
    public void AMisspeltKeyIsRenamed(string head, string meant)
    {
        var finding = Assert.Single(Lint(head + "\n" + Frames), d => d.Code == AtxRules.UnknownKey);
        Assert.Contains($"Did you mean '{meant}'?", finding.Message, StringComparison.Ordinal);
        Assert.Contains($"{meant} = ", Fixed(head + "\n" + Frames, AtxRules.UnknownKey), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("[header]\nwrap_u = \"clamp\"\n", "[render]")]
    [InlineData("[render]\nrandom_start = true\n", "[header]")]
    [InlineData("[render]\nstrength = 1\n", "[normal], [glow], [specular] or [detail]")]
    [InlineData("[render]\ngloss = 20\n", "[specular]")]
    [InlineData("[header]\nscale = 2\n", "[height] or [detail]")]
    public void AKeyOfAnotherSectionIsNamedAsSuch(string head, string home)
    {
        var finding = Assert.Single(Lint(head + "\n" + Frames), d => d.Code == AtxRules.UnknownKey);
        Assert.Contains($"It belongs in {home}.", finding.Message, StringComparison.Ordinal);
        Assert.Empty(finding.QuickFixes);
    }

    [Theory]
    [InlineData("scroll_u = 101", "scroll_u = 100")]
    [InlineData("scroll_v = -200.5", "scroll_v = -100")]
    [InlineData("self_illumination = 5", "self_illumination = 1")]
    public void Atx040ANumberOutOfRangeIsSetToTheLimit(string line, string after)
    {
        string text = "[render]\n" + line + "\n\n" + Frames;
        Assert.Equal(DiagnosticSeverity.Warning, Lint(text).Single(d => d.Code == AtxRules.NumberOutOfRange).Severity);
        Assert.Equal("[render]\n" + after + "\n\n" + Frames, Fixed(text, AtxRules.NumberOutOfRange));
        Assert.DoesNotContain(AtxRules.NumberOutOfRange, Codes("[render]\n" + after + "\n\n" + Frames));
    }

    [Fact]
    public void Atx040ALimitThatIsTheDefaultRemovesTheKey() =>
        Assert.Equal(Frames, Fixed("[render]\nalpha_test = -1\n\n" + Frames, AtxRules.NumberOutOfRange));

    [Theory]
    [InlineData("nan")]
    [InlineData("inf")]
    [InlineData("-inf")]
    [InlineData("9007199254740993")]
    public void Atx041AValueThatIsNoUsableNumberIsRemoved(string value)
    {
        string text = "[render]\nscroll_u = " + value + "\nscroll_v = 1\n\n" + Frames;
        Assert.Equal(["ATX041"], Codes(text));
        Assert.Equal("[render]\nscroll_v = 1\n\n" + Frames, Fixed(text, AtxRules.UnusableNumber));
    }

    [Theory]
    [InlineData("wrap_u = \"clmp\"", "wrap_u = \"clamp\"")]
    [InlineData("wrap_v = \"miror\"", "wrap_v = \"mirror\"")]
    [InlineData("filter = \"nearst\"", "filter = \"nearest\"")]
    public void Atx042AnUnknownTextIsReplaced(string line, string after)
    {
        string text = "[render]\n" + line + "\n\n" + Frames;
        Assert.Equal("[render]\n" + after + "\n\n" + Frames, Fixed(text, AtxRules.UnknownOption));
    }

    [Fact]
    public void Atx042SaysWhatTheGameUsesInstead()
    {
        var finding = Assert.Single(Lint("[render]\nwrap_u = \"tiled in both ways\"\nfilter = \"\"\n\n" + Frames), d => d.Key == "wrap_u");
        Assert.Contains("uses \"repeat\" instead", finding.Message, StringComparison.Ordinal);
        Assert.Contains("repeat, clamp, mirror", finding.Help, StringComparison.Ordinal);
        Assert.Contains(AtxRules.UnknownOption, Codes("[render]\nfilter = \"\"\n\n" + Frames));
        Assert.Empty(Lint("[render]\nwrap_u = \"CLAMP\"\nfilter = \"Nearest\"\n\n" + Frames));
    }

    [Theory]
    [InlineData("[render]\nscroll_u = \"0.5\"\n", "scroll_u = 0.5")]
    [InlineData("[detail]\ntexture = \"n.tga\"\nscale = \"2\"\n", "scale = 2")]
    [InlineData("[header]\nrandom_start = 1\n", "random_start = true")]
    public void Atx020AValueOfTheWrongTypeIsRewritten(string head, string after) =>
        Assert.Contains(after + "\n", Fixed(head + "\n" + Frames, AtxRules.WrongType), StringComparison.Ordinal);

    [Theory]
    [InlineData("[render]\nwrap_u = 3\n")]
    [InlineData("[render]\nscroll_u = true\n")]
    [InlineData("[render]\nscroll_u = \"fast\"\n")]
    [InlineData("[detail]\ntexture = \"n.tga\"\nenabled = \"yes\"\n")]
    public void Atx020WithNothingSureToWriteHasNoFix(string head)
    {
        var finding = Assert.Single(Lint(head + "\n" + Frames));
        Assert.Equal(AtxRules.WrongType, finding.Code);
        Assert.Empty(finding.QuickFixes);
    }

    [Fact]
    public void AWholeNumberIsAsGoodAsOneWithAPoint() =>
        Assert.Empty(Lint("[render]\nscroll_u = 1\nself_illumination = 1.0\n\n" + Frames));

    [Fact]
    public void ADetailTextureNameIsCheckedLikeAnyImageName()
    {
        const string text = "[detail]\ntexture = \"textures/noise.tga\"\n\n" + Frames;
        Assert.Equal([AtxRules.PathSeparator], Codes(text));
        Assert.Contains("texture = \"noise.tga\"", Fixed(text, AtxRules.PathSeparator), StringComparison.Ordinal);
        Assert.Equal([AtxRules.UnsupportedExtension], Codes("[detail]\ntexture = \"noise.txt\"\n\n" + Frames));
        // nothing about the name of a texture that is turned off
        Assert.Empty(Lint("[detail]\ntexture = \"textures/noise.txt\"\nenabled = false\n\n" + Frames));
    }

    [Theory]
    [InlineData("[render]\nwrap_u = \"clamp\"\nscroll_u = 1\n", 1)]
    [InlineData("[render]\nwrap_v = \"clamp\"\nscroll_v = -1\n", 1)]
    [InlineData("[render]\nwrap_u = \"clamp\"\nscroll_v = 1\n", 0)]
    [InlineData("[render]\nwrap_u = \"mirror\"\nscroll_u = 1\n", 0)]
    [InlineData("[render]\nwrap_u = \"clamp\"\n", 0)]
    public void Atx050ClampOnTheAxisThatScrolls(string head, int count)
    {
        var found = Lint(head + "\n" + Frames).Where(d => d.Code == AtxRules.ClampWithScroll).ToList();
        Assert.Equal(count, found.Count);
        Assert.All(found, d => Assert.Equal(DiagnosticSeverity.Info, d.Severity));
    }

    [Theory]
    [InlineData("[render]\nscroll_u = 1\n[detail]\ntexture = \"n.tga\"\nscale = 2.5\n", 1)]
    [InlineData("[render]\nscroll_u = 1\n[detail]\ntexture = \"n.tga\"\nscale = 2\n", 0)]
    [InlineData("[render]\nwrap_u = \"mirror\"\n[detail]\ntexture = \"n.tga\"\nscale = 2.5\n", 0)]
    public void Atx052AFractionalDetailScaleOnAScrollingTexture(string head, int count) =>
        Assert.Equal(count, Codes(head + "\n" + Frames).Count(c => c == AtxRules.DetailScaleWithScroll));

    [Fact]
    public void Atx038ARandomStartThatDoesNothing()
    {
        const string once = "[header]\nanimation_mode = 3\nrandom_start = true\n\n" + Frames;
        Assert.Contains("Play Once", Lint(once).Single(d => d.Code == AtxRules.RandomStartNoEffect).Message, StringComparison.Ordinal);
        Assert.Equal("[header]\nanimation_mode = 3\n\n" + Frames, Fixed(once, AtxRules.RandomStartNoEffect));
        Assert.Equal([AtxRules.RandomStartNoEffect], Codes("[header]\nrandom_start = true\n\n[[frame]]\nfile = \"a.tga\"\n"));
        foreach (int mode in (int[])[0, 1, 2, 4])
            Assert.Empty(Lint($"[header]\nanimation_mode = {mode}\nrandom_start = true\n\n{Frames}"));
    }

    [Fact]
    public void AStaticTextureWithARandomStartHoldsWhatItGot()
    {
        var finding = Assert.Single(Lint("[header]\nrandom_start = true\ninitially_on = false\n\n" + Frames), d => d.Code == AtxRules.InitiallyOnWithStatic);
        Assert.Contains("random_start picks the frame", finding.Help, StringComparison.Ordinal);
    }

    [Fact]
    public void Atx031RandomWithOneFrame() =>
        Assert.Equal([AtxRules.SingleFrameAnimated], Codes("[header]\nanimation_mode = 4\n\n[[frame]]\nfile = \"a.tga\"\n"));

    [Fact]
    public void Atx022OnlyAModeAboveFourIsOutOfRange()
    {
        Assert.Empty(Lint("[header]\nanimation_mode = 4\n\n" + Frames));
        var finding = Assert.Single(Lint("[header]\nanimation_mode = 5\n\n" + Frames));
        Assert.Equal(AtxRules.AnimationModeOutOfRange, finding.Code);
        Assert.Contains("4 for Random", finding.Help, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("[header]\nrandom_start = false\n", "[header]\n\n" + Frames)]
    [InlineData("[render]\nwrap_u = \"Repeat\"\n", Frames)]
    [InlineData("[render]\nfilter = \"default\"\nscroll_u = 1\n", "[render]\nscroll_u = 1\n\n" + Frames)]
    [InlineData("[render]\nscroll_v = 0.0\n", Frames)]
    [InlineData("[detail]\ntexture = \"n.tga\"\nscale = 8\n", "[detail]\ntexture = \"n.tga\"\n\n" + Frames)]
    [InlineData("[detail]\ntexture = \"n.tga\"\nenabled = true\n", "[detail]\ntexture = \"n.tga\"\n\n" + Frames)]
    public void Atx039AKeyAtItsDefaultIsRemoved(string head, string after)
    {
        string text = head + "\n" + Frames;
        Assert.Equal(DiagnosticSeverity.Info, Assert.Single(Lint(text)).Severity);
        Assert.Equal(after, Fixed(text, AtxRules.RedundantDefault));
    }

    [Fact]
    public void TheOlderKeysAtTheirDefaultsAreLeftInPeace() =>
        Assert.Empty(Lint("[header]\nframe_time = 100\nanimation_mode = 2\ninitially_on = true\n\n" + Frames));

    [Theory]
    [InlineData("[header]\nalpha_mask = \"NAME\"\n\n" + Frames)]
    [InlineData("[[frame]]\nfile = \"NAME\"\n")]
    public void Atx027ANameTheTextureNeedsAndTheGameRefusesIsAnError(string form)
    {
        string Text(string name) => form.Replace("NAME", name, StringComparison.Ordinal);
        Assert.DoesNotContain(AtxRules.NameTooLong, Codes(Text("a23456789012345678901234567.tga")));
        var finding = Assert.Single(Lint(Text("a234567890123456789012345678.tga")), d => d.Code == AtxRules.NameTooLong);
        Assert.Equal(DiagnosticSeverity.Error, finding.Severity);
        // the game counts bytes, and the folder too
        Assert.Contains(AtxRules.NameTooLong, Codes(Text(new string('\u00e4', 14) + ".tga")));
        Assert.Contains(AtxRules.NameTooLong, Codes(Text("a_folder_name/another_one/name.tga")));
    }

    // ── Playing ──────────────────────────────────────────────────────────────

    private static AtxPlayback Play(AtxAnimationMode mode, int frames, bool randomStart, int seed, bool on = true) =>
        new(new PlaybackSpec(mode, on, 100, new int?[frames]) { RandomStart = randomStart }, new Random(seed));

    [Fact]
    public void RandomNeverShowsAFrameTwiceInARowAndReachesAll()
    {
        var playback = Play(AtxAnimationMode.Random, 5, false, 7);
        Assert.Equal((0, true), (playback.CurrentFrame, playback.Playing));
        var times = new int[5];
        for (int i = 0; i < 2000; i++)
        {
            int before = playback.CurrentFrame;
            Assert.True(playback.Advance(0.1001));
            Assert.NotEqual(before, playback.CurrentFrame);
            times[playback.CurrentFrame]++;
        }
        Assert.All(times, t => Assert.InRange(t, 250, 550));
    }

    [Fact]
    public void RandomWithTwoFramesSwapsAndWithOneStays()
    {
        var two = Play(AtxAnimationMode.Random, 2, false, 1);
        Assert.True(two.Advance(0.1001));
        Assert.Equal(1, two.CurrentFrame);
        Assert.True(two.Advance(0.1001));
        Assert.Equal(0, two.CurrentFrame);
        var one = Play(AtxAnimationMode.Random, 1, true, 1);
        Assert.False(one.Advance(5));
        Assert.Equal(0, one.CurrentFrame);
    }

    [Fact]
    public void TheSameSeedPlaysTheSame()
    {
        AtxPlayback a = Play(AtxAnimationMode.Random, 9, true, 42), b = Play(AtxAnimationMode.Random, 9, true, 42);
        for (int i = 0; i < 50; i++)
        {
            Assert.Equal(a.CurrentFrame, b.CurrentFrame);
            a.Advance(0.1);
            b.Advance(0.1);
        }
    }

    [Theory]
    [InlineData(AtxAnimationMode.Static, true)]
    [InlineData(AtxAnimationMode.PingPong, true)]
    [InlineData(AtxAnimationMode.Loop, true)]
    [InlineData(AtxAnimationMode.Random, true)]
    [InlineData(AtxAnimationMode.PlayOnce, false)]
    public void ARandomStartReachesEveryFrameExceptInPlayOnce(AtxAnimationMode mode, bool random)
    {
        var playback = Play(mode, 4, true, 3);
        Assert.Equal(random, playback.Spec.StartsAtRandom);
        var starts = new HashSet<int>();
        for (int i = 0; i < 200; i++)
        {
            playback.Reset();
            starts.Add(playback.CurrentFrame);
            Assert.Equal(playback.CurrentFrame == 3 ? -1 : 1, playback.Direction);
        }
        Assert.Equal(random ? 4 : 1, starts.Count);
    }

    [Fact]
    public void AStaticOrStoppedTextureHoldsItsRandomFrame()
    {
        foreach (var playback in (AtxPlayback[])[Play(AtxAnimationMode.Static, 9, true, 5), Play(AtxAnimationMode.Loop, 9, true, 5, on: false)])
        {
            int start = playback.CurrentFrame;
            Assert.NotEqual(0, start);
            Assert.False(playback.Advance(10));
            Assert.Equal(start, playback.CurrentFrame);
        }
    }

    [Fact]
    public void PingPongFromTheLastFrameGoesBack()
    {
        var playback = Play(AtxAnimationMode.PingPong, 3, true, 0);
        for (int i = 0; i < 100 && playback.CurrentFrame != 2; i++) playback.Reset();
        Assert.Equal(2, playback.CurrentFrame);
        Assert.True(playback.Advance(0.1001));
        Assert.Equal(1, playback.CurrentFrame);
    }

    [Fact]
    public void RandomHasAStripOfAllFramesButNoCycle()
    {
        var model = Model("[header]\nanimation_mode = 4\nframe_time = 100\n\n[[frame]]\nfile = \"a.tga\"\n\n[[frame]]\nfile = \"b.tga\"\nframe_time = 300\n\n[[frame]]\nfile = \"c.tga\"\n");
        Assert.Equal(500, AtxPlayback.CycleDurationMs(model));
        Assert.False(AtxPlayback.HasCycle(AtxAnimationMode.Random));
        Assert.False(AtxPlayback.HasCycle(AtxAnimationMode.Static));
        Assert.True(AtxPlayback.HasCycle(AtxAnimationMode.PlayOnce));
        var playback = new AtxPlayback(PlaybackSpec.FromModel(model));
        Assert.Equal([0, 1, 2], playback.TimelineFrames);
        Assert.Equal(0.5, playback.TotalLoopDurationSeconds, 6);
        playback.Seek(0.2);
        Assert.Equal(1, playback.CurrentFrame);
        playback.Seek(0.45);
        Assert.Equal(2, playback.CurrentFrame);
    }
}
