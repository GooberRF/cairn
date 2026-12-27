namespace Cairn.Automation.Commands;

/// <summary><c>read</c>: the text of a table or an animated texture, by line.</summary>
public sealed class ReadCommand : ICommand
{
    public string Name => "read";

    public CommandResult Run(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var file = InputFiles.Open(context);
        if (context.Handlers.For(file) is not ITextHandler handler)
            throw AutomationException.Failed($"'{file.Name}' is not a table (.tbl) or an animated texture (.atx), so there is no text to read. Use inspect to see what it is.");
        var text = handler.ReadText(file);
        int total = text.Lines.Count;
        int start = context.Arguments.Number("start")!.Value;
        if (start > total) throw AutomationException.Usage(FormattableString.Invariant($"'{file.Name}' has {total} lines, so there is no line {start}."));
        int count = Math.Min(context.Arguments.Number("count") ?? total, total - start + 1);

        var json = new JsonObject { ["path"] = JsonOutput.Path(file.DiskPath ?? file.ArchivePath!) };
        if (file.Container is not null) json["entry"] = file.Name;
        json["format"] = handler.Id;
        json["sha256"] = file.Sha256();
        text.Describe(json);
        json["total"] = total;
        json["lines"] = new JsonArray([.. text.Lines.Skip(start - 1).Take(count).Select((line, i) => new JsonObject { ["line"] = start + i, ["text"] = line })]);
        return new CommandResult(json, WriteText);
    }

    private static void WriteText(JsonObject json, TextWriter output)
    {
        var lines = json["lines"]!.AsArray();
        foreach (var line in lines)
        {
            // tabs are ordinary in these files and harmless
            string text = string.Join('\t', line!["text"]!.GetValue<string>().Split('\t').Select(TextOutput.Clean));
            output.WriteLine($"{line["line"],5}  {text}".TrimEnd());
        }
        string shown = lines.Count == 0 ? "No lines" : $"Lines {lines[0]!["line"]}-{lines[^1]!["line"]}";
        output.WriteLine($"{shown} of {json["total"]}. {TextOutput.Clean(json["encoding"]!.ToString())}, {json["newLine"]}{(json["mixedNewLines"] is null ? "" : " (mixed)")}.");
        output.WriteLine($"SHA-256 {json["sha256"]}");
    }
}
