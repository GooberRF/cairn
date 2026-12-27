#if CAIRN_MODULE_VBM
using System.Buffers.Binary;
using System.Text;
using Cairn.Formats;
using Cairn.Formats.Imaging;
using Cairn.Vbm;
#if CAIRN_MODULE_ATX
using Cairn.Atx.Imaging;
#endif

namespace Cairn.Automation.Handlers;

/// <summary>Volition bitmaps (.vbm).</summary>
public sealed class VbmHandler : IFormatHandler
{
    public string Id => "vbm";

    public string Title => "Volition bitmap";

    public IReadOnlyList<string> Extensions { get; } = [".vbm"];

    public FormatCapabilities Capabilities => FormatCapabilities.Inspect | FormatCapabilities.Check | FormatCapabilities.Convert;

    public int Claim(FileInput file)
    {
        byte[] head = file.Head(4);
        return head.Length == 4 && BinaryPrimitives.ReadUInt32LittleEndian(head) == VbmCodec.Signature ? Claims.Recognised
            : Extensions.Contains(file.Extension) ? Claims.ByName : Claims.NotMine;
    }

    public JsonObject Inspect(FileInput file, Session session, DetailLevel detail)
    {
        VbmReadResult read;
        try
        {
            read = VbmFile.Read(file.ReadAll(), file.Name);
        }
        catch (ImageDecodeException ex)
        {
            throw new AssetFormatException(ex.Message, ex);
        }
        var bitmap = read.File;
        var json = new JsonObject
        {
            ["version"] = bitmap.Version,
            ["width"] = bitmap.Width,
            ["height"] = bitmap.Height,
            ["pixelFormat"] = bitmap.Format.DisplayName(),
            ["alpha"] = bitmap.HasAlpha,
            ["frames"] = bitmap.FrameCount,
            ["fps"] = bitmap.Fps,
            ["mipLevels"] = bitmap.MipLevels,
        };
        if (detail == DetailLevel.Brief) return json;

        if (read.IsTruncated) json["declaredFrames"] = read.DeclaredFrameCount;
        json["facts"] = FileFacts.Rows(VbmFacts.For(bitmap, file.Size).Select(f => (f.Label, f.Value)));
        if (detail == DetailLevel.Full)
        {
            json["levels"] = new JsonArray([.. Enumerable.Range(0, bitmap.MipLevels).Select(level =>
            {
                var (width, height) = bitmap.LevelSize(level);
                return new JsonObject { ["width"] = width, ["height"] = height, ["bytes"] = bitmap.Frames[0].Levels[level].Length };
            })]);
            json["trailingBytes"] = bitmap.Trailing.Length;
        }
        return json;
    }

    public IReadOnlyList<Finding> Check(FileInput file, Session session)
    {
        IReadOnlyList<VbmProblem> problems;
        try
        {
            var read = VbmFile.Read(file.ReadAll(), file.Name);
            problems = VbmChecks.Check(read.File, read);
        }
        catch (ImageDecodeException ex)
        {
            problems = [VbmChecks.Unreadable(ex.Message)];
        }
        return [.. MediaRules.ForFile(file), .. problems.Select(p => new Finding(p.Code, Severities.From(p.Severity), p.Message))];
    }

    // frames are numbered from 0, as the files written are; a last frame of null is the bitmap's last
    private const string FirstFrame = "The first frame to write, counting from 0.", LastFrame = "The last frame to write; the bitmap's last when left out.";

    private sealed record FrameOptions(string? BaseName = null, int First = 0, int? Last = null);

    private static readonly ConversionOptions<FrameOptions> Frames = new ConversionOptions<FrameOptions>(new())
        .Text("baseName", "What the files are named before their number; the bitmap's name when left out.", o => o.BaseName, (o, v) => o with { BaseName = v })
        .Integer("firstFrame", FirstFrame, 0, null, o => o.First, (o, v) => o with { First = v!.Value })
        .Integer("lastFrame", LastFrame, 0, null, o => o.Last, (o, v) => o with { Last = v });

#if CAIRN_MODULE_ATX
    private sealed record AtxOptions(VbmImportOptions Import, string? Name = null, string? FrameName = null);

    private static readonly ConversionOptions<AtxOptions> Atx = new ConversionOptions<AtxOptions>(new(new()))
        .Text("atxName", "The .atx file's name; the bitmap's when left out, so that the game uses it in the bitmap's place.", o => o.Name, (o, v) => o with { Name = v })
        .Text("frameName", "What the frame files are named before their number; the bitmap's name, shortened to what the game takes, when left out.", o => o.FrameName, (o, v) => o with { FrameName = v })
        .Boolean("setFormat", "Write the bitmap's 16-bit format into the .atx, so that the game stores the frames as it did.", o => o.Import.SetFormatToMatchSource, (o, v) => o with { Import = o.Import with { SetFormatToMatchSource = v } })
        .OptionalChoice("animationMode", "How it plays; when left out, loop for an animation and static for a single frame.", o => o.Import.AnimationMode, (o, v) => o with { Import = o.Import with { AnimationMode = v } })
        .Integer("firstFrame", FirstFrame, 0, null, o => o.Import.FirstFrame, (o, v) => o with { Import = o.Import with { FirstFrame = v!.Value } })
        .Integer("lastFrame", LastFrame, 0, null, o => o.Import.LastFrame, (o, v) => o with { Import = o.Import with { LastFrame = v } })
        .Boolean("includeComments", "Start the .atx with comments that say where it came from.", o => o.Import.IncludeComments, (o, v) => o with { Import = o.Import with { IncludeComments = v } });
#endif

