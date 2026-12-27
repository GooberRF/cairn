using Cairn.Formats;
using Cairn.Formats.Text;

namespace Cairn.Automation.Commands;

/// <summary><c>check</c>: the findings of a file, or of every file of a folder, packfile or archive.</summary>
public sealed class CheckCommand : ICommand
{
    public string Name => "check";

    /// <summary>A file to check.</summary>
    /// <param name="ShownAs">What the findings call it.</param>
    /// <param name="IdName">What their ids call it: for an entry of one of a folder's packfiles, with the packfile.</param>
    /// <param name="Open">Opens it.</param>
    private sealed record Target(string ShownAs, string IdName, Func<FileInput> Open);

    public CommandResult Run(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var arguments = context.Arguments;
        string path = arguments.Path("path")!;
        bool folder = Directory.Exists(path);
        if (folder && arguments.Has("entry")) throw AutomationException.Usage("--entry needs a packfile or archive, and <path> is a folder.");
        var codes = arguments.All("codes");
        RequireKnown(context, codes);

        var all = new List<Finding>();
        var ids = new Dictionary<string, int>(StringComparer.Ordinal);
        var notes = new List<string>();
        var skipped = new SortedDictionary<string, int>(StringComparer.Ordinal);
        int files = 0;
        bool failed = false;
        var json = new JsonObject { ["path"] = JsonOutput.Path(path) };

        // the file itself: what cannot be opened ends the command, unlike one file among many
        FileInput? single = folder ? null : InputFiles.Open(context);
        if (single is not null)
        {
            if (single.Container is not null) json["entry"] = single.Name;
            var handler = context.Handlers.For(single) ?? throw AutomationException.Failed($"Nothing in this build checks '{single.Name}'.");
            // a format Cairn knows and has no rules for is no failure
            if (Checker(context, single) is null) notes.Add($"Cairn has no checks for this kind of file ({handler.Title}).");
            json["format"] = handler.Id;
            json["sha256"] = single.Sha256();
        }
        foreach (var target in Targets(context, path, single))
        {
            FileInput? file = null;
            try
            {
                file = target.Open();
                if (Checker(context, file) is not { } handler)
                {
                    skipped[file.Extension] = skipped.GetValueOrDefault(file.Extension) + 1;
                    continue;
                }
                files++;
                var findings = handler.Check(file, context.Session);
                all.AddRange(Finding.Attach(findings, file, target.ShownAs, target.IdName, ids));
                notes.AddRange(handler.CheckNotes(file, findings, context.Session));
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // one bad file does not end the check of the others
                var (code, message) = ex switch
                {
                    AssetFormatException or InvalidDataException or EndOfStreamException => (CommonRules.Unreadable, ex.Message),
                    IOException or UnauthorizedAccessException or AutomationException => (CommonRules.NotOpened, ex.Message),
                    _ => (CommonRules.CheckFailed, $"Checking failed with {ex.GetType().Name}: {ex.Message}"),
                };
                failed |= code == CommonRules.CheckFailed;
                var finding = new Finding(code, Severity.Error, message) { Help = CommonRules.All.First(r => r.Code == code).Help, File = target.ShownAs, Id = $"{code}@{target.IdName}" };
                all.AddRange(file is null ? [finding] : Finding.Attach([finding], file, target.ShownAs, target.IdName, ids));
            }
        }

        // --codes says what to look for; --min-severity only what to print
        var found = codes.Count == 0 ? all : [.. all.Where(f => codes.Contains(f.Code, StringComparer.OrdinalIgnoreCase))];
        var least = Severities.Parse(arguments.Required("min-severity"));
        // worst first, so that a list cut to the budget loses the least; otherwise in file order
        var listed = Finding.ForList(found.Where(f => f.Severity >= least));
        json["files"] = files;
        json["counts"] = new JsonObject
        {
            ["error"] = found.Count(f => f.Severity == Severity.Error),
            ["warning"] = found.Count(f => f.Severity == Severity.Warning),
            ["info"] = found.Count(f => f.Severity == Severity.Info),
        };
        if (skipped.Count > 0)
            json["notChecked"] = new JsonArray([.. skipped.Select(s => new JsonObject { ["extension"] = s.Key, ["files"] = s.Value })]);
        if (notes.Count > 0) json["notes"] = JsonOutput.Array(notes.Distinct(StringComparer.Ordinal));
        json["total"] = listed.Count;
        json["findings"] = new JsonArray([.. listed.Select(f => f.ToJson())]);

        int exit = arguments.Text("fail-on") is { } failOn && found.Any(f => f.Severity >= Severities.Parse(failOn)) ? ExitCodes.FindingsFound
            : failed ? ExitCodes.Failed : ExitCodes.Success;
        return new CommandResult(json, WriteText, exit);
    }

