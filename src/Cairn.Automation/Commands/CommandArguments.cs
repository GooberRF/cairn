using System.Globalization;

namespace Cairn.Automation.Commands;

/// <summary>
/// The arguments of one call, read by name. The parser has checked them against the <see cref="CommandSpec"/>, and what was
/// left out has the default the catalog gives. Asking for a name the command does not declare is a defect and throws.
/// </summary>
/// <param name="spec">The command.</param>
/// <param name="values">What was given: each argument's values in order.</param>
public sealed class CommandArguments(CommandSpec spec, IReadOnlyDictionary<string, IReadOnlyList<string>> values)
{
    private readonly Dictionary<string, ArgumentSpec> _arguments = spec.AllArguments.ToDictionary(a => a.Name, StringComparer.Ordinal);

    /// <summary>True when the command declares the argument.</summary>
    public bool Knows(string name) => _arguments.ContainsKey(name);

    /// <summary>True when the argument was given.</summary>
    public bool Has(string name) => _arguments.ContainsKey(Known(name)) && values.ContainsKey(name);

    /// <summary>True when the flag was given.</summary>
    public bool Flag(string name) => Has(name);

    /// <summary>The value, or its default, or null.</summary>
    public string? Text(string name) => values.TryGetValue(Known(name), out var given) ? given[^1] : _arguments[name].Default;

    /// <summary>The value of an argument that is required or has a default.</summary>
    public string Required(string name) => Text(name) ?? throw AutomationException.Usage($"{_arguments[name].Usage} is missing.");

    /// <summary>Every value of a repeatable argument.</summary>
    public IReadOnlyList<string> All(string name) => values.TryGetValue(Known(name), out var given) ? given : [];

    /// <summary>The number, or its default; null when it has neither.</summary>
    public int? Number(string name) => Text(name) is { } text ? int.Parse(text, CultureInfo.InvariantCulture) : null;

    /// <summary>The number of an argument whose <see cref="ArgumentSpec.Max"/> does not fit in 32 bits.</summary>
    public long? LongNumber(string name) => Text(name) is { } text ? long.Parse(text, CultureInfo.InvariantCulture) : null;

    /// <summary>The value as a full path, or null.</summary>
    public string? Path(string name) => Text(name) is { } text ? FullPath(text) : null;

    /// <summary>The values of a repeatable argument as full paths.</summary>
    public IReadOnlyList<string> Paths(string name) => [.. All(name).Select(FullPath)];

    private string Known(string name) =>
        _arguments.ContainsKey(name) ? name : throw new ArgumentException($"The command '{spec.Name}' declares no argument '{name}'.", nameof(name));

    private static string FullPath(string text)
    {
        try { return System.IO.Path.GetFullPath(text); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw AutomationException.Usage($"'{text}' is not a path: {ex.Message}");
        }
    }
}
