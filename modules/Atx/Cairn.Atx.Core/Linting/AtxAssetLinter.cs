using Cairn.Assets;
using Cairn.Atx.Editing;
using Cairn.Formats.Imaging;
using Cairn.Atx.Model;
using Cairn.Atx.Parsing;
using Cairn.Atx.Playback;
using Cairn.Atx.Schema;

namespace Cairn.Atx.Linting;

/// <summary>Where one referenced image ended up, and what it turned out to be.</summary>
/// <param name="Index">Frame index, -1 for the alpha mask, or -2 for the detail texture and the other maps.</param>
/// <param name="RequestedName">The name written in the .atx.</param>
/// <param name="Location">Where it was found, or null when nothing matched.</param>
/// <param name="Info">What the engine would make of it, or null when it could not be read.</param>
/// <param name="Error">Why it could not be read, when <paramref name="Info"/> is null.</param>
public sealed record ResolvedAsset(
    int Index, string RequestedName, AssetLocation? Location, ImageInfo? Info, string? Error);

/// <summary>Everything the asset pass found, for both the problems list and the frame inspector.</summary>
/// <param name="Diagnostics">Problems to merge into the document's diagnostics.</param>
/// <param name="Frames">One entry per frame, in order.</param>
/// <param name="Mask">The alpha mask, when the header names one.</param>
/// <param name="EffectiveFormat">
/// The format the engine will actually store frames in, after the target format and any alpha-mask
/// promotion, or null when frame 0 could not be read.
/// </param>
public sealed record AssetAnalysis(
    IReadOnlyList<Diagnostic> Diagnostics,
    IReadOnlyList<ResolvedAsset> Frames,
    ResolvedAsset? Mask,
    EngineFormat? EffectiveFormat)
{
    /// <summary>The detail texture, when <c>[detail]</c> names one the game would look for.</summary>
    public ResolvedAsset? Detail => Maps.GetValueOrDefault(AtxKeyScope.Detail);

    /// <summary>The image of each section that names one the game would look for, <c>[detail]</c> included.</summary>
    public IReadOnlyDictionary<AtxKeyScope, ResolvedAsset> Maps { get; init; } = new Dictionary<AtxKeyScope, ResolvedAsset>();
}

/// <summary>
/// The half of the linter that needs files on disk: whether every image exists, whether the
/// frames agree with each other, and whether the alpha mask and format are usable. Runs on a
/// background thread and is cancellable, because VPP indexing and image probing are not instant.
/// </summary>
public static class AtxAssetLinter
{
    /// <summary>Runs the asset rules on a background thread.</summary>
    public static Task<AssetAnalysis> AnalyzeAsync(
        AtxParseResult parse, AssetResolver resolver, LintOptions? options = null,
        CancellationToken cancellationToken = default) =>
        Task.Run(() => Analyze(parse, resolver, options, cancellationToken), cancellationToken);

    /// <summary>Runs the asset rules synchronously. Prefer <see cref="AnalyzeAsync"/> from the UI.</summary>
    public static AssetAnalysis Analyze(
        AtxParseResult parse, AssetResolver resolver, LintOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(parse);
        ArgumentNullException.ThrowIfNull(resolver);

        var model = parse.Model;
        if (model is null) return new AssetAnalysis([], [], null, null);

        var editor = new AtxEditor(parse.Text, parse);
        var diagnostics = new List<Diagnostic>();
        var frames = new List<ResolvedAsset>();
        var missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < model.Frames.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var frame = model.Frames[i];
            string? name = frame.EffectiveFile;
            if (name is null || name.EndsWith(".atx", StringComparison.OrdinalIgnoreCase))
            {
                frames.Add(new ResolvedAsset(i, name ?? string.Empty, null, null, null));
                continue; // already reported by the structural pass
            }
            frames.Add(Resolve(resolver, i, name, missing, cancellationToken));
        }

