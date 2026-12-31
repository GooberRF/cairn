using Cairn.Atx.Editing;
using Cairn.Atx.Model;
using Cairn.Atx.Parsing;
using Cairn.Atx.Schema;
using Cairn.Atx.Text;

namespace Cairn.Atx.Linting;

/// <summary>Extra context the linter needs that the document text does not carry.</summary>
public sealed class LintOptions
{
    /// <summary>Full path of the .atx file, when it has been saved. Used by the name-length rule.</summary>
    public string? DocumentPath { get; init; }
}

/// <summary>
/// The structural half of the linter: every rule that can be decided from the text alone. Rules
/// that need image files live in <see cref="AtxAssetLinter"/> and run asynchronously.
/// </summary>
public static class AtxLinter
{
    /// <summary>
    /// Runs every structural rule, including the TOML errors the parser already found.
    /// Results are ordered by position in the file.
    /// </summary>
    public static IReadOnlyList<Diagnostic> Analyze(AtxParseResult parse, LintOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(parse);
        options ??= new LintOptions();
        var results = new List<Diagnostic>(parse.Diagnostics);

        var model = parse.Model;
        if (model is null) return Ordered(results);

        var editor = new AtxEditor(parse.Text, parse);
        CheckDocument(results, parse, model, editor, options);
        CheckHeader(results, model, editor, parse.SyntaxMap.HeaderKeys, options);
        InSection(AtxKeyScope.Render, found => CheckRender(found, model, editor));
        foreach (var map in model.Maps) InSection(map.Scope, found => CheckMap(found, model, map, editor));
        CheckFrames(results, model, editor, parse.SyntaxMap.FrameKeys, options);
        return Ordered(results);

        void InSection(AtxKeyScope scope, Action<List<Diagnostic>> check)
        {
            var section = model.Table(scope);
            if (!section.IsPresent) return;
            var found = new List<Diagnostic>();
            check(found);
            found.AddRange(section.UnknownKeys.Select(u => UnknownKeyDiagnostic(u, scope, null, parse.SyntaxMap.TableKeys(scope))));
            results.AddRange(found.Select(d => d with { Scope = scope }));
        }
    }

    private static IReadOnlyList<Diagnostic> Ordered(List<Diagnostic> results) =>
        [.. results.OrderBy(d => d.Span.Start).ThenBy(d => d.Code, StringComparer.Ordinal)];

    // ── Document-level ────────────────────────────────────────────────────────

    private static void CheckDocument(
        List<Diagnostic> results, AtxParseResult parse, AtxModel model, AtxEditor editor, LintOptions options)
    {
        if (model.Frames.Count == 0)
        {
            results.Add(new Diagnostic(
                AtxRules.NoFrames, DiagnosticSeverity.Error,
                "This texture has no frames, so the game will not load it.",
                "Add at least one [[frame]] section with a file = \"name.tga\" line. Use "
                + "Frames > Add Frames… to pick images.",
                parse.SyntaxMap.Blocks.Count > 0
                    ? parse.SyntaxMap.Blocks[^1].DeclarationSpan
                    : new TextSpan(0, Math.Min(1, parse.Text.Length)),
                null, null,
                [new QuickFix("Add frames…", QuickFixKind.AddFrames)]));
        }
        else if (model.Frames.Count == 1 && model.Header.EffectiveAnimationMode != AtxAnimationMode.Static)
        {
            var mode = model.Header.EffectiveAnimationMode;
            results.Add(new Diagnostic(
                AtxRules.SingleFrameAnimated, DiagnosticSeverity.Info,
                $"The animation mode is {AtxSchema.AnimationModeLabel(mode)} but there is only one frame, "
                + "so nothing will appear to move.",
                "Add more frames, or set the animation mode to Static if this texture is meant to "
                + "change only through level events.",
                model.Header.AnimationMode?.ValueSpan ?? model.Frames[0].HeaderSpan,
                null, AtxSchema.KeyAnimationMode));
        }

        foreach (var unknown in model.UnknownTopLevel)
        {
            AtxKeyScope? meant = AtxSchema.TableScopes.Append(AtxKeyScope.Frame).Cast<AtxKeyScope?>().FirstOrDefault(
                s => string.Equals(AtxSchema.TableName(s!.Value), unknown.Name, StringComparison.OrdinalIgnoreCase));
            results.Add(new Diagnostic(
                AtxRules.UnknownTopLevel, DiagnosticSeverity.Warning,
                $"'{UserText.Printable(unknown.Name)}' is not part of the ATX format, so the game ignores it."
                + (meant is { } scope ? $" Did you mean {AtxSchema.SectionText(scope)}? Section names are in small letters." : string.Empty),
                "An .atx file has a [header] section, one [[frame]] section per frame, and optionally "
                + SectionList(AtxSchema.TableScopes.Where(s => s != AtxKeyScope.Header), "and")
                + " sections. Remove this line, or move its setting into the section it belongs to.",
                unknown.KeySpan, null, unknown.Name,
                meant is { } right && RenameSection(parse, model, unknown, right) is { } rename ? [rename] : []));
        }

        if (options.DocumentPath is { Length: > 0 } path)
        {
            string name = Path.GetFileName(path);
            if (!AtxSchema.FitsBitmapName(name))
            {
                results.Add(new Diagnostic(
                    AtxRules.NameTooLong, DiagnosticSeverity.Warning,
                    $"The file name '{name}' is longer than the {AtxSchema.MaxBitmapNameLength} characters the "
                    + "game keeps of a texture's name.",
                    $"Rename the file to {AtxSchema.MaxBitmapNameLength} characters or fewer, '.atx' included. "
                    + "The name is also what level events use, so a long name breaks ATX_Play and friends.",
                    new TextSpan(0, 0)));
            }
        }
    }

    /// <summary>
    /// Puts the name of a section in small letters, or null when that would not make it the section that is meant:
    /// it is there already, or has the wrong brackets.
    /// </summary>
    private static QuickFix? RenameSection(AtxParseResult parse, AtxModel model, UnknownKey unknown, AtxKeyScope scope)
    {
        string line = parse.Text.Substring(unknown.KeySpan.Start, unknown.KeySpan.Length);
        int at = line.IndexOf(unknown.Name, StringComparison.Ordinal);
        bool taken = scope == AtxKeyScope.Frame ? !parse.IsCanonical : model.Table(scope).IsPresent;
        if (taken || at < 0 || line.TrimStart().StartsWith("[[", StringComparison.Ordinal) != (scope == AtxKeyScope.Frame)) return null;
        string name = AtxSchema.TableName(scope);
        return new QuickFix($"Rename to '{name}'", QuickFixKind.Edit, () => new TextEditBatch(
            [TextEdit.Replace(new TextSpan(unknown.KeySpan.Start + at, unknown.Name.Length), name)], "Rename section"));
    }

