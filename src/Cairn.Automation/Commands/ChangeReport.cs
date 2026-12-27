using System.Globalization;
using Cairn.Automation.Writing;

namespace Cairn.Automation.Commands;

/// <summary>What <c>write</c> and <c>fix</c> have in common: what they refuse alike, and how they report a change.</summary>
internal static class ChangeReport
{
    // how many of the new errors a refusal names; the JSON has all
    private const int MaxNamed = 5;

    /// <summary>Refuses to change a file inside a packfile, and says how it is done.</summary>
    /// <exception cref="AutomationException"><c>--entry</c> was given, or the path is a packfile or archive (exit code 2).</exception>
    public static void RefuseEntries(CommandContext context, string path)
    {
        const string Route = "Copy the entry out with extract, change the copy, and put it back with pack. Nothing was written.";
        string name = context.Arguments.Path("path")!;
        if (context.Arguments.Has("entry")) throw AutomationException.Usage($"{path} does not change a file inside a packfile. {Route}");
        if (File.Exists(name) && context.Handlers.ContainerFor(FileInput.FromDisk(name)) is not null)
            throw AutomationException.Usage($"'{Path.GetFileName(name)}' is a packfile or archive, and {path} works on single files. {Route}");
    }

    /// <summary>The result of a change.</summary>
    /// <param name="handler">The file's handler.</param>
    /// <param name="file">The file as it was opened.</param>
    /// <param name="written">What was written, or would be.</param>
    /// <param name="after">The new content.</param>
    /// <param name="before">The findings before.</param>
    /// <param name="found">The findings after.</param>
    /// <param name="notes">What <c>check</c> would note of the new content: what was not checked.</param>
    public static JsonObject Create(IFormatHandler handler, GuardedFile file, GuardedWrite written, FileInput after, IReadOnlyList<Finding> before, IReadOnlyList<Finding> found, IReadOnlyList<string> notes)
    {
        bool done = written.Changed && !file.DryRun;
        var json = new JsonObject
        {
            ["path"] = JsonOutput.Path(file.Path),
            ["format"] = handler.Id,
            ["changed"] = written.Changed,
            ["created"] = written.Changed && file.Original is null,
            ["dryRun"] = file.DryRun,
            // always the file on the disk, so that it can be given to the next --if-hash
            ["sha256"] = done ? written.Sha256 : file.Sha256,
        };
        if (done && file.Sha256 is not null) json["sha256Before"] = file.Sha256;
        json["bytes"] = written.Bytes;
        json["backup"] = written.Backup is null ? null : JsonOutput.Path(written.Backup);
        AddFindings(json, before, found);
        if (notes.Count > 0) json["notes"] = JsonOutput.Array(notes);
        if (handler is ITextHandler text) AddText(json, text, file, after, written.Changed);
        return json;
    }

    /// <summary>Adds the findings before and after, counted, and those that came and went.</summary>
    public static void AddFindings(JsonObject json, IReadOnlyList<Finding> before, IReadOnlyList<Finding> after)
    {
        var changes = FindingChanges.Between(before, after);
        json["before"] = Counts(before);
        json["after"] = Counts(after);
        json["added"] = new JsonArray([.. Finding.ForList(changes.Added).Select(f => f.ToJson())]);
        json["removed"] = new JsonArray([.. Finding.ForList(changes.Removed).Select(f => f.ToJson())]);
    }

    /// <summary>The first few findings in a sentence, for a message.</summary>
    public static string Named(IReadOnlyList<Finding> findings) =>
        string.Join(" ", findings.Take(MaxNamed).Select(f => $"{f.Code}{(f.Location?["line"] is { } line ? $" (line {line})" : string.Empty)}: {f.Message}"))
        + (findings.Count > MaxNamed ? string.Create(CultureInfo.InvariantCulture, $" And {findings.Count - MaxNamed} more.") : string.Empty);

