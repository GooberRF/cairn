using Cairn.Atx.Editing;
using Cairn.Atx.Schema;
using Cairn.Atx.Text;

namespace Cairn.Atx.Model;

/// <summary>What the sections that are single tables have in common.</summary>
public abstract class AtxSection
{
    /// <summary>False when the file does not have the section at all (defaults apply).</summary>
    public bool IsPresent { get; init; }

    /// <summary>Span of the section's <c>[name]</c> line, or of the first place that sets one of its keys.</summary>
    public TextSpan? TableHeaderSpan { get; init; }

    /// <summary>Keys present in the section that the schema does not define (the game ignores them).</summary>
    public IReadOnlyList<UnknownKey> UnknownKeys { get; init; } = [];
}

/// <summary>
/// The <c>[header]</c> table. Every property mirrors what <c>parse_atx</c> reads; the
/// <c>Effective*</c> properties apply the same clamps and fallbacks the game applies.
/// </summary>
public sealed class AtxHeader : AtxSection
{
    /// <summary>Span of the whole header block (its line plus its key/value lines).</summary>
    public TextSpan? BlockSpan { get; init; }

    public Located<long>? FrameTime { get; init; }
    public Located<bool>? InitiallyOn { get; init; }
    public Located<long>? AnimationMode { get; init; }
    public Located<bool>? RandomStart { get; init; }
    public Located<string>? Format { get; init; }
    public Located<string>? AlphaMask { get; init; }
    public Located<string>? Material { get; init; }

    /// <summary>Frame time the game will use, after the >= 1 clamp and the 100 ms default.</summary>
    public int EffectiveFrameTimeMs => FrameTime is { Accepted: true } l
        ? ClampFrameTime(l.Value)
        : AtxSchema.DefaultFrameTimeMs;

    /// <summary>
    /// The game reads TOML integers as 64-bit and then narrows every one of them to <c>int</c>
    /// before clamping or range-checking, so a value that does not fit wraps rather than
    /// saturating (2^32 becomes 0, 2^32 + 2 becomes 2).
    /// </summary>
    public static int NarrowToInt(long value) => unchecked((int)value);

    /// <summary>Port of <c>std::max&lt;int&gt;(ATX_MIN_FRAME_TIME_MS, static_cast&lt;int&gt;(*v))</c>.</summary>
    public static int ClampFrameTime(long value) =>
        Math.Max(AtxSchema.MinFrameTimeMs, NarrowToInt(value));

    /// <summary>Whether the animation starts playing, after the default.</summary>
    public bool EffectiveInitiallyOn =>
        InitiallyOn is { Accepted: true } l ? l.Value : AtxSchema.DefaultInitiallyOn;

    /// <summary>Animation mode the game will use; out-of-range values fall back to Static.</summary>
    public AtxAnimationMode EffectiveAnimationMode => AnimationMode is { Accepted: true } l
        ? AtxSchema.ParseAnimationMode(NarrowToInt(l.Value)) ?? AtxSchema.DefaultAnimationMode
        : AtxSchema.DefaultAnimationMode;

    /// <summary>
    /// Whether the file asks for a random first frame. Play Once ignores it; see
    /// <c>PlaybackSpec.StartsAtRandom</c> for whether it does anything.
    /// </summary>
    public bool EffectiveRandomStart => RandomStart is { Accepted: true, Value: true };

    /// <summary>The <c>format</c> token, or null when unset or empty (an empty string is "not set").</summary>
    public string? EffectiveFormat => NonEmpty(Format);

    /// <summary>The alpha-mask filename, or null when unset or empty.</summary>
    public string? EffectiveAlphaMask => NonEmpty(AlphaMask);

    /// <summary>The material token, or null when unset or empty.</summary>
    public string? EffectiveMaterial => NonEmpty(Material);

    internal static string? NonEmpty(Located<string>? l) =>
        l is { Accepted: true, Value: { Length: > 0 } s } ? s : null;
}