    // ── Header ────────────────────────────────────────────────────────────────

    private static void CheckHeader(
        List<Diagnostic> results, AtxModel model, AtxEditor editor,
        IReadOnlyDictionary<string, AtxKeyEntry> present, LintOptions options)
    {
        var header = model.Header;

        CheckType(results, header.FrameTime, AtxKeyScope.Header, AtxSchema.KeyFrameTime, editor);
        CheckType(results, header.InitiallyOn, AtxKeyScope.Header, AtxSchema.KeyInitiallyOn, editor);
        CheckType(results, header.AnimationMode, AtxKeyScope.Header, AtxSchema.KeyAnimationMode, editor);
        CheckType(results, header.RandomStart, AtxKeyScope.Header, AtxSchema.KeyRandomStart, editor);
        CheckType(results, header.Format, AtxKeyScope.Header, AtxSchema.KeyFormat, editor);
        CheckType(results, header.AlphaMask, AtxKeyScope.Header, AtxSchema.KeyAlphaMask, editor);
        CheckType(results, header.Material, AtxKeyScope.Header, AtxSchema.KeyMaterial, editor);

        // Compare the number the game compares: it narrows to int before clamping, so a 64-bit
        // value that does not fit can land below 1 even though the digits in the file look large.
        if (header.FrameTime is { Accepted: true } ft
            && AtxHeader.NarrowToInt(ft.Value) < AtxSchema.MinFrameTimeMs)
        {
            results.Add(new Diagnostic(
                AtxRules.FrameTimeTooSmall, DiagnosticSeverity.Warning,
                $"A frame time of {AtxHeader.NarrowToInt(ft.Value)} ms is not possible; "
                + "the game will use 1 ms instead.",
                "Set frame_time to 1 or more. 1 ms is roughly 1000 frames a second, which is far "
                + "faster than the game draws — 50 to 150 ms suits most animated textures.",
                ft.ValueSpan, null, AtxSchema.KeyFrameTime,
                [EditFix("Set to 1", () => editor.SetHeaderValue(AtxSchema.KeyFrameTime, AtxValue.Integer(1)))]));
        }

        if (header.AnimationMode is { Accepted: true } mode
            && AtxSchema.ParseAnimationMode(AtxHeader.NarrowToInt(mode.Value)) is null)
        {
            results.Add(new Diagnostic(
                AtxRules.AnimationModeOutOfRange, DiagnosticSeverity.Warning,
                $"animation_mode {AtxHeader.NarrowToInt(mode.Value)} is not one of the modes, "
                + "so the game falls back to Static.",
                "Use 0 for Static, 1 for Ping-Pong, 2 for Loop, 3 for Play Once, or 4 for Random.",
                mode.ValueSpan, null, AtxSchema.KeyAnimationMode));
        }

        if (header.RandomStart is { Accepted: true } start)
        {
            string? why = !start.Value ? null
                : header.EffectiveAnimationMode == AtxAnimationMode.PlayOnce
                    ? "Play Once always starts on the first frame"
                    : model.Frames.Count == 1 ? "there is only one frame" : null;
            if (why is not null)
            {
                results.Add(new Diagnostic(
                    AtxRules.RandomStartNoEffect, DiagnosticSeverity.Info,
                    $"random_start = true has no effect here, because {why}.",
                    "Remove the line, or use it with several frames in a mode other than Play Once.",
                    start.KeySpan, null, AtxSchema.KeyRandomStart,
                    [EditFix("Remove key", () => editor.RemoveHeaderKey(AtxSchema.KeyRandomStart))]));
            }
            else
            {
                CheckRedundant(results, start, AtxKeyScope.Header, AtxSchema.KeyRandomStart,
                    AtxValue.Boolean(start.Value), editor);
            }
        }

        if (header.InitiallyOn is { Accepted: true } on
            && header.EffectiveAnimationMode == AtxAnimationMode.Static)
        {
            results.Add(new Diagnostic(
                AtxRules.InitiallyOnWithStatic, DiagnosticSeverity.Info,
                $"initially_on = {(on.Value ? "true" : "false")} has no effect while the animation mode is Static.",
                (header.EffectiveRandomStart
                    ? "random_start picks the frame of a Static texture, and the texture holds it either way: "
                      + "there is nothing to start or stop. "
                    : "Static textures never advance on their own, so there is nothing to start or stop. ")
                + "Either remove this line or choose Loop, Ping-Pong, Play Once or Random.",
                on.KeySpan, null, AtxSchema.KeyInitiallyOn,
                [EditFix("Remove key", () => editor.RemoveHeaderKey(AtxSchema.KeyInitiallyOn))]));
        }

        CheckEmptyString(results, header.Format, AtxSchema.KeyFormat, editor, null);
        CheckEmptyString(results, header.AlphaMask, AtxSchema.KeyAlphaMask, editor, null);
        CheckEmptyString(results, header.Material, AtxSchema.KeyMaterial, editor, null);

        if (header.EffectiveFormat is { } formatToken && AtxSchema.ParseFormatToken(formatToken) is null)
        {
            string? suggestion = EditDistance.Closest(formatToken, AtxSchema.AllFormatSpellings);
            var fixes = new List<QuickFix>();
            if (suggestion is not null)
            {
                fixes.Add(EditFix($"Replace with \"{suggestion}\"",
                    () => editor.SetHeaderValue(AtxSchema.KeyFormat, AtxValue.String(suggestion))));
            }
            results.Add(new Diagnostic(
                AtxRules.UnknownFormat, DiagnosticSeverity.Error,
                $"\"{UserText.Printable(formatToken)}\" is not a pixel format the game knows, so it will refuse to load this texture."
                + (suggestion is null ? string.Empty : $" Did you mean \"{suggestion}\"?"),
                "Valid formats are: " + string.Join(", ", AtxSchema.AllFormatSpellings) + ". "
                + "Remove the line entirely to keep each frame in the format it was saved in.",
                header.Format!.ValueSpan, null, AtxSchema.KeyFormat, fixes));
        }

        if (header.EffectiveMaterial is { } material && AtxSchema.ParseMaterial(material) is null)
        {
            results.Add(MaterialDiagnostic(material, header.Material!.ValueSpan, null,
                token => editor.SetHeaderValue(AtxSchema.KeyMaterial, AtxValue.String(token))));
        }

        if (header.EffectiveAlphaMask is { } mask)
        {
            if (mask.EndsWith(".atx", StringComparison.OrdinalIgnoreCase))
            {
                results.Add(new Diagnostic(
                    AtxRules.NestedAtx, DiagnosticSeverity.Error,
                    $"The alpha mask points at an .atx file ('{UserText.Printable(mask)}'), so the game will refuse to "
                    + "load this texture.",
                    "An animated texture cannot be a mask. Use an 8-bit greyscale image instead (.tga or .vbm).",
                    header.AlphaMask!.ValueSpan, null, AtxSchema.KeyAlphaMask));
            }
            else
            {
                CheckFileName(results, mask, header.AlphaMask!.ValueSpan, null, AtxSchema.KeyAlphaMask, true,
                    stripped => editor.SetHeaderValue(AtxSchema.KeyAlphaMask, AtxValue.String(stripped)));
                CheckOwnName(results, mask, header.AlphaMask.ValueSpan, null, AtxSchema.KeyAlphaMask, options);
            }

            var format = AtxSchema.ParseFormatToken(header.EffectiveFormat);
            if (format is not null && !Cairn.Formats.Imaging.EngineFormats.HasAlpha(format.Format))
            {
                var promoted = Cairn.Formats.Imaging.EngineFormats.PromoteToAlpha(format.Format);
                results.Add(new Diagnostic(
                    AtxRules.MaskPromotesFormat, DiagnosticSeverity.Info,
                    $"format \"{UserText.Printable(header.EffectiveFormat)}\" has no transparency, so the alpha mask makes "
                    + $"the game switch to {Cairn.Formats.Imaging.EngineFormats.DisplayName(promoted)} automatically.",
                    "This is fine — it just uses more memory than the format you asked for. Set the "
                    + "format to the alpha-capable one yourself if you want it stated explicitly.",
                    header.Format!.ValueSpan, null, AtxSchema.KeyFormat));
            }
            else if (format is { Format: Cairn.Formats.Imaging.EngineFormat.Argb1555 })
            {
                results.Add(new Diagnostic(
                    AtxRules.MaskWith1555, DiagnosticSeverity.Info,
                    "format \"1555\" only stores transparency as fully on or fully off, so the alpha "
                    + "mask will be reduced to hard edges.",
                    "Anything 50% grey or lighter in the mask becomes opaque, the rest becomes "
                    + "invisible. Use \"4444\" or \"8888\" if you want soft edges.",
                    header.Format!.ValueSpan, null, AtxSchema.KeyFormat));
            }
        }

        foreach (var unknown in header.UnknownKeys)
        {
            results.Add(UnknownKeyDiagnostic(unknown, AtxKeyScope.Header, null, present));
        }
    }