        // Frame existence and readability.
        for (int i = 0; i < frames.Count; i++)
        {
            var frame = frames[i];
            // Frames the structural pass already rejected (no file, or a nested .atx) are skipped.
            if (frame.RequestedName.Length == 0
                || frame.RequestedName.EndsWith(".atx", StringComparison.OrdinalIgnoreCase)) continue;
            var span = model.Frames[i].File?.ValueSpan ?? model.Frames[i].HeaderSpan;
            if (frame.Location is null)
            {
                diagnostics.Add(new Diagnostic(
                    AtxRules.FrameImageNotFound, DiagnosticSeverity.Warning,
                    $"Frame {i}: '{frame.RequestedName}' was not found next to this .atx, in your "
                    + "search folders, or in the game's VPP archives.",
                    "Put the image in the same folder as the .atx file, add its folder under "
                    + "Settings > Search folders, or use Locate file… to pick it. The game will "
                    + "fail to load this texture until it can find the image.",
                    span, i, AtxSchema.KeyFile,
                    [
                        new QuickFix("Locate file…", QuickFixKind.LocateFile, null, frame.RequestedName),
                        new QuickFix("Search folders…", QuickFixKind.OpenSearchSettings),
                    ]));
            }
            else if (frame.Info is null)
            {
                diagnostics.Add(new Diagnostic(
                    AtxRules.ImageUnreadable, DiagnosticSeverity.Warning,
                    $"Frame {i}: '{frame.Location.ResolvedName}' was found in {frame.Location.DisplayLocation} "
                    + $"but could not be read. {frame.Error}",
                    "Re-export the image, or check that it is not a partially written file. Until it "
                    + "reads, its size and format cannot be checked against the other frames.",
                    span, i, AtxSchema.KeyFile));
            }
            int index = i;
            CheckSuperseded(diagnostics, resolver, frame, AtxKeyScope.Frame, AtxSchema.KeyFile, $"Frame {i}: ", span,
                name => editor.SetFrameValue([index], AtxSchema.KeyFile, AtxValue.String(name)), cancellationToken);
        }

        // The game always measures every frame against frame 0 and refuses the whole texture if
        // frame 0 itself will not load. When frame 0 is missing or unreadable we still compare the
        // rest to each other — but the messages must name the frame we actually compared against,
        // never call it "frame 0".
        var first = frames.FirstOrDefault(f => f.Info is not null);
        var reference = first?.Info;

        if (reference is not null)
        {
            for (int i = 0; i < frames.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var frame = frames[i];
                if (frame.Info is null || ReferenceEquals(frame, first)) continue;
                var span = model.Frames[i].File?.ValueSpan ?? model.Frames[i].HeaderSpan;
                CompareToReference(diagnostics, frame, first!, reference, span, i);
            }
        }

