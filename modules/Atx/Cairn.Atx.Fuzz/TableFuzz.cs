using Cairn.Atx.Editing;
using Cairn.Atx.Linting;
using Cairn.Atx.Model;
using Cairn.Atx.Parsing;
using Cairn.Atx.Schema;

namespace Cairn.Atx.Fuzz;

/// <summary>
/// Random edits of the sections that are single tables, in documents with comments, unknown keys, odd values
/// and odd section orders: an edit changes what it is asked to and nothing else, and every quick fix of the
/// linter leaves a file that can still be read.
/// </summary>
public static class TableFuzz
{
    private static readonly string[] OddValues =
        ["true", "0", "-1", "1e9", "nan", "\"\"", "\"#FF8000\"", "123456", "\"b.atx\"", "[1, 2]", "{ a = 1 }", "\"n.tga\"", "\"ff8000\"", "0.5"];

    public static void Run(int iterations)
    {
        for (int seed = 1; seed <= iterations; seed++)
        {
            var random = new Random(seed * 7919);
            string text = Document(random);
            for (int step = 0; step < 6; step++) text = Edit(random, text, seed);
            QuickFixes(text, seed);
            Convert(text, seed);
        }
    }

    private static T Pick<T>(Random random, IReadOnlyList<T> from) => from[random.Next(from.Count)];

