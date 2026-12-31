using Cairn.Atx.Editing;
using Cairn.Formats.Imaging;

namespace Cairn.Atx.Schema;

/// <summary>Where a key may appear.</summary>
public enum AtxKeyScope
{
    /// <summary>The <c>[header]</c> table.</summary>
    Header,
    /// <summary>A <c>[[frame]]</c> entry.</summary>
    Frame,
    /// <summary>The <c>[render]</c> table.</summary>
    Render,
    /// <summary>The <c>[detail]</c> table.</summary>
    Detail,
    /// <summary>The <c>[normal]</c> table.</summary>
    Normal,
    /// <summary>The <c>[glow]</c> table.</summary>
    Glow,
    /// <summary>The <c>[specular]</c> table.</summary>
    Specular,
    /// <summary>The <c>[height]</c> table.</summary>
    Height,
}

/// <summary>The TOML value kinds the ATX format uses.</summary>
public enum AtxValueKind
{
    String,
    Integer,
    Boolean,
    /// <summary>A number the game reads with or without a decimal point.</summary>
    Number,
    /// <summary>A colour: a string of six hexadecimal digits, see <see cref="AtxColor"/>.</summary>
    Color,
}

/// <summary>One key in the ATX schema, with everything the UI and linter need to describe it.</summary>
/// <param name="Name">The TOML key, e.g. <c>frame_time</c>.</param>
/// <param name="Scope">Where the key is valid.</param>
/// <param name="Kind">The TOML type the game reads.</param>
/// <param name="Order">Sort order used when emitting or inserting keys.</param>
/// <param name="Label">Short GUI label.</param>
/// <param name="Summary">One-line description for tooltips and the Help reference.</param>
/// <param name="Details">Longer explanation, including defaults and clamping rules.</param>
/// <param name="DefaultText">The effective default, phrased for a level designer, or null if none.</param>
/// <param name="RuntimeEvent">Related Alpine Faction level event, if any.</param>
/// <param name="Minimum">Inclusive lower bound, for integer and number keys.</param>
/// <param name="Maximum">Inclusive upper bound, for integer and number keys, or null when there is none.</param>
/// <param name="Default">The effective default as a value, or null when there is none.</param>
/// <param name="Options">The texts the game accepts, for string keys with a fixed set of them.</param>
/// <param name="AlpineSince">The first Alpine Faction version that reads the key, when it came after the format itself.</param>
/// <param name="LeftOutAtDefault">Whether the editor removes the key rather than write its default.</param>
/// <param name="Required">Whether its section is no use without the key.</param>
public sealed record AtxKeyInfo(
    string Name,
    AtxKeyScope Scope,
    AtxValueKind Kind,
    int Order,
    string Label,
    string Summary,
    string Details,
    string? DefaultText = null,
    string? RuntimeEvent = null,
    double? Minimum = null,
    double? Maximum = null,
    AtxValue? Default = null,
    IReadOnlyList<AtxOptionToken>? Options = null,
    string? AlpineSince = null,
    bool LeftOutAtDefault = false,
    bool Required = false);

/// <summary>One text a string key accepts (case-insensitive), with its user-facing text.</summary>
public sealed record AtxOptionToken(string Token, string Label, string Description);

/// <summary>A <c>format</c> token, its aliases, and the engine format it selects.</summary>
public sealed record AtxFormatToken(string Token, string Alias, EngineFormat Format, string Description)
{
    /// <summary>Both spellings of the token, canonical first.</summary>
    public IEnumerable<string> AllSpellings => [Token, Alias];
}

/// <summary>A surface material token and its stock RF material index.</summary>
public sealed record AtxMaterialToken(string Token, int Index, string Description);

/// <summary>How the controller advances frames. Values match <c>AtxSpec::AnimationMode</c>.</summary>
public enum AtxAnimationMode
{
    /// <summary>No auto playback; frames change only through <c>ATX_Set_Frame</c>.</summary>
    Static = 0,
    /// <summary>Forward to the last frame, then backward to the first, repeating.</summary>
    PingPong = 1,
    /// <summary>Forward; wraps to frame 0 after the last, repeating.</summary>
    Loop = 2,
    /// <summary>Forward; stops and holds on the last frame.</summary>
    PlayOnce = 3,
    /// <summary>Any frame but the one showing, picked at random, repeating.</summary>
    Random = 4,
}

/// <summary>What shows past the edge of the texture on one axis. The order is that of the options in the schema.</summary>
public enum AtxWrapMode
{
    /// <summary>The texture again.</summary>
    Repeat,
    /// <summary>The pixels of the edge, stretched.</summary>
    Clamp,
    /// <summary>The texture flipped, every second time.</summary>
    Mirror,
}