        // Alpha mask.
        ResolvedAsset? mask = null;
        string? maskName = model.Header.EffectiveAlphaMask;
        if (maskName?.EndsWith(".atx", StringComparison.OrdinalIgnoreCase) == true) maskName = null; // reported by the structural pass
        if (maskName is not null)
        {
            cancellationToken.ThrowIfCancellationRequested();
            mask = Resolve(resolver, -1, maskName, missing, cancellationToken);
            var span = model.Header.AlphaMask!.ValueSpan;
            CheckSuperseded(diagnostics, resolver, mask, AtxKeyScope.Header, AtxSchema.KeyAlphaMask, "The alpha mask: ", span,
                name => editor.SetHeaderValue(AtxSchema.KeyAlphaMask, AtxValue.String(name)), cancellationToken);
            if (mask.Location is null)
            {
                diagnostics.Add(new Diagnostic(
                    AtxRules.MaskNotFound, DiagnosticSeverity.Warning,
                    $"The alpha mask '{maskName}' was not found next to this .atx, in your search "
                    + "folders, or in the game's VPP archives.",
                    "Put the mask image beside the .atx file, add its folder under Settings > Search "
                    + "folders, or use Locate file… to pick it.",
                    span, null, AtxSchema.KeyAlphaMask,
                    [
                        new QuickFix("Locate file…", QuickFixKind.LocateFile, null, maskName),
                        new QuickFix("Search folders…", QuickFixKind.OpenSearchSettings),
                    ]));
            }
            else if (mask.Info is null)
            {
                diagnostics.Add(new Diagnostic(
                    AtxRules.ImageUnreadable, DiagnosticSeverity.Warning,
                    $"The alpha mask '{mask.Location.ResolvedName}' was found in "
                    + $"{mask.Location.DisplayLocation} but could not be read. {mask.Error}",
                    "Re-export the mask as an 8-bit greyscale image.",
                    span, null, AtxSchema.KeyAlphaMask));
            }
            else
            {
                if (!EngineFormats.IsEightBitMask(mask.Info.Format))
                {
                    diagnostics.Add(new Diagnostic(
                        AtxRules.MaskNotGreyscale, DiagnosticSeverity.Error,
                        $"The alpha mask '{mask.Location.ResolvedName}' is "
                        + $"{EngineFormats.DisplayName(mask.Info.Format)}, but a mask must be 8-bit greyscale.",
                        "Re-export the mask as an 8-bit greyscale (or 8-bit paletted) TGA or VBM. "
                        + "The game refuses to load the texture otherwise.",
                        span, null, AtxSchema.KeyAlphaMask));
                }
                if (reference is not null)
                {
                    if (mask.Info.Width != reference.Width || mask.Info.Height != reference.Height)
                    {
                        diagnostics.Add(new Diagnostic(
                            AtxRules.MaskMismatch, DiagnosticSeverity.Error,
                            $"The alpha mask is {mask.Info.Width} x {mask.Info.Height} but "
                            + $"{Reference(first!)} is {reference.Width} x {reference.Height}.",
                            "Resize the mask so it matches frame 0 exactly. The game refuses to load "
                            + "the texture otherwise.",
                            span, null, AtxSchema.KeyAlphaMask));
                    }
                    else if (ImageComparison.MipsDiffer(mask.Info, reference, ShortReference(first!),
                        out string mipText, out bool certain))
                    {
                        diagnostics.Add(new Diagnostic(
                            AtxRules.MaskMismatch,
                            certain ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning,
                            $"The alpha mask's mip levels do not match {Reference(first!)}: {mipText}.",
                            "Re-export the mask with the same mip settings as the frames, or remove "
                            + "the mip levels from both.",
                            span, null, AtxSchema.KeyAlphaMask));
                    }
                }
            }
        }

        // Format conversion feasibility (the transform block of parse_and_load).
        EngineFormat? effective = null;
        if (reference is not null)
        {
            var target = AtxSchema.ParseFormatToken(model.Header.EffectiveFormat)?.Format;
            bool hasMask = maskName is not null;
            effective = AlphaMask.EffectiveFormat(reference.Format, target, hasMask);

            bool formatChange = target is { } t && t != reference.Format;
            if ((formatChange || hasMask) && !EngineFormats.IsUncompressedRgb(reference.Format))
            {
                bool blameFormat = formatChange;
                var span = blameFormat
                    ? model.Header.Format!.ValueSpan
                    : model.Header.AlphaMask!.ValueSpan;
                string key = blameFormat ? AtxSchema.KeyFormat : AtxSchema.KeyAlphaMask;
                diagnostics.Add(new Diagnostic(
                    AtxRules.CompressedTransform, DiagnosticSeverity.Error,
                    $"The frames are {EngineFormats.DisplayName(reference.Format)}, which the game "
                    + $"cannot transform, so '{key}' makes it refuse to load this texture.",
                    EngineFormats.IsCompressed(reference.Format)
                        ? "DXT-compressed images are uploaded as-is. Remove the line, or export the "
                          + "frames as uncompressed images (.tga or .png) instead."
                        : "Only 565, 4444, 1555, 888 and 8888 images can be transformed. Remove the "
                          + "line, or export the frames in one of those formats.",
                    span, null, key,
                    [new QuickFix("Remove key", QuickFixKind.Edit, () => editor.RemoveHeaderKey(key))]));
            }
            else if (hasMask && model.Header.EffectiveFormat is null
                && EngineFormats.IsUncompressedRgb(reference.Format))
            {
                // With no `format` key the promotion applies to whatever the frames already are.
                // The structural pass cannot see that, so the note belongs here.
                var maskSpan = model.Header.AlphaMask!.ValueSpan;
                if (!EngineFormats.HasAlpha(reference.Format))
                {
                    diagnostics.Add(new Diagnostic(
                        AtxRules.MaskPromotesFormat, DiagnosticSeverity.Info,
                        $"The frames are {EngineFormats.DisplayName(reference.Format)}, which has no "
                        + $"transparency, so the alpha mask makes the game store them as "
                        + $"{EngineFormats.DisplayName(effective!.Value)} instead.",
                        "This is fine — it just uses more memory than the frames do on disk. Set "
                        + "format explicitly if you would rather say so in the file.",
                        maskSpan, null, AtxSchema.KeyAlphaMask));
                }
                else if (reference.Format == EngineFormat.Argb1555)
                {
                    diagnostics.Add(new Diagnostic(
                        AtxRules.MaskWith1555, DiagnosticSeverity.Info,
                        "The frames are 1555 ARGB, which only stores transparency as fully on or "
                        + "fully off, so the alpha mask will be reduced to hard edges.",
                        "Anything 50% grey or lighter in the mask becomes opaque, the rest becomes "
                        + "invisible. Add format = \"4444\" or format = \"8888\" for soft edges.",
                        maskSpan, null, AtxSchema.KeyAlphaMask));
                }
            }
        }

