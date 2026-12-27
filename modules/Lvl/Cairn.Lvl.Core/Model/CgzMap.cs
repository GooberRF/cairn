namespace Cairn.Lvl.Model;

/// <summary>What a cube of a <c>.cgz</c> grid is.</summary>
public enum CgzCubeType : byte
{
    /// <summary>Solid from bottom to top.</summary>
    Solid = 0,
    /// <summary>A diagonal half-cube (the diagonal follows from its solid neighbours).</summary>
    Corner = 1,
    /// <summary>Open, with a floor heightfield (FHF): the floor drops by the corners' vdelta / 4.</summary>
    FloorHeightfield = 2,
    /// <summary>Open, with a ceiling heightfield (CHF): the ceiling rises by the corners' vdelta / 4.</summary>
    CeilingHeightfield = 3,
    /// <summary>Open between a flat floor and ceiling.</summary>
    Space = 4,
    /// <summary>Only made by the game's mip levels; one Cube map stores some (the game draws them much as solid).</summary>
    SemiSolid = 5,
}

/// <summary>
/// One cube of the grid as the game loads it. Heights are in cubes; textures are slot indices (0 is the sky).
/// <see cref="VDelta"/> belongs to the cube's top-left vertex, in quarter cubes. A solid cube has floor 0, ceiling 16,
/// floor texture 3, ceiling texture 4 and its upper texture equal to its wall texture, as the game sets them.
/// </summary>
public readonly record struct CgzCube(CgzCubeType Type, sbyte Floor, sbyte Ceiling, byte WallTexture, byte FloorTexture, byte CeilingTexture, byte UpperTexture, byte VDelta, byte Tag);

/// <summary>
/// The grid of a <c>.cgz</c> map as flat arrays, one entry per cube, index <c>y * Size + x</c> (x fastest). The outer two
/// rows and columns are solid in every saved map.
/// </summary>
public sealed class CgzGrid
{
    internal CgzGrid(int sizeFactor, CgzCubeType[] types, sbyte[] floors, sbyte[] ceilings, byte[] wall, byte[] floor, byte[] ceiling, byte[] upper, byte[] vdelta, byte[] tags)
    {
        SizeFactor = sizeFactor;
        TypeArray = types;
        FloorArray = floors;
        CeilingArray = ceilings;
        WallArray = wall;
        FloorTextureArray = floor;
        CeilingTextureArray = ceiling;
        UpperArray = upper;
        VDeltaArray = vdelta;
        TagArray = tags;
        foreach (var t in types) _typeCounts[(int)t]++;
    }

    private readonly int[] _typeCounts = new int[6];
    internal CgzCubeType[] TypeArray { get; }
    internal sbyte[] FloorArray { get; }
    internal sbyte[] CeilingArray { get; }
    internal byte[] WallArray { get; }
    internal byte[] FloorTextureArray { get; }
    internal byte[] CeilingTextureArray { get; }
    internal byte[] UpperArray { get; }
    internal byte[] VDeltaArray { get; }
    internal byte[] TagArray { get; }

    /// <summary>log2 of the grid's side (6 to 11).</summary>
    public int SizeFactor { get; }
    /// <summary>Cubes per side (64 to 2048).</summary>
    public int Size => 1 << SizeFactor;
    /// <summary>Cubes in the grid.</summary>
    public int Count => Size * Size;

    public ReadOnlySpan<CgzCubeType> Types => TypeArray;
    public ReadOnlySpan<sbyte> Floors => FloorArray;
    public ReadOnlySpan<sbyte> Ceilings => CeilingArray;
    /// <summary>Wall texture: the lower wall a neighbour sees (and a solid cube's walls).</summary>
    public ReadOnlySpan<byte> WallTextures => WallArray;
    public ReadOnlySpan<byte> FloorTextures => FloorTextureArray;
    public ReadOnlySpan<byte> CeilingTextures => CeilingTextureArray;
    /// <summary>Upper wall texture: the step down from the ceiling a neighbour with a higher ceiling sees.</summary>
    public ReadOnlySpan<byte> UpperTextures => UpperArray;
    public ReadOnlySpan<byte> VDeltas => VDeltaArray;
    /// <summary>
    /// Cube 1: a trigger door's tag (non-zero: stored open, solid when the map starts). AssaultCube 1.3: 0x40 clips
    /// everything, 0x80 clips players, over the cube's whole column. 0 in other AssaultCube maps.
    /// </summary>
    public ReadOnlySpan<byte> Tags => TagArray;