    private static void AddText(JsonObject json, ITextHandler handler, GuardedFile file, FileInput after, bool changed)
    {
        var now = handler.ReadText(after);
        now.Describe(json);
        if (!changed) return;
        var was = file.Original is { } original ? handler.ReadText(original) : null;
        if (was is not null && was.Encoding != now.Encoding) json["encodingBefore"] = was.Encoding;
        if (!file.DryRun) return;

        var lines = LineEdits.Split(now.Text);
        IReadOnlyList<(string Text, string Ending)> old = was is null ? [] : LineEdits.Split(was.Text);
        int?[] match = LineDiff.Match([.. old.Select(l => l.Text)], [.. lines.Select(l => l.Text)]);
        // for each new line the old line that the next one kept is, or the end
        var next = new int[lines.Count];
        for (int i = lines.Count - 1, kept = old.Count; i >= 0; i--) next[i] = kept = match[i] ?? kept;
        var diff = new List<string>();
        int at = 0, endings = 0;
        void Gone(int until) { for (; at < until; at++) diff.Add(string.Create(CultureInfo.InvariantCulture, $"-{at + 1}: {old[at].Text}")); }
        for (int i = 0; i < lines.Count; i++)
        {
            if (match[i] is not { } same)
            {
                // what is replaced comes before what replaces it
                Gone(next[i]);
                diff.Add(string.Create(CultureInfo.InvariantCulture, $"+{i + 1}: {lines[i].Text}"));
                continue;
            }
            Gone(same);
            at = same + 1;
            if (old[same].Ending != lines[i].Ending) endings++;
        }
        Gone(old.Count);
        json["diff"] = JsonOutput.Array(diff);
        if (endings > 0) json["lineEndingsChanged"] = endings;
    }

    private static JsonObject Counts(IReadOnlyList<Finding> findings) => new()
    {
        ["error"] = findings.Count(f => f.Severity == Severity.Error),
        ["warning"] = findings.Count(f => f.Severity == Severity.Warning),
        ["info"] = findings.Count(f => f.Severity == Severity.Info),
    };

    /// <summary>The result as text.</summary>
    public static void WriteText(JsonObject json, TextWriter output)
    {
        bool dryRun = json["dryRun"]!.GetValue<bool>(), changed = json["changed"]!.GetValue<bool>();
        string path = TextOutput.Clean(json["path"]!.ToString());
        string bytes = $"({json["bytes"]} bytes)";
        output.WriteLine(!changed ? $"Nothing to change: {path} has this content already, and was not written."
            : dryRun ? $"Would {(json["created"]!.GetValue<bool>() ? "create" : "change")} {path} {bytes}; nothing was written (--dry-run)."
            : $"{(json["created"]!.GetValue<bool>() ? "Created" : "Changed")} {path} {bytes}.");
        if (json["backup"] is { } backup) output.WriteLine($"The original is in {TextOutput.Clean(backup.ToString())}");
        if (json["encodingBefore"] is { } encoding) output.WriteLine($"Encoding: {json["encoding"]}, before {encoding}.");
        // a code page is a guess about an animated texture, and the only encoding of most tables
        else if (json["format"]!.ToString() == "atx" && json["encoding"]?.ToString() is { } kept && !kept.StartsWith("UTF-8", StringComparison.Ordinal)) output.WriteLine($"Encoding: {kept}, as before.");
        foreach (var fix in json["applied"]?.AsArray() ?? []) output.WriteLine($"{(dryRun ? "Would fix" : "Fixed")} {TextOutput.Clean(fix!["id"]!.ToString())}: {TextOutput.Clean(fix["title"]!.ToString())}");
        foreach (var fix in json["notApplied"]?.AsArray() ?? []) output.WriteLine($"Not fixed {TextOutput.Clean(fix!["id"]!.ToString())}: {TextOutput.Clean(fix["reason"]!.ToString())}");
        foreach (var line in json["diff"]?.AsArray() ?? []) output.WriteLine(string.Join('\t', line!.ToString().Split('\t').Select(TextOutput.Clean)));
        if (json["lineEndingsChanged"] is { } endings) output.WriteLine($"Line endings changed on {endings} other lines.");
        foreach (var note in json["notes"]?.AsArray() ?? []) output.WriteLine($"Note: {TextOutput.Clean(note!.ToString())}");
        foreach (string list in (string[])["added", "removed"])
        {
            if (json[list] is not JsonArray { Count: > 0 } findings) continue;
            output.WriteLine(list == "added" ? "New findings:" : "Findings gone:");
            TextOutput.WriteFindings(findings, output);
        }
        output.WriteLine($"Findings before: {CountText(json["before"]!)}; after: {CountText(json["after"]!)}.");
        if (json["sha256"] is { } hash) output.WriteLine($"SHA-256 {hash}");
    }

    private static string CountText(JsonNode counts) => $"errors {counts["error"]}, warnings {counts["warning"]}, info {counts["info"]}";
}
