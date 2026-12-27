namespace Cairn.Automation.Writing;

/// <summary>A repair that was applied.</summary>
/// <param name="Id">The id <c>check</c> gave it before any change.</param>
/// <param name="Title">What it did.</param>
public sealed record AppliedRepair(string Id, string Title);

/// <summary>What repairs made of a file; nothing is written yet.</summary>
/// <param name="File">The file with its new content.</param>
/// <param name="Before">The findings before the first repair.</param>
/// <param name="After">The findings after the last.</param>
/// <param name="Applied">The repairs applied, in the order they were.</param>
/// <param name="NotApplied">The findings or repairs asked for that were not, each with the reason.</param>
public sealed record RepairResult(FileInput File, IReadOnlyList<Finding> Before, IReadOnlyList<Finding> After, IReadOnlyList<AppliedRepair> Applied, IReadOnlyList<(string Id, string Reason)> NotApplied);

/// <summary>
/// Applies repairs of any format one at a time, each to what the one before made and to a fresh check of that, as the
/// window does. After each, its finding must be gone and no error may be new.
/// </summary>
public static class Repairs
{
    /// <summary>A repair still to be applied.</summary>
    /// <param name="Id">Its id before any change.</param>
    /// <param name="Finding">The place of its finding among the current ones.</param>
    /// <param name="Title">Its title.</param>
    /// <param name="Fix">Its place among the finding's repairs.</param>
    private sealed record Wanted(string Id, int Finding, string Title, int Fix);

    /// <summary>Applies the repairs named, or those of every finding with one of the codes.</summary>
    /// <param name="handler">The file's handler.</param>
    /// <param name="file">The file.</param>
    /// <param name="ids">Ids of repairs, or of findings that offer one repair only.</param>
    /// <param name="codes">Rule codes.</param>
    /// <param name="session">Where assets are looked up.</param>
    /// <exception cref="AutomationException">An id has no repair that needs no person, or a repair did not do what it says (exit code 1); an id leaves the choice open (2).</exception>
    public static RepairResult Apply(IFormatHandler handler, FileInput file, IReadOnlyList<string> ids, IReadOnlyList<string> codes, Session session)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(codes);
        var before = Finding.Attach(handler.Check(file, session), file);
        var notApplied = new List<(string Id, string Reason)>();
        var wanted = Named(before, ids, file);
        for (int i = 0; i < before.Count; i++)
        {
            var finding = before[i];
            if (!codes.Contains(finding.Code, StringComparer.OrdinalIgnoreCase)) continue;
            if (finding.Fixes.Count == 1) wanted.Add(new Wanted(finding.Fixes[0].Id, i, finding.Fixes[0].Title, 0));
            else notApplied.Add((finding.Id, finding.Fixes.Count == 0 ? NoRepair(finding) : $"It offers several repairs: choose one with --fix ({Choices(finding)})."));
        }