        // A frame that cannot be read may have an alpha channel, so all of them have to be known.
        if (model.Render.EffectiveAlphaTest > 0 && model.Header.EffectiveAlphaMask is null
            && effective is { } stored && frames.All(f => f.Info is not null)
            && (!MayHaveAlpha(stored) || frames.All(f => !MayHaveAlpha(f.Info!.Format))))
        {
            diagnostics.Add(new Diagnostic(
                AtxRules.AlphaTestWithoutAlpha, DiagnosticSeverity.Info,
                "alpha_test has no effect here: the frames have no transparency and there is no alpha_mask.",
                "Use images with an alpha channel, add an alpha_mask, or remove the line.",
                model.Render.AlphaTest!.ValueSpan, null, AtxSchema.KeyAlphaTest,
                [new QuickFix("Remove key", QuickFixKind.Edit,
                    () => editor.RemoveTableKey(AtxKeyScope.Render, AtxSchema.KeyAlphaTest))]) { Scope = AtxKeyScope.Render });
        }

        var maps = new Dictionary<AtxKeyScope, ResolvedAsset>();
        foreach (var map in model.Maps)
        {
            if (map.EffectiveTexture is not { } name) continue;
            cancellationToken.ThrowIfCancellationRequested();
            maps[map.Scope] = Resolve(resolver, -2, name, missing, cancellationToken);
            CheckMap(diagnostics, resolver, maps[map.Scope], map, editor, options?.DocumentPath, cancellationToken);
        }

