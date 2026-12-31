using System.Globalization;
using Cairn.Formats;
using Cairn.Formats.Rfl;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;

namespace Cairn.Lvl.Conversion;

/// <summary>
/// A map model a Cube-engine map places (left out when the object filter leaves out Alpine meshes); the conversion
/// places each as an Alpine static mesh (<see cref="CubeMapModels"/>).
/// </summary>
/// <param name="Entity">The entity's index in the map.</param>
/// <param name="Slot">The map model slot the entity names.</param>
/// <param name="Name">The model's name in the configs' list, or null when the slot has none.</param>
/// <param name="Position">Where it stands, in RF metres.</param>
/// <param name="SourcePosition">Where it stands, in the map's units (Z up).</param>
/// <param name="Yaw">Degrees, in the game's convention.</param>
/// <param name="Pitch">Degrees (Tesseract; 0 in Sauerbraten).</param>
/// <param name="Roll">Degrees (Tesseract; 0 in Sauerbraten).</param>
/// <param name="Scale">Size factor (Tesseract's percentage / 100; 1 in Sauerbraten).</param>
public sealed record CubeMapModelPlacement(int Entity, int Slot, string? Name, Vector3 Position, Vector3 SourcePosition, float Yaw, float Pitch, float Roll, float Scale)
{
    /// <summary>
    /// A teleporter's model: the game spins it about the vertical axis through <see cref="Position"/>, so it becomes a
    /// looping <c>.vfx</c> (<see cref="CubeLevelConversion.TeleportSpinDegreesPerSecond"/>) instead of a <c>.v3m</c>.
    /// </summary>
    public bool Spins { get; init; }
}

/// <summary>Brush counts of a Cube-engine conversion.</summary>
public sealed record CubeBrushCounts(int Air, int Solid, int Detail)
{
    public int Total => Air + Solid + Detail;
}

/// <summary>
/// A Cube-engine map made ready for the group-file writer: the level (brushes and objects), what the preparation
/// reports, the textures to write beside the output, and the map models for the map model step (teleporters' models
/// among them, <see cref="CubeMapModelPlacement.Spins"/>). <see cref="Level"/>
/// is null when the map could not be converted (the issues say why).
/// </summary>
public sealed record CubePrepared(RfLevel? Level, ImmutableArray<LvlConvertIssue> Issues, ImmutableArray<LvlSideFile> SideFiles,
    ImmutableArray<CubeMapModelPlacement> MapModels, CubeBrushCounts Counts)
{
    /// <summary>How the map's coordinates became the level's (null when the map was not converted).</summary>
    public CubeSpace? Space { get; init; }

    /// <summary>The level information text written beside the group file (<see cref="CubeLevelInfo"/>), or null.</summary>
    public string? Info { get; init; }
}

/// <summary>
/// Converts Cube-engine maps to editor group files (<c>.rfg</c>): a Sauerbraten or Tesseract <c>.ogz</c> is read, its
/// texture slots resolved through the game install it sits in (when there is one), its octree turned into air, solid
/// and detail brushes (<see cref="OgzBrushBuilder"/>), its entities into Red Faction objects
/// (<see cref="CubeObjectTable"/>), and the result written through the level-to-group-file path, with the preparation's
/// entries leading the report and the textures copied beside the output. A Cube 1 or AssaultCube <c>.cgz</c> goes the
/// same way, its height grid carved by air boxes and corner prisms and refilled under slopes (<see cref="CgzBrushBuilder"/>).
/// </summary>
public static class CubeLevelConversion
{
    /// <summary>
    /// Above this many brushes the report warns and names the detail level that would bring the map under it.
    /// Provisional: chosen before RED was tried on converted maps; revisit when the author has built some.
    /// </summary>
    public const int BrushBudget = 5000;

    /// <summary>Above this many brushes the conversion is refused (naming the detail level to use): the group file would be too large to build in RED.</summary>
    public const int MaxBrushes = 250_000;

    /// <summary>A light whose radius is 0 (Sauerbraten: infinite) gets a range of the world's edge, at least this many metres.</summary>
    public const float MinInfiniteLightRange = 100f;

    /// <summary>Red Faction's gravity (m/s²), for jump pads.</summary>
    public const double RfGravity = 9.8;

    /// <summary>The gravity of Sauerbraten and Tesseract, in units per second squared.</summary>
    public const double CubeGravityUnits = 200;

    /// <summary>The radius of a converted jump pad, in the map's units (the games trigger pickups and pads about this close).</summary>
    public const float JumpPadRadiusUnits = 12;

    private const int SpotAttachUnits = 100;
    private const int Listed = 8;

    /// <summary>
    /// Converts an <c>.ogz</c> map to a group file (the target is always <see cref="LvlConvertTarget.Rfg"/>).
    /// </summary>
    /// <param name="file">The map file's bytes (gzip, as stored).</param>
    /// <param name="mapPath">The map's path (its name names the output; its folder is where the game install is looked for).</param>
    /// <param name="options">The options; <see cref="LvlConvertOptions.Cube"/> holds the map's own.</param>
    /// <param name="installRoots">
    /// The game install's folders, searched in order as one install; null finds the install by walking up from
    /// <paramref name="mapPath"/>; empty uses none (textures named by index).
    /// </param>
    /// <param name="cancellationToken">Stops the conversion.</param>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static LvlConversion ConvertOgz(byte[] file, string mapPath, LvlConvertOptions? options = null, IReadOnlyList<string>? installRoots = null, CancellationToken cancellationToken = default)
    {
        options ??= new LvlConvertOptions();
        var prepared = PrepareOgz(file, mapPath, options, installRoots, cancellationToken);
        return ToRfg(prepared, Path.GetFileName(mapPath), options, cancellationToken);
    }

    /// <summary>
    /// Converts a Cube 1 or AssaultCube <c>.cgz</c> map to a group file (the target is always <see cref="LvlConvertTarget.Rfg"/>).
    /// </summary>
    /// <param name="file">The map file's bytes (gzip, as stored).</param>
    /// <param name="mapPath">The map's path (its name names the output; its folder is where the game install is looked for).</param>
    /// <param name="options">The options; <see cref="LvlConvertOptions.Cube"/> holds the map's own.</param>
    /// <param name="installRoots">
    /// The game install's folders, searched in order as one install; null finds the install by walking up from
    /// <paramref name="mapPath"/>; empty uses none (textures named by index).
    /// </param>
    /// <param name="cancellationToken">Stops the conversion.</param>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static LvlConversion ConvertCgz(byte[] file, string mapPath, LvlConvertOptions? options = null, IReadOnlyList<string>? installRoots = null, CancellationToken cancellationToken = default)
    {
        options ??= new LvlConvertOptions();
        var prepared = PrepareCgz(file, mapPath, options, installRoots, cancellationToken);
        return ToRfg(prepared, Path.GetFileName(mapPath), options, cancellationToken);
    }

    /// <summary>
    /// Writes a prepared map through the level-to-group-file path; its entries lead the report and its textures and meshes
    /// go beside the output, never over another file of the same name (<see cref="CubeSideFiles"/>).
    /// </summary>
    public static LvlConversion ToRfg(CubePrepared prepared, string sourceName, LvlConvertOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        if (prepared.Level is null)
            return new LvlConversion(LvlConvertTarget.Rfg, new LvlConvertReport { Issues = prepared.Issues }, null, null);
        var input = new LvlConvertInput { Name = sourceName, Level = prepared.Level };
        // brushes go over whole, so the face filter (which applies to compiled geometry) is cleared
        var rfg = options with { Target = LvlConvertTarget.Rfg, Geometry = LvlGeometryChoice.Brushes, ExcludedFaceClasses = RfFaceClass.Normal, IncludeNormalFaces = true };
        return LvlConverter.Convert(input, rfg, Path.ChangeExtension(sourceName, ".rfg"), cancellationToken).WithCubeSideFiles(prepared.Issues, prepared.SideFiles, prepared.Info);
    }

    /// <summary>Reads an <c>.ogz</c> map and builds its brushes, objects and texture copies (see <see cref="ConvertOgz"/>).</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static CubePrepared PrepareOgz(byte[] file, string mapPath, LvlConvertOptions options, IReadOnlyList<string>? installRoots = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentException.ThrowIfNullOrEmpty(mapPath);
        ArgumentNullException.ThrowIfNull(options);
        var r = new LvlReportBuilder();
        var cube = options.Cube;
        string name = Path.GetFileName(mapPath);
        CubePrepared Refused() => new(null, r.Build().Issues, [], [], new CubeBrushCounts(0, 0, 0));

        if (!CubeConvertOptions.IsValidDetailLevel(cube.DetailLevel))
        {
            r.Error(LvlConvertCodes.CubeLevel, $"The detail level {cube.DetailLevel} is not one of {string.Join(", ", CubeConvertOptions.DetailLevels)}.", LvlIssueKind.Dropped);
            return Refused();
        }
        if (!NamePrefixValid(cube, r)) return Refused();
        OgzMap map;
        try
        {
            map = OgzReader.Read(file, name);
        }
        catch (AssetFormatException e)
        {
            r.Error(LvlConvertCodes.CubeLevel, $"The map could not be read: {e.Message}", LvlIssueKind.Dropped);
            return Refused();
        }
        float scale = cube.ScaleFor(map.Game);
        if (!CubeConvertOptions.IsValidScale(scale))
        {
            r.Error(LvlConvertCodes.CubeLevel, $"The scale must be from {F(CubeConvertOptions.MinScale)} to {F(CubeConvertOptions.MaxScale)} metres per unit.", LvlIssueKind.Dropped);
            return Refused();
        }

        // Texture slots from the install the map sits in (or the folders given).
        var (slots, images, hasInstall) = SlotsOf(map, mapPath, installRoots, ct);
        ct.ThrowIfCancellationRequested();