    private static IFormatHandler? Checker(CommandContext context, FileInput file) =>
        context.Handlers.For(file) is { } handler && handler.Capabilities.HasFlag(FormatCapabilities.Check) ? handler : null;

    private static IEnumerable<Target> Targets(CommandContext context, string path, FileInput? single)
    {
        bool recursive = context.Arguments.Flag("recursive");
        if (single is not null)
        {
            yield return new Target(single.Name, single.Name, () => single);
            if (recursive && single.Container is null)
                foreach (var entry in InputFiles.EntriesOrNone(context, single)) yield return new Target(entry.Name, entry.Name, entry.ToInput);
            yield break;
        }
        var files = InputFiles.InFolder(path, recursive);
        var all = files.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (string file in files)
        {
            // opened once for the check and the entries, so a packfile's list is read once
            FileInput? opened = null;
            string name = InputFiles.RelativeName(path, file);
            yield return new Target(name, name, () => opened = FileInput.FromDisk(file));
            if (!recursive || opened is null) continue;
            foreach (var entry in InputFiles.EntriesInFolder(context, opened, all)) yield return new Target(entry.Name, $"{name}/{entry.Name}", entry.ToInput);
        }
    }

    /// <summary>Refuses a code that is no rule's: nothing would be found, which looks like nothing being wrong.</summary>
    /// <exception cref="AutomationException">There is one (exit code 2).</exception>
    internal static void RequireKnown(CommandContext context, IReadOnlyList<string> codes)
    {
        if (codes.Count == 0) return;
        // those of a module left out of the build are rules too
        var known = context.Handlers.All.SelectMany(h => h.Rules).Concat(CommonRules.All).Select(r => r.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (string code in codes)
        {
            if (known.Contains(code) || ReferenceRules.Find(code) is not null) continue;
            string? close = EditDistance.Closest(code, known);
            throw AutomationException.Usage($"--codes: no rule has the code '{code}'.{(close is null ? string.Empty : $" Did you mean {close}?")} Use \"{CommandCatalog.ProgramName} rules\" to see them.");
        }
    }

    private static void WriteText(JsonObject json, TextWriter output)
    {
        TextOutput.WriteFindings(json["findings"]!.AsArray(), output);
        var counts = json["counts"]!;
        output.WriteLine($"{json["files"]} checked: errors {counts["error"]}, warnings {counts["warning"]}, info {counts["info"]}.");
        if (json["notChecked"] is JsonArray notChecked)
            output.WriteLine("Not checked (no rules for them): " + string.Join(", ", notChecked.Select(n => $"{n!["files"]} {(n["extension"]!.ToString() is { Length: > 0 } e ? TextOutput.Clean(e) : "without extension")}")) + ".");
        foreach (var note in json["notes"]?.AsArray() ?? []) output.WriteLine($"Note: {TextOutput.Clean(note?.ToString())}");
        if (json["sha256"] is { } hash) output.WriteLine($"SHA-256 {hash}");
    }
}
