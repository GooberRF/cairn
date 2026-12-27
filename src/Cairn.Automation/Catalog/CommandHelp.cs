using System.Text;

namespace Cairn.Automation.Catalog;

/// <summary>The help, generated from <see cref="CommandCatalog"/> as text and as JSON.</summary>
public static class CommandHelp
{
    private const int Width = 100;

    private static readonly (int Code, string Meaning)[] Exits =
    [
        (ExitCodes.Success, "success"),
        (ExitCodes.Failed, "the command ran and failed"),
        (ExitCodes.BadCommandLine, "bad command line"),
        (ExitCodes.FileError, "a file could not be read or written, or a path is outside the allowed folders, or the game folder is needed and not known"),
        (ExitCodes.FindingsFound, "check --fail-on found a finding at or above that severity"),
    ];

    /// <summary>The list of commands.</summary>
    public static string Overview()
    {
        var text = new StringBuilder();
        AppendWrapped(text, CommandCatalog.ProgramSummary, 0);
        text.Append("\nUsage: ").Append(CommandCatalog.ProgramName).Append(" <command> [arguments]\n\nCommands:\n");
        foreach (var command in CommandCatalog.All)
            AppendRow(text, command.Name, FirstSentence(command.Summary) + (command.Writes ? " Writes files." : string.Empty), 15);
        text.Append("\nExit codes:\n");
        foreach (var (code, meaning) in Exits) AppendRow(text, code.ToString(System.Globalization.CultureInfo.InvariantCulture), meaning, 15);
        text.Append("\nUse \"").Append(CommandCatalog.ProgramName).Append(" help <command>\" for a command's arguments.\n");
        return text.ToString();
    }

    /// <summary>One command and its arguments.</summary>
    public static string For(CommandSpec command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var text = new StringBuilder();
        text.Append("Usage: ").Append(command.Usage).Append("\n\n");
        AppendWrapped(text, command.Summary, 0);
        text.Append(command.Writes ? "\nThis command writes files.\n" : "\nThis command only reads.\n");
        AppendGroup(text, "Arguments", command.Arguments.Where(a => a.Positional));
        AppendGroup(text, "Options", command.Arguments.Where(a => !a.Positional));
        if (command.ResolvesAssets) AppendGroup(text, "Where assets are looked up", CommandCatalog.SessionArguments);
        AppendGroup(text, "Output", command.OutputArguments);
        return text.ToString();
    }

    /// <summary>The whole catalog, or one command of it, as data.</summary>
    public static JsonObject ToJson(CommandSpec? only = null)
    {
        var commands = only is null ? CommandCatalog.All : [only];
        return new JsonObject
        {
            ["program"] = CommandCatalog.ProgramName,
            ["summary"] = CommandCatalog.ProgramSummary,
            ["commands"] = new JsonArray([.. commands.Select(Json)]),
            ["assetLookupArguments"] = new JsonArray([.. CommandCatalog.SessionArguments.Select(Json)]),
            ["outputArguments"] = new JsonArray([.. (only?.OutputArguments ?? CommandCatalog.OutputArguments).Select(Json)]),
            ["exitCodes"] = new JsonArray([.. Exits.Select(e => new JsonObject { ["code"] = e.Code, ["meaning"] = e.Meaning })]),
        };
    }

    private static JsonObject Json(CommandSpec c) => new()
    {
        ["name"] = c.Name,
        ["summary"] = c.Summary,
        ["usage"] = c.Usage,
        ["writes"] = c.Writes,
        ["resolvesAssets"] = c.ResolvesAssets,
        ["arguments"] = new JsonArray([.. c.Arguments.Select(Json)]),
    };

    private static JsonObject Json(ArgumentSpec a)
    {
        var json = new JsonObject
        {
            ["name"] = a.Name,
            ["usage"] = a.Usage,
            ["type"] = a.Type.ToString().ToLowerInvariant(),
            ["summary"] = a.Summary,
        };
        if (a.Positional) json["positional"] = true;
        if (a.Required) json["required"] = true;
        if (a.Repeatable) json["repeatable"] = true;
        if (a.SplitCommas) json["commaSeparated"] = true;
        if (a.Default is { } value) json["default"] = value;
        if (a.Choices.Count > 0) json["choices"] = new JsonArray([.. a.Choices.Select(c => (JsonNode)c)]);
        if (a.Min is { } min) json["min"] = min;
        if (a.Max is { } max) json["max"] = max;
        return json;
    }

    private static void AppendGroup(StringBuilder text, string title, IEnumerable<ArgumentSpec> arguments)
    {
        var list = arguments.ToList();
        if (list.Count == 0) return;
        text.Append('\n').Append(title).Append(":\n");
        foreach (var a in list)
        {
            var notes = new List<string>();
            if (a.Required && !a.Positional) notes.Add("Required.");
            if (a.Repeatable) notes.Add("May be repeated.");
            if (a.Default is { } value) notes.Add($"Default: {value}.");
            AppendRow(text, a.Usage, string.Join(' ', [a.Summary, .. notes]), 28);
        }
    }

    /// <summary>"  name   text", the text wrapped in its own column; a name wider than the column gets its own line.</summary>
    private static void AppendRow(StringBuilder text, string name, string description, int column)
    {
        text.Append("  ").Append(name);
        if (name.Length + 4 > column) text.Append('\n').Append(' ', column);
        else text.Append(' ', column - name.Length - 2);
        AppendWrapped(text, description, column);
    }

    /// <summary>Appends words up to <see cref="Width"/> columns, the first line where the text stands and the others indented.</summary>
    private static void AppendWrapped(StringBuilder text, string words, int indent)
    {
        int at = indent;
        bool first = true;
        foreach (string word in words.Split(' '))
        {
            if (!first && at + 1 + word.Length > Width)
            {
                text.Append('\n').Append(' ', indent);
                at = indent;
                first = true;
            }
            if (!first) { text.Append(' '); at++; }
            text.Append(word);
            at += word.Length;
            first = false;
        }
        text.Append('\n');
    }

    private static string FirstSentence(string summary)
    {
        // the end of a sentence, not the dot of ".vpp" or "rock02.tga"
        int end = summary.IndexOf(". ", StringComparison.Ordinal);
        return end < 0 ? summary : summary[..(end + 1)];
    }
}