/// <summary>
/// The <c>[render]</c> table: how the texture is drawn, the same for every frame. The
/// <c>Effective*</c> properties apply the game's defaults and limits.
/// </summary>
public sealed class AtxRender : AtxSection
{
    public Located<string>? WrapU { get; init; }
    public Located<string>? WrapV { get; init; }
    public Located<string>? Filter { get; init; }
    public Located<double>? ScrollU { get; init; }
    public Located<double>? ScrollV { get; init; }
    public Located<double>? SelfIllumination { get; init; }
    public Located<double>? AlphaTest { get; init; }
    public Located<string>? Color { get; init; }

    /// <summary>What shows past the left and right edges.</summary>
    public AtxWrapMode EffectiveWrapU => AtxSchema.ParseWrap(AtxHeader.NonEmpty(WrapU)) ?? AtxWrapMode.Repeat;

    /// <summary>What shows past the top and bottom edges.</summary>
    public AtxWrapMode EffectiveWrapV => AtxSchema.ParseWrap(AtxHeader.NonEmpty(WrapV)) ?? AtxWrapMode.Repeat;

    /// <summary>The filter the game will use.</summary>
    public AtxFilterMode EffectiveFilter =>
        AtxSchema.ParseFilter(AtxHeader.NonEmpty(Filter)) ?? AtxFilterMode.Default;

    /// <summary>Tiles per second added to the horizontal texture coordinate.</summary>
    public double EffectiveScrollU => Limited(ScrollU, 0, -AtxSchema.MaxScrollSpeed, AtxSchema.MaxScrollSpeed);

    /// <summary>Tiles per second added to the vertical texture coordinate.</summary>
    public double EffectiveScrollV => Limited(ScrollV, 0, -AtxSchema.MaxScrollSpeed, AtxSchema.MaxScrollSpeed);

    /// <summary>The least light the texture is drawn with, 0 to 1.</summary>
    public double EffectiveSelfIllumination => Limited(SelfIllumination, 0, 0, 1);

    /// <summary>The alpha below which nothing is drawn, 0 to 1; 0 is off.</summary>
    public double EffectiveAlphaTest => Limited(AlphaTest, 0, 0, 1);

    /// <summary>What the texture's colours are multiplied by.</summary>
    public AtxColor EffectiveColor => ReadColor(Color, AtxColor.White);

    /// <summary>Whether the texture slides over the face.</summary>
    public bool Scrolls => EffectiveScrollU != 0 || EffectiveScrollV != 0;

    /// <summary>
    /// What the section changes, such as "clamp across, scroll 0.25 across, self-illumination 0.5", or
    /// "nothing changed" when every setting is at its default.
    /// </summary>
    public string Describe()
    {
        var parts = new List<string>();
        if (EffectiveWrapU != AtxWrapMode.Repeat) parts.Add(AtxSchema.WrapToken(EffectiveWrapU) + " across");
        if (EffectiveWrapV != AtxWrapMode.Repeat) parts.Add(AtxSchema.WrapToken(EffectiveWrapV) + " down");
        if (EffectiveFilter != AtxFilterMode.Default) parts.Add(AtxSchema.FilterToken(EffectiveFilter) + " filter");
        if (EffectiveScrollU != 0) parts.Add($"scroll {TomlText.Number(EffectiveScrollU)} across");
        if (EffectiveScrollV != 0) parts.Add($"scroll {TomlText.Number(EffectiveScrollV)} down");
        if (EffectiveSelfIllumination != 0) parts.Add($"self-illumination {TomlText.Number(EffectiveSelfIllumination)}");
        if (EffectiveAlphaTest != 0) parts.Add($"alpha cutoff {TomlText.Number(EffectiveAlphaTest)}");
        if (EffectiveColor != AtxColor.White) parts.Add($"tint {EffectiveColor}");
        return parts.Count == 0 ? "nothing changed" : string.Join(", ", parts);
    }

    /// <summary>
    /// The number the game uses: a value it reads and that is finite, brought into the range, and
    /// otherwise the default.
    /// </summary>
    internal static double Limited(Located<double>? l, double usual, double minimum, double maximum) =>
        l is { Accepted: true, Value: var v } && double.IsFinite(v) ? Math.Clamp(v, minimum, maximum) : usual;

