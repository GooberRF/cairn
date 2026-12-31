using Cairn.Assets;
using Cairn.Atx.Editing;
using Cairn.Atx.Linting;
using Cairn.Atx.Parsing;
using Cairn.Atx.SampleGen;
using Cairn.Atx.Schema;
using Cairn.Formats.Imaging;

namespace Cairn.Atx.Tests;

/// <summary>Writing [render], [detail] and random_start, what survives it, and the rules that look at images.</summary>
public class RenderSettingsEditTests
{
    private const string Frames = "[[frame]]\nfile = \"a.tga\"\n\n[[frame]]\nfile = \"b.tga\"\n";
    private const string Header = "[header]\nframe_time = 80\n\n";

    private static string Set(string text, AtxKeyScope scope, string key, AtxValue value) =>
        AtxEditor.Create(text).SetTableValue(scope, key, value).Apply(text);

    private static string Remove(string text, AtxKeyScope scope, string key) =>
        AtxEditor.Create(text).RemoveTableKey(scope, key).Apply(text);

    // ── Creating and removing sections ───────────────────────────────────────

    [Fact]
    public void TheFirstKeyCreatesItsSectionBetweenHeaderAndFrames()
    {
        string text = Set(Header + Frames, AtxKeyScope.Render, "scroll_u", AtxValue.Real(0.5));
        Assert.Equal(Header + "[render]\nscroll_u = 0.5\n\n" + Frames, text);
        text = Set(text, AtxKeyScope.Detail, "texture", AtxValue.String("n.tga"));
        Assert.Equal(Header + "[render]\nscroll_u = 0.5\n\n[detail]\ntexture = \"n.tga\"\n\n" + Frames, text);
    }

