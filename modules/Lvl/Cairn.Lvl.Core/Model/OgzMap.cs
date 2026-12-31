namespace Cairn.Lvl.Model;

/// <summary>A Cube-engine game whose maps Cairn reads.</summary>
public enum CubeGame
{
    /// <summary>Cube 2: Sauerbraten (<c>.ogz</c>, magic <c>OCTA</c>).</summary>
    Sauerbraten,
    /// <summary>Tesseract (<c>.ogz</c>, magic <c>TMAP</c>, and <c>OCTA</c> 33 maps it saved itself).</summary>
    Tesseract,
    /// <summary>The original Cube (<c>.cgz</c>, magic <c>CUBE</c>, map versions 1 to 5).</summary>
    Cube1,
    /// <summary>AssaultCube (<c>.cgz</c>, map versions 6 to 10, magic <c>ACMP</c>, or <c>CUBE</c> in early maps).</summary>
    AssaultCube,
}

/// <summary>The type of a map variable.</summary>
public enum OgzVariableType
{
    Int = 0,
    Float = 1,
    String = 2,
}

/// <summary>A map variable stored in the file (<c>skybox</c>, <c>maptitle</c>, <c>fog</c>...).</summary>
/// <param name="Name">The variable's name.</param>
/// <param name="Type">Its type: only the matching value is meaningful.</param>
/// <param name="Int">The value of an int variable.</param>
/// <param name="Float">The value of a float variable.</param>
/// <param name="Text">The value of a string variable ("" for the others).</param>
public sealed record OgzVariable(string Name, OgzVariableType Type, int Int, float Float, string Text);

/// <summary>What an entity is, over both games' entity tables (ids differ per game; <see cref="OgzEntity.Type"/> keeps the id).</summary>
public enum CubeEntityKind
{
    Unknown,
    None,
    Light,
    MapModel,
    PlayerStart,
    EnvMap,
    Particles,
    Sound,
    SpotLight,
    /// <summary>Tesseract only.</summary>
    Decal,
    Shells,
    Bullets,
    Rockets,
    RifleRounds,
    Grenades,
    Cartridges,
    Health,
    HealthBoost,
    GreenArmour,
    YellowArmour,
    QuadDamage,
    Teleport,
    TeleDest,
    Monster,
    Carrot,
    JumpPad,
    Base,
    RespawnPoint,
    Box,
    Barrel,
    Platform,
    Elevator,
    Flag,
    /// <summary>AssaultCube: pistol clips.</summary>
    Clips,
    /// <summary>AssaultCube: an ammunition box.</summary>
    Ammo,
    /// <summary>AssaultCube.</summary>
    Helmet,
    /// <summary>AssaultCube.</summary>
    Armour,
    /// <summary>AssaultCube.</summary>
    Akimbo,
    /// <summary>AssaultCube.</summary>
    Ladder,
    /// <summary>AssaultCube: an invisible box that blocks everything.</summary>
    Clip,
    /// <summary>AssaultCube: an invisible box that blocks players (and bots and grenades).</summary>
    PlayerClip,
    /// <summary>AssaultCube 1.3: an editor marker, never saved.</summary>
    Dummy,
}

/// <summary>
/// An entity as the game loads it: type ids renumbered for old Sauerbraten versions and for Tesseract's own <c>OCTA</c>
/// maps, and the yaw fix-ups of old Sauerbraten versions applied. Attribute meanings depend on the game and the kind
/// (Sauerbraten mapmodel: yaw, model; Tesseract mapmodel: model, yaw, pitch, roll, scale).
/// </summary>
/// <param name="Kind">What it is.</param>
/// <param name="Type">The game's type id after renumbering.</param>
/// <param name="Position">Position in world units (Z up).</param>
/// <param name="Attr1">The first attribute (yaw, radius, model...: see the game's entity table).</param>
/// <param name="Attr2">The second attribute.</param>
/// <param name="Attr3">The third attribute.</param>
/// <param name="Attr4">The fourth attribute.</param>
/// <param name="Attr5">The fifth attribute.</param>
public readonly record struct OgzEntity(CubeEntityKind Kind, int Type, Vector3 Position, short Attr1, short Attr2, short Attr3, short Attr4, short Attr5)
{
    /// <summary>The game's name for the kind ("light", "playerstart"; "type 42" when unknown).</summary>
    public string Name => CubeEntities.Name(Kind, Type);
}