    /// <summary>How many cubes are of a type.</summary>
    public int CountOf(CgzCubeType type) => (uint)type < 6 ? _typeCounts[(int)type] : 0;

    /// <summary>True when (x, y) is on the grid.</summary>
    public bool Contains(int x, int y) => (uint)x < (uint)Size && (uint)y < (uint)Size;

    /// <summary>The cube at a flat index.</summary>
    public CgzCube this[int index] => (uint)index < (uint)Count
        ? new CgzCube(TypeArray[index], FloorArray[index], CeilingArray[index], WallArray[index], FloorTextureArray[index],
                      CeilingTextureArray[index], UpperArray[index], VDeltaArray[index], TagArray[index])
        : throw new ArgumentOutOfRangeException(nameof(index));

    /// <summary>The cube at (x, y).</summary>
    public CgzCube this[int x, int y] => Contains(x, y) ? this[(y << SizeFactor) + x] : throw new ArgumentOutOfRangeException(nameof(x));
}

/// <summary>How the grid was stored: records by kind (for reports and tests).</summary>
/// <param name="Solid">Short solid records (code 0).</param>
/// <param name="Open">Records of codes 1 to 5.</param>
/// <param name="FullSolid">Solid cubes stored with every field (code 253, AssaultCube 1.3 unoptimised saves).</param>
/// <param name="Copies">Copies of the previous cube with a stored light (code 254, Cube betas).</param>
/// <param name="Runs">Run records (code 255).</param>
/// <param name="RunCubes">Cubes the runs repeat.</param>
public sealed record CgzRecordCounts(int Solid, int Open, int FullSolid, int Copies, int Runs, int RunCubes);

/// <summary>A record of AssaultCube 1.3's header extras (bytes 980 to the header size).</summary>
/// <param name="Type">1 map info, 2 mode info, 3 artist, 4 editor undo, 5 config, 6 vantage point; others unknown.</param>
/// <param name="Flags">The record's flags above the type bits (0x40: kept when the map is saved again).</param>
/// <param name="Data">The record's bytes.</param>
public sealed record CgzHeaderExtra(int Type, int Flags, ImmutableArray<byte> Data)
{
    public const int MapInfo = 1, ModeInfo = 2, Artist = 3, EditUndo = 4, Config = 5, VantagePoint = 6;
}

/// <summary>AssaultCube 1.3's start view for the editor and spectators.</summary>
/// <param name="Position">The camera position in cubes (x, y, height).</param>
/// <param name="Yaw">Degrees (0 faces -y, 90 faces +x).</param>
/// <param name="Pitch">Degrees.</param>
public sealed record CgzVantagePoint(Vector3 Position, int Yaw, int Pitch);

/// <summary>
/// An entity as the game loads it. Positions are whole cubes (x, y on the grid; most kinds sit on the floor of their
/// cube and ignore z). Cube 1 maps keep Cube 1's own types and attributes. AssaultCube maps use AssaultCube 1.3's
/// types and stored attributes (older maps converted as 1.3 converts them on load: renumbered types, yaws rounded to
/// 15 degrees and wrapped, attributes multiplied by the type's scale), so <see cref="Real"/> gives each attribute's
/// real value. <see cref="Attr5"/> to <see cref="Attr7"/> are 0 before version 10.
/// </summary>
/// <param name="Game">The game whose types and attribute meanings apply.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Type">The type id (Cube 1's in Cube 1 maps, AssaultCube 1.3's in AssaultCube maps).</param>
/// <param name="X">Grid x.</param>
/// <param name="Y">Grid y.</param>
/// <param name="Z">Height in cubes (used by player starts, teleport destinations, monsters and sounds).</param>
/// <param name="Attr1">A signed short.</param>
/// <param name="Attr2">A byte.</param>
/// <param name="Attr3">A byte.</param>
/// <param name="Attr4">A byte.</param>
/// <param name="Attr5">A signed short (version 10).</param>
/// <param name="Attr6">A signed byte (version 10).</param>
/// <param name="Attr7">A byte (version 10).</param>
/// <param name="Unscaled">Bits 0 to 6 set for attributes 1 to 7 that could not be scaled when an old map was converted (AssaultCube keeps the old value).</param>
public readonly record struct CgzEntity(CubeGame Game, CubeEntityKind Kind, int Type, short X, short Y, short Z, short Attr1, byte Attr2, byte Attr3, byte Attr4, short Attr5, sbyte Attr6, byte Attr7, byte Unscaled)
{
    /// <summary>The game's name for the kind ("light", "playerstart"; "type 42" when unknown).</summary>
    public string Name => CubeEntities.Name(Kind, Type);

    /// <summary>Attribute 1 to 7 as stored.</summary>
    public int Attr(int index) => index switch
    {
        1 => Attr1,
        2 => Attr2,
        3 => Attr3,
        4 => Attr4,
        5 => Attr5,
        6 => Attr6,
        7 => Attr7,
        _ => throw new ArgumentOutOfRangeException(nameof(index)),
    };

    /// <summary>
    /// Attribute 1 to 7 as a real value: in AssaultCube maps the stored value divided by the type's scale (10 for yaws,
    /// pitches, elevations and clip slopes, 5 for map model elevations and clip sizes); in Cube 1 maps as stored.
    /// </summary>
    public float Real(int index)
    {
        int v = Attr(index);
        int scale = (Unscaled & (1 << (index - 1))) != 0 ? 1 : CgzEntities.Scale(Game, Type, index);
        return scale == 1 ? v : v / (float)scale;
    }
}

