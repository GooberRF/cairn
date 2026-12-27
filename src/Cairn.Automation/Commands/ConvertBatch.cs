using System.Security.Cryptography;
using Cairn.Automation.Writing;
using Cairn.Formats;

namespace Cairn.Automation.Commands;

/// <summary>
/// <c>convert</c> with <c>--entries</c> or <c>--filter</c>: many files of a folder, packfile or archive to one target, all
/// into one folder. Everything is converted and checked before the first file is written; when anything fails nothing is
/// written, unless <c>--keep-going</c> is given.
/// </summary>
internal sealed class ConvertBatch
{
    /// <summary>What became of a file, in the order the results list them: a list cut to the budget loses the least.</summary>
    private enum Outcome
    {
        Failed,
        /// <summary>Its conversion worked, and another's failure kept it from being written.</summary>
        NotWritten,
        Converted,
        Skipped,
    }

    /// <summary>A file of the batch.</summary>
    /// <param name="Index">Its place in the folder or archive.</param>
    /// <param name="ShownAs">What the results call it: an entry's name, or a path below the folder.</param>
    /// <param name="Open">Opens it. Each call reads it anew, so that not all of a batch is held in memory.</param>
    private sealed record Source(int Index, string ShownAs, Func<FileInput> Open)
    {
        /// <summary>What is known of it before it is read.</summary>
        public IReadOnlyList<Finding> Findings { get; init; } = [];
    }

    /// <summary>A file that has the target.</summary>
    private sealed record Job(Source Source, IFormatHandler Handler, ConversionSpec Spec, int Rank);

    /// <summary>What a file came to.</summary>
    private sealed record Result(Source Source, string? Archive, string? Format, Outcome Outcome, string? Reason)
    {
        public IReadOnlyList<WrittenFile> Files { get; init; } = [];

        /// <summary>The size of <see cref="Files"/> without those another file made already.</summary>
        public long Bytes { get; init; }

        public int Made { get; init; }

        public IReadOnlyList<Finding> Findings { get; init; } = [];

        /// <summary>True when it failed for a file that could not be read or written, not for its conversion.</summary>
        public bool IsFileError { get; init; }
    }

    /// <summary>A converted file that waits for the others: its result, and what to write where.</summary>
    private sealed record Pending(int Result, IReadOnlyList<(string Path, byte[] Data, PlannedPlace Place)> Files);

    private readonly CommandContext _context;
    private readonly CommandArguments _arguments;
    private readonly string _target;
    private readonly string _out;
    private readonly bool _keepGoing;
    private readonly bool _dryRun;
    private readonly long _maxBytes;
    private readonly OutputFiles _output;
    private readonly List<Result> _results = [];
    private readonly List<Pending> _pending = [];

    // the names made so far, who made each, and its content's hash: files of one name and content are one file
    private readonly Dictionary<string, (string By, string Hash)> _made = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlySet<string> _sources = new HashSet<string>();
    private long _bytes;
    private bool _overCap;

    private ConvertBatch(CommandContext context)
    {
        _context = context;
        _arguments = context.Arguments;
        _target = _arguments.Required("to").TrimStart('.');
        _out = _arguments.Path("out")!;
        _keepGoing = _arguments.Flag("keep-going");
        _dryRun = _arguments.Flag("dry-run");
        _maxBytes = _arguments.LongNumber("max-output-bytes")!.Value;
        _output = NewOutput();
    }

    /// <summary>Whether the arguments ask for a batch.</summary>
    /// <exception cref="AutomationException">They ask for half of one (exit code 2).</exception>
    public static bool IsAskedFor(CommandArguments arguments)
    {
        bool entries = arguments.Has("entries"), filter = arguments.Has("filter");
        if (entries && filter) throw AutomationException.Usage("Give the files to convert with --entries or with --filter, not with both.");
        if (entries || filter) return arguments.Has("entry") ? throw AutomationException.Usage("--entry converts one entry; name several with --entries, or choose them with --filter.") : true;
        foreach (string flag in (string[])["recursive", "keep-going"])
            if (arguments.Flag(flag)) throw AutomationException.Usage($"--{flag} is for converting several files: choose them with --entries or --filter.");
        return false;
    }

    public static CommandResult Run(CommandContext context, JsonObject? options) => new ConvertBatch(context).Run(options);

