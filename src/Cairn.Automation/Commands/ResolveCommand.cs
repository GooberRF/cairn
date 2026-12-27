using System.Security.Cryptography;
using Cairn.Assets;
using Cairn.Formats.Tbl;

namespace Cairn.Automation.Commands;

/// <summary>
/// <c>resolve</c>: which copy of a file the game uses, which one Cairn's own lookup finds, and every other copy. For a
/// level file on disk, also whether a packfile's copy hides it.
/// </summary>
public sealed class ResolveCommand : ICommand
{
    public string Name => "resolve";

    private const string PackfilesOnly =
        "The game loads assets only from packfiles: a loose file is never used and never replaces what a packfile holds. Cairn's own lookup (previews and checks) also finds loose files, so that work in progress can be seen.";

    /// <summary>One copy of the file somewhere.</summary>
    /// <param name="Location">Where it is.</param>
    /// <param name="WhyNot">Why the game does not use it; null when it does.</param>
    private sealed record Copy(AssetLocation Location, string? WhyNot)
    {
        /// <summary>True when it cannot be said whether the game uses it; <see cref="WhyNot"/> then says why.</summary>
        public bool Unknown { get; init; }
    }

    // in place of a yes or no that would be a guess
    private const string Unknown = "unknown";

    public CommandResult Run(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        string given = context.Arguments.Required("name").Trim();
        var level = LevelFile(given);
        string bare = level?.Name ?? Path.GetFileName(given);
        if (bare.Length == 0) throw AutomationException.Usage($"'{given}' names no file. Give a file name such as rock02.tga.");

        // a file sees its own folder first, as an open document does
        var session = context.Session;
        var resolver = session.ResolverForFolder(context.Arguments.Path("from") ?? (level is null ? null : Path.GetDirectoryName(level.DiskPath)));
        var game = new GamePackfiles(resolver);
        // the names the engine uses for a name written in a table or level (.mvf is loaded as .rfa, .v3d as .v3m or .v3c)
        var asked = TblFileName.Normalize(bare);

        var movie = Movie(resolver, bare);
        var gameCopy = movie is null ? asked.Select(game.Find).FirstOrDefault(c => c is not null) : null;
        var used = movie ?? (gameCopy is null ? null : Locate(gameCopy, resolver));
        var cairn = resolver.ResolveFirst(asked);
        var copies = Copies(resolver, game, asked, used);

        // without the game's packfiles, a name that is not found may still be one of the game's
        string? blind = game.Loaded.Count > 0 ? null
            : (session.Game.Path is null ? "The game folder is not known" : "The game folder holds no packfile the game loads") + ", so nothing can be said about the game's files. Give the right folder with --game-dir.";
        bool found = used is not null || cairn is not null;
        var json = new JsonObject { ["name"] = bare };
        if (level is not null) json["level"] = Level(level, used, copies, blind);
        json["found"] = !found && blind is not null ? Unknown : found;
        json["game"] = used is not null ? Place(used) : new JsonObject { ["file"] = null, ["why"] = blind ?? WhyNotInGame(copies) };
        json["cairn"] = cairn is null ? new JsonObject { ["file"] = null } : Place(cairn);
        json["same"] = used is null && blind is not null ? Unknown : SamePlace(used, cairn);
        json["copies"] = new JsonArray([.. copies.Select(c =>
        {
            var copy = Place(c.Location);
            copy["usedByGame"] = c.Unknown ? Unknown : c.WhyNot is null;
            if (c.WhyNot is not null) copy["why"] = c.WhyNot;
            if (level is not null && c.Location.IsArchived) copy["sameContentAsLevel"] = SameContent(level, c.Location);
            return copy;
        })]);
        json["notes"] = JsonOutput.Array(Notes(used, cairn, asked, bare).Concat(NotSearched(session, game)));
        json["gameLoadOrder"] = JsonOutput.Array(game.DescribeOrder().Select(JsonOutput.Path));
        json["cairnSearchOrder"] = JsonOutput.Array(resolver.DescribeSearchOrder().Select(JsonOutput.Path));
        return new CommandResult(json, null, found || level is not null ? ExitCodes.Success : blind is null ? ExitCodes.Failed : ExitCodes.FileError);
    }

