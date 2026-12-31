namespace Cairn.Atx.Linting;

/// <summary>A linter rule: code, usual severity (null when it depends on the case), title and what to do about it.</summary>
public sealed record AtxRule(string Code, DiagnosticSeverity? Severity, string Title, string Help);

/// <summary>Every lint rule id, so call sites never spell a code by hand.</summary>
public static class AtxRules
{
    public const string Syntax = "ATX001";
    public const string NoFrames = "ATX002";
    public const string FrameFileMissing = "ATX003";
    public const string NestedAtx = "ATX004";
    public const string UnknownFormat = "ATX005";
    public const string UnknownMaterial = "ATX006";
    public const string BadStructure = "ATX007";
    public const string OwnName = "ATX008";
    public const string FrameImageNotFound = "ATX010";
    public const string FrameMismatch = "ATX011";
    public const string MaskNotFound = "ATX012";
    public const string MaskMismatch = "ATX013";
    public const string MaskNotGreyscale = "ATX014";
    public const string CompressedTransform = "ATX015";
    public const string ImageUnreadable = "ATX016";
    public const string DetailTextureNotFound = "ATX017";
    public const string MapNotFound = "ATX018";
    public const string MapIsAtx = "ATX019";
    public const string WrongType = "ATX020";
    public const string FrameTimeTooSmall = "ATX021";
    public const string AnimationModeOutOfRange = "ATX022";
    public const string UnknownKey = "ATX023";
    public const string UnknownTopLevel = "ATX024";
    public const string PathSeparator = "ATX026";
    public const string NameTooLong = "ATX027";
    public const string UnsupportedExtension = "ATX028";
    public const string InitiallyOnWithStatic = "ATX030";
    public const string SingleFrameAnimated = "ATX031";
    public const string RedundantFrameTime = "ATX033";
    public const string RedundantMaterial = "ATX034";
    public const string MaskPromotesFormat = "ATX035";
    public const string MaskWith1555 = "ATX036";
    public const string EmptyString = "ATX037";
    public const string RandomStartNoEffect = "ATX038";
    public const string RedundantDefault = "ATX039";
    public const string NumberOutOfRange = "ATX040";
    public const string UnusableNumber = "ATX041";
    public const string UnknownOption = "ATX042";
    public const string DetailTextureUnusable = "ATX043";
    public const string MapUnusable = "ATX044";
    public const string InvalidColor = "ATX045";
    public const string ImageSuperseded = "ATX046";
    public const string DetailTextureDark = "ATX047";
    public const string ClampWithScroll = "ATX050";
    public const string AlphaTestWithoutAlpha = "ATX051";
    public const string DetailScaleWithScroll = "ATX052";
    public const string PulseColorWithoutPulse = "ATX053";
    public const string HeightScaleDeep = "ATX054";
    public const string SpecularStrong = "ATX055";
    public const string NormalMapUnusual = "ATX056";

    /// <summary>Rules that need image files on disk, and therefore run asynchronously.</summary>
    public static IReadOnlyList<string> AssetRules { get; } =
    [
        FrameImageNotFound, FrameMismatch, MaskNotFound, MaskMismatch,
        MaskNotGreyscale, CompressedTransform, ImageUnreadable, DetailTextureNotFound,
        MapNotFound, MapIsAtx, ImageSuperseded, DetailTextureDark, AlphaTestWithoutAlpha, NormalMapUnusual,
    ];