    private CommandResult Run(JsonObject? options)
    {
        // before the work, which can take long
        if (File.Exists(_out)) throw AutomationException.File($"'{JsonOutput.Path(_out)}' is a file. The files of a batch are written to a folder.");
        InstallGuard.Require(_out, _context.Session.Game.Path);

        var sources = Chosen();
        var jobs = Jobs(sources);
        if (options is not null) OptionValues.CheckForSome([.. jobs.Select(j => j.Spec.Options)], options);
        // stable, so that files of one rank stay in their order
        foreach (var group in jobs.OrderBy(j => j.Rank).GroupBy(j => j.Handler)) Convert([.. group], options);

        bool failed = _results.Exists(r => r.Outcome == Outcome.Failed);
        foreach (var pending in _pending)
        {
            _results[pending.Result] = failed ? _results[pending.Result] with { Outcome = Outcome.NotWritten, Reason = "Another file of the batch failed." }
                : _results[pending.Result] with { Files = Written(_output, pending.Files, _results[pending.Result].Files) };
        }
        return Report(sources.Count);
    }

    private OutputFiles NewOutput() => new(_context.Session.Game.Path, _arguments.Flag("overwrite"), _maxBytes, _dryRun)
    {
        Refused = _keepGoing ? "It was not converted." : "Nothing was written.",
    };

    // ── which files ─────────────────────────────────────────────────────────

    /// <summary>The files asked for, in order.</summary>
    private List<Source> Chosen()
    {
        string path = _arguments.Path("path")!;
        var names = _arguments.All("entries");
        string? filter = _arguments.Text("filter");
        var real = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var chosen = new List<Source>();
        // as given: names that differ in case only can be different entries
        var found = new HashSet<string>(StringComparer.Ordinal);
        int seen = 0;

        // a file on disk, where names that differ in case only are one
        bool Wanted(string shownAs, string name)
        {
            seen++;
            if (filter is not null) return InputFiles.Matches(filter, name);
            var asked = names.Where(n => string.Equals(n.Replace('\\', '/'), shownAs, StringComparison.OrdinalIgnoreCase) || string.Equals(n, name, StringComparison.OrdinalIgnoreCase)).ToList();
            found.UnionWith(asked);
            return asked.Count > 0;
        }

        // the container says which entry a name means, as for extract
        List<ContainerEntry> Asked(IContainer container)
        {
            var asked = new List<ContainerEntry>();
            foreach (string name in names)
            {
                // an entry's name can hold slashes, which are no folders: either kind finds it
                if ((container.Find(name) ?? container.Find(name.Replace('\\', '/')) ?? container.Find(name.Replace('/', '\\'))) is not { } entry) continue;
                found.Add(name);
                asked.Add(entry);
            }
            return asked;
        }

        void AddEntries(IReadOnlyList<ContainerEntry> entries)
        {
            if (entries.Count == 0) return;
            seen += entries.Count;
            var container = entries[0].Container;
            // entries of one name count as one, as extract has it: they would make the same files
            foreach (var copies in filter is not null ? InputFiles.Matching(container, filter) : InputFiles.Named(container, Asked(container)))
            {
                var (used, findings) = InputFiles.UsedCopy(container, copies, "converted");
                chosen.Add(new Source(chosen.Count, used.Name, used.ToInput) { Findings = findings });
            }
        }

        if (Directory.Exists(path))
        {
            bool recursive = _arguments.Flag("recursive");
            var files = InputFiles.InFolder(path, recursive);
            var all = files.ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (string file in files)
            {
                string shownAs = InputFiles.RelativeName(path, file);
                if (Wanted(shownAs, Path.GetFileName(file)))
                {
                    chosen.Add(new Source(chosen.Count, shownAs, () => FileInput.FromDisk(file)));
                    real.Add(InstallGuard.RealPath(file));
                }
                if (!recursive || !File.Exists(file)) continue;
                int before = chosen.Count;
                AddEntries(InputFiles.EntriesInFolder(_context, FileInput.FromDisk(file), all));
                if (chosen.Count > before) real.Add(InstallGuard.RealPath(file));
            }
        }
        else
        {
            var file = FileInput.FromDisk(path);
            AddEntries(InputFiles.OpenContainer(_context, file).Entries);
            real.Add(InstallGuard.RealPath(file.DiskPath!));
        }

        string shown = $"'{Path.GetFileName(Path.TrimEndingDirectorySeparator(path))}'";
        if (names.Where(n => !found.Contains(n)).ToList() is { Count: > 0 } missing)
            throw AutomationException.File($"{shown} has no file named {string.Join(", ", missing.Select(n => $"'{n}'"))}. Use list to see what it holds. Nothing was written.");
        if (chosen.Count == 0) throw AutomationException.Failed(seen == 0 ? $"{shown} holds no files." : $"Nothing in {shown} matches '{filter}'.");
        _sources = real;
        return chosen;
    }