/// <summary>AssaultCube 1.3's attribute scales (stored value = real value x scale) and wrap limits.</summary>
public static class CgzEntities
{
    // AssaultCube 1.3 types 0..17 by attribute 1..7
    private static readonly byte[,] Scales =
    {
        { 1, 1, 1, 1, 1, 1, 1 }, { 1, 1, 1, 1, 1, 1, 1 },
        { 10, 1, 1, 1, 1, 1, 1 }, { 10, 1, 1, 1, 1, 1, 1 }, { 10, 1, 1, 1, 1, 1, 1 }, { 10, 1, 1, 1, 1, 1, 1 },
        { 10, 1, 1, 1, 1, 1, 1 }, { 10, 1, 1, 1, 1, 1, 1 }, { 10, 1, 1, 1, 1, 1, 1 }, { 10, 1, 1, 1, 1, 1, 1 },
        { 10, 1, 5, 1, 10, 1, 1 }, { 1, 1, 1, 1, 1, 1, 1 }, { 1, 1, 1, 1, 1, 1, 1 }, { 10, 1, 1, 1, 1, 1, 1 },
        { 1, 1, 1, 1, 1, 1, 1 }, { 10, 5, 5, 5, 1, 10, 1 }, { 10, 5, 5, 5, 1, 10, 1 }, { 1, 1, 1, 1, 1, 1, 1 },
    };

    // the stored values attributes wrap at (positive: 0..n-1; negative: -n+1..n-1); 0 none
    private static readonly short[,] Wraps =
    {
        { 0, 0, 0, 0, 0, 0, 0 }, { 0, 0, 0, 0, 0, 0, 0 }, { 3600, 0, 0, 0, 0, 0, 0 }, { 0, 0, 0, 0, 0, 0, 0 },
        { 0, 0, 0, 0, 0, 0, 0 }, { 0, 0, 0, 0, 0, 0, 0 }, { 0, 0, 0, 0, 0, 0, 0 }, { 0, 0, 0, 0, 0, 0, 0 },
        { 0, 0, 0, 0, 0, 0, 0 }, { 0, 0, 0, 0, 0, 0, 0 }, { -3600, 0, 0, 0, -3600, 0, 0 }, { 0, 0, 0, 0, 0, 0, 0 },
        { 0, 0, 0, 0, 0, 0, 0 }, { -3600, 0, 0, 0, 0, 0, 0 }, { 256, 0, 0, 0, 0, 0, 0 }, { 0, 0, 0, 0, 0, 0, 4 },
        { 0, 0, 0, 0, 0, 0, 4 }, { 0, 0, 0, 0, 0, 0, 0 },
    };

    /// <summary>The number of AssaultCube 1.3 entity types (0 to 17).</summary>
    public const int TypeCount = 18;

    /// <summary>The scale of attribute 1 to 7 of an AssaultCube 1.3 type (1 for other games and unknown types).</summary>
    public static int Scale(CubeGame game, int type, int index) =>
        game == CubeGame.AssaultCube && (uint)type < TypeCount && index is >= 1 and <= 7 ? Scales[type, index - 1] : 1;

