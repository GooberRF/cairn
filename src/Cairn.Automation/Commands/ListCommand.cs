using System.Text.Json;

namespace Cairn.Automation.Commands;

/// <summary><c>list</c>: what a folder, packfile or archive holds.</summary>
public sealed class ListCommand : ICommand
{
    public string Name => "list";

    /// <summary>One line of the list, before anything is read from the file.</summary>
    /// <param name="Name">As shown: an entry's name, or a path below the listed folder.</param>
    /// <param name="Open">The file, or null for a folder.</param>
    private sealed record Item(string Name, Func<FileInput>? Open);

    public CommandResult Run(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        string path = context.Arguments.Path("path")!;
        string? filter = context.Arguments.Text("filter");
        int limit = context.Arguments.Number("limit")!.Value, offset = context.Arguments.Number("offset")!.Value;

        var matching = Items(context, path).Where(i => InputFiles.Matches(filter, FileNameOf(i))).ToList();
        // only the lines shown are opened: a folder can hold thousands of files
        var shown = matching.Skip(offset).Take(limit).Select(i => Json(context, i)).ToList();
        var json = new JsonObject
        {
            ["path"] = JsonOutput.Path(path),
            ["total"] = matching.Count,
            ["offset"] = offset,
            ["returned"] = shown.Count,
            ["entries"] = new JsonArray([.. shown]),
        };
        if (offset + shown.Count < matching.Count) json["next"] = $"--offset {offset + shown.Count}";
        return new CommandResult(json, WriteText);
    }

    private static string FileNameOf(Item item) => item.Name[(item.Name.LastIndexOf('/') + 1)..];

    private static IEnumerable<Item> Items(CommandContext context, string path)
    {
        if (!Directory.Exists(path))
        {
            var file = FileInput.FromDisk(path);
            foreach (var entry in InputFiles.OpenContainer(context, file).Entries) yield return new Item(entry.Name, entry.ToInput);
            yield break;
        }
        bool recursive = context.Arguments.Flag("recursive");
        if (!recursive)
        {
            foreach (string folder in Directory.EnumerateDirectories(path).Order(StringComparer.OrdinalIgnoreCase))
                yield return new Item(Path.GetFileName(folder), null);
        }
        var files = InputFiles.InFolder(path, recursive);
        var all = files.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (string file in files)
        {
            yield return new Item(InputFiles.RelativeName(path, file), () => FileInput.FromDisk(file));
            if (!recursive || !File.Exists(file)) continue;
            foreach (var entry in InputFiles.EntriesInFolder(context, FileInput.FromDisk(file), all)) yield return new Item(entry.Name, entry.ToInput);
        }
    }

    private static JsonObject Json(CommandContext context, Item item)
    {
        var json = new JsonObject { ["name"] = item.Name };
        if (item.Open is null)
        {
            json["type"] = "Folder";
            return json;
        }
        try
        {
            var file = item.Open();
            var handler = context.Handlers.For(file);
            // said only where it is not plain: for packfiles met in a folder
            if (file.ArchivePath is { } archive && archive != context.Arguments.Path("path")) json["archive"] = JsonOutput.Path(archive);
            json["format"] = handler?.Id;
            json["type"] = FileFacts.TypeName(file, handler);
            json["size"] = file.Size;
            string facts = handler?.Describe(file, context.Session) ?? FileFacts.OneLine(file);
            if (facts.Length > 0) json["facts"] = facts;
        }
        catch (Exception ex) when (ex is AutomationException or IOException or UnauthorizedAccessException)
        {
            // one file that is locked or gone does not end the list
            json["facts"] = $"unreadable: {ex.Message}";
        }
        return json;
    }

    private static void WriteText(JsonObject json, TextWriter output)
    {
        string? archive = null;
        foreach (var entry in json["entries"]!.AsArray().OfType<JsonObject>())
        {
            string? own = entry["archive"]?.GetValue<string>();
            if (own != archive) output.WriteLine(own is null ? string.Empty : $"{TextOutput.Clean(own)}:");
            archive = own;
            string size = entry["size"] is { } s && s.GetValueKind() == JsonValueKind.Number ? s.GetValue<long>().ToString("N0", System.Globalization.CultureInfo.InvariantCulture) : string.Empty;
            string facts = entry["facts"]?.GetValue<string>() ?? entry["type"]?.GetValue<string>() ?? string.Empty;
            output.WriteLine($"{size,13}  {TextOutput.Clean(entry["name"]!.GetValue<string>()),-32}  {TextOutput.Clean(facts)}".TrimEnd());
        }
        output.WriteLine($"{json["returned"]} of {json["total"]} shown" + (json["next"] is { } next ? $"; for more, add {next}." : "."));
    }
}
