using Cairn.Automation.Writing;

namespace Cairn.Automation.Commands;

/// <summary><c>fix</c>: the repairs of <c>check</c> that need no person.</summary>
public sealed class FixCommand : ICommand
{
    public string Name => "fix";

    public CommandResult Run(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var arguments = context.Arguments;
        ChangeReport.RefuseEntries(context, Name);
        if (arguments.Has("fix") == arguments.Has("codes")) throw AutomationException.Usage("Choose the repairs with --fix or with --codes, one of the two. Nothing was written.");

        var file = WriteGuard.For(context).Open(arguments.Path("path")!);
        if (file.Original is not { } original) throw AutomationException.File($"'{JsonOutput.Path(file.Path)}' does not exist.");
        var handler = context.Handlers.For(original);
        if (handler?.Capabilities.HasFlag(FormatCapabilities.Fix) != true) throw AutomationException.Failed($"cairn-cli has no repairs for '{original.Name}'.");
        CheckCommand.RequireKnown(context, arguments.All("codes"));

        var result = Repairs.Apply(handler, original, [.. arguments.All("fix").Select(id => OfFile(id, file.Path))], arguments.All("codes"), context.Session);
        var written = file.Save(result.File.ReadAll());
        IReadOnlyList<string> notes = [.. written.Changed && handler.RewriteNote(original) is { } note ? (string[])[note] : [], .. handler.CheckNotes(result.File, result.After, context.Session)];
        var json = ChangeReport.Create(handler, file, written, result.File, result.Before, result.After, notes);
        json["applied"] = new JsonArray([.. result.Applied.Select(r => new JsonObject { ["id"] = r.Id, ["title"] = r.Title })]);
        json["notApplied"] = new JsonArray([.. result.NotApplied.Select(r => new JsonObject { ["id"] = r.Id, ["reason"] = r.Reason })]);
        // findings were asked for and none could be repaired; a rule that finds nothing is no failure
        int exit = result.Applied.Count == 0 && result.NotApplied.Count > 0 ? ExitCodes.Failed : ExitCodes.Success;
        return new CommandResult(json, WriteText, exit);
    }

    /// <summary>
    /// The id as a check of the file alone gives it: a check of a folder puts the path below that folder before the name.
    /// One with another file's path stays as it is, so nothing is found for it.
    /// </summary>
    private static string OfFile(string id, string path)
    {
        int at = id.IndexOf('@', StringComparison.Ordinal) + 1;
        string name = Path.GetFileName(path), full = JsonOutput.Path(path);
        int start = at == 0 ? -1 : id.IndexOf("/" + name, at, StringComparison.OrdinalIgnoreCase) + 1;
        if (start <= at) return id;
        int end = start + name.Length;
        bool whole = end == id.Length || id[end] is ':' or '#' or '/';
        return whole && full.EndsWith("/" + id[at..end], StringComparison.OrdinalIgnoreCase) ? id[..at] + id[start..] : id;
    }

    private static void WriteText(JsonObject json, TextWriter output)
    {
        if (json["applied"]!.AsArray().Count > 0 || json["changed"]!.GetValue<bool>())
        {
            ChangeReport.WriteText(json, output);
            return;
        }
        foreach (var fix in json["notApplied"]!.AsArray()) output.WriteLine($"Not fixed {TextOutput.Clean(fix!["id"]!.ToString())}: {TextOutput.Clean(fix["reason"]!.ToString())}");
        output.WriteLine("Nothing was repaired, and the file was not written.");
        foreach (var note in json["notes"]?.AsArray() ?? []) output.WriteLine($"Note: {TextOutput.Clean(note!.ToString())}");
        output.WriteLine($"SHA-256 {json["sha256"]}");
    }
}
