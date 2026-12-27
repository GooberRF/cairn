using Cairn.Formats;
using Cairn.Formats.Imaging;
#if CAIRN_MODULE_VPP
using System.Globalization;
using Cairn.Vpp.Conversion;
using Cairn.Vpp.Model;
using Cairn.Vpp.Ps2;
#endif

namespace Cairn.Automation.Handlers;

/// <summary>Images (.tga, .dds, .png, .jpg, .pcx, and .peg texture packs, which are only read and converted).</summary>
/// <remarks>The image readers are in Cairn.Formats, so no module condition applies to them; the conversions are the packfile module's.</remarks>
public sealed partial class ImageHandler : IFormatHandler
{
    /// <summary>A side is not a power of two (the packfile module's warning, which has no code there).</summary>
    public const string OddSize = "IMG001";

    /// <summary>A texture of a pack cannot be decoded.</summary>
    public const string BadTexture = "IMG002";

    private const string PegExtension = ".peg";

    // the textures of a pack that a normal inspect lists
    private const int MaxListed = 100;

    public string Id => "image";

    public string Title => "Image";

    // a .vbm has a handler of its own
    public IReadOnlyList<string> Extensions { get; } = [.. ImageProbe.ReadableExtensions.Where(e => e != ".vbm"), PegExtension];

#if CAIRN_MODULE_VPP
    public FormatCapabilities Capabilities => FormatCapabilities.Inspect | FormatCapabilities.Check | FormatCapabilities.Convert | FormatCapabilities.Container;

    // only a pack holds others, and a .dds is what the rest convert to
    public FormatCapabilities CapabilitiesOf(string extension) => extension == PegExtension ? Capabilities
        : Capabilities & ~(DdsConversion.IsConvertible(extension) ? FormatCapabilities.Container : FormatCapabilities.Container | FormatCapabilities.Convert);
#else
    public FormatCapabilities Capabilities => FormatCapabilities.Inspect | FormatCapabilities.Check;
#endif

    public int Claim(FileInput file)
    {
        byte[] head = file.Head(16);
        // without a name only a signature counts: a .tga and a .pcx have none
        return PegCodec.IsPeg(head) || ImageProbe.Detect(head, string.Empty) is ImageContainer.Png or ImageContainer.Jpeg or ImageContainer.Dds ? Claims.Recognised
            : Extensions.Contains(file.Extension) ? Claims.ByName : Claims.NotMine;
    }

    public JsonObject Inspect(FileInput file, Session session, DetailLevel detail)
    {
        if (IsPack(file)) return InspectPack(file, detail);

        var info = Probe(file);
        var json = new JsonObject
        {
            ["container"] = info.ContainerLabel,
            ["width"] = info.Width,
            ["height"] = info.Height,
            ["pixelFormat"] = EngineFormats.DisplayName(info.Format),
            ["alpha"] = EngineFormats.HasAlpha(info.Format),
        };
        // a .tga states none: the game works it out from the size
        if (info.MipLevels is { } mips) json["mipLevels"] = mips;
        if (detail == DetailLevel.Brief) return json;
        if (FileFacts.Sheet(file, session) is { } facts) json["facts"] = facts;
        else if (info.Note is { Length: > 0 } note) json["note"] = note;
        return json;
    }

    private static JsonObject InspectPack(FileInput file, DetailLevel detail)
    {
        var pack = PegCodec.Read(file.ReadAll(), file.Name);
        var json = new JsonObject
        {
            ["container"] = "PEG texture pack",
            ["version"] = pack.Version,
            ["textures"] = pack.Textures.Count,
            ["summary"] = pack.Summary,
        };
        if (detail == DetailLevel.Brief) return json;
        json["textureList"] = new JsonArray([.. pack.Textures.Take(detail == DetailLevel.Full ? int.MaxValue : MaxListed).Select(t =>
        {
            var texture = new JsonObject { ["texture"] = t.Index, ["name"] = t.Name, ["width"] = t.Width, ["height"] = t.Height, ["format"] = t.FormatLabel, ["mipLevels"] = t.MipCount, ["frames"] = t.FrameCount };
            if (t.Problem is { } problem) texture["problem"] = problem;
            if (detail == DetailLevel.Full)
            {
                texture["alphaFlag"] = t.HasAlphaFlag;
                texture["offset"] = t.DataOffset;
                texture["bytes"] = t.DataLength;
            }
            return texture;
        })]);
        return json;
    }

