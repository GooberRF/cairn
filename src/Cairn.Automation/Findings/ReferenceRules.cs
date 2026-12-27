using System.Text.RegularExpressions;

namespace Cairn.Automation.Findings;

/// <summary>A row of a rule table in <c>docs/REFERENCE.md</c>.</summary>
/// <param name="Code">The rule code.</param>
/// <param name="Meaning">The table's Meaning, Problem or Finding column.</param>
/// <param name="Severity">Its Kind column, or the "Errors", "Warnings" or "Notes" heading above the table; null when neither says.</param>
/// <param name="Help">Its "What to do" or "Quick fix" column, or null.</param>
public sealed record ReferenceRule(string Code, string Meaning, Severity? Severity, string? Help);

/// <summary>
/// The rule tables of <c>docs/REFERENCE.md</c>, which is built into the program: the only place that explains the rules
/// of the modules that keep no help text in code.
/// </summary>
public static partial class ReferenceRules
{
    private static readonly Lazy<IReadOnlyDictionary<string, ReferenceRule>> Rules = new(Load);

    /// <summary>The row for a rule code, or null when the document has none.</summary>
    public static ReferenceRule? Find(string code) => Rules.Value.GetValueOrDefault(code);

    /// <summary>The rules whose codes are these letters and a number, for those that have no title in code: the document's meaning is their title.</summary>
    public static IEnumerable<RuleInfo> WithPrefix(string letters) =>
        Rules.Value.Values.Where(r => r.Code.StartsWith(letters, StringComparison.Ordinal) && char.IsAsciiDigit(r.Code[letters.Length]))
            .OrderBy(r => r.Code, StringComparer.Ordinal).Select(r => new RuleInfo(r.Code, r.Meaning.TrimEnd('.'), r.Severity, r.Help));

    private static Dictionary<string, ReferenceRule> Load()
    {
        using var stream = typeof(ReferenceRules).Assembly.GetManifestResourceStream("Cairn.REFERENCE.md");
        if (stream is null) return [];
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    /// <summary>Reads every table whose first column is headed "Code".</summary>
    internal static Dictionary<string, ReferenceRule> Parse(string markdown)
    {
        var rules = new Dictionary<string, ReferenceRule>(StringComparer.OrdinalIgnoreCase);
        string[]? columns = null;
        Severity? heading = null;
        foreach (string line in markdown.Split('\n').Select(l => l.Trim()))
        {
            if (!line.StartsWith('|'))
            {
                columns = null;
                if (line.StartsWith("**Errors", StringComparison.Ordinal)) heading = Severity.Error;
                else if (line.StartsWith("**Warnings", StringComparison.Ordinal)) heading = Severity.Warning;
                else if (line.StartsWith("**Notes", StringComparison.Ordinal)) heading = Severity.Info;
                else if (line.Length > 0) heading = null;
                continue;
            }
            string[] cells = [.. line.Trim('|').Split('|').Select(c => c.Trim())];
            if (columns is null)
            {
                columns = cells;
                continue;
            }
            if (columns[0] != "Code" || cells.Length != columns.Length || cells[0].StartsWith("---", StringComparison.Ordinal)) continue;
            string? Cell(params string[] names)
            {
                int at = Array.FindIndex(columns, c => names.Contains(c));
                return at < 0 || cells[at].Length == 0 ? null : cells[at].Replace("**", string.Empty, StringComparison.Ordinal);
            }
            if (Cell("Meaning", "Problem", "Finding") is not { } meaning) continue;
            var severity = Cell("Kind") is { } kind && KindWord().Match(kind) is { Success: true } word ? Severities.Parse(word.Value) : heading;
            foreach (string code in Codes(cells[0])) rules.TryAdd(code, new ReferenceRule(code, meaning, severity, Cell("What to do", "Quick fix")));
        }
        return rules;
    }

    /// <summary>The codes of a cell: one, several ("VF030,VF031") or a range ("VF001–VF006").</summary>
    private static IEnumerable<string> Codes(string cell)
    {
        foreach (string part in cell.Replace("`", string.Empty, StringComparison.Ordinal).Split(',', StringSplitOptions.TrimEntries))
        {
            var ends = CodeWord().Matches(part);
            if (ends.Count == 0) continue;
            string prefix = ends[0].Groups[1].Value, digits = ends[0].Groups[2].Value;
            int first = int.Parse(digits, System.Globalization.CultureInfo.InvariantCulture);
            int last = ends.Count == 2 && ends[1].Groups[1].Value == prefix ? int.Parse(ends[1].Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture) : first;
            for (int n = first; n <= last; n++) yield return prefix + n.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(digits.Length, '0');
        }
    }

    [GeneratedRegex("^(Error|Warning|Info|Information|Note)$", RegexOptions.IgnoreCase)]
    private static partial Regex KindWord();

    [GeneratedRegex(@"\b([A-Z][A-Z0-9]*?)(\d{3})\b")]
    private static partial Regex CodeWord();
}
