using Cairn.Assets;
using Cairn.Workspace;

namespace Cairn.Automation.Sessions;

/// <summary>What the command line gives in place of the app's settings.</summary>
public sealed record SessionOptions
{
    /// <summary>The game folder, or null to take it from the settings (or find it).</summary>
    public string? GameDirectory { get; init; }

    /// <summary>The mod the game is taken to be started with, or null.</summary>
    public string? Mod { get; init; }

    /// <summary>The search folders; when empty, the settings' own.</summary>
    public IReadOnlyList<string> SearchFolders { get; init; } = [];

    /// <summary>The settings file, or null for the app's own.</summary>
    public string? SettingsPath { get; init; }

    /// <summary>The source game's install folders, for Cube engine maps.</summary>
    public IReadOnlyList<string> InstallFolders { get; init; } = [];
}

/// <summary>Where the game folder came from.</summary>
public enum GameFolderSource
{
    None,
    CommandLine,
    Settings,
    /// <summary>Found on this machine, as the app does on its first run.</summary>
    Detected,
}

/// <summary>The game folder and how it was found.</summary>
/// <param name="Path">The full path, or null when there is none.</param>
/// <param name="Source">Where it came from.</param>
/// <param name="Description">The same for a person ("the settings", "found via Steam").</param>
public sealed record GameFolder(string? Path, GameFolderSource Source, string Description);

/// <summary>
/// Everything a command needs to know about the machine: the settings, the game folder and the asset lookup. Each part is
/// made when it is first used, so a command that needs none pays for none. The settings are only ever read.
/// </summary>
/// <remarks>Partial, so a part that belongs to one module (such as the table index) has a file of its own.</remarks>
public sealed partial class Session
{
    private readonly Lazy<AppSettings> _settings;
    private readonly Lazy<GameFolder> _game;
    private readonly Lazy<AssetResolver> _resolver;

    /// <exception cref="AutomationException">A folder or file given does not exist, or the mod's folder (exit code 4); the mod is no folder's name (2).</exception>
    public Session(SessionOptions options)
    {
        Options = options ?? throw new ArgumentNullException(nameof(options));
        foreach (string? folder in (string?[])[options.GameDirectory, .. options.SearchFolders, .. options.InstallFolders])
        {
            if (folder is not null && !Directory.Exists(folder)) throw AutomationException.File($"The folder '{JsonOutput.Path(folder)}' does not exist.");
        }
        if (options.SettingsPath is { } settings && !File.Exists(settings)) throw AutomationException.File($"The settings file '{JsonOutput.Path(settings)}' does not exist.");
        _settings = new(() => SettingsStore.Load(SettingsPath));
        _game = new(FindGame);
        _resolver = new(() => new AssetResolver(new AssetResolverOptions { SearchFolders = SearchFolders, GameDirectory = Game.Path, Mod = Options.Mod }));
        if (options.Mod is { } mod) RequireMod(mod);
    }

    public SessionOptions Options { get; }

    /// <summary>The settings file that is read; it need not exist.</summary>
    public string SettingsPath => Options.SettingsPath ?? SettingsStore.DefaultPath;

    /// <summary>The settings, or the defaults when the file is missing or damaged. Never saved.</summary>
    public AppSettings Settings => _settings.Value;

    public GameFolder Game => _game.Value;

    /// <summary>The search folders in order: those given, else those of the settings.</summary>
    public IReadOnlyList<string> SearchFolders => Options.SearchFolders.Count > 0
        ? Options.SearchFolders
        : [.. Settings.SearchFolders.Where(f => !string.IsNullOrWhiteSpace(f))];

    public IReadOnlyList<string> InstallFolders => Options.InstallFolders;

    /// <summary>The asset lookup over the search folders and the game, without a file's own folder: see <see cref="ResolverFor"/>.</summary>
    public AssetResolver Resolver => _resolver.Value;

    /// <summary>For tests: whether anything asked for <see cref="Resolver"/>.</summary>
    internal bool IsResolverBuilt => _resolver.IsValueCreated;

    /// <summary>
    /// The asset lookup as <paramref name="file"/> sees it: a loose file's own folder first, or for an entry the other
    /// entries of its packfile first, then the search folders and the game.
    /// </summary>
    public AssetResolver ResolverFor(FileInput file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (file.DiskPath is { } path) return Resolver.WithDocumentFolder(Path.GetDirectoryName(path));
        if (file.Container is not { } container) return Resolver;
        return Resolver.WithOverlay(Path.GetFileName(container.Path), n => container.Find(n) is not null, n => container.Find(n)?.Open());
    }

    private void RequireMod(string mod)
    {
        // a mod that is not there would be left out without a word
        if (mod.AsSpan().ContainsAny('/', '\\', ':') || mod.All(c => c is '.' or ' ')) throw AutomationException.Usage($"--mod takes the name of a folder in the game's {GamePackfiles.ModsFolder} folder, not '{mod}'.");
        if (Game.Path is not { } game) throw AutomationException.File("--mod needs the game folder, and it is not known. Give it with --game-dir.");
        string folder = Path.Combine(game, GamePackfiles.ModsFolder, mod);
        if (!Directory.Exists(folder)) throw AutomationException.File($"There is no mod '{mod}': the folder '{JsonOutput.Path(folder)}' does not exist.");
    }

    private GameFolder FindGame()
    {
        if (Options.GameDirectory is { } given) return new(given, GameFolderSource.CommandLine, "the command line");
        if (!string.IsNullOrWhiteSpace(Settings.GameDirectory)) return new(Settings.GameDirectory, GameFolderSource.Settings, "the settings");
        // a settings file named on the command line says all there is to know: the machine is not searched
        if (Options.SettingsPath is null && GameDirectoryLocator.DetectDetailed() is { } found)
            return new(found.Directory, GameFolderSource.Detected, "found via " + found.SourceDescription);
        return new(null, GameFolderSource.None, "not found");
    }
}
