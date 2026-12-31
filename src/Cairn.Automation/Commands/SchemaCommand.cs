#if CAIRN_MODULE_TBL
using System.Collections.Immutable;
using Cairn.Tbl.Schema;
#endif

namespace Cairn.Automation.Commands;

/// <summary><c>schema</c>: what a game table or an animated texture holds, or the tables and formats there are.</summary>
public sealed class SchemaCommand : ICommand
{
    public string Name => "schema";

    public CommandResult Run(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        string? filter = context.Arguments.Text("filter"), name = context.Arguments.Text("table");
#if CAIRN_MODULE_ATX
        if (name is not null && AtxSchemaOutput.IsMeant(name)) return new CommandResult(AtxSchemaOutput.Json(filter), WriteTable);
#endif
#if CAIRN_MODULE_TBL
        return name is null ? Tables(filter) : Table(name, filter);
#else
        throw AutomationException.Failed("This build has no tables module, so it has no table schemas.");
#endif
    }

#if CAIRN_MODULE_TBL
    private static CommandResult Table(string name, string? filter)
    {
        var table = TblSchemaSet.Default.Find(name) ?? TblSchemaSet.Default.Find(name + ".tbl")
            ?? throw AutomationException.Failed($"Cairn has no schema for a table named '{name}'. Use schema without a table to list those it has.");

        var fields = table.Sections.SelectMany(s => Matching(Fields(s), filter)).ToList();
        var json = Head(table);
        if (table.Doc is not null) json["doc"] = table.Doc;
        if (table.Aliases.Length > 0) json["aliases"] = JsonOutput.Array(table.Aliases);
        if (table.AlpineNotes is not null) json["alpineNotes"] = table.AlpineNotes;
        // Alpine Faction's option tables are lines in any order
        if (table.IsAlpineLines) json["anyOrder"] = true;
        json["sections"] = new JsonArray([.. table.Sections.Select(Json)]);
        json["total"] = fields.Count;
        // one list for all sections: a list cut to the budget then loses its end, not a section's middle
        json["fields"] = new JsonArray([.. fields]);
        return new CommandResult(json, WriteTable);
    }

    private static CommandResult Tables(string? filter)
    {
        var tables = TblSchemaSet.Default.Tables.Where(t => InputFiles.Matches(filter, t.ToString()) || InputFiles.Matches(filter, t.Title))
            .OrderBy(t => t.ToString(), StringComparer.OrdinalIgnoreCase).ToList();
        var json = new JsonObject { ["total"] = tables.Count, ["tables"] = new JsonArray([.. tables.Select(Head)]) };
#if CAIRN_MODULE_ATX
        var atx = AtxSchemaOutput.Head();
        if (InputFiles.Matches(filter, atx["format"]!.ToString()) || InputFiles.Matches(filter, atx["title"]!.ToString())) json["formats"] = new JsonArray(atx);
#endif
        return new CommandResult(json, WriteTables);
    }

    private static JsonObject Head(TblTableSchema table)
    {
        var json = new JsonObject { ["table"] = table.ToString(), ["title"] = table.Title };
        if (table.AlpineSince is not null) json["alpineSince"] = table.AlpineSince;
        if (table.EditorOnly) json["editorOnly"] = true;
        return json;
    }

    private static JsonObject Json(TblSectionSchema section)
    {
        var json = new JsonObject { ["name"] = SectionName(section), ["required"] = section.Required };
        if (section.Repeat) json["repeat"] = true;
        if (section.Layout != TblSectionLayout.Fields) json["layout"] = section.Layout.ToString().ToLowerInvariant();
        if (section.Entry is not null) json["entry"] = section.Entry;
        if (section.Defines is not null) json["defines"] = section.Defines;
        if (section.Key is not null) json["key"] = section.Key;
        if (section.End is not null) json["end"] = section.End;
        if (section.MaxEntries is { } most) json["maxEntries"] = most;
        if (section.MatrixSize is { } size) json["size"] = size;
        if (section.FreeOrder) json["anyOrder"] = true;
        if (section.Doc is not null) json["doc"] = section.Doc;
        return json;
    }

