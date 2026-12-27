using Cairn.Formats.Text;

namespace Cairn.Automation.Commands;

/// <summary><c>help</c>: the catalog, as text or data.</summary>
public sealed class HelpCommand : ICommand
{
    public string Name => "help";

    public CommandResult Run(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var only = context.Arguments.Text("command") is { } name ? CommandCatalog.Find(name) ?? throw Unknown(name) : null;
        return new CommandResult(CommandHelp.ToJson(only), (_, output) => output.Write(only is null ? CommandHelp.Overview() : CommandHelp.For(only)));
    }

    /// <summary>The refusal of a command that does not exist, with the closest one that does.</summary>
    public static AutomationException Unknown(string name)
    {
        string? close = EditDistance.Closest(name, CommandCatalog.All.Select(c => c.Name));
        return AutomationException.Usage($"There is no command '{name}'." + (close is null ? $" Use \"{CommandCatalog.ProgramName} help\" to see them." : $" Did you mean '{close}'?"));
    }
}