    // ── [render] and the maps ─────────────────────────────────────────────────

    private static void CheckRender(List<Diagnostic> results, AtxModel model, AtxEditor editor)
    {
        var render = model.Render;

        CheckOption(results, render.WrapU, AtxKeyScope.Render, AtxSchema.KeyWrapU, editor);
        CheckOption(results, render.WrapV, AtxKeyScope.Render, AtxSchema.KeyWrapV, editor);
        CheckOption(results, render.Filter, AtxKeyScope.Render, AtxSchema.KeyFilter, editor);
        CheckNumber(results, render.ScrollU, AtxKeyScope.Render, AtxSchema.KeyScrollU, editor);
        CheckNumber(results, render.ScrollV, AtxKeyScope.Render, AtxSchema.KeyScrollV, editor);
        CheckNumber(results, render.SelfIllumination, AtxKeyScope.Render, AtxSchema.KeySelfIllumination, editor);
        CheckNumber(results, render.AlphaTest, AtxKeyScope.Render, AtxSchema.KeyAlphaTest, editor);
        CheckColor(results, render.Color, AtxKeyScope.Render, AtxSchema.KeyColor, editor);

        CheckClampedScroll(render.WrapU, render.EffectiveWrapU, render.EffectiveScrollU, AtxSchema.KeyWrapU, AtxSchema.KeyScrollU);
        CheckClampedScroll(render.WrapV, render.EffectiveWrapV, render.EffectiveScrollV, AtxSchema.KeyWrapV, AtxSchema.KeyScrollV);

        void CheckClampedScroll(
            Located<string>? wrap, AtxWrapMode mode, double speed, string wrapKey, string scrollKey)
        {
            if (wrap is null || mode != AtxWrapMode.Clamp || speed == 0) return;
            results.Add(new Diagnostic(
                AtxRules.ClampWithScroll, DiagnosticSeverity.Info,
                $"{wrapKey} is \"clamp\" and {scrollKey} moves the texture the same way, so it slides off the "
                + "face and leaves only its stretched edge for most of the time.",
                $"For an endless scroll set {wrapKey} to \"repeat\" or \"mirror\", or remove {scrollKey}.",
                wrap.ValueSpan, null, wrapKey));
        }
    }

    /// <summary>The rules for one of the sections that name an image, on a list that is the section's own.</summary>
    private static void CheckMap(List<Diagnostic> results, AtxModel model, AtxMap map, AtxEditor editor)
    {
        CheckType(results, map.Texture, map.Scope, AtxSchema.KeyTexture, editor);
        switch (map)
        {
            case AtxDetail detail:
                CheckNumber(results, detail.Scale, map.Scope, AtxSchema.KeyScale, editor);
                CheckNumber(results, detail.Strength, map.Scope, AtxSchema.KeyStrength, editor);
                break;
            case AtxNormal normal:
                CheckNumber(results, normal.Strength, map.Scope, AtxSchema.KeyStrength, editor);
                break;
            case AtxGlow glow:
                CheckNumber(results, glow.Strength, map.Scope, AtxSchema.KeyStrength, editor);
                CheckColor(results, glow.Color, map.Scope, AtxSchema.KeyColor, editor);
                CheckNumber(results, glow.PulseSpeed, map.Scope, AtxSchema.KeyPulseSpeed, editor);
                CheckColor(results, glow.PulseColor, map.Scope, AtxSchema.KeyPulseColor, editor);
                break;
            case AtxSpecular specular:
                CheckNumber(results, specular.Strength, map.Scope, AtxSchema.KeyStrength, editor);
                CheckNumber(results, specular.Gloss, map.Scope, AtxSchema.KeyGloss, editor);
                break;
            case AtxHeight height:
                CheckNumber(results, height.Scale, map.Scope, AtxSchema.KeyScale, editor);
                break;
        }
        CheckType(results, map.Enabled, map.Scope, AtxSchema.KeyEnabled, editor);
        if (map.Enabled is { Accepted: true } enabled)
        {
            CheckRedundant(results, enabled, map.Scope, AtxSchema.KeyEnabled, AtxValue.Boolean(enabled.Value), editor);
        }

        // A section that is turned off needs no texture, and the game does not look at one it has.
        if (map.EffectiveEnabled) CheckMapTexture(results, map, editor);
        if (map.IsUsed) CheckMapAdvice(results, model, map, editor);
    }