/// <summary>How the texture is filtered. The order is that of the options in the schema.</summary>
public enum AtxFilterMode
{
    /// <summary>As the player's settings say.</summary>
    Default,
    /// <summary>Sharp pixels when seen up close.</summary>
    Nearest,
}

/// <summary>
/// An animation mode with its user-facing text, and the first Alpine Faction version that has it when
/// it came after the format itself.
/// </summary>
public sealed record AtxAnimationModeInfo(
    AtxAnimationMode Mode, string Label, string Description, string? AlpineSince = null);

/// <summary>
/// The single source of truth for the ATX format: every key, type, default, limit and enum token,
/// plus the user-facing documentation for each. The linter, completion, hover docs, GUI labels and
/// the Help reference all read from here — when the format grows, this file changes first.
/// </summary>
public static class AtxSchema
{
    /// <summary>The <c>[header]</c> table name.</summary>
    public const string HeaderTable = "header";

    /// <summary>The <c>[[frame]]</c> array-of-tables name.</summary>
    public const string FrameArray = "frame";

    /// <summary>The <c>[render]</c> table name.</summary>
    public const string RenderTable = "render";

    /// <summary>The <c>[detail]</c> table name.</summary>
    public const string DetailTable = "detail";

    /// <summary>The <c>[normal]</c> table name.</summary>
    public const string NormalTable = "normal";

    /// <summary>The <c>[glow]</c> table name.</summary>
    public const string GlowTable = "glow";

    /// <summary>The <c>[specular]</c> table name.</summary>
    public const string SpecularTable = "specular";

    /// <summary>The <c>[height]</c> table name.</summary>
    public const string HeightTable = "height";

    /// <summary>First Alpine Faction version with <c>[render]</c>, <c>random_start</c> and the Random mode.</summary>
    public const string RenderAlpineSince = "1.6.0";

    /// <summary>First Alpine Faction version with <c>[normal]</c>, <c>[glow]</c>, <c>[specular]</c> and <c>[height]</c>.</summary>
    public const string MapsAlpineSince = "1.6.0";

    /// <summary>First Alpine Faction version with <c>[detail]</c>.</summary>
    public const string DetailAlpineSince = "1.5.0";

    // Key names (mirrors spec.h).
    public const string KeyFrameTime = "frame_time";
    public const string KeyInitiallyOn = "initially_on";
    public const string KeyAnimationMode = "animation_mode";
    public const string KeyFormat = "format";
    public const string KeyAlphaMask = "alpha_mask";
    public const string KeyMaterial = "material";
    public const string KeyFile = "file";
    public const string KeyRandomStart = "random_start";
    public const string KeyWrapU = "wrap_u";
    public const string KeyWrapV = "wrap_v";
    public const string KeyFilter = "filter";
    public const string KeyScrollU = "scroll_u";
    public const string KeyScrollV = "scroll_v";
    public const string KeySelfIllumination = "self_illumination";
    public const string KeyAlphaTest = "alpha_test";
    public const string KeyColor = "color";
    public const string KeyTexture = "texture";
    public const string KeyScale = "scale";
    public const string KeyStrength = "strength";
    public const string KeyEnabled = "enabled";
    public const string KeyPulseSpeed = "pulse_speed";
    public const string KeyPulseColor = "pulse_color";
    public const string KeyGloss = "gloss";

    /// <summary>Lower bound the parser clamps frame times to (<c>ATX_MIN_FRAME_TIME_MS</c>).</summary>
    public const int MinFrameTimeMs = 1;

    /// <summary>Default time between frames when <c>frame_time</c> is absent.</summary>
    public const int DefaultFrameTimeMs = 100;

    /// <summary>Default for <c>initially_on</c>.</summary>
    public const bool DefaultInitiallyOn = true;

    /// <summary>Default animation mode when <c>animation_mode</c> is absent.</summary>
    public const AtxAnimationMode DefaultAnimationMode = AtxAnimationMode.Static;

    /// <summary>Fastest scroll either way, in tiles per second.</summary>
    public const double MaxScrollSpeed = 100;

    /// <summary>Limits and defaults of <c>[detail]</c>.</summary>
    public const double MinDetailScale = 0.01, MaxDetailScale = 1024, DefaultDetailScale = 8;

    /// <summary>Highest and usual <c>strength</c>, the same in every section that has one.</summary>
    public const double MaxStrength = 8, DefaultStrength = 1;

    /// <summary>Fastest pulse of a glow, in full cycles per second.</summary>
    public const double MaxPulseSpeed = 20;

    /// <summary>Limits and default of <c>gloss</c>.</summary>
    public const double MinGloss = 1, MaxGloss = 128, DefaultGloss = 20;

    /// <summary>Highest and usual <c>scale</c> of <c>[height]</c>.</summary>
    public const double MaxHeightScale = 0.25, DefaultHeightScale = 0.04;

