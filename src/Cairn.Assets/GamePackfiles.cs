using Cairn.Formats.Vpp;

namespace Cairn.Assets;

/// <summary>Where a packfile the game loads comes from; it decides what the packfile may replace.</summary>
public enum GamePackfileKind
{
    /// <summary>One of the game's own packfiles, or Alpine Faction's.</summary>
    Game,
    UserMaps,
    ClientMods,
    /// <summary>The mod the game is started with: it may replace anything.</summary>
    Mod,
}

/// <summary>A packfile the game loads.</summary>
/// <param name="Path">Its full path.</param>
/// <param name="Kind">Where it comes from.</param>
public sealed record GamePackfile(string Path, GamePackfileKind Kind);

/// <summary>One copy of a file in a packfile the game loads.</summary>
/// <param name="Packfile">The packfile.</param>
/// <param name="Entry">The entry.</param>
/// <param name="WhyNot">Why the game does not use this copy; null for the one it uses.</param>
public sealed record GameCopy(GamePackfile Packfile, VppEntry Entry, string? WhyNot);

/// <summary>
/// The packfiles Alpine Faction loads, in its order, and which copy of a file it uses: of entries with one name the last
/// loaded wins where it may replace the earlier one. <see cref="AssetResolver"/> takes the order of the game folder and
/// <c>user_maps</c> from here; an instance also knows what the resolver leaves out (<c>client_mods</c>) and why a copy
/// is not used. The packfiles of a mod are among them only when <see cref="AssetResolverOptions.Mod"/> names it. The packfile directories are the resolver's own, so none is read twice.
/// </summary>
public sealed class GamePackfiles
{
    /// <summary>The longest packfile file name the game loads.</summary>
    private const int MaxPackfileName = 31;

    /// <summary>The longest full path of a packfile the game loads.</summary>
    private const int MaxPackfilePath = 127;

    private const string AlpinePackfile = "alpinefaction.vpp";
    private const string UiPackfile = "ui.vpp";
    private const string StringsTable = "strings.tbl";
    private const string UserMaps = "user_maps";

    // vpackfile_init_new in Alpine Faction's vpackfile.cpp: one language's packfiles, then the common ones
    private static readonly string[] German = ["audiog.vpp", "maps_gr.vpp", "levels1g.vpp", "levels2g.vpp", "levels3g.vpp", "ltables.vpp"];
    private static readonly string[] French = ["audiof.vpp", "maps_fr.vpp", "levels1f.vpp", "levels2f.vpp", "levels3f.vpp", "ltables.vpp"];
    private static readonly string[] English = ["audio.vpp", "maps_en.vpp", "levels1.vpp", "levels2.vpp", "levels3.vpp"];
    private static readonly string[] Common =
    [
        "levelsm.vpp", "maps1.vpp", "maps2.vpp", "maps3.vpp", "maps4.vpp", "meshes.vpp", "motions.vpp", "music.vpp", UiPackfile,
        AlpinePackfile, "tables.vpp",
    ];

    /// <summary>The <c>user_maps</c> subfolders the game loads packfiles from, in the order it loads them.</summary>
    internal static IReadOnlyList<string> UserMapsFolders { get; } = ["projects", "single", "multi"];

    /// <summary>The game folder's sub-folder with a folder for each mod.</summary>
    public const string ModsFolder = "mods";

    // load_additional_packfiles_new, in its order (mods\<name> comes last, and only when the game is started with -mod)
    private static (string Folder, GamePackfileKind Kind)[] ExtraFolders(string? mod) =>
    [
        .. UserMapsFolders.Select(f => (Path.Combine(UserMaps, f), GamePackfileKind.UserMaps)),
        ("client_mods", GamePackfileKind.ClientMods),
        .. mod is null ? [] : ((string, GamePackfileKind)[])[(Path.Combine(ModsFolder, mod), GamePackfileKind.Mod)],
    ];

    // tbl_mod_allow_list: the tables a packfile in client_mods may replace, with every *_text.tbl
    private static readonly HashSet<string> ReplaceableTables = new(StringComparer.OrdinalIgnoreCase)
        { StringsTable, "hud.tbl", "hud_personas.tbl", "personas.tbl", "credits.tbl", "endgame.tbl", "ponr.tbl" };

    private readonly AssetResolver _resolver;
    private readonly Dictionary<GamePackfile, VppArchive?> _archives = [];

