using Cairn.Formats.Imaging;
using Cairn.Vpp.Facts;
using Cairn.Vpp.Ps2;
using Cairn.Vpp.XForge;

namespace Cairn.Automation.Tests;

public sealed class ImageHandlerTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    /// <summary>The warnings of the packfile window's details pane, the only place where Cairn judges a plain image.</summary>
    private static string[] Warnings(string name, byte[] bytes) =>
        [.. VppFacts.Describe(name, () => new MemoryStream(bytes, writable: false), bytes.Length).Warnings];

    private static string[] Messages(IEnumerable<string> found) => [.. found.Select(f => f.Split(' ', 3)[2])];

    private static BgraImage Picture(int width, int height)
    {
        var image = new BgraImage(width, height);
        for (int i = 0; i < image.Pixels.Length; i++) image.Pixels[i] = (byte)(i * 7);
        return image;
    }

    /// <summary>A .tga that is only a header claiming this size.</summary>
    private static byte[] TgaHeader(int width, int height, byte type = 2)
    {
        var bytes = new byte[18];
        bytes[2] = type;
        BitConverter.TryWriteBytes(bytes.AsSpan(12), (ushort)width);
        BitConverter.TryWriteBytes(bytes.AsSpan(14), (ushort)height);
        bytes[16] = 24;
        return bytes;
    }

    [Fact]
    public void Every_sample_image_is_judged_as_the_window_judges_it()
    {
        var images = new ImageHandler().Extensions.SelectMany(e => Directory.GetFiles(Samples.Folder, "*" + e, SearchOption.AllDirectories)).ToList();
        Assert.True(images.Count >= 13, $"{images.Count} images");
        foreach (string path in images)
        {
            Assert.Equal(Warnings(Path.GetFileName(path), File.ReadAllBytes(path)), Messages(_bench.Found(path)));
            var info = ImageProbe.ProbeFile(path);
            var details = _bench.Details(path, "brief");
            Assert.Equal((info.Width, info.Height, EngineFormats.DisplayName(info.Format)), ((int)details["width"]!, (int)details["height"]!, details["pixelFormat"]!.ToString()));
        }
    }

    [Fact]
    public void Sizes_and_names_the_game_has_trouble_with()
    {
        byte[] odd = TgaWriter.Write(Picture(33, 32), includeAlpha: false);
        string path = _bench.Write("odd.tga", odd);
        Assert.StartsWith(ImageHandler.OddSize + " warning", Assert.Single(_bench.Found(path)));
        Assert.Equal(Warnings("odd.tga", odd), Messages(_bench.Found(path)));
        Assert.Empty(_bench.Found(_bench.Write("odd.png", PngEncoder.Encode(Picture(33, 32)))));
        Assert.StartsWith("VPP027 warning", Assert.Single(_bench.Found(_bench.Write(new string('n', 28) + ".png", PngEncoder.Encode(Picture(32, 32))))));
        // content of another type: read as what it is, and said
        byte[] png = PngEncoder.Encode(Picture(32, 32));
        string named = _bench.Write("really_png.tga", png);
        Assert.StartsWith("MED001 warning", Assert.Single(_bench.Found(named)));
        Assert.Equal(Warnings("really_png.tga", png), Messages(_bench.Found(named)));
        Assert.Equal("PNG", _bench.Details(named, "brief")["container"]!.ToString());
        Assert.Equal("image", _bench.Run("inspect", _bench.Write("a.dat", png), "--json").Json["format"]!.ToString());
    }

    [Fact]
    public void Every_kind_of_image_is_read()
    {
        foreach (var (name, bytes) in ((string, byte[])[])
        [
            ("a.tga", TgaWriter.Write(Picture(16, 8), includeAlpha: true)),
            ("a.png", PngEncoder.Encode(Picture(16, 8))),
            ("a.dds", DdsEncoder.Encode(Picture(16, 8), new DdsEncodeOptions())),
            ("a.pcx", SyntheticPcx.Write(16, 8, 8, 3, (x, y) => x * y)),
        ])
        {
            string path = _bench.Write(name, bytes);
            Assert.Empty(_bench.Found(path));
            var details = _bench.Details(path, "brief");
            Assert.Equal((16, 8), ((int)details["width"]!, (int)details["height"]!));
            Assert.Null(details["facts"]);
            Assert.Equal("16 x 8", _bench.Details(path, "normal")["facts"]!["Dimensions"]!.ToString());
            Assert.NotNull(_bench.Details(path, "full")["facts"]);
        }
        Assert.Equal(5, (int)_bench.Details(_bench.File("a.dds"), "brief")["mipLevels"]!);
    }

    [Fact]
    public void Damaged_and_hostile_images_are_refused_without_allocating()
    {
        byte[] tga = TgaWriter.Write(Picture(64, 64), includeAlpha: false), png = PngEncoder.Encode(Picture(64, 64));
        byte[] dds = DdsEncoder.Encode(Picture(64, 64), new DdsEncodeOptions());
        long before = GC.GetTotalAllocatedBytes(precise: true);
        _bench.AssertRefused(_bench.Write("type.tga", TgaHeader(4, 4, type: 77)), CommonRules.Unreadable, "image type 77");
        _bench.AssertRefused(_bench.Write("short.tga", new byte[5]), CommonRules.Unreadable, "too short");
        _bench.AssertRefused(_bench.Write("text.png", "no image"u8.ToArray()), CommonRules.Unreadable, "text.png");
        _bench.AssertRefused(_bench.Write("cut.png", png[..20]), CommonRules.Unreadable, "cut.png");
        _bench.AssertRefused(_bench.Write("text.dds", "no image"u8.ToArray()), CommonRules.Unreadable, "text.dds");
        _bench.AssertRefused(_bench.Write("wide.tga", TgaHeader(60_000, 4)), CommonRules.Unreadable, "pixel limit");
        // a readable header over missing pixels: inspect still says what the header does
        foreach (var (name, bytes) in ((string, byte[])[])[("bomb.tga", TgaHeader(8192, 8192)), ("cut.tga", tga[..500]), ("cut.dds", dds[..500])])
        {
            string path = _bench.Write(name, bytes);
            Assert.Contains(_bench.Found(path), f => f.StartsWith($"{CommonRules.Unreadable} error '{name}' is damaged", StringComparison.Ordinal));
            Assert.True((int)_bench.Details(path, "normal")["width"]! >= 64);
        }
        Assert.InRange(GC.GetTotalAllocatedBytes(precise: true) - before, 0, 400L << 20);
    }

    [Fact]
    public void An_image_too_large_to_show_is_not_called_damaged()
    {
        // a PNG header may claim up to 16384 x 16384; the pixels are never asked for
        byte[] png = PngEncoder.Encode(Picture(4, 4));
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(16), 16384);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(20), 16384);
        string path = _bench.Write("large.png", png);
        Assert.Equal(["MED002 info The pixels were not checked: " + DecodeLimits.TooLargeMessage("large.png", 16384, 16384)], _bench.Found(path));
        Assert.Equal(16384, (int)_bench.Details(path, "brief")["width"]!);
    }

    [Fact]
    public void A_texture_pack_is_read_texture_by_texture()
    {
        byte[] bytes = SyntheticPeg.Sample();
        string path = _bench.Write("menu.peg", bytes);
        Assert.StartsWith("VPP009 warning", Assert.Single(_bench.Found(path)));
        var brief = _bench.Details(path, "brief");
        Assert.Equal((6, 7), ((int)brief["version"]!, (int)brief["textures"]!));
        Assert.Equal(PegCodec.Read(bytes, "menu.peg").Summary, brief["summary"]!.ToString());
        Assert.Null(brief["textureList"]);
        Assert.Equal("fire.vbm", _bench.Details(path, "normal")["textureList"]![5]!["name"]!.ToString());
        Assert.NotNull(_bench.Details(path, "full")["textureList"]![0]!["offset"]);

        // the third texture gets a pixel format nobody knows, and the last one's data is cut
        bytes[32 + 2 * 64 + 4] = 99;
        bytes = bytes[..^64];
        string bad = _bench.Write("bad.peg", bytes);
        var problems = PegCodec.Read(bytes, "bad.peg").Textures.Where(t => t.Problem is not null).ToList();
        Assert.Contains(problems, t => t.Index == 2);
        Assert.Equal(problems.Select(t => $"IMG002 warning The texture '{t.Name}' cannot be decoded: {t.Problem}. [{t.Index}]"),
            _bench.Found(bad).Where(f => f.StartsWith(ImageHandler.BadTexture, StringComparison.Ordinal)));

        BitConverter.TryWriteBytes(bytes.AsSpan(16), int.MaxValue);
        _bench.AssertRefused(_bench.Write("many.peg", bytes), CommonRules.Unreadable, "textures");
        _bench.AssertRefused(_bench.Write("empty.peg", []), CommonRules.Unreadable, "empty file");
        _bench.AssertRefused(_bench.Write("text.peg", "not a texture pack"u8.ToArray()), CommonRules.Unreadable, "GEKV");
    }

    [Fact]
    public void An_image_in_a_packfile_or_archive()
    {
        byte[] odd = TgaWriter.Write(Picture(33, 32), includeAlpha: false);
        string longName = new string('n', 28) + ".tga";
        string pack = _bench.Packfile("maps.vpp", (longName, odd));
        Assert.StartsWith(ImageHandler.OddSize, Assert.Single(_bench.Found(pack, "--entry", longName)));
        Assert.Equal(33, (int)_bench.Details(pack, "brief", "--entry", longName)["width"]!);
        // the images of an N-Gage archive may have any size
        string archive = _bench.Write("redfaction.cfl", SyntheticNgage.Archive());
        Assert.DoesNotContain(_bench.Found(archive, "--recursive"), f => f.StartsWith(ImageHandler.OddSize, StringComparison.Ordinal));
        Assert.True((int)_bench.Details(archive, "brief", "--entry", "flare.pcx")["width"]! > 0);
    }

    [Fact]
    public void Output_is_the_same_in_every_culture()
    {
        _bench.AssertSameInEveryCulture(Samples.File("atx", "hazard_strip_00.tga"));
        _bench.AssertSameInEveryCulture(_bench.Write("cut.tga", TgaHeader(1000, 1000)));
        _bench.AssertSameInEveryCulture(_bench.Write("menu.peg", SyntheticPeg.Sample()));
    }

    [Fact]
    public void Its_rules_are_listed()
    {
        var rules = _bench.Run("rules", "--json", "--max-chars", "1000000").Json["rules"]!.AsArray().Select(r => r!["code"]!.ToString()).ToHashSet();
        Assert.Superset(new HashSet<string> { ImageHandler.OddSize, ImageHandler.BadTexture, "MED001", "MED002", "VPP009", "VPP027" }, rules);
        Assert.Superset(new ImageHandler().Rules.Select(r => r.Code).ToHashSet(), rules);
    }
}
