namespace Cairn.Automation.Catalog;

/// <summary>What an argument's value is.</summary>
public enum ArgumentType
{
    Text,
    /// <summary>A file or folder; made absolute when it is read.</summary>
    Path,
    /// <summary>A whole number, checked against <see cref="ArgumentSpec.Min"/> and <see cref="ArgumentSpec.Max"/>.</summary>
    Integer,
    /// <summary>Present or not; takes no value.</summary>
    Flag,
    /// <summary>One of <see cref="ArgumentSpec.Choices"/>.</summary>
    Choice,
    /// <summary>A JSON text.</summary>
    Json,
    /// <summary>A number with a fraction. For the options of conversions only.</summary>
    Number,
    /// <summary>True or false. For the options of conversions only; an argument of a command is a <see cref="Flag"/>.</summary>
    Boolean,
}

/// <summary>One argument of a command. The parser, the help and its JSON form are all generated from it.</summary>
/// <param name="Name">The name without dashes ("max-chars").</param>
/// <param name="Type">What the value is.</param>
/// <param name="Summary">What it does, in a sentence or two.</param>
public sealed record ArgumentSpec(string Name, ArgumentType Type, string Summary)
{
    /// <summary>True for a value given by its place, not by <c>--name</c>.</summary>
    public bool Positional { get; init; }

    public bool Required { get; init; }

    /// <summary>True when the argument may be given several times.</summary>
    public bool Repeatable { get; init; }

    /// <summary>True when one value may hold several, separated by commas.</summary>
    public bool SplitCommas { get; init; }

    /// <summary>The value used when the argument is left out, or null.</summary>
    public string? Default { get; init; }

    /// <summary>The allowed values of a <see cref="ArgumentType.Choice"/>.</summary>
    public IReadOnlyList<string> Choices { get; init; } = [];

    public long? Min { get; init; }

    /// <summary>The greatest number allowed; without it, what fits in 32 bits.</summary>
    public long? Max { get; init; }

    /// <summary>What the help calls the value ("name", "folder"); null for the type's own word.</summary>
    public string? ValueName { get; init; }

    /// <summary>How the argument is written: <c>&lt;path&gt;</c>, <c>--limit &lt;n&gt;</c>, <c>--json</c>.</summary>
    public string Usage => Positional ? $"<{Name}>" : Type == ArgumentType.Flag ? $"--{Name}" : $"--{Name} <{ValueText}>";

    private string ValueText => ValueName ?? Type switch
    {
        ArgumentType.Path => "path",
        ArgumentType.Integer => "n",
        ArgumentType.Choice => string.Join('|', Choices),
        ArgumentType.Json => "json",
        _ => "text",
    };
}