    private static void CheckMapTexture(List<Diagnostic> results, AtxMap map, AtxEditor editor)
    {
        // Highlights need no map, but the game does not take an empty name for "none".
        bool optional = map.Scope == AtxKeyScope.Specular;
        if (optional && map.Texture is null) return;

        string section = AtxSchema.SectionText(map.Scope), what = AtxSchema.MapName(map.Scope);
        string dropped = $", so the game leaves the {section} section out. The texture itself still loads.";
        var span = map.Texture?.ValueSpan ?? map.TableHeaderSpan ?? new TextSpan(0, 0);
        if (AtxHeader.NonEmpty(map.Texture) is not { } name)
        {
            if (optional)
            {
                Unusable($"{section} has a texture line that names no image{dropped}",
                    "Remove the line to have the whole surface shine evenly, or name an image.",
                    EditFix("Remove key", () => editor.RemoveTableKey(map.Scope, AtxSchema.KeyTexture)));
                return;
            }
            Unusable($"{section} names no texture{dropped}",
                $"Add a line like texture = \"{MapExample(map.Scope)}\", or " + map.Scope switch
                {
                    AtxKeyScope.Detail => "enabled = false to have no detail on this texture.",
                    AtxKeyScope.Normal => "enabled = false to have no bumps on this texture.",
                    _ => "remove the section.",
                });
        }
        else if (name.EndsWith(".atx", StringComparison.OrdinalIgnoreCase))
        {
            Unusable($"The {what} '{UserText.Printable(name)}' is an .atx file{dropped}",
                $"Use a plain image for the {what}.");
        }
        else
        {
            if (!AtxSchema.FitsBitmapName(name))
            {
                Unusable($"The {what}'s name '{UserText.Printable(name)}' is longer than "
                    + $"{AtxSchema.MaxBitmapNameLength} characters{dropped}",
                    $"Rename the image to {AtxSchema.MaxBitmapNameLength} characters or fewer, including its "
                    + "extension, and write the new name here.");
            }
            CheckFileName(results, name, span, null, AtxSchema.KeyTexture, false,
                stripped => editor.SetTableValue(map.Scope, AtxSchema.KeyTexture, AtxValue.String(stripped)));
        }

        void Unusable(string message, string help, params QuickFix[] fixes) => results.Add(new Diagnostic(
            map.Scope == AtxKeyScope.Detail ? AtxRules.DetailTextureUnusable : AtxRules.MapUnusable,
            DiagnosticSeverity.Warning, message, help, span, null, AtxSchema.KeyTexture, fixes));
    }

    private static string MapExample(AtxKeyScope scope) => scope switch
    {
        AtxKeyScope.Normal => "wall_n.tga",
        AtxKeyScope.Glow => "wall_g.tga",
        AtxKeyScope.Specular => "wall_s.tga",
        AtxKeyScope.Height => "wall_h.tga",
        _ => "noise.tga",
    };

    /// <summary>Settings the game takes as they are, but that seldom look as meant.</summary>
    private static void CheckMapAdvice(List<Diagnostic> results, AtxModel model, AtxMap map, AtxEditor editor)
    {
        switch (map)
        {
            case AtxDetail detail when model.Render.Scrolls && detail.EffectiveScale != Math.Floor(detail.EffectiveScale):
                results.Add(new Diagnostic(
                    AtxRules.DetailScaleWithScroll, DiagnosticSeverity.Info,
                    $"The texture scrolls and the detail scale is {TomlText.Number(detail.EffectiveScale)}, so the "
                    + "detail texture jumps each time the scroll starts over.",
                    "Use a whole number for scale on a texture that scrolls.",
                    detail.Scale!.ValueSpan, null, AtxSchema.KeyScale));
                break;

            case AtxGlow { EffectivePulseSpeed: 0, PulseColor: { } color } when AtxColor.Parse(AtxHeader.NonEmpty(color)) is not null:
                // One reason to remove a line is enough.
                results.RemoveAll(d => d.Code == AtxRules.RedundantDefault && d.Key == AtxSchema.KeyPulseColor);
                results.Add(new Diagnostic(
                    AtxRules.PulseColorWithoutPulse, DiagnosticSeverity.Info,
                    "pulse_color has no effect here, because the glow does not pulse.",
                    "Set pulse_speed to the number of pulses per second, such as 0.5, or remove the line.",
                    color.KeySpan, null, AtxSchema.KeyPulseColor,
                    [EditFix("Remove key", () => editor.RemoveTableKey(map.Scope, AtxSchema.KeyPulseColor))]));
                break;

            case AtxHeight { Scale: { Value: <= AtxSchema.MaxHeightScale } scale, EffectiveScale: > DeepHeightScale }:
                results.Add(new Diagnostic(
                    AtxRules.HeightScaleDeep, DiagnosticSeverity.Info,
                    $"A height scale of {TomlText.Number(scale.Value)} is deep: seen at an angle, the surface can "
                    + "fall apart into layers.",
                    $"Try a scale of {TomlText.Number(DeepHeightScale)} or less; the usual one is "
                    + $"{TomlText.Number(AtxSchema.DefaultHeightScale)}.",
                    scale.ValueSpan, null, AtxSchema.KeyScale));
                break;

            // One that is out of range has its own warning, and comes back here once it is not.
            case AtxSpecular { Strength: null or { Value: <= AtxSchema.MaxStrength }, EffectiveStrength: >= StrongSpecular } specular:
                results.RemoveAll(d => d.Code == AtxRules.RedundantDefault && d.Key == AtxSchema.KeyStrength);
                results.Add(new Diagnostic(
                    AtxRules.SpecularStrong, DiagnosticSeverity.Info,
                    $"The specular strength is {TomlText.Number(specular.EffectiveStrength)}"
                    + (specular.Strength is { Accepted: true } ? string.Empty : ", which is what the game uses when none is written")
                    + ", so highlights can wash out a bright texture.",
                    "A strength from 0.3 to 0.7 is a good start. On a dark texture this can be just right.",
                    specular.Strength?.ValueSpan ?? map.TableHeaderSpan ?? new TextSpan(0, 0), null, AtxSchema.KeyStrength));
                break;
        }
    }

