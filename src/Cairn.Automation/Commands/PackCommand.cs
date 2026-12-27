#if CAIRN_MODULE_VPP
using System.Globalization;
using System.IO.Enumeration;
using System.Security.Cryptography;
using Cairn.Automation.Writing;
using Cairn.Vpp.Editing;
using Cairn.Vpp.Model;
using Cairn.Vpp.Ps2;
using Cairn.Vpp.Validation;
using Cairn.Vpp.Writing;

namespace Cairn.Automation.Commands;

/// <summary>
/// <c>pack</c>: a packfile from files, or from another packfile with entries added, replaced and taken out. The edits, the
/// checks and the writer are the ones the window uses.
/// </summary>
public sealed class PackCommand : ICommand
{
    private const string Extension = ".vpp";

    // how many files or entries a message names; the JSON has all
    private const int MaxNamed = 5;

    public string Name => "pack";

    public CommandResult Run(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var arguments = context.Arguments;
        string target = arguments.Path("out")!;
        var remove = arguments.All("remove");
        if (!arguments.Has("base") && !arguments.Has("add")) throw AutomationException.Usage("Give the files to pack with --add, or a packfile to start from with --base. Nothing was written.");
        if (remove.Count > 0 && !arguments.Has("base")) throw AutomationException.Usage("--remove takes entries out of the packfile given with --base, and there is none. Nothing was written.");
        RequirePackfileName(context, target);

        var file = WriteGuard.For(context).Open(target);
        var notes = new List<string>();
        string? notTaken = null;
        var start = arguments.Path("base") is { } basePath ? OpenBase(context, basePath) : VppPackage.Empty;
        var kept = Remove(start, remove);
        var inputs = Inputs(arguments.Paths("add"), file.Path, notes);
        string clash = arguments.Required("clash");
        if (clash == "fail") RequireNoClash(kept, inputs);
        var (package, report) = VppEdit.AddFiles(kept, inputs, clash == "keep" ? VppClashPolicy.Skip : VppClashPolicy.Replace);
        if (report.Failed.Length > 0)
        {
            throw AutomationException.File($"{Listed(report.Failed, f => $"'{JsonOutput.Path(f.Input)}' cannot be packed: {f.Reason.TrimEnd('.')}")}. Nothing was written.");
        }
        if (file.Original is { } old && start.Path is null)
        {
            int count = Open(context, old).Count;
            if (count > 0) notes.Add(notTaken = string.Create(CultureInfo.InvariantCulture, $"The packfile that was there has {count:N0} {Entries(count)}, and none is taken over. Give it with --base to keep them."));
        }

        var json = new JsonObject { ["path"] = JsonOutput.Path(file.Path) };
        var plan = Plan(start, package, inputs, report, remove, notes);
        var findings = Check(package, file.Path);
        void AddPlan()
        {
            foreach (var (key, value) in plan.ToList())
            {
                // a node has one parent
                plan.Remove(key);
                json[key] = value;
            }
            if (notes.Count > 0) json["notes"] = JsonOutput.Array(notes);
            json["findings"] = new JsonArray([.. findings.OrderByDescending(f => f.Severity).Select(f => f.ToJson())]);
        }
        AutomationException Refused(string message)
        {
            json["sha256"] = file.Sha256;
            AddPlan();
            return new AutomationException(ExitCodes.Failed, message + " Nothing was written.") { Result = json };
        }

        // Cairn reads such packfiles only, so it could not change this one again
        if (package.Items.Where(i => Ps2Packfiles.IsPs2Name(i.Name)).ToList() is { Count: > 0 } foreign)
            throw Refused($"The packfile would hold files that only the PlayStation 2 version or Red Faction II loads ({Listed(foreign, i => i.Name)}), and such packfiles are read and converted, never written. Convert them first, and leave them out with --remove or --clash.");
        if (findings.Where(f => f.Severity == Severity.Error).ToList() is { Count: > 0 } errors)
            throw Refused(string.Create(CultureInfo.InvariantCulture, $"The packfile would have {errors.Count:N0} {(errors.Count == 1 ? "error" : "errors")}. {ChangeReport.Named(errors)}"));

        var written = Write(file, package);
        if (!written.Changed)
        {
            // files with the content that is there already change nothing
            foreach (string list in (string[])["added", "replaced", "removed"]) plan[list] = new JsonArray();
            plan["kept"] = JsonOutput.Array(package.Items.Select(i => i.Name));
            if (notTaken is not null) notes.Remove(notTaken);
        }
        bool done = written.Changed && !file.DryRun;
        json["changed"] = written.Changed;
        json["created"] = written.Changed && file.Original is null;
        json["dryRun"] = file.DryRun;
        // always the file on the disk, so that it can be given to the next --if-hash
        json["sha256"] = done ? written.Sha256 : file.Sha256;
        if (done && file.Sha256 is not null) json["sha256Before"] = file.Sha256;
        json["bytes"] = written.Bytes;
        json["backup"] = written.Backup is null ? null : JsonOutput.Path(written.Backup);
        AddPlan();
        return new CommandResult(json, WriteText);
    }