    public IReadOnlyList<ConversionSpec> Conversions(FileInput file) => file.Extension != ".vbm" ? [] :
    [
#if CAIRN_MODULE_ATX
        new(VbmImporter.Target, Atx.Specs),
#endif
        .. VbmFrameExport.Targets.Select(t => new ConversionSpec(t, Frames.Specs)),
    ];

    public ConversionPlan Convert(FileInput file, string target, JsonObject? options, Session session)
    {
#if CAIRN_MODULE_ATX
        if ("." + target == VbmImporter.Target.Extension) return ConvertToAtx(file, Atx.Read(options));
#endif
        var format = VbmFrameExport.FormatOf("." + target)!.Value;
        var chosen = Frames.Read(options);
        var read = MediaRules.Decoded(() => VbmFile.Read(file.ReadAll(), file.Name));
        var bitmap = read.File;
        CheckRange(file, chosen.First, chosen.Last, bitmap.FrameCount);
        string baseName = chosen.BaseName ?? VbmFrameExport.DefaultBaseName(file.Name);
        if (string.IsNullOrWhiteSpace(baseName) || baseName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw AutomationException.Usage("The option 'baseName' must be a plain file name.");

        int last = chosen.Last ?? bitmap.FrameCount - 1;
        long? size = format == VbmExportFormat.Tga ? TgaWriter.SizeOf(bitmap.Width, bitmap.Height, bitmap.HasAlpha) : null;
        // the folder only makes the names: where they go is the command's affair
        var files = VbmFrameExport.Plan(".", baseName, Enumerable.Range(chosen.First, last - chosen.First + 1), bitmap.FrameCount, format)
            .Select(f => new PlannedFile(Path.GetFileName(f.Path), size, () => MediaRules.Decoded(() => VbmFrameExport.Encode(bitmap, f.Frame, format))));
        var report = new List<Finding>();
        if (read.IsTruncated) report.Add(ConversionNotes.LeftOut($"The bitmap's header lists {read.DeclaredFrameCount} frames, but only {bitmap.FrameCount} are there."));
        if (bitmap.FrameCount > 1) report.Add(ConversionNotes.LeftOut($"The frame rate ({bitmap.Fps} a second) is not kept: images have none."));
        return new ConversionPlan([.. files], report);
    }

#if CAIRN_MODULE_ATX
    private static ConversionPlan ConvertToAtx(FileInput file, AtxOptions options)
    {
        byte[] bytes = file.ReadAll();
        string name = file.Container is null ? file.Name : VbmImportPlan.SourceNameForEntry(file.Name);
        var info = MediaRules.Decoded(() => VbmCodec.ReadInfo(bytes, name));
        CheckRange(file, options.Import.FirstFrame, options.Import.LastFrame, info.FrameCount);
        var plan = VbmImportPlan.Create(info, name, ".", options.Name, options.FrameName, options.Import);
        if (!plan.CanRun)
        {
            return new ConversionPlan([], plan.Messages.Count == 0 ? [ConversionNotes.Blocked("There is nothing to import.")]
                : [.. plan.Messages.Select(m => m.Severity switch { VbmImportSeverity.Error => ConversionNotes.Blocked(m.Text), VbmImportSeverity.Note => ConversionNotes.Note(m.Text), _ => ConversionNotes.Changed(m.Text) })]);
        }
        var files = new List<PlannedFile> { new(plan.AtxFileName, Encoding.UTF8.GetBytes(plan.AtxText)) };
        files.AddRange(plan.FrameFileNames.Select((n, i) => new PlannedFile(n, plan.FrameSizeBytes, () => MediaRules.Decoded(() => VbmImporter.EncodeFrame(bytes, plan, i)))));
        return new ConversionPlan(files,
        [
            .. plan.Messages.Select(m => m.Severity == VbmImportSeverity.Note ? ConversionNotes.Note(m.Text) : ConversionNotes.Changed(m.Text)),
            ConversionNotes.Note(plan.SupersedeNote),
        ]);
    }
#endif

    private static void CheckRange(FileInput file, int first, int? last, int count)
    {
        if (first >= count || last >= count || last < first)
            throw AutomationException.Usage($"'{file.Name}' has no such frames: it has {count}, numbered from 0, and firstFrame may not be above lastFrame.");
    }

    public IReadOnlyList<RuleInfo> Rules { get; } =
    [
        .. MediaRules.Documented("VBM001", "VBM002", "VBM003", "VBM004", "VBM005", "VBM006", "VBM007", "VBM008", "VBM009", "VBM010"),
        .. MediaRules.All,
    ];
}
#endif
