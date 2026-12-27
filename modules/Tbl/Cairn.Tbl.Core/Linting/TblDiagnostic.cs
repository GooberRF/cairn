using Cairn.Tbl.Index;
using Cairn.Tbl.Text;

namespace Cairn.Tbl.Linting;

/// <summary>How serious a diagnostic is.</summary>
public enum TblSeverity
{
    Error,
    Warning,
    Information,
}

/// <summary>A one-click repair: text edits on the document.</summary>
public sealed record TblQuickFix(string Title, ImmutableArray<TextEdit> Edits);

/// <summary>One problem found in a table.</summary>
/// <param name="Code">Stable code, <c>TBL001</c>... (see <see cref="TblRules"/>).</param>
/// <param name="Severity">Error, warning or information.</param>
/// <param name="Message">One plain sentence saying what is wrong.</param>
/// <param name="Help">What to do about it, or null.</param>
/// <param name="Span">Where (never past the end of the text).</param>
/// <param name="QuickFixes">Repairs offered (may be empty).</param>
public sealed record TblDiagnostic(string Code, TblSeverity Severity, string Message, string? Help, TextSpan Span, ImmutableArray<TblQuickFix> QuickFixes)
{
    public override string ToString() => $"{Code} {Severity} {Span}: {Message}";
}

/// <summary>The repairs offered for a diagnostic, including the one that is no text edit.</summary>
public static class TblQuickFixes
{
    /// <summary>Title of the byte-order-mark repair: it has no edits, the file is saved in another encoding.</summary>
    public const string SaveWithoutBomTitle = "Save without byte-order mark";

    /// <summary>The repairs for <paramref name="diagnostic"/>.</summary>
    public static IReadOnlyList<TblQuickFix> For(TblDiagnostic diagnostic)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        return diagnostic.Code == TblRules.ByteOrderMark.Code && diagnostic.QuickFixes.IsEmpty
            ? [new TblQuickFix(SaveWithoutBomTitle, [])]
            : diagnostic.QuickFixes;
    }

    /// <summary>True for the byte-order-mark repair, which changes the encoding (<see cref="WithoutByteOrderMark"/>) and not the text.</summary>
    public static bool ChangesEncoding(TblDiagnostic diagnostic, TblQuickFix fix)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        ArgumentNullException.ThrowIfNull(fix);
        return fix.Edits.IsEmpty && diagnostic.Code == TblRules.ByteOrderMark.Code;
    }

    /// <summary>The encoding that saves the same text without its mark. A mark over 8-bit bytes keeps them 8-bit: only the mark goes.</summary>
    public static TblFileEncoding WithoutByteOrderMark(TblFileEncoding encoding) =>
        encoding == TblFileEncoding.Latin1Bom ? TblFileEncoding.Latin1 : TblFileEncoding.Utf8;

    /// <summary>What a repair makes of a table.</summary>
    /// <param name="text">The text <paramref name="diagnostic"/> was found in.</param>
    /// <param name="encoding">Its encoding.</param>
    /// <param name="diagnostic">The problem.</param>
    /// <param name="fix">One of its repairs (<see cref="For"/>).</param>
    public static (string Text, TblFileEncoding Encoding) Apply(string text, TblFileEncoding encoding, TblDiagnostic diagnostic, TblQuickFix fix) =>
        ChangesEncoding(diagnostic, fix) ? (text, WithoutByteOrderMark(encoding)) : (TextEdit.ApplyAll(text, fix.Edits), encoding);
}

/// <summary>A linter rule: code, default severity, a title for help and settings, and what to do about it.</summary>
public sealed record TblRule(string Code, TblSeverity Severity, string Title, string? Help = null);