    /// <summary>Largest whole number the game takes for a number key; it ignores one it cannot hold exactly.</summary>
    public const long MaxNumberInteger = 1L << 53;

    /// <summary>
    /// Longest bitmap name the engine can hold: its name buffer is 32 bytes including the
    /// terminator, so 31 characters is the practical limit.
    /// </summary>
    public const int MaxBitmapNameLength = 31;

    /// <summary>
    /// Every extension <c>bm_read_header</c> can resolve a texture from, in precedence order
    /// (<c>g_texture_extensions</c> in bmpman.cpp).
    /// </summary>
    public static IReadOnlyList<string> TextureExtensions { get; } =
        [".atx", ".dds", ".png", ".jpg", ".jpeg", ".vbm", ".tga", ".pcx", ".vaf", ".m2v"];

    /// <summary>
    /// Extensions the engine probes as siblings before falling back to the literal name — the
    /// supersede chain minus <c>.atx</c> (nesting is rejected).
    /// </summary>
    public static IReadOnlyList<string> SupersedeProbeExtensions { get; } =
        [".dds", ".png", ".jpg", ".jpeg"];

    /// <summary>
    /// Extensions ATX Workbench can decode itself, so it can show a thumbnail and check the size
    /// and format. The engine resolves more than these (.vaf, .m2v); those are accepted by
    /// ATX028 but cannot be previewed or compared against frame 0.
    /// </summary>
    public static IReadOnlyList<string> ReadableExtensions { get; } =
        [".dds", ".png", ".jpg", ".jpeg", ".vbm", ".tga", ".pcx"];

    /// <summary>Accepted <c>format</c> tokens (case-insensitive), in schema order.</summary>
    public static IReadOnlyList<AtxFormatToken> FormatTokens { get; } =
    [
        new("565", "565_rgb", EngineFormat.Rgb565,
            "16-bit colour, no transparency. Smallest, slight colour banding."),
        new("4444", "4444_argb", EngineFormat.Argb4444,
            "16-bit colour with 16 levels of transparency. Good for soft-edged effects on a budget."),
        new("1555", "1555_argb", EngineFormat.Argb1555,
            "16-bit colour with on/off transparency only. Good for cut-out shapes."),
        new("888", "888_rgb", EngineFormat.Rgb888,
            "24-bit colour, no transparency. Full colour fidelity."),
        new("8888", "8888_argb", EngineFormat.Argb8888,
            "32-bit colour with 256 levels of transparency. Best quality, most memory."),
    ];

    /// <summary>Accepted <c>material</c> tokens (case-insensitive) with their RF material indices.</summary>
    public static IReadOnlyList<AtxMaterialToken> Materials { get; } =
    [
        new("default", 0, "The game's default surface, whatever the texture's name would give."),
        new("rock", 1, "Stone, concrete, cave walls."),
        new("metal", 2, "Panels, grates, machinery."),
        new("flesh", 3, "Organic surfaces."),
        new("water", 4, "Water surfaces."),
        new("lava", 5, "Lava surfaces."),
        new("solid", 6, "Generic hard surface."),
        new("sand", 7, "Sand, gravel, dirt."),
        new("ice", 8, "Ice and frost."),
        new("glass", 9, "Glass and transparent panels."),
    ];

    /// <summary>Accepted <c>wrap_u</c> and <c>wrap_v</c> texts, in the order of <see cref="AtxWrapMode"/>.</summary>
    public static IReadOnlyList<AtxOptionToken> WrapOptions { get; } =
    [
        new("repeat", "Repeat", "The texture starts again past its edge."),
        new("clamp", "Clamp", "The pixels of the edge are stretched, so the texture shows only once."),
        new("mirror", "Mirror", "The texture starts again flipped, so its edges always meet."),
    ];

    /// <summary>Accepted <c>filter</c> texts, in the order of <see cref="AtxFilterMode"/>.</summary>
    public static IReadOnlyList<AtxOptionToken> FilterOptions { get; } =
    [
        new("default", "Default", "Filtered as the player's settings say."),
        new("nearest", "Nearest", "Pixels stay sharp up close. From afar the texture is still smoothed."),
    ];

    /// <summary>Every animation mode with its user-facing description.</summary>
    public static IReadOnlyList<AtxAnimationModeInfo> AnimationModes { get; } =
    [
        new(AtxAnimationMode.Static, "Static",
            "Frames never advance on their own. Change frames from level events with ATX_Set_Frame."),
        new(AtxAnimationMode.PingPong, "Ping-Pong",
            "Plays forward to the last frame, then backward to the first, over and over."),
        new(AtxAnimationMode.Loop, "Loop",
            "Plays forward and starts again at frame 0 after the last frame."),
        new(AtxAnimationMode.PlayOnce, "Play Once",
            "Plays forward once and holds on the last frame."),
        new(AtxAnimationMode.Random, "Random",
            "Changes to any other frame at random when a frame's time is up, never the same one twice in a row.",
            RenderAlpineSince),
    ];