    /// <summary>Refuses a name that no packfile of the game has.</summary>
    private static void RequirePackfileName(CommandContext context, string path)
    {
        string name = Path.GetFileName(path), extension = Path.GetExtension(path).ToLowerInvariant();
        if (extension == Extension) return;
        // the kinds that are only read, by what handles them
        if (extension == ".peg" || context.Handlers.All.Any(h => h.Capabilities.HasFlag(FormatCapabilities.Container) && h.Extensions.Contains(extension)))
            throw AutomationException.Failed($"'{name}' would be an archive of a kind that cairn-cli reads and never writes. Nothing was written. Give --out a name that ends in {Extension}.");
        throw AutomationException.Usage($"'{name}' is no name for a packfile: --out must end in {Extension}. Nothing was written.");
    }

    private static VppPackage OpenBase(CommandContext context, string path)
    {
        var package = Open(context, FileInput.FromDisk(path));
        return !package.IsReadOnly ? package
            : throw AutomationException.Failed($"'{Path.GetFileName(path)}' is an archive that Cairn only reads, so no packfile can start from it. Nothing was written. Copy its files out with extract, and give that folder to --add.");
    }

    private static VppPackage Open(CommandContext context, FileInput file) =>
        InputFiles.OpenContainer(context, file) is VppContainer container ? container.Package
            : throw AutomationException.Failed($"'{file.Name}' is not a packfile. Nothing was written.");

    private static VppPackage Remove(VppPackage package, IReadOnlyList<string> names)
    {
        if (names.Where(n => !package.Contains(n)).ToList() is { Count: > 0 } missing)
            throw AutomationException.File($"'{Path.GetFileName(package.Path)}' has no entry named {Listed(missing, n => $"'{n}'")}, so it cannot be removed. Nothing was written. Use list to see its entries.");
        return VppEdit.Remove(package, names);
    }

    /// <summary>The files given, those of a folder with all its sub-folders in the order the window adds them; each only once.</summary>
    private static List<string> Inputs(IReadOnlyList<string> paths, string target, List<string> notes)
    {
        var inputs = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in paths)
        {
            if (!Directory.Exists(path))
            {
                Add(FileInput.FromDisk(path).DiskPath!, path);
                continue;
            }
            var files = InFolder(path, notes);
            if (files.Count == 0) throw AutomationException.Failed($"'{JsonOutput.Path(path)}' holds no files to pack. Nothing was written.");
            foreach (string file in files) Add(file, path);
        }
        return inputs;