    /// <summary>The level file on disk that was named, or null for a bare name.</summary>
    private static FileInput? LevelFile(string given)
    {
        if (!given.EndsWith(".rfl", StringComparison.OrdinalIgnoreCase)) return null;
        // a path that is not there is a mistake; a bare name is looked up
        return File.Exists(given) || given.AsSpan().ContainsAny('/', '\\') ? FileInput.FromDisk(given) : null;
    }

    /// <summary>A Bink movie, the one kind of file the game plays from a folder.</summary>
    private static AssetLocation? Movie(AssetResolver resolver, string name)
    {
        if (!name.EndsWith(".bik", StringComparison.OrdinalIgnoreCase) || resolver.Options.GameDirectory is not { } game) return null;
        string path = Path.Combine(game, AssetResolver.MovieFolder, name);
        return File.Exists(path) ? new AssetLocation(name, name, AssetSourceKind.GameFolder, path, null, null) : null;
    }

    private static AssetLocation Locate(GameCopy copy, AssetResolver resolver) => new(copy.Entry.Name, copy.Entry.Name,
        string.Equals(Path.GetDirectoryName(copy.Packfile.Path), resolver.Options.GameDirectory, StringComparison.OrdinalIgnoreCase) ? AssetSourceKind.GameArchive : AssetSourceKind.GameFolderArchive,
        null, copy.Packfile.Path, copy.Entry);

    /// <summary>Every copy under every name that is tried: the one the game uses first, then in Cairn's search order.</summary>
    private static List<Copy> Copies(AssetResolver resolver, GamePackfiles game, IReadOnlyList<string> asked, AssetLocation? used)
    {
        string[] names = [.. asked.SelectMany(n => AssetResolver.IsTextureName(n)
            ? [AssetResolver.StripTextureExtension(n) + ".atx", .. AssetResolver.ProbeCandidates(n)]
            : AssetResolver.ProbeCandidates(n)).Distinct(StringComparer.OrdinalIgnoreCase)];
        var found = resolver.EnumerateAll(names);
        var copies = new List<Copy>();
        foreach (string name in names)
        {
            var inGame = game.Copies(name);
            // what Cairn searches, then what only the game loads (client_mods)
            var places = found.Where(l => l.ResolvedName.Equals(name, StringComparison.OrdinalIgnoreCase)).Concat(inGame.Select(c => Locate(c, resolver)));
            foreach (var place in places)
            {
                if (copies.Any(c => SamePlace(c.Location, place))) continue;
                copies.Add(new Copy(place, SamePlace(place, used) ? null : WhyNot(place, inGame)) { Unknown = place.IsArchived && resolver.Options.GameDirectory is null });
            }
        }
        return [.. copies.OrderBy(c => c.WhyNot is null ? 0 : 1)];

        string WhyNot(AssetLocation place, IReadOnlyList<GameCopy> inGame)
        {
            if (!place.IsArchived) return "a loose file: the game does not load it";
            if (resolver.Options.GameDirectory is null) return "the game folder is not known, so it cannot be said whether the game loads this packfile";
            if (game.OtherModOf(place.ArchivePath!) is { } mod) return $"loaded only when the game runs with this mod (--mod {mod} to include it)";
            if (game.WhyNotLoaded(place.ArchivePath!) is { } notLoaded) return notLoaded;
            return inGame.First(c => SamePlace(Locate(c, resolver), place)).WhyNot
                ?? (used is not null ? $"the game uses {used.ResolvedName} in its place" : "the game does not use it");
        }
    }

    private static bool SamePlace(AssetLocation? a, AssetLocation? b)
    {
        if (a is null || b is null) return a is null && b is null;
        return string.Equals(a.FilePath, b.FilePath, StringComparison.OrdinalIgnoreCase)
            && string.Equals(a.ArchivePath, b.ArchivePath, StringComparison.OrdinalIgnoreCase)
            && a.Entry?.Offset == b.Entry?.Offset && string.Equals(a.ResolvedName, b.ResolvedName, StringComparison.OrdinalIgnoreCase);
    }

