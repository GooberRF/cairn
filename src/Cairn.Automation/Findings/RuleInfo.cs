namespace Cairn.Automation.Findings;

/// <summary>One rule that <c>check</c> can report, for the <c>rules</c> command.</summary>
/// <param name="Code">The rule's stable code.</param>
/// <param name="Title">What it is about.</param>
/// <param name="Severity">Its usual severity; null when it is not recorded (some rules depend on the case).</param>
/// <param name="Help">More about it and what to do, or null.</param>
public sealed record RuleInfo(string Code, string Title, Severity? Severity = null, string? Help = null)
{
    /// <summary>
    /// The rules of a module that keeps only codes and titles in code, with the severity and help
    /// <c>docs/REFERENCE.md</c> gives them.
    /// </summary>
    public static IEnumerable<RuleInfo> FromTitles(IEnumerable<KeyValuePair<string, string>> titles) =>
        titles.Select(t => ReferenceRules.Find(t.Key) is { } r
            ? new RuleInfo(t.Key, t.Value, r.Severity, r.Help is null ? r.Meaning : $"{r.Meaning} {r.Help}")
            : new RuleInfo(t.Key, t.Value));
}

/// <summary>The rules of the program itself: a file that cannot be checked at all, and what convert and extract report.</summary>
public static class CommonRules
{
    /// <summary>The content is damaged or is not what the name says.</summary>
    public const string Unreadable = "CLI001";

    /// <summary>The file could not be opened or read from the disk.</summary>
    public const string NotOpened = "CLI002";

    /// <summary>The check itself failed.</summary>
    public const string CheckFailed = "CLI003";

    /// <summary>What a conversion says that has no code of its own: see <see cref="ConversionNotes"/>.</summary>
    public const string ConversionNote = "CLI010";

    /// <summary>A conversion made something differently from the source.</summary>
    public const string ConversionChanged = "CLI011";

    /// <summary>A conversion left a part of the source out.</summary>
    public const string ConversionLeftOut = "CLI012";

    /// <summary>The reason a conversion made nothing.</summary>
    public const string ConversionBlocked = "CLI013";

    /// <summary><c>extract</c> refused an entry for its name.</summary>
    public const string UnsafeName = "CLI020";

    /// <summary>Several entries have the name of the one <c>extract</c> wrote or <c>convert</c> converted.</summary>
    public const string RepeatedName = "CLI021";

    /// <summary><c>extract</c> could not read an entry.</summary>
    public const string EntryNotRead = "CLI022";

    public static IReadOnlyList<RuleInfo> All { get; } =
    [
        new(Unreadable, "The file cannot be read as its format", Severity.Error, "The file is damaged, cut short, or not what its name says. The message gives the reader's reason."),
        new(NotOpened, "The file could not be opened", Severity.Error, "It is missing, in use, or may not be read. The message gives the reason."),
        new(CheckFailed, "The check failed", Severity.Error, "This is a defect in Cairn, not in the file: please report it with the file."),
        new(ConversionNote, "A note about a conversion", Severity.Info, "Nothing is wrong: the message says how the result was made."),
        new(ConversionChanged, "A conversion changed something", Severity.Warning, "The result differs from the source as the message says. Another option or target may keep it."),
        new(ConversionLeftOut, "A conversion left something out", Severity.Warning, "The message says what is not in the result, and why."),
        new(ConversionBlocked, "A conversion could not be done", Severity.Error, "Nothing was made of the file. The message gives the reason; another option or target may do."),
        new(UnsafeName, "An entry was not extracted because of its name", Severity.Error, "A packfile can hold names that are paths or that Windows cannot store. Rename the entry in the packfile first."),
        new(RepeatedName, "Several entries have one name", Severity.Warning, "Only the copy that is used was extracted or converted."),
        new(EntryNotRead, "An entry could not be read", Severity.Error, "The packfile is damaged, or a file it lists is missing. The message gives the reason."),
    ];
}
