#if CAIRN_MODULE_LVL
using System.Buffers.Binary;
using Cairn.Formats;
using Cairn.Formats.Rfl;
using Cairn.Formats.XForge;
using Cairn.Lvl.Conversion;
using Cairn.Lvl.Facts;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;

namespace Cairn.Automation.Handlers;

/// <summary>
/// Levels and group files: Red Faction and Red Faction II <c>.rfl</c> and <c>.rfg</c>, Red Faction for N-Gage levels
/// (<c>.xff</c>) and Cube engine maps (<c>.ogz</c>, <c>.cgz</c>). They are read and converted, never written as levels.
/// </summary>
public sealed class LevelHandler : IFormatHandler
{
    private const string UseGlacier = "LVL001";
    private const string ReadOnlyFormat = "LVL002";

    public string Id => "level";

    public string Title => "Level";

    public IReadOnlyList<string> Extensions { get; } = [".rfl", ".rfg", ".xff", ".ogz", ".cgz"];

    public FormatCapabilities Capabilities => FormatCapabilities.Inspect | FormatCapabilities.Check | FormatCapabilities.Convert;

    public int Claim(FileInput file)
    {
        // an .xff is a level, a model or a character: only its whole content says which
        if (LvlSource.IsXffName(file.Name))
        {
            return XffClassifier.TryClassify(file.ReadAll(), file.Name) switch
            {
                XffKind.Level => Claims.Recognised,
                null => Claims.ByName, // damaged: taken so that it is reported as unreadable, not passed over
                _ => Claims.NotMine,
            };
        }
        byte[] head = file.Head(4);
        uint signature = head.Length == 4 ? BinaryPrimitives.ReadUInt32LittleEndian(head) : 0;
        // the reader goes by the extension: a group file only as .rfg, a level under any other name
        bool recognised = IsCubeMap(file) ? CubeGzip.LooksLikeGzip(head)
            : LvlSource.IsGroupName(file.Name) ? signature == RfgReader.Magic
            : signature == RflReader.Magic;
        return recognised ? Claims.Recognised : Extensions.Contains(file.Extension) ? Claims.ByName : Claims.NotMine;
    }

    public JsonObject Inspect(FileInput file, Session session, DetailLevel detail)
    {
        if (OgzReader.HasExtension(file.Name)) return OgzFacts(file, session, detail);
        if (CgzReader.HasExtension(file.Name)) return CgzFacts(file, session, detail);
        var source = Read(file, session);
        var json = source switch
        {
            { GroupFile: { } group } => GroupFacts(group),
            { Level: { Xff: { } xff } level } => NgageFacts(level, xff),
            _ => LevelFacts(source.Level!),
        };
        if (source.Problems.Length > 0) json["readingProblems"] = source.Problems.Length;
        if (detail == DetailLevel.Brief) return json;

        AddObjects(json, source);
        json["references"] = References(source);
        if (source.IsGroupFile) json["referencesNote"] = "For a group file these are the textures of its brushes; files its objects name are not listed.";
        // the size is shown with the file, and times are in UTC so that the output is the same on every machine
        var facts = LvlFactRows.Build(source, null, null, TimeZoneInfo.Utc, CancellationToken.None);
        json["facts"] = new JsonArray([.. facts.Rows
            .Where(r => detail == DetailLevel.Full || r.Section is not ("References" or "Textures" or "Sections"))
            .Select(r =>
            {
                var row = new JsonObject { ["section"] = r.Section, ["label"] = r.Label, ["value"] = r.Value };
                if (r.Flagged) row["flagged"] = true;
                return row;
            })]);
        if (facts.Warnings.Count > 0) json["warnings"] = JsonOutput.Array(facts.Warnings);
        return json;
    }

    public IReadOnlyList<Finding> Check(FileInput file, Session session)
    {
        if (IsCubeMap(file))
        {
            // reading it is the check: a damaged map throws
            if (OgzReader.HasExtension(file.Name)) OgzReader.Read(file.ReadAll(), file.Name);
            else CgzReader.Read(file.ReadAll(), file.Name);
            return [Info(ReadOnlyFormat, "A Cube engine map", string.Empty)];
        }
        var source = Read(file, session);
        // no rule of its own, but what the reader could not make sense of is not passed over in silence
        string problems = source.Level is { IsTruncated: true } ? " The file ends early: what comes before the end was read."
            : source.Problems.Length > 0 ? $" Cairn's reader noted {source.Problems.Length} problem{(source.Problems.Length == 1 ? "" : "s")}: inspect shows them." : string.Empty;
        if (source.Level is { IsXff: true }) return [Info(ReadOnlyFormat, "A Red Faction for N-Gage level", problems)];
        if (source.Level is { IsRf2: true }) return [Info(ReadOnlyFormat, "A Red Faction II level", problems)];
        return [new Finding(UseGlacier, Severity.Info, $"Cairn has no level checks: use glacier-cli lint for {(source.IsGroupFile ? "group files" : "levels")}.{problems}") { Help = Rules[0].Help }];
    }

