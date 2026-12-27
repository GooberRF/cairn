using System.Globalization;
using Cairn.Workspace;

namespace Cairn.Automation.Writing;

/// <summary>A file a command wrote, or would write.</summary>
/// <param name="Path">Its full path.</param>
/// <param name="Bytes">Its size.</param>
/// <param name="Replaces">True when a file of that name was there.</param>
public sealed record WrittenFile(string Path, long Bytes, bool Replaces)
{
    /// <summary>True when the same file was there already and was left as it is.</summary>
    public bool Reused { get; init; }

    public JsonObject ToJson()
    {
        var json = new JsonObject { ["path"] = JsonOutput.Path(Path), ["bytes"] = Bytes, ["replaces"] = Replaces };
        if (Reused) json["reused"] = true;
        return json;
    }
}

/// <summary>
/// Writes the files of one <c>convert</c> or <c>extract</c>. The command first checks all of them with
/// <see cref="CheckPlaces(IReadOnlyList{string}, string, IReadOnlyList{PlannedPlace}?)"/> and <see cref="CheckSize"/>, so that a refused call has written nothing.
/// </summary>
/// <param name="gameFolder">The session's game folder, or null.</param>
/// <param name="overwrite">Whether files that exist may be replaced.</param>
/// <param name="maxBytes">The most bytes all files together may have.</param>
/// <param name="dryRun">Whether <see cref="Write"/> only says what it would write.</param>
public sealed class OutputFiles(string? gameFolder, bool overwrite, long maxBytes, bool dryRun)
{
    // how many files a message names
    private const int MaxNamed = 5;

    private readonly List<string> _created = [];
    private readonly List<string> _replaced = [];

    /// <summary>What a refusal says of the output: another sentence where a batch goes on with the next file.</summary>
    public string Refused { get; init; } = "Nothing was written.";

    /// <summary>Checks where the files go: not in the game's folder, not over the source, not over a file that is there.</summary>
    /// <param name="paths">The files' full paths.</param>
    /// <param name="source">The file they are made from, which is never written.</param>
    /// <param name="standing">How each file stands to what is there, when the conversion looked; null when all are <see cref="PlannedPlace.Ordinary"/>.</param>
    /// <exception cref="AutomationException">They may not be written there (exit code 4).</exception>
    public void CheckPlaces(IReadOnlyList<string> paths, string source, IReadOnlyList<PlannedPlace>? standing = null) =>
        CheckPlaces(paths, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { InstallGuard.RealPath(source) }, standing);

    /// <summary>The same for several sources.</summary>
    /// <param name="paths">The files' full paths.</param>
    /// <param name="realSources">The <see cref="InstallGuard.RealPath"/> of every file read, ignoring case; none is ever written.</param>
    /// <param name="standing">As above.</param>
    public void CheckPlaces(IReadOnlyList<string> paths, IReadOnlySet<string> realSources, IReadOnlyList<PlannedPlace>? standing = null)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(realSources);
        foreach (string folder in paths.Select(p => Path.GetDirectoryName(p) ?? p).Distinct(StringComparer.OrdinalIgnoreCase)) InstallGuard.Require(folder, gameFolder);
        if (paths.Where(Directory.Exists).ToList() is { Count: > 0 } folders)
            throw AutomationException.File($"There is a folder where a file would go: {Named(folders)}. {Refused}");
        var existing = paths.Where(File.Exists).ToList();
        if (existing.FirstOrDefault(p => realSources.Contains(InstallGuard.RealPath(p))) is { } same)
            throw AutomationException.File($"'{JsonOutput.Path(same)}' is {(realSources.Count == 1 ? "the source" : "one of the sources")}, which is never changed. {Refused} Choose another folder with --out.");
        // a file that is there with the same content, or is Cairn's own from before, is no clash
        existing = [.. paths.Where((p, i) => (standing?[i] ?? PlannedPlace.Ordinary) is PlannedPlace.Ordinary or PlannedPlace.Free && File.Exists(p))];
        if (!overwrite && existing.Count > 0)
            throw AutomationException.File($"{(existing.Count == 1 ? "A file exists" : string.Create(CultureInfo.InvariantCulture, $"{existing.Count:N0} files exist"))} already: {Named(existing)}. {Refused} Add --overwrite to replace, or choose another folder.");
    }

    /// <summary>Checks a size against the cap.</summary>
    /// <exception cref="AutomationException">It is larger (exit code 1).</exception>
    public void CheckSize(long bytes)
    {
        if (bytes > maxBytes)
            throw AutomationException.Failed(string.Create(CultureInfo.InvariantCulture, $"The output is larger than --max-output-bytes allows ({bytes:N0} bytes; at most {maxBytes:N0}). {Refused}"));
    }

    /// <summary>Writes one file, or only says what it would write.</summary>
    /// <exception cref="AutomationException">
    /// It cannot be written (exit code 4). The new files written before it are removed again.
    /// </exception>
    public WrittenFile Write(string path, byte[] data, PlannedPlace standing = PlannedPlace.Ordinary)
    {
        ArgumentNullException.ThrowIfNull(data);
        var file = new WrittenFile(path, data.LongLength, File.Exists(path));
        if (standing == PlannedPlace.Held && file.Replaces) return file with { Replaces = false, Reused = true };
        if (dryRun) return file;
        try
        {
            // looked at again: making the content can have taken a while
            if (file.Replaces && standing switch { PlannedPlace.Own => false, PlannedPlace.Ordinary => !overwrite, _ => true }) throw new IOException("a file of that name has appeared meanwhile");
            AtomicFile.WriteAllBytes(path, data);
            (file.Replaces ? _replaced : _created).Add(path);
            return file;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            foreach (string created in _created)
            {
                try { File.Delete(created); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
            string left = _replaced.Count == 0 ? "No file was left behind." : $"These had been replaced already: {Named(_replaced)}.";
            throw AutomationException.File($"'{JsonOutput.Path(path)}' could not be written: {ex.Message.TrimEnd('.')}. {left}", ex);
        }
    }

    private static string Named(IReadOnlyList<string> paths) =>
        string.Join(", ", paths.Take(MaxNamed).Select(JsonOutput.Path)) + (paths.Count > MaxNamed ? string.Create(CultureInfo.InvariantCulture, $" and {paths.Count - MaxNamed:N0} more") : string.Empty);
}
