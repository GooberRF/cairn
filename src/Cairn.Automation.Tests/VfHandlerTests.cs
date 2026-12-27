using Cairn.Vf.Formats;
using Cairn.Vf.Model;

namespace Cairn.Automation.Tests;

public sealed class VfHandlerTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    private static string[] Core(byte[] bytes, string name) =>
        MediaTestSupport.Expected(VfReader.Inspect(bytes, name).Problems, p => (p.Code, p.Severity.ToString(), p.Message, p.Glyph));

    /// <summary>A version 1 monochrome font with these header values and glyphs, however wrong.</summary>
    private static byte[] Font(int height, (int Spacing, int Width, uint Offset)[] glyphs, int pixels, int? count = null)
    {
        var stream = new MemoryStream();
        var w = new BinaryWriter(stream);
        w.Write(VfFont.Signature);
        w.Write(1);
        w.Write((uint)VfPixelFormat.Mono);
        foreach (int v in (int[])[count ?? glyphs.Length, 32, 5, height, 0, pixels]) w.Write(v);
        foreach (var (spacing, width, offset) in glyphs)
        {
            w.Write(spacing);
            w.Write(width);
            w.Write(offset);
            w.Write((short)-1);
            w.Write((ushort)0);
        }
        w.Write(new byte[pixels]);
        return stream.ToArray();
    }

    [Theory]
    [InlineData(VfPixelFormat.Mono)]
    [InlineData(VfPixelFormat.Rgba4444)]
    [InlineData(VfPixelFormat.Indexed)]
    public void Check_says_what_the_module_says(VfPixelFormat format)
    {
        byte[] bytes = VfWriter.Write(VfSamples.Create(format));
        Assert.Equal(Core(bytes, "a.vf"), _bench.Found(_bench.Write("a.vf", bytes)));
    }

    [Fact]
    public void Known_mistakes_are_found_at_their_glyph()
    {
        void Has(byte[] bytes, string code, string? at)
        {
            var found = _bench.Found(_bench.Write("bad.vf", bytes));
            Assert.Equal(Core(bytes, "bad.vf"), found);
            Assert.Contains(found, f => f.StartsWith(code, StringComparison.Ordinal) && (at is null || f.EndsWith($"[{at}]", StringComparison.Ordinal)));
        }
        Has(Font(8, [(4, 3, 0), (4, 3, 24)], 30), "VF010", "1");
        Has(Font(8, [(4, 3, 0), (4, -3, 0)], 24), "VF050", "1");
        Has(Font(0, [(4, 3, 0)], 24), "VF001", null);
        Has([.. VfWriter.Write(VfSamples.Create(VfPixelFormat.Mono)), 1, 2, 3], "VF020", null);
        Has(VfWriter.Write(VfSamples.Create(VfPixelFormat.Mono, height: 200)), "VF060", null);
    }

    [Fact]
    public void Damaged_and_hostile_fonts_are_refused_without_allocating()
    {
        byte[] good = VfWriter.Write(VfSamples.Create(VfPixelFormat.Mono));
        long before = GC.GetTotalAllocatedBytes(precise: true);
        _bench.AssertRefused(_bench.Write("amp.vf", Font(20_000, [.. Enumerable.Repeat((1, 20_000, 0u), 4)], 0)), "VF000", "damaged");
        _bench.AssertRefused(_bench.Write("tall.vf", Font(1_000_000_000, [], 0)), "VF000", "height");
        _bench.AssertRefused(_bench.Write("many.vf", Font(8, [], 0, count: int.MaxValue)), "VF000", "many.vf");
        _bench.AssertRefused(_bench.Write("cut.vf", good[..50]), "VF000", "cut.vf");
        _bench.AssertRefused(_bench.Write("text.vf", "not a font"u8.ToArray()), "VF000", "VFNT");
        Assert.InRange(GC.GetTotalAllocatedBytes(precise: true) - before, 0, 400L << 20);
    }

    [Fact]
    public void Inspect_describes_a_font()
    {
        var font = VfSamples.Create(VfPixelFormat.Mono);
        string path = _bench.Write("a.vf", VfWriter.Write(font));
        var brief = _bench.Details(path, "brief");
        Assert.Equal(["version", "pixelFormat", "height", "glyphs", "firstCharacter", "lastCharacter"], brief.Select(p => p.Key));
        Assert.Equal((8, 95, 32, 126), ((int)brief["height"]!, (int)brief["glyphs"]!, (int)brief["firstCharacter"]!, (int)brief["lastCharacter"]!));
        var normal = _bench.Details(path, "normal");
        Assert.True((bool)normal["texture"]!["fits"]!);
        Assert.Equal(font.Kerning.Length, (int)normal["kerningPairs"]!);
        Assert.Null(normal["glyphList"]);
        var full = _bench.Details(path, "full");
        Assert.Equal(95, full["glyphList"]!.AsArray().Count);
        Assert.Equal(65, (int)full["glyphList"]![33]!["character"]!);
        Assert.Equal(font.Kerning.Length, full["kerning"]!.AsArray().Count);
    }

    [Fact]
    public void A_font_in_a_packfile_and_under_another_name()
    {
        byte[] bytes = Font(8, [(4, 3, 0), (4, -3, 0)], 24);
        string pack = _bench.Packfile("fonts.vpp", ("a.vf", bytes));
        Assert.Equal(Core(bytes, "a.vf"), _bench.Found(pack, "--entry", "a.vf"));
        Assert.Equal(2, (int)_bench.Details(pack, "brief", "--entry", "a.vf")["glyphs"]!);
        string named = _bench.Write("a.dat", bytes);
        Assert.Equal("vf", _bench.Run("inspect", named, "--json").Json["format"]!.ToString());
    }

    [Fact]
    public void Output_is_the_same_in_every_culture() => _bench.AssertSameInEveryCulture(_bench.Write("a.vf", Font(8, [(4, 3, 0), (4, 3, 2400)], 2400)));

    [Fact]
    public void Every_rule_is_listed() => MediaTestSupport.AssertRulesCover(new VfHandler(), @"VF\d{3}", "modules/Vf/Cairn.Vf.Core");
}