    /// <summary>Every key in the format, header keys first, each in emit order.</summary>
    public static IReadOnlyList<AtxKeyInfo> Keys { get; } =
    [
        new(KeyFrameTime, AtxKeyScope.Header, AtxValueKind.Integer, 0,
            "Frame time",
            "Default time each frame is shown, in milliseconds.",
            "Applies to every frame that does not set its own frame_time. Values below 1 are "
            + "raised to 1 by the game. Omit the key to get 100 ms.",
            "100 ms", "ATX_Set_Frame_Time", MinFrameTimeMs, Default: AtxValue.Integer(DefaultFrameTimeMs)),

        new(KeyInitiallyOn, AtxKeyScope.Header, AtxValueKind.Boolean, 1,
            "Start playing on level load",
            "Whether the animation is already playing when the level loads.",
            "Ignored when animation_mode is Static, because Static never advances by itself. "
            + "Set it to false to have the animation wait for an ATX_Play event.",
            "true", "ATX_Play / ATX_Pause", Default: AtxValue.Boolean(DefaultInitiallyOn)),

        new(KeyAnimationMode, AtxKeyScope.Header, AtxValueKind.Integer, 2,
            "Animation mode",
            "How the frames advance: 0 Static, 1 Ping-Pong, 2 Loop, 3 Play Once, 4 Random.",
            "Any other number falls back to Static and the game logs a warning. Random is in Alpine Faction "
            + RenderAlpineSince + " and later; earlier versions treat it as Static.",
            "0 (Static)", "ATX_Set_Frame", 0, (int)AtxAnimationMode.Random,
            AtxValue.Integer((int)DefaultAnimationMode)),

        new(KeyRandomStart, AtxKeyScope.Header, AtxValueKind.Boolean, 3,
            "Start on a random frame",
            "Whether the texture starts on a frame picked at random each time it is loaded.",
            "A Static texture keeps the frame it was given, which varies a surface from one level load to the "
            + "next. The other modes carry on from it, except Play Once, which always starts at the first "
            + "frame. With initially_on = false the frame is still picked, and then held.",
            "false", Default: AtxValue.Boolean(false), AlpineSince: RenderAlpineSince, LeftOutAtDefault: true),

        new(KeyFormat, AtxKeyScope.Header, AtxValueKind.String, 4,
            "Pixel format",
            "Converts every frame into this pixel format after loading.",
            "Only works on uncompressed images. DXT-compressed frames (.dds) cannot be converted "
            + "and the ATX will fail to load. Omit the key to keep each frame's source format.",
            "keep the source format"),

        new(KeyAlphaMask, AtxKeyScope.Header, AtxValueKind.String, 5,
            "Alpha mask",
            "An 8-bit greyscale image used as the transparency of every frame.",
            "Its width, height and mip count must match frame 0. If the chosen format has no "
            + "alpha the game promotes it automatically (565 becomes 4444, 888 becomes 8888).",
            "none"),

        new(KeyMaterial, AtxKeyScope.Header, AtxValueKind.String, 6,
            "Material",
            "Surface material reported for footsteps, bullet impacts and decals.",
            "Overrides whatever the engine would derive from the texture name, and \"default\" does so too. "
            + "A frame can override this for itself.",
            "not set (engine decides)"),

        new(KeyFile, AtxKeyScope.Frame, AtxValueKind.String, 0,
            "File",
            "The image file for this frame.",
            "Required. Must be a bare filename with no folder path, because RF's file system is "
            + "flat. It cannot be another .atx file.",
            null, Required: true),

        new(KeyFrameTime, AtxKeyScope.Frame, AtxValueKind.Integer, 1,
            "Frame time",
            "How long this one frame is shown, in milliseconds.",
            "Overrides the texture's frame_time for this frame only. Values below 1 are raised to 1.",
            "inherit the texture frame time", "ATX_Set_Frame_Time", MinFrameTimeMs),

        new(KeyMaterial, AtxKeyScope.Frame, AtxValueKind.String, 2,
            "Material",
            "Surface material reported while this frame is showing.",
            "Overrides the texture-wide material for this frame only.",
            "inherit the texture material"),

        Render(KeyWrapU, AtxValueKind.String, 0,
            "Wrap across",
            "What shows past the left and right edges of the texture.",
            "repeat shows the texture again, clamp stretches its edge pixels and mirror shows it flipped. "
            + "Clamping both ways hides the seams of a skybox whose faces each show the texture once.",
            "repeat", AtxValue.String("repeat"), options: WrapOptions),

        Render(KeyWrapV, AtxValueKind.String, 1,
            "Wrap down",
            "What shows past the top and bottom edges of the texture.",
            "The same choices as for wrap_u: repeat, clamp or mirror.",
            "repeat", AtxValue.String("repeat"), options: WrapOptions),

        Render(KeyFilter, AtxValueKind.String, 2,
            "Filter",
            "Whether the texture's pixels stay sharp up close.",
            "nearest draws hard-edged pixels when the texture is enlarged; seen from afar it is still "
            + "smoothed. default leaves it to the player's settings.",
            "default", AtxValue.String("default"), options: FilterOptions),

        Render(KeyScrollU, AtxValueKind.Number, 3,
            "Scroll left",
            "How fast the texture slides sideways, in tiles per second.",
            "A positive speed slides the picture to the left on a face that is mapped the usual way round, a "
            + "negative one to the right. It adds to any scrolling set on the face itself.",
            "0", AtxValue.Real(0), -MaxScrollSpeed, MaxScrollSpeed),

        Render(KeyScrollV, AtxValueKind.Number, 4,
            "Scroll up",
            "How fast the texture slides up or down, in tiles per second.",
            "A positive speed slides the picture up on a face that is mapped the usual way round, a negative "
            + "one down. It adds to any scrolling set on the face itself.",
            "0", AtxValue.Real(0), -MaxScrollSpeed, MaxScrollSpeed),

        Render(KeySelfIllumination, AtxValueKind.Number, 5,
            "Self-illumination",
            "The least light the texture is drawn with, from 0 to 1.",
            "1 is full brightness however dark the place is. It lights nothing around the texture, and fog "
            + "still covers it.",
            "0", AtxValue.Real(0), 0, 1),

        Render(KeyAlphaTest, AtxValueKind.Number, 6,
            "Alpha cutoff",
            "Parts of the texture with less alpha than this are not drawn.",
            "For cut-outs with hard edges. The parts that are drawn keep their own transparency. 0 turns it "
            + "off. It needs frames with an alpha channel, or an alpha_mask.",
            "0", AtxValue.Real(0), 0, 1),

        Render(KeyColor, AtxValueKind.Color, 7,
            "Tint",
            "A colour the texture is multiplied by.",
            "Six hexadecimal digits in quotes, two each for red, green and blue: \"FF8000\" is orange, and "
            + "\"FFFFFF\" changes nothing. It leaves the transparency, the glow and the highlights alone.",
            "FFFFFF", AtxValue.Color(AtxColor.White)),

        Map(AtxKeyScope.Normal, KeyTexture, AtxValueKind.String, 0,
            "Normal map",
            "An image whose colours say which way each point of the surface faces, so that light brings out bumps.",
            NeededMap(NormalTable) + " Red is right, green is up (the OpenGL way) and blue is out of the surface. "
            + "All three are read, so a map with only two channels does not work.",
            null, null, required: true),

        Map(AtxKeyScope.Normal, KeyStrength, AtxValueKind.Number, 1,
            "Normal map strength",
            "How deep the bumps look.",
            "0 makes the surface flat, and also stops the game from adding bumps by itself.",
            "1", AtxValue.Real(DefaultStrength), 0, MaxStrength),

        Map(AtxKeyScope.Normal, KeyEnabled, AtxValueKind.Boolean, 2,
            "Normal map on",
            "Whether this texture gets bumps at all.",
            "false also turns off the bumps the game would add by itself.",
            "true", AtxValue.Boolean(true)),

        Map(AtxKeyScope.Glow, KeyTexture, AtxValueKind.String, 0,
            "Glow map",
            "An image that is added to the lit surface, so its bright parts show in the dark.",
            NeededMap(GlowTable) + " Black does not glow. The glow lights nothing around the texture.",
            null, null, required: true),

        Map(AtxKeyScope.Glow, KeyStrength, AtxValueKind.Number, 1,
            "Glow strength",
            "How brightly the glow map shines.",
            "0 does not show it at all.",
            "1", AtxValue.Real(DefaultStrength), 0, MaxStrength),

        Map(AtxKeyScope.Glow, KeyColor, AtxValueKind.Color, 2,
            "Glow colour",
            "A colour the glow map is multiplied by.",
            "Six hexadecimal digits in quotes, such as \"00FF40\". \"FFFFFF\" shows the map in its own colours.",
            "FFFFFF", AtxValue.Color(AtxColor.White)),

        Map(AtxKeyScope.Glow, KeyPulseSpeed, AtxValueKind.Number, 3,
            "Pulse speed",
            "How often the glow goes from color to pulse_color and back, in cycles per second.",
            "0 is a steady glow. Textures with the same speed pulse together.",
            "0", AtxValue.Real(0), 0, MaxPulseSpeed),

        Map(AtxKeyScope.Glow, KeyPulseColor, AtxValueKind.Color, 4,
            "Pulse colour",
            "The colour at the other end of the pulse.",
            "Six hexadecimal digits in quotes. \"000000\" fades the glow out completely. It does nothing while "
            + "pulse_speed is 0.",
            "000000", AtxValue.Color(AtxColor.Black)),

        Map(AtxKeyScope.Glow, KeyEnabled, AtxValueKind.Boolean, 5,
            "Glow on",
            "Whether the texture glows.",
            "false keeps the other settings in the file without using them.",
            "true", AtxValue.Boolean(true)),

        Map(AtxKeyScope.Specular, KeyTexture, AtxValueKind.String, 0,
            "Specular map",
            "An image that says where the surface shines. Only its red channel is read.",
            "Leave the key out to have the whole surface shine evenly. White shines fully and black not at all. A "
            + "file name of at most 31 characters, not another .atx: with any other name, an empty one included, "
            + "the game leaves the whole [specular] section out and still loads the texture.",
            "none (shines evenly)", null),

        Map(AtxKeyScope.Specular, KeyStrength, AtxValueKind.Number, 1,
            "Specular strength",
            "How bright the highlights of lights are.",
            "0.3 to 0.7 suits most textures; at 1 and above, highlights can wash out a bright texture. 0 turns "
            + "them off.",
            "1", AtxValue.Real(DefaultStrength), 0, MaxStrength),

        Map(AtxKeyScope.Specular, KeyGloss, AtxValueKind.Number, 2,
            "Gloss",
            "How small and sharp the highlights are.",
            "A low number gives wide, soft highlights, as on worn plastic; a high one gives small, sharp ones, as "
            + "on polished metal.",
            "20", AtxValue.Real(DefaultGloss), MinGloss, MaxGloss),

        Map(AtxKeyScope.Specular, KeyEnabled, AtxValueKind.Boolean, 3,
            "Specular on",
            "Whether the texture shines.",
            "false keeps the other settings in the file without using them.",
            "true", AtxValue.Boolean(true)),

        Map(AtxKeyScope.Height, KeyTexture, AtxValueKind.String, 0,
            "Height map",
            "An image that says how deep each point lies, so that the surface looks carved. Only its red channel is read.",
            NeededMap(HeightTable) + " White is the surface itself and black the deepest.",
            null, null, required: true),

        Map(AtxKeyScope.Height, KeyScale, AtxValueKind.Number, 1,
            "Depth",
            "How deep black is, as a part of the shorter side of one texture repeat.",
            "Above about 0.1, layers can show when the surface is seen at an angle. 0 turns it off.",
            "0.04", AtxValue.Real(DefaultHeightScale), 0, MaxHeightScale),

        Map(AtxKeyScope.Height, KeyEnabled, AtxValueKind.Boolean, 2,
            "Height map on",
            "Whether the surface looks carved.",
            "false keeps the other settings in the file without using them.",
            "true", AtxValue.Boolean(true)),

        Map(AtxKeyScope.Detail, KeyTexture, AtxValueKind.String, 0,
            "Detail texture",
            "A greyscale image tiled finely over this texture when it is seen up close.",
            NeededMap(DetailTable),
            null, null, required: true),

        Map(AtxKeyScope.Detail, KeyScale, AtxValueKind.Number, 1,
            "Detail scale",
            "How many times the detail texture repeats across the width of this texture.",
            "On a texture that scrolls, use a whole number: with any other the detail jumps now and then.",
            "8", AtxValue.Real(DefaultDetailScale), MinDetailScale, MaxDetailScale),

        Map(AtxKeyScope.Detail, KeyStrength, AtxValueKind.Number, 2,
            "Detail strength",
            "How strongly the detail texture shows.",
            "0 does not show it at all.",
            "1", AtxValue.Real(DefaultStrength), 0, MaxStrength),

        Map(AtxKeyScope.Detail, KeyEnabled, AtxValueKind.Boolean, 3,
            "Detail on",
            "Whether this texture gets a detail texture at all.",
            "false also turns off the detail the game would add by itself.",
            "true", AtxValue.Boolean(true)),
    ];