/// <summary>The fields a virtual slot overrides (<c>VSLOT_*</c> bits; 8 to 10 are Tesseract's).</summary>
[Flags]
public enum OgzVSlotFields
{
    None = 0,
    ShaderParams = 1 << 0,
    Scale = 1 << 1,
    Rotation = 1 << 2,
    Offset = 1 << 3,
    Scroll = 1 << 4,
    Layer = 1 << 5,
    Alpha = 1 << 6,
    Color = 1 << 7,
    Reserved = 1 << 8,
    Refract = 1 << 9,
    Detail = 1 << 10,
}

/// <summary>
/// A virtual slot stored in the map. Face texture indices are indices into this list (extended by the configs). An
/// unchanged one (<see cref="Changed"/> none) becomes a texture slot's root when the configs run; a changed one is a
/// variant of the slot its <see cref="Previous"/> chain leads to, overriding the fields in <see cref="Changed"/> with
/// absolute values. The layer and detail fields are not kept, only their flags.
/// </summary>
/// <param name="Changed">The fields this slot overrides.</param>
/// <param name="Previous">The previous slot of its variant chain, or -1.</param>
/// <param name="Scale">Texture scale (1 when not changed).</param>
/// <param name="Rotation">Rotation 0 to 7 (0 when not changed).</param>
/// <param name="OffsetX">Offset in texels.</param>
/// <param name="OffsetY">Offset in texels.</param>
public sealed record OgzVSlot(OgzVSlotFields Changed, int Previous, float Scale, int Rotation, int OffsetX, int OffsetY)
{
    /// <summary>An unchanged slot.</summary>
    public static OgzVSlot Default { get; } = new(OgzVSlotFields.None, -1, 1, 0, 0, 0);

    /// <summary>How the texture scrolls, in texture repeats per second (0 when not changed; the file stores repeats per millisecond).</summary>
    public Vector2 Scroll { get; init; }

    /// <summary>The colour the diffuse image is multiplied by (white when not changed).</summary>
    public Vector3 Color { get; init; } = Vector3.One;

    /// <summary>The opacity both games give the front of an alpha-material cube's face when <c>texalpha</c> does not set one.</summary>
    public const float DefaultAlphaFront = 0.5f;

    /// <summary>How opaque a face of an alpha-material cube is from the front, 0 to 1 (as stored; <c>texalpha</c>'s first number).</summary>
    public float AlphaFront { get; init; } = DefaultAlphaFront;

    /// <summary>How opaque such a face is from behind (0, the default: not drawn).</summary>
    public float AlphaBack { get; init; }

    /// <summary>Tesseract: how much such a face bends what is seen through it (0: not at all).</summary>
    public float Refraction { get; init; }

    /// <summary>The shader parameters it sets (none when not changed).</summary>
    public ImmutableArray<CubeShaderParam> Params { get; init; } = [];
}

/// <summary>A shader parameter of a texture slot: a name and four numbers (<c>setshaderparam</c>).</summary>
public readonly record struct CubeShaderParam(string Name, Vector4 Value);

/// <summary>A map read from a Sauerbraten or Tesseract <c>.ogz</c> file (geometry, entities and texture slots; lighting skipped).</summary>
public sealed class OgzMap
{
    /// <summary>The file name it was read from.</summary>
    public required string Name { get; init; }
    /// <summary>The game whose rules the map was read with (from the magic and the game name).</summary>
    public required CubeGame Game { get; init; }
    /// <summary><c>OCTA</c> or <c>TMAP</c>.</summary>
    public required string Magic { get; init; }
    public required int Version { get; init; }
    /// <summary>The header size the file states (unreliable in old maps; never used to read).</summary>
    public required int HeaderSize { get; init; }
    /// <summary>The world cube's edge in world units (a power of two); the world is [0, WorldSize) on every axis.</summary>
    public required int WorldSize { get; init; }
    /// <summary>The game name stored in the map (<c>fps</c> for Sauerbraten, <c>Tesseract</c>); <c>fps</c> before Sauerbraten version 16.</summary>
    public required string GameIdent { get; init; }
    /// <summary>Lightmap pages (skipped).</summary>
    public int Lightmaps { get; init; }
    /// <summary>PVS view cells (skipped).</summary>
    public int PvsCells { get; init; }
    /// <summary>True when a blend map follows (skipped).</summary>
    public bool HasBlendMap { get; init; }
    /// <summary>
    /// Map variables in file order. Sauerbraten before version 29 stores none, only header values, given here as the
    /// variables the game makes of them (<c>lightprecision</c>, <c>ambient</c>, <c>skylight</c>, <c>watercolour</c>...,
    /// then <c>maptitle</c>).
    /// </summary>
    public ImmutableArray<OgzVariable> Variables { get; init; } = [];
    /// <summary>The entities the game keeps, in file order.</summary>
    public ImmutableArray<OgzEntity> Entities { get; init; } = [];
    /// <summary>Entities in the file the game drops (another game's own entities, or beyond the 10,000 the game loads).</summary>
    public int EntitiesDropped { get; init; }
    /// <summary>The virtual slots stored in the file (none before Sauerbraten version 30: there slot i is index i).</summary>
    public ImmutableArray<OgzVSlot> VSlots { get; init; } = [];
    /// <summary>The octree.</summary>
    public required OgzOctree Octree { get; init; }
    /// <summary>The size of the decompressed map.</summary>
    public int InflatedBytes { get; init; }
    /// <summary>Bytes after the last block (0 in every sample; the game ignores them).</summary>
    public int TrailingBytes { get; init; }
    /// <summary>What the reader could not take exactly as the game does (versions no sample covers, unconverted old edges...).</summary>
    public ImmutableArray<string> Notes { get; init; } = [];