    /// <summary>The fields whose name or section matches, with the fields read under each.</summary>
    private static IEnumerable<JsonObject> Matching(IEnumerable<JsonObject> fields, string? filter)
    {
        int under = int.MaxValue;
        foreach (var field in fields)
        {
            int level = field["level"]?.GetValue<int>() ?? 0;
            if (level > under)
            {
                yield return field;
                continue;
            }
            bool matches = InputFiles.Matches(filter, field["name"]!.ToString()) || InputFiles.Matches(filter, field["section"]?.ToString() ?? string.Empty);
            under = matches ? level : int.MaxValue;
            if (matches) yield return field;
        }
    }

    /// <summary>A section's fields in reading order, each before the fields read under it.</summary>
    private static IEnumerable<JsonObject> Fields(TblSectionSchema section) =>
        Walk(section, section.Fields, null, 0)
            .Concat(section.Columns.Select((c, i) => Value(section, c, FormattableString.Invariant($"column {i + 1}"))))
            .Concat(section.MatrixHeader is { } header ? [Value(section, header, "header and row names")] : [])
            .Concat(section.MatrixCell is { } cell ? [Value(section, cell, "cell")] : []);

    private static IEnumerable<JsonObject> Walk(TblSectionSchema section, ImmutableArray<TblFieldSchema> fields, TblFieldSchema? parent, int level) =>
        fields.SelectMany(f => Walk(section, f.Children, f, level + 1).Prepend(Json(section, f, parent, level)));

    /// <summary>A value that is known by its place, not by a marker.</summary>
    private static JsonObject Value(TblSectionSchema section, TblFieldSchema value, string name)
    {
        var json = new JsonObject { ["section"] = SectionName(section), ["name"] = name };
        AddType(json, value);
        if (value.Doc is not null) json["doc"] = value.Doc;
        return json;
    }

    private static JsonObject Json(TblSectionSchema section, TblFieldSchema field, TblFieldSchema? parent, int level)
    {
        var json = new JsonObject { ["section"] = SectionName(section), ["name"] = field.Name };
        if (parent is not null)
        {
            json["under"] = parent.Name;
            json["level"] = level;
        }
        AddType(json, field);
        json["required"] = field.Required;
        if (field.Repeat) json["repeat"] = true;
        if (field.CountFrom is not null) json["countFrom"] = field.CountFrom;
        if (field.When is not null) json["when"] = field.When;
        if (field.ChildrenOnlyIfTrue) json["childrenWhen"] = "true";
        else if (field.ChildrenWhen is not null) json["childrenWhen"] = field.ChildrenWhen;
        if (field.Syntax is not null) json["syntax"] = field.Syntax;
        if (field.AlpineSince is not null) json["alpineSince"] = field.AlpineSince;
        if (field.EditorOnly) json["editorOnly"] = true;
        if (field.Items.Length > 0) json["parts"] = Parts(field.Items);
        if (field.Rows.Length > 0) json["rows"] = Parts(field.Rows);
        if (field.Doc is not null) json["doc"] = field.Doc;
        return json;
    }

    private static JsonArray Parts(ImmutableArray<TblFieldSchema> parts) => new([.. parts.Select(p =>
    {
        var json = new JsonObject();
        AddType(json, p);
        if (p.Doc is not null) json["doc"] = p.Doc;
        return json;
    })]);

    private static void AddType(JsonObject json, TblFieldSchema field)
    {
        json["type"] = field.TypeName;
        if (field.ElementType is { } element) json["of"] = element.ToString().ToLowerInvariant();
        if (field.FileKind is not null) json["file"] = field.FileKind;
        if (field.NameSuffix is not null) json["nameSuffix"] = field.NameSuffix;
        if (field.RefKind is not null) json["ref"] = field.RefKind;
        if (field.Values.Length > 0)
        {
            json["values"] = JsonOutput.Array(field.Values);
            if (!field.Strict) json["otherValues"] = true;
        }
        if (field.Min is { } min) json["min"] = min;
        if (field.Max is { } max) json["max"] = max;
        if (field.MaxLength is { } length) json["maxLength"] = length;
        if (field.MaxCount is { } count) json["maxCount"] = count;
        if (field.Unit is not null) json["unit"] = field.Unit;
        if (field.Default is not null) json["default"] = field.Default;
    }

