#if CAIRN_MODULE_TBL
using Cairn.Formats;
using Cairn.Tbl.Index;
using Cairn.Tbl.Linting;
using Cairn.Tbl.Model;
using Cairn.Tbl.Schema;
using Cairn.Tbl.Text;

namespace Cairn.Automation.Handlers;

/// <summary>Game tables (.tbl).</summary>
public sealed class TblHandler : ITextHandler
{
    // the index knows a table being edited by a key like this one, which no file on disk has
    private const string CheckedKey = "unsaved:cairn-cli";

    public string Id => "tbl";

    public string Title => "Table";

    public IReadOnlyList<string> Extensions { get; } = [".tbl"];

    public FormatCapabilities Capabilities => FormatCapabilities.Inspect | FormatCapabilities.Check | FormatCapabilities.Fix | FormatCapabilities.Text | FormatCapabilities.Save;

    public int Claim(FileInput file) => Extensions.Contains(file.Extension) ? Claims.ByName : Claims.NotMine;

    public TextContent ReadText(FileInput file)
    {
        var source = Decode(file);
        return Content(source, new LineMap(source.Text));
    }

    public JsonObject Inspect(FileInput file, Session session, DetailLevel detail)
    {
        var source = Decode(file);
        var schema = TblSchemaSet.Default.Find(file.Name);
        var table = TblDocument.Parse(source.Text, schema);
        var json = new JsonObject();
        Content(source, table.Lines).Describe(json);
        json["lines"] = table.Lines.LineCount;
        json["schema"] = schema?.ToString();
        if (schema is not null) json["title"] = schema.Title;
        if (schema?.AlpineSince is { } since) json["alpineSince"] = since;
        json["sections"] = table.Sections.Length;
        json["entries"] = table.Entries.Count();
        if (detail == DetailLevel.Brief) return json;

        json["sectionList"] = new JsonArray([.. table.Sections.Select(s =>
        {
            var section = new JsonObject { ["name"] = SectionName(s), ["line"] = table.Lines.LineOf(s.Span.Start), ["entries"] = s.Entries.Length };
            if (s.IsIgnored) section["ignored"] = true;
            return section;
        })]);
        if (detail != DetailLevel.Full) return json;

        json["entryList"] = new JsonArray([.. table.Entries.Select(e => new JsonObject
        {
            ["section"] = SectionName(e.Section),
            ["name"] = e.Name,
            ["line"] = table.Lines.LineOf(e.NameSpan.Start),
        })]);
        json["references"] = JsonOutput.Array(TblValueRoles.All(table).Where(r => r.Role == TblValueRole.File)
            .Select(r => r.Name).Distinct(StringComparer.OrdinalIgnoreCase));
        return json;
    }

    public bool CanChange(FileInput file) => Extensions.Contains(file.Extension);

    public EncodedText Encode(string name, string text, FileInput? replaces)
    {
        var before = replaces is null ? null : Decode(replaces);
        // a new table is the game's own encoding, as in the window
        return Encode(name, before, text, before?.Encoding ?? TblFileEncoding.Ansi);
    }

    public byte[] Fix(FileInput file, int finding, int fix, Session session)
    {
        var (source, _, problems) = Lint(file, session);
        var problem = problems[finding];
        var (text, encoding) = TblQuickFixes.Apply(source.Text, source.Encoding, problem, TblQuickFixes.For(problem)[fix]);
        var encoded = Encode(file.Name, source, text, encoding);
        // a suggested name can come from a table in another encoding
        if (encoded.Unencodable.Count > 0) throw AutomationException.Failed($"The repair writes characters that {encoded.Encoding} cannot hold: {string.Join(' ', encoded.Unencodable)}.");
        return encoded.Data;
    }

    public IReadOnlyList<Finding> Check(FileInput file, Session session)
    {
        var (_, table, problems) = Lint(file, session);
        return
        [
            .. problems.Select(d =>
            {
                var (line, column) = table.Lines.PositionOf(d.Span.Start);
                return new Finding(d.Code, Severities.From(d.Severity), d.Message)
                {
                    Help = d.Help,
                    Location = new JsonObject { ["line"] = line, ["column"] = column },
                    Fixes = [.. TblQuickFixes.For(d).Select((f, i) => new FindingFix($"{i}", f.Title))],
                };
            }),
        ];
    }