    /// <param name="resolver">The lookup whose game folder and packfile directories are used.</param>
    public GamePackfiles(AssetResolver resolver)
    {
        _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
        if (resolver.Options.GameDirectory is not { } game || string.IsNullOrWhiteSpace(game)) return;
        var loaded = new List<GamePackfile>();
        foreach (string name in RootOrder(n => File.Exists(Path.Combine(game, n))))
        {
            // Alpine Faction's own packfile is in its own folder: it is known when that is a search folder
            string? path = name == AlpinePackfile
                ? resolver.DescribeArchiveSources().Where(s => s.IsSearched).SelectMany(s => s.ArchivePaths)
                    .FirstOrDefault(p => Path.GetFileName(p).Equals(AlpinePackfile, StringComparison.OrdinalIgnoreCase))
                : Path.Combine(game, name);
            if (path is { Length: <= MaxPackfilePath } && File.Exists(path)) loaded.Add(new GamePackfile(path, GamePackfileKind.Game));
        }
        foreach (var (folder, kind) in ExtraFolders(resolver.Options.Mod))
            loaded.AddRange(InFolder(PackfilesIn(Path.Combine(game, folder))).Select(p => new GamePackfile(p, kind)));
        Loaded = loaded;
    }

    /// <summary>The packfiles in the order the game loads them; empty without a game folder.</summary>
    public IReadOnlyList<GamePackfile> Loaded { get; } = [];

    /// <summary>Whether Alpine Faction's own packfile is among them: it is in Alpine Faction's folder, so only when that is a search folder.</summary>
    public bool HasAlpinePackfile => Loaded.Any(p => Path.GetFileName(p.Path).Equals(AlpinePackfile, StringComparison.OrdinalIgnoreCase));

    /// <summary>The load order in words, for the output.</summary>
    public IReadOnlyList<string> DescribeOrder() =>
    [
        "the game's own packfiles in the game folder, then alpinefaction.vpp and tables.vpp",
        .. ExtraFolders(_resolver.Options.Mod).Select(f => $@"{f.Folder}\*.vpp, by name{(f.Kind == GamePackfileKind.Mod ? $", as when the game is started with -mod {_resolver.Options.Mod}" : string.Empty)}"),
        .. _resolver.Options.Mod is null ? (string[])[$@"{ModsFolder}\<name>\*.vpp, only when the game is started with -mod <name> (not looked at here)"] : [],
    ];

    // ---- the order, shared with the resolver ---------------------------------------------------------------------

    /// <summary>The names of the packfiles the game loads from its own folder, in load order; <paramref name="has"/> says which are there.</summary>
    private static IEnumerable<string> RootOrder(Func<string, bool> has) =>
        [.. has("maps_gr.vpp") ? German : has("maps_fr.vpp") ? French : English, .. Common];