    /// <summary>A variable by name (case-sensitive, as the game), or null.</summary>
    public OgzVariable? Variable(string name)
    {
        foreach (var v in Variables) if (v.Name == name) return v;
        return null;
    }

    /// <summary>The <c>skybox</c> variable (a path under the game's media folder without the side suffix), or null when not set.</summary>
    public string? Skybox => Variable("skybox") is { Type: OgzVariableType.String, Text.Length: > 0 } v ? v.Text : null;

    /// <summary>The <c>maptitle</c> variable, or null.</summary>
    public string? Title => Variable("maptitle") is { Type: OgzVariableType.String, Text.Length: > 0 } v ? v.Text : null;

    /// <summary>True when the file stores virtual slots (Tesseract, Sauerbraten 30 and later).</summary>
    public bool HasFileVSlots => Game == CubeGame.Tesseract || Version >= 30;
}

/// <summary>The entity tables of both games.</summary>
public static class CubeEntities
{
    private static readonly CubeEntityKind[] Engine =
    [
        CubeEntityKind.None, CubeEntityKind.Light, CubeEntityKind.MapModel, CubeEntityKind.PlayerStart,
        CubeEntityKind.EnvMap, CubeEntityKind.Particles, CubeEntityKind.Sound, CubeEntityKind.SpotLight,
    ];

    private static readonly CubeEntityKind[] Sauerbraten =
    [
        .. Engine,
        CubeEntityKind.Shells, CubeEntityKind.Bullets, CubeEntityKind.Rockets, CubeEntityKind.RifleRounds, CubeEntityKind.Grenades,
        CubeEntityKind.Cartridges, CubeEntityKind.Health, CubeEntityKind.HealthBoost, CubeEntityKind.GreenArmour,
        CubeEntityKind.YellowArmour, CubeEntityKind.QuadDamage, CubeEntityKind.Teleport, CubeEntityKind.TeleDest,
        CubeEntityKind.Monster, CubeEntityKind.Carrot, CubeEntityKind.JumpPad, CubeEntityKind.Base, CubeEntityKind.RespawnPoint,
        CubeEntityKind.Box, CubeEntityKind.Barrel, CubeEntityKind.Platform, CubeEntityKind.Elevator, CubeEntityKind.Flag,
    ];

    private static readonly CubeEntityKind[] Tesseract =
    [
        .. Engine,
        CubeEntityKind.Decal, CubeEntityKind.Teleport, CubeEntityKind.TeleDest, CubeEntityKind.JumpPad, CubeEntityKind.Flag,
    ];

    // Cube 1 (map versions 1 to 5)
    private static readonly CubeEntityKind[] Cube1 =
    [
        CubeEntityKind.None, CubeEntityKind.Light, CubeEntityKind.PlayerStart, CubeEntityKind.Shells, CubeEntityKind.Bullets,
        CubeEntityKind.Rockets, CubeEntityKind.RifleRounds, CubeEntityKind.Health, CubeEntityKind.HealthBoost,
        CubeEntityKind.GreenArmour, CubeEntityKind.YellowArmour, CubeEntityKind.QuadDamage, CubeEntityKind.Teleport,
        CubeEntityKind.TeleDest, CubeEntityKind.MapModel, CubeEntityKind.Monster, CubeEntityKind.Carrot, CubeEntityKind.JumpPad,
    ];