    /// <summary>Every rule, in code order.</summary>
    public static IReadOnlyList<AtxRule> All { get; } =
    [
        new(Syntax, DiagnosticSeverity.Error, "Text the game cannot read",
            "The file is not valid TOML, so the game refuses to load the texture. The usual causes are a missing quote, a missing = sign, or a key written twice in one section."),
        new(NoFrames, DiagnosticSeverity.Error, "No frames",
            "The game will not load the texture. Add at least one [[frame]] section with a file = \"name.tga\" line."),
        new(FrameFileMissing, DiagnosticSeverity.Error, "Frame without an image name",
            "The game refuses to load the texture. Every [[frame]] needs a line like file = \"name.tga\"."),
        new(NestedAtx, DiagnosticSeverity.Error, "Frame or alpha mask that points at another .atx",
            "An animated texture cannot contain another one. Name an image file."),
        new(UnknownFormat, DiagnosticSeverity.Error, "Unknown pixel format",
            "The game refuses to load the texture. Use one of the formats the message lists, or remove the line to keep the frames' own format."),
        new(UnknownMaterial, DiagnosticSeverity.Error, "Unknown surface material",
            "The game refuses to load the texture. Use one of the materials the message lists."),
        new(BadStructure, null, "Section written in the wrong form",
            "Write the settings as one [header] section (and one section of each other kind that is used, such as [render] or [glow]) and each frame as its own [[frame]] section. A wrong settings section is ignored (a warning); a wrong frame list stops the texture from loading (an error)."),
        new(OwnName, DiagnosticSeverity.Error, "Frame or alpha mask with the texture's own name",
            "The game tells textures apart by their name without the extension, so it mixes the image up with the .atx itself. Give the image another name."),
        new(FrameImageNotFound, DiagnosticSeverity.Warning, "Frame image not found",
            "Put the image next to the .atx file or in a search folder. The game cannot load the texture until it finds every frame."),
        new(FrameMismatch, DiagnosticSeverity.Error, "Frame that does not match the first frame",
            "Every frame must have the same width, height, pixel format and mip count as frame 0. A warning when the difference is not certain."),
        new(MaskNotFound, DiagnosticSeverity.Warning, "Alpha mask not found",
            "Put the mask image next to the .atx file or in a search folder."),
        new(MaskMismatch, DiagnosticSeverity.Error, "Alpha mask that does not match the frames",
            "The mask must have the size and mip levels of frame 0. A warning when the difference is not certain."),
        new(MaskNotGreyscale, DiagnosticSeverity.Error, "Alpha mask that is not 8-bit",
            "The game refuses to load the texture. Export the mask as an 8-bit greyscale or paletted TGA or VBM."),
        new(CompressedTransform, DiagnosticSeverity.Error, "Format change or mask on frames the game cannot transform",
            "Remove the format or alpha_mask line, or export the frames as uncompressed images."),
        new(ImageUnreadable, DiagnosticSeverity.Warning, "Image that cannot be read",
            "Export the image again. Until it reads, it cannot be checked against the other frames."),
        new(DetailTextureNotFound, DiagnosticSeverity.Warning, "Detail texture not found",
            "Put the image next to the .atx file or in a search folder. The texture still loads without it, but shows no detail."),
        new(MapNotFound, DiagnosticSeverity.Warning, "Normal, glow, specular or height map not found",
            "Put the image next to the .atx file or in a search folder. The texture still loads without it, but does not show what the map adds."),
        new(MapIsAtx, DiagnosticSeverity.Warning, "Map with the name of an animated texture",
            "The game finds the .atx of that name before the image and cannot use it as a map, so the section does nothing. Give the image a name that no .atx has."),
        new(WrongType, DiagnosticSeverity.Warning, "Value of the wrong type",
            "The game ignores the line or reads it as something else. Write the value as the message says."),
        new(FrameTimeTooSmall, DiagnosticSeverity.Warning, "Frame time below 1 ms",
            "The game uses 1 ms. Set frame_time to 1 or more; 50 to 150 suits most animated textures."),
        new(AnimationModeOutOfRange, DiagnosticSeverity.Warning, "Unknown animation mode",
            "The game falls back to Static. Use 0 for Static, 1 for Ping-Pong, 2 for Loop, 3 for Play Once, or 4 for Random."),
        new(UnknownKey, DiagnosticSeverity.Warning, "Unknown setting",
            "The game ignores it. Correct the name, move the line to the section it belongs in, or remove it."),
        new(UnknownTopLevel, DiagnosticSeverity.Warning, "Setting or section outside the format",
            "The game ignores it. Remove it, or move the setting into the section it belongs in. Section names are in small letters."),
        new(PathSeparator, DiagnosticSeverity.Warning, "Image name with a folder",
            "The game's file system has no folders. Use only the file name."),
        new(NameTooLong, null, "Name too long",
            "The game refuses to load a texture that names a frame or alpha mask of more than 31 characters (an error), and keeps only the start of the .atx file's own name when that is longer, .atx included (a warning). Rename the file, and update the lines that use it."),
        new(UnsupportedExtension, DiagnosticSeverity.Warning, "Image type the game does not load",
            "Use one of the image types the message lists."),
        new(InitiallyOnWithStatic, DiagnosticSeverity.Info, "initially_on without an animation",
            "A Static texture never advances on its own; with random_start it holds the frame the game picks. Remove the line, or choose Loop, Ping-Pong, Play Once or Random."),
        new(SingleFrameAnimated, DiagnosticSeverity.Info, "Animation of a single frame",
            "Nothing will appear to move. Add frames, or set the animation mode to Static."),
        new(RedundantFrameTime, DiagnosticSeverity.Info, "Frame time that repeats the texture's",
            "Remove the line; the frame then follows the texture's frame time."),
        new(RedundantMaterial, DiagnosticSeverity.Info, "Material that repeats the texture's",
            "Remove the line; the frame then uses the texture's material."),
        new(MaskPromotesFormat, DiagnosticSeverity.Info, "Alpha mask that changes the format",
            "The format has no transparency, so the game uses one that has, which can take more memory. Nothing has to be done."),
        new(MaskWith1555, DiagnosticSeverity.Info, "Alpha mask reduced to on or off",
            "1555 has one bit of transparency. Use 4444 or 8888 for soft edges."),
        new(EmptyString, DiagnosticSeverity.Info, "Empty value",
            "It counts as not being set. Remove the line, or fill in a value."),
        new(RandomStartNoEffect, DiagnosticSeverity.Info, "Random start without an effect",
            "A Play Once texture always starts on its first frame, and a single frame leaves nothing to pick from. Remove the line."),
        new(RedundantDefault, DiagnosticSeverity.Info, "Setting at its default",
            "The game uses this value anyway. Remove the line to keep the file tidy."),
        new(NumberOutOfRange, DiagnosticSeverity.Warning, "Number outside its range",
            "The game uses the nearest value it allows. Write a number in the range the message gives."),
        new(UnusableNumber, DiagnosticSeverity.Warning, "Number the game cannot use",
            "The game ignores a value such as nan or inf and uses the default. Write an ordinary number, or remove the line."),
        new(UnknownOption, DiagnosticSeverity.Warning, "Unknown value for a setting",
            "The game uses the default instead. Use one of the values the message lists."),
        new(DetailTextureUnusable, DiagnosticSeverity.Warning, "Detail section the game leaves out",
            "The texture loads without the detail. Name an image file of 31 characters or fewer in the [detail] section, or write enabled = false."),
        new(MapUnusable, DiagnosticSeverity.Warning, "Map section the game leaves out",
            "The texture loads without what the section adds. Name an image file of 31 characters or fewer in it, or write enabled = false. A [specular] section may leave the texture line out, but not leave it empty."),
        new(InvalidColor, DiagnosticSeverity.Warning, "Value that is not a colour",
            "The game uses the default colour. Write six hexadecimal digits in quotes, such as \"FF8000\", with no # in front."),
        new(ImageSuperseded, DiagnosticSeverity.Warning, "Image that another file takes the place of",
            "The game looks for a .dds, .png, .jpg, .jpeg or .vbm of the same name before the file that is named, in that order. Name the file it finds, or remove or rename that file."),
        new(DetailTextureDark, DiagnosticSeverity.Warning, "Detail texture that is almost black",
            "The game does not use a detail texture with an average brightness below 1/64. Use a greyscale image around middle grey."),
        new(ClampWithScroll, DiagnosticSeverity.Info, "Scrolling texture that is clamped",
            "The texture slides off the face and leaves its stretched edge. Use repeat or mirror on the axis that scrolls."),
        new(AlphaTestWithoutAlpha, DiagnosticSeverity.Info, "Alpha test without transparency",
            "The frames are opaque everywhere, so there is nothing to cut out. Use images with an alpha channel, add an alpha_mask, or remove the line."),
        new(DetailScaleWithScroll, DiagnosticSeverity.Info, "Detail that jumps while the texture scrolls",
            "The detail follows the scroll smoothly only when its scale is a whole number."),
        new(PulseColorWithoutPulse, DiagnosticSeverity.Info, "Pulse colour without a pulse",
            "The glow is steady while pulse_speed is 0. Set pulse_speed, or remove the line."),
        new(HeightScaleDeep, DiagnosticSeverity.Info, "Deep height map",
            "Above a scale of about 0.1, layers can show when the surface is seen at an angle. Try a smaller scale."),
        new(SpecularStrong, DiagnosticSeverity.Info, "Strong highlights",
            "At a specular strength of 1 or more, highlights can wash out a bright texture. 0.3 to 0.7 is a good start. 1 is also what the game uses when no strength is written."),
        new(NormalMapUnusual, DiagnosticSeverity.Info, "Image that does not look like a normal map",
            "A normal map averages close to (128, 128, 255), a light blue. Another average points to an ordinary picture, or to a map with only two channels or in object space, which the game does not read."),
    ];
}