        var applied = new List<AppliedRepair>();
        var now = before;
        while (wanted.Count > 0)
        {
            // from the end, so that what is still to do keeps its place where it can
            var next = wanted.MaxBy(w => w.Finding)!;
            wanted.Remove(next);
            var changed = Apply(handler, file, now, next, session);
            applied.Add(new AppliedRepair(next.Id, next.Title));
            wanted = Follow(wanted, now, changed.Findings, next, notApplied);
            (file, now) = changed;
        }
        return new RepairResult(file, before, now, applied, notApplied);
    }

    private static List<Wanted> Named(IReadOnlyList<Finding> findings, IReadOnlyList<string> ids, FileInput file)
    {
        var wanted = new List<Wanted>();
        foreach (string id in ids.Distinct(StringComparer.Ordinal))
        {
            var match = findings.SelectMany((f, i) => f.Fixes.Select((x, n) => new Wanted(x.Id, i, x.Title, n))).FirstOrDefault(w => w.Id == id);
            if (match is null)
            {
                int at = findings.ToList().FindIndex(f => f.Id == id);
                if (at < 0) throw AutomationException.Failed($"'{file.Name}' has no finding or repair '{id}' now. Nothing was written. Use check to see the ids it has.");
                var finding = findings[at];
                if (finding.Fixes.Count == 0) throw AutomationException.Failed($"'{id}' cannot be repaired by the program. {NoRepair(finding)} Nothing was written.");
                if (finding.Fixes.Count > 1) throw AutomationException.Usage($"'{id}' offers several repairs: name one of {Choices(finding)}.");
                match = new Wanted(finding.Fixes[0].Id, at, finding.Fixes[0].Title, 0);
            }
            if (wanted.Any(w => w.Id == match.Id)) continue;
            if (wanted.Any(w => w.Finding == match.Finding)) throw AutomationException.Usage($"Two repairs are named for one finding, '{findings[match.Finding].Id}'. Name one.");
            wanted.Add(match);
        }
        return wanted;
    }

    private static string NoRepair(Finding finding) =>
        finding.Manual.Count > 0 ? "It needs a person: " + string.Join(' ', finding.Manual) : "No repair is offered for it: edit the file.";

    private static string Choices(Finding finding) => string.Join(", ", finding.Fixes.Select(f => $"{f.Id} \"{f.Title}\""));

    private static (FileInput File, IReadOnlyList<Finding> Findings) Apply(IFormatHandler handler, FileInput file, IReadOnlyList<Finding> findings, Wanted repair, Session session)
    {
        var next = FileInput.FromMemory(file.DiskPath!, handler.Fix(file, repair.Finding, repair.Fix, session));
        var after = Finding.Attach(handler.Check(next, session), next);
        var changes = FindingChanges.Between(findings, after);
        var repaired = findings[repair.Finding];
        string key = FindingChanges.KeyOf(repaired);
        // where a place is no line, one that is only worded differently is still there too
        bool stays = after.Count(f => FindingChanges.KeyOf(f) == key) >= findings.Count(f => FindingChanges.KeyOf(f) == key)
            || (repaired.Location is not null && !FindingChanges.IsAtLine(repaired) && after.Count(f => f.Code == repaired.Code) >= findings.Count(f => f.Code == repaired.Code));
        string? wrong = stays ? "its finding is still there"
            : changes.AddedErrors is { Count: > 0 } errors ? $"it adds an error: {errors[0].Code}, {errors[0].Message.TrimEnd('.')}"
            : null;
        return wrong is null ? (next, after) : throw new AutomationException(ExitCodes.Failed, $"The repair {repair.Id} (\"{repair.Title}\") did not do what it should: {wrong}. Nothing was written.")
        {
            Result = new JsonObject { ["failedFix"] = repair.Id, ["added"] = new JsonArray([.. changes.Added.Select(f => f.ToJson())]) },
        };
    }

    /// <summary>Finds the findings of the repairs still to do among those of the changed file.</summary>
    private static List<Wanted> Follow(IReadOnlyList<Wanted> wanted, IReadOnlyList<Finding> before, IReadOnlyList<Finding> after, Wanted done, List<(string Id, string Reason)> notApplied)
    {
        var left = new List<Wanted>();
        foreach (var repair in wanted)
        {
            string key = FindingChanges.KeyOf(before[repair.Finding]);
            List<int> Alike(IReadOnlyList<Finding> findings, int except) => [.. Enumerable.Range(0, findings.Count).Where(i => i != except && FindingChanges.KeyOf(findings[i]) == key)];
            List<int> old = Alike(before, done.Finding), now = Alike(after, -1);
            // as many as there were: they are the same in the same order; else only one that has not moved is known again
            int at = old.Count == now.Count ? now[old.IndexOf(repair.Finding)] : now.Find(i => after[i].Id == before[repair.Finding].Id, -1);
            // none like it: it may quote a name that was changed
            if (now.Count == 0) at = after.ToList().FindIndex(f => FindingChanges.SamePlace(f, before[repair.Finding]));
            int fix = at < 0 ? -1 : after[at].Fixes.ToList().FindIndex(f => f.Title == repair.Title);
            if (fix >= 0) left.Add(repair with { Finding = at, Fix = fix });
            else notApplied.Add((repair.Id, now.Count == 0 && at < 0 ? $"Its finding is gone already: {done.Id} removed it too."
                : at < 0 ? $"Its finding cannot be told from others like it after {done.Id}. Run check and fix again."
                : $"It is no longer offered after {done.Id}. Run check and fix again."));
        }
        return left;
    }

    private static int Find(this List<int> list, Predicate<int> match, int otherwise)
    {
        int at = list.FindIndex(match);
        return at < 0 ? otherwise : list[at];
    }
}
