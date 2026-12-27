namespace Cairn.Automation.Commands;

/// <summary>What runs a command of the catalog.</summary>
public interface ICommand
{
    /// <summary>The <see cref="CommandSpec.Name"/> it runs.</summary>
    string Name { get; }

    /// <summary>Does the work and returns what to print. Nothing is printed here.</summary>
    /// <exception cref="AutomationException">The command refuses; its message and exit code are reported.</exception>
    CommandResult Run(CommandContext context);
}

/// <summary>What a command found or did.</summary>
/// <param name="Json">The result. Long content goes in arrays, which the program cuts to the character budget.</param>
/// <param name="Text">Writes the result for a person, from the JSON it is given (which may have been cut); null for plain "name: value" lines.</param>
/// <param name="ExitCode">One of <see cref="ExitCodes"/>.</param>
public sealed record CommandResult(JsonObject Json, Action<JsonObject, TextWriter>? Text = null, int ExitCode = ExitCodes.Success);

/// <summary>What a command works with.</summary>
public sealed class CommandContext
{
    private readonly CommandSpec _spec;
    private readonly Session? _session;

    /// <exception cref="AutomationException">An argument for the session is wrong, such as a settings file that does not exist.</exception>
    public CommandContext(CommandSpec spec, CommandArguments arguments, HandlerRegistry handlers)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(handlers);
        Arguments = arguments;
        Handlers = handlers;
        _spec = spec;
        // made before the command starts: a wrong argument ends the call, and is not a problem of each file it works on
        if (spec.ResolvesAssets)
        {
            _session = new Session(new SessionOptions
            {
                GameDirectory = arguments.Path("game-dir"),
                Mod = arguments.Text("mod"),
                SearchFolders = arguments.Paths("search"),
                SettingsPath = arguments.Path("settings"),
                InstallFolders = arguments.Paths("install"),
            });
        }
    }

    public CommandArguments Arguments { get; }

    public HandlerRegistry Handlers { get; }

    /// <summary>Where the originals of changed files are kept when <c>--backup-dir</c> does not say.</summary>
    public string BackupFolder { get; init; } = Writing.WriteGuard.DefaultBackupFolder;

    /// <summary>The settings, game folder and asset lookup, each read on first use.</summary>
    public Session Session => _session
        ?? throw new InvalidOperationException($"The command '{_spec.Name}' is not declared to resolve assets, so it takes no arguments for a session.");
}