        var (builder, plan) = OgzBrushBuilder.Plan(map.Octree, cube.DetailLevel, ct);
        var space = new CubeSpace(map.Game, map.WorldSize, scale, 8, builder.Centre(plan));
        if (plan.BrushCount > MaxBrushes)
        {
            var (coarser, fits) = CoarserLevel(map.Octree, cube.DetailLevel, MaxBrushes, ct);
            r.Error(LvlConvertCodes.CubeBrushBudget, $"At detail level {cube.DetailLevel} the map makes {N(plan.BrushCount)} brushes, more than the {N(MaxBrushes)} a group file is made with. "
                + coarser + (fits ? " Convert again at that detail level." : ""), LvlIssueKind.LimitBroken);
            return Refused();
        }

        var textures = new CubeTextureSet(slots.Resolve, images, cube.CopyTextures, cube.NamePrefix, slots.Material, cube.MaterialMaps);
        foreach (var (index, alpha) in builder.UsedTextures(plan)) textures.Use(index, alpha);
        textures.Prepare(ct);
        var emitter = new CubeBrushEmitter(space, r);
        builder.Emit(plan, map.Game, textures, emitter, out int skyFaces);

        int air = emitter.Brushes.Count(b => b.IsAir), detail = emitter.Brushes.Count(b => b.IsDetail);
        var counts = new CubeBrushCounts(air, emitter.Brushes.Count - air - detail, detail);

        Source(map, scale, plan, counts, space.Centre, r);
        Geometry(map, plan, r);
        if (counts.Total > BrushBudget)
            r.Warning(LvlConvertCodes.CubeBrushBudget, $"The group file has {N(counts.Total)} brushes, more than the {N(BrushBudget)} RED builds comfortably (a provisional figure). "
                + CoarserLevel(map.Octree, cube.DetailLevel, BrushBudget, ct).Text, LvlIssueKind.LimitBroken);
        Materials(map, plan, r);
        textures.Report(r, LvlConvertCodes.CubeTextures, hasInstall);
        Script(slots, r);
        Sky(map, slots, skyFaces, r);
        if (emitter.AtOrigin > 0)
            r.Info(LvlConvertCodes.CubeGeometry, $"{LvlReportBuilder.Count(emitter.AtOrigin, "brush is", "brushes are")} placed at the origin: at this scale the map's corners are not exact in single precision, so the corners carry the whole position.", LvlIssueKind.Approximated);
        emitter.Summarise();

