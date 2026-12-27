using System.Text.RegularExpressions;

namespace Cairn.Automation.Findings;

/// <summary>
/// What a change to a file did to its findings. A finding is the same one when its rule, severity and message are; its place
/// may be another, and so may the line, frame, bone, key, material and other number its message counts it by, since a change
/// before it moves both. A repair that renames something changes the messages that quote the name: in the formats that are
/// not text, where a place is no line, a finding of the same rule at the same place is then still the same one.
/// </summary>
/// <param name="Added">Those only the new content has.</param>
/// <param name="Removed">Those only the old content had.</param>
public sealed partial record FindingChanges(IReadOnlyList<Finding> Added, IReadOnlyList<Finding> Removed)
{
    /// <summary>The new findings that are errors.</summary>
    public IReadOnlyList<Finding> AddedErrors => [.. Added.Where(f => f.Severity == Severity.Error)];

    /// <summary>Compares the findings of a file before and after a change, each as often as it occurs.</summary>
    public static FindingChanges Between(IReadOnlyList<Finding> before, IReadOnlyList<Finding> after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        List<Finding> added = Without(after, before), removed = Without(before, after);
        // worded anew at the same place
        foreach (var finding in added.ToList())
        {
            int same = removed.FindIndex(r => SamePlace(r, finding));
            if (same < 0) continue;
            removed.RemoveAt(same);
            added.Remove(finding);
        }
        return new FindingChanges(added, removed);
    }

    /// <summary>What two findings have in common when they are the same one.</summary>
    internal static string KeyOf(Finding finding) => $"{finding.Code}|{finding.Severity}|{Place().Replace(finding.Message, "$1 #")}";

    /// <summary>True when a finding is at a line of a text, which another finding can take over.</summary>
    internal static bool IsAtLine(Finding finding) => finding.Location?["line"] is not null;

    /// <summary>True for two findings of one rule at one place of a file that has no lines.</summary>
    internal static bool SamePlace(Finding one, Finding other) =>
        one.Code == other.Code && one.Severity == other.Severity && one.Location is { } location && !IsAtLine(one) && JsonNode.DeepEquals(location, other.Location);

    private static List<Finding> Without(IReadOnlyList<Finding> findings, IReadOnlyList<Finding> others)
    {
        var left = others.CountBy(KeyOf, StringComparer.Ordinal).ToDictionary(StringComparer.Ordinal);
        var result = new List<Finding>();
        foreach (var finding in findings)
        {
            string key = KeyOf(finding);
            if (left.GetValueOrDefault(key) > 0) left[key]--;
            else result.Add(finding);
        }
        return result;
    }

    // "tick 480 (frame 3, 0.10 s)"; "keys 4 and 5"; "the file has 3" counts the materials that "material 2" is one of
    [GeneratedRegex(@"\btick -?\d+ \([^)]*\)|\b(line|frame|row|bones?|keys?|keyframe|section|material|slot|submesh|LOD|batch|vertex|triangle|face|record|sphere|point|entry|the file has) -?\d+(?:\.\d+)?(?: and \d+)?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Place();
}