    private static AtxKeyInfo Render(
        string name, AtxValueKind kind, int order, string label, string summary, string details, string defaultText,
        AtxValue value, double? minimum = null, double? maximum = null, IReadOnlyList<AtxOptionToken>? options = null) =>
        new(name, AtxKeyScope.Render, kind, order, label, summary, details, defaultText, null, minimum, maximum,
            value, options, RenderAlpineSince, true);

    /// <summary>A key of one of the sections in <see cref="MapScopes"/>.</summary>
    private static AtxKeyInfo Map(
        AtxKeyScope scope, string name, AtxValueKind kind, int order, string label, string summary, string details,
        string? defaultText, AtxValue? value, double? minimum = null, double? maximum = null, bool required = false) =>
        new(name, scope, kind, order, label, summary, details, defaultText, null, minimum, maximum,
            value, null, AlpineSince(scope), true, required);

    private static string NeededMap(string table) =>
        "Required unless enabled is false. A file name of at most 31 characters, not another .atx. Without "
        + $"a usable name the game leaves the whole [{table}] section out and still loads the texture.";

    private static readonly Dictionary<AtxKeyScope, IReadOnlyList<AtxKeyInfo>> KeysByScope = Keys
        .GroupBy(k => k.Scope).ToDictionary(g => g.Key, g => (IReadOnlyList<AtxKeyInfo>)[.. g.OrderBy(k => k.Order)]);

