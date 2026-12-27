using System.Text.Json;
using Cairn.Automation.Writing;

namespace Cairn.Automation.Commands;

/// <summary><c>convert</c>: makes another format of a file, as its handler plans it.</summary>
public sealed class ConvertCommand : ICommand
{
    public string Name => "convert";

    public CommandResult Run(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var arguments = context.Arguments;
        var options = Options(arguments.Text("options"));
        if (ConvertBatch.IsAskedFor(arguments)) return ConvertBatch.Run(context, options);
        string path = arguments.Path("path")!;
        if (Directory.Exists(path)) throw AutomationException.Usage($"'{JsonOutput.Path(path)}' is a folder. Choose the files to convert with --entries or --filter; --filter * takes all that have the target.");

        var file = InputFiles.Open(context);
        var repeated = Repeated(file);
        var handler = context.Handlers.For(file);
        var conversions = handler?.Conversions(file) ?? [];
        if (conversions.Count == 0 && context.Handlers.ContainerFor(file) is not null && file.Container is null)
            throw AutomationException.Failed($"'{file.Name}' itself converts to nothing. Name one of its entries with --entry, or choose several with --entries or --filter.");
        var spec = Target(arguments.Required("to"), file, conversions);
        if (options is not null) OptionValues.Check(spec.Options, options);
        if (spec.Unavailable is { } why) throw AutomationException.Failed($"'{file.Name}' cannot be converted to {spec.Target} here: {why}");

        // before the work, which can take long
        string outPath = arguments.Path("out")!;
        string? game = context.Session.Game.Path;
        InstallGuard.Require(outPath, game);

        var plan = handler!.Convert(file, spec.Target, options, context.Session);
        bool dryRun = arguments.Flag("dry-run");
        if (plan.Files.Count == 0)
        {
            throw new AutomationException(ExitCodes.Failed, string.Join(" ", [$"Nothing in '{file.Name}' could be converted.", .. Reasons(plan.Report)]))
            {
                Result = Answer(file, handler, spec, dryRun, [], repeated, plan.Report),
            };
        }

        var output = new OutputFiles(game, arguments.Flag("overwrite"), arguments.LongNumber("max-output-bytes")!.Value, dryRun);
        if (plan.ForFolder is { } forFolder && IsFolder(outPath, Path.GetExtension(plan.Files[0].Name))) plan = plan with { Files = forFolder(outPath) };
        var places = Places(outPath, plan, spec);
        output.CheckPlaces(places, file.DiskPath ?? file.ArchivePath!, [.. plan.Files.Select(f => f.Place)]);
        output.CheckSize(plan.Files.Sum(f => f.Size ?? 0));
        // every file is made before the first is written: one that cannot be made leaves nothing behind
        var contents = new List<byte[]>();
        long bytes = 0;
        foreach (var planned in plan.Files)
        {
            contents.Add(planned.Data());
            output.CheckSize(bytes += contents[^1].LongLength);
        }
        var written = places.Select((path, i) => output.Write(path, contents[i], plan.Files[i].Place)).ToList();

        return new CommandResult(Answer(file, handler, spec, dryRun, written, repeated, AboutOutput(plan.Report, plan.Files, places)), WriteText);
    }

    /// <summary>The report with what is about a file the plan makes under the name it is written by, which <c>--out</c> can give.</summary>
    private static IReadOnlyList<Finding> AboutOutput(IReadOnlyList<Finding> report, IReadOnlyList<PlannedFile> files, IReadOnlyList<string> places)
    {
        var names = files.Zip(places).ToDictionary(p => p.First.Name, p => Path.GetFileName(p.Second), StringComparer.OrdinalIgnoreCase);
        return [.. report.Select(f => f.Output is { } output ? f with { Output = names[output] } : f)];
    }

    /// <summary>Counts the errors in the files made. They do not change the exit code, as in <c>check</c>, so the result says it.</summary>
    internal static void AddResultErrors(JsonObject json, IReadOnlyList<Finding> report)
    {
        if (report.Count(f => f.Output is not null && f.Severity == Severity.Error) is > 0 and var errors) json["resultErrors"] = errors;
    }