/// <summary>Every rule the linter applies.</summary>
public static class TblRules
{
    public static readonly TblRule UnterminatedString = new("TBL001", TblSeverity.Error, "String without a closing quote", "Add a \" at the end of the string.");
    public static readonly TblRule UnterminatedComment = new("TBL002", TblSeverity.Error, "Block comment without */", "The rest of the file is commented out. Add */ where the comment should end.");
    public static readonly TblRule UnclosedBracket = new("TBL003", TblSeverity.Error, "Bracket not closed", "Add the matching closing bracket. Also reported for brackets nested deeper than any table needs.");
    public static readonly TblRule StrayCloser = new("TBL004", TblSeverity.Error, "Closing bracket with nothing to close", "Remove it or add the opening bracket.");
    public static readonly TblRule MissingEnd = new("TBL005", TblSeverity.Error, "Section without #End", "The game stops reading the table at the end of the section. Add #End after its last entry.");
    public static readonly TblRule StrayEnd = new("TBL006", TblSeverity.Warning, "#End outside a section", "Remove it, or add the section header it was meant to close.");
    public static readonly TblRule MarkerWithoutColon = new("TBL007", TblSeverity.Warning, "Field name without its colon", "Field names end with ':', for example $Name:.");
    public static readonly TblRule StrayText = new("TBL008", TblSeverity.Error, "Text outside any field", "Put it after a field name, or turn it into a comment with //. Unusual Unicode spaces count as text to the game: replace them with ordinary spaces.");
    public static readonly TblRule CommentWithoutCr = new("TBL009", TblSeverity.Error, "// comment ended by a line break without CR", "The game ends a // comment only at a CR, so the lines after it are commented out too. Use CRLF line endings.");
    public static readonly TblRule ByteOrderMark = new("TBL010", TblSeverity.Error, "UTF-8 byte-order mark", "The game stops with an error at the mark. Save the file without it (ANSI or plain UTF-8).");
    public static readonly TblRule UnknownSection = new("TBL101", TblSeverity.Error, "Unknown section", "The game stops with an error at a section header it does not expect. Correct the name or remove the section.");
    public static readonly TblRule MissingSection = new("TBL102", TblSeverity.Error, "Required section missing", "The game expects it. Add the section.");
    public static readonly TblRule UnknownField = new("TBL103", TblSeverity.Error, "Unknown field", "The game stops with an error when it meets a field it does not expect at this point. Correct the name or remove the field.");
    public static readonly TblRule FieldOrder = new("TBL104", TblSeverity.Error, "Field out of the order the game reads", "The game reads fields in a fixed order and stops with an error at a field it no longer expects. Move the field to its place.");
    public static readonly TblRule WrongType = new("TBL105", TblSeverity.Error, "Value of the wrong type", "Write the kind of value the field takes; the message names it.");
    public static readonly TblRule OutOfRange = new("TBL106", TblSeverity.Warning, "Value out of range", "Use a value within the range the message gives.");
    public static readonly TblRule NotAllowed = new("TBL107", TblSeverity.Warning, "Value not accepted", "Use one of the values the field accepts.");
    public static readonly TblRule MissingField = new("TBL108", TblSeverity.Error, "Required field missing", "Add the field at its place in the entry.");
    public static readonly TblRule DuplicateEntry = new("TBL109", TblSeverity.Information, "Duplicate entry name", "When two entries share a name, only one of them is used. Rename or remove one.");
    public static readonly TblRule TooManyEntries = new("TBL112", TblSeverity.Information, "More entries than the game keeps", "The entries or rows after the limit are ignored.");
    public static readonly TblRule TrailingText = new("TBL113", TblSeverity.Information, "Characters after a value that the game skips", "The game ignores them; remove them to keep the file tidy.");
    public static readonly TblRule TooLong = new("TBL115", TblSeverity.Error, "Text too long", "The game stops with an error or cuts the text. Shorten it.");
    public static readonly TblRule TooMany = new("TBL116", TblSeverity.Error, "Too many list items", "Extra items overwrite other memory in the game. Remove them.");
    public static readonly TblRule WrongCount = new("TBL114", TblSeverity.Error, "Repeat count does not match", "The game reads exactly as many lines as the count says. Make the two agree.");
    public static readonly TblRule RepeatedField = new("TBL110", TblSeverity.Error, "Field repeated", "The game reads it once and stops with an error at the second one. Remove the extra one.");
    public static readonly TblRule MissingValue = new("TBL111", TblSeverity.Error, "Field without a value", "Write a value after the field name.");
    public static readonly TblRule FileNotFound = new("TBL201", TblSeverity.Warning, "File not found", "Check the spelling, or add the file to a search folder or packfile. Information when the stock table names the missing file too.");
    public static readonly TblRule NameNotDefined = new("TBL202", TblSeverity.Warning, "Name not defined", "Names must match an entry of the table that defines them. Information when the stock table names the missing entry too.");
    public static readonly TblRule ConditionalField = new("TBL117", TblSeverity.Error, "Field the game does not read here (its condition is false)", "The game stops with an error at it. Remove the field, or change the value it depends on.");
    public static readonly TblRule SkippedField = new("TBL118", TblSeverity.Warning, "Field the game skips here (its condition is false)", "The game skips it and the rest of the entry. Remove the field, or change the value it depends on.");
    public static readonly TblRule RowShape = new("TBL119", TblSeverity.Error, "Row with the wrong number of values", "The game reads the values one after another, so a missing or extra value shifts every row after it. Give each row the number of values the message states.");
    public static readonly TblRule AlpineValue = new("TBL120", TblSeverity.Warning, "Option value Alpine Faction cannot read as written", "Alpine Faction ignores it. Write the name and the value exactly as the option expects.");