    /// <summary>The colour the game uses: the default for anything but six hexadecimal digits in quotes.</summary>
    internal static AtxColor ReadColor(Located<string>? l, AtxColor usual) =>
        AtxColor.Parse(AtxHeader.NonEmpty(l)) ?? usual;
}

/// <summary>
/// A section that names one more image to draw the texture with, one for all frames. The game leaves the
/// whole section out when it needs a texture and names no usable one, and still loads the .atx.
/// </summary>
public abstract class AtxMap : AtxSection
{
    /// <summary>Which section it is.</summary>
    public abstract AtxKeyScope Scope { get; }

    public Located<string>? Texture { get; init; }
    public Located<bool>? Enabled { get; init; }

    /// <summary>
    /// False when the section turns its effect off. For <c>[detail]</c> and <c>[normal]</c> that includes what
    /// the game would add by itself.
    /// </summary>
    public bool EffectiveEnabled => Enabled is not { Accepted: true, Value: false };

    /// <summary>
    /// The image the game will look for, or null when there is none: the section is missing, turned off,
    /// left out because its name cannot be used, or needs none.
    /// </summary>
    public string? EffectiveTexture => IsPresent && EffectiveEnabled && AtxHeader.NonEmpty(Texture) is { } name
        && !name.EndsWith(".atx", StringComparison.OrdinalIgnoreCase) && AtxSchema.FitsBitmapName(name) ? name : null;

    /// <summary>True when the game leaves the section out because it names no usable texture.</summary>
    public virtual bool IsDropped => IsPresent && EffectiveEnabled && EffectiveTexture is null;

    /// <summary>Whether the game uses the section, provided it finds the image.</summary>
    public bool IsUsed => IsPresent && EffectiveEnabled && !IsDropped;

    /// <summary>What the section does, such as "noise.tga, scale 8, strength 1".</summary>
    public string Describe() => !EffectiveEnabled ? "turned off"
        : IsDropped ? "ignored, no usable texture"
        : $"{EffectiveTexture ?? "even shine"}, {DescribeSettings()}";

    private protected abstract string DescribeSettings();

    private protected static double ReadStrength(Located<double>? l) =>
        AtxRender.Limited(l, AtxSchema.DefaultStrength, 0, AtxSchema.MaxStrength);
}

/// <summary>The <c>[detail]</c> table: a second texture tiled finely over this one up close.</summary>
public sealed class AtxDetail : AtxMap
{
    public override AtxKeyScope Scope => AtxKeyScope.Detail;

    public Located<double>? Scale { get; init; }
    public Located<double>? Strength { get; init; }

    /// <summary>How often the detail texture repeats across the width of this one.</summary>
    public double EffectiveScale => AtxRender.Limited(
        Scale, AtxSchema.DefaultDetailScale, AtxSchema.MinDetailScale, AtxSchema.MaxDetailScale);

    /// <summary>How strongly the detail texture shows; 0 is not at all.</summary>
    public double EffectiveStrength => ReadStrength(Strength);

    private protected override string DescribeSettings() =>
        $"scale {TomlText.Number(EffectiveScale)}, strength {TomlText.Number(EffectiveStrength)}";
}

/// <summary>The <c>[normal]</c> table: which way each point of the surface faces.</summary>
public sealed class AtxNormal : AtxMap
{
    public override AtxKeyScope Scope => AtxKeyScope.Normal;

    public Located<double>? Strength { get; init; }

    /// <summary>What the sideways parts of the map are multiplied by; 0 is flat.</summary>
    public double EffectiveStrength => ReadStrength(Strength);

    private protected override string DescribeSettings() => $"strength {TomlText.Number(EffectiveStrength)}";
}

/// <summary>The <c>[glow]</c> table: what is added to the lit surface, steady or pulsing.</summary>
public sealed class AtxGlow : AtxMap
{
    public override AtxKeyScope Scope => AtxKeyScope.Glow;