    /// <summary>The same as a line of text, or null when there are none.</summary>
    internal static string? ResultErrors(JsonObject json) => json["resultErrors"] is { } errors
        ? $"The result has {errors} {(errors.GetValue<int>() == 1 ? "error" : "errors")}: repair it with fix, or change the source, before using it." : null;

    /// <summary>The warning that the packfile or archive holds other entries with the name of this one, or none.</summary>
    private static IReadOnlyList<Finding> Repeated(FileInput file)
    {
        if (file.Container is not { } container) return [];
        List<ContainerEntry> copies = [.. container.Entries.Where(e => string.Equals(e.Name, file.Name, StringComparison.OrdinalIgnoreCase))];
        // an archive tells names apart by their case, and --entry may have named another than the one it is read by
        if (container.Find(copies[0].Name)?.Name != file.Name) copies.RemoveAll(e => e.Name != file.Name);
        return InputFiles.UsedCopy(container, copies, "converted").Findings;
    }

    private static JsonObject Answer(FileInput file, IFormatHandler handler, ConversionSpec spec, bool dryRun, IReadOnlyList<WrittenFile> written, IReadOnlyList<Finding> repeated, IReadOnlyList<Finding> report)
    {
        var json = new JsonObject { ["name"] = file.Name, ["format"] = handler.Id, ["target"] = spec.Target, ["lossy"] = spec.Lossy };
        AddFiles(json, dryRun, written);
        AddResultErrors(json, report);
        json["findings"] = new JsonArray([.. repeated.Concat(Finding.Attach(report, file)).Select(f => f.ToJson())]);
        return json;
    }

    /// <summary>Why a plan has no files: its errors, or without any all it says. A module's own code is named, and what to do follows.</summary>
    internal static IEnumerable<string> Reasons(IReadOnlyList<Finding> report)
    {
        var errors = report.Where(f => f.Severity == Severity.Error).ToList();
        return (errors.Count > 0 ? errors : report).Select(f =>
            (CommonRules.All.Any(r => r.Code == f.Code) ? string.Empty : f.Code + ": ") + f.Message + (f.Help is { Length: > 0 } help ? " " + help : string.Empty));
    }

    /// <summary>Adds what was written, or would be, as <c>convert</c> and <c>extract</c> both report it.</summary>
    internal static void AddFiles(JsonObject json, bool dryRun, IReadOnlyList<WrittenFile> files)
    {
        json["dryRun"] = dryRun;
        json["total"] = files.Count;
        json["bytes"] = files.Sum(f => f.Bytes);
        json["files"] = new JsonArray([.. files.Select(f => f.ToJson())]);
    }

    /// <summary>The same as text.</summary>
    internal static void WriteText(JsonObject json, TextWriter output)
    {
        bool dryRun = json["dryRun"]!.GetValue<bool>();
        foreach (var file in json["files"]!.AsArray().OfType<JsonObject>()) output.WriteLine(FileLine(file, dryRun));
        TextOutput.WriteFindings(json["findings"]!.AsArray(), output);
        output.WriteLine($"{json["total"]} {(json["total"]!.GetValue<int>() == 1 ? "file" : "files")}, {json["bytes"]} bytes{(dryRun ? "; nothing was written (--dry-run)" : string.Empty)}.");
        if (ResultErrors(json) is { } errors) output.WriteLine(errors);
    }

    /// <summary>What was done with one file: "Wrote C:/out/rock.dds (5592 bytes)".</summary>
    internal static string FileLine(JsonObject file, bool dryRun)
    {
        bool replaces = file["replaces"]!.GetValue<bool>();
        string did = file["reused"] is not null ? "Already there:" : dryRun ? replaces ? "Would replace" : "Would write" : replaces ? "Replaced" : "Wrote";
        return $"{did} {TextOutput.Clean(file["path"]!.ToString())} ({file["bytes"]} bytes)";
    }