    /// <summary>Keys valid in <c>[header]</c>, in emit order.</summary>
    public static IReadOnlyList<AtxKeyInfo> HeaderKeys => KeysOf(AtxKeyScope.Header);

    /// <summary>Keys valid in a <c>[[frame]]</c> entry, in emit order.</summary>
    public static IReadOnlyList<AtxKeyInfo> FrameKeys => KeysOf(AtxKeyScope.Frame);

    /// <summary>Keys valid in <c>[render]</c>, in emit order.</summary>
    public static IReadOnlyList<AtxKeyInfo> RenderKeys => KeysOf(AtxKeyScope.Render);

    /// <summary>Keys valid in <c>[detail]</c>, in emit order.</summary>
    public static IReadOnlyList<AtxKeyInfo> DetailKeys => KeysOf(AtxKeyScope.Detail);

    /// <summary>The sections that name one more image to draw with, in the order they are written.</summary>
    public static IReadOnlyList<AtxKeyScope> MapScopes { get; } =
        [AtxKeyScope.Normal, AtxKeyScope.Glow, AtxKeyScope.Specular, AtxKeyScope.Height, AtxKeyScope.Detail];

    /// <summary>The sections that are single tables, in the order they are written.</summary>
    public static IReadOnlyList<AtxKeyScope> TableScopes { get; } =
        [AtxKeyScope.Header, AtxKeyScope.Render, .. MapScopes];

