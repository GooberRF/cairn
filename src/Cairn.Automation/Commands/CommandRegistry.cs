namespace Cairn.Automation.Commands;

/// <summary>What runs each command of the catalog, one line per command (a test checks that none is missing).</summary>
public static class CommandRegistry
{
    public static IReadOnlyList<ICommand> All { get; } =
    [
        new InfoCommand(),
        new ListCommand(),
        new InspectCommand(),
        new CheckCommand(),
        new ResolveCommand(),
        new ReadCommand(),
        new ConversionsCommand(),
        new WriteCommand(),
        new FixCommand(),
        new ConvertCommand(),
        new ExtractCommand(),
#if CAIRN_MODULE_VPP
        new PackCommand(),
#else
        new UnavailableCommand("pack"),
#endif
        new RulesCommand(),
        new SchemaCommand(),
        new HelpCommand(),
    ];

    /// <summary>What runs this command.</summary>
    public static ICommand For(CommandSpec spec) => All.First(c => c.Name == spec.Name);
}

/// <summary>A command of the catalog that this build cannot run, for want of its module.</summary>
public sealed class UnavailableCommand(string name) : ICommand
{
    public string Name => name;

    public CommandResult Run(CommandContext context) => throw AutomationException.Failed($"The command '{name}' is not available in this build.");
}
