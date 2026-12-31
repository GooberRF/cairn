#if CAIRN_MODULE_ATX
using Cairn.Atx.Editing;
using Cairn.Atx.Linting;
using Cairn.Atx.Model;
using Cairn.Atx.Parsing;
using Cairn.Atx.Playback;
using Cairn.Atx.Schema;
using Cairn.Atx.Text;
using Cairn.Atx.Workspace;
using Cairn.Formats;

namespace Cairn.Automation.Handlers;

/// <summary>Animated textures (.atx).</summary>
public sealed class AtxHandler : ITextHandler
{
    public string Id => "atx";

    public string Title => "Animated texture";

    public IReadOnlyList<string> Extensions { get; } = [".atx"];

    public FormatCapabilities Capabilities => FormatCapabilities.Inspect | FormatCapabilities.Check | FormatCapabilities.Fix | FormatCapabilities.Text | FormatCapabilities.Save;

    public int Claim(FileInput file) => Extensions.Contains(file.Extension) ? Claims.ByName : Claims.NotMine;

    public TextContent ReadText(FileInput file)
    {
        var (text, encoding) = Decode(file);
        return Content(text, encoding, new LineMap(text));
    }

    public JsonObject Inspect(FileInput file, Session session, DetailLevel detail)
    {
        var (text, encoding) = Decode(file);
        var parse = AtxParser.Parse(text);
        var map = new LineMap(text);
        var json = new JsonObject();
        Content(text, encoding, map).Describe(json);
        json["lines"] = map.LineCount;
        if (parse.Model is not { } model)
        {
            // the check command gives every problem with its place
            json["error"] = parse.Diagnostics.FirstOrDefault()?.Message ?? "The text cannot be read.";
            return json;
        }

        var header = model.Header;
        json["frames"] = model.Frames.Count;
        json["animationMode"] = AtxSchema.AnimationModeLabel(header.EffectiveAnimationMode);
        json["frameTimeMs"] = header.EffectiveFrameTimeMs;
        // Random never repeats itself, so for it this is the time all frames take together
        json[header.EffectiveAnimationMode == AtxAnimationMode.Random ? "allFramesMs" : "cycleMs"] = AtxPlayback.CycleDurationMs(model);
        if (detail == DetailLevel.Brief) return json;

        json["initiallyOn"] = header.EffectiveInitiallyOn;
        if (header.RandomStart is not null) json["randomStart"] = header.EffectiveRandomStart;
        json["pixelFormat"] = header.EffectiveFormat;
        json["alphaMask"] = header.EffectiveAlphaMask;
        json["material"] = header.EffectiveMaterial;
        if (model.Render.IsPresent) json["render"] = Render(model.Render);
        var maps = model.Maps.Where(m => m.IsPresent).ToDictionary(m => m.Scope, Map);
        foreach (var (scope, settings) in maps) json[AtxSchema.TableName(scope)] = settings;
        json["standardLayout"] = parse.IsCanonical;
        if (detail == DetailLevel.Full)
        {
            var assets = AtxAssetLinter.Analyze(parse, session.ResolverFor(file), Options(file));
            if (assets.EffectiveFormat is { } format) json["storedFormat"] = Cairn.Formats.Imaging.EngineFormats.DisplayName(format);
            if (assets.Mask is { } mask) json["mask"] = Image(mask, new JsonObject());
            foreach (var (scope, image) in assets.Maps) maps[scope]["image"] = Image(image, new JsonObject());
            json["frameList"] = new JsonArray([.. assets.Frames.Select(f =>
            {
                var frame = Image(f, new JsonObject { ["frame"] = f.Index });
                frame["timeMs"] = model.FrameTimeMs(f.Index);
                if (model.MaterialFor(f.Index) is { } material) frame["material"] = material;
                return frame;
            })]);
        }
        json["references"] = JsonOutput.Array(model.ReferencedImages);
        return json;
    }

    /// <summary>What the game uses for each setting of [render], the ones the file leaves out included.</summary>
    private static JsonObject Render(AtxRender render) => new()
    {
        ["wrapU"] = AtxSchema.WrapToken(render.EffectiveWrapU),
        ["wrapV"] = AtxSchema.WrapToken(render.EffectiveWrapV),
        ["filter"] = AtxSchema.FilterToken(render.EffectiveFilter),
        ["scrollU"] = render.EffectiveScrollU,
        ["scrollV"] = render.EffectiveScrollV,
        ["selfIllumination"] = render.EffectiveSelfIllumination,
        ["alphaTest"] = render.EffectiveAlphaTest,
        ["color"] = render.EffectiveColor.ToString(),
    };