    /// <summary>The chosen files that have the target. The rest are results already.</summary>
    private List<Job> Jobs(IReadOnlyList<Source> sources)
    {
        // a file that is named is expected to convert; one that only matches is not
        bool named = _arguments.Has("entries");
        var jobs = new List<Job>();
        var targets = new SortedSet<string>(StringComparer.Ordinal);
        bool unread = false;
        foreach (var source in sources)
        {
            FileInput? file = null;
            IFormatHandler? handler = null;
            try
            {
                file = source.Open();
                handler = _context.Handlers.For(file);
                var conversions = handler?.Conversions(file) ?? [];
                if (conversions.FirstOrDefault(c => string.Equals(c.Target, _target, StringComparison.OrdinalIgnoreCase)) is { } spec)
                {
                    jobs.Add(new Job(source, handler!, spec, handler!.BatchRank(file)));
                    continue;
                }
                targets.UnionWith(conversions.Select(c => c.Target));
                string reason = conversions.Count == 0 ? "It converts to nothing in this build." : $"It does not convert to {_target}, but to {string.Join(", ", conversions.Select(c => c.Target))}.";
                _results.Add(new Result(source, file.ArchivePath, handler?.Id, named ? Outcome.Failed : Outcome.Skipped, reason) { Findings = source.Findings });
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                unread = true;
                Fail(source, file, handler?.Id, ex);
            }
        }
        if (jobs.Count > 0 || unread) return jobs;
        string which = sources.Count == 1 ? $"'{sources[0].ShownAs}' does not convert" : $"None of the {sources.Count} files chosen converts";
        throw targets.Count == 0
            ? AutomationException.Failed($"{which} to anything in this build.")
            : AutomationException.Usage($"{which} to '{_target}'.{ConvertCommand.ReadOnlyNote(_target)} The targets are {string.Join(", ", targets)}.");
    }

    // ── converting ──────────────────────────────────────────────────────────

    /// <summary>Converts the files of one handler.</summary>
    private void Convert(IReadOnlyList<Job> jobs, JsonObject? options)
    {
        // most handlers convert each file by itself, and these are then not read
        var together = Together(jobs, options);
        for (int i = 0; i < jobs.Count; i++)
        {
            var (source, handler, spec, _) = jobs[i];
            FileInput? file = null;
            try
            {
                file = source.Open();
                if (spec.Unavailable is { } why) throw AutomationException.Failed(why);
                var (taken, others) = options is null ? (null, []) : OptionValues.Split(spec.Options, options);
                if (taken is not null) OptionValues.Check(spec.Options, taken);
                ConversionPlan plan;
                if (together is null) plan = handler.Convert(file, spec.Target, taken, _context.Session);
                else plan = together[i].Plan ?? throw AutomationException.Failed(together[i].Error!);

                IReadOnlyList<Finding> report = [.. others.Select(o => ConversionNotes.Note($"The option '{o}' does not apply to this file.")), .. plan.Report];
                if (plan.Files.Count > 0)
                {
                    Make(source, file, handler.Id, plan with { Report = report });
                    continue;
                }
                // with nothing wrong there was nothing to do: another file makes the same, or it is the target already
                bool skipped = together is not null || (plan.Report.Count > 0 && plan.Report.All(f => f.Severity == Severity.Info));
                string reason = string.Join(" ", ConvertCommand.Reasons(plan.Report).DefaultIfEmpty("Nothing in it was asked for."));
                _results.Add(new Result(source, file.ArchivePath, handler.Id, skipped ? Outcome.Skipped : Outcome.Failed, reason) { Findings = Attached(source, file, report) });
            }
            catch (Exception ex) when (ex is not OutOfMemoryException && !_overCap)
            {
                Fail(source, file, handler.Id, ex);
            }
        }
    }