    private const double DeepHeightScale = 0.1, StrongSpecular = 1;

    /// <summary>A colour key: the game uses the default for anything but six hexadecimal digits in quotes.</summary>
    private static void CheckColor(
        List<Diagnostic> results, Located<string>? located, AtxKeyScope scope, string key, AtxEditor editor)
    {
        if (located is null) return;
        if (located is { Accepted: true, Value: { } text } && AtxColor.Parse(text) is not null)
        {
            CheckRedundant(results, located, scope, key, AtxValue.String(text), editor);
            return;
        }
        QuickFix[] fixes = MeantColor(located) is { } meant
            ? [ValueFix($"Change to \"{meant}\"", scope, key, AtxValue.Color(meant), editor)] : [];
        results.Add(new Diagnostic(
            AtxRules.InvalidColor, DiagnosticSeverity.Warning,
            $"{key} is {UserText.Printable(located.RawText)}, which is not a colour the game can read, so it uses "
            + $"\"{AtxSchema.FindKey(scope, key)!.DefaultText}\" instead.",
            "Write six hexadecimal digits in quotes, two each for red, green and blue: \"FF8000\" is orange. The "
            + "game takes no # in front, no short form, no transparency and no colour names.",
            located.ValueSpan, null, key, fixes));
    }

    /// <summary>
    /// The colour a value the game cannot read stands for, when there is no doubt: six digits without their
    /// quotes or with a <c>#</c> or <c>0x</c> in front, or the three-digit short form.
    /// </summary>
    private static AtxColor? MeantColor(Located<string> located)
    {
        string digits = (located.Accepted ? located.Value! : located.RawText).Trim();
        if (digits.StartsWith('#')) digits = digits[1..];
        else if (digits.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) digits = digits[2..];
        if (located.Accepted && digits.Length == 3) digits = string.Concat(digits.Select(d => new string(d, 2)));
        return AtxColor.Parse(digits);
    }

    /// <summary>A string key with a fixed set of texts: the game uses the default for any other.</summary>
    private static void CheckOption(
        List<Diagnostic> results, Located<string>? located, AtxKeyScope scope, string key, AtxEditor editor)
    {
        CheckType(results, located, scope, key, editor);
        if (located is not { Accepted: true, Value: { } value }) return;

        var info = AtxSchema.FindKey(scope, key)!;
        string[] tokens = [.. info.Options!.Select(o => o.Token)];
        if (tokens.Contains(value, StringComparer.OrdinalIgnoreCase))
        {
            CheckRedundant(results, located, scope, key, AtxValue.String(value), editor);
            return;
        }

        string? suggestion = EditDistance.Closest(value, tokens);
        var fixes = new List<QuickFix>();
        if (suggestion is not null)
        {
            var replacement = AtxValue.String(suggestion);
            fixes.Add(ValueFix($"Replace with \"{suggestion}\"", scope, key, replacement, editor));
        }
        results.Add(new Diagnostic(
            AtxRules.UnknownOption, DiagnosticSeverity.Warning,
            $"\"{UserText.Printable(value)}\" is not a value {key} can have, so the game uses "
            + $"\"{info.DefaultText}\" instead."
            + (suggestion is null ? string.Empty : $" Did you mean \"{suggestion}\"?"),
            "Use one of: " + string.Join(", ", tokens) + ".",
            located.ValueSpan, null, key, fixes));
    }

    /// <summary>A number key: the game brings a value into its range and ignores one that is no number.</summary>
    private static void CheckNumber(
        List<Diagnostic> results, Located<double>? located, AtxKeyScope scope, string key, AtxEditor editor)
    {
        CheckType(results, located, scope, key, editor);
        if (located is null) return;

        var info = AtxSchema.FindKey(scope, key)!;
        double minimum = info.Minimum!.Value, maximum = info.Maximum!.Value, value = located.Value;
        string range = $"Use a number from {TomlText.Number(minimum)} to {TomlText.Number(maximum)}.";
        if (located.Accepted ? !double.IsFinite(value) : located.ActualKind == TomlValueKind.Integer)
        {
            results.Add(new Diagnostic(
                AtxRules.UnusableNumber, DiagnosticSeverity.Warning,
                $"{key} is {UserText.Printable(located.RawText)}, which is not a number the game can use. It "
                + $"ignores the line and uses {info.DefaultText}.",
                range, located.ValueSpan, null, key,
                [EditFix("Remove key", () => editor.RemoveTableKey(scope, key))]));
        }
        else if (located.Accepted && (value < minimum || value > maximum))
        {
            double limit = value < minimum ? minimum : maximum;
            results.Add(new Diagnostic(
                AtxRules.NumberOutOfRange, DiagnosticSeverity.Warning,
                $"{key} = {UserText.Printable(located.RawText)} is outside the range; the game will use "
                + $"{TomlText.Number(limit)} instead.",
                range, located.ValueSpan, null, key,
                [ValueFix($"Set to {TomlText.Number(limit)}", scope, key, AtxValue.Real(limit), editor)]));
        }
        else if (located.Accepted)
        {
            CheckRedundant(results, located, scope, key, AtxValue.Real(value), editor);
        }
    }

    /// <summary>A key written at the value it has anyway, among the ones the editor would leave out.</summary>
    private static void CheckRedundant<T>(
        List<Diagnostic> results, Located<T> located, AtxKeyScope scope, string key, AtxValue value, AtxEditor editor)
    {
        if (!AtxSchema.IsDefault(scope, key, value)) return;
        results.Add(new Diagnostic(
            AtxRules.RedundantDefault, DiagnosticSeverity.Info,
            $"{key} is set to {UserText.Printable(located.RawText)}, which is what the game uses anyway.",
            "Remove the line to keep the file tidy; the texture stays the same.",
            located.KeySpan, null, key,
            [EditFix("Remove key", () => editor.RemoveTableKey(scope, key))]));
    }

    /// <summary>A fix that writes a value, or removes the key when that is the same thing.</summary>
    private static QuickFix ValueFix(string title, AtxKeyScope scope, string key, AtxValue value, AtxEditor editor) =>
        AtxSchema.IsDefault(scope, key, value) && AtxSchema.FindKey(scope, key)!.LeftOutAtDefault
            ? EditFix("Remove key", () => editor.RemoveTableKey(scope, key))
            : EditFix(title, () => editor.SetTableValue(scope, key, value));

    // ── Frames ────────────────────────────────────────────────────────────────