    public IReadOnlyList<RuleInfo> Rules { get; } =
    [
        new(UseGlacier, "Level checks belong to glacier-cli lint", Severity.Info, "Cairn reads levels and group files and converts them, but has no rules for them. Run glacier-cli lint on the level."),
        new(ReadOnlyFormat, "Read and converted only", Severity.Info, "Cairn reads this other game's level and converts it; it has no rules for it and never writes it."),
        .. LevelConversions.Rules,
    ];

    public IReadOnlyList<ConversionSpec> Conversions(FileInput file) => LevelConversions.For(file);

    public ConversionPlan Convert(FileInput file, string target, JsonObject? options, Session session) =>
        LevelConversions.Convert(file, () => ReadBytes(file), target, options, session, IsCubeMap(file) ? InstallFolders(file, session) : null);

    private Finding Info(string code, string what, string problems) =>
        new(code, Severity.Info, $"{what} is read and converted only: Cairn has no checks for it.{problems}") { Help = Rules.First(r => r.Code == code).Help };

    private static bool IsCubeMap(FileInput file) => LvlConvertJobs.IsCubeMap(file.Name);

    // ---- Red Faction, Red Faction II and N-Gage ----------------------------------------------------------------

    private static LvlSource Read(FileInput file, Session session)
    {
        // an N-Gage level reads the doors and walls it places from beside it, as the window does
        var xff = LvlSource.IsXffName(file.Name) ? new XffLevelReadOptions { ReadFile = LvlSource.FilesBeside(session.ResolverFor(file)) } : null;
        return LvlSource.Read(ReadBytes(file), file.Name, xff);
    }

    /// <summary>The whole file. The largest levels are over the limit for other files, so they have the window's own.</summary>
    private static byte[] ReadBytes(FileInput file)
    {
        if (file.Size <= FileInput.MaxBytes) return file.ReadAll();
        if (file.Size > LvlSource.MaxBytes) throw new AssetFormatException($"'{file.Name}' is too large for a level ({file.Size:N0} bytes; at most {LvlSource.MaxBytes:N0}).");
        using var stream = file.Open();
        // the size of an entry is what the packfile claims: take it only when the data is there
        if (stream.Length < file.Size) throw new AssetFormatException($"'{file.Name}' ends after {stream.Length:N0} of its {file.Size:N0} bytes.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        if (memory.Length < file.Size) throw new AssetFormatException($"'{file.Name}' ends after {memory.Length:N0} of its {file.Size:N0} bytes.");
        return memory.ToArray();
    }

    private static JsonObject LevelFacts(RfLevel level)
    {
        var json = new JsonObject
        {
            ["kind"] = "level",
            ["game"] = level.IsRf2 ? "Red Faction II" : "Red Faction",
            ["formatVersion"] = level.Version,
            ["version"] = RflReader.DescribeVersion(level.Version).Label,
            ["levelName"] = level.Info?.Name ?? level.Header.LevelName,
            ["author"] = level.Info?.Author.Trim(),
            ["multiplayer"] = level.Info?.Multiplayer,
            ["rooms"] = level.StaticGeometry.Rooms.Length,
            ["faces"] = level.StaticGeometry.Faces.Length,
            ["lightmaps"] = level.Lightmaps.Length,
            ["brushes"] = Brushes(level.Brushes),
            ["movers"] = level.Movers.Length,
            ["objectCount"] = level.Objects.Count,
        };
        if (level.IsTruncated) json["truncated"] = true;
        return json;
    }

    private static JsonObject GroupFacts(RfGroupFile group) => new()
    {
        ["kind"] = "group file",
        ["game"] = "Red Faction",
        ["formatVersion"] = group.Version,
        ["groups"] = group.Groups.Length,
        ["faces"] = group.AllBrushes.Sum(b => b.Geometry.Faces.Length),
        ["brushes"] = Brushes([.. group.AllBrushes]),
        ["objectCount"] = group.Groups.Sum(g => g.Objects.Count),
    };

    private static JsonObject NgageFacts(RfLevel level, XffLevelData xff) => new()
    {
        ["kind"] = "level",
        ["game"] = "Red Faction for N-Gage",
        ["multiplayer"] = level.Objects.RespawnPoints.Length > 0,
        ["areas"] = xff.Areas.Length,
        ["triangles"] = xff.Triangles,
        ["portals"] = xff.Portals,
        ["brushes"] = Brushes(level.Brushes),
        ["objectCount"] = level.Objects.Count,
    };

    private static JsonObject Brushes(IReadOnlyList<RfBrush> brushes) => new()
    {
        ["total"] = brushes.Count,
        ["air"] = brushes.Count(b => b.IsAir),
        ["detail"] = brushes.Count(b => b.IsDetail),
        ["portal"] = brushes.Count(b => b.IsPortal),
    };

    private static void AddObjects(JsonObject json, LvlSource source)
    {
        var objects = source.Level is { } level ? level.Objects.All() : source.GroupFile!.Groups.SelectMany(g => g.Objects.All());
        json["objects"] = Counts(objects.Select(LvlExtras.TypeTitle));
    }

    /// <summary>How often each name occurs, the most frequent first.</summary>
    private static JsonArray Counts(IEnumerable<string> names) =>
        [.. names.GroupBy(n => n, StringComparer.Ordinal).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new JsonObject { ["type"] = g.Key, ["count"] = g.Count() })];