    /// <summary>The wrap limit of attribute 1 to 7 of an AssaultCube 1.3 type (0 for none).</summary>
    public static int Wrap(int type, int index) => (uint)type < TypeCount && index is >= 1 and <= 7 ? Wraps[type, index - 1] : 0;
}

/// <summary>
/// A map read from a Cube 1 or AssaultCube <c>.cgz</c> file: the header, the entities and the grid (light is not stored;
/// the game computes it). Texture and map model slots come from the configs (<c>CgzTextures</c>).
/// </summary>
public sealed class CgzMap
{
    /// <summary>Header flag of AssaultCube 1.3: the map's config is embedded, and only it runs on load.</summary>
    public const int AutoMapConfigFlag = 1;

    /// <summary>The file name it was read from.</summary>
    public required string Name { get; init; }
    /// <summary>Cube 1 for versions 1 to 5, else AssaultCube (whose early maps keep the <c>CUBE</c> magic).</summary>
    public required CubeGame Game { get; init; }
    /// <summary><c>CUBE</c> or <c>ACMP</c>.</summary>
    public required string Magic { get; init; }
    public required int Version { get; init; }
    /// <summary>The header size the file states (stale before version 10; never used to read those).</summary>
    public required int HeaderSize { get; init; }
    /// <summary>Where the entities start: 916 before version 4, 1108 in versions 7 and 8, 980 or (version 10) the stated header size.</summary>
    public required int EntityOffset { get; init; }
    /// <summary>The map title (Latin-1).</summary>
    public string Title { get; init; } = "";
    /// <summary>The water level as stored (-100000 before version 4; tenths of a cube in version 10).</summary>
    public int WaterLevelStored { get; init; } = -100000;
    /// <summary>The water level in cubes (the water plane is drawn 0.3 below it); very low values mean no water.</summary>
    public float WaterLevel => Version >= 10 ? WaterLevelStored / 10f : WaterLevelStored;
    /// <summary>AssaultCube's water colour (red, green, blue, alpha; alpha 0 means the game's default colour); zero in Cube 1.</summary>
    public (byte R, byte G, byte B, byte A) WaterColor { get; init; }
    /// <summary>AssaultCube 1.1 and later: saves so far.</summary>
    public int MapRevision { get; init; }
    /// <summary>AssaultCube 1.1 and later: ambient light (0 the default grey, else 0xRRGGBB).</summary>
    public int Ambient { get; init; }
    /// <summary>Version 10: header flags (bit 0 <see cref="AutoMapConfigFlag"/>, bits 8 to 10 water and shadow settings).</summary>
    public int Flags { get; init; }
    /// <summary>Version 10: when the map was saved (Unix time, UTC).</summary>
    public int Timestamp { get; init; }
    /// <summary>Versions 7 and 8: required media packs (empty in every sample).</summary>
    public string MediaRequest { get; init; } = "";
    /// <summary>Version 10: the header extras, in file order (an unknown type is kept as bytes).</summary>
    public ImmutableArray<CgzHeaderExtra> Extras { get; init; } = [];
    /// <summary>Version 10 map info: the licence, or null.</summary>
    public string? License { get; init; }
    /// <summary>Version 10 map info: the comment, or null.</summary>
    public string? Comment { get; init; }
    /// <summary>Version 10: the start view, or null.</summary>
    public CgzVantagePoint? VantagePoint { get; init; }
    /// <summary>Version 10: the embedded configs the game runs, in order (normally one).</summary>
    public ImmutableArray<string> EmbeddedConfigs { get; init; } = [];
    /// <summary>The entities in file order.</summary>
    public ImmutableArray<CgzEntity> Entities { get; init; } = [];
    /// <summary>Entities of an old AssaultCube map with an attribute that could not be scaled (kept unscaled, as the game does).</summary>
    public int EntitiesNotConverted { get; init; }
    public required CgzGrid Grid { get; init; }
    public required CgzRecordCounts Records { get; init; }
    /// <summary>The size of the decompressed map.</summary>
    public int InflatedBytes { get; init; }
    /// <summary>Bytes after the grid (0 in every sample; the game ignores them).</summary>
    public int TrailingBytes { get; init; }
    /// <summary>What the reader could not take exactly as the game does (versions no sample covers, ...).</summary>
    public ImmutableArray<string> Notes { get; init; } = [];

    /// <summary>True when only the embedded config runs on load (version 10 with <see cref="AutoMapConfigFlag"/>).</summary>
    public bool AutoMapConfig => Version >= 10 && (Flags & AutoMapConfigFlag) != 0;
}
