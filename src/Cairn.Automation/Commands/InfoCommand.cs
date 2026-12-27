using System.Reflection;
using Cairn.Assets;
using Cairn.Formats.Audio;

namespace Cairn.Automation.Commands;

/// <summary><c>info</c>: this build and this machine.</summary>
public sealed class InfoCommand : ICommand
{
    public string Name => "info";

    /// <summary>The version, the same as the app's.</summary>
    public static string Version { get; } =
        typeof(InfoCommand).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

    public CommandResult Run(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var session = context.Session;
        var game = session.Game;
        var json = new JsonObject
        {
            ["program"] = CommandCatalog.ProgramName,
            ["version"] = Version,
            ["game"] = new JsonObject
            {
                ["folder"] = game.Path is null ? null : JsonOutput.Path(game.Path),
                ["from"] = game.Description,
                ["looksLikeRedFaction"] = GameDirectoryLocator.LooksLikeGameDirectory(game.Path),
            },
            ["settings"] = new JsonObject { ["file"] = JsonOutput.Path(session.SettingsPath), ["exists"] = File.Exists(session.SettingsPath) },
            ["searchFolders"] = Folders(session.SearchFolders),
        };
        if (session.InstallFolders.Count > 0) json["installFolders"] = Folders(session.InstallFolders);
        json["searchOrder"] = JsonOutput.Array(session.Resolver.DescribeSearchOrder().Select(JsonOutput.Path));
        // a format's extensions that are only read come apart from those that are written
        json["formats"] = new JsonArray([.. context.Handlers.All.Where(h => h.Capabilities != FormatCapabilities.None).SelectMany(h => h.Extensions.GroupBy(h.CapabilitiesOf).Select(g => new JsonObject
        {
            ["id"] = h.Id,
            ["title"] = h.Title,
            ["extensions"] = JsonOutput.Array(g),
            ["can"] = JsonOutput.Array(Enum.GetValues<FormatCapabilities>().Where(c => c != FormatCapabilities.None && g.Key.HasFlag(c)).Select(c => c.ToString().ToLowerInvariant())),
        }))]);
        json["unavailable"] = new JsonArray([.. Unavailable(context.Handlers, game).Select(u => new JsonObject { ["what"] = u.What, ["why"] = u.Why })]);
        return new CommandResult(json);
    }

    private static JsonArray Folders(IEnumerable<string> folders) =>
        [.. folders.Select(f => new JsonObject { ["folder"] = JsonOutput.Path(f), ["exists"] = Directory.Exists(f) })];

    private static IEnumerable<(string What, string Why)> Unavailable(HandlerRegistry handlers, GameFolder game)
    {
        if (game.Path is null) yield return ("game files", "The game folder was not found. Give it with --game-dir, or set it in Cairn's settings.");
        foreach (var (id, module) in HandlerRegistry.Known)
        {
            var handler = handlers.All.FirstOrDefault(h => h.Id == id);
            if (handler is null) yield return ("format " + id, $"The {module} module is not in this build.");
            else if (handler.Capabilities == FormatCapabilities.None) yield return ("format " + id, "Not available in this build.");
        }
        foreach (var command in CommandRegistry.All.OfType<UnavailableCommand>()) yield return ("command " + command.Name, "Not available in this build.");
        if (!OggVorbisWriter.IsAvailable) yield return ("writing Ogg Vorbis", "The encoder library cairn-vorbis.dll does not load.");
        if (!XmModule.IsAvailable) yield return ("reading .xm music", "The player library cairn-openmpt.dll does not load.");
    }
}