    private static JsonArray References(LvlSource source)
    {
        if (source.Level is { Xff: { } xff })
        {
            return
            [
                .. xff.Textures.Order(StringComparer.OrdinalIgnoreCase).Select(t => Reference(t, "texture")),
                .. xff.MissingFiles.Select(f => Reference(f, "scene", found: false)),
                .. xff.Scripts.Where(s => s.ScriptFile.Length > 0).Select(s => Reference(s.ScriptFile, "script", found: s.Found)),
            ];
        }
        if (source.GroupFile is { } group) return [.. LvlFactRows.TexturesOf(group).Select(t => Reference(t, "texture"))];
        return [.. RflReader.ReadSummary(source.Bytes, source.Name).References.Select(r =>
        {
            var json = Reference(r.Name, r.Kind.ToString().ToLowerInvariant());
            json["usedBy"] = JsonOutput.Array(r.Places);
            return json;
        })];
    }

    private static JsonObject Reference(string name, string kind, bool? found = null)
    {
        var json = new JsonObject { ["name"] = name, ["kind"] = kind };
        if (found is { } known) json["found"] = known;
        return json;
    }

    // ---- Cube engine maps --------------------------------------------------------------------------------------

    private static JsonObject OgzFacts(FileInput file, Session session, DetailLevel detail)
    {
        var map = OgzReader.Read(file.ReadAll(), file.Name);
        var json = CubeFacts(map.Game, map.Magic, map.Version, map.Title);
        json["worldSize"] = map.WorldSize;
        json["entityCount"] = map.Entities.Count(e => e.Kind != CubeEntityKind.None);
        if (detail == DetailLevel.Brief) return json;

        json["entities"] = Counts(map.Entities.Where(e => e.Kind != CubeEntityKind.None).Select(e => e.Name));
        if (map.EntitiesDropped > 0) json["entitiesTheGameLeavesOut"] = map.EntitiesDropped;
        json["cubes"] = new JsonObject { ["solid"] = map.Octree.Count(OgzLeafKind.Solid), ["deformed"] = map.Octree.Count(OgzLeafKind.Deformed), ["empty"] = map.Octree.Count(OgzLeafKind.Empty) };
        json["lightmaps"] = map.Lightmaps;
        json["variables"] = map.Variables.Length;
        var slots = CubeLevelConversion.SlotsOf(map, MapPath(file), InstallFolders(file, session)).Slots;
        AddInstall(json, slots.Script, slots.SlotCount);
        AddCubeReferences(json, CubeLevelConversion.TexturesOf(map, slots), slots.Skybox ?? map.Skybox);
        if (map.Notes.Length > 0) json["warnings"] = JsonOutput.Array(map.Notes);
        if (detail == DetailLevel.Full) json["levelInformation"] = Information(CubeLevelInfo.Ogz(map, SpaceOf(map.Game, map.WorldSize, 8), slots.Skybox, null, null));
        return json;
    }