    private IReadOnlyList<(ConversionPlan? Plan, string? Error)>? Together(IReadOnlyList<Job> jobs, JsonObject? options)
    {
        List<FileInput> files;
        try { files = [.. jobs.Select(j => j.Source.Open())]; }
        // the one that is gone is reported by itself
        catch (AutomationException) { return null; }
        var taken = options is null ? null : OptionValues.Split(jobs[0].Spec.Options, options).Taken;
        return jobs[0].Handler.ConvertTogether(files, jobs[0].Spec.Target, taken, _context.Session);
    }

    /// <summary>Finds the names of a plan's files among those made already, makes and checks them, and writes them or keeps them for the end.</summary>
    private void Make(Source source, FileInput file, string format, ConversionPlan plan)
    {
        var files = plan.ForFolder?.Invoke(_out) ?? plan.Files;
        var report = plan.Report.ToList();
        if (_made.TryGetValue(files[0].Name, out var first))
        {
            if (plan.Renamed is null)
            {
                _results.Add(new Result(source, file.ArchivePath, format, Outcome.Skipped, $"'{first.By}' makes {files[0].Name} too and is converted instead.") { Findings = Attached(source, file, []) });
                return;
            }
            string name = files[0].Name;
            files = plan.Renamed(_made.ContainsKey);
            report.Insert(0, ConversionNotes.Note($"Named {files[0].Name}, because '{first.By}' makes {name} too."));
        }
        var paths = ConvertCommand.PlacesInFolder(_out, files, "It was not converted.");
        CheckCap(_bytes + files.Where(f => !_made.ContainsKey(f.Name)).Sum(f => f.Size ?? 0));

        var write = new List<(string Path, byte[] Data, PlannedPlace Place)>();
        var shared = new List<WrittenFile>();
        var made = new List<(string Name, string Hash)>();
        long bytes = 0;
        for (int i = 0; i < files.Count; i++)
        {
            byte[] data = files[i].Data();
            string hash = System.Convert.ToHexString(SHA256.HashData(data));
            if (_made.TryGetValue(files[i].Name, out var earlier))
            {
                if (earlier.Hash == hash)
                {
                    shared.Add(new WrittenFile(paths[i], data.LongLength, Replaces: false) { Reused = true });
                    continue;
                }
                // a name chosen for being free is one the main file refers to: it must hold this content
                if (files[i].Place == PlannedPlace.Free)
                    throw AutomationException.Failed($"It makes {files[i].Name} with other content than '{earlier.By}' does. Convert the two to different folders, or give their files different names with an option.");
                report.Add(ConversionNotes.Changed($"{files[i].Name} is the one '{earlier.By}' makes, which differs from this file's."));
                continue;
            }
            write.Add((paths[i], data, files[i].Place));
            made.Add((files[i].Name, hash));
            CheckCap(_bytes + (bytes += data.LongLength));
        }
        _output.CheckPlaces([.. write.Select(w => w.Path)], _sources, [.. write.Select(w => w.Place)]);

        var result = new Result(source, file.ArchivePath, format, Outcome.Converted, null) { Bytes = bytes, Made = write.Count, Findings = Attached(source, file, report) };
        if (_keepGoing)
        {
            // one that cannot be written takes only its own files back
            result = result with { Files = Written(NewOutput(), write, shared) };
        }
        else
        {
            _pending.Add(new Pending(_results.Count, write));
            result = result with { Files = shared };
        }
        _results.Add(result);
        _bytes += bytes;
        foreach (var (name, hash) in made) _made[name] = (source.ShownAs, hash);
    }

    /// <summary>Checks the size of everything so far. A batch that is all or nothing ends here.</summary>
    private void CheckCap(long bytes)
    {
        _overCap = !_keepGoing && bytes > _maxBytes;
        _output.CheckSize(bytes);
    }

    private static List<WrittenFile> Written(OutputFiles output, IReadOnlyList<(string Path, byte[] Data, PlannedPlace Place)> files, IReadOnlyList<WrittenFile> shared) =>
        [.. files.Select(f => output.Write(f.Path, f.Data, f.Place)), .. shared];

    private static IReadOnlyList<Finding> Attached(Source source, FileInput file, IReadOnlyList<Finding> report) => [.. source.Findings, .. Finding.Attach(report, file, source.ShownAs)];