    /// <summary>Of the packfiles in the game folder, those the game loads, in load order.</summary>
    /// <param name="paths">The packfiles directly in the game folder.</param>
    internal static IEnumerable<string> InRoot(IReadOnlyList<string> paths)
    {
        var byName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in paths) byName[Path.GetFileName(path)] = path;
        return RootOrder(byName.ContainsKey).Where(byName.ContainsKey).Select(n => byName[n]);
    }

    /// <summary>Of the packfiles in one of the folders the game loads whole, those it loads, in load order.</summary>
    /// <param name="paths">The packfiles directly in the folder.</param>
    internal static IEnumerable<string> InFolder(IEnumerable<string> paths) =>
        paths.Where(p => Path.GetFileName(p).Length <= MaxPackfileName && p.Length <= MaxPackfilePath).OrderBy(p => p, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// True for the one file whose copy in one packfile of the game folder counts whatever is loaded after it: the game takes
    /// <c>strings.tbl</c> from <c>ui.vpp</c> over the one in <c>tables.vpp</c>.
    /// </summary>
    internal static bool IsTakenFromUi(string name) => name.Equals(StringsTable, StringComparison.OrdinalIgnoreCase);

    /// <summary>True for the packfile <see cref="IsTakenFromUi"/> is about.</summary>
    internal static bool IsUiPackfile(string? path) => string.Equals(Path.GetFileName(path), UiPackfile, StringComparison.OrdinalIgnoreCase);

    // ---- which copy ----------------------------------------------------------------------------------------------

    /// <summary>Why the game does not load the packfile at <paramref name="path"/>, or null when it does.</summary>
    public string? WhyNotLoaded(string path)
    {
        if (Loaded.Any(p => p.Path.Equals(path, StringComparison.OrdinalIgnoreCase))) return null;
        string? why = !ExtraFolders(_resolver.Options.Mod).Any(f => IsIn(path, f.Folder)) ? null
            : Path.GetFileName(path).Length > MaxPackfileName ? $": its name is longer than {MaxPackfileName} characters"
            : path.Length > MaxPackfilePath ? $": its full path is longer than {MaxPackfilePath} characters"
            : null;
        return "the game does not load this packfile" + why;
    }

    /// <summary>The mod whose folder the packfile at <paramref name="path"/> is in, when it is one the game is not taken to be started with; else null.</summary>
    public string? OtherModOf(string path) => Path.GetFileName(Path.GetDirectoryName(path)) is { Length: > 0 } mod
        && IsIn(path, Path.Combine(ModsFolder, mod)) && !mod.Equals(_resolver.Options.Mod, StringComparison.OrdinalIgnoreCase) ? mod : null;

    private bool IsIn(string path, string folder) => _resolver.Options.GameDirectory is { } game
        && string.Equals(Path.GetDirectoryName(path), Path.Combine(game, folder), StringComparison.OrdinalIgnoreCase);

    /// <summary>Every copy of <paramref name="name"/> in the packfiles the game loads, in load order; at most one is used.</summary>
    public IReadOnlyList<GameCopy> Copies(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var copies = new List<GameCopy>();
        int used = -1;
        foreach (var packfile in Loaded)
        {
            foreach (var entry in EntriesOf(packfile, name))
            {
                string? refused = Refusal(used < 0 ? null : copies[used].Packfile, packfile, name);
                copies.Add(new GameCopy(packfile, entry, refused));
                if (refused is not null) continue;
                if (used >= 0) copies[used] = copies[used] with { WhyNot = Replaced(copies[used].Packfile, packfile) };
                used = copies.Count - 1;
            }
        }
        PreferUiStrings(name, copies);
        return copies;
    }

    /// <summary>
    /// The copy the game loads when it is asked for <paramref name="name"/>, or null. A texture is looked for in the other
    /// formats that take its place first, where the packfile may replace the texture asked for.
    /// </summary>
    public GameCopy? Find(string name)
    {
        if (!AssetResolver.IsTextureName(name)) return Used(name);
        var asked = Used(name);
        string stem = AssetResolver.StripTextureExtension(name);
        foreach (string extension in (string[])[".atx", .. AssetResolver.SupersedeProbeExtensions])
        {
            if (Used(stem + extension) is not { } sibling) continue;
            // vpackfile_supercede_allowed: a level's packfile may not stand in for a file of the game
            if (asked is null || sibling.Packfile.Kind != GamePackfileKind.UserMaps || asked.Packfile.Kind == GamePackfileKind.UserMaps) return sibling;
        }
        foreach (string candidate in AssetResolver.ProbeCandidates(name).Where(c => !AssetResolver.SupersedeProbeExtensions.Any(e => c.EndsWith(e, StringComparison.OrdinalIgnoreCase))))
            if (Used(candidate) is { } found) return found;
        return asked;
    }

    private GameCopy? Used(string name) => Copies(name).FirstOrDefault(c => c.WhyNot is null);

    private IEnumerable<VppEntry> EntriesOf(GamePackfile packfile, string name)
    {
        // kept, because the resolver looks at the file's time again on every call
        if (!_archives.TryGetValue(packfile, out var archive)) _archives[packfile] = archive = _resolver.OpenCachedArchive(packfile.Path);
        // most packfiles do not hold the name: the index says so without a walk over the entries
        return archive?.TryGetEntry(name, out _) == true ? archive.Entries.Where(e => e.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) : [];
    }

    // is_lookup_table_entry_override_allowed, with the launcher's option to let user_maps replace game files off (its default)
    private static string? Refusal(GamePackfile? old, GamePackfile added, string name)
    {
        if (IsAlpineTableInUserMaps(added, name)) return "the game ignores Alpine Faction's af_*.tbl tables in user_maps";
        return added.Kind switch
        {
            GamePackfileKind.UserMaps when old?.Kind == GamePackfileKind.Game =>
                $"a packfile in user_maps may not replace a file of the game ({Path.GetFileName(old.Path)}) unless the player allows it in Alpine Faction's launcher",
            GamePackfileKind.ClientMods when old is not null && IsTable(name) && !ReplaceableTables.Contains(name) && !name.EndsWith("_text.tbl", StringComparison.OrdinalIgnoreCase) =>
                "a packfile in client_mods may not replace this table",
            _ => null,
        };
    }

    private static bool IsAlpineTableInUserMaps(GamePackfile packfile, string name) =>
        packfile.Kind == GamePackfileKind.UserMaps && IsTable(name) && name.StartsWith("af_", StringComparison.OrdinalIgnoreCase);

    private static bool IsTable(string name) => name.EndsWith(".tbl", StringComparison.OrdinalIgnoreCase);

    private static string Replaced(GamePackfile old, GamePackfile by) => ReferenceEquals(old, by)
        ? "a later entry of the same packfile has the same name, and the game uses the last"
        : $"{Path.GetFileName(by.Path)} is loaded later and replaces it";

    private static void PreferUiStrings(string name, List<GameCopy> copies)
    {
        if (!IsTakenFromUi(name)) return;
        int used = copies.FindIndex(c => c.WhyNot is null);
        int ui = copies.FindLastIndex(c => c.Packfile.Kind == GamePackfileKind.Game && IsUiPackfile(c.Packfile.Path));
        if (ui < 0 || used == ui || copies[used].Packfile.Kind != GamePackfileKind.Game) return;
        copies[used] = copies[used] with { WhyNot = $"the game prefers the {name} in {UiPackfile}" };
        copies[ui] = copies[ui] with { WhyNot = null };
    }

    private static IReadOnlyList<string> PackfilesIn(string folder)
    {
        try { return Directory.Exists(folder) ? [.. Directory.EnumerateFiles(folder, "*.vpp")] : []; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
    }
}