    private static void CheckFrames(
        List<Diagnostic> results, AtxModel model, AtxEditor editor,
        IReadOnlyList<IReadOnlyDictionary<string, AtxKeyEntry>> frameKeys, LintOptions options)
    {
        for (int i = 0; i < model.Frames.Count; i++)
        {
            var frame = model.Frames[i];
            int index = i;

            CheckType(results, frame.FrameTime, AtxKeyScope.Frame, AtxSchema.KeyFrameTime, editor, index);
            CheckType(results, frame.Material, AtxKeyScope.Frame, AtxSchema.KeyMaterial, editor, index);

            // file: the game treats a missing, empty or wrong-typed value as the same failure.
            if (frame.File is null || !frame.File.Accepted || frame.File.Value!.Length == 0)
            {
                string what = frame.File is null ? "has no file line"
                    : !frame.File.Accepted ? "has a file value that is not text in quotes"
                    : "has an empty file name";
                results.Add(new Diagnostic(
                    AtxRules.FrameFileMissing, DiagnosticSeverity.Error,
                    $"Frame {index} {what}, so the game will refuse to load this texture.",
                    "Every [[frame]] needs a line like file = \"hazard_strip_00.tga\" naming the "
                    + "image for that frame.",
                    frame.File?.ValueSpan ?? frame.HeaderSpan, index, AtxSchema.KeyFile));
            }
            else
            {
                string file = frame.File.Value;
                if (file.EndsWith(".atx", StringComparison.OrdinalIgnoreCase))
                {
                    results.Add(new Diagnostic(
                        AtxRules.NestedAtx, DiagnosticSeverity.Error,
                        $"Frame {index} points at another .atx file ('{UserText.Printable(file)}'), which is not allowed.",
                        "An animated texture cannot contain another animated texture. Point the frame "
                        + "at an image file instead (.tga, .dds, .png, .jpg or .vbm).",
                        frame.File.ValueSpan, index, AtxSchema.KeyFile));
                }
                else
                {
                    CheckFileName(results, file, frame.File.ValueSpan, index, AtxSchema.KeyFile, true,
                        stripped => editor.SetFrameValue([index], AtxSchema.KeyFile, AtxValue.String(stripped)));
                    CheckOwnName(results, file, frame.File.ValueSpan, index, AtxSchema.KeyFile, options);
                }
            }

            if (frame.FrameTime is { Accepted: true } ft)
            {
                if (AtxHeader.NarrowToInt(ft.Value) < AtxSchema.MinFrameTimeMs)
                {
                    results.Add(new Diagnostic(
                        AtxRules.FrameTimeTooSmall, DiagnosticSeverity.Warning,
                        $"Frame {index} asks for {AtxHeader.NarrowToInt(ft.Value)} ms, which is not "
                        + "possible; the game will use 1 ms.",
                        "Set this frame's frame_time to 1 or more, or remove the line so the frame "
                        + "uses the texture's own frame time.",
                        ft.ValueSpan, index, AtxSchema.KeyFrameTime,
                        [EditFix("Set to 1",
                            () => editor.SetFrameValue([index], AtxSchema.KeyFrameTime, AtxValue.Integer(1)))]));
                }
                else if (frame.FrameTimeOverrideMs == model.Header.EffectiveFrameTimeMs)
                {
                    results.Add(new Diagnostic(
                        AtxRules.RedundantFrameTime, DiagnosticSeverity.Info,
                        $"Frame {index} sets frame_time to {frame.FrameTimeOverrideMs} ms, which is "
                        + "already the texture's frame time.",
                        "Remove the line to keep the file tidy; the frame will still be shown for "
                        + $"{model.Header.EffectiveFrameTimeMs} ms, and it will follow the texture if "
                        + "you change that later.",
                        ft.KeySpan, index, AtxSchema.KeyFrameTime,
                        [EditFix("Remove override",
                            () => editor.RemoveFrameKey([index], AtxSchema.KeyFrameTime))]));
                }
            }

            CheckEmptyString(results, frame.Material, AtxSchema.KeyMaterial, editor, index);

            if (frame.MaterialOverride is { } material)
            {
                if (AtxSchema.ParseMaterial(material) is null)
                {
                    results.Add(MaterialDiagnostic(material, frame.Material!.ValueSpan, index,
                        token => editor.SetFrameValue([index], AtxSchema.KeyMaterial, AtxValue.String(token))));
                }
                else if (string.Equals(material, model.Header.EffectiveMaterial, StringComparison.OrdinalIgnoreCase))
                {
                    results.Add(new Diagnostic(
                        AtxRules.RedundantMaterial, DiagnosticSeverity.Info,
                        $"Frame {index} sets material to \"{UserText.Printable(material)}\", which is already the texture's material.",
                        "Remove the line to keep the file tidy; the frame will still report "
                        + $"\"{UserText.Printable(material)}\" for footsteps and impacts.",
                        frame.Material!.KeySpan, index, AtxSchema.KeyMaterial,
                        [EditFix("Remove override",
                            () => editor.RemoveFrameKey([index], AtxSchema.KeyMaterial))]));
                }
            }

            foreach (var unknown in frame.UnknownKeys)
            {
                results.Add(UnknownKeyDiagnostic(unknown, AtxKeyScope.Frame, index,
                    index < frameKeys.Count ? frameKeys[index] : EmptyKeys));
            }
        }
    }

    // ── Shared rule bodies ────────────────────────────────────────────────────

    private static void CheckType<T>(
        List<Diagnostic> results, Located<T>? located, AtxKeyScope scope, string key, AtxEditor editor,
        int? frameIndex = null)
    {
        if (located is null) return;
        var info = AtxSchema.FindKey(scope, key)!;
        var expected = info.Kind;
        bool matches = expected switch
        {
            AtxValueKind.Integer => located.ActualKind == TomlValueKind.Integer,
            AtxValueKind.Number => located.ActualKind is TomlValueKind.Integer or TomlValueKind.Float,
            AtxValueKind.Boolean => located.ActualKind == TomlValueKind.Boolean,
            _ => located.ActualKind == TomlValueKind.String,
        };
        if (matches) return;

        string where = frameIndex is { } f ? $"Frame {f}: " : string.Empty;
        string expectedText = expected switch
        {
            AtxValueKind.Integer => "a whole number, written without quotes (for example 80)",
            AtxValueKind.Number => "a number, written without quotes (for example 0.5)",
            AtxValueKind.Boolean => "true or false, written without quotes",
            _ => $"text in double quotes (for example \"{TextExample(info)}\")",
        };

        var fixes = new List<QuickFix>();
        if (ConvertedValue(located, info) is { } converted)
        {
            string title = $"Change to {UserText.Printable(converted.ToToml())}";
            fixes.Add(frameIndex is { } fi
                ? EditFix(title, () => editor.SetFrameValue([fi], key, converted))
                : ValueFix(title, scope, key, converted, editor));
        }

        // The game does not reject every wrong-typed value: toml++ converts a whole-numbered float
        // and a boolean to an integer, and an integer to a boolean. Saying "ignored" for those
        // would tell the designer something untrue, so the two cases are worded separately.
        string effect = located.Accepted
            ? $"The game still reads it, as {ReadsAs(located, key)}, but writing it this way is "
              + "easy to get wrong."
            : key == AtxSchema.KeyTexture ? "To the game that is no texture at all."
            : "The game ignores the line completely and uses the default instead.";

        results.Add(new Diagnostic(
            AtxRules.WrongType,
            DiagnosticSeverity.Warning,
            $"{where}{key} should be {expectedText}, but it is written as "
            + $"{Describe(located.ActualKind)}. {effect}",
            $"Rewrite the value as {expectedText}.",
            located.ValueSpan, frameIndex, key, fixes));
    }

