using System.Text.Json;

namespace Cairn.Workspace;

/// <summary>
/// Where the optional, machine-specific test data lives: the stock corpus and tables, a Red Faction install,
/// Alpine Faction's golden retarget clips and REDUX's sample files. Shared by the App's
/// <c>--selftest</c> and the test project (linked there), so both find the same folders the same way.
/// Nothing is hard-coded and nothing is guessed from neighbouring folders. Each location comes from an
/// environment variable or, failing that, from <c>research/local-paths.json</c> in the repository
/// (git-ignored like the rest of <c>research/</c>), found by walking up from the running assembly to
/// the folder holding <c>Cairn.sln</c>:
/// <code>
/// { "gameDirectory": "&lt;game folder&gt;", "goldenClips": "&lt;folder of af_*.rfa&gt;", "reduxResearch": "&lt;REDUX research folder&gt;" }
/// </code>
/// Relative values are taken from the file's own folder. A location that is not set, or names a
/// folder that does not exist, is null: the tests that need it pass trivially and the self-test logs
/// the checks as skipped. The golden clips may name several folders (each generation of the files
/// in its own): a JSON array of strings, or <c>;</c>-separated in <c>CAIRN_GOLDEN_CLIPS</c>; every
/// listed folder that exists is checked.
/// </summary>
public static class LocalPaths
{
    /// <summary>Overrides the research folder (<see cref="FileName"/> is read from it).</summary>
    public const string ResearchVariable = "CAIRN_RESEARCH";

    /// <summary>A folder of the game's own meshes, clips and effects as loose files (<c>.v3m</c>, <c>.v3c</c>, <c>.rfa</c>, <c>.vfx</c>), only ever read.</summary>
    public const string StockCorpusVariable = "CAIRN_STOCK_CORPUS";

    /// <summary>A folder of the game's own <c>.tbl</c> files as loose files, only ever read.</summary>
    public const string StockTablesVariable = "CAIRN_STOCK_TABLES";

    /// <summary>A Red Faction install (the folder holding the game's <c>.vpp</c> archives).</summary>
    public const string GameDirectoryVariable = "CAIRN_GAME_DIR";

    /// <summary>The folders holding Alpine Faction's golden retarget outputs (<c>af_*.rfa</c>), <c>;</c>-separated.</summary>
    public const string GoldenClipsVariable = "CAIRN_GOLDEN_CLIPS";

    /// <summary>REDUX's research folder (its <c>anim</c>, <c>dev</c> and <c>br</c> samples).</summary>
    public const string ReduxResearchVariable = "CAIRN_REDUX_RESEARCH";

    /// <summary>A folder of PlayStation 2 game files (its <c>.vpp</c> packfiles and loose <c>.peg</c> texture packs), only ever read.</summary>
    public const string Ps2DirectoryVariable = "CAIRN_PS2_DIR";

    /// <summary>A folder of PlayStation 2 / exporter sound and mesh files (<c>.vse</c>, <c>.vmu</c>, <c>.vcm</c>, <c>.rfc</c>, <c>.rfm</c>), only ever read.</summary>
    public const string MeshesStuffDirectoryVariable = "CAIRN_MESHES_STUFF_DIR";

    /// <summary>A Red Faction II install or extract (its <c>.rfm</c> / <c>.rfc</c> are used only to test that they are refused), only ever read.</summary>
    public const string Rf2DirectoryVariable = "CAIRN_RF2_DIR";

    /// <summary>REDUX's level research data (RF1, Alpine and RF2 <c>.rfl</c>/<c>.rfg</c> samples with their <c>.peg</c> packs), only ever read.</summary>
    public const string ReduxResearchDataVariable = "CAIRN_REDUX_RESEARCH_DATA";

    /// <summary>A Red Faction II install (the folder holding <c>pc_media</c> and its <c>.toc_group</c> files), only ever read.</summary>
    public const string Rf2GameDirectoryVariable = "CAIRN_RF2_GAME_DIR";

    /// <summary>Red Faction for N-Gage (the folder holding <c>redfaction.cfl</c> and <c>6r09.app</c>), only ever read.</summary>
    public const string NgageDirectoryVariable = "CAIRN_NGAGE_DIR";

    /// <summary>
    /// Cube 2: Sauerbraten install folders (each holding <c>packages</c> and/or <c>data</c>), <c>;</c>-separated, searched in
    /// order as one install; the first holds the maps in <c>packages/base</c>. Only ever read.
    /// </summary>
    public const string SauerbratenDirectoryVariable = "CAIRN_SAUERBRATEN_DIR";

    /// <summary>A Tesseract install (the folder holding <c>config</c> and <c>media</c>), only ever read.</summary>
    public const string TesseractDirectoryVariable = "CAIRN_TESSERACT_DIR";

