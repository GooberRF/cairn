namespace Cairn.Automation.Catalog;

/// <summary>One command: its name, what it does and its arguments.</summary>
/// <param name="Name">What is typed after <c>cairn-cli</c>.</param>
/// <param name="Summary">What it does and when to use it, at most <see cref="MaxSummary"/> characters.</param>
/// <param name="Arguments">Its own arguments (<see cref="AllArguments"/> adds the shared ones).</param>
public sealed record CommandSpec(string Name, string Summary, IReadOnlyList<ArgumentSpec> Arguments)
{
    /// <summary>The longest <see cref="Summary"/>.</summary>
    public const int MaxSummary = 700;

    /// <summary>True when the command creates or changes files.</summary>
    public bool Writes { get; init; }

    /// <summary>True when the command looks assets up, so it takes <see cref="CommandCatalog.SessionArguments"/>.</summary>
    public bool ResolvesAssets { get; init; }

    /// <summary>How to ask for less, named when a result is cut to the character budget.</summary>
    public string NarrowHint { get; init; } = "Raise --max-chars to see everything.";

    /// <summary>False for a result that is never cut (the help).</summary>
    public bool Budgeted { get; init; } = true;

    /// <summary>
    /// The shared output arguments its help lists: not --max-chars where it does nothing. That is still taken, so that a
    /// caller can give it to every command.
    /// </summary>
    public IEnumerable<ArgumentSpec> OutputArguments => CommandCatalog.OutputArguments.Where(a => Budgeted || a.Name != "max-chars");

    /// <summary>The command's arguments, then the shared ones it takes.</summary>
    public IEnumerable<ArgumentSpec> AllArguments =>
        [.. Arguments, .. ResolvesAssets ? CommandCatalog.SessionArguments : [], .. CommandCatalog.OutputArguments];

    /// <summary>The usage line: "cairn-cli check &lt;path&gt; [options]".</summary>
    public string Usage
    {
        get
        {
            var parts = new List<string> { CommandCatalog.ProgramName, Name };
            foreach (var argument in Arguments.Where(a => a.Positional || a.Required))
                parts.Add(argument.Required ? argument.Usage : $"[{argument.Usage}]");
            parts.Add("[options]");
            return string.Join(' ', parts);
        }
    }
}