    /// <summary>
    /// What the game ends up using for a wrong-typed value it nevertheless accepts, phrased for the
    /// diagnostic message. Frame times are shown after the >= 1 clamp and animation modes are named,
    /// because the raw number on its own would still leave the designer guessing.
    /// </summary>
    private static string ReadsAs<T>(Located<T> located, string key) => located switch
    {
        Located<bool> b => b.Value ? "true" : "false",
        Located<long> n when key == AtxSchema.KeyFrameTime =>
            $"{AtxHeader.ClampFrameTime(n.Value)} ms",
        Located<long> n when key == AtxSchema.KeyAnimationMode =>
            AtxSchema.ParseAnimationMode(AtxHeader.NarrowToInt(n.Value)) is { } m
                ? $"{AtxHeader.NarrowToInt(n.Value)} ({AtxSchema.AnimationModeLabel(m)})"
                : $"{AtxHeader.NarrowToInt(n.Value)}, which is out of range",
        Located<long> n => n.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
        _ => "that value",
    };

    private static string TextExample(AtxKeyInfo info) =>
        info.Options is { } options ? options[^1].Token : info.Name == AtxSchema.KeyTexture ? MapExample(info.Scope) : "metal";

    private static AtxValue? ConvertedValue<T>(Located<T> located, AtxKeyInfo info)
    {
        string raw = located.RawText.Trim();
        switch (info.Kind)
        {
            case AtxValueKind.Number:
                return raw.Length > 1 && raw[0] == '"' && raw[^1] == '"'
                    && double.TryParse(raw[1..^1], System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out double number)
                    && number >= info.Minimum && number <= info.Maximum ? AtxValue.Real(number) : null;
            case AtxValueKind.Integer:
                if (located is Located<long> { Accepted: true } ok) return AtxValue.Integer(ok.Value);
                if (raw.Length > 1 && raw[0] == '"' && raw[^1] == '"'
                    && long.TryParse(raw[1..^1], out long parsed)) return AtxValue.Integer(parsed);
                return null;
            case AtxValueKind.Boolean:
                // An integer the game already reads as a boolean converts to exactly that boolean,
                // so the quick fix never changes what the file means.
                if (located is Located<bool> { Accepted: true } flag) return AtxValue.Boolean(flag.Value);
                if (raw is "\"true\"") return AtxValue.Boolean(true);
                if (raw is "\"false\"") return AtxValue.Boolean(false);
                return null;
            default:
                // No number is one of the texts a key with a fixed set of them accepts.
                if (info.Options is null
                    && located.ActualKind is TomlValueKind.Integer or TomlValueKind.Float or TomlValueKind.Boolean)
                    return AtxValue.String(raw);
                return null;
        }
    }

    private static string Describe(TomlValueKind kind) => kind switch
    {
        TomlValueKind.String => "text in quotes",
        TomlValueKind.Integer => "a whole number",
        TomlValueKind.Float => "a number with a decimal point",
        TomlValueKind.Boolean => "true or false",
        TomlValueKind.Array => "a list",
        TomlValueKind.InlineTable => "a group in braces",
        TomlValueKind.DateTime => "a date or time",
        _ => "something else",
    };

    private static void CheckEmptyString(
        List<Diagnostic> results, Located<string>? located, string key, AtxEditor editor, int? frameIndex)
    {
        if (located is not { Accepted: true, Value.Length: 0 }) return;
        string where = frameIndex is { } f ? $"Frame {f}: " : string.Empty;
        results.Add(new Diagnostic(
            AtxRules.EmptyString, DiagnosticSeverity.Info,
            $"{where}{key} is set to an empty value, which counts as not being set at all.",
            "Remove the line, or fill in a value.",
            located.ValueSpan, frameIndex, key,
            [EditFix("Remove key", () => frameIndex is { } fi
                ? editor.RemoveFrameKey([fi], key)
                : editor.RemoveHeaderKey(key))]));
    }

    /// <summary>
    /// The rules every image name shares. When the texture needs the image, a name the game does not
    /// take stops it from loading; the maps are not needed, and have their own rules for one.
    /// </summary>
    private static void CheckFileName(
        List<Diagnostic> results, string fileName, TextSpan span, int? frameIndex, string key, bool needed,
        Func<string, TextEditBatch> stripPath)
    {
        string where = frameIndex is { } f ? $"Frame {f}: " : string.Empty;

        string bare = Path.GetFileName(fileName.Replace('\\', '/'));

        // The game measures the name as it is written, a folder in front of it included. The message
        // names the folder only when it is what makes the name too long.
        if (needed && !AtxSchema.FitsBitmapName(fileName))
        {
            string tooLong = AtxSchema.FitsBitmapName(bare) ? fileName : bare;
            results.Add(new Diagnostic(
                AtxRules.NameTooLong, DiagnosticSeverity.Error,
                $"{where}'{UserText.Printable(tooLong)}' is longer than the {AtxSchema.MaxBitmapNameLength} "
                + "characters the game allows, so it will refuse to load this texture.",
                $"Rename the image to {AtxSchema.MaxBitmapNameLength} characters or fewer, including "
                + "its extension, and write the new name here. A letter outside plain English counts as two "
                + "or more.",
                span, frameIndex, key));
        }

        if (fileName.Contains('/') || fileName.Contains('\\'))
        {
            results.Add(new Diagnostic(
                AtxRules.PathSeparator, DiagnosticSeverity.Warning,
                $"{where}'{UserText.Printable(fileName)}' includes a folder path, and Red Faction's "
                + "file system has no folders.",
                $"Use just the file name, '{UserText.Printable(bare)}', and make sure the file sits "
                + "next to the .atx or inside one of your search folders.",
                span, frameIndex, key,
                [EditFix($"Use '{UserText.Printable(bare)}'", () => stripPath(bare))]));
            fileName = bare;
        }

        string extension = Path.GetExtension(fileName);
        bool known = AtxSchema.TextureExtensions.Any(e =>
            e != ".atx" && string.Equals(e, extension, StringComparison.OrdinalIgnoreCase));
        if (!known)
        {
            results.Add(new Diagnostic(
                AtxRules.UnsupportedExtension, DiagnosticSeverity.Warning,
                extension.Length == 0
                    ? $"{where}'{UserText.Printable(fileName)}' has no file extension, so the game may not find an image for it."
                    : $"{where}'{UserText.Printable(extension)}' is not a texture type the game loads.",
                "Use one of: " + string.Join(", ",
                    AtxSchema.TextureExtensions.Where(e => e != ".atx")) + ".",
                span, frameIndex, key));
        }
    }