    /// <summary>An AssaultCube 1.0 to 1.2 install (the folder holding <c>config</c> and <c>packages</c>), only ever read.</summary>
    public const string AssaultCubeDirectoryVariable = "CAIRN_ASSAULTCUBE_DIR";

    /// <summary>An AssaultCube 1.3 install (the folder holding <c>config</c> and <c>packages</c>), only ever read.</summary>
    public const string AssaultCube13DirectoryVariable = "CAIRN_ASSAULTCUBE13_DIR";

    /// <summary>An original Cube install (the folder holding <c>data</c> and <c>packages</c>), only ever read.</summary>
    public const string Cube1DirectoryVariable = "CAIRN_CUBE1_DIR";

    /// <summary>The optional local file in the research folder.</summary>
    public const string FileName = "local-paths.json";

    /// <summary>The folder containing Cairn.sln above the running assembly, or null when run detached.</summary>
    public static string? RepositoryRoot { get; } = FindRoot();

    /// <summary>
    /// The research folder: <c>CAIRN_RESEARCH</c>, else the repository's <c>research</c> folder; null when
    /// neither is known. It need not exist.
    /// </summary>
    public static string? Research { get; } =
        Environment.GetEnvironmentVariable(ResearchVariable) is { Length: > 0 } env ? Path.GetFullPath(env)
        : RepositoryRoot is null ? null : Path.Combine(RepositoryRoot, "research");

    private static readonly Dictionary<string, string[]> FileValues = ReadFile();

    /// <summary>The stock corpus (<c>CAIRN_STOCK_CORPUS</c> / <c>stockCorpus</c>), or null. Tests only read it.</summary>
    public static string? Corpus { get; } = Resolve(StockCorpusVariable, "stockCorpus");

    /// <summary>The stock tables (<c>CAIRN_STOCK_TABLES</c> / <c>stockTables</c>), or null. Tests only read them.</summary>
    public static string? StockTables { get; } = Resolve(StockTablesVariable, "stockTables");

    /// <summary>A Red Faction install (<c>CAIRN_GAME_DIR</c> / <c>gameDirectory</c>), or null.</summary>
    public static string? GameDirectory { get; } = Resolve(GameDirectoryVariable, "gameDirectory");

    /// <summary>
    /// The folders of Alpine Faction's golden retarget outputs (<c>CAIRN_GOLDEN_CLIPS</c>, <c>;</c>-separated /
    /// <c>goldenClips</c>, a string or an array of strings) that exist, in the order given; empty when none.
    /// </summary>
    public static IReadOnlyList<string> GoldenClips { get; } = ResolveAll(GoldenClipsVariable, "goldenClips");

    /// <summary>REDUX's research folder (<c>CAIRN_REDUX_RESEARCH</c> / <c>reduxResearch</c>), or null.</summary>
    public static string? ReduxResearch { get; } = Resolve(ReduxResearchVariable, "reduxResearch");

    /// <summary>A folder of PlayStation 2 game files (<c>CAIRN_PS2_DIR</c> / <c>ps2Directory</c>), or null. Tests only read it.</summary>
    public static string? Ps2Directory { get; } = Resolve(Ps2DirectoryVariable, "ps2Directory");

    /// <summary>A folder of PlayStation 2 / exporter sound and mesh files (<c>CAIRN_MESHES_STUFF_DIR</c> / <c>meshesStuffDirectory</c>), or null. Tests only read it.</summary>
    public static string? MeshesStuffDirectory { get; } = Resolve(MeshesStuffDirectoryVariable, "meshesStuffDirectory");

    /// <summary>A Red Faction II folder (<c>CAIRN_RF2_DIR</c> / <c>rf2Directory</c>), or null. Tests only read it.</summary>
    public static string? Rf2Directory { get; } = Resolve(Rf2DirectoryVariable, "rf2Directory");

    /// <summary>REDUX's level research data (<c>CAIRN_REDUX_RESEARCH_DATA</c> / <c>reduxResearchData</c>: <c>rf2_rfls</c>, <c>rf1_rfls</c>, ...), or null. Tests only read it.</summary>
    public static string? ReduxResearchData { get; } = Resolve(ReduxResearchDataVariable, "reduxResearchData");

    /// <summary>A Red Faction II install (<c>CAIRN_RF2_GAME_DIR</c> / <c>rf2GameDirectory</c>: <c>pc_media\*.toc_group</c>), or null. Tests only read it.</summary>
    public static string? Rf2GameDirectory { get; } = Resolve(Rf2GameDirectoryVariable, "rf2GameDirectory");