    private static (TblTextFile Source, TblDocument Table, IReadOnlyList<TblDiagnostic> Problems) Lint(FileInput file, Session session)
    {
        var source = Decode(file);
        var schema = TblSchemaSet.Default.Find(file.Name);
        var table = TblDocument.Parse(source.Text, schema);
        var index = session.Tables;
        var context = TblLintContext.ForTable(session.ResolverFor(file), index, session.HasAssetSources, source.Encoding, source.LineEnding);
        // before the table joins the index, so the answer kept for its name is the same whichever file is checked first
        context = context with { StockMissing = session.StockTableReferences.Missing(file.Name, session.Game.Path, session.Resolver, context with { Encoding = null }) };
        if (context.Index is null) return (source, table, TblLinter.Lint(table, schema, context));

        // as in the window: the table's own names count, in place of those of the copy the game would load
        index.Update(new TblSource(CheckedKey, file.Name, string.Empty, TblSourceKind.OpenDocument), table);
        try { return (source, table, TblLinter.Lint(table, schema, context)); }
        finally { index.Remove(CheckedKey); }
    }

    public IReadOnlyList<string> CheckNotes(FileInput file, IReadOnlyList<Finding> findings, Session session)
    {
        var notes = new List<string>();
        if (TblSchemaSet.Default.Find(file.Name) is null)
            notes.Add($"'{file.Name}' is not a table Cairn has a schema for, so its sections and fields were not checked, only its syntax.");
        // a packfile is nowhere to look by itself: what a table in it names and it lacks is mostly in the game
        if (!session.HasAssetSources)
        {
            notes.Add("Tables: names of files and of entries in other tables were not checked, because there is no game folder and no search folder. Give --game-dir or --search.");
            return notes;
        }
        bool noGame = session.Game.Path is null;
        if (session.Tables.Sources.Count == 0)
            notes.Add($"Tables: names of entries in other tables were not checked, because {(noGame ? "there is no game folder, and the search folders hold no tables" : "the game folder and the search folders hold no tables")}.");
        if (noGame)
            notes.Add("Tables: there is no game folder, so a file or name reported as not found may be in the game. Give --game-dir.");
        return notes;
    }

    public IReadOnlyList<RuleInfo> Rules { get; } = [.. TblRules.All.Select(r => new RuleInfo(r.Code, r.Title, Severities.From(r.Severity), r.Help))];

    private static EncodedText Encode(string name, TblTextFile? before, string text, TblFileEncoding encoding)
    {
        text = TblLinter.KeepCommentsClosed(before?.Text, text, TblSchemaSet.Default.Find(name));
        return new EncodedText(TblTextFiles.Encode(text, encoding), TblTextFiles.Describe(encoding), TblTextFiles.Unencodable(text, encoding));
    }

    private static TblTextFile Decode(FileInput file)
    {
        if (file.Size > TblTextFiles.MaxFileBytes) throw new AssetFormatException($"'{file.Name}' is too large for a table ({file.Size:N0} bytes; at most {TblTextFiles.MaxFileBytes:N0}).");
        return TblTextFiles.Decode(file.ReadAll());
    }

    private static TextContent Content(TblTextFile source, LineMap map)
    {
        // a line holds no line break but its own
        string Line(int line) => source.Text[map.StartOf(line)..(line < map.LineCount ? map.StartOf(line + 1) : source.Text.Length)].TrimEnd('\r', '\n');
        return new TextContent(source.Text, source.EncodingName, source.LineEnding.ToString().ToUpperInvariant(), source.HasMixedLineEndings,
            [.. Enumerable.Range(1, map.LineCount).Select(Line)]);
    }

    private static string? SectionName(TblSection section) => section.HasHeader ? "#" + section.Name : null;
}
#endif
