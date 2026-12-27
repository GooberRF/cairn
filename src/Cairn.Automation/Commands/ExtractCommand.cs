using System.Globalization;
using Cairn.Automation.Writing;
using Cairn.Formats;

namespace Cairn.Automation.Commands;

/// <summary><c>extract</c>: copies entries of a packfile or archive to a folder, each under its own name.</summary>
public sealed class ExtractCommand : ICommand
{
    public string Name => "extract";

    public CommandResult Run(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var arguments = context.Arguments;
        var names = arguments.All("entries");
        string? filter = arguments.Text("filter");
        if (names.Count == 0 == filter is null) throw AutomationException.Usage("Give the entries to extract with --entries or with --filter, and not with both. --filter * takes all of them.");

        var file = FileInput.FromDisk(arguments.Path("container")!);
        var container = InputFiles.OpenContainer(context, file);
        if (names.Where(n => container.Find(n) is null).ToList() is { Count: > 0 } missing)
            throw AutomationException.File($"'{file.Name}' has no entry named {string.Join(", ", missing.Select(n => $"'{n}'"))}. Use list to see its entries. Nothing was written.");
        // entries of one name count as one: a folder holds one file of a name
        var chosen = filter is not null ? InputFiles.Matching(container, filter) : InputFiles.Named(container, names.Select(n => container.Find(n)!));
        if (chosen.GroupBy(c => c[0].Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1) is { } clash)
            throw AutomationException.Usage($"{string.Join(" and ", clash.Select(c => $"'{c[0].Name}'"))} are different entries, but one file in a folder. Extract them one at a time to different folders. Nothing was written.");
        if (chosen.Count == 0) throw AutomationException.Failed(container.Entries.Count == 0 ? $"'{file.Name}' has no entries." : $"No entry of '{file.Name}' matches '{filter}'.");

        var findings = new List<Finding>();
        bool complete = true;
        void Refuse(ContainerEntry entry, string code, string message)
        {
            complete = false;
            findings.AddRange(Finding.Attach([new Finding(code, Severity.Error, message)], entry.ToInput()));
        }

        var entries = new List<ContainerEntry>();
        foreach (var copies in chosen)
        {
            if (SafeNames.Problem(copies[0].Name) is { } problem)
            {
                Refuse(copies[0], CommonRules.UnsafeName, $"'{copies[0].Name}' was not extracted: {problem}.");
                continue;
            }
            var (used, repeated) = InputFiles.UsedCopy(container, copies, "extracted");
            entries.Add(used);
            findings.AddRange(repeated);
        }

        bool dryRun = arguments.Flag("dry-run");
        string folder = arguments.Path("out")!;
        if (File.Exists(folder)) throw AutomationException.File($"'{JsonOutput.Path(folder)}' is a file, not a folder.");
        var output = new OutputFiles(context.Session.Game.Path, arguments.Flag("overwrite"), arguments.LongNumber("max-output-bytes")!.Value, dryRun);
        InstallGuard.Require(folder, context.Session.Game.Path);
        output.CheckPlaces([.. entries.Select(e => Path.Combine(folder, e.Name))], file.DiskPath!);
        output.CheckSize(entries.Sum(e => e.Size));

        var written = new List<WrittenFile>();
        foreach (var entry in entries)
        {
            byte[] data;
            // one damaged entry does not keep the others from being written
            try { data = entry.ToInput().ReadAll(); }
            catch (Exception ex) when (ex is AssetFormatException or InvalidDataException or IOException or UnauthorizedAccessException or NotSupportedException)
            {
                Refuse(entry, CommonRules.EntryNotRead, $"'{entry.Name}' was not extracted: {ex.Message}");
                continue;
            }
            // the cap was checked with the sizes the container lists
            if (data.LongLength > entry.Size)
            {
                Refuse(entry, CommonRules.EntryNotRead, string.Create(CultureInfo.InvariantCulture, $"'{entry.Name}' was not extracted: it holds {data.LongLength:N0} bytes, more than the {entry.Size:N0} the container lists."));
                continue;
            }
            written.Add(output.Write(Path.Combine(folder, entry.Name), data));
        }

        var json = new JsonObject { ["name"] = file.Name, ["entries"] = container.Entries.Count };
        ConvertCommand.AddFiles(json, dryRun, written);
        json["findings"] = new JsonArray([.. findings.Select(f => f.ToJson())]);
        return new CommandResult(json, ConvertCommand.WriteText, complete ? ExitCodes.Success : ExitCodes.Failed);
    }
}
