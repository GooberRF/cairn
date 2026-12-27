namespace Cairn.Automation.Findings;

/// <summary>A repair that needs no person to choose anything.</summary>
/// <param name="Id">
/// A handler gives its number among the finding's repairs, "0" for the first. <see cref="Finding.Attach"/> puts the finding's
/// id before it ("TBL105@weapons.tbl:412:9/0"), which is what <c>check</c> prints and <c>fix --fix</c> takes.
/// </param>
/// <param name="Title">What it does ("Set to 1").</param>
public sealed record FindingFix(string Id, string Title);

/// <summary>
/// One problem found in a file: the same shape for every format. A handler fills in what its linter says; the file,
/// the packfile and the id are added by <see cref="Attach"/>.
/// </summary>
/// <param name="Code">The rule's stable code ("TBL105").</param>
/// <param name="Severity">How serious it is.</param>
/// <param name="Message">What is wrong, in a sentence.</param>
public sealed record Finding(string Code, Severity Severity, string Message)
{
    /// <summary>What to do about it, or null.</summary>
    public string? Help { get; init; }

    /// <summary>
    /// Where it is, or null for the whole file. The keys depend on the format: line and column for text, bone and key
    /// for clips, node for meshes, section, material and face for effects, glyph for fonts, entry for packfiles.
    /// Null values are left out.
    /// </summary>
    public JsonObject? Location { get; init; }

    /// <summary>The repairs that need no person.</summary>
    public IReadOnlyList<FindingFix> Fixes { get; init; } = [];

    /// <summary>What a person has to do or choose, one line each ("Locate the missing file: rock02.tga").</summary>
    public IReadOnlyList<string> Manual { get; init; } = [];

    /// <summary>The file, or the entry of <see cref="Archive"/>: its name, or its path below the folder being checked.</summary>
    public string File { get; init; } = string.Empty;

    /// <summary>
    /// For what the rules of a format find in a file a conversion makes: that file's name. <see cref="Attach"/> then names it
    /// in place of the source, so that <c>fix</c> takes the ids. Null for everything else.
    /// </summary>
    public string? Output { get; init; }

    /// <summary>The packfile or archive that holds <see cref="File"/>, or null for a loose file.</summary>
    public string? Archive { get; init; }

    /// <summary>
    /// The code, the file's name and the location ("TBL105@weapons.tbl:412:9"), with "#2" and so on for more of the same
    /// in one file. The same for unchanged content, so one call can name what another reported. A call that looks at a
    /// folder has the path below it in place of the name ("TBL105@mod/weapons.tbl:412:9"), so that no two are alike.
    /// </summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The findings of one file with <see cref="File"/>, <see cref="Archive"/>, <see cref="Id"/> and the ids of the repairs filled in.</summary>
    /// <param name="findings">What the handler reported, in its order.</param>
    /// <param name="file">The file they are about.</param>
    /// <param name="shownAs">What <see cref="File"/> says; the file's name when null.</param>
    /// <param name="idName">What the ids call the file; its name when null.</param>
    /// <param name="seen">The ids given so far, for a call that looks at several files.</param>
    public static IReadOnlyList<Finding> Attach(IEnumerable<Finding> findings, FileInput file, string? shownAs = null, string? idName = null, Dictionary<string, int>? seen = null)
    {
        ArgumentNullException.ThrowIfNull(findings);
        ArgumentNullException.ThrowIfNull(file);
        seen ??= new Dictionary<string, int>(StringComparer.Ordinal);
        var result = new List<Finding>();
        foreach (var finding in findings)
        {
            var parts = new List<string> { $"{finding.Code}@{finding.Output ?? idName ?? file.Name}" };
            if (finding.Location is { } location) parts.AddRange(location.Where(p => p.Value is not null).Select(p => p.Value!.ToString()));
            string plain = string.Join(':', parts), id = plain;
            // a name can end in "#2" itself
            for (int count = seen.GetValueOrDefault(plain) + 1; !seen.TryAdd(id, 1); count++)
                id = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{plain}#{seen[plain] = count}");
            result.Add(finding with
            {
                File = finding.Output ?? shownAs ?? file.Name,
                Archive = finding.Output is null ? file.ArchivePath : null,
                Id = id,
                Fixes = [.. finding.Fixes.Select(f => f with { Id = $"{id}/{f.Id}" })],
            });
        }
        return result;
    }

    /// <summary>
    /// The findings in the order a list shows them: the worst first, else as they come. A misspelt field gives two of them, and
    /// the repair that corrects it ("Change to $Sticky:") goes before the one that would put the field in a second time
    /// ("Insert $Sticky:"), which is anchored higher up.
    /// </summary>
    public static IReadOnlyList<Finding> ForList(IEnumerable<Finding> findings)
    {
        const string Insert = "Insert ", Change = "Change to ";
        var list = findings.OrderByDescending(f => f.Severity).ToList();
        // where the last repair that inserts a field is, and for each finding the place it goes to
        var inserts = new Dictionary<(string? Archive, string File, Severity Severity, string Field), int>();
        var places = new Dictionary<Finding, int>(ReferenceEqualityComparer.Instance);
        for (int i = 0; i < list.Count; i++)
        {
            var finding = list[i];
            places[finding] = (2 * i) + 1;
            if (finding.Fixes is not [{ Title: var title }]) continue;
            if (title.StartsWith(Insert, StringComparison.Ordinal)) inserts[(finding.Archive, finding.File, finding.Severity, title[Insert.Length..])] = i;
            else if (title.StartsWith(Change, StringComparison.Ordinal) && inserts.TryGetValue((finding.Archive, finding.File, finding.Severity, title[Change.Length..]), out int at)) places[finding] = 2 * at;
        }
        return [.. list.OrderBy(f => places[f])];
    }

    /// <summary>The finding as the output shows it; what is empty is left out.</summary>
    public JsonObject ToJson()
    {
        var json = new JsonObject
        {
            ["id"] = Id,
            ["code"] = Code,
            ["severity"] = Severity.ToText(),
            ["message"] = Message,
        };
        if (!string.IsNullOrEmpty(Help)) json["help"] = Help;
        json["file"] = File;
        if (Archive is not null) json["archive"] = JsonOutput.Path(Archive);
        if (Location is not null)
        {
            var location = new JsonObject();
            foreach (var (key, value) in Location) if (value is not null) location[key] = value.DeepClone();
            if (location.Count > 0) json["location"] = location;
        }
        if (Fixes.Count > 0) json["fixes"] = new JsonArray([.. Fixes.Select(f => new JsonObject { ["id"] = f.Id, ["title"] = f.Title })]);
        if (Manual.Count > 0) json["manual"] = JsonOutput.Array(Manual);
        return json;
    }
}