    public Located<double>? Strength { get; init; }
    public Located<string>? Color { get; init; }
    public Located<double>? PulseSpeed { get; init; }
    public Located<string>? PulseColor { get; init; }

    /// <summary>What the map is multiplied by, besides the colour; 0 is no glow.</summary>
    public double EffectiveStrength => ReadStrength(Strength);

    /// <summary>The colour of the glow, or of one end of its pulse.</summary>
    public AtxColor EffectiveColor => AtxRender.ReadColor(Color, AtxColor.White);

    /// <summary>Full cycles per second; 0 is steady.</summary>
    public double EffectivePulseSpeed => AtxRender.Limited(PulseSpeed, 0, 0, AtxSchema.MaxPulseSpeed);

    /// <summary>The colour at the other end of the pulse, which starts at <see cref="EffectiveColor"/>.</summary>
    public AtxColor EffectivePulseColor => AtxRender.ReadColor(PulseColor, AtxColor.Black);

    /// <summary>Whether time changes how the map is shown.</summary>
    public bool Pulses => EffectiveTexture is not null && EffectiveStrength > 0 && EffectivePulseSpeed > 0
        && EffectivePulseColor != EffectiveColor;

    private protected override string DescribeSettings()
    {
        string text = $"strength {TomlText.Number(EffectiveStrength)}";
        if (EffectiveColor != AtxColor.White) text += $", color {EffectiveColor}";
        return EffectivePulseSpeed == 0 ? text
            : $"{text}, pulse {TomlText.Number(EffectivePulseSpeed)} per second with {EffectivePulseColor}";
    }
}

/// <summary>
/// The <c>[specular]</c> table: highlights where lights shine on the surface. Alone among the maps it needs
/// no texture: without the key the whole surface shines, so even an empty section does something.
/// </summary>
public sealed class AtxSpecular : AtxMap
{
    public override AtxKeyScope Scope => AtxKeyScope.Specular;

    public Located<double>? Strength { get; init; }
    public Located<double>? Gloss { get; init; }

    public override bool IsDropped => base.IsDropped && Texture is not null;

    /// <summary>How bright the highlights are; 0 is none.</summary>
    public double EffectiveStrength => ReadStrength(Strength);

    /// <summary>The Blinn-Phong exponent: the larger, the smaller the highlight.</summary>
    public double EffectiveGloss => AtxRender.Limited(
        Gloss, AtxSchema.DefaultGloss, AtxSchema.MinGloss, AtxSchema.MaxGloss);

    private protected override string DescribeSettings() =>
        $"strength {TomlText.Number(EffectiveStrength)}, gloss {TomlText.Number(EffectiveGloss)}";
}

/// <summary>The <c>[height]</c> table: how deep each point of the surface lies.</summary>
public sealed class AtxHeight : AtxMap
{
    public override AtxKeyScope Scope => AtxKeyScope.Height;

    public Located<double>? Scale { get; init; }

    /// <summary>How deep black is, as a part of the shorter side of one texture repeat; 0 is off.</summary>
    public double EffectiveScale => AtxRender.Limited(Scale, AtxSchema.DefaultHeightScale, 0, AtxSchema.MaxHeightScale);

    private protected override string DescribeSettings() => $"scale {TomlText.Number(EffectiveScale)}";
}

/// <summary>One <c>[[frame]]</c> entry.</summary>
public sealed class AtxFrame
{
    /// <summary>0-based index, matching what <c>ATX_Set_Frame</c> uses.</summary>
    public int Index { get; init; }

    /// <summary>Span of the <c>[[frame]]</c> line (or of the inline table, in a non-canonical file).</summary>
    public TextSpan HeaderSpan { get; init; }

    /// <summary>
    /// Span of the whole frame block: attached comment lines, the <c>[[frame]]</c> line, its keys,
    /// and any trailing blank lines. Move/duplicate/remove operate on this, so comments travel.
    /// </summary>
    public TextSpan BlockSpan { get; init; }

    public Located<string>? File { get; init; }
    public Located<long>? FrameTime { get; init; }
    public Located<string>? Material { get; init; }

