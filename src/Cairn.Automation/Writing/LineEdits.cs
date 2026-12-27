using System.Text;

namespace Cairn.Automation.Writing;

/// <summary>A line of a new text and the line of the old one it is, counted from 0; null for a line that is new.</summary>
internal readonly record struct NewLine(string Text, int? Old = null);

/// <summary>
/// New text for a file by lines, numbered as <c>read</c> numbers them. The lines that stay keep their own line ending, so a
/// file whose endings are mixed is changed only where it was meant to be; new lines get the file's usual one.
/// </summary>
internal static class LineEdits
{
    /// <summary>How <c>--edits</c> is written, for messages.</summary>
    public const string Shape = "{\"start\": 12, \"count\": 2, \"lines\": [\"new line\"]}";

    /// <summary>The lines of a text and what ends each: CRLF, LF or CR, and nothing for the last.</summary>
    public static IReadOnlyList<(string Text, string Ending)> Split(string text)
    {
        var lines = new List<(string, string)>();
        int start = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] is not ('\r' or '\n')) continue;
            int length = text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n' ? 2 : 1;
            lines.Add((text[start..i], text.Substring(i, length)));
            i += length - 1;
            start = i + 1;
        }
        lines.Add((text[start..], string.Empty));
        return lines;
    }

    /// <summary>Joins new lines to a text.</summary>
    /// <param name="old">The old text's lines.</param>
    /// <param name="lines">The new text's lines.</param>
    /// <param name="newLine">What ends a new line.</param>
    public static string Join(IReadOnlyList<(string Text, string Ending)> old, IReadOnlyList<NewLine> lines, string newLine)
    {
        var text = new StringBuilder();
        for (int i = 0; i < lines.Count; i++)
        {
            text.Append(lines[i].Text);
            if (i == lines.Count - 1) break;
            text.Append(lines[i].Old is { } from && old[from].Ending.Length > 0 ? old[from].Ending : newLine);
        }
        return text.ToString();
    }

    /// <summary>The lines of a whole new text, with those found again in the old one. How the text's own lines end does not matter.</summary>
    public static IReadOnlyList<NewLine> Whole(IReadOnlyList<(string Text, string Ending)> old, string text)
    {
        string[] lines = [.. Split(text).Select(l => l.Text)];
        var kept = LineDiff.Match([.. old.Select(l => l.Text)], lines);
        return [.. lines.Select((l, i) => new NewLine(l, kept[i]))];
    }

    /// <summary>The lines after <c>--edits</c>.</summary>
    /// <param name="old">The lines before; every number in the edits is one of these.</param>
    /// <param name="json">The edits.</param>
    /// <exception cref="AutomationException">The edits are not of the right shape, overlap, or name lines there are not (exit code 2).</exception>
    public static IReadOnlyList<NewLine> Apply(IReadOnlyList<(string Text, string Ending)> old, JsonNode? json)
    {
        if (json is not JsonArray { Count: > 0 } array) throw Wrong($"must be a JSON array with at least one edit, such as [{Shape}]");
        var edits = array.Select((e, i) => ReadWhole(e, i + 1, old.Count)).OrderBy(e => e.Start).ThenBy(e => e.Count).ToList();
        var lines = new List<NewLine>();
        int at = 1;
        for (int i = 0; i < edits.Count; i++)
        {
            var edit = edits[i];
            if (edit.Start < at || (i > 0 && edit.Count == 0 && edits[i - 1] is { Count: 0 } other && other.Start == edit.Start))
                throw Wrong($"has two edits that overlap at line {edit.Start}. Put them into one");
            for (; at < edit.Start; at++) lines.Add(new NewLine(old[at - 1].Text, at - 1));
            lines.AddRange(edit.Lines.Select(l => new NewLine(l)));
            at += edit.Count;
        }
        for (; at <= old.Count; at++) lines.Add(new NewLine(old[at - 1].Text, at - 1));
        return lines;
    }

    // these two faults of the JSON only show when an object or a text is first read
    private static (int Start, int Count, IReadOnlyList<string> Lines) ReadWhole(JsonNode? json, int number, int total)
    {
        try { return Read(json, number, total); }
        catch (ArgumentException) { throw Wrong($"has an edit that gives a name twice (item {number})"); }
        catch (InvalidOperationException) { throw Wrong($"has an edit with half of a character written as two \\u codes (item {number})"); }
    }

    private static (int Start, int Count, IReadOnlyList<string> Lines) Read(JsonNode? json, int number, int total)
    {
        if (json is not JsonObject edit) throw Wrong($"holds something that is not an edit (item {number}). An edit is {Shape}");
        if (edit.FirstOrDefault(p => p.Key is not ("start" or "count" or "lines")).Key is { } unknown) throw Wrong($"has an edit with '{unknown}' (item {number}), which is not one of start, count and lines");
        int Whole(string name) => edit[name] is JsonValue value && value.TryGetValue(out int n) && n >= 0 ? n : throw Wrong($"has an edit without a whole number as \"{name}\" (item {number}). An edit is {Shape}");
        int start = Whole("start"), count = Whole("count");
        // one past the last line is where lines are added at the end
        if (start < 1 || start > total + 1 || count > total - start + 1)
            throw Wrong($"names lines the file does not have (item {number}: {count} from line {start}). It has {total}");
        var lines = new List<string>();
        if (edit["lines"] is { } given)
        {
            if (given is not JsonArray list) throw Wrong($"has an edit whose \"lines\" is not an array (item {number}). An edit is {Shape}");
            foreach (var line in list)
            {
                if (line is not JsonValue value || !value.TryGetValue(out string? text)) throw Wrong($"has a line that is not text (item {number})");
                if (text.AsSpan().ContainsAny('\r', '\n')) throw Wrong($"has a line with a line break in it (item {number}). Give each line as an item of its own");
                lines.Add(text);
            }
        }
        if (count == 0 && lines.Count == 0) throw Wrong($"has an edit that changes nothing (item {number}: \"count\" is 0 and there are no \"lines\")");
        return (start, count, lines);
    }

    private static AutomationException Wrong(string what) => AutomationException.Usage($"--edits {what}. Nothing was written.");
}