    private static string? SectionName(TblSectionSchema section) => section.IsRoot ? null : section.Name;

    private static void WriteTables(JsonObject json, TextWriter output)
    {
        foreach (var table in json["tables"]!.AsArray().OfType<JsonObject>()) output.WriteLine($"{table["table"],-24}  {Title(table)}");
        foreach (var format in (json["formats"]?.AsArray() ?? []).OfType<JsonObject>()) output.WriteLine($"{format["format"],-24}  {Title(format)}");
    }
#endif

    private static string Title(JsonObject table) =>
        $"{table["title"]}{(table["alpineSince"] is { } since ? $" (Alpine Faction {since})" : "")}{(table["editorOnly"] is null ? "" : " (level editor only)")}";

    private static void WriteTable(JsonObject json, TextWriter output)
    {
        output.WriteLine($"{json["table"] ?? json["format"]}: {Title(json)}");
        if (json["doc"] is { } doc) output.WriteLine(doc);
        if (json["anyOrder"] is not null) output.WriteLine("The options may come in any order.");
        var fields = json["fields"]!.AsArray().OfType<JsonObject>().ToLookup(f => f["section"]?.ToString());
        foreach (var section in json["sections"]!.AsArray().OfType<JsonObject>())
        {
            string? name = section["name"]?.ToString();
            output.WriteLine();
            output.WriteLine($"{name ?? "(no section header)"}  {Facts(section, "name", "doc")}");
            if (section["doc"] is { } about) output.WriteLine($"  {about}");
            foreach (var field in fields[name])
            {
                string margin = new(' ', 2 + 2 * (field["level"]?.GetValue<int>() ?? 0));
                output.WriteLine($"{margin}{field["name"]}  {Facts(field, "section", "name", "under", "level", "doc", "parts", "rows")}");
                foreach (string list in (string[])["parts", "rows"])
                    foreach (var (part, i) in (field[list]?.AsArray() ?? []).OfType<JsonObject>().Select((p, i) => (p, i)))
                        output.WriteLine($"{margin}    {(list == "parts" ? "value" : "row value")} {i + 1}: {Facts(part, "doc")}{(part["doc"] is { } what ? $" - {what}" : "")}");
                if (field["doc"] is { } help) output.WriteLine($"{margin}    {help}");
            }
        }
    }

    /// <summary>"file, kind texture, required": what an object says besides the keys named.</summary>
    private static string Facts(JsonObject json, params string[] without) => string.Join(", ", json.Where(p => !without.Contains(p.Key) && p.Value is not null).Select(p => p.Key switch
    {
        "type" => p.Value!.ToString(),
        "required" => p.Value!.GetValue<bool>() ? "required" : "optional",
        "of" => $"of {p.Value}",
        "file" => $"kind {p.Value}",
        "ref" => $"names a {p.Value}",
        "entry" => $"entries start at {p.Value}",
        "defines" => $"defines {p.Value} names",
        "end" => $"ends at {p.Value}",
        "childrenWhen" => $"fields under it only when {(p.Value!.ToString() == "known" ? "the value is one of those listed" : p.Value)}",
        "when" => p.Value!.ToString(),
        "values" => "one of: " + string.Join(" | ", p.Value!.AsArray()),
        "otherValues" => "or others",
        "alpineSince" => $"Alpine Faction {p.Value}",
        "anyOrder" => "any order",
        "editorOnly" => "level editor only",
        "repeat" => "may repeat",
        _ => $"{p.Key} {p.Value}",
    }));
}
