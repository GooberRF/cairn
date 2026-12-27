#if CAIRN_MODULE_VF
using System.Buffers.Binary;
using Cairn.Formats;
using Cairn.Formats.Imaging;
using Cairn.Vf.Formats;
using Cairn.Vf.Model;
using Cairn.Vf.Rendering;
using Cairn.Vf.Sheets;

namespace Cairn.Automation.Handlers;

/// <summary>Bitmap fonts (.vf).</summary>
public sealed class VfHandler : IFormatHandler
{
    // the game draws at most 256 characters; a damaged file can hold millions of entries
    private const int MaxListed = 1024;

    public string Id => "vf";

    public string Title => "Bitmap font";

    public IReadOnlyList<string> Extensions { get; } = [".vf"];

    public FormatCapabilities Capabilities => FormatCapabilities.Inspect | FormatCapabilities.Check | FormatCapabilities.Convert;

    public int Claim(FileInput file)
    {
        byte[] head = file.Head(4);
        return head.Length == 4 && BinaryPrimitives.ReadUInt32LittleEndian(head) == VfFont.Signature ? Claims.Recognised
            : Extensions.Contains(file.Extension) ? Claims.ByName : Claims.NotMine;
    }

    public JsonObject Inspect(FileInput file, Session session, DetailLevel detail)
    {
        var font = VfReader.Read(file.ReadAll(), file.Name);
        var json = new JsonObject
        {
            ["version"] = font.Version,
            ["pixelFormat"] = VfFont.FormatName(font.Format),
            ["height"] = font.Height,
            ["glyphs"] = font.GlyphCount,
            ["firstCharacter"] = font.FirstCharacter,
            ["lastCharacter"] = font.LastCharacter,
        };
        if (detail == DetailLevel.Brief) return json;

        var texture = VfAtlas.Plan(font);
        json["defaultSpacing"] = font.DefaultSpacing;
        json["maxGlyphWidth"] = font.MaxGlyphWidth;
        json["kerningPairs"] = font.Kerning.Length;
        json["pixelBytes"] = font.PixelData.Length;
        json["texture"] = new JsonObject { ["size"] = texture.Size, ["fits"] = texture.Fits, ["usedHeight"] = texture.UsedHeight };
        if (detail != DetailLevel.Full) return json;

        json["glyphList"] = new JsonArray([.. font.Glyphs.Take(MaxListed).Select((g, i) => new JsonObject
        {
            ["glyph"] = i,
            ["character"] = font.CharacterOf(i),
            ["text"] = VfFont.CharacterText(font.CharacterOf(i)),
            ["width"] = g.Width,
            ["spacing"] = g.Spacing,
        })]);
        json["kerning"] = new JsonArray([.. font.Kerning.Take(MaxListed).Select(k => new JsonObject { ["left"] = (int)k.Left, ["right"] = (int)k.Right, ["offset"] = (int)k.Offset })]);
        return json;
    }

    public IReadOnlyList<Finding> Check(FileInput file, Session session) =>
    [
        .. MediaRules.ForFile(file),
        .. VfReader.Inspect(file.ReadAll(), file.Name).Problems.Select(p => new Finding(p.Code, Severities.From(p.Severity), p.Message)
        {
            Location = p.Glyph is { } glyph ? new JsonObject { ["glyph"] = glyph } : null,
        }),
    ];

    private static readonly ConversionOptions<VfSheetOptions> SheetOptions = new ConversionOptions<VfSheetOptions>(new())
        .Integer("columns", "The characters in a row.", 1, VfSheet.MaxColumns, o => o.Columns, (o, v) => o with { Columns = v!.Value })
        .Integer("extraWidth", "Clear columns added to every cell: room to widen characters.", 0, VfSheet.MaxExtraWidth, o => o.ExtraWidth, (o, v) => o with { ExtraWidth = v!.Value })
        .Boolean("guide", "Magenta outside the characters and between cells; false leaves it clear.", o => o.Guide is not null, (o, v) => o with { Guide = v ? VfSheet.DefaultGuide : null })
        .Choice("mono", "How a monochrome font is drawn: gray on black, or white with alpha.", o => o.Mono, (o, v) => o with { Mono = v });

    public IReadOnlyList<ConversionSpec> Conversions(FileInput file) => Extensions.Contains(file.Extension) ? [new(VfSheet.Target, SheetOptions.Specs)] : [];

    public ConversionPlan Convert(FileInput file, string target, JsonObject? options, Session session)
    {
        var sheet = SheetOptions.Read(options);
        var font = VfReader.Read(file.ReadAll(), file.Name);
        string image = VfSheet.ImageNameFor(file.Name);
        try
        {
            var (png, sidecar) = VfSheet.ExportFiles(font, image, sheet);
            return new ConversionPlan([new PlannedFile(image, png), new PlannedFile(VfSheet.SidecarOf(image), sidecar)], []);
        }
        catch (Exception ex) when (ex is VfSheetException or ImageDecodeException)
        {
            throw new AssetFormatException($"'{file.Name}' could not be converted: {ex.Message}", ex);
        }
    }

    public IReadOnlyList<RuleInfo> Rules { get; } =
    [
        .. MediaRules.Documented("VF000", "VF001", "VF002", "VF003", "VF004", "VF005", "VF006", "VF010", "VF020", "VF030", "VF031", "VF033",
            "VF040", "VF041", "VF042", "VF043", "VF044", "VF045", "VF046", "VF050", "VF051", "VF052", "VF053", "VF054", "VF055",
            "VF060", "VF061", "VF070", "VF071", "VF072", "VF073"),
        .. MediaRules.All,
    ];
}
#endif