    private static JsonObject Place(AssetLocation location)
    {
        var json = new JsonObject { ["file"] = location.ResolvedName };
        if (location.ArchivePath is { } archive) json["archive"] = JsonOutput.Path(archive);
        if (location.FilePath is { } path) json["path"] = JsonOutput.Path(path);
        if (location.Entry is { } entry) (json["size"], json["offset"]) = (entry.Size, entry.Offset);
        else if (location.FilePath is not null) json["size"] = location.Stamp().Size;
        return json;
    }

    private static string WhyNotInGame(List<Copy> copies) =>
        copies.Count == 0 ? "No packfile the game loads holds it." : "The game loads none of the copies there are; each says why.";

    /// <summary>What the game loads, or can load, and this answer leaves out.</summary>
    private static IEnumerable<string> NotSearched(Session session, GamePackfiles game)
    {
        if (session.Game.Path is not { } folder) yield break;
        if (!game.HasAlpinePackfile)
            yield return "alpinefaction.vpp was not searched: it is in Alpine Faction's own folder, which is not one of the search folders. The game loads it, so a file it holds is missing from this answer. Give that folder with --search.";
        if (session.Options.Mod is null && Directory.Exists(Path.Combine(folder, GamePackfiles.ModsFolder)))
            yield return "The game's mods were not searched: the game loads the packfiles of one only when it is started with that mod. Add --mod <name> to include them.";
    }

    private static IEnumerable<string> Notes(AssetLocation? used, AssetLocation? cairn, IReadOnlyList<string> asked, string bare)
    {
        yield return PackfilesOnly;
        if (!asked[0].Equals(bare, StringComparison.OrdinalIgnoreCase)) yield return $"The game loads {bare} as {string.Join(" or ", asked)}.";
        if (used is null || cairn is null || SamePlace(used, cairn)) yield break;
        if (!cairn.IsArchived) yield return "Cairn's lookup finds a loose file first; the game uses the packfile's copy.";
        else if (!used.ResolvedName.Equals(cairn.ResolvedName, StringComparison.OrdinalIgnoreCase)) yield return $"The game uses {used.ResolvedName} where Cairn's lookup finds {cairn.ResolvedName}.";
        else yield return "More than one packfile holds the name: the game uses the last one loaded that may replace the others. Cairn's lookup takes a packfile in a search folder first, and does not look in client_mods.";
    }

    // ---- a level file ------------------------------------------------------------------------------------------

    private static JsonObject Level(FileInput level, AssetLocation? used, List<Copy> copies, string? blind)
    {
        string path = JsonOutput.Path(level.DiskPath!);
        // the level file is not a copy of itself
        copies.RemoveAll(c => string.Equals(c.Location.FilePath, level.DiskPath, StringComparison.OrdinalIgnoreCase));
        bool? same = used is null ? null : SameContent(level, used);
        string message = (used, same) switch
        {
            (null, _) when blind is not null => $"It is not known whether a packfile hides {level.Name}. {blind}",
            (null, _) => copies.Any(c => c.Location.IsArchived)
                ? $"The game loads no {level.Name}: it does not load the packfiles that hold it."
                : $"No packfile holds {level.Name}, so nothing hides it. The game loads it once it is in a packfile.",
            (_, true) => $"The game loads {level.Name} from {Path.GetFileName(used.ArchivePath)}, whose copy is identical to this file.",
            (_, null) => $"The game loads {level.Name} from {Path.GetFileName(used.ArchivePath)}, whose copy could not be read.",
            _ => $"The game loads {level.Name} from {Path.GetFileName(used.ArchivePath)}, whose copy differs from this file and hides it.",
        };
        return new JsonObject
        {
            ["path"] = path,
            ["hidden"] = used is null && blind is not null ? Unknown : used is not null && same != true,
            ["hiddenBy"] = used is not null && same != true ? JsonOutput.Path(used.ArchivePath!) : null,
            ["message"] = message,
        };
    }

    /// <summary>Whether the copy holds the level's bytes; null when it cannot be read.</summary>
    private static bool? SameContent(FileInput level, AssetLocation copy)
    {
        if (copy.Entry is { } entry && entry.Size != level.Size) return false;
        try
        {
            using var stream = copy.Open();
            return Convert.ToHexStringLower(SHA256.HashData(stream)) == level.Sha256();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }
}