    public static IReadOnlyList<TblRule> All { get; } =
    [
        UnterminatedString, UnterminatedComment, UnclosedBracket, StrayCloser, MissingEnd, StrayEnd, MarkerWithoutColon, StrayText, CommentWithoutCr,
        UnknownSection, MissingSection, UnknownField, FieldOrder, WrongType, OutOfRange, NotAllowed, MissingField, DuplicateEntry,
        RepeatedField, MissingValue, TooManyEntries, TrailingText, WrongCount, TooLong, TooMany, ConditionalField, SkippedField, RowShape, AlpineValue,
        ByteOrderMark, FileNotFound, NameNotDefined,
    ];
}

/// <summary>What the linter may consult besides the document.</summary>
public sealed record TblLintContext
{
    /// <summary>Syntax and schema rules only.</summary>
    public static TblLintContext Default { get; } = new();

    /// <summary>
    /// True when a referenced file name exists (game data, search folders, alongside the table). Called with
    /// each disk name the engine could mean (<c>.v3d</c> is tried as <c>.v3m</c> and <c>.v3c</c>). Null skips
    /// the file rule.
    /// </summary>
    public Func<string, bool>? FileExists { get; init; }

    /// <summary>The cross-table index for "name not defined"; null skips the rule.</summary>
    public TblIndex? Index { get; init; }

    /// <summary>How the file is encoded on disk, when known: a UTF-8 byte-order mark is reported.</summary>
    public Text.TblFileEncoding? Encoding { get; init; }

    /// <summary>The line ending inserted by quick fixes (default: the document's own).</summary>
    public string? NewLine { get; init; }

    /// <summary>
    /// References the stock table of the same name also leaves unresolved (from <see cref="TblLinter.UnresolvedNames"/>
    /// on the stock text): the game evidently tolerates them, so they are reported as information, not warnings.
    /// </summary>
    public IReadOnlySet<string>? StockMissing { get; init; }

    /// <summary>A context whose file rule goes through <paramref name="resolver"/>.</summary>
    public static TblLintContext ForResolver(Cairn.Assets.AssetResolver resolver, TblIndex? index = null)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        return new TblLintContext { FileExists = name => resolver.Resolve(name) is not null, Index = index };
    }

    /// <summary>
    /// The context a table is linted with: the file and name rules are skipped while there is nothing to look in, as
    /// they would report every reference.
    /// </summary>
    /// <param name="resolver">The asset lookup as the table sees it.</param>
    /// <param name="index">The cross-table index; one without sources skips the name rule.</param>
    /// <param name="hasSources">Whether the lookup has anywhere to look (a game folder, search folders, the table's packfile).</param>
    /// <param name="encoding">How the file is encoded on disk.</param>
    /// <param name="lineEnding">The line ending quick fixes insert.</param>
    public static TblLintContext ForTable(Cairn.Assets.AssetResolver resolver, TblIndex index, bool hasSources, Text.TblFileEncoding encoding, LineEndingKind lineEnding)
    {
        ArgumentNullException.ThrowIfNull(index);
        bool indexed = index.Sources.Count > 0;
        return new TblLintContext
        {
            FileExists = indexed || hasSources ? ForResolver(resolver).FileExists : null,
            Index = indexed ? index : null,
            Encoding = encoding,
            NewLine = LineEndings.ToText(lineEnding),
        };
    }
}