    private static JsonObject CgzFacts(FileInput file, Session session, DetailLevel detail)
    {
        var map = CgzReader.Read(file.ReadAll(), file.Name);
        var json = CubeFacts(map.Game, map.Magic, map.Version, map.Title);
        json["worldSize"] = map.Grid.Size;
        json["entityCount"] = map.Entities.Count(e => e.Kind != CubeEntityKind.None);
        if (detail == DetailLevel.Brief) return json;

        json["entities"] = Counts(map.Entities.Where(e => e.Kind != CubeEntityKind.None).Select(e => e.Name));
        var g = map.Grid;
        json["cubes"] = new JsonObject
        {
            ["solid"] = g.CountOf(CgzCubeType.Solid),
            ["corner"] = g.CountOf(CgzCubeType.Corner),
            ["floorHeightfield"] = g.CountOf(CgzCubeType.FloorHeightfield),
            ["ceilingHeightfield"] = g.CountOf(CgzCubeType.CeilingHeightfield),
            ["space"] = g.CountOf(CgzCubeType.Space),
            ["semiSolid"] = g.CountOf(CgzCubeType.SemiSolid),
        };
        var slots = CubeLevelConversion.SlotsOf(map, MapPath(file), InstallFolders(file, session)).Slots;
        AddInstall(json, slots.Script, slots.SlotCount);
        AddCubeReferences(json, CubeLevelConversion.TexturesOf(map, slots), slots.Sky);
        if (map.Notes.Length > 0) json["warnings"] = JsonOutput.Array(map.Notes);
        if (detail == DetailLevel.Full) json["levelInformation"] = Information(CubeLevelInfo.Cgz(map, SpaceOf(map.Game, g.Size, 4), slots, null, null));
        return json;
    }

    private static JsonObject CubeFacts(CubeGame game, string magic, int version, string? title) => new()
    {
        ["kind"] = "Cube engine map",
        ["game"] = CubeLevelConversion.GameName(game),
        ["signature"] = magic,
        ["formatVersion"] = version,
        ["title"] = string.IsNullOrEmpty(title) ? null : CubeLevelInfo.PlainText(title),
    };

    private static CubeSpace SpaceOf(CubeGame game, int worldSize, int latticePerUnit) => new(game, worldSize, CubeConvertOptions.DefaultScale(game), latticePerUnit);

    /// <summary>Where the map is, for its own config beside it; an entry of a packfile has only its name.</summary>
    private static string MapPath(FileInput file) => file.DiskPath ?? Path.GetFileName(file.Name);

    /// <summary>The folders given with --install, or null to look for the install the map sits in (an entry sits in none).</summary>
    private static IReadOnlyList<string>? InstallFolders(FileInput file, Session session) =>
        session.InstallFolders.Count > 0 ? session.InstallFolders : file.DiskPath is null ? [] : null;

    private static void AddInstall(JsonObject json, CubeScript script, int slots) => json["configs"] = new JsonObject
    {
        ["textureSlots"] = slots,
        ["read"] = JsonOutput.Array(script.FilesRun),
        ["missing"] = JsonOutput.Array(script.Missing),
    };

    private static void AddCubeReferences(JsonObject json, IReadOnlyList<string> textures, string? sky)
    {
        var references = textures.Select(t => Reference(t, "texture"));
        if (!string.IsNullOrEmpty(sky)) references = references.Append(Reference(CubeLevelInfo.PlainText(sky), "sky"));
        json["references"] = new JsonArray([.. references]);
        json["referencesNote"] = "Paths in the source game's install. The map stores texture numbers: names need the game's configs (give its folder with --install when the map is elsewhere). Map models and sounds are not listed.";
    }

    /// <summary>The level information file's sections, as the import writes them beside the group file.</summary>
    private static JsonArray Information(string text) =>
        [.. CubeLevelInfo.Sections(text).Select(s => new JsonObject
        {
            ["section"] = s.Name,
            ["items"] = new JsonArray([.. s.Items.Select(i => i.Name is null
                ? new JsonObject { ["text"] = i.Value }
                : new JsonObject { ["name"] = i.Name, ["value"] = i.Value })]),
        })];
}
#endif
