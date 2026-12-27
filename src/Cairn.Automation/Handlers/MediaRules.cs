using Cairn.Formats;
using Cairn.Formats.Imaging;
#if CAIRN_MODULE_VPP
using Cairn.Vpp.Facts;
using Cairn.Vpp.Model;
using Cairn.Vpp.Validation;
#endif

namespace Cairn.Automation.Handlers;

/// <summary>
/// What Cairn says about an image, sound, bitmap or font whatever its module finds in it: the packfile module's rules
/// for the name and type of one entry, and its warning for content of another type than the name says.
/// </summary>
internal static class MediaRules
{
    /// <summary>The content is of another type than the name says (the packfile module's warning, which has no code there).</summary>
    public const string WrongType = "MED001";

    /// <summary>The file was read, but part of it could not be checked.</summary>
    public const string NotChecked = "MED002";

#if CAIRN_MODULE_VPP
    // those of the packfile rules that can apply to one media file on its own
    private static readonly string[] s_entryRules = ["VPP002", "VPP003", "VPP009", "VPP014", "VPP017", "VPP020", "VPP023", "VPP027"];
#endif

    /// <summary>The rules behind <see cref="ForFile"/> and <see cref="Unchecked"/>.</summary>
    public static IReadOnlyList<RuleInfo> All { get; } =
    [
#if CAIRN_MODULE_VPP
        new(WrongType, "The content is not of the type the name says", Severity.Warning, "Give the file the extension of its content, or convert it."),
#endif
        new(NotChecked, "Part of the file was not checked", Severity.Info, "The message gives the reason. It is a limit of Cairn, not a fault of the file."),
#if CAIRN_MODULE_VPP
        .. RuleInfo.FromTitles(VppValidator.Rules.Where(r => s_entryRules.Contains(r.Key))),
#endif
    ];

    /// <summary>What the name, the size and the first bytes give away.</summary>
    public static IReadOnlyList<Finding> ForFile(FileInput file)
    {
#if CAIRN_MODULE_VPP
        var findings = new List<Finding>();
        // an entry has had these from the check of its packfile, or is in an archive they do not apply to
        if (file.Container is null)
        {
            var package = new VppPackage(null, [new VppItem(file.Name, new MemorySource(file.ReadAll()), VppItemState.Added)]);
            findings.AddRange(VppValidator.Validate(package).Where(p => p.EntryName is not null)
                .Select(p => new Finding(p.Code, Severities.From(p.Severity), p.Message) { Help = ReferenceRules.Find(p.Code)?.Help }));
        }
        if (VppFacts.MismatchWarning(file.Name, file.Head(64), (file.Container as VppContainer)?.Package.Rf2 is not null) is { } mismatch)
            findings.Add(new Finding(WrongType, Severity.Warning, mismatch));
        return findings;
#else
        return [];
#endif
    }

    /// <summary>A file its module cannot read, as the <c>check</c> command reports one, for a handler that has more to say about it.</summary>
    public static Finding Unreadable(string message) =>
        new(CommonRules.Unreadable, Severity.Error, message) { Help = CommonRules.All.First(r => r.Code == CommonRules.Unreadable).Help };

    /// <summary>What <paramref name="decode"/> makes; an image that cannot be decoded is a damaged file, as for every other format.</summary>
    /// <exception cref="AssetFormatException">It cannot be decoded.</exception>
    public static T Decoded<T>(Func<T> decode)
    {
        try { return decode(); }
        catch (ImageDecodeException ex) { throw new AssetFormatException(ex.Message, ex); }
    }

    /// <summary>A sound file part of which Cairn cannot check.</summary>
    public static Finding Unchecked(string message) => new(NotChecked, Severity.Info, message);

    /// <summary>Rules whose module keeps no titles in code: those the documentation gives them.</summary>
    public static IEnumerable<RuleInfo> Documented(params string[] codes) =>
        codes.Select(c => ReferenceRules.Find(c) is { } r ? new RuleInfo(c, r.Meaning, r.Severity, r.Help) : new RuleInfo(c, c));

    /// <summary>Whether a texture's size matters to the game: not in an N-Gage archive.</summary>
    public static string? TextureSizeWarning(FileInput file, ImageInfo info)
    {
#if CAIRN_MODULE_VPP
        if ((file.Container as VppContainer)?.Package.Cfl is not null) return null;
#endif
        return TextureRules.SizeWarning(file.Extension, info.Width, info.Height);
    }
}