    [Fact]
    public void RenderGoesAboveADetailThatIsThere()
    {
        const string detail = "[detail]\ntexture = \"n.tga\"\n\n";
        Assert.Equal(Header + "[render]\nwrap_u = \"clamp\"\n\n" + detail + Frames,
            Set(Header + detail + Frames, AtxKeyScope.Render, "wrap_u", AtxValue.String("clamp")));
        Assert.Equal("[render]\nwrap_u = \"clamp\"\n\n" + detail + Frames,
            Set(detail + Frames, AtxKeyScope.Render, "wrap_u", AtxValue.String("clamp")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("# a note\n\n")]
    [InlineData("[header]\nframe_time = 80")]
    [InlineData("[header]\nframe_time = 80\n")]
    [InlineData("frame = [{ file = \"a.tga\" }]\n")]
    [InlineData("mine = 1\n\n[[frame]]\nfile = \"a.tga\"\n")]
    [InlineData("[[frame]]\nfile = \"a.tga\"")]
    [InlineData("\uFEFF[[frame]]\nfile = \"a.tga\"\n")]
    public void ASectionCanBeAddedToAnyFileAndTakenOutAgain(string text)
    {
        foreach (var (scope, key, value) in ((AtxKeyScope, string, AtxValue)[])[
            (AtxKeyScope.Render, "scroll_u", AtxValue.Real(2)), (AtxKeyScope.Detail, "texture", AtxValue.String("n.tga")),
            (AtxKeyScope.Header, "random_start", AtxValue.Boolean(true))])
        {
            string with = Set(text, scope, key, value);
            var (before, after) = (AtxParser.Parse(text), AtxParser.Parse(with));
            Assert.False(after.HasSyntaxErrors, with);
            Assert.Equal(before.Model!.Frames.Select(f => f.EffectiveFile), after.Model!.Frames.Select(f => f.EffectiveFile));
            Assert.Equal(before.Model.UnknownTopLevel.Select(u => u.Name), after.Model.UnknownTopLevel.Select(u => u.Name));
            Assert.Equal(before.Model.Header.EffectiveFrameTimeMs, after.Model.Header.EffectiveFrameTimeMs);
            Assert.True(after.SyntaxMap.TableKeys(scope).ContainsKey(key), with);
            Assert.False(AtxParser.Parse(Remove(with, scope, key)).SyntaxMap.TableKeys(scope).ContainsKey(key));
        }
    }

    [Fact]
    public void TheLastKeyTakesTheSectionWithIt()
    {
        const string both = Header + "[render]\nscroll_u = 0.5\nfilter = \"nearest\"\n\n" + Frames;
        string one = Remove(both, AtxKeyScope.Render, "filter");
        Assert.Equal(Header + "[render]\nscroll_u = 0.5\n\n" + Frames, one);
        Assert.Equal(Header + Frames, Remove(one, AtxKeyScope.Render, "scroll_u"));
        Assert.Equal(Header + Frames, Set(one, AtxKeyScope.Render, "scroll_u", AtxValue.Real(0)));
        // [header] stays, as it always has
        Assert.Equal("[header]\n\n" + Frames, Remove(Header + Frames, AtxKeyScope.Header, "frame_time"));
    }

    [Theory]
    [InlineData("# why\n[render]\nscroll_u = 1\n\n", "# why\n[render]\n\n")]
    [InlineData("[render]  # why\nscroll_u = 1\n\n", "[render]  # why\n\n")]
    [InlineData("[render]\nscroll_u = 1\n# later\n\n", "[render]\n# later\n\n")]
    [InlineData("[render]\nscroll_u = 1\nmine = 2\n\n", "[render]\nmine = 2\n\n")]
    public void ASectionWithAnythingElseInItStays(string section, string after)
    {
        Assert.Equal(Header + after + Frames, Remove(Header + section + Frames, AtxKeyScope.Render, "scroll_u"));
    }

    [Fact]
    public void KeysGoInTheFormatsOrderWhateverOrderTheyAreSetIn()
    {
        string text = Header + Frames;
        foreach (var key in AtxSchema.Keys.Where(k => k.LeftOutAtDefault).Reverse())
        {
            text = Set(text, key.Scope, key.Name, key.Kind == AtxValueKind.String && key.Options is null ? AtxValue.String("n.tga") : Other(key, 0.5));
        }
        Assert.Equal("[header]\nframe_time = 80\nrandom_start = true\n\n[render]\nwrap_u = \"mirror\"\nwrap_v = \"mirror\"\nfilter = \"nearest\"\nscroll_u = 0.5\nscroll_v = 0.5\n"
            + "self_illumination = 0.5\nalpha_test = 0.5\ncolor = \"C0FFEE\"\n\n"
            + "[normal]\ntexture = \"n.tga\"\nstrength = 0.5\nenabled = false\n\n"
            + "[glow]\ntexture = \"n.tga\"\nstrength = 0.5\ncolor = \"C0FFEE\"\npulse_speed = 0.5\npulse_color = \"C0FFEE\"\nenabled = false\n\n"
            + "[specular]\ntexture = \"n.tga\"\nstrength = 0.5\ngloss = 0.5\nenabled = false\n\n"
            + "[height]\ntexture = \"n.tga\"\nscale = 0.5\nenabled = false\n\n"
            + "[detail]\ntexture = \"n.tga\"\nscale = 0.5\nstrength = 0.5\nenabled = false\n\n" + Frames, text);

        foreach (var key in AtxSchema.Keys.Where(k => k.LeftOutAtDefault)) text = Remove(text, key.Scope, key.Name);
        // an empty [specular] is a surface that shines evenly
        Assert.Equal(Header + "[specular]\n\n" + Frames, text);
        Assert.Equal(Header + Frames, AtxEditor.Create(text).RemoveTable(AtxKeyScope.Specular).Apply(text));
    }

    /// <summary>A value that is not the key's default.</summary>
    private static AtxValue Other(AtxKeyInfo key, double number) =>
        key.Options is { } options ? AtxValue.String(options[^1].Token)
            : key.Kind == AtxValueKind.Number ? AtxValue.Real(number)
            : key.Kind == AtxValueKind.Color ? AtxValue.String("c0ffee")
            : AtxValue.Boolean(key.Name == AtxSchema.KeyRandomStart);

    [Fact]
    public void ADefaultIsNotWritten()
    {
        foreach (var key in AtxSchema.Keys.Where(k => k is { LeftOutAtDefault: true, Default: not null }))
        {
            Assert.Equal(Header + Frames, Set(Header + Frames, key.Scope, key.Name, key.Default!.Value));
        }
        // the older keys keep the line they have
        Assert.Contains("frame_time = 100\n", Set(Header + Frames, AtxKeyScope.Header, "frame_time", AtxValue.Integer(100)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0.1, "0.1")]
    [InlineData(-100, "-100")]
    [InlineData(1e-7, "0.0000001")]
    [InlineData(0.30000000000000004, "0.30000000000000004")]
    public void NumbersAreWrittenTheSameInEveryCulture(double value, string written)
    {
        var before = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            string text = Set(Frames, AtxKeyScope.Render, "scroll_u", AtxValue.Real(value));
            Assert.Contains($"scroll_u = {written}\n", text, StringComparison.Ordinal);
            Assert.Equal(value, AtxParser.Parse(text).Model!.Render.EffectiveScrollU);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = before;
        }
    }

    [Fact]
    public void TheFileKeepsItsLineEndings()
    {
        string text = (Header + Frames).Replace("\n", "\r\n", StringComparison.Ordinal);
        string with = Set(text, AtxKeyScope.Render, "scroll_u", AtxValue.Real(1));
        Assert.DoesNotContain("\n", with.Replace("\r\n", "", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Equal(text, Remove(with, AtxKeyScope.Render, "scroll_u"));
    }

    // ── What Cairn does not know stays ───────────────────────────────────────

    private const string Foreign = "# top\r\n\r\n[header]  # h\r\nframe_time   =   80\r\nfuture = { a = 1, b = [1, 2] }\r\n\r\n[render]\r\n# keep\r\nscroll_u = 0.5   # slow\r\n"
        + "glow = \"later\"\r\n\r\n[other]\r\nx = 1\r\n\r\n[detail]\r\ntexture = \"n.tga\"\r\nnew_key = 3\r\n\r\n[[frame]]\r\nfile = \"a.tga\"\r\nodd = true\r\n\r\n[[frame]]\r\nfile = \"b.tga\"\r\n\r\n[last]\r\ny = 2\r\n";

    [Fact]
    public void AnEditChangesNothingButItsOwnLine()
    {
        Assert.Equal(Foreign.Replace("0.5   # slow", "2   # slow", StringComparison.Ordinal), Set(Foreign, AtxKeyScope.Render, "scroll_u", AtxValue.Real(2)));
        Assert.Equal(Foreign.Replace("texture = \"n.tga\"\r\n", "", StringComparison.Ordinal), Remove(Foreign, AtxKeyScope.Detail, "texture"));
        var there = AtxParser.Parse(Foreign).Model!;
        foreach (var key in AtxSchema.Keys.Where(k => k is { LeftOutAtDefault: true } && k.Name is not ("scroll_u" or "texture") && there.Table(k.Scope).IsPresent))
        {
            string with = Set(Foreign, key.Scope, key.Name, Other(key, 0.25));
            string line = $"{key.Name} = {(key.Kind == AtxValueKind.Color ? "\"C0FFEE\"" : Other(key, 0.25).ToToml())}\r\n";
            Assert.Equal(Foreign.Length + line.Length, with.Length);
            Assert.Equal(Foreign, with.Replace(line, "", StringComparison.Ordinal));
            Assert.Equal(Foreign, Remove(with, key.Scope, key.Name));
        }
    }

    [Fact]
    public void FrameEditsLeaveTheSectionsAlone()
    {
        string sections = Foreign[..Foreign.IndexOf("[[frame]]", StringComparison.Ordinal)];
        var editor = AtxEditor.Create(Foreign);
        foreach (var edit in (TextEditBatchOf[])[
            e => e.InsertFrames(0, [new NewFrame("c.tga")]), e => e.RemoveFrames([0]), e => e.MoveFrames([1], 0), e => e.DuplicateFrames([0]),
            e => e.ReverseFrames([0, 1]), e => e.SetFrameValue([0, 1], "frame_time", AtxValue.Integer(20))])
        {
            string result = edit(editor).Apply(Foreign);
            Assert.StartsWith(sections, result, StringComparison.Ordinal);
            Assert.Contains("[last]\r\ny = 2\r\n", result, StringComparison.Ordinal);
        }
    }

    private delegate Text.TextEditBatch TextEditBatchOf(AtxEditor editor);

    [Fact]
    public void ConvertingKeepsEveryLine()
    {
        string text = Foreign.Replace("[render]\r\n# keep\r\nscroll_u = 0.5   # slow\r\nglow = \"later\"\r\n\r\n", "", StringComparison.Ordinal);
        text = "loose = 1\r\nrender = { scroll_u = 0.5, glow = \"later\" }\r\n\r\n" + text;
        string standard = AtxEditor.Create(text).Normalize().Apply(text);
        var (before, after) = (AtxParser.Parse(text).Model!, AtxParser.Parse(standard).Model!);
        Assert.Equal(before.UnknownTopLevel.Select(u => u.Name).Order(), after.UnknownTopLevel.Select(u => u.Name).Order());
        Assert.Equal(["glow"], after.Render.UnknownKeys.Select(u => u.Name));
        Assert.Equal(["new_key"], after.Detail.UnknownKeys.Select(u => u.Name));
        Assert.Equal(["future"], after.Header.UnknownKeys.Select(u => u.Name));
        Assert.Equal(["odd"], after.Frames[0].UnknownKeys.Select(u => u.Name));
        Assert.Equal(0.5, after.Render.EffectiveScrollU);
    }

    [Theory]
    [InlineData("frame = [{ file = \"a.tga\" }, { file = \"b.tga\", frame_time = 50 }]\n")]
    [InlineData("frame = [\n  # the first\n  { file = \"a.tga\" },\n  { file = \"b.tga\", frame_time = 50 }, # the last\n]\n")]
    public void ConvertingAFrameListLeavesNoSecondCopy(string text)
    {
        string standard = AtxEditor.Create(text).Normalize().Apply(text);
        var parse = AtxParser.Parse(standard);
        Assert.True(parse.IsCanonical, standard);
        Assert.Equal(["a.tga", "b.tga"], parse.Model!.Frames.Select(f => f.EffectiveFile));
        Assert.All(parse.Model.Frames, f => Assert.Empty(f.UnknownKeys));
        Assert.Equal(text.Contains("# the first", StringComparison.Ordinal), standard.Contains("# the first", StringComparison.Ordinal));
        Assert.Equal(text.Contains("# the last", StringComparison.Ordinal), standard.Contains("# the last", StringComparison.Ordinal));
        Assert.DoesNotContain("frame = [", standard, StringComparison.Ordinal);
    }

    [Fact]
    public void ConvertingAFrameListKeepsWhatItDoesNotKnow()
    {
        const string text = "frame = [{ file = \"a.tga\", odd = 1, \"two words\" = 2 }]\n";
        string standard = AtxEditor.Create(text).Normalize().Apply(text);
        Assert.Equal("[[frame]]\nfile = \"a.tga\"\nodd = 1\n\"two words\" = 2\n", standard);

        // an entry that is no frame cannot be written as one, so the text stays
        const string broken = "frame = [{ file = \"a.tga\" }, 3]\n";
        Assert.Contains("3]", AtxEditor.Create(broken).Normalize().Apply(broken), StringComparison.Ordinal);
    }

    // ── Rules that look at images ────────────────────────────────────────────

    private static byte[] Rgb(int size) => TinyImageWriter.Tga24(size, size, new byte[size * size * 3]);

    private static byte[] Rgba(int size) => TinyImageWriter.Tga32(size, size, new byte[size * size * 4]);

    private static byte[] Grey(int size) => TinyImageWriter.Tga8Grey(size, size, new byte[size * size]);

    private static AssetAnalysis Look(TempFolder temp, string text) =>
        AtxAssetLinter.Analyze(AtxParser.Parse(text), new AssetResolver(new AssetResolverOptions { DocumentFolder = temp.Path }));

    [Fact]
    public void Atx017AMissingDetailTexture()
    {
        using var temp = new TempFolder();
        temp.Write("a.tga", Rgb(16));
        const string text = "[detail]\ntexture = \"n.tga\"\n\n[[frame]]\nfile = \"a.tga\"\n";
        var finding = Assert.Single(Look(temp, text).Diagnostics);
        Assert.Equal((AtxRules.DetailTextureNotFound, DiagnosticSeverity.Warning, "texture"), (finding.Code, finding.Severity, finding.Key));
        Assert.Equal("n.tga", finding.QuickFixes.Single(f => f.Kind == QuickFixKind.LocateFile).Payload);

        Assert.Empty(Look(temp, text.Replace("[detail]", "[detail]\nenabled = false", StringComparison.Ordinal)).Diagnostics);
        temp.Write("n.tga", [1, 2, 3]);
        Assert.Equal(AtxRules.ImageUnreadable, Assert.Single(Look(temp, text).Diagnostics).Code);
        // of any size: it is tiled, not laid over the frame
        temp.Write("n.tga", TinyImageWriter.Tga8Grey(8, 8, [.. Enumerable.Repeat((byte)128, 64)]));
        var found = Look(temp, text);
        Assert.Empty(found.Diagnostics);
        Assert.Equal(8, found.Detail!.Info!.Width);
    }

    [Fact]
    public void Atx051AnAlphaTestWithNothingToCut()
    {
        using var temp = new TempFolder();
        temp.Write("a.tga", Rgb(16));
        temp.Write("b.tga", Rgba(16));
        temp.Write("m.tga", Grey(16));
        temp.Write("d.dds", TinyImageWriter.DdsDxt1(16, 16, (_, _) => (0xF800, 0x001F, 0u)));
        string Text(string file, string header = "") => $"[header]\nframe_time = 50\n{header}\n[render]\nalpha_test = 0.5\n\n[[frame]]\nfile = \"{file}\"\n";

        var finding = Assert.Single(Look(temp, Text("a.tga")).Diagnostics);
        Assert.Equal((AtxRules.AlphaTestWithoutAlpha, DiagnosticSeverity.Info), (finding.Code, finding.Severity));
        string without = Assert.Single(finding.QuickFixes).Apply().Apply(Text("a.tga"));
        Assert.DoesNotContain("alpha_test", without, StringComparison.Ordinal);

        bool Told(string text) => Look(temp, text).Diagnostics.Any(d => d.Code == AtxRules.AlphaTestWithoutAlpha);
        Assert.False(Told(Text("b.tga")));
        Assert.True(Told(Text("b.tga", "format = \"888\"\n")));
        Assert.True(Told(Text("a.tga", "format = \"8888\"\n")));
        Assert.False(Told(Text("a.tga", "alpha_mask = \"m.tga\"\n")));
        // a DXT1 image can have cut-out pixels, and one that is missing can have anything
        Assert.False(Told(Text("d.dds")));
        Assert.False(Told(Text("gone.tga")));
        Assert.False(Told(Text("a.tga").Replace("alpha_test = 0.5", "alpha_test = 0", StringComparison.Ordinal)));
    }

    [Fact]
    public void MipLevelsOfATgaAndAPngAreKnown()
    {
        ImageInfo Info(ImageContainer container, int width, int height) =>
            new(container, width, height, EngineFormat.Rgb888, container == ImageContainer.Tga ? null : 1);

        foreach (var other in (ImageContainer[])[ImageContainer.Png, ImageContainer.Jpeg])
        {
            Assert.True(ImageComparison.MipsDiffer(Info(ImageContainer.Tga, 64, 32), Info(other, 64, 32), "frame 0", out string text, out bool certain));
            Assert.True(certain);
            Assert.Contains("frame 0", text, StringComparison.Ordinal);
            Assert.True(ImageComparison.MipsDiffer(Info(other, 64, 32), Info(ImageContainer.Tga, 64, 32), "frame 0", out _, out certain) && certain);
            // the game makes no smaller sizes of a TGA like these
            Assert.False(ImageComparison.MipsDiffer(Info(ImageContainer.Tga, 100, 64), Info(other, 100, 64), "frame 0", out _, out _));
            Assert.False(ImageComparison.MipsDiffer(Info(ImageContainer.Tga, 1, 1), Info(other, 1, 1), "frame 0", out _, out _));
        }
    }
}
