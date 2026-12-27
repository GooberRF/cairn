#if CAIRN_MODULE_VPP
using Cairn.Vpp.Facts;
#endif

namespace Cairn.Automation.Handlers;

/// <summary>
/// What the packfile module can say about any file, whichever handler it belongs to: the type's name, the one-line
/// summary of its list and the facts of its details pane. Without that module there is nothing to say.
/// </summary>
public static class FileFacts
{
    /// <summary>The type's name ("Targa image"; "RF2 level" in a Red Faction II group): the packfile module's for the extension, else the handler's, else "VER file".</summary>
    public static string TypeName(FileInput file, IFormatHandler? handler)
    {
        ArgumentNullException.ThrowIfNull(file);
#if CAIRN_MODULE_VPP
        // Red Faction II has names of its own for the extensions the games share
        if (file.Container is VppContainer { Package.Rf2: not null }) return VppFileTypes.Describe(file.Name, rf2: true).DisplayName;
        return VppFileTypes.Find(file.Name)?.DisplayName ?? handler?.Title ?? VppFileTypes.Describe(file.Name).DisplayName;
#else
        return handler?.Title ?? (file.Extension.Length > 1 ? $"{file.Extension[1..].ToUpperInvariant()} file" : "File");
#endif
    }

    /// <summary>"1024x1024, 32-bit, RLE compressed"; "" when there is nothing to say. Never throws. Times are in UTC.</summary>
    public static string OneLine(FileInput file)
    {
        ArgumentNullException.ThrowIfNull(file);
#if CAIRN_MODULE_VPP
        // UTC, so the output is the same on every machine
        var line = VppInfo.Summarize(file.Name, file.Open, file.Size, TimeZoneInfo.Utc);
        return line.ToolTip ?? string.Empty;
#else
        return string.Empty;
#endif
    }

    /// <summary>The label and value rows of the details pane as an object, with "warnings" when there are any; null when the module is not in this build.</summary>
    public static JsonObject? Sheet(FileInput file, Session session)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(session);
#if CAIRN_MODULE_VPP
        var sheet = VppFacts.Describe(file.Name, file.Open, file.Size, new VppFactsContext((file.Container as VppContainer)?.Package, session.ResolverFor(file)));
        var json = Rows(sheet.Rows.Select(r => (r.Label, r.Value)));
        if (sheet.Warnings.Length > 0) json["warnings"] = JsonOutput.Array(sheet.Warnings);
        return json;
#else
        return null;
#endif
    }

    /// <summary>Label and value rows as an object; a label that repeats gets " (2)" and so on.</summary>
    public static JsonObject Rows(IEnumerable<(string Label, string Value)> rows)
    {
        var json = new JsonObject();
        foreach (var (label, value) in rows)
        {
            string key = label;
            for (int n = 2; json.ContainsKey(key); n++) key = $"{label} ({n})";
            json[key] = value;
        }
        return json;
    }
}