    /// <summary>Keys valid in <paramref name="scope"/>, in emit order.</summary>
    public static IReadOnlyList<AtxKeyInfo> KeysOf(AtxKeyScope scope) => KeysByScope[scope];

    /// <summary>The TOML name of a section, without its brackets.</summary>
    public static string TableName(AtxKeyScope scope) => scope switch
    {
        AtxKeyScope.Header => HeaderTable,
        AtxKeyScope.Render => RenderTable,
        AtxKeyScope.Detail => DetailTable,
        AtxKeyScope.Normal => NormalTable,
        AtxKeyScope.Glow => GlowTable,
        AtxKeyScope.Specular => SpecularTable,
        AtxKeyScope.Height => HeightTable,
        _ => FrameArray,
    };

    /// <summary>What the image of a section in <see cref="MapScopes"/> is called in a sentence, such as "normal map".</summary>
    public static string MapName(AtxKeyScope scope) => FindKey(scope, KeyTexture)!.Label.ToLowerInvariant();

    /// <summary>One line on what a section is for.</summary>
    public static string SectionSummary(AtxKeyScope scope) => scope switch
    {
        AtxKeyScope.Header => "Settings of the whole texture.",
        AtxKeyScope.Render => "How the texture is drawn.",
        AtxKeyScope.Detail => "A second texture tiled finely over this one up close.",
        AtxKeyScope.Normal => "A map of bumps that light brings out.",
        AtxKeyScope.Glow => "A map of the parts that show in the dark, steady or pulsing.",
        AtxKeyScope.Specular =>
            "Highlights where lights shine on the surface. A section with nothing in it has it shine evenly.",
        AtxKeyScope.Height => "A map of depths that makes the surface look carved.",
        _ => "One frame, in playing order.",
    };

    /// <summary>The first Alpine Faction version with a section, or null when the format always had it.</summary>
    public static string? AlpineSince(AtxKeyScope scope) => scope switch
    {
        AtxKeyScope.Header or AtxKeyScope.Frame => null,
        AtxKeyScope.Render => RenderAlpineSince,
        AtxKeyScope.Detail => DetailAlpineSince,
        _ => MapsAlpineSince,
    };

    /// <summary>A section as it is written in a file: <c>[render]</c>, or <c>[[frame]]</c>.</summary>
    public static string SectionText(AtxKeyScope scope) =>
        scope == AtxKeyScope.Frame ? $"[[{FrameArray}]]" : $"[{TableName(scope)}]";

    /// <summary>"Alpine Faction 1.6.0 and later", for showing where a key or mode came in.</summary>
    public static string AlpineNote(string since) => $"Alpine Faction {since} and later";