    /// <summary>Keys present in this frame that the schema does not define.</summary>
    public IReadOnlyList<UnknownKey> UnknownKeys { get; init; } = [];

    /// <summary>The filename the game will load, or null when missing/empty/wrong-typed.</summary>
    public string? EffectiveFile => AtxHeader.NonEmpty(File);

    /// <summary>The per-frame time override after clamping, or null when this frame inherits.</summary>
    public int? FrameTimeOverrideMs => FrameTime is { Accepted: true } l
        ? AtxHeader.ClampFrameTime(l.Value)
        : null;

    /// <summary>The per-frame material token, or null when this frame inherits.</summary>
    public string? MaterialOverride => AtxHeader.NonEmpty(Material);
}

/// <summary>
/// An immutable read of one .atx document. Produced by <c>AtxParser</c>; never mutated — GUI
/// actions go through <c>AtxEditor</c> and change the text instead.
/// </summary>
public sealed class AtxModel
{
    public required AtxHeader Header { get; init; }

    public required IReadOnlyList<AtxFrame> Frames { get; init; }

    /// <summary>The <c>[render]</c> section; never null, see <see cref="AtxSection.IsPresent"/>.</summary>
    public AtxRender Render { get; init; } = new();

    /// <summary>The <c>[detail]</c> section; never null, like the ones below.</summary>
    public AtxDetail Detail { get; init; } = new();

    /// <summary>The <c>[normal]</c> section.</summary>
    public AtxNormal Normal { get; init; } = new();

    /// <summary>The <c>[glow]</c> section.</summary>
    public AtxGlow Glow { get; init; } = new();

    /// <summary>The <c>[specular]</c> section.</summary>
    public AtxSpecular Specular { get; init; } = new();

    /// <summary>The <c>[height]</c> section.</summary>
    public AtxHeight Height { get; init; } = new();

    /// <summary>The sections that name one more image, present or not, in the order they are written.</summary>
    public IEnumerable<AtxMap> Maps => AtxSchema.MapScopes.Select(s => (AtxMap)Table(s));

    /// <summary>A section that is a single table.</summary>
    public AtxSection Table(AtxKeyScope scope) => scope switch
    {
        AtxKeyScope.Header => Header,
        AtxKeyScope.Render => Render,
        AtxKeyScope.Detail => Detail,
        AtxKeyScope.Normal => Normal,
        AtxKeyScope.Glow => Glow,
        AtxKeyScope.Specular => Specular,
        AtxKeyScope.Height => Height,
        _ => throw new ArgumentOutOfRangeException(nameof(scope)),
    };

    /// <summary>
    /// Every image the game looks for because of this file, each name once: the frames, the alpha mask and
    /// the images of the sections it uses.
    /// </summary>
    public IReadOnlyList<string> ReferencedImages => [.. Frames.Select(f => f.EffectiveFile)
        .Append(Header.EffectiveAlphaMask)
        .Append(Detail.EffectiveTexture)
        .Concat(Maps.Select(m => m.EffectiveTexture))
        .OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>Top-level keys and tables the format does not define.</summary>
    public IReadOnlyList<UnknownKey> UnknownTopLevel { get; init; } = [];

    /// <summary>Effective time for frame <paramref name="index"/>, exactly as <c>frame_time_for</c> computes it.</summary>
    public int FrameTimeMs(int index)
    {
        if (index < 0 || index >= Frames.Count) return Header.EffectiveFrameTimeMs;
        return Frames[index].FrameTimeOverrideMs ?? Header.EffectiveFrameTimeMs;
    }

    /// <summary>Effective material for frame <paramref name="index"/>, or null when nothing overrides.</summary>
    public string? MaterialFor(int index)
    {
        if (index < 0 || index >= Frames.Count) return Header.EffectiveMaterial;
        return Frames[index].MaterialOverride ?? Header.EffectiveMaterial;
    }

    /// <summary>How many frames set their own <c>frame_time</c> or <c>material</c>.</summary>
    public int OverrideCount => Frames.Count(f => f.FrameTime is not null || f.Material is not null);
}
