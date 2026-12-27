using System.Collections.Concurrent;
using Cairn.Assets;
using Cairn.Tbl.Compare;
using Cairn.Tbl.Model;
using Cairn.Tbl.Schema;

namespace Cairn.Tbl.Linting;

/// <summary>
/// The references the stock tables leave unresolved, for <see cref="TblLintContext.StockMissing"/>: the game tolerates
/// those, so they are information. Each table is looked at once until <see cref="Clear"/>. Safe on any thread.
/// </summary>
/// <param name="schemas">The table schemas.</param>
public sealed class TblStockReferences(TblSchemaSet schemas)
{
    private readonly ConcurrentDictionary<string, (string GameDirectory, IReadOnlySet<string> Names)> _missing = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The references the stock table named <paramref name="fileName"/> leaves unresolved under <paramref name="context"/>,
    /// or null without a game folder or anything to resolve in.
    /// </summary>
    /// <param name="fileName">The table's file name.</param>
    /// <param name="gameDirectory">The game folder.</param>
    /// <param name="game">The lookup over the search folders and the game, without a file's own folder or packfile.</param>
    /// <param name="context">The context the table is linted with.</param>
    public IReadOnlySet<string>? Missing(string fileName, string? gameDirectory, AssetResolver? game, TblLintContext context)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(context);
        if (string.IsNullOrWhiteSpace(gameDirectory) || (context.FileExists is null && context.Index is null)) return null;
        if (_missing.TryGetValue(fileName, out var cached) && string.Equals(cached.GameDirectory, gameDirectory, StringComparison.OrdinalIgnoreCase))
            return cached.Names;
        IReadOnlySet<string> names = new HashSet<string>();
        try
        {
            if (TblCompare.FindStock(gameDirectory, fileName) is { } stock)
            {
                // The stock table as the game data sees it (not through a document's folder or packfile).
                var stockContext = game is not null && context.FileExists is not null
                    ? context with { FileExists = TblLintContext.ForResolver(game).FileExists }
                    : context;
                names = TblLinter.UnresolvedNames(TblDocument.Parse(stock.Text, schemas.Find(fileName)), stockContext);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        _missing[fileName] = (gameDirectory, names);
        return names;
    }

    /// <summary>Forgets what was found: the names may resolve differently after the game data or search folders changed.</summary>
    public void Clear() => _missing.Clear();
}