    private void Fail(Source source, FileInput? file, string? format, Exception ex)
    {
        string reason = ex is AutomationException or AssetFormatException or InvalidDataException or IOException or UnauthorizedAccessException
            ? ex.Message : $"Converting failed with {ex.GetType().Name}: {ex.Message}";
        bool fileError = ex is AutomationException { ExitCode: ExitCodes.FileError } or UnauthorizedAccessException || (ex is IOException && ex is not EndOfStreamException);
        _results.Add(new Result(source, file?.ArchivePath, format, Outcome.Failed, reason) { IsFileError = fileError, Findings = source.Findings });
    }

    // ── the report ──────────────────────────────────────────────────────────

    private CommandResult Report(int sources)
    {
        int Count(Outcome outcome) => _results.Count(r => r.Outcome == outcome);
        var converted = _results.Where(r => r.Outcome == Outcome.Converted).ToList();
        var failed = _results.Where(r => r.Outcome == Outcome.Failed).ToList();
        var json = new JsonObject
        {
            ["path"] = JsonOutput.Path(_arguments.Path("path")!),
            ["target"] = _target,
            ["dryRun"] = _dryRun,
            ["sources"] = sources,
            ["converted"] = converted.Count,
            ["skipped"] = Count(Outcome.Skipped),
            ["failed"] = failed.Count,
        };
        if (Count(Outcome.NotWritten) is > 0 and var kept) json["notWritten"] = kept;
        json["total"] = converted.Sum(r => r.Made);
        json["bytes"] = converted.Sum(r => r.Bytes);
        json["results"] = new JsonArray([.. _results.OrderBy(r => r.Outcome).ThenBy(r => r.Source.Index).Select(ToJson)]);
        int exit = failed.Count == 0 ? ExitCodes.Success : failed.TrueForAll(r => r.IsFileError) ? ExitCodes.FileError : ExitCodes.Failed;
        return new CommandResult(json, WriteText, exit);
    }

    private static JsonObject ToJson(Result result)
    {
        var json = new JsonObject { ["name"] = result.Source.ShownAs };
        if (result.Archive is not null) json["archive"] = JsonOutput.Path(result.Archive);
        json["format"] = result.Format;
        json["status"] = result.Outcome switch { Outcome.Converted => "converted", Outcome.Skipped => "skipped", Outcome.NotWritten => "notWritten", _ => "failed" };
        if (result.Reason is not null) json["reason"] = result.Reason;
        json["files"] = new JsonArray([.. result.Outcome == Outcome.Converted ? result.Files.Select(f => f.ToJson()) : []]);
        if (result.Outcome == Outcome.Converted) ConvertCommand.AddResultErrors(json, result.Findings);
        json["findings"] = new JsonArray([.. result.Findings.Select(f => f.ToJson())]);
        return json;
    }

    private static void WriteText(JsonObject json, TextWriter output)
    {
        bool dryRun = json["dryRun"]!.GetValue<bool>();
        foreach (var result in json["results"]!.AsArray().OfType<JsonObject>())
        {
            string status = result["status"]!.ToString() switch { "notWritten" => "Not written", "failed" => "Failed", "skipped" => "Skipped", _ => dryRun ? "Would convert" : "Converted" };
            output.WriteLine($"{status} {TextOutput.Clean(result["name"]!.ToString())}{(result["archive"] is { } archive ? $" in {TextOutput.Clean(Path.GetFileName(archive.ToString()))}" : string.Empty)}{(result["reason"] is { } reason ? $": {TextOutput.Clean(reason.ToString())}" : string.Empty)}");
            foreach (var file in result["files"]!.AsArray().OfType<JsonObject>()) output.WriteLine($"  {ConvertCommand.FileLine(file, dryRun)}");
            TextOutput.WriteFindings(result["findings"]!.AsArray(), output);
            if (ConvertCommand.ResultErrors(result) is { } errors) output.WriteLine($"  {errors}");
        }
        string kept = json["notWritten"] is { } count ? $", {count} not written" : string.Empty;
        string nothing = dryRun ? "; nothing was written (--dry-run)" : json["notWritten"] is not null ? "; nothing was written (--keep-going writes the rest)" : string.Empty;
        output.WriteLine($"{json["converted"]} converted, {json["skipped"]} skipped, {json["failed"]} failed{kept}: {json["total"]} {(json["total"]!.GetValue<int>() == 1 ? "file" : "files")}, {json["bytes"]} bytes{nothing}.");
    }
}
