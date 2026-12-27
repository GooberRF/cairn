#if CAIRN_MODULE_TBL
using Cairn.Tbl.Index;
using Cairn.Tbl.Linting;
using Cairn.Tbl.Schema;
#endif

namespace Cairn.Automation.Sessions;

// What the text formats are checked against besides themselves.
public sealed partial class Session
{
    /// <summary>Whether there is anywhere to look a name up besides the file's own folder or packfile.</summary>
    public bool HasAssetSources => Game.Path is not null || SearchFolders.Count > 0;

#if CAIRN_MODULE_TBL
    private TblIndex? _tables;

    /// <summary>
    /// The names the tables of the search folders and the game define, as the window builds them for its checks. Built
    /// once, when a table is first checked.
    /// </summary>
    public TblIndex Tables => _tables ??= TblIndex.Build(Resolver);

    /// <summary>What the game's own tables leave unresolved, which the game tolerates.</summary>
    public TblStockReferences StockTableReferences { get; } = new(TblSchemaSet.Default);

    /// <summary>For tests: whether anything asked for <see cref="Tables"/>.</summary>
    internal bool AreTablesBuilt => _tables is not null;
#endif
}