        return new AssetAnalysis(diagnostics, frames, mask, effective) { Maps = maps };
    }

    /// <summary>DXT1 can hold cut-out pixels, which the format alone does not tell.</summary>
    private static bool MayHaveAlpha(EngineFormat format) =>
        EngineFormats.HasAlpha(format) || EngineFormats.IsCompressed(format);

    private static void CheckMap(
        List<Diagnostic> diagnostics, AssetResolver resolver, ResolvedAsset image, AtxMap map, AtxEditor editor,
        string? documentPath, CancellationToken cancellationToken)
    {
        var scope = map.Scope;
        string what = AtxSchema.MapName(scope);
        var span = map.Texture!.ValueSpan;

        // Asked for a map, the game tries the .atx of that name first, this file included.
        string animated = AtxSchema.StripTextureExtension(Path.GetFileName(image.RequestedName)) + ".atx";
        bool isThisFile = string.Equals(animated, Path.GetFileName(documentPath), StringComparison.OrdinalIgnoreCase);
        if (isThisFile || ExistsExactly(resolver, animated, cancellationToken))
        {
            Report(AtxRules.MapIsAtx,
                $"The {what} '{image.RequestedName}' has the name of an animated texture, "
                + (isThisFile ? "this one" : $"'{animated}'")
                + $". The game finds the .atx first and cannot use it as a map, so the {AtxSchema.SectionText(scope)} section does nothing.",
                "Give the image a name that no .atx file has, and write the new name here.");
            return;
        }

        if (image.Location is null)
        {
            Report(scope == AtxKeyScope.Detail ? AtxRules.DetailTextureNotFound : AtxRules.MapNotFound,
                $"The {what} '{image.RequestedName}' was not found next to this .atx, in your search "
                + "folders, or in the game's VPP archives.",
                "Put the image beside the .atx file, add its folder under Settings > Search folders, or use "
                + "Locate file… to pick it. The texture still loads without it, but " + scope switch
                {
                    AtxKeyScope.Detail => "shows no detail.",
                    AtxKeyScope.Normal => "shows no bumps.",
                    AtxKeyScope.Glow => "does not glow.",
                    AtxKeyScope.Specular => "does not shine.",
                    _ => "looks flat.",
                },
                new QuickFix("Locate file…", QuickFixKind.LocateFile, null, image.RequestedName),
                new QuickFix("Search folders…", QuickFixKind.OpenSearchSettings));
            return;
        }

        CheckSuperseded(diagnostics, resolver, image, scope, AtxSchema.KeyTexture, $"The {what}: ", span,
            name => editor.SetTableValue(scope, AtxSchema.KeyTexture, AtxValue.String(name)), cancellationToken);
        if (image.Info is null)
        {
            Report(AtxRules.ImageUnreadable,
                $"The {what} '{image.Location.ResolvedName}' was found in "
                + $"{image.Location.DisplayLocation} but could not be read. {image.Error}",
                "Re-export the image, or check that it is not a partially written file.");
        }
        else if (scope == AtxKeyScope.Normal && AverageColor(resolver, image.Location, image.Info) is { } average
            && (Math.Abs(average.R - 128) > NormalTilt || Math.Abs(average.G - 128) > NormalTilt || average.B < NormalBlue))
        {
            diagnostics.Add(new Diagnostic(
                AtxRules.NormalMapUnusual, DiagnosticSeverity.Info,
                $"The normal map '{image.Location.ResolvedName}' averages to ({average.R}, {average.G}, {average.B}), but a "
                + "normal map averages close to (128, 128, 255), a light blue. Its bumps may be lit wrongly.",
                "The game reads a tangent-space map with all three channels: red to the right, green up, blue out of "
                + "the surface. A map with only two channels, an object-space map and an ordinary picture do not work.",
                span, null, AtxSchema.KeyTexture) { Scope = scope });
        }
        else if (scope == AtxKeyScope.Detail && MeanBrightness(resolver, image.Location, image.Info) is < DetailImage.DarkestMean)
        {
            Report(AtxRules.DetailTextureDark,
                $"The detail texture '{image.Location.ResolvedName}' is almost black, so the game does not use it and the "
                + "texture shows no detail.",
                "A detail texture brightens and darkens around its own average, so it needs one: use a greyscale image "
                + "around middle grey. The least the game takes is 4 of 255 on average.");
        }

        void Report(string code, string message, string help, params QuickFix[] fixes) => diagnostics.Add(new Diagnostic(
            code, DiagnosticSeverity.Warning, message, help, span, null, AtxSchema.KeyTexture, fixes) { Scope = scope });
    }

    /// <summary>
    /// How far from the middle red and green may be on average, and how little blue, before an image looks
    /// unlike a normal map. A real one stays well inside: bumps lean every way, and point outward.
    /// </summary>
    private const int NormalTilt = 32, NormalBlue = 160;

    /// <summary>The most pixels that are read for an average.</summary>
    private const long MaxAveragedPixels = 4096L * 4096;

    /// <summary>The average colour of an image, or null when it is too large or its pixels cannot be read.</summary>
    private static AtxColor? AverageColor(AssetResolver resolver, AssetLocation location, ImageInfo info) =>
        Averaged(resolver, location, info, "average-colour", 256, image =>
        {
            var pixels = image.Pixels;
            long red = 0, green = 0, blue = 0, count = Math.Max(1, pixels.Length / 4);
            for (int i = 0; i + 3 < pixels.Length; i += 4)
            {
                blue += pixels[i];
                green += pixels[i + 1];
                red += pixels[i + 2];
            }
            return new AtxColor((byte)(red / count), (byte)(green / count), (byte)(blue / count));
        });

    /// <summary>The average brightness of an image as the game measures it, from every pixel, or null like the colour.</summary>
    private static double? MeanBrightness(AssetResolver resolver, AssetLocation location, ImageInfo info) =>
        Averaged(resolver, location, info, "mean-brightness", 0, DetailImage.MeanBrightness);

    private static T? Averaged<T>(
        AssetResolver resolver, AssetLocation location, ImageInfo info, string kind, int size, Func<BgraImage, T> average)
        where T : struct
    {
        if ((long)info.Width * info.Height > MaxAveragedPixels) return null;
        try
        {
            return resolver.Cache.GetOrProbe(location, kind, (stream, name) => average(ImageDecoder.Decode(stream, name, size)));
        }
        catch (Exception ex) when (ex is ImageDecodeException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Another file of the same name that the game takes in place of the one that is named.</summary>
    private static void CheckSuperseded(
        List<Diagnostic> diagnostics, AssetResolver resolver, ResolvedAsset image, AtxKeyScope scope, string key,
        string where, Text.TextSpan span, Func<string, Text.TextEditBatch> use, CancellationToken cancellationToken)
    {
        if (image.Location is not { IsSupersede: true } location) return;
        string named = location.RequestedName, found = location.ResolvedName;
        diagnostics.Add(new Diagnostic(
            AtxRules.ImageSuperseded, DiagnosticSeverity.Warning,
            ExistsExactly(resolver, named, cancellationToken)
                ? $"{where}the game does not load '{named}' but '{found}', because it looks for that file type first."
                : $"{where}there is no '{named}'. The game loads '{found}' in its place, but the level editor does not "
                  + "pack it with a level.",
            $"Write '{found}' here if that is the image you want; otherwise remove or rename that file.",
            span, scope == AtxKeyScope.Frame ? image.Index : null, key,
            [new QuickFix($"Use '{found}'", QuickFixKind.Edit, () => use(found))]) { Scope = scope });
    }

    private static bool ExistsExactly(AssetResolver resolver, string name, CancellationToken cancellationToken)
    {
        try
        {
            return resolver.ResolveExact(name, cancellationToken) is not null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void CompareToReference(
        List<Diagnostic> diagnostics, ResolvedAsset frame, ResolvedAsset first,
        ImageInfo reference, Text.TextSpan span, int index)
    {
        // The rules themselves live in ImageComparison, so the VPP browser's "doesn't match this
        // texture's frames" note and this diagnostic can never drift apart.
        var problems = ImageComparison.Differences(
            frame.Info!, reference, ShortReference(first), out bool certain);
        if (problems.Count == 0) return;

        diagnostics.Add(new Diagnostic(
            AtxRules.FrameMismatch,
            certain ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning,
            $"Frame {index} ('{frame.RequestedName}') does not match {Reference(first)}: "
            + string.Join("; ", problems) + ".",
            "Every frame must have the same width, height, pixel format and mip count as frame 0. "
            + "Re-export this image with the same settings as the others.",
            span, index, AtxSchema.KeyFile));
    }

    /// <summary>
    /// Names the frame the comparison was made against. Normally that is frame 0; when frame 0
    /// could not be read it is the first frame that could, and the message says so rather than
    /// calling another frame "frame 0".
    /// </summary>
    private static string Reference(ResolvedAsset first) => first.Index == 0
        ? $"frame 0 ('{first.RequestedName}')"
        : $"frame {first.Index} ('{first.RequestedName}'), the first frame that could be read";

    /// <summary>The same reference frame, named briefly for use mid-sentence.</summary>
    private static string ShortReference(ResolvedAsset first) => $"frame {first.Index}";

    private static ResolvedAsset Resolve(
        AssetResolver resolver, int index, string name, HashSet<string> missing, CancellationToken cancellationToken)
    {
        // Looking for a missing file goes through every place there is, and thousands of frames can share its name.
        if (missing.Contains(name)) return new ResolvedAsset(index, name, null, null, null);
        AssetLocation? location;
        try
        {
            location = resolver.Resolve(name, cancellationToken);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new ResolvedAsset(index, name, null, null, ex.Message);
        }
        if (location is null)
        {
            missing.Add(name);
            return new ResolvedAsset(index, name, null, null, null);
        }

        try
        {
            return new ResolvedAsset(index, name, location, resolver.ProbeImage(location), null);
        }
        catch (ImageDecodeException ex)
        {
            return new ResolvedAsset(index, name, location, null, ex.Message);
        }
    }
}
