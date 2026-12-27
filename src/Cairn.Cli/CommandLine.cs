using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cairn.Formats.Text;

namespace Cairn.Cli;

/// <summary>A parsed command line.</summary>
public sealed record CommandCall(CommandSpec Command, CommandArguments Arguments);

/// <summary>
/// The parser, driven by the catalog: <c>--name value</c>, <c>--name=value</c>, flags without a value, and the values that
/// go by their place. <c>--</c> ends the options.
/// </summary>
public static partial class CommandLine
{
    private static readonly string[] HelpFlags = ["--help", "-h", "-?"];

    /// <exception cref="AutomationException">The command line is wrong (exit code 2).</exception>
    public static CommandCall Parse(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        // "cairn-cli", "cairn-cli --help" and "cairn-cli --json" are the help; "cairn-cli check --help" that of check
        int optionsEnd = args.ToList().IndexOf("--");
        bool help = args.Take(optionsEnd < 0 ? args.Count : optionsEnd).Any(HelpFlags.Contains);
        if (args.Count == 0 || args[0].StartsWith('-'))
        {
            if (args.Count == 0 || help || args[0] == "--json") return Parse(["help", .. args.Where(a => !HelpFlags.Contains(a))]);
            throw AutomationException.Usage($"The command comes first, before {args[0]}. Use \"{CommandCatalog.ProgramName} help\" to see the commands.");
        }
        var command = CommandCatalog.Find(args[0]) ?? throw HelpCommand.Unknown(args[0]);
        if (help) return Parse(["help", command.Name, .. args.Contains("--json") ? (string[])["--json"] : []]);

        var byName = command.AllArguments.Where(a => !a.Positional).ToDictionary(a => a.Name, StringComparer.Ordinal);
        var positional = new Queue<ArgumentSpec>(command.Arguments.Where(a => a.Positional));
        var values = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        bool options = true;
        for (int i = 1; i < args.Count; i++)
        {
            string arg = args[i];
            if (options && arg == "--")
            {
                options = false;
            }
            else if (options && arg.StartsWith("--", StringComparison.Ordinal))
            {
                int equals = arg.IndexOf('=', StringComparison.Ordinal);
                string name = equals < 0 ? arg[2..] : arg[2..equals];
                if (!byName.TryGetValue(name, out var spec)) throw UnknownOption(command, name, byName.Keys);
                if (spec.Type == ArgumentType.Flag)
                {
                    if (equals >= 0) throw Wrong(command, $"--{name} takes no value.");
                    Add(command, values, spec, "true");
                }
                else if (equals >= 0) Add(command, values, spec, arg[(equals + 1)..]);
                else if (i + 1 < args.Count && !args[i + 1].StartsWith("--", StringComparison.Ordinal)) Add(command, values, spec, args[++i]);
                else throw Wrong(command, $"--{name} needs a value: {spec.Usage}. Write --{name}=VALUE for one that starts with --.");
            }
            else if (options && arg.Length > 1 && arg[0] == '-' && !char.IsAsciiDigit(arg[1]))
            {
                throw UnknownOption(command, arg.TrimStart('-'), byName.Keys);
            }
            else
            {
                if (!positional.TryDequeue(out var spec)) throw Wrong(command, $"There is one value too many: '{arg}'.");
                Add(command, values, spec, arg);
            }
        }
        if (command.Arguments.FirstOrDefault(a => a.Required && !values.ContainsKey(a.Name)) is { } missing)
            throw Wrong(command, $"{missing.Usage} is missing.");
        return new CommandCall(command, new CommandArguments(command, values.ToDictionary(v => v.Key, v => (IReadOnlyList<string>)v.Value, StringComparer.Ordinal)));
    }

    private static void Add(CommandSpec command, Dictionary<string, List<string>> values, ArgumentSpec spec, string value)
    {
        string label = spec.Positional ? spec.Usage : "--" + spec.Name;
        if (!values.TryGetValue(spec.Name, out var list)) values[spec.Name] = list = [];
        else if (!spec.Repeatable && spec.Type != ArgumentType.Flag) throw Wrong(command, $"{label} may be given only once.");
        string[] parts = spec.SplitCommas ? value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : [value];
        if (parts.Length == 0 || parts.Any(string.IsNullOrWhiteSpace)) throw Wrong(command, $"{label} is empty.");
        foreach (string part in parts) list.Add(Checked(command, spec, label, part));
    }

    /// <summary>The value when it is of the argument's type (a choice in the catalog's spelling), else a usage error.</summary>
    private static string Checked(CommandSpec command, ArgumentSpec spec, string label, string value)
    {
        switch (spec.Type)
        {
            case ArgumentType.Integer:
                long min = spec.Min ?? int.MinValue, max = spec.Max ?? int.MaxValue;
                if (long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long number) && number >= min && number <= max) return value;
                string range = (spec.Min, spec.Max) switch
                {
                    ({ } low, { } high) => string.Create(CultureInfo.InvariantCulture, $" from {low} to {high}"),
                    ({ } low, null) => string.Create(CultureInfo.InvariantCulture, $" of at least {low}"),
                    _ => string.Empty,
                };
                throw Wrong(command, $"{label} must be a whole number{range}, not '{value}'.");
            case ArgumentType.Choice:
                return spec.Choices.FirstOrDefault(c => string.Equals(c, value, StringComparison.OrdinalIgnoreCase))
                    ?? throw Wrong(command, $"{label} must be one of {string.Join(", ", spec.Choices)}, not '{value}'.");
            case ArgumentType.Json:
                try { using var _ = JsonDocument.Parse(value); }
                // half of a character that takes two is no text to parse
                catch (Exception ex) when (ex is JsonException or ArgumentException) { throw Wrong(command, $"{label} is not JSON: {ex.Message}{LostQuotes(command, value)}"); }
                return value;
            default:
                return value;
        }
    }

    /// <summary>What to do when a value looks like JSON whose quotes the shell took out; else nothing.</summary>
    private static string LostQuotes(CommandSpec command, string value) => value.Contains('"') || !UnquotedName().IsMatch(value) ? string.Empty
        : " It looks like JSON without its quotes, which Windows PowerShell 5.1 and the Command Prompt take out: write \\\" for each quote inside, and in PowerShell \\u0020 for each space."
            + (command.Arguments.Any(a => a.Name == "text-file") ? " Or give the whole new text in a file with --text-file." : string.Empty);

    // [{start:1 or {mips: (the Command Prompt leaves single quotes in)
    [GeneratedRegex(@"^\s*'?\s*\[?\s*\{\s*[A-Za-z]\w*\s*:")]
    private static partial Regex UnquotedName();

    private static AutomationException UnknownOption(CommandSpec command, string name, IEnumerable<string> known)
    {
        string? close = EditDistance.Closest(name, known);
        return Wrong(command, $"{command.Name} has no option '--{name}'." + (close is null ? string.Empty : $" Did you mean --{close}?"));
    }

    private static AutomationException Wrong(CommandSpec command, string message) =>
        AutomationException.Usage($"{message} Use \"{CommandCatalog.ProgramName} help {command.Name}\" to see its arguments.");
}