    /// <summary>
    /// An image the texture needs that has the .atx file's own name: the game knows both by the name without its
    /// extension. The maps have a rule of their own for it.
    /// </summary>
    private static void CheckOwnName(
        List<Diagnostic> results, string fileName, TextSpan span, int? frameIndex, string key, LintOptions options)
    {
        if (options.DocumentPath is not { Length: > 0 } path) return;
        string own = Path.GetFileName(path), name = Path.GetFileName(fileName.Replace('\\', '/'));
        if (!string.Equals(AtxSchema.StripTextureExtension(name), AtxSchema.StripTextureExtension(own), StringComparison.OrdinalIgnoreCase)) return;
        results.Add(new Diagnostic(
            AtxRules.OwnName, DiagnosticSeverity.Error,
            (frameIndex is { } f ? $"Frame {f}: " : "The alpha mask: ")
            + $"'{UserText.Printable(name)}' has the same name as this file, '{UserText.Printable(own)}'. The game tells "
            + "textures apart by their name without the extension, so it mixes the two up and the texture can break.",
            "Give the image another name, for example with a number at its end, and write the new name here.",
            span, frameIndex, key));
    }

    private static Diagnostic MaterialDiagnostic(
        string token, TextSpan span, int? frameIndex, Func<string, TextEditBatch> replace)
    {
        string? suggestion = EditDistance.Closest(token, AtxSchema.AllMaterialTokens);
        var fixes = new List<QuickFix>();
        if (suggestion is not null)
        {
            fixes.Add(EditFix($"Replace with \"{suggestion}\"", () => replace(suggestion)));
        }
        string where = frameIndex is { } f ? $"Frame {f}: " : string.Empty;
        return new Diagnostic(
            AtxRules.UnknownMaterial, DiagnosticSeverity.Error,
            $"{where}\"{UserText.Printable(token)}\" is not a surface material the game knows, so it "
            + "will refuse to load this texture."
            + (suggestion is null ? string.Empty : $" Did you mean \"{suggestion}\"?"),
            "Valid materials are: " + string.Join(", ", AtxSchema.AllMaterialTokens) + ".",
            span, frameIndex, AtxSchema.KeyMaterial, fixes);
    }

    private static readonly Dictionary<string, AtxKeyEntry> EmptyKeys = new(StringComparer.Ordinal);

    private static Diagnostic UnknownKeyDiagnostic(
        UnknownKey unknown, AtxKeyScope scope, int? frameIndex,
        IReadOnlyDictionary<string, AtxKeyEntry> present)
    {
        var valid = AtxSchema.Keys.Where(k => k.Scope == scope).Select(k => k.Name).ToList();
        string? suggestion = EditDistance.Closest(unknown.Name, valid);
        string section = scope == AtxKeyScope.Frame ? "a [[frame]] entry" : AtxSchema.SectionText(scope);
        string where = frameIndex is { } f ? $"Frame {f}: " : string.Empty;
        string name = UserText.Printable(unknown.Name);

        // The right name in the wrong section: no other name here is what was meant.
        AtxKeyScope[] elsewhere = [.. AtxSchema.TableScopes.Append(AtxKeyScope.Frame).Where(s => AtxSchema.FindKey(s, unknown.Name) is not null)];
        if (elsewhere.Length > 0)
        {
            string sections = SectionList(elsewhere, "or");
            return new Diagnostic(
                AtxRules.UnknownKey, DiagnosticSeverity.Warning,
                $"{where}'{name}' is not a setting {section} understands, so the game ignores it. It belongs in "
                + $"{sections}.",
                $"Move the line to {sections}. Settings allowed here: "
                + $"{string.Join(", ", valid)}.",
                unknown.KeySpan, frameIndex, unknown.Name);
        }

        var fixes = new List<QuickFix>();
        // Offer the rename only when the name it would produce is not already in this section.
        // Renaming 'fil' to 'file' in a frame that already has a file line would write the key
        // twice, which is a TOML error — the game would then refuse a file it was loading before.
        if (suggestion is not null && !present.ContainsKey(suggestion))
        {
            // Renaming means replacing the key token itself, which is a plain text edit.
            fixes.Add(new QuickFix($"Rename to '{suggestion}'", QuickFixKind.Edit,
                () => new TextEditBatch([TextEdit.Replace(unknown.KeySpan, suggestion)], "Rename key")));
        }

        return new Diagnostic(
            AtxRules.UnknownKey, DiagnosticSeverity.Warning,
            $"{where}'{name}' is not a setting {section} understands, so the game ignores it."
            + (suggestion is null ? string.Empty
                : present.ContainsKey(suggestion)
                    ? $" Did you mean '{suggestion}'? That setting is already written in this "
                      + "section, so this line is probably a leftover."
                    : $" Did you mean '{suggestion}'?"),
            $"Settings allowed here: {string.Join(", ", valid)}.",
            unknown.KeySpan, frameIndex, unknown.Name, fixes);
    }

    /// <summary>"[render], [normal] and [detail]".</summary>
    private static string SectionList(IEnumerable<AtxKeyScope> scopes, string joiner)
    {
        string[] names = [.. scopes.Select(AtxSchema.SectionText)];
        return names.Length == 1 ? names[0] : $"{string.Join(", ", names[..^1])} {joiner} {names[^1]}";
    }

    private static QuickFix EditFix(string title, Func<TextEditBatch> create) =>
        new(title, QuickFixKind.Edit, create);
}
