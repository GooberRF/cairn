using System.Buffers.Binary;
using Cairn.Formats.Imaging;
using Cairn.Vbm;

namespace Cairn.Automation.Tests;

public sealed class VbmHandlerTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    /// <summary>What the bitmap editor lists when it opens the file.</summary>
    private static string[] Core(byte[] bytes, string name)
    {
        var read = VbmFile.Read(bytes, name);
        return MediaTestSupport.Expected(VbmChecks.Check(read.File, read), p => (p.Code, p.Severity.ToString(), p.Message, null));
    }

    /// <summary>A bitmap with these header fields, however wrong, and a payload of <paramref name="payload"/> bytes.</summary>
    private static byte[] Raw(int version, int width, int height, int format, int fps, int frames, int mips, int payload)
    {
        var bytes = new byte[32 + payload];
        int[] fields = [(int)VbmCodec.Signature, version, width, height, format, fps, frames, mips];
        for (int i = 0; i < fields.Length; i++) BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(i * 4), fields[i]);
        return bytes;
    }

    [Fact]
    public void Check_says_what_the_module_says()
    {
        foreach (var (code, bytes) in (( string?, byte[])[])
        [
            (null, Raw(1, 4, 4, 2, 15, 1, 0, 32)),
            ("VBM002", Raw(1, 4, 4, 2, 15, 3, 0, 80)),
            ("VBM003", Raw(1, 4, 4, 2, 15, 1, 0, 39)),
            ("VBM004", Raw(1, 4, 4, 2, 15, 1, 9, 42)),
            ("VBM005", Raw(1, 2, 2, 2, 15, 300, 0, 2400)),
            ("VBM006", Raw(1, 3, 4, 2, 15, 1, 0, 24)),
            ("VBM007", Raw(1, 4, 4, 2, 0, 2, 0, 64)),
            ("VBM008", Raw(5, 4, 4, 2, 15, 1, 0, 32)),
            ("VBM009", Raw(1, 4, 4, 2, 15, 0, 0, 32)),
            ("VBM010", Raw(2, 4, 4, 0, 15, 1, 0, 32)),
        ])
        {
            var found = _bench.Found(_bench.Write("a.vbm", bytes));
            Assert.Equal(Core(bytes, "a.vbm"), found);
            if (code is null) Assert.Empty(found);
            else Assert.Contains(found, f => f.StartsWith(code, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Damaged_and_hostile_bitmaps_are_refused_without_allocating()
    {
        long before = GC.GetTotalAllocatedBytes(precise: true);
        _bench.AssertRefused(_bench.Write("short.vbm", Raw(1, 4, 4, 2, 15, 1, 0, 10)), "VBM001", "short.vbm");
        _bench.AssertRefused(_bench.Write("format.vbm", Raw(1, 4, 4, 7, 15, 1, 0, 32)), "VBM001", "format.vbm");
        _bench.AssertRefused(_bench.Write("huge.vbm", Raw(1, 16384, 16384, 2, 15, int.MaxValue, 0, 32)), "VBM001", "huge.vbm");
        _bench.AssertRefused(_bench.Write("head.vbm", Raw(1, 4, 4, 2, 15, 1, 0, 0)[..12]), "VBM001", "head.vbm");
        Assert.InRange(GC.GetTotalAllocatedBytes(precise: true) - before, 0, 400L << 20);
    }

    [Fact]
    public void Inspect_describes_a_bitmap()
    {
        string path = _bench.Write("a.vbm", Raw(1, 8, 4, 2, 15, 3, 1, 240));
        var brief = _bench.Details(path, "brief");
        Assert.Equal((8, 4, 3, 15, 2), ((int)brief["width"]!, (int)brief["height"]!, (int)brief["frames"]!, (int)brief["fps"]!, (int)brief["mipLevels"]!));
        Assert.Null(brief["facts"]);
        Assert.Equal("0.2 s per loop", _bench.Details(path, "normal")["facts"]!["Length"]!.ToString());
        Assert.Equal([64, 16], _bench.Details(path, "full")["levels"]!.AsArray().Select(l => (int)l!["bytes"]!));
    }

    [Fact]
    public void A_bitmap_in_a_packfile_and_under_another_name()
    {
        byte[] bytes = Raw(1, 4, 4, 2, 15, 3, 0, 80);
        string pack = _bench.Packfile("maps.vpp", ("a.vbm", bytes));
        Assert.Equal(Core(bytes, "a.vbm"), _bench.Found(pack, "--entry", "a.vbm"));
        Assert.Equal(2, (int)_bench.Details(pack, "brief", "--entry", "a.vbm")["frames"]!);
        // a bitmap named .tga is still one, and that it is one is said
        string named = _bench.Write("a.tga", bytes);
        Assert.Equal("vbm", _bench.Run("check", named, "--json").Json["format"]!.ToString());
        Assert.Contains(_bench.Found(named), f => f.StartsWith("MED001 warning", StringComparison.Ordinal) && f.Contains("the content is Volition bitmap", StringComparison.Ordinal));
    }

    [Fact]
    public void Output_is_the_same_in_every_culture() => _bench.AssertSameInEveryCulture(_bench.Write("a.vbm", Raw(1, 64, 64, 2, 15, 9, 0, 64 * 64 * 2 * 7)));

    [Fact]
    public void Every_rule_is_listed() => MediaTestSupport.AssertRulesCover(new VbmHandler(), @"VBM\d{3}", "modules/Vbm/Cairn.Vbm.Core");
}