    public IReadOnlyList<Finding> Check(FileInput file, Session session)
    {
        var findings = new List<Finding>(MediaRules.ForFile(file));
        try
        {
            if (IsPack(file))
            {
                findings.AddRange(PegCodec.Read(file.ReadAll(), file.Name).Textures.Where(t => t.Problem is not null)
                    .Select(t => new Finding(BadTexture, Severity.Warning, $"The texture '{t.Name}' cannot be decoded: {t.Problem}.")
                    {
                        Location = new JsonObject { ["texture"] = t.Index },
                    }));
                return findings;
            }
            if (MediaRules.TextureSizeWarning(file, Probe(file)) is { } size) findings.Add(new Finding(OddSize, Severity.Warning, size));
            // the header alone does not show pixel data that is missing or damaged
            ImageDecoder.Decode(file.ReadAll(), file.Name);
        }
        catch (ImageTooLargeException ex)
        {
            findings.Add(MediaRules.Unchecked($"The pixels were not checked: {ex.Message}"));
        }
        catch (Exception ex) when (ex is ImageDecodeException or AssetFormatException)
        {
            findings.Add(MediaRules.Unreadable(ex.Message));
        }
        return findings;
    }

    public IReadOnlyList<RuleInfo> Rules { get; } =
    [
        new(OddSize, "The width or height is not a power of two", Severity.Warning, "Images of the interface can be any size; resize one that is a texture of a level or a mesh."),
        new(BadTexture, "A texture of the pack cannot be decoded", Severity.Warning, "The message gives the reason. The pack's other textures are not affected."),
        .. MediaRules.All,
    ];

#if CAIRN_MODULE_VPP
    private static readonly ConversionOptions<DdsEncodeOptions> DdsOptions = new ConversionOptions<DdsEncodeOptions>(new())
        .Choice("format", "The pixel format. auto takes dxt1 for an opaque image, dxt1Alpha for cut-out alpha and dxt5 for smooth alpha.", o => o.Format, (o, v) => o with { Format = v })
        .Choice("mips", "The mip levels: the full chain down to 1 x 1, none besides the image itself, or at most mipCount.", o => o.Mips, (o, v) => o with { Mips = v })
        .Integer("mipCount", "The most levels, when mips is count.", 1, DdsConversion.MaxMipCount, o => o.MipCount, (o, v) => o with { MipCount = v!.Value })
        .Choice("mipFilter", "How smaller levels and resized images are sampled.", o => o.MipFilter, (o, v) => o with { MipFilter = v })
        .Choice("quality", "The effort put into block compression.", o => o.Quality, (o, v) => o with { Quality = v })
        .Choice("resize", "When to resize to a power of two. whenNeeded: when the format needs sides that are a multiple of 4 and they are not.", o => o.Resize, (o, v) => o with { Resize = v })
        .Choice("rounding", "Which power of two a side is resized to.", o => o.Rounding, (o, v) => o with { Rounding = v })
        .Boolean("premultiplyAlpha", "Multiply the colour by the alpha first. Only for textures drawn additively.", o => o.PremultiplyAlpha, (o, v) => o with { PremultiplyAlpha = v });

    private sealed record PackOptions(PegConvertOptions Convert, IReadOnlyList<string>? Textures = null);

    private static readonly ConversionOptions<PackOptions> PegOptions = new ConversionOptions<PackOptions>(new(new()))
        .Texts("textures", "The names of the textures to convert; all when left out.", o => o.Textures, (o, v) => o with { Textures = v })
        .Boolean("decodeMpeg2", "Convert the pack's MPEG-2 compressed backgrounds; false leaves them out.", o => o.Convert.DecodeMpeg2, (o, v) => o with { Convert = o.Convert with { DecodeMpeg2 = v } })
        .Boolean("blackTransparent", "Make black transparent in those backgrounds.", o => o.Convert.BlackTransparent, (o, v) => o with { Convert = o.Convert with { BlackTransparent = v } })
        .Integer("blackThreshold", "With blackTransparent: red, green and blue below this count as black.", 0, PegBlackKey.MaxThreshold, o => o.Convert.BlackThreshold, (o, v) => o with { Convert = o.Convert with { BlackThreshold = v!.Value } })
        .Boolean("softEdge", "With blackTransparent: half transparent up to twice the threshold.", o => o.Convert.SoftEdge, (o, v) => o with { Convert = o.Convert with { SoftEdge = v } });