    private static ConversionSpec Target(string to, FileInput file, IReadOnlyList<ConversionSpec> conversions)
    {
        if (conversions.Count == 0) throw AutomationException.Failed($"'{file.Name}' converts to nothing in this build.");
        return conversions.FirstOrDefault(c => string.Equals(c.Target, to.TrimStart('.'), StringComparison.OrdinalIgnoreCase))
            ?? throw AutomationException.Usage($"'{file.Name}' does not convert to '{to}'.{ReadOnlyNote(to)} Its targets are {string.Join(", ", conversions.Select(c => c.Target))}.");
    }

    // of other games, of exporters, and levels: no conversion makes them
    private static readonly HashSet<string> ReadOnlyFormats = new(StringComparer.OrdinalIgnoreCase)
        { "v3d", "vcm", "rfm", "rfc", "rfe", "vse", "vmu", "peg", "toc_group", "packfile", "cache", "cfl", "xff", "rfl", "ogz", "cgz" };

    /// <summary>A sentence for a target that is asked for and that no file converts to, because Cairn only reads the format; else nothing.</summary>
    internal static string ReadOnlyNote(string target) => ReadOnlyFormats.Contains(target.TrimStart('.'))
        ? $" .{target.TrimStart('.').ToLowerInvariant()} is a format that is read and converted from, never written." : string.Empty;

    private static JsonObject? Options(string? text)
    {
        if (text is null) return null;
        try { return JsonNode.Parse(text) as JsonObject ?? throw AutomationException.Usage("--options must be a JSON object, such as {\"name\": value}."); }
        catch (JsonException ex) { throw AutomationException.Usage($"--options is not JSON: {ex.Message}"); }
    }

    /// <summary>Whether <c>--out</c> names a folder, which need not exist, and not the file to write.</summary>
    private static bool IsFolder(string outPath, string extension) => Directory.Exists(outPath) || Path.EndsInDirectorySeparator(outPath)
        || (!File.Exists(outPath) && !Path.GetExtension(outPath).Equals(extension, StringComparison.OrdinalIgnoreCase));

    /// <summary>The full path of each file of the plan: in the folder <c>--out</c> names, or for a single file that path itself.</summary>
    private static IReadOnlyList<string> Places(string outPath, ConversionPlan plan, ConversionSpec spec)
    {
        string main = plan.Files[0].Name, extension = Path.GetExtension(main);
        if (!IsFolder(outPath, extension))
        {
            string shown = JsonOutput.Path(outPath);
            if (plan.Files.Count > 1) throw AutomationException.Usage($"The conversion to {spec.Target} makes {plan.Files.Count} files, so --out must be a folder, not the file '{shown}'.");
            if (!Path.GetExtension(outPath).Equals(extension, StringComparison.OrdinalIgnoreCase)) throw AutomationException.Usage($"'{shown}' is a file without the extension {extension}. Give a folder, or a file name that ends in {extension}.");
            if (SafeNames.Problem(Path.GetFileName(outPath)) is { } bad) throw AutomationException.Usage($"'{shown}' is not a file that can be written: {bad}.");
            return [outPath];
        }
        return PlacesInFolder(outPath, plan.Files, plan.Files.Count == 1 ? "Nothing was written. Name the file with --out." : "Nothing was written.");
    }

    /// <summary>The full path of each file in a folder.</summary>
    /// <param name="folder">The folder.</param>
    /// <param name="files">The files, whose names come from the source's: for an entry of a packfile they can be anything.</param>
    /// <param name="refused">What a refusal ends with.</param>
    /// <exception cref="AutomationException">A name cannot be written, or two files have one name (exit code 1).</exception>
    internal static IReadOnlyList<string> PlacesInFolder(string folder, IReadOnlyList<PlannedFile> files, string refused)
    {
        foreach (var file in files)
        {
            if (SafeNames.Problem(file.Name) is { } problem)
                throw AutomationException.Failed($"The conversion would write a file named '{file.Name}', which is refused: {problem}. {refused}");
        }
        if (files.GroupBy(f => f.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1) is { } twice)
            throw AutomationException.Failed($"The conversion would write two files named '{twice.Key}'. {refused}");
        return [.. files.Select(f => Path.Combine(folder, f.Name))];
    }
}