        var (objects, models) = Objects(map, slots, space, cube.Objects, emitter.Brushes.Count + 1, p => SolidAt(map.Octree, plan.DetailLevel, p), r);
        var meshes = MapModels(map.Game, space, models, p => new CubeModelSlot(p.Name), images, textures, emitter.Brushes.Count + 1 + r.Objects, p => SolidAt(map.Octree, plan.DetailLevel, p), r, ct);
        var level = new RfLevel { Name = name, Brushes = [.. emitter.Brushes], Objects = WithScriptNames(objects with { AlpineMeshes = meshes.Meshes }) };
        string info = CubeLevelInfo.Ogz(map, space, slots.Skybox, counts, level.Objects, textures.Materials, textures.SeeThrough, plan);
        InfoReport(name, r);
        return new CubePrepared(level, r.Build().Issues, [.. textures.SideFiles, .. meshes.Files], models, counts) { Space = space, Info = info };
    }

    /// <summary>
    /// What the configs a map runs set (texture slots, map models, sky), the images of its install (null without one),
    /// and whether the install's own settings were found. See <see cref="ConvertOgz"/> for the parameters.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static (CubeTextures Slots, CubeFiles? Images, bool HasInstall) SlotsOf(OgzMap map, string mapPath, IReadOnlyList<string>? installRoots, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(map);
        var roots = Roots(map.Game, mapPath, installRoots);
        if (roots.Count == 0) return (CubeTextures.Empty(map.Game), null, false);
        var scripts = CubeFiles.FromFolders(roots);
        bool hasInstall = scripts.Exists(CubeInstall.DefaultSettings(map.Game));
        return (CubeTextures.ForMap(map, mapPath, new CubeInstall(map.Game, roots[0], hasInstall), scripts, ct), CubeFiles.FromFolders(roots, MaxImageBytes), hasInstall);
    }

    /// <summary>The same for a <c>.cgz</c> map, whose embedded configs run too.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static (CgzTextures Slots, CubeFiles? Images, bool HasInstall) SlotsOf(CgzMap map, string mapPath, IReadOnlyList<string>? installRoots, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(map);
        var roots = Roots(map.Game, mapPath, installRoots);
        if (roots.Count == 0) return (CgzTextures.Empty(map), null, false);
        var scripts = CubeFiles.FromFolders(roots);
        bool hasInstall = scripts.Exists(CubeInstall.DefaultSettings(map.Game));
        return (CgzTextures.ForMap(map, mapPath, new CubeInstall(map.Game, roots[0], hasInstall), scripts, ct), CubeFiles.FromFolders(roots, MaxImageBytes), hasInstall);
    }

    /// <summary>The images of the texture slots a map's brushes show (the sky left out), each once, by name; none without slots.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static IReadOnlyList<string> TexturesOf(OgzMap map, CubeTextures slots, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(slots);
        if (slots.SlotCount == 0) return [];
        var (builder, plan) = OgzBrushBuilder.Plan(map.Octree, new CubeConvertOptions().DetailLevel, ct);
        return Images(builder.UsedTextures(plan).Select(u => u.Index), slots.Resolve);
    }

    /// <summary>The same for a <c>.cgz</c> map.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static IReadOnlyList<string> TexturesOf(CgzMap map, CgzTextures slots, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(slots);
        return slots.SlotCount == 0 ? [] : Images(CgzBrushBuilder.UsedTextures(CgzBrushBuilder.Plan(map, ct: ct), ct), slots.Resolve);
    }

    private static IReadOnlyList<string> Images(IEnumerable<int> used, Func<int, CubeFaceTexture> resolve) =>
        [.. used.Distinct().Select(resolve).Where(t => !t.IsSky).Select(t => t.Image).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)];

    private static IReadOnlyList<string> Roots(CubeGame game, string mapPath, IReadOnlyList<string>? installRoots) =>
        installRoots ?? (File.Exists(mapPath) ? [CubeInstall.Find(mapPath, game).Root] : []);

    /// <summary>The report's line naming the level information file (<see cref="CubeLevelInfo"/>).</summary>
    private static void InfoReport(string mapName, LvlReportBuilder r)
    {
        string stem = Path.GetFileNameWithoutExtension(mapName);
        r.Info(LvlConvertCodes.CubeLevel, $"What the map says about itself that a group file cannot carry (title, sunlight, ambient light, fog, sky, water, every map variable, the entities) "
            + $"is written beside the group file in a text file named after it, {stem}{CubeLevelInfo.Suffix} beside {stem}.rfg, for RED's level properties.");
    }

    /// <summary>Converts the map models (<see cref="CubeMapModels"/>), counts their objects and skins in the report, and reports the names made.</summary>
    private static CubeMapModels.Result MapModels(CubeGame game, CubeSpace space, ImmutableArray<CubeMapModelPlacement> models, Func<CubeMapModelPlacement, CubeModelSlot> slotOf,
        CubeFiles? files, CubeTextureSet textures, int firstUid, Func<Vector3, bool> solidAt, LvlReportBuilder r, CancellationToken ct)
    {
        var result = CubeMapModels.Convert(game, space, models, slotOf, files, textures, new HashSet<string>(StringComparer.OrdinalIgnoreCase), firstUid, solidAt, r, ct);
        r.Objects += result.Meshes.Length;
        r.Textures = textures.SideFiles.Length;
        textures.ReportNames(r, LvlConvertCodes.CubeTextures, textures.SideFiles.Length + result.Files.Length);
        return result;
    }

    /// <summary>
    /// Whether a map point (world units) is inside a solid cube of the octree, the solid the air brushes leave (a
    /// deformed cube's cell is carved, so it is not solid; nor is one with the alpha material). Where the detail level merged smaller cubes the answer is
    /// not known here, and false.
    /// </summary>
    private static bool SolidAt(OgzOctree tree, int detailLevel, Vector3 p) =>
        float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z)
        && tree.Locate((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y), (int)MathF.Floor(p.Z), detailLevel > 1 ? detailLevel : 0, out int leaf, out _, out _, out _, out _)
        && leaf >= 0 && tree[leaf] is { Kind: OgzLeafKind.Solid, IsAlpha: false };

    /// <summary>
    /// Whether a map point (world units) is inside solid geometry of a <c>.cgz</c> grid, as the cube's stored type and
    /// heights say: a solid cube, or below its floor or above its ceiling (heightfield slopes and corner halves are not
    /// looked at). Off the grid is solid.
    /// </summary>
    private static bool CgzSolidAt(CgzMap map, Vector3 p)
    {
        if (!(float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z))) return false;
        int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y);
        var g = map.Grid;
        if (!g.Contains(x, y)) return true;
        int k = y * g.Size + x;
        return g.Types[k] switch
        {
            CgzCubeType.Solid or CgzCubeType.SemiSolid => true,
            CgzCubeType.Corner => false,
            _ => p.Z < g.Floors[k] || p.Z > g.Ceilings[k],
        };
    }

    /// <summary>False, with the report's error, when the name prefix is not one <see cref="CubeConvertOptions.IsValidNamePrefix"/> accepts.</summary>
    private static bool NamePrefixValid(CubeConvertOptions cube, LvlReportBuilder r)
    {
        if (CubeConvertOptions.IsValidNamePrefix(cube.NamePrefix)) return true;
        r.Error(LvlConvertCodes.CubeLevel, $"The name prefix \"{cube.NamePrefix}\" is not usable: {CubeConvertOptions.NamePrefixRule}.", LvlIssueKind.Dropped);
        return false;
    }

    /// <summary>The largest image read for a texture copy.</summary>
    private const int MaxImageBytes = 64 << 20;

    /// <summary>
    /// The sentence naming the first coarser detail level whose brushes fit <paramref name="limit"/> (a level at which
    /// the map converts to nothing is never named as one to use), and whether there is such a level.
    /// </summary>
    private static (string Text, bool Fits) CoarserLevel(OgzOctree tree, int level, int limit, CancellationToken ct)
    {
        int last = 0, count = 0, empty = 0;
        foreach (int l in CubeConvertOptions.DetailLevels.Where(l => l > level))
        {
            int c = OgzBrushBuilder.Plan(tree, l, ct).Plan.BrushCount;
            if (c == 0)
            {
                if (empty == 0) empty = l;
                continue;
            }
            (last, count) = (l, c);
            if (c <= limit) return ($"Detail level {l} makes {N(c)} brushes.", true);
        }
        string nothing = empty == 0 ? "" : $"from detail level {empty} the map converts to nothing";
        if (last != 0) return ($"Even detail level {last} makes {N(count)} brushes{(empty == 0 ? "" : "; " + nothing)}.", false);
        return (empty == 0 ? "No coarser detail level is offered." : $"No coarser detail level helps: {nothing}.", false);
    }

    // ---------------------------------------------------------------- .cgz

    /// <summary>Cube 1's jump: the upward speed it gives (cube units).</summary>
    public const double Cube1JumpSpeed = 1.7;

    /// <summary>How high Cube 1's jump lifts the player, in cubes (simulated 3.2 to 4.2 with the game's frame rates; the middle).</summary>
    public const double Cube1JumpHeight = 3.7;

    /// <summary>How close to a Cube 1 jump pad the player is pushed, in cubes.</summary>
    public const float Cube1JumpPadRadius = 2.5f;

    /// <summary>
    /// How far a <c>.cgz</c> map's items (CTF flags included) and multiplayer respawn points are raised above where the
    /// game shows them, in Red Faction metres whatever the map's scale. The games store them at floor level, while a
    /// Red Faction item or respawn point placed exactly on the floor sits partly inside it; one metre clears the floor.
    /// Lights, map models and jump pads stay where they are.
    /// </summary>
    public const float CgzObjectLift = 1.0f;

    /// <summary>The class name Red Faction's levels give push regions.</summary>
    public const string PushRegionClass = "Push Region";

    /// <summary>
    /// A converted jump pad's push region flags (<see cref="RfPushRegion.Packed"/>, no turbulence): 0x40 jump pad and
    /// 0x01 mass independent, so the push launches every player alike (the author set 0x01 on a converted pad by hand).
    /// </summary>
    public const uint JumpPadFlags = 0x40 | 0x01;

    /// <summary>The script name Red Faction's editor gives a new multiplayer respawn point (respawn points have no class name).</summary>
    public const string RespawnPointScriptName = "Multiplayer Respawn Point";

    /// <summary>The script name Alpine Faction's editor gives a new static mesh (meshes have no class name).</summary>
    public const string MeshScriptName = "Mesh";

    /// <summary>
    /// Fills every blank script name as Red Faction's editor names a newly placed object: lights, items (CTF flags
    /// included) and push regions take their class name, respawn points and static meshes the editor's default names.
    /// </summary>
    internal static RfObjectSet WithScriptNames(RfObjectSet o) => o with
    {
        Lights = [.. o.Lights.Select(x => x.ScriptName.Length > 0 ? x : x with { ScriptName = x.ClassName })],
        Items = [.. o.Items.Select(x => x.ScriptName.Length > 0 ? x : x with { ScriptName = x.ClassName })],
        PushRegions = [.. o.PushRegions.Select(x => x.ScriptName.Length > 0 ? x : x with { ScriptName = x.ClassName })],
        RespawnPoints = [.. o.RespawnPoints.Select(x => x.ScriptName.Length > 0 ? x : x with { ScriptName = RespawnPointScriptName })],
        AlpineMeshes = [.. o.AlpineMeshes.Select(x => x.ScriptName.Length > 0 ? x : x with { ScriptName = MeshScriptName })],
    };

    /// <summary>Reads a <c>.cgz</c> map and builds its brushes, objects and texture copies (see <see cref="ConvertCgz"/>).</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static CubePrepared PrepareCgz(byte[] file, string mapPath, LvlConvertOptions options, IReadOnlyList<string>? installRoots = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentException.ThrowIfNullOrEmpty(mapPath);
        ArgumentNullException.ThrowIfNull(options);
        var r = new LvlReportBuilder();
        var cube = options.Cube;
        string name = Path.GetFileName(mapPath);
        CubePrepared Refused() => new(null, r.Build().Issues, [], [], new CubeBrushCounts(0, 0, 0));

        if (!NamePrefixValid(cube, r)) return Refused();
        CgzMap map;
        try
        {
            map = CgzReader.Read(file, name);
        }
        catch (AssetFormatException e)
        {
            r.Error(LvlConvertCodes.CubeLevel, $"The map could not be read: {e.Message}", LvlIssueKind.Dropped);
            return Refused();
        }
        float scale = cube.ScaleFor(map.Game);
        if (!CubeConvertOptions.IsValidScale(scale))
        {
            r.Error(LvlConvertCodes.CubeLevel, $"The scale must be from {F(CubeConvertOptions.MinScale)} to {F(CubeConvertOptions.MaxScale)} metres per unit.", LvlIssueKind.Dropped);
            return Refused();
        }

        // Texture slots from the install the map sits in (or the folders given), then the map's embedded configs.
        var (slots, images, hasInstall) = SlotsOf(map, mapPath, installRoots, ct);
        ct.ThrowIfCancellationRequested();

        var space = new CubeSpace(map.Game, map.Grid.Size, scale, 4);
        var plan = CgzBrushBuilder.Plan(map, cube.SplitWalls, ct);
        if (plan.BrushCount > MaxBrushes)
        {
            r.Error(LvlConvertCodes.CubeBrushBudget, $"The map makes {N(plan.BrushCount)} brushes, more than the {N(MaxBrushes)} a group file is made with.", LvlIssueKind.LimitBroken);
            return Refused();
        }

        var textures = new CubeTextureSet(slots.Resolve, images, cube.CopyTextures, cube.NamePrefix);
        foreach (int index in CgzBrushBuilder.UsedTextures(plan, ct)) textures.Use(index);
        textures.Prepare(ct);
        var emitter = new CubeBrushEmitter(space, r);
        CgzBrushBuilder.Emit(plan, textures, emitter, out int skyFaces, ct);

        int air = emitter.Brushes.Count(b => b.IsAir), detail = emitter.Brushes.Count(b => b.IsDetail);
        var counts = new CubeBrushCounts(air, emitter.Brushes.Count - air - detail, detail);

        CgzSource(map, scale, plan, counts, cube, r);
        CgzGeometry(plan, r);
        if (counts.Total > BrushBudget)
            r.Warning(LvlConvertCodes.CubeBrushBudget, $"The group file has {N(counts.Total)} brushes, more than the {N(BrushBudget)} RED builds comfortably (a provisional figure). A .cgz grid has no detail level: every open square is kept.", LvlIssueKind.LimitBroken);
        CgzMaterials(map, plan, r);
        textures.Report(r, LvlConvertCodes.CubeTextures, hasInstall);
        Script(slots.Script, slots.SlotCount, r);
        if (map.EmbeddedConfigs.Length > 0)
            r.Info(LvlConvertCodes.CubeTextures, $"The map's embedded config ran {(map.AutoMapConfig ? "alone, as the game runs it for this map" : "after the files")}.");
        CgzSky(slots, skyFaces, r);
        if (emitter.AtOrigin > 0)
            r.Info(LvlConvertCodes.CubeGeometry, $"{LvlReportBuilder.Count(emitter.AtOrigin, "brush is", "brushes are")} placed at the origin: at this scale the map's corners are not exact in single precision, so the corners carry the whole position.", LvlIssueKind.Approximated);
        emitter.Summarise();

        var (objects, models) = CgzObjects(map, slots, space, cube.Objects, emitter.Brushes.Count + 1, p => CgzSolidAt(map, p), r);
        CubeModelSlot SlotOf(CubeMapModelPlacement p) => p.Spins ? new CubeModelSlot(p.Name, 0, false)
            : p.Slot >= 0 && p.Slot < slots.MapModels.Count && slots.MapModels[p.Slot] is { } mm
            ? new CubeModelSlot(mm.Name, map.Game == CubeGame.Cube1 ? mm.Snap : 0, mm.Height > 0)
            : new CubeModelSlot(null);
        var meshes = MapModels(map.Game, space, models, SlotOf, images, textures, emitter.Brushes.Count + 1 + r.Objects, p => CgzSolidAt(map, p), r, ct);
        var level = new RfLevel { Name = name, Brushes = [.. emitter.Brushes], Objects = WithScriptNames(objects with { AlpineMeshes = meshes.Meshes }) };
        string info = CubeLevelInfo.Cgz(map, space, slots, counts, level.Objects);
        InfoReport(name, r);
        return new CubePrepared(level, r.Build().Issues, [.. textures.SideFiles, .. meshes.Files], models, counts) { Space = space, Info = info };
    }

    /// <summary>The game's name in words.</summary>
    public static string GameName(CubeGame game) => game switch
    {
        CubeGame.Cube1 => "Cube 1",
        CubeGame.AssaultCube => "AssaultCube",
        CubeGame.Tesseract => "Tesseract",
        _ => "Sauerbraten",
    };

    private static void CgzSource(CgzMap map, float scale, CgzBrushPlan plan, CubeBrushCounts counts, CubeConvertOptions cube, LvlReportBuilder r)
    {
        bool own = Math.Abs(scale - CubeConvertOptions.DefaultScale(map.Game)) < 1e-9;
        int size = map.Grid.Size;
        r.Info(LvlConvertCodes.CubeLevel, $"A{(map.Game == CubeGame.AssaultCube ? "n" : "")} {GameName(map.Game)} map{Title(map.Title)}, {map.Magic} version {map.Version}: a grid of {N(size)} x {N(size)} cubes, {F(size * (double)scale)} m across at {F(scale)} m per cube"
            + (own ? " (the game's own scale, derived from the player's size)." : $" (the game's own is {F(CubeConvertOptions.DefaultScale(map.Game))})."));
        int flat = plan.HeightfieldSquares - plan.SlopedSquares;
        string slopes = plan.SlopedSquares > 0 ? $"the slopes of {LvlReportBuilder.Count(plan.SlopedSquares, "sloped heightfield square")}" : "no heightfield square is sloped";
        if (flat > 0) slopes += $"; {LvlReportBuilder.Count(flat, "heightfield square lies", "heightfield squares lie")} flat";
        r.Info(LvlConvertCodes.CubeLevel, $"The world is solid and carved by air brushes: {N(counts.Air)} air (over {N(plan.OpenSquares)} open squares and {N(plan.CornerBlocks.Values.Sum())} corner blocks), "
            + $"then {N(counts.Solid)} solid brushes ({slopes}), in that order.");
        foreach (string note in map.Notes) r.Info(LvlConvertCodes.CubeLevel, "Reading: " + note, LvlIssueKind.Approximated);
        if (cube.DetailLevel != 1)
            r.Info(LvlConvertCodes.CubeGeometry, $"The detail level ({cube.DetailLevel}) applies to .ogz maps; a .cgz grid always converts whole.");
    }

    private static void CgzGeometry(CgzBrushPlan plan, LvlReportBuilder r)
    {
        if (plan.CornerBlocks.Count > 0)
            r.Info(LvlConvertCodes.CubeGeometry, $"Corner cubes are cut on their diagonal, the diagonal wall textured from the solid side, and joined to the air beside them: {string.Join(", ", plan.CornerBlocks.Select(b => b.Key == 1 ? $"{N(b.Value)} single" : $"{N(b.Value)} of {b.Key}x{b.Key}"))}"
                + " (the games draw an aligned block of corners as one big corner).");
        if (plan.CornerHoles > 0)
            r.Info(LvlConvertCodes.CubeGeometry, $"{LvlReportBuilder.Count(plan.CornerHoles, "corner block has", "corner blocks have")} no matching solid sides, so the games draw no floor there; left solid.", LvlIssueKind.Dropped);
        if (plan.HeightfieldSquares > 0)
            r.Info(LvlConvertCodes.CubeGeometry, $"Heightfield squares are carved to their lowest floor (highest ceiling) corner and refilled up to the slope by {LvlReportBuilder.Count(plan.Prisms.Count, "solid prism")}, each over a convex patch of triangles on one plane; the triangles split as the games split them.");
        if (plan.SplitSides > 0)
            r.Info(LvlConvertCodes.CubeGeometry, $"Air brush sides that show more than one wall texture are split into one wall face per texture ({LvlReportBuilder.Count(plan.SplitSides, "extra face")}).");
        if (plan.SideConflicts > 0)
            r.Info(LvlConvertCodes.CubeGeometry, $"{LvlReportBuilder.Count(plan.SideConflicts, "square side shows", "square sides show")} a lower and an upper wall of different textures; the air brush side takes the lower wall's.", LvlIssueKind.Approximated);
        if (plan.TriggerDoors > 0)
            r.Info(LvlConvertCodes.CubeGeometry, $"{LvlReportBuilder.Count(plan.TriggerDoors, "trigger door cube")} (stored open, closed when the map starts) {(plan.TriggerDoors == 1 ? "is" : "are")} built solid; the doors do not open.", LvlIssueKind.Approximated);
        if (plan.SemiSolid > 0)
            r.Info(LvlConvertCodes.CubeGeometry, $"{LvlReportBuilder.Count(plan.SemiSolid, "SEMISOLID cube")} {(plan.SemiSolid == 1 ? "is" : "are")} built solid (the games draw their walls as a solid cube's).", LvlIssueKind.Approximated);
        if (plan.BorderOpen > 0)
            r.Info(LvlConvertCodes.CubeGeometry, $"{LvlReportBuilder.Count(plan.BorderOpen, "open cube lies", "open cubes lie")} in the grid's unused two-cube border; left solid.", LvlIssueKind.Dropped);
    }

    private static void CgzMaterials(CgzMap map, CgzBrushPlan plan, LvlReportBuilder r)
    {
        var g = map.Grid;
        int below = 0;
        for (int k = 0; k < g.Count; k++)
            if (g.Types[k] is not (CgzCubeType.Solid or CgzCubeType.Corner) && g.Floors[k] < map.WaterLevel) below++;
        if (below > 0)
            r.Info(LvlConvertCodes.CubeMaterials, $"The water level ({F(map.WaterLevel)} cubes) is not converted: {LvlReportBuilder.Count(below, "open square has its", "open squares have their")} floor below it. Add a liquid region in RED.", LvlIssueKind.Dropped);
        if (plan.ClipCubes + plan.PlayerClipCubes > 0)
            r.Info(LvlConvertCodes.CubeMaterials, $"Tag clips are not converted (invisible walls over a cube's whole column): {LvlReportBuilder.Count(plan.ClipCubes, "cube clips", "cubes clip")} everything, {LvlReportBuilder.Count(plan.PlayerClipCubes, "cube clips", "cubes clip")} players.", LvlIssueKind.Dropped);
    }

    private static void CgzSky(CgzTextures slots, int skyFaces, LvlReportBuilder r)
    {
        string what = slots.Sky is { Length: > 0 } sky ? $"The map's skybox is {sky}" + (slots.SkyImage("ft") is { } image ? $" ({image} and its other sides)" : "") : "The map names no skybox";
        r.Info(LvlConvertCodes.CubeSky, $"{what}; {SkyFaces(skyFaces)} (faces with the sky texture, slot 0). Set the level's sky in RED.", LvlIssueKind.Approximated);
    }

    /// <summary>The height an entity at grid point (x, y) stands on: the stored floor of the cube there (the games ignore heightfield slopes here), or its own height off the grid.</summary>
    private static int FloorAt(CgzMap map, CgzEntity e) => map.Grid.Contains(e.X, e.Y) ? map.Grid.Floors[e.Y * map.Grid.Size + e.X] : e.Z;

    private static (RfObjectSet Objects, ImmutableArray<CubeMapModelPlacement> Models) CgzObjects(CgzMap map, CgzTextures slots, CubeSpace space, LvlObjectKinds kinds, int firstUid,
        Func<Vector3, bool> solidAt, LvlReportBuilder r)
    {
        var lights = new List<RfLight>();
        var items = new List<RfItem>();
        var spawns = new List<RfRespawnPoint>();
        var pads = new List<RfPushRegion>();
        var teleports = new List<CubeTele>();
        var dests = new List<CubeTele>();
        var models = ImmutableArray.CreateBuilder<CubeMapModelPlacement>();
        var converted = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var approximate = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var notConverted = new SortedDictionary<string, (int Count, string Why)>(StringComparer.Ordinal);
        int filtered = 0;
        int uid = firstUid;
        bool ac = map.Game == CubeGame.AssaultCube;
        var g = map.Grid;
        var lift = new Vector3(0, CgzObjectLift, 0);

        void Skip(CgzEntity e, string why)
        {
            var (count, _) = notConverted.GetValueOrDefault(e.Name);
            notConverted[e.Name] = (count + 1, why);
        }
        void Done(CgzEntity e, bool exact) => (exact ? converted : approximate)[e.Name] = (exact ? converted : approximate).GetValueOrDefault(e.Name) + 1;
        bool Wanted(LvlObjectKinds kind)
        {
            if ((kinds & kind) == kind) return true;
            filtered++;
            return false;
        }

        for (int i = 0; i < map.Entities.Length; i++)
        {
            var e = map.Entities[i];
            if (e.Kind == CubeEntityKind.None) continue;
            var row = CubeObjectTable.Find(map.Game, e.Kind);
            if (row is null)
            {
                Skip(e, "no Red Faction counterpart");
                continue;
            }
            int floor = FloorAt(map, e);
            switch (row.Target)
            {
                case CubeObjectTarget.NotConverted:
                    Skip(e, row.Note);
                    break;
                case CubeObjectTarget.Light:
                {
                    if (!Wanted(LvlObjectKinds.Lights)) break;
                    if (e.Attr1 <= 0)
                    {
                        Skip(e, "a light of radius 0 or less gives no light");
                        break;
                    }
                    int red = e.Attr2, green = e.Attr3, blue = e.Attr4;
                    if (green == 0 && blue == 0) green = blue = red; // a white light given as one brightness
                    // the games light in two dimensions; keep the height it was placed at, inside its cube's column
                    double z = e.Z;
                    if (g.Contains(e.X, e.Y) && g.Types[e.Y * g.Size + e.X] != CgzCubeType.Solid)
                        z = Math.Clamp(z, floor, Math.Max(floor, (int)g.Ceilings[e.Y * g.Size + e.X]));
                    lights.Add(SteadyLight(uid++, space.Point(e.X, e.Y, z), new RflColor(Byte(red), Byte(green), Byte(blue), 255), space.Length(e.Attr1)));
                    Done(e, row.Exact);
                    break;
                }
                case CubeObjectTarget.RespawnPoint:
                {
                    if (!Wanted(LvlObjectKinds.Spawns)) break;
                    int team = ac ? e.Attr2 : 100;
                    spawns.Add(new RfRespawnPoint
                    {
                        Uid = uid++,
                        Position = space.Point(e.X, e.Y, floor) + lift,
                        Orientation = space.Yaw(e.Real(1)),
                        RedTeam = team != 1,
                        BlueTeam = team != 0,
                        Bot = true,
                    });
                    Done(e, row.Exact);
                    break;
                }
                case CubeObjectTarget.CtfFlag:
                {
                    if (!Wanted(LvlObjectKinds.Items)) break;
                    if (e.Attr2 is not (0 or 1))
                    {
                        Skip(e, "a flag of no team (team " + e.Attr2.ToString(CultureInfo.InvariantCulture) + ")");
                        break;
                    }
                    items.Add(new RfItem { Uid = uid++, ClassName = e.Attr2 == 1 ? "flag_blue" : "flag_red", Position = space.Point(e.X, e.Y, floor) + lift, Orientation = space.Yaw(e.Real(1)), Count = 1, RespawnTime = -1 });
                    Done(e, row.Exact);
                    break;
                }
                case CubeObjectTarget.Item:
                    if (!Wanted(LvlObjectKinds.Items)) break;
                    items.Add(new RfItem { Uid = uid++, ClassName = row.ClassName, Position = space.Point(e.X, e.Y, floor + e.Real(1)) + lift, Count = row.Count, RespawnTime = row.RespawnTime });
                    Done(e, row.Exact);
                    break;
                case CubeObjectTarget.JumpPad:
                {
                    if (!Wanted(LvlObjectKinds.Regions)) break;
                    // Cube 1 adds attr3 / 10 (x), attr2 / 10 (y), both signed bytes, and attr1 / 10 (up) to the velocity
                    double vx = (sbyte)e.Attr3 / 10.0, vy = (sbyte)e.Attr2 / 10.0, vz = e.Attr1 / 10.0;
                    double speed = Math.Sqrt(vx * vx + vy * vy + vz * vz) / Cube1JumpSpeed * Math.Sqrt(2 * RfGravity * Cube1JumpHeight * space.MetresPerUnit);
                    if (!(speed > 0))
                    {
                        Skip(e, "a jump pad that pushes nowhere");
                        break;
                    }
                    pads.Add(new RfPushRegion
                    {
                        Uid = uid++,
                        ClassName = PushRegionClass,
                        Position = space.Point(e.X, e.Y, floor),
                        Orientation = CubeSpace.Facing(space.Direction(vx, vy, vz)),
                        Shape = 1,
                        Radius = space.Length(Cube1JumpPadRadius),
                        Strength = (float)speed,
                        Packed = JumpPadFlags,
                    });
                    Done(e, row.Exact);
                    break;
                }
                case CubeObjectTarget.MapModel:
                {
                    if (!Wanted(LvlObjectKinds.AlpineMeshes)) break;
                    int slot = e.Attr2;
                    var mm = slot >= 0 && slot < slots.MapModels.Count ? slots.MapModels[slot] : null;
                    // standing on the floor, raised by the slot's offset and the entity's elevation
                    double height = floor + (mm?.ZOffset ?? 0) + e.Real(3);
                    float size = ac && map.Version >= 10 && mm is not null ? mm.Scale : 1f;
                    models.Add(new CubeMapModelPlacement(i, slot, mm?.Name, space.Point(e.X, e.Y, height), new Vector3(e.X, e.Y, (float)height),
                        e.Real(1), ac ? e.Real(5) : 0, ac ? e.Attr6 : 0, size));
                    break;
                }
                case CubeObjectTarget.Teleport:
                    // Cube 1: tag; touched from the feet on the floor of its cube; always the game's own model
                    if (Wanted(CubeConvertOptions.TeleporterKinds)) teleports.Add(new CubeTele(i, e.Attr1, new Vector3(e.X, e.Y, floor), 0, 0, false));
                    break;
                case CubeObjectTarget.TeleDest:
                    // yaw, tag; the player drops to the floor of the cube (a grid has nothing between) and stops
                    if (Wanted(CubeConvertOptions.TeleporterKinds)) dests.Add(new CubeTele(i, e.Attr2, new Vector3(e.X, e.Y, floor), 0, e.Real(1), false));
                    break;
                default:
                    Skip(e, "no Red Faction counterpart");
                    break;
            }
        }

        var tele = Teleporters(space, teleports, dests, Cube1TeleportTouch, (kinds & LvlObjectKinds.AlpineMeshes) != 0, _ => TeleportModel, solidAt, ref uid,
            (i, why) =>
            {
                if (why is null) Done(map.Entities[i], false);
                else Skip(map.Entities[i], why);
            });
        models.AddRange(tele.Models);

        ConvertedReport(map.Game, converted, approximate, r);
        r.Info(LvlConvertCodes.CubeObjects, $"Entities stand where the game shows them, on the floor of their cube (pickups and map models raised by their elevation); items, CTF flags and respawn points are then raised {F(CgzObjectLift)} m so they clear the floor. Lights keep their stored height inside their cube.", LvlIssueKind.Approximated);
        if (lights.Count > 0)
            r.Info(LvlConvertCodes.CubeObjects, "Lights keep their colour; their range is the radius at the map's scale (the games light the grid in two dimensions, and their falloff differs from Red Faction's).", LvlIssueKind.Approximated);
        if (pads.Count > 0)
            r.Info(LvlConvertCodes.CubeObjects, $"{LvlReportBuilder.Count(pads.Count, "jump pad")} became push regions with the jump pad and mass independent flags, a sphere of {F(space.Length(Cube1JumpPadRadius))} m pushing along the pad's launch direction; the strength is the launch speed rescaled so the push reaches the same height in metres under Red Faction's gravity (how Red Faction's strength relates to speed is not known: check in game).", LvlIssueKind.Approximated);
        tele.Report(r);
        LeftOutReport(notConverted, filtered, r);
        r.Objects = lights.Count + items.Count + spawns.Count + pads.Count + tele.Triggers.Length + tele.Events.Length;

        var objects = RfObjectSet.Empty with { Lights = [.. lights], Items = [.. items], RespawnPoints = [.. spawns], PushRegions = [.. pads], Triggers = tele.Triggers, Events = tele.Events };
        return (objects, models.ToImmutable());
    }

    // ---------------------------------------------------------------- teleporters

    /// <summary>
    /// How far above a standing player's feet Red Faction has the player's origin, in metres (derived: Alpine's bots walk
    /// on waypoints laid this far above the ground at their origin). Teleporter triggers test the origin, and
    /// <c>AF_Teleport_Player</c> puts the origin where the event is, while the games measure from and place the feet.
    /// </summary>
    public const float PlayerOriginAboveFeet = 1.0f;

    /// <summary>Sauerbraten and Tesseract teleport a player whose feet come this close to a teleport, in units.</summary>
    public const float TeleportTouchUnits = 16;

    /// <summary>Cube 1 teleports a player whose feet come this close to the teleport's floor point, in cubes.</summary>
    public const float Cube1TeleportTouch = 4;

    /// <summary>Seconds before a teleporter's trigger fires again (the games ignore a player's next teleport for 500 ms).</summary>
    public const float TeleportTriggerReset = 0.5f;

    /// <summary>How far above the teleport the games draw its model, in units (they add a small bob, left out).</summary>
    public const float TeleportModelLift = 1;

    /// <summary>How fast the games turn a teleporter's model about the vertical axis (their yaw is the time in ms / 10).</summary>
    public const float TeleportSpinDegreesPerSecond = 100;

    /// <summary>The Alpine event a teleport destination becomes.</summary>
    public const string TeleportEventClass = "AF_Teleport_Player";

    /// <summary>The script name of a teleporter's trigger, before its tag.</summary>
    public const string TeleportTriggerName = "Teleporter";

    /// <summary>A teleport or teleport destination entity as the pairing sees it.</summary>
    /// <param name="Entity">The entity's index in the map.</param>
    /// <param name="Tag">The tag that pairs them.</param>
    /// <param name="Point">Where the game measures the touch from, or puts the player's feet (world units, Z up).</param>
    /// <param name="Model">Teleports: the model attribute (0 the game's own, below 0 none, above 0 a map model slot).</param>
    /// <param name="Yaw">Destinations: the way the player faces, in degrees (the game's convention).</param>
    /// <param name="KeepSpeed">Destinations: the player keeps the speed, turned to the new way.</param>
    private readonly record struct CubeTele(int Entity, int Tag, Vector3 Point, int Model, float Yaw, bool KeepSpeed);

    /// <summary>What <see cref="Teleporters"/> places, and its report lines (written after the conversion's counts).</summary>
    private sealed record CubeTeleporters(ImmutableArray<RfTrigger> Triggers, ImmutableArray<RfEvent> Events, ImmutableArray<CubeMapModelPlacement> Models, Action<LvlReportBuilder> Report);

    /// <summary>The model Sauerbraten and Cube 1 draw for a teleport (packages/models/teleporter).</summary>
    public const string TeleportModel = "teleporter";

    /// <summary>The model Tesseract draws for a teleport (media/model/game/teleport), as a name beside its map models.</summary>
    public const string TesseractTeleportModel = "../game/teleport";

    /// <summary>
    /// Pairs the teleports with their destinations as the games do (the first destination of the tag in the file) and
    /// places a sphere trigger at each teleport, linked to the <c>AF_Teleport_Player</c> event of its destination (one per
    /// destination used), and each teleport's model (left to the map model step, spinning); the rest is reported.
    /// </summary>
    /// <param name="space">The map's space.</param>
    /// <param name="teleports">The teleports, in file order.</param>
    /// <param name="dests">The destinations, in file order.</param>
    /// <param name="touch">The game's touch distance, in units.</param>
    /// <param name="meshes">Place the models (Alpine meshes are carried).</param>
    /// <param name="modelName">The model a teleport's model attribute names (0 the game's own), or null when none.</param>
    /// <param name="solidAt">Whether a map point is known to be inside solid geometry.</param>
    /// <param name="uid">The next uid.</param>
    /// <param name="outcome">Each entity's outcome: null when placed, else why not.</param>
    private static CubeTeleporters Teleporters(CubeSpace space, List<CubeTele> teleports, List<CubeTele> dests, float touch, bool meshes, Func<int, string?> modelName,
        Func<Vector3, bool> solidAt, ref int uid, Action<int, string?> outcome)
    {
        var up = new Vector3(0, PlayerOriginAboveFeet, 0);
        var lift = new Vector3(0, 0, PlayerOriginAboveFeet / space.MetresPerUnit);
        var first = new Dictionary<int, int>();
        foreach (var (d, k) in dests.Select((d, k) => (d, k))) first.TryAdd(d.Tag, k);
        var used = new SortedSet<int>(teleports.Where(t => first.ContainsKey(t.Tag)).Select(t => first[t.Tag]));

        var events = ImmutableArray.CreateBuilder<RfEvent>();
        var eventOf = new Dictionary<int, int>();
        var inSolid = new List<string>();
        var shared = new SortedDictionary<int, int>();
        var unused = new SortedSet<int>();
        int keep = 0, unusedCount = 0;
        for (int k = 0; k < dests.Count; k++)
        {
            var d = dests[k];
            if (!used.Contains(first[d.Tag]))
            {
                unused.Add(d.Tag);
                unusedCount++;
                outcome(d.Entity, "no teleport has its tag");
                continue;
            }
            if (first[d.Tag] != k)
            {
                shared[d.Tag] = shared.GetValueOrDefault(d.Tag, 1) + 1;
                outcome(d.Entity, "another destination of its tag comes first in the file, and the game sends every teleport of the tag there");
                continue;
            }
            eventOf[k] = uid;
            if (solidAt(d.Point + lift)) inSolid.Add($"destination of tag {d.Tag.ToString(CultureInfo.InvariantCulture)}");
            if (d.KeepSpeed) keep++;
            events.Add(new RfEvent
            {
                Uid = uid++,
                ClassName = TeleportEventClass,
                ScriptName = $"{TeleportEventClass} {d.Tag.ToString(CultureInfo.InvariantCulture)}",
                Position = space.Point(d.Point.X, d.Point.Y, d.Point.Z) + up,
                Orientation = space.Yaw(d.Yaw),
                Bool1 = !d.KeepSpeed,
            });
            outcome(d.Entity, null);
        }

        var triggers = ImmutableArray.CreateBuilder<RfTrigger>();
        var models = ImmutableArray.CreateBuilder<CubeMapModelPlacement>();
        var lonely = new SortedSet<int>();
        int noModel = 0, lonelyCount = 0;
        foreach (var t in teleports)
        {
            if (!first.TryGetValue(t.Tag, out int k))
            {
                lonely.Add(t.Tag);
                lonelyCount++;
                outcome(t.Entity, "no teleport destination has its tag");
                continue;
            }
            if (solidAt(t.Point + lift)) inSolid.Add($"teleport of tag {t.Tag.ToString(CultureInfo.InvariantCulture)}");
            triggers.Add(new RfTrigger
            {
                Uid = uid++,
                ScriptName = $"{TeleportTriggerName} {t.Tag.ToString(CultureInfo.InvariantCulture)}",
                Position = space.Point(t.Point.X, t.Point.Y, t.Point.Z) + up,
                Shape = 0,
                Radius = space.Length(touch),
                ResetsAfter = TeleportTriggerReset,
                ResetsTimes = -1,
                ActivatedBy = 0,
                Links = [eventOf[k]],
            });
            outcome(t.Entity, null);
            if (t.Model < 0) noModel++;
            else if (meshes)
            {
                var at = t.Point + new Vector3(0, 0, TeleportModelLift);
                models.Add(new CubeMapModelPlacement(t.Entity, t.Model == 0 ? -1 : t.Model, modelName(t.Model), space.Point(at.X, at.Y, at.Z), at, 0, 0, 0, 1) { Spins = true });
            }
        }

        int placedTriggers = triggers.Count, placedEvents = events.Count;
        void Report(LvlReportBuilder r)
        {
            if (placedTriggers > 0)
            {
                r.Info(LvlConvertCodes.CubeObjects, $"Teleporters: {LvlReportBuilder.Count(placedTriggers, "teleport")} became sphere triggers named {TeleportTriggerName} and the tag, of {F(space.Length(touch))} m radius (the game's touch distance), "
                    + $"{F(PlayerOriginAboveFeet)} m above the point the game measures from (Red Faction tests the player's origin, about that far above the feet), firing for any player, again after {F(TeleportTriggerReset)} s; "
                    + $"each is linked to the {TeleportEventClass} event of its destination ({LvlReportBuilder.Count(placedEvents, "event")}, named {TeleportEventClass} and the tag), "
                    + $"placed {F(PlayerOriginAboveFeet)} m above where the game puts the player's feet and facing the destination's way.", LvlIssueKind.Approximated);
                r.Info(LvlConvertCodes.CubeObjects, keep == 0
                    ? $"The {TeleportEventClass} events stop the player (reset velocity), as the game does."
                    : $"{LvlReportBuilder.Count(keep, "destination keeps", "destinations keep")} the player's speed (reset velocity off: Alpine turns the whole velocity with the player, the game the speed along the ground); the others stop the player.", LvlIssueKind.Approximated);
                r.Info(LvlConvertCodes.CubeObjects, $"{TeleportEventClass} needs Alpine Faction 1.0.0 or newer; the teleporter models, like every mesh object, 1.3.0 or newer.");
                // Cube 1 has no script that decides whether a teleport works
                r.Info(LvlConvertCodes.CubeObjects, space.Game is CubeGame.Sauerbraten or CubeGame.Tesseract
                    ? "Not carried: the sound a teleport plays, and a map script that decides whether a teleport works (can_teleport)."
                    : "Not carried: the sound a teleport plays.", LvlIssueKind.Dropped);
                if (noModel > 0)
                    r.Info(LvlConvertCodes.CubeObjects, $"{LvlReportBuilder.Count(noModel, "teleport has", "teleports have")} no model in the game (model attribute below 0), so none is placed.");
                if (!meshes)
                    r.Info(LvlConvertCodes.CubeObjects, "The teleporter models are left out with the map models (the object filter).", LvlIssueKind.Dropped);
            }
            if (lonelyCount > 0)
                r.Info(LvlConvertCodes.CubeObjects, $"{LvlReportBuilder.Count(lonelyCount, "teleport has", "teleports have")} no destination of {(lonelyCount == 1 ? "its tag" : "their tags")} ({Tags(lonely)}), so the game sends the player nowhere; not placed.", LvlIssueKind.Dropped);
            if (unusedCount > 0)
                r.Info(LvlConvertCodes.CubeObjects, $"{LvlReportBuilder.Count(unusedCount, "teleport destination has", "teleport destinations have")} a tag no teleport uses ({Tags(unused)}); not placed.", LvlIssueKind.Dropped);
            if (shared.Count > 0)
                r.Info(LvlConvertCodes.CubeObjects, $"{LvlReportBuilder.Count(shared.Count, "tag has", "tags have")} more than one destination ({string.Join(", ", shared.Select(s => $"tag {s.Key.ToString(CultureInfo.InvariantCulture)}: {s.Value.ToString(CultureInfo.InvariantCulture)}"))}): "
                    + "the game always sends the player to the first in the file, so only that one is placed.", LvlIssueKind.Dropped);
            if (inSolid.Count > 0)
                r.Warning(LvlConvertCodes.CubeObjects, $"{LvlReportBuilder.Count(inSolid.Count, "teleporter object has its", "teleporter objects have their")} origin inside solid geometry, where the game finds no room for {(inSolid.Count == 1 ? "it" : "them")}; move {(inSolid.Count == 1 ? "it" : "them")} in RED: {string.Join(", ", inSolid.Take(Listed))}{(inSolid.Count > Listed ? $" and {N(inSolid.Count - Listed)} more" : "")}.", LvlIssueKind.Approximated);
        }
        return new CubeTeleporters(triggers.ToImmutable(), events.ToImmutable(), models.ToImmutable(), Report);
    }

    private static string Tags(IEnumerable<int> tags)
    {
        var list = tags.ToList();
        return (list.Count == 1 ? "tag " : "tags ") + string.Join(", ", list.Take(Listed).Select(t => t.ToString(CultureInfo.InvariantCulture))) + (list.Count > Listed ? $" and {N(list.Count - Listed)} more" : "");
    }

    // ---------------------------------------------------------------- report

    private static void Source(OgzMap map, float scale, OgzBrushPlan plan, CubeBrushCounts counts, (int X, int Y, int Z) centre, LvlReportBuilder r)
    {
        string game = map.Game == CubeGame.Tesseract ? "Tesseract" : "Sauerbraten";
        bool own = Math.Abs(scale - CubeConvertOptions.DefaultScale(map.Game)) < 1e-9;
        r.Info(LvlConvertCodes.CubeLevel, $"A {game} map{Title(map.Title)}, {map.Magic} version {map.Version}: a world of {N(map.WorldSize)} units, {F(map.WorldSize * (double)scale)} m across at {F(scale)} m per unit"
            + (own ? " (the game's own scale)." : $" (the game's own is {F(CubeConvertOptions.DefaultScale(map.Game))})."));
        r.Info(LvlConvertCodes.CubeLevel, $"The middle of the map's geometry, the map's point ({centre.X}, {centre.Y}, {centre.Z}), is the group file's origin: RED's geometry build leaves holes more than 1,024 m from the origin.");
        r.Info(LvlConvertCodes.CubeLevel, $"The world is solid and carved by air brushes: {N(counts.Air)} air, {N(counts.Solid)} solid and {N(counts.Detail)} detail brushes, in that order, "
            + $"from {N(plan.Leaves)} cubes ({N(plan.Empty)} empty, {N(plan.Solid)} solid, {N(plan.Convex)} convex and {N(plan.Concave)} concave deformed).");
        foreach (string note in map.Notes) r.Info(LvlConvertCodes.CubeLevel, "Reading: " + note, LvlIssueKind.Approximated);
    }

    private static void Geometry(OgzMap map, OgzBrushPlan plan, LvlReportBuilder r)
    {
        if (plan.DetailLevel > 1)
            r.Info(LvlConvertCodes.CubeGeometry, $"Detail level {plan.DetailLevel}: cubes smaller than {plan.DetailLevel} units were merged into the cube of that size around them, solid when at least half of it was solid, else empty ({N(map.Octree.LeafCount)} cubes became {N(plan.Leaves)}).", LvlIssueKind.Approximated);
        if (plan.TextureSplits > 0)
            r.Info(LvlConvertCodes.CubeGeometry, $"{LvlReportBuilder.Count(plan.TextureSplits, "air cube was", "air cubes were")} split where one side met walls of two textures, so each air brush side shows one texture.", LvlIssueKind.Split);
        if (plan.Convex > 0)
            r.Info(LvlConvertCodes.CubeGeometry, $"{LvlReportBuilder.Count(plan.Convex, "convex deformed cube")} became {LvlReportBuilder.Count(plan.Pieces.Count, "detail brush", "detail brushes")} inside the air carved for {(plan.Convex == 1 ? "it" : "them")} (equal runs joined): "
                + "as solid brushes they left holes in RED's geometry build (where a sloped face cut the faces around it, or a face lay on the carved wall); detail brushes draw and collide but never seal a room (the carved air does).", LvlIssueKind.Approximated);
        if (plan.CornerCuts > 0)
            r.Info(LvlConvertCodes.CubeGeometry, $"{LvlReportBuilder.Count(plan.CornerCuts, "air brush was", "air brushes were")} cut in two so that no side collects more than 16 corners where other brushes meet its edges: RED splits such a side and, with its corners in a row, left holes.", LvlIssueKind.Split);
        if (plan.Concave > 0)
            r.Info(LvlConvertCodes.CubeGeometry, $"{LvlReportBuilder.Count(plan.Concave, "concave deformed cube")} became {LvlReportBuilder.Count(plan.DetailGroups.Count, "detail brush", "detail brushes")} ({N(plan.DetailTriangles)} triangles, grouped per {OgzBrushBuilder.DetailCell}-unit cell): RED does not cut detail brushes, so they draw and collide but never seal a room.", LvlIssueKind.Approximated);
        if (plan.HiddenFaces > 0)
            r.Info(LvlConvertCodes.CubeGeometry, $"{LvlReportBuilder.Count(plan.HiddenFaces, "face of a detail brush", "faces of detail brushes")} the map never shows (covered by solid or by the next cube's face) {(plan.HiddenFaces == 1 ? "is" : "are")} textured {CubeTextureSet.InvisibleTexture}: the brushes stay closed, and RED calculates no lightmap for such faces.", LvlIssueKind.Approximated);
    }

    private static void Materials(OgzMap map, OgzBrushPlan plan, LvlReportBuilder r)
    {
        if (plan.SeeThroughCubes > 0)
            r.Info(LvlConvertCodes.CubeMaterials, $"{LvlReportBuilder.Count(plan.SeeThroughCubes, "cube has", "cubes have")} the alpha material, whose faces the game draws see-through: {(plan.SeeThroughCubes == 1 ? "it is" : "they are")} left out of the solid world, so what is behind exists, and made into detail brushes, "
                + $"which Red Faction can draw see-through ({LvlReportBuilder.Count(plan.SeeThroughBoxes.Count, "box", "boxes")} of whole cubes joined; deformed ones as the other deformed cubes, apart from them).", LvlIssueKind.Approximated);
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        void Add(string what) => counts[what] = counts.GetValueOrDefault(what) + 1;
        foreach (var leaf in map.Octree.Leaves)
        {
            int m = leaf.Material;
            if (m == 0) continue;
            switch ((m >> 2) & 7)
            {
                case 1: Add("water"); break;
                case 2: Add("lava"); break;
                case 3: Add("glass"); break;
            }
            switch ((m >> 5) & 7)
            {
                case 1: Add("noclip"); break;
                case 2: Add("clip"); break;
                case 3: Add("game clip"); break;
            }
            if ((m & 0x100) != 0) Add("death");
            if ((m & 0x200) != 0) Add("no global illumination");
        }
        if (counts.Count > 0)
            r.Info(LvlConvertCodes.CubeMaterials, "These materials are not converted (the cubes keep their geometry): " + string.Join(", ", counts.Select(c => $"{c.Key} in {LvlReportBuilder.Count(c.Value, "cube")}")) + ".", LvlIssueKind.Dropped);
    }

    private static void Script(CubeTextures slots, LvlReportBuilder r) => Script(slots.Script, slots.SlotCount, r);

    private static void Script(CubeScript s, int slotCount, LvlReportBuilder r)
    {
        if (s.FilesRun.Count == 0) return;
        string text = $"Texture slots: {LvlReportBuilder.Count(s.FilesRun.Count, "config")} read ({string.Join(", ", s.FilesRun.Take(3))}{(s.FilesRun.Count > 3 ? " ..." : "")}), {LvlReportBuilder.Count(slotCount, "slot")}";
        if (s.SkippedCount > 0)
            text += $"; {LvlReportBuilder.Count(s.SkippedCount, "command")} the reader does not evaluate {(s.SkippedCount == 1 ? "was" : "were")} skipped ({string.Join(", ", s.Skipped.OrderByDescending(k => k.Value).Take(5).Select(k => $"{k.Key} {k.Value}"))})";
        r.Info(LvlConvertCodes.CubeTextures, text + ".", s.SkippedCount > 0 ? LvlIssueKind.Approximated : LvlIssueKind.Note);
        if (s.Missing.Count > 0)
            r.Info(LvlConvertCodes.CubeTextures, $"Configs not found: {string.Join(", ", s.Missing.Take(Listed))}.", LvlIssueKind.Dropped);
    }

    private static void Sky(OgzMap map, CubeTextures slots, int skyFaces, LvlReportBuilder r)
    {
        string? sky = slots.Skybox ?? map.Skybox;
        string what = sky is { Length: > 0 } ? $"The map's skybox is {sky}"
            : "The map names no skybox" + (map.Game == CubeGame.Tesseract ? " (Tesseract draws its procedural sky)" : " (Sauerbraten draws its default, skyboxes/remus/sky01)");
        r.Info(LvlConvertCodes.CubeSky, $"{what}; {SkyFaces(skyFaces)} (sky-textured faces and air brush sides on the world's edge). Set the level's sky in RED.", LvlIssueKind.Approximated);
    }

    /// <summary>The report's words on the faces where the map shows the sky.</summary>
    private static string SkyFaces(int count) =>
        $"{LvlReportBuilder.Count(count, "face where the map shows the sky is", "faces where the map shows the sky are")} textured {CubeTextureSet.SkyTexture} (Red Faction's invisible texture), without show sky";

    // ---------------------------------------------------------------- objects

    private static (RfObjectSet Objects, ImmutableArray<CubeMapModelPlacement> Models) Objects(OgzMap map, CubeTextures slots, CubeSpace space, LvlObjectKinds kinds, int firstUid,
        Func<Vector3, bool> solidAt, LvlReportBuilder r)
    {
        var lights = new List<RfLight>();
        var lightEntities = new List<int>();
        var items = new List<RfItem>();
        var spawns = new List<RfRespawnPoint>();
        var pads = new List<RfPushRegion>();
        var teleports = new List<CubeTele>();
        var dests = new List<CubeTele>();
        var models = ImmutableArray.CreateBuilder<CubeMapModelPlacement>();
        var converted = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var approximate = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var notConverted = new SortedDictionary<string, (int Count, string Why)>(StringComparer.Ordinal);
        var filtered = 0;
        int uid = firstUid;
        float infinite = Math.Max(MinInfiniteLightRange, space.Length(map.WorldSize));
        int infiniteLights = 0;
        var spots = new List<OgzEntity>();

        void Skip(OgzEntity e, string why)
        {
            var (count, _) = notConverted.GetValueOrDefault(e.Name);
            notConverted[e.Name] = (count + 1, why);
        }
        void Done(OgzEntity e, bool exact) => (exact ? converted : approximate)[e.Name] = (exact ? converted : approximate).GetValueOrDefault(e.Name) + 1;
        bool Wanted(LvlObjectKinds kind)
        {
            if ((kinds & kind) == kind) return true;
            filtered++;
            return false;
        }

        for (int i = 0; i < map.Entities.Length; i++)
        {
            var e = map.Entities[i];
            if (e.Kind == CubeEntityKind.None) continue;
            var row = CubeObjectTable.Find(map.Game, e.Kind);
            if (row is null)
            {
                Skip(e, "no Red Faction counterpart");
                continue;
            }
            if (!float.IsFinite(e.Position.X) || !float.IsFinite(e.Position.Y) || !float.IsFinite(e.Position.Z))
            {
                Skip(e, "a position that is not a number");
                continue;
            }
            var position = space.Point(e.Position.X, e.Position.Y, e.Position.Z);
            switch (row.Target)
            {
                case CubeObjectTarget.NotConverted:
                    Skip(e, row.Note);
                    break;
                case CubeObjectTarget.Light:
                {
                    if (!Wanted(LvlObjectKinds.Lights)) break;
                    float range;
                    if (e.Attr1 > 0) range = space.Length(e.Attr1);
                    else if (map.Game == CubeGame.Tesseract)
                    {
                        Skip(e, "a light of radius 0 is off in Tesseract");
                        break;
                    }
                    else
                    {
                        range = infinite;
                        infiniteLights++;
                    }
                    int red = e.Attr2, green = e.Attr3, blue = e.Attr4;
                    if (map.Game == CubeGame.Sauerbraten && green == 0 && blue == 0) green = blue = red; // a grey light given as one brightness
                    lights.Add(SteadyLight(uid++, position, new RflColor(Byte(red), Byte(green), Byte(blue), 255), range));
                    lightEntities.Add(i);
                    Done(e, row.Exact);
                    break;
                }
                case CubeObjectTarget.SpotLight:
                    spots.Add(e);
                    break;
                case CubeObjectTarget.RespawnPoint:
                {
                    if (!Wanted(LvlObjectKinds.Spawns)) break;
                    int team = e.Attr2;
                    spawns.Add(new RfRespawnPoint
                    {
                        Uid = uid++,
                        Position = position,
                        Orientation = space.Yaw(e.Attr1),
                        RedTeam = team != 1,
                        BlueTeam = team != 2,
                        Bot = true,
                    });
                    Done(e, row.Exact);
                    break;
                }
                case CubeObjectTarget.CtfFlag:
                {
                    if (!Wanted(LvlObjectKinds.Items)) break;
                    if (e.Attr2 is not (1 or 2))
                    {
                        Skip(e, "a flag of no team (team " + e.Attr2.ToString(CultureInfo.InvariantCulture) + ")");
                        break;
                    }
                    items.Add(new RfItem { Uid = uid++, ClassName = e.Attr2 == 1 ? "flag_blue" : "flag_red", Position = position, Orientation = space.Yaw(e.Attr1), Count = 1, RespawnTime = -1 });
                    Done(e, row.Exact);
                    break;
                }
                case CubeObjectTarget.Item:
                    if (!Wanted(LvlObjectKinds.Items)) break;
                    items.Add(new RfItem { Uid = uid++, ClassName = row.ClassName, Position = position, Count = row.Count, RespawnTime = row.RespawnTime });
                    Done(e, row.Exact);
                    break;
                case CubeObjectTarget.JumpPad:
                {
                    if (!Wanted(LvlObjectKinds.Regions)) break;
                    // Sauerbraten keeps only 8 bits of the horizontal pushes
                    double vx = (map.Game == CubeGame.Sauerbraten ? (sbyte)e.Attr3 : e.Attr3) * 10.0;
                    double vy = (map.Game == CubeGame.Sauerbraten ? (sbyte)e.Attr2 : e.Attr2) * 10.0;
                    double vz = e.Attr1 * 12.5;
                    var dir = space.Direction(vx, vy, vz);
                    double speed = Math.Sqrt(vx * vx + vy * vy + vz * vz) * space.MetresPerUnit * Math.Sqrt(RfGravity / (CubeGravityUnits * space.MetresPerUnit));
                    if (!(speed > 0))
                    {
                        Skip(e, "a jump pad that pushes nowhere");
                        break;
                    }
                    pads.Add(new RfPushRegion
                    {
                        Uid = uid++,
                        ClassName = PushRegionClass,
                        Position = position,
                        Orientation = CubeSpace.Facing(dir),
                        Shape = 1,
                        Radius = space.Length(JumpPadRadiusUnits),
                        Strength = (float)speed,
                        Packed = JumpPadFlags,
                    });
                    Done(e, row.Exact);
                    break;
                }
                case CubeObjectTarget.MapModel:
                {
                    if (!Wanted(LvlObjectKinds.AlpineMeshes)) break;
                    bool tess = map.Game == CubeGame.Tesseract;
                    int slot = tess ? e.Attr1 : e.Attr2;
                    string? model = slot >= 0 && slot < slots.MapModels.Count ? slots.MapModels[slot] : null;
                    float size = tess && e.Attr5 > 0 ? e.Attr5 / 100f : 1f;
                    models.Add(new CubeMapModelPlacement(i, slot, model, position, e.Position, tess ? e.Attr2 : e.Attr1, tess ? e.Attr3 : 0, tess ? e.Attr4 : 0, size));
                    break;
                }
                case CubeObjectTarget.Teleport:
                    // tag, model (0 the game's own, below 0 none, above 0 a map model slot)
                    if (Wanted(CubeConvertOptions.TeleporterKinds)) teleports.Add(new CubeTele(i, e.Attr1, e.Position, e.Attr2, 0, false));
                    break;
                case CubeObjectTarget.TeleDest:
                    // yaw, tag, keep the speed (above 0)
                    if (Wanted(CubeConvertOptions.TeleporterKinds)) dests.Add(new CubeTele(i, e.Attr2, e.Position, 0, e.Attr1, e.Attr3 > 0));
                    break;
            }
        }

        string? TeleportModelName(int attr) => attr == 0 ? (map.Game == CubeGame.Tesseract ? TesseractTeleportModel : TeleportModel)
            : attr < slots.MapModels.Count ? slots.MapModels[attr] : null;
        var tele = Teleporters(space, teleports, dests, TeleportTouchUnits, (kinds & LvlObjectKinds.AlpineMeshes) != 0, TeleportModelName, solidAt, ref uid,
            (i, why) =>
            {
                if (why is null) Done(map.Entities[i], false);
                else Skip(map.Entities[i], why);
            });
        models.AddRange(tele.Models);

        // Spot lights turn the nearest light within reach into a spot light pointing at them.
        int spotsMade = 0;
        var attached = new HashSet<int>();
        foreach (var s in spots)
        {
            if ((kinds & LvlObjectKinds.Lights) == 0)
            {
                filtered++;
                continue;
            }
            int best = -1;
            float bestDistance = SpotAttachUnits;
            for (int k = 0; k < lights.Count; k++)
            {
                if (attached.Contains(k)) continue;
                float d = Vector3.Distance(map.Entities[lightEntities[k]].Position, s.Position);
                if (d <= bestDistance)
                {
                    best = k;
                    bestDistance = d;
                }
            }
            if (best < 0)
            {
                Skip(s, "no light within 100 units to make a spot light of");
                continue;
            }
            attached.Add(best);
            var light = lights[best];
            var target = space.Point(s.Position.X, s.Position.Y, s.Position.Z);
            float cone = Math.Clamp((int)s.Attr1, 1, 89);
            lights[best] = light with
            {
                Flags = LightFlags(RfLightType.Spot),
                Orientation = CubeSpace.Facing(target - light.Position),
                Fov = 2 * cone,
                FovDropoff = 0,
            };
            spotsMade++;
            Done(s, false);
        }

        ConvertedReport(map.Game, converted, approximate, r);
        if (lights.Count > 0)
            r.Info(LvlConvertCodes.CubeObjects, $"Lights keep their colour; their range is the radius at the map's scale (the games' falloff differs from Red Faction's)"
                + (infiniteLights > 0 ? $"; {LvlReportBuilder.Count(infiniteLights, "light")} of infinite radius {(infiniteLights == 1 ? "gets" : "get")} a range of {F(infinite)} m" : "")
                + (spotsMade > 0 ? $"; {LvlReportBuilder.Count(spotsMade, "light")} became {(spotsMade == 1 ? "a spot light" : "spot lights")}" : "") + ".", LvlIssueKind.Approximated);
        if (pads.Count > 0)
            r.Info(LvlConvertCodes.CubeObjects, $"{LvlReportBuilder.Count(pads.Count, "jump pad")} became push regions with the jump pad and mass independent flags, a sphere of {F(space.Length(JumpPadRadiusUnits))} m pushing along the pad's launch direction; the strength is the launch speed in m/s rescaled for Red Faction's gravity (how Red Faction's strength relates to speed is not known: check in game).", LvlIssueKind.Approximated);
        tele.Report(r);
        LeftOutReport(notConverted, filtered, r);
        if (map.EntitiesDropped > 0)
            r.Info(LvlConvertCodes.CubeObjects, $"{LvlReportBuilder.Count(map.EntitiesDropped, "entity", "entities")} in the file the game itself does not load {(map.EntitiesDropped == 1 ? "was" : "were")} left out.", LvlIssueKind.Dropped);
        r.Objects = lights.Count + items.Count + spawns.Count + pads.Count + tele.Triggers.Length + tele.Events.Length;

        var objects = RfObjectSet.Empty with { Lights = [.. lights], Items = [.. items], RespawnPoints = [.. spawns], PushRegions = [.. pads], Triggers = tele.Triggers, Events = tele.Events };
        return (objects, models.ToImmutable());
    }

    private static byte Byte(int v) => (byte)Math.Clamp(v, 0, 255);

    /// <summary>The initial state "on" (bits 8-11 of the light flags: 1 off, 2 on, 3 and 4 alternating; Red Faction's levels give every steady light 2).</summary>
    private const uint LightStateOn = 2;

    /// <summary>The flags of a steady light of a type as the editor places one: shadow casting, enabled, the type (bits 4-5) and initially on; not dynamic, no fade.</summary>
    internal static RfLightFlags LightFlags(RfLightType type) =>
        RfLightFlags.ShadowCasting | RfLightFlags.Enabled | (RfLightFlags)((uint)type << 4) | (RfLightFlags)(LightStateOn << 8);

    /// <summary>
    /// A steady point light with the values Red Faction's editor gives a newly placed light (as its levels and group
    /// files hold them): initially on, on and off times of 1 s without variation, off intensity 0, field of view and
    /// its dropoff 15 degrees, tube width 4, linear dropoff, no intensity at the range's end.
    /// </summary>
    internal static RfLight SteadyLight(int uid, Vector3 position, RflColor color, float range) => new()
    {
        Uid = uid,
        ClassName = "Light",
        Position = position,
        Flags = LightFlags(RfLightType.Omni),
        Color = color,
        Range = range,
        Fov = 15,
        FovDropoff = 15,
        IntensityAtMaxRange = 0,
        DropoffType = 0,
        TubeWidth = 4,
        OnIntensity = 1,
        OnTime = 1,
        OnTimeVariation = 0,
        OffIntensity = 0,
        OffTime = 1,
        OffTimeVariation = 0,
    };

    /// <summary>A map's title as the report quotes it (the games' colour codes, a form feed and one character, removed), or "".</summary>
    private static string Title(string? title) =>
        title is not null && System.Text.RegularExpressions.Regex.Replace(title, "\f.?|\\p{Cc}", "").Trim() is { Length: > 0 } plain ? $" (\"{plain}\")" : "";

    /// <summary>The report's lines on the entities converted exactly or approximately, and the pickups that became items.</summary>
    private static void ConvertedReport(CubeGame game, SortedDictionary<string, int> converted, SortedDictionary<string, int> approximate, LvlReportBuilder r)
    {
        if (converted.Count > 0)
            r.Info(LvlConvertCodes.CubeObjects, "Converted exactly: " + string.Join(", ", converted.Select(c => $"{c.Value} {c.Key}")) + ".");
        if (approximate.Count > 0)
            r.Info(LvlConvertCodes.CubeObjects, "Converted to the nearest Red Faction counterpart: " + string.Join(", ", approximate.Select(c => $"{c.Value} {c.Key}")) + ".", LvlIssueKind.Approximated);
        var mapped = CubeObjectTable.Rows.Where(row => row.Game == game && row.Target == CubeObjectTarget.Item && approximate.ContainsKey(CubeEntities.Name(row.Kind, 0))).ToList();
        if (mapped.Count > 0)
            r.Info(LvlConvertCodes.CubeObjects, "Pickups became items: " + string.Join(", ", mapped.Select(row => $"{CubeEntities.Name(row.Kind, 0)} → {row.ClassName}")) + ".", LvlIssueKind.Approximated);
    }

    /// <summary>The report's lines on the entities not converted and those the object filter left out.</summary>
    private static void LeftOutReport(SortedDictionary<string, (int Count, string Why)> notConverted, int filtered, LvlReportBuilder r)
    {
        if (notConverted.Count > 0)
            r.Info(LvlConvertCodes.CubeObjects, "Not converted: " + string.Join("; ", notConverted.Select(c => $"{c.Value.Count} {c.Key} ({c.Value.Why})")) + ".", LvlIssueKind.Dropped);
        if (filtered > 0)
            r.Info(LvlConvertCodes.CubeObjects, $"{LvlReportBuilder.Count(filtered, "entity", "entities")} left out by the object filter.", LvlIssueKind.Dropped);
    }

    private static string N(int n) => n.ToString("N0", CultureInfo.InvariantCulture);

    private static string F(double v) => v.ToString("0.#####", CultureInfo.InvariantCulture);
}