    /// <summary>Whether <paramref name="value"/> is what the game uses when the key is not there.</summary>
    public static bool IsDefault(AtxKeyScope scope, string name, AtxValue value) =>
        FindKey(scope, name) is { Default: { } usual } info && info.Kind switch
        {
            // a whole number means the same with and without a point
            AtxValueKind.Number when value.Kind == AtxValueKind.Integer => usual.Fraction == value.Number,
            AtxValueKind.String or AtxValueKind.Color => value.Kind is AtxValueKind.String or AtxValueKind.Color
                && string.Equals(usual.Text, value.Text, StringComparison.OrdinalIgnoreCase),
            _ => usual == value,
        };

    /// <summary>Looks a key up by name and scope. TOML keys are case-sensitive, and so is this.</summary>
    public static AtxKeyInfo? FindKey(AtxKeyScope scope, string name) =>
        Keys.FirstOrDefault(k => k.Scope == scope && k.Name == name);

    /// <summary>Emit order for a key, or <see cref="int.MaxValue"/> if it is not in the schema.</summary>
    public static int KeyOrder(AtxKeyScope scope, string name) =>
        FindKey(scope, name)?.Order ?? int.MaxValue;

    /// <summary>
    /// Port of <c>atx_parse_format_token</c>. Case-insensitive; returns null for unknown tokens.
    /// </summary>
    public static AtxFormatToken? ParseFormatToken(string? token)
    {
        if (string.IsNullOrEmpty(token)) return null;
        return FormatTokens.FirstOrDefault(f =>
            string.Equals(f.Token, token, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(f.Alias, token, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Port of <c>parse_material_name</c>. Case-insensitive; returns null for unknown tokens.</summary>
    public static AtxMaterialToken? ParseMaterial(string? token)
    {
        if (string.IsNullOrEmpty(token)) return null;
        return Materials.FirstOrDefault(m =>
            string.Equals(m.Token, token, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Maps an in-range integer to an animation mode; out-of-range values return null.</summary>
    public static AtxAnimationMode? ParseAnimationMode(long value) =>
        value is >= 0 and <= (int)AtxAnimationMode.Random ? (AtxAnimationMode)(int)value : null;

    /// <summary>Port of <c>atx_parse_wrap_token</c>. Case-insensitive; returns null for unknown texts.</summary>
    public static AtxWrapMode? ParseWrap(string? token) =>
        OptionIndex(WrapOptions, token) is >= 0 and var i ? (AtxWrapMode)i : null;

    /// <summary>The filter a text selects, or null when the game does not know it. Case-insensitive.</summary>
    public static AtxFilterMode? ParseFilter(string? token) =>
        OptionIndex(FilterOptions, token) is >= 0 and var i ? (AtxFilterMode)i : null;

    /// <summary>The text to write for a wrap mode.</summary>
    public static string WrapToken(AtxWrapMode mode) => WrapOptions[(int)mode].Token;

    /// <summary>The text to write for a filter.</summary>
    public static string FilterToken(AtxFilterMode mode) => FilterOptions[(int)mode].Token;

    private static int OptionIndex(IReadOnlyList<AtxOptionToken> options, string? token)
    {
        for (int i = 0; i < options.Count; i++)
        {
            if (string.Equals(options[i].Token, token, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }

    /// <summary>Human-readable label for a mode, e.g. "Ping-Pong".</summary>
    public static string AnimationModeLabel(AtxAnimationMode mode) =>
        AnimationModes.First(m => m.Mode == mode).Label;

    /// <summary>Every accepted <c>format</c> spelling, for "valid tokens are …" messages.</summary>
    public static IReadOnlyList<string> AllFormatSpellings { get; } =
        [.. FormatTokens.SelectMany(f => f.AllSpellings)];

    /// <summary>Every accepted <c>material</c> token.</summary>
    public static IReadOnlyList<string> AllMaterialTokens { get; } =
        [.. Materials.Select(m => m.Token)];

    /// <summary>
    /// True when the game accepts a name of this length. It counts bytes of UTF-8 and counts a folder
    /// written in front too.
    /// </summary>
    public static bool FitsBitmapName(string name) =>
        System.Text.Encoding.UTF8.GetByteCount(name) <= MaxBitmapNameLength;

    /// <summary>True when <paramref name="fileName"/> ends with a recognised texture extension.</summary>
    public static bool HasTextureExtension(string fileName) =>
        TextureExtensions.Any(e => fileName.EndsWith(e, StringComparison.OrdinalIgnoreCase));

    /// <summary>Port of <c>bm_strip_texture_ext</c>: removes a recognised texture extension.</summary>
    public static string StripTextureExtension(string fileName)
    {
        foreach (string ext in TextureExtensions)
        {
            if (fileName.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
                return fileName[..^ext.Length];
        }
        return fileName;
    }
}