    /// <summary>Red Faction for N-Gage (<c>CAIRN_NGAGE_DIR</c> / <c>ngageDirectory</c>: <c>redfaction.cfl</c>), or null. Tests only read it.</summary>
    public static string? NgageDirectory { get; } = Resolve(NgageDirectoryVariable, "ngageDirectory");

    /// <summary>
    /// Sauerbraten install folders (<c>CAIRN_SAUERBRATEN_DIR</c>, <c>;</c>-separated / <c>sauerbratenDirectory</c>, a string or
    /// an array) that exist, searched in order as one install (a copy may hold the maps and textures, another the
    /// configs); empty when none. Tests only read them.
    /// </summary>
    public static IReadOnlyList<string> SauerbratenDirectories { get; } = ResolveAll(SauerbratenDirectoryVariable, "sauerbratenDirectory");

    /// <summary>A Tesseract install (<c>CAIRN_TESSERACT_DIR</c> / <c>tesseractDirectory</c>: <c>config</c>, <c>media</c>), or null. Tests only read it.</summary>
    public static string? TesseractDirectory { get; } = Resolve(TesseractDirectoryVariable, "tesseractDirectory");

    /// <summary>An AssaultCube 1.0 to 1.2 install (<c>CAIRN_ASSAULTCUBE_DIR</c> / <c>assaultCubeDirectory</c>: <c>config</c>, <c>packages</c>), or null. Tests only read it.</summary>
    public static string? AssaultCubeDirectory { get; } = Resolve(AssaultCubeDirectoryVariable, "assaultCubeDirectory");

    /// <summary>An AssaultCube 1.3 install (<c>CAIRN_ASSAULTCUBE13_DIR</c> / <c>assaultCube13Directory</c>: <c>config</c>, <c>packages</c>), or null. Tests only read it.</summary>
    public static string? AssaultCube13Directory { get; } = Resolve(AssaultCube13DirectoryVariable, "assaultCube13Directory");

    /// <summary>An original Cube install (<c>CAIRN_CUBE1_DIR</c> / <c>cube1Directory</c>: <c>data</c>, <c>packages</c>), or null. Tests only read it.</summary>
    public static string? Cube1Directory { get; } = Resolve(Cube1DirectoryVariable, "cube1Directory");

    /// <summary>A corpus file's full path, or null when the corpus or the file is absent.</summary>
    public static string? CorpusFile(string name)
    {
        if (Corpus is null) return null;
        string path = Path.Combine(Corpus, name);
        return File.Exists(path) ? path : null;
    }

    /// <summary>How to configure a location, for a "skipped" message: "set CAIRN_GAME_DIR or gameDirectory in research/local-paths.json".</summary>
    public static string HowToSet(string variable, string key) => $"set {variable} or \"{key}\" in research/{FileName}";

    private static string? Resolve(string variable, string key)
    {
        try
        {
            if (Environment.GetEnvironmentVariable(variable) is { Length: > 0 } env) return ExistingDirectory(Path.GetFullPath(env));
            if (Research is null || !FileValues.TryGetValue(key, out string[]? fromFile)) return null;
            return ExistingDirectory(Path.GetFullPath(Path.Combine(Research, fromFile[0])));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    /// <summary>Every existing folder a multi-folder location names (duplicates dropped).</summary>
    private static IReadOnlyList<string> ResolveAll(string variable, string key)
    {
        IEnumerable<string?> entries;
        if (Environment.GetEnvironmentVariable(variable) is { Length: > 0 } env)
            entries = env.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(e => Full(e, null));
        else if (Research is not null && FileValues.TryGetValue(key, out string[]? fromFile))
            entries = fromFile.Select(e => Full(e, Research));
        else
            return [];
        return entries.Select(ExistingDirectory).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        static string? Full(string entry, string? relativeTo)
        {
            try { return Path.GetFullPath(relativeTo is null ? entry : Path.Combine(relativeTo, entry)); }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return null; }
        }
    }

    private static Dictionary<string, string[]> ReadFile()
    {
        var values = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        if (Research is null) return values;
        string path = Path.Combine(Research, FileName);
        try
        {
            if (!File.Exists(path)) return values;
            using var doc = JsonDocument.Parse(File.ReadAllText(path),
                new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return values;
            foreach (var property in doc.RootElement.EnumerateObject())
            {
                string[] texts = property.Value.ValueKind switch
                {
                    JsonValueKind.String => [property.Value.GetString()!],
                    JsonValueKind.Array => property.Value.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!).ToArray(),
                    _ => [],
                };
                texts = texts.Where(t => t.Length > 0).ToArray();
                if (texts.Length > 0) values[property.Name] = texts;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        return values;
    }

    private static string? ExistingDirectory(string? path) => path is not null && Directory.Exists(path) ? path : null;

    private static string? FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Cairn.sln"))) dir = dir.Parent;
        return dir?.FullName;
    }
}
