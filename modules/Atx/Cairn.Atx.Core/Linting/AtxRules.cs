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
    public const string FrameImageNotFound = "ATX010";
    public const string FrameMismatch = "ATX011";
    public const string MaskNotFound = "ATX012";
    public const string MaskMismatch = "ATX013";
    public const string MaskNotGreyscale = "ATX014";
    public const string CompressedTransform = "ATX015";
    public const string ImageUnreadable = "ATX016";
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

    /// <summary>Rules that need image files on disk, and therefore run asynchronously.</summary>
    public static IReadOnlyList<string> AssetRules { get; } =
    [
        FrameImageNotFound, FrameMismatch, MaskNotFound, MaskMismatch,
        MaskNotGreyscale, CompressedTransform, ImageUnreadable,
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
        new(NestedAtx, DiagnosticSeverity.Error, "Frame that points at another .atx",
            "An animated texture cannot contain another one. Point the frame at an image file."),
        new(UnknownFormat, DiagnosticSeverity.Error, "Unknown pixel format",
            "The game refuses to load the texture. Use one of the formats the message lists, or remove the line to keep the frames' own format."),
        new(UnknownMaterial, DiagnosticSeverity.Error, "Unknown surface material",
            "The game refuses to load the texture. Use one of the materials the message lists."),
        new(BadStructure, null, "Section written in the wrong form",
            "Write the settings as one [header] section and each frame as its own [[frame]] section. A wrong header is ignored (a warning); a wrong frame list stops the texture from loading (an error)."),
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
        new(WrongType, DiagnosticSeverity.Warning, "Value of the wrong type",
            "The game ignores the line or reads it as something else. Write the value as the message says."),
        new(FrameTimeTooSmall, DiagnosticSeverity.Warning, "Frame time below 1 ms",
            "The game uses 1 ms. Set frame_time to 1 or more; 50 to 150 suits most animated textures."),
        new(AnimationModeOutOfRange, DiagnosticSeverity.Warning, "Unknown animation mode",
            "The game falls back to Static. Use 0 for Static, 1 for Ping-Pong, 2 for Loop, or 3 for Play Once."),
        new(UnknownKey, DiagnosticSeverity.Warning, "Unknown setting",
            "The game ignores it. Correct the name or remove the line."),
        new(UnknownTopLevel, DiagnosticSeverity.Warning, "Setting or section outside the format",
            "The game ignores it. Remove it, or move the setting into [header]."),
        new(PathSeparator, DiagnosticSeverity.Warning, "Image name with a folder",
            "The game's file system has no folders. Use only the file name."),
        new(NameTooLong, DiagnosticSeverity.Warning, "Name too long",
            "The game keeps only the start of a longer name. Rename the file, and update the frames that use it."),
        new(UnsupportedExtension, DiagnosticSeverity.Warning, "Image type the game does not load",
            "Use one of the image types the message lists."),
        new(InitiallyOnWithStatic, DiagnosticSeverity.Info, "initially_on without an animation",
            "A Static texture never advances on its own. Remove the line, or choose Loop, Ping-Pong or Play Once."),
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
    ];
}