    // AssaultCube as 1.3 numbers them (older maps are renumbered on load)
    private static readonly CubeEntityKind[] AssaultCube =
    [
        CubeEntityKind.None, CubeEntityKind.Light, CubeEntityKind.PlayerStart, CubeEntityKind.Clips, CubeEntityKind.Ammo,
        CubeEntityKind.Grenades, CubeEntityKind.Health, CubeEntityKind.Helmet, CubeEntityKind.Armour, CubeEntityKind.Akimbo,
        CubeEntityKind.MapModel, CubeEntityKind.Carrot, CubeEntityKind.Ladder, CubeEntityKind.Flag, CubeEntityKind.Sound,
        CubeEntityKind.Clip, CubeEntityKind.PlayerClip, CubeEntityKind.Dummy,
    ];

    /// <summary>The first game-specific type id of the octree games: 8 in Sauerbraten, 9 in Tesseract (which added the decal).</summary>
    public static int FirstGameType(CubeGame game) => game == CubeGame.Tesseract ? 9 : 8;

    /// <summary>The kind of a type id in a game, or <see cref="CubeEntityKind.Unknown"/>.</summary>
    public static CubeEntityKind Kind(CubeGame game, int type)
    {
        var table = game switch
        {
            CubeGame.Tesseract => Tesseract,
            CubeGame.Cube1 => Cube1,
            CubeGame.AssaultCube => AssaultCube,
            _ => Sauerbraten,
        };
        return type >= 0 && type < table.Length ? table[type] : CubeEntityKind.Unknown;
    }

    /// <summary>The game's name of a kind (lower case, as the editor shows it).</summary>
    public static string Name(CubeEntityKind kind, int type) => kind switch
    {
        CubeEntityKind.Unknown => "type " + type,
        CubeEntityKind.None => "none",
        _ => kind.ToString().ToLowerInvariant(),
    };
}

/// <summary>What a leaf of the octree is.</summary>
public enum OgzLeafKind : byte
{
    /// <summary>No geometry (it may still carry a material).</summary>
    Empty,
    /// <summary>A full cube.</summary>
    Solid,
    /// <summary>A cube with moved corners, given by its 12 edge bytes.</summary>
    Deformed,
}

/// <summary>
/// One leaf of the octree. Faces (and texture indices) are in the game's order: 0 -X, 1 +X, 2 -Y, 3 +Y, 4 -Z, 5 +Z.
/// <see cref="Edges"/> holds 4 bytes per axis (X, Y, Z); each byte's low nibble is the start, the high nibble the end of
/// the solid part of that edge in eighths of <see cref="Size"/>.
/// </summary>
public readonly struct OgzLeaf
{
    private readonly OgzOctree _tree;

    internal OgzLeaf(OgzOctree tree, int index)
    {
        _tree = tree;
        Index = index;
    }

    public int Index { get; }
    public int X => _tree.Origins[3 * Index];
    public int Y => _tree.Origins[3 * Index + 1];
    public int Z => _tree.Origins[3 * Index + 2];
    /// <summary>The cube's edge in world units (a power of two, 1 or more).</summary>
    public int Size => 1 << _tree.Scales[Index];
    public OgzLeafKind Kind => _tree.Kinds[Index];
    /// <summary>The material bit of cubes whose faces are drawn blended over what is behind them (<see cref="IsAlpha"/>).</summary>
    public const ushort AlphaMaterial = 0x400;

    /// <summary>The 16-bit material (volume in bits 2-4, clip in 5-7, flags in 8-15).</summary>
    public ushort Material => _tree.Materials[Index];
    /// <summary>True for a cube with the alpha material: its faces are see-through, and the faces of ordinary cubes against it are drawn.</summary>
    public bool IsAlpha => (Material & AlphaMaterial) != 0;
    /// <summary>The 12 edge bytes (all 0 for an empty leaf, all 0x80 for a solid one).</summary>
    public ReadOnlySpan<byte> Edges => _tree.EdgeBytes.AsSpan(12 * Index, 12);
    /// <summary>The texture index (a virtual slot) of face 0 to 5.</summary>
    public ushort Texture(int face) => (uint)face < 6 ? _tree.TextureIndices[6 * Index + face] : throw new ArgumentOutOfRangeException(nameof(face));

    /// <summary>A corner's position in eighths of the cube (each 0 to 8), for corner bits x, y, z (0 or 1).</summary>
    public (int X, int Y, int Z) Corner(int x, int y, int z)
    {
        var e = Edges;
        return (Nibble(e[2 * z + y], x), Nibble(e[4 + 2 * x + z], y), Nibble(e[8 + 2 * y + x], z));

        static int Nibble(byte b, int high) => high != 0 ? b >> 4 : b & 0x0F;
    }
}

