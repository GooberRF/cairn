using System.Globalization;

namespace Cairn.Cli;

/// <summary>
/// Cuts a result to the characters asked for. Only lists are cut, at their end and between items, so the result stays
/// valid and no value is broken. A result without a list to cut is printed whole, however long.
/// </summary>
public static class OutputBudget
{
    /// <summary>Kept free for the note about what was cut.</summary>
    private const int NoteRoom = 400;

    /// <summary>The list of what a command says beside its findings.</summary>
    private const string Notes = "notes";

    /// <summary>
    /// Shortens the largest lists of <paramref name="json"/> until it fits, the notes beside findings before any other, and
    /// then adds <c>truncated</c>, <c>total</c> (how many items the first list cut had, unless the command says, and not the
    /// notes), <c>cut</c> and <c>hint</c>.
    /// </summary>
    public static void Fit(JsonObject json, int maxChars, string hint)
    {
        ArgumentNullException.ThrowIfNull(json);
        int size = SizeOf(json);
        if (size <= maxChars) return;
        int target = Math.Max(0, maxChars - NoteRoom);
        var cut = new List<(string Name, JsonArray List, int Before)>();
        while (size > target && (NotesOfFindings(json) ?? Largest(json, string.Empty)) is { } found)
        {
            if (!cut.Any(c => ReferenceEquals(c.List, found.List))) cut.Add((found.Name, found.List, found.List.Count));
            // drop from the end as many items as it takes (each with its comma)
            for (int excess = size - target; excess > 0 && found.List.Count > 0;)
            {
                excess -= SizeOf(found.List[^1]) + 1;
                found.List.RemoveAt(found.List.Count - 1);
            }
            size = SizeOf(json);
        }
        if (cut.Count == 0) return;

        json["truncated"] = true;
        if (!json.ContainsKey("total")) json["total"] = cut.FirstOrDefault(c => c.Name != Notes, cut[0]).Before;
        if (json["returned"] is not null && json["entries"] is JsonArray entries && cut.Any(c => ReferenceEquals(c.List, entries)))
        {
            // a page that was cut goes on where it now ends
            json["returned"] = entries.Count;
            json["next"] = string.Create(CultureInfo.InvariantCulture, $"--offset {json["offset"]!.GetValue<int>() + entries.Count}");
        }
        json["cut"] = new JsonArray([.. cut.Select(c => (JsonNode)string.Create(CultureInfo.InvariantCulture, $"{c.Name}: {c.List.Count} of {c.Before} kept"))]);
        json["hint"] = hint;
    }

    /// <summary>The notes beside a list of findings, while there are both: they go first, as what is wrong matters more than what was not looked at.</summary>
    private static (string Name, JsonArray List)? NotesOfFindings(JsonObject json) =>
        json["findings"] is JsonArray { Count: > 0 } && json[Notes] is JsonArray { Count: > 0 } notes ? (Notes, notes) : null;

    private static int SizeOf(JsonNode? node) => node is null ? 4 : JsonOutput.Serialize(node).Length;

    /// <summary>The longest list; of a list with one item that holds a list itself, that inner one, so the item is not lost whole.</summary>
    private static (string Name, JsonArray List)? Largest(JsonNode? node, string name)
    {
        switch (node)
        {
            case JsonArray { Count: 1 } a when a[0] is JsonObject or JsonArray && Largest(a[0], name) is { } inner:
                return inner;
            case JsonArray { Count: > 0 } a:
                return (name, a);
            case JsonObject o:
                (string Name, JsonArray List)? best = null;
                int bestSize = 0;
                foreach (var (key, value) in o)
                {
                    if (value is not (JsonObject or JsonArray) || Largest(value, name.Length == 0 ? key : $"{name}.{key}") is not { } found) continue;
                    int size = SizeOf(found.List);
                    if (size > bestSize) (best, bestSize) = (found, size);
                }
                return best;
            default:
                return null;
        }
    }
}