    public IReadOnlyList<ConversionSpec> Conversions(FileInput file) =>
        IsPack(file) ? [new(PegConvertOptions.Target, PegOptions.Specs)]
        : DdsConversion.IsConvertible(file.Name) ? [new(DdsConversion.Target, DdsOptions.Specs)]
        : [];

    public ConversionPlan Convert(FileInput file, string target, JsonObject? options, Session session) =>
        IsPack(file) ? ConvertPack(file, PegOptions.Read(options), session) : ConvertToDds(file, DdsOptions.Read(options));

    private static ConversionPlan ConvertToDds(FileInput file, DdsEncodeOptions options)
    {
        var converted = DdsConversion.ConvertOne(new VppItem(file.Name, new MemorySource(file.ReadAll()), VppItemState.Added), options, CancellationToken.None);
        if (converted.Result is not { } dds) throw new AssetFormatException($"'{file.Name}' could not be converted: {converted.Error}");
        var report = new List<Finding>
        {
            ConversionNotes.Note(string.Create(CultureInfo.InvariantCulture, $"Written as {DdsEncoder.Label(dds.Target)}, {dds.Width} x {dds.Height}, {dds.MipCount} mip level{(dds.MipCount == 1 ? "" : "s")}.")),
        };
        if (dds.Resized) report.Add(ConversionNotes.Changed(string.Create(CultureInfo.InvariantCulture, $"The image was resized to {dds.Width} x {dds.Height}.")));
        return new ConversionPlan([new PlannedFile(converted.DdsName, dds.Bytes)], report);
    }

    private static ConversionPlan ConvertPack(FileInput file, PackOptions options, Session session)
    {
        byte[] bytes = file.ReadAll();
        HashSet<int>? chosen = null;
        if (options.Textures is { } names)
        {
            var textures = PegCodec.Read(bytes, file.Name).Textures;
            if (names.FirstOrDefault(n => !textures.Any(t => string.Equals(t.Name, n, StringComparison.OrdinalIgnoreCase))) is { } unknown)
                throw AutomationException.Usage($"'{file.Name}' has no texture named '{unknown}'. Use inspect to see its textures.");
            chosen = [.. textures.Where(t => names.Contains(t.Name, StringComparer.OrdinalIgnoreCase)).Select(t => t.Index)];
        }
        var resolver = session.ResolverFor(file);
        var result = PegConverter.Convert(bytes, file.Name, fpsFor: name => PegConvertOptions.FpsFor(resolver, name),
            decodeMpeg2: options.Convert.DecodeMpeg2, blackKey: options.Convert.BlackKey, textures: chosen);
        return result.Error is { } error ? throw new AssetFormatException(error) : PackPlan(result);
    }

    private static ConversionPlan PackPlan(PegConversionResult result)
    {
        var report = result.Skipped.Where(s => s.Reason != PegConverter.NotChosenReason)
            .Select(s => (Texture: s, Text: $"The texture '{s.Name}' was left out: {(s.Reason == PegConverter.Mpeg2Reason ? "it is an MPEG-2 compressed background, and decodeMpeg2 is false" : s.Reason.TrimEnd('.'))}."))
            // nothing is missing when another pack of a batch gives the same one
            .Select(s => s.Texture.Copy == PegCopy.Identical ? ConversionNotes.Note(s.Text) : ConversionNotes.LeftOut(s.Text)).ToList();
        if (result.AnimatedTextures > 0 || result.Mpeg2Sequences.Any())
            report.Add(ConversionNotes.Note($"Animated textures were written as numbered frames and an .atx, which needs Alpine Faction {PegConverter.AtxAlpineSince} or later."));
        return new ConversionPlan([.. result.Files.Select(f => new PlannedFile(f.Name, f.Bytes))], report);
    }
#endif

    /// <summary>A texture pack by its signature, or by its name when nothing else is recognised in it.</summary>
    private static bool IsPack(FileInput file)
    {
        byte[] head = file.Head(16);
        return PegCodec.IsPeg(head) || (file.Extension == PegExtension && ImageProbe.Detect(head, string.Empty) == ImageContainer.Unknown);
    }

    private static ImageInfo Probe(FileInput file)
    {
        try
        {
            return ImageProbe.Probe(file.ReadAll(), file.Name);
        }
        catch (ImageDecodeException ex)
        {
            throw new AssetFormatException(ex.Message, ex);
        }
    }
}