    /// <summary>What the game uses for each setting of a section that names an image.</summary>
    private static JsonObject Map(AtxMap map)
    {
        var json = new JsonObject { ["enabled"] = map.EffectiveEnabled };
        // the game reads nothing more of a section that is off or that it leaves out
        if (map.IsDropped) json["ignored"] = true;
        if (!map.IsUsed) return json;
        if (map.EffectiveTexture is { } texture) json["texture"] = texture;
        switch (map)
        {
            case AtxDetail detail:
                json["scale"] = detail.EffectiveScale;
                json["strength"] = detail.EffectiveStrength;
                break;
            case AtxNormal normal:
                json["strength"] = normal.EffectiveStrength;
                break;
            case AtxGlow glow:
                json["strength"] = glow.EffectiveStrength;
                json["color"] = glow.EffectiveColor.ToString();
                json["pulseSpeed"] = glow.EffectivePulseSpeed;
                json["pulseColor"] = glow.EffectivePulseColor.ToString();
                break;
            case AtxSpecular specular:
                json["strength"] = specular.EffectiveStrength;
                json["gloss"] = specular.EffectiveGloss;
                break;
            case AtxHeight height:
                json["scale"] = height.EffectiveScale;
                break;
        }
        return json;
    }

    public bool CanChange(FileInput file) => Extensions.Contains(file.Extension);

    // the window saves everything as UTF-8; here a change is no more than was asked for, so the encoding stays
    public EncodedText Encode(string name, string text, FileInput? replaces) => Encode(text, replaces);

    public byte[] Fix(FileInput file, int finding, int fix, Session session)
    {
        var (parse, problems) = Lint(file, session);
        var chosen = Repairs(problems[finding], parse)[fix];
        var edits = chosen.Kind == QuickFixKind.ConvertToStandardLayout ? new AtxEditor(parse.Text, parse).Normalize() : chosen.Apply();
        var encoded = Encode(edits.Apply(parse.Text), file);
        if (encoded.Unencodable.Count > 0) throw AutomationException.Failed($"The repair writes characters that {encoded.Encoding} cannot hold: {string.Join(' ', encoded.Unencodable)}.");
        return encoded.Data;
    }

    private static EncodedText Encode(string text, FileInput? replaces)
    {
        var (before, encoding) = replaces is null ? (string.Empty, AtxFileEncoding.Utf8) : Decode(replaces);
        var ansi = TextCodePage.Current;
        // bytes the code page gives no character of their own would come back as others, on lines nobody changed
        if (encoding == AtxFileEncoding.Ansi && !AtxTextFiles.Encode(before, encoding, ansi).AsSpan().SequenceEqual(replaces!.ReadAll()))
            throw AutomationException.Failed($"'{replaces.Name}' holds bytes that stand for nothing in {AtxTextFiles.DescribeEncoding(encoding, ansi)}, so it cannot be written back as it is. Nothing was written. Give the code page it is in with --codepage.");
        return new EncodedText(AtxTextFiles.Encode(text, encoding, ansi), AtxTextFiles.DescribeEncoding(encoding, ansi), AtxTextFiles.Unencodable(text, encoding, ansi));
    }

    public IReadOnlyList<Finding> Check(FileInput file, Session session)
    {
        var (parse, problems) = Lint(file, session);
        var map = new LineMap(parse.Text);
        return [.. problems.Select(d => ToFinding(d, parse, map))];
    }

    private static (AtxParseResult Parse, IReadOnlyList<Diagnostic> Problems) Lint(FileInput file, Session session)
    {
        var parse = AtxParser.Parse(Decode(file).Text);
        var options = Options(file);
        return (parse, [.. AtxLinter.Analyze(parse, options).Concat(AtxAssetLinter.Analyze(parse, session.ResolverFor(file), options).Diagnostics).OrderBy(d => d.Span.Start)]);
    }

    /// <summary>The repairs that need no person. The editor makes no edit to text it cannot read.</summary>
    private static IReadOnlyList<QuickFix> Repairs(Diagnostic diagnostic, AtxParseResult parse) => [.. diagnostic.QuickFixes.Where(f => !parse.HasSyntaxErrors
        && (f.Kind == QuickFixKind.Edit || (f.Kind == QuickFixKind.ConvertToStandardLayout && !parse.IsCanonical)))];