        void Add(string file, string given)
        {
            if (file.Equals(target, StringComparison.OrdinalIgnoreCase))
                throw AutomationException.Usage($"'{JsonOutput.Path(target)}' is the packfile to write, and it is {(file == given ? "also given to --add" : $"in the folder '{JsonOutput.Path(given)}' given to --add")}. Nothing was written. Write it to another folder.");
            if (seen.Add(file)) inputs.Add(file);
        }
    }

    private static List<string> InFolder(string folder, List<string> notes)
    {
        var links = new List<string>();
        var files = new FileSystemEnumerable<string>(folder, (ref FileSystemEntry e) => e.ToFullPath(), new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = false })
        {
            ShouldIncludePredicate = (ref FileSystemEntry e) => !e.IsDirectory,
            // a link can lead back to a folder above it
            ShouldRecursePredicate = (ref FileSystemEntry e) =>
            {
                if (!e.Attributes.HasFlag(FileAttributes.ReparsePoint) || new DirectoryInfo(e.ToFullPath()).LinkTarget is null) return true;
                links.Add(e.ToFullPath());
                return false;
            },
        };
        List<string> sorted;
        try { sorted = [.. files.Order(StringComparer.OrdinalIgnoreCase)]; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw AutomationException.File($"The files in '{JsonOutput.Path(folder)}' could not all be listed: {ex.Message.TrimEnd('.')}. Nothing was written.", ex);
        }
        notes.AddRange(links.Select(l => $"'{JsonOutput.Path(l)}' is a link to another folder, and its files were left out. Add it by itself to include them."));
        return sorted;
    }

    private static void RequireNoClash(VppPackage package, IReadOnlyList<string> inputs)
    {
        var names = new Dictionary<string, string>(VppNames.Comparer);
        var clashes = new List<(string Name, string From, string? With)>();
        foreach (string input in inputs)
        {
            string name = VppNames.Normalize(Path.GetFileName(input));
            if (package.Contains(name)) clashes.Add((name, input, null));
            else if (!names.TryAdd(name, input)) clashes.Add((name, input, names[name]));
        }
        if (clashes.Count == 0) return;
        string said = Listed(clashes, c => $"'{c.Name}' ({(c.With is null ? $"in '{Path.GetFileName(package.Path)}' already" : $"'{JsonOutput.Path(c.With)}' and '{JsonOutput.Path(c.From)}'")})");
        throw new AutomationException(ExitCodes.Failed, $"A packfile holds one file of a name, and these are there more than once: {said}. Nothing was written. Choose with --clash: replace takes the file given last, keep the first or the entry that is there.")
        {
            Result = new JsonObject
            {
                ["clashes"] = new JsonArray([.. clashes.Select(c =>
                {
                    var clash = new JsonObject { ["name"] = c.Name, ["from"] = JsonOutput.Path(c.From) };
                    if (c.With is not null) clash["with"] = JsonOutput.Path(c.With);
                    return clash;
                })]),
            },
        };
    }

    /// <summary>What the command does, read from the package it made: the same in a dry run and in a real one.</summary>
    private static JsonObject Plan(VppPackage start, VppPackage package, IReadOnlyList<string> inputs, VppAddReport report, IReadOnlyList<string> remove, List<string> notes)
    {
        static JsonObject New(VppItem item)
        {
            var entry = new JsonObject { ["name"] = item.Name, ["bytes"] = item.Size };
            if (item.Source is FileSource source) entry["from"] = JsonOutput.Path(source.FilePath);
            return entry;
        }
        // the window does the same without a word
        foreach (string input in inputs)
        {
            string name = Path.GetFileName(input), stored = VppNames.Normalize(name);
            if (stored != name) notes.Add($"'{JsonOutput.Path(input)}' is packed as '{stored}': spaces around a name, and accents apart from their letters, are not stored.");
        }
        var plan = new JsonObject
        {
            ["entries"] = package.Count,
            ["dataBytes"] = package.DataBytes,
            ["added"] = new JsonArray([.. package.Items.Where(i => i.State == VppItemState.Added).Select(New)]),
            ["replaced"] = new JsonArray([.. package.Items.Where(i => i.State == VppItemState.Replaced).Select(New)]),
            // every copy of a name goes
            ["removed"] = JsonOutput.Array(start.Items.Where(i => remove.Contains(i.Name, VppNames.Comparer)).Select(i => i.Name)),
        };
        if (report.Skipped.Length > 0) plan["leftOut"] = JsonOutput.Array(report.Skipped);
        plan["kept"] = JsonOutput.Array(package.Items.Where(i => i.State == VppItemState.Original).Select(i => i.Name));
        return plan;
    }

    /// <summary>What <c>check</c> will say of the packfile, and what keeps it from being written.</summary>
    private static IReadOnlyList<Finding> Check(VppPackage package, string path)
    {
        // what is about the packfile it starts from as a file, its path and its header, does not go over to the new one
        var before = package.Path is null ? [] : VppValidator.ValidateTargetPath(package.Path);
        var problems = VppSaver.CheckBeforeSave(package).Where(p => p.Code != "VPP026" && !before.Contains(p)).Concat(VppValidator.ValidateTargetPath(path));
        return Finding.Attach(problems.Select(VppHandler.From), FileInput.FromMemory(path, []));
    }

    private static GuardedWrite Write(GuardedFile file, VppPackage package)
    {
        try
        {
            if (file.Save(temp => VppSaver.Save(package, temp, null, CancellationToken.None, VppSaveOptions.Default)) is { } written) return written;
            // the whole content is made, and goes nowhere: every source is read, and it is known whether anything changes
            using var sha256 = SHA256.Create();
            using (var nowhere = new CryptoStream(Stream.Null, sha256, CryptoStreamMode.Write)) VppWriter.Write(package, nowhere);
            string hash = Convert.ToHexStringLower(sha256.Hash!);
            return new GuardedWrite(file.Path, hash, package.ArchiveBytes, hash != file.Sha256, null);
        }
        catch (VppSaveException ex)
        {
            throw AutomationException.File($"'{JsonOutput.Path(file.Path)}' could not be written: {ex.Message.TrimEnd('.')}. Nothing was written.", ex);
        }
    }

    private static string Entries(int count) => count == 1 ? "entry" : "entries";

    private static string Listed<T>(IReadOnlyCollection<T> items, Func<T, string> text) =>
        string.Join(", ", items.Take(MaxNamed).Select(text)) + (items.Count > MaxNamed ? string.Create(CultureInfo.InvariantCulture, $" and {items.Count - MaxNamed:N0} more") : string.Empty);

    private static void WriteText(JsonObject json, TextWriter output)
    {
        bool dryRun = json["dryRun"]!.GetValue<bool>(), changed = json["changed"]!.GetValue<bool>(), created = json["created"]!.GetValue<bool>();
        string path = TextOutput.Clean(json["path"]!.ToString());
        int count = json["entries"]!.GetValue<int>();
        string size = string.Create(CultureInfo.InvariantCulture, $"({count} {Entries(count)}, {json["bytes"]} bytes)");
        output.WriteLine(!changed ? $"Nothing to change: {path} has this content already, and was not written."
            : dryRun ? $"Would {(created ? "create" : "change")} {path} {size}; nothing was written (--dry-run)."
            : $"{(created ? "Created" : "Changed")} {path} {size}.");
        if (json["backup"] is { } backup) output.WriteLine($"The original is in {TextOutput.Clean(backup.ToString())}");
        foreach (var (list, title) in ((string, string)[])[("added", "Added"), ("replaced", "Replaced")])
            foreach (var entry in json[list]!.AsArray()) output.WriteLine($"{title} {TextOutput.Clean(entry!["name"]!.ToString())} ({entry["bytes"]} bytes){(entry["from"] is { } from ? $" from {TextOutput.Clean(from.ToString())}" : string.Empty)}");
        foreach (var name in json["removed"]!.AsArray()) output.WriteLine($"Removed {TextOutput.Clean(name!.ToString())}");
        foreach (var name in json["leftOut"]?.AsArray() ?? []) output.WriteLine($"Left out {TextOutput.Clean(name!.ToString())}: there is one of that name.");
        if (json["kept"]!.AsArray() is { Count: > 0 } kept) output.WriteLine($"Kept {string.Join(", ", kept.Select(n => TextOutput.Clean(n!.ToString())))}");
        foreach (var note in json["notes"]?.AsArray() ?? []) output.WriteLine($"Note: {TextOutput.Clean(note!.ToString())}");
        TextOutput.WriteFindings(json["findings"]!.AsArray(), output);
        if (json["sha256"] is { } hash) output.WriteLine($"SHA-256 {hash}");
    }
}
#endif