/// <summary>
/// The octree as a flat structure: nodes in an array (8 roots, then each node's 8 children together), and leaves with
/// their origin, size, kind, edges, six texture indices and material. Walk <see cref="Leaves"/> in order, or find the
/// cube at a point with <see cref="Locate"/>; neither recurses. The game's load-time fix-ups are applied: invalid edges
/// make a leaf empty, and a node of size 1 with children becomes a solid leaf. Leaves larger than 4096, which the game
/// splits into 8 equal children, are kept whole (the geometry is the same).
/// </summary>
public sealed class OgzOctree
{
    internal OgzOctree(int worldSize, int[] nodes, int nodeCount, int[] origins, byte[] scales, OgzLeafKind[] kinds, byte[] edges, ushort[] textures, ushort[] materials, int leafCount)
    {
        WorldSize = worldSize;
        Nodes = nodes;
        NodeCount = nodeCount;
        Origins = origins;
        Scales = scales;
        Kinds = kinds;
        EdgeBytes = edges;
        TextureIndices = textures;
        Materials = materials;
        LeafCount = leafCount;
        for (int i = 0; i < leafCount; i++) _kindCounts[(int)kinds[i]]++;
    }

    private readonly int[] _kindCounts = new int[3];

    // node i: >= 0 the index of its first child (8 in a row), < 0 the leaf ~value
    internal int[] Nodes { get; }
    internal int[] Origins { get; }
    internal byte[] Scales { get; }
    internal OgzLeafKind[] Kinds { get; }
    internal byte[] EdgeBytes { get; }
    internal ushort[] TextureIndices { get; }
    internal ushort[] Materials { get; }

    public int WorldSize { get; }
    /// <summary>Every node, leaves and nodes with children (the 8 roots included).</summary>
    public int NodeCount { get; }
    public int LeafCount { get; }
    /// <summary>Nodes with children.</summary>
    public int BranchCount => NodeCount - LeafCount;

    /// <summary>How many leaves are of a kind.</summary>
    public int Count(OgzLeafKind kind) => _kindCounts[(int)kind];

    public OgzLeaf this[int leaf] => (uint)leaf < (uint)LeafCount ? new OgzLeaf(this, leaf) : throw new ArgumentOutOfRangeException(nameof(leaf));

    /// <summary>Every leaf in file order (depth first, children in order x, then y, then z).</summary>
    public IEnumerable<OgzLeaf> Leaves
    {
        get
        {
            for (int i = 0; i < LeafCount; i++) yield return new OgzLeaf(this, i);
        }
    }

    /// <summary>
    /// The cube containing a point: the leaf there, or the node with children of exactly <paramref name="minSize"/>
    /// when the tree is finer (the game's neighbour lookup). Returns the leaf index, or -1 when the cube found has
    /// children, and false when the point is outside the world.
    /// </summary>
    public bool Locate(int x, int y, int z, int minSize, out int leaf, out int originX, out int originY, out int originZ, out int size)
    {
        leaf = -1;
        originX = originY = originZ = size = 0;
        if ((uint)x >= (uint)WorldSize || (uint)y >= (uint)WorldSize || (uint)z >= (uint)WorldSize) return false;
        int s = WorldSize >> 1, first = 0;
        while (true)
        {
            int i = ((z & s) != 0 ? 4 : 0) | ((y & s) != 0 ? 2 : 0) | ((x & s) != 0 ? 1 : 0);
            int node = Nodes[first + i];
            if (node < 0 || s <= minSize || s == 1)
            {
                leaf = node < 0 ? ~node : -1;
                int mask = ~(s - 1);
                (originX, originY, originZ, size) = (x & mask, y & mask, z & mask, s);
                return true;
            }
            first = node;
            s >>= 1;
        }
    }
}