    public IReadOnlyList<string> CheckNotes(FileInput file, IReadOnlyList<Finding> findings, Session session)
    {
        ArgumentNullException.ThrowIfNull(findings);
        var notes = new List<string>();
        if (!session.HasAssetSources && findings.Any(f => f.Code is AtxRules.FrameImageNotFound or AtxRules.MaskNotFound or AtxRules.DetailTextureNotFound or AtxRules.MapNotFound))
            notes.Add("Animated textures: images were looked for only next to the file, because there is no game folder and no search folder. One reported as not found may be in the game. Give --game-dir or --search.");
        var encoding = Decode(file).Encoding;
        if (encoding is not (AtxFileEncoding.Utf8 or AtxFileEncoding.Utf8Bom))
        {
            notes.Add($"'{file.Name}' is not UTF-8, which the game expects: it was read as {AtxTextFiles.DescribeEncoding(encoding, TextCodePage.Current)}."
                + (encoding == AtxFileEncoding.Ansi ? " If that is not the code page it was written in, give the right one with --codepage." : string.Empty));
        }
        return notes;
    }

    public IReadOnlyList<RuleInfo> Rules { get; } =
        [.. AtxRules.All.Select(r => new RuleInfo(r.Code, r.Title, r.Severity is { } severity ? Severities.From(severity) : null, r.Help))];

    private static Finding ToFinding(Diagnostic diagnostic, AtxParseResult parse, LineMap map)
    {
        var (line, column) = map.LineColumn(diagnostic.Span.Start);
        return new Finding(diagnostic.Code, Severities.From(diagnostic.Severity), diagnostic.Message)
        {
            Help = diagnostic.Help,
            Location = new JsonObject { ["line"] = line, ["column"] = column },
            Fixes = [.. Repairs(diagnostic, parse).Select((f, i) => new FindingFix($"{i}", f.Title))],
            Manual = [.. diagnostic.QuickFixes.Select(Manual).OfType<string>()],
        };
    }

    /// <summary>What a person has to do for a repair that opens a window in the app; null for the others.</summary>
    private static string? Manual(QuickFix fix) => fix.Kind switch
    {
        QuickFixKind.LocateFile => $"Locate the missing file: {fix.Payload}",
        QuickFixKind.AddFrames => "Choose the images to add as frames.",
        QuickFixKind.OpenSearchSettings => "Name the folder that holds the file with --search, or add it to the search folders in Cairn's settings.",
        _ => null,
    };

    private static JsonObject Image(ResolvedAsset asset, JsonObject json)
    {
        json["file"] = asset.RequestedName;
        if (asset.Location is { } location)
        {
            json["foundIn"] = JsonOutput.Path(location.DisplayLocation);
            if (location.IsSupersede) json["foundAs"] = location.ResolvedName;
        }
        else
        {
            json["found"] = false;
        }
        if (asset.Info is { } info)
        {
            json["width"] = info.Width;
            json["height"] = info.Height;
            json["pixelFormat"] = Cairn.Formats.Imaging.EngineFormats.DisplayName(info.Format);
            if (info.MipLevels is { } mips) json["mipLevels"] = mips;
        }
        if (asset.Error is { } error) json["error"] = error;
        return json;
    }

    private static LintOptions Options(FileInput file) => new() { DocumentPath = file.DiskPath ?? file.Name };

    private static (string Text, AtxFileEncoding Encoding) Decode(FileInput file)
    {
        if (file.Size > AtxTextFiles.MaxFileBytes) throw new AssetFormatException($"'{file.Name}' is too large for an animated texture ({file.Size:N0} bytes; the game loads at most {AtxTextFiles.MaxFileBytes:N0}).");
        return AtxTextFiles.Decode(file.ReadAll(), TextCodePage.Current);
    }

    private static TextContent Content(string text, AtxFileEncoding encoding, LineMap map)
    {
        var newLine = LineEndings.Detect(text);
        return new TextContent(text, AtxTextFiles.DescribeEncoding(encoding, TextCodePage.Current), newLine.ToString().ToUpperInvariant(), LineEndings.Normalize(text, newLine) != text,
            [.. Enumerable.Range(0, map.LineCount).Select(map.GetLine)]);
    }
}
#endif