    private static string Document(Random random)
    {
        string eol = random.Next(3) == 0 ? "\r\n" : "\n";
        var parts = new List<string>();
        foreach (var scope in AtxSchema.TableScopes.Where(_ => random.Next(2) == 0))
        {
            var lines = new List<string>();
            if (random.Next(5) == 0) lines.Add("# above " + scope);
            lines.Add(AtxSchema.SectionText(scope) + (random.Next(6) == 0 ? "  # beside" : string.Empty));
            foreach (var key in AtxSchema.KeysOf(scope).Where(_ => random.Next(2) == 0).OrderBy(_ => random.Next()))
            {
                if (random.Next(8) == 0) lines.Add("# about " + key.Name);
                lines.Add($"{key.Name} = {(random.Next(3) == 0 ? Pick(random, OddValues) : Value(random, key).ToToml())}{(random.Next(8) == 0 ? " # note" : string.Empty)}");
            }
            if (random.Next(5) == 0) lines.Add("odd_" + scope + " = 1");
            parts.Add(string.Join(eol, lines) + eol);
        }
        for (int i = random.Next(3); i >= 0; i--) parts.Add($"[[frame]]{eol}file = \"f{i}.tga\"{eol}");
        if (random.Next(4) == 0) parts = [.. parts.OrderBy(_ => random.Next())];
        string text = string.Join(random.Next(5) == 0 ? string.Empty : eol, parts);
        return random.Next(6) == 0 ? text.TrimEnd() : text;
    }

    private static AtxValue Value(Random random, AtxKeyInfo key) => key.Kind switch
    {
        AtxValueKind.Boolean => AtxValue.Boolean(random.Next(2) == 0),
        AtxValueKind.Integer => AtxValue.Integer(random.Next(0, 5)),
        AtxValueKind.Number => AtxValue.Real(random.Next(4) == 0 ? key.Default!.Value.Fraction
            : Math.Round(key.Minimum!.Value + (random.NextDouble() * (key.Maximum!.Value - key.Minimum.Value)), 3)),
        AtxValueKind.Color => AtxValue.Color(new AtxColor((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256))),
        _ => AtxValue.String(key.Options is { } options ? Pick(random, options).Token : Pick(random, (string[])["x.tga", "y_n.tga", "z.dds"])),
    };

    private static string Edit(Random random, string text, int seed)
    {
        var scope = Pick(random, AtxSchema.TableScopes);
        var key = Pick(random, AtxSchema.KeysOf(scope));
        int what = random.Next(10);
        var editor = AtxEditor.Create(text);
        var value = Value(random, key);
        bool sets = what < 6, removesTable = what == 9;
        string op = sets ? $"set {scope}.{key.Name} = {value}" : what < 8 ? $"remove {scope}.{key.Name}" : what == 8 ? $"add {scope}" : $"remove {scope}";
        string after = (sets ? editor.SetTableValue(scope, key.Name, value) : what < 8 ? editor.RemoveTableKey(scope, key.Name)
            : what == 8 ? editor.AddTable(scope) : editor.RemoveTable(scope)).Apply(text);

        Program.Cases++;
        var (was, now) = (AtxParser.Parse(text), AtxParser.Parse(after));
        if (now.HasSyntaxErrors || now.Model is null)
        {
            Program.Report("TABLE-UNREADABLE", now.Diagnostics.FirstOrDefault()?.Message ?? "no model", text, op, seed);
            return text;
        }
        foreach (var other in AtxSchema.TableScopes)
        {
            foreach (var k in AtxSchema.KeysOf(other))
            {
                string? before = Written(was, other, k.Name), written = Written(now, other, k.Name);
                bool target = other == scope && (removesTable || (what != 8 && k.Name == key.Name));
                if (!target && before != written)
                    Program.Report("TABLE-OTHER-KEY", $"{other}.{k.Name}: {before ?? "-"} became {written ?? "-"}", text, op, seed);
                else if (target && sets && !AtxSchema.IsDefault(scope, key.Name, value) && written != value.ToToml())
                    Program.Report("TABLE-NOT-SET", $"{written ?? "-"} is there", text, op, seed);
                else if (target && !sets && written is not null)
                    Program.Report("TABLE-NOT-REMOVED", $"{written} is there", text, op, seed);
            }
            if (!(removesTable && other == scope) && was.Model!.Table(other).UnknownKeys.Count != now.Model.Table(other).UnknownKeys.Count)
                Program.Report("TABLE-UNKNOWN-KEY", $"a key of {other} that is not known came or went", text, op, seed);
        }
        if (!was.Model!.Frames.Select(f => f.EffectiveFile).SequenceEqual(now.Model.Frames.Select(f => f.EffectiveFile)))
            Program.Report("TABLE-FRAMES", "the frames changed", text, op, seed);
        if (sets && Written(now, scope, key.Name) is not null && Comments(text) != Comments(after))
            Program.Report("TABLE-COMMENT", "a comment went", text, op, seed);
        return after;
    }

    private static string? Written(AtxParseResult parse, AtxKeyScope scope, string key) =>
        parse.SyntaxMap.TableKeys(scope).TryGetValue(key, out var entry) ? entry.ValueSpan.GetText(parse.Text) : null;

    private static int Comments(string text) => text.Split('\n').Count(l => l.Contains("# ", StringComparison.Ordinal));

    private static void QuickFixes(string text, int seed)
    {
        foreach (var finding in AtxLinter.Analyze(AtxParser.Parse(text)))
        {
            foreach (var fix in finding.QuickFixes.Where(f => f.Kind == QuickFixKind.Edit))
            {
                Program.Cases++;
                string after = fix.Apply().Apply(text);
                var parse = AtxParser.Parse(after);
                if (parse.HasSyntaxErrors) Program.Report("TABLE-FIX-UNREADABLE", finding.Message, text, fix.Title, seed);
                else if (after == text) Program.Report("TABLE-FIX-NOTHING", finding.Message, text, fix.Title, seed);
                else if (AtxLinter.Analyze(parse).Count(d => d.Code == finding.Code && d.Key == finding.Key && d.Scope == finding.Scope && d.FrameIndex == finding.FrameIndex)
                    >= AtxLinter.Analyze(AtxParser.Parse(text)).Count(d => d.Code == finding.Code && d.Key == finding.Key && d.Scope == finding.Scope && d.FrameIndex == finding.FrameIndex))
                    Program.Report("TABLE-FIX-STAYS", $"{finding.Code} {finding.Message}", text, fix.Title, seed);
            }
        }
    }

    private static void Convert(string text, int seed)
    {
        Program.Cases++;
        string after = AtxEditor.Create(text).Normalize().Apply(text);
        var (was, now) = (AtxParser.Parse(text), AtxParser.Parse(after));
        if (now.Model is null || !now.IsCanonical) { Program.Report("TABLE-CONVERT-FORM", "not in the standard layout", text, "convert", seed); return; }
        foreach (var scope in AtxSchema.TableScopes)
        {
            if (was.Model!.Table(scope).IsPresent != now.Model.Table(scope).IsPresent
                || AtxSchema.KeysOf(scope).Any(k => Written(was, scope, k.Name) != Written(now, scope, k.Name)))
                Program.Report("TABLE-CONVERT-VALUE", $"{scope} changed", text, "convert", seed);
        }
        if (Comments(text) != Comments(after)) Program.Report("TABLE-CONVERT-COMMENT", "a comment came or went", text, "convert", seed);
    }
}
