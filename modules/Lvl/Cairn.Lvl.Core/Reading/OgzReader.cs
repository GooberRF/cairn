using System.Globalization;
using System.Numerics;
using System.Text;
using Cairn.Formats;
using Cairn.Lvl.Model;

namespace Cairn.Lvl.Reading;

/// <summary>
/// Reads Cube 2: Sauerbraten (<c>OCTA</c>, every version up to 33) and Tesseract (<c>TMAP</c> 1, and the <c>OCTA</c> 33
/// maps early Tesseract saved) <c>.ogz</c> maps into an <see cref="OgzMap"/>: header, map variables, entities, virtual
/// slots and the octree's leaves. Lightmaps, surfaces, merged faces, normals, the PVS and the blend map are skipped,
/// byte for byte, so the whole file is still checked. The game is Tesseract for <c>TMAP</c> and for <c>OCTA</c> maps
/// whose game name is <c>Tesseract</c>, else Sauerbraten. Every count is checked against the bytes left, and the
/// inflated size and node count are capped; a file that does not fit throws <see cref="AssetFormatException"/>.
/// </summary>
public static class OgzReader
{
    /// <summary>The largest inflated map accepted (the largest sample inflates to about 48 MB).</summary>
    public const int MaxInflatedBytes = 256 << 20;

    /// <summary>The most octree nodes accepted (the largest sample has about 2.1 million).</summary>
    public const int MaxNodes = 16 << 20;

    /// <summary>The largest world accepted (new maps are 1,024 to 65,536 units across).</summary>
    public const int MaxWorldSize = 1 << 20;

    /// <summary>The newest Sauerbraten map version.</summary>
    public const int SauerbratenVersion = 33;

    /// <summary>The newest Tesseract map version.</summary>
    public const int TesseractVersion = 1;

    /// <summary>The entities a game loads; more are skipped.</summary>
    internal const int MaxEntities = 10000;

    private const int MaxVariables = 1 << 16;
    private const int MaxVSlots = 1 << 20;
    private const int MaxDepth = 48;

    /// <summary>A count for a message, with thousands separators in every culture.</summary>
    private static string N(int n) => n.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>True when <paramref name="name"/> has the <c>.ogz</c> extension.</summary>
    public static bool HasExtension(string? name) => string.Equals(Path.GetExtension(name), ".ogz", StringComparison.OrdinalIgnoreCase);

    /// <summary>Reads a map file (gzip-compressed, as stored).</summary>
    /// <exception cref="AssetFormatException">Not a Sauerbraten or Tesseract map, a version no game wrote, or a damaged file.</exception>
    public static OgzMap Read(byte[] data, string name)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(name);
        return ReadInflated(CubeGzip.Inflate(data, name, MaxInflatedBytes), name);
    }

    /// <summary>Reads an already inflated map.</summary>
    /// <exception cref="AssetFormatException">As <see cref="Read"/>.</exception>
    public static OgzMap ReadInflated(byte[] raw, string name)
    {
        ArgumentNullException.ThrowIfNull(raw);
        ArgumentNullException.ThrowIfNull(name);
        return new Walker(raw, name).Run();
    }

    private sealed class Walker(byte[] raw, string name)
    {
        private readonly LvlCursor _c = new(raw, 0, raw.Length);
        private readonly List<string> _notes = [];
        private string _section = "header";

        private CubeGame _game;
        private bool _tmap;
        private int _version;
        private bool _sameGame;

        public OgzMap Run()
        {
            try
            {
                return Body();
            }
            catch (LvlBodyException ex)
            {
                throw new AssetFormatException($"'{name}' is damaged: the {_section} ends early or does not fit ({ex.Message}).");
            }
        }

        private bool Sauer => _game == CubeGame.Sauerbraten;

        private string MapName => name;

        private OgzMap Body()
        {
            if (raw.Length < 12) throw new AssetFormatException($"'{name}' is too short to be a map ({raw.Length} bytes once inflated).");
            string magic = Encoding.Latin1.GetString(raw, 0, 4);
            _tmap = magic == "TMAP";
            if (!_tmap && magic != "OCTA")
                throw new AssetFormatException($"'{name}' is not a Sauerbraten or Tesseract map (its signature is not OCTA or TMAP).");
            _c.Skip(4);
            _version = _c.I32();
            int headerSize = _c.I32();
            if (_tmap && _version > TesseractVersion)
                throw new AssetFormatException($"'{name}' is a Tesseract map of version {_version}, newer than any Cairn reads (up to {TesseractVersion}).");
            if (!_tmap && _version > SauerbratenVersion)
                throw new AssetFormatException($"'{name}' is a Sauerbraten map of version {_version}, newer than any Cairn reads (up to {SauerbratenVersion}).");
            if (_version < (_tmap ? 0 : 1))
                throw new AssetFormatException($"'{name}' is damaged: its map version is {_version}.");

            int worldSize = _c.I32(), numEnts = _c.I32(), numPvs = _c.I32();
            int lightmaps = 0, blendMap, numVars = 0, numVSlots = 0;
            string? compatTitle = null;
            var compatVariables = new List<OgzVariable>();
            if (_tmap)
            {
                blendMap = _c.I32();
                numVars = _c.I32();
                numVSlots = _c.I32();
            }
            else
            {
                lightmaps = _c.I32();
                if (_version <= 28)
                {
                    // lighting values, ambient and water colour, then the blend map flag, more colours, a reserved block and the
                    // title; the game turns the values into map variables, in this order and with these conditions
                    int lightPrecision = _c.I32(), lightError = _c.I32(), lightLod = _c.I32();
                    int ambient = _c.U8(), waterColour = Rgb();
                    blendMap = _c.U8();
                    int lerpAngle = _c.U8(), lerpSubdiv = _c.U8(), lerpSubdivSize = _c.U8(), bumpError = _c.U8();
                    int skyLight = Rgb(), lavaColour = Rgb(), waterfallColour = Rgb();
                    _c.Skip(10);
                    compatTitle = Latin1Z(_c.Bytes(128).AsSpan());
                    void Set(string var, int value) => compatVariables.Add(new OgzVariable(var, OgzVariableType.Int, value, 0, ""));
                    if (lightPrecision != 0) Set("lightprecision", lightPrecision);
                    if (lightError != 0) Set("lighterror", lightError);
                    if (bumpError != 0) Set("bumperror", bumpError);
                    Set("lightlod", lightLod);
                    if (ambient != 0) Set("ambient", ambient);
                    Set("skylight", skyLight);
                    Set("watercolour", waterColour);
                    Set("waterfallcolour", waterfallColour);
                    Set("lavacolour", lavaColour);
                    if (lerpSubdivSize != 0 || lerpAngle != 0) Set("lerpangle", lerpAngle);
                    if (lerpSubdivSize != 0)
                    {
                        Set("lerpsubdiv", lerpSubdiv);
                        Set("lerpsubdivsize", lerpSubdivSize);
                    }
                }
                else
                {
                    blendMap = _c.I32();
                    numVars = _c.I32();
                    if (_version >= 30) numVSlots = _c.I32();
                }
            }
            if (worldSize < 2 || worldSize > MaxWorldSize || !BitOperations.IsPow2(worldSize))
                throw new AssetFormatException($"'{name}' is damaged: its world size {worldSize} is not a power of two from 2 to {MaxWorldSize}.");
            if (numEnts < 0) throw new AssetFormatException($"'{name}' is damaged: it says it holds {numEnts} entities.");
            if (numVars < 0 || numVars > MaxVariables) throw new AssetFormatException($"'{name}' is damaged: it says it holds {numVars} map variables.");
            if (numVSlots < 0 || numVSlots > MaxVSlots) throw new AssetFormatException($"'{name}' is damaged: it says it holds {numVSlots} texture slots.");

            _section = "map variables";
            var variables = ImmutableArray.CreateBuilder<OgzVariable>();
            if ((long)numVars * 5 > _c.Left) throw new LvlBodyException($"{numVars} variables do not fit in the {_c.Left} bytes left");
            for (int i = 0; i < numVars; i++)
            {
                int type = _c.U8();
                string varName = Text(_c.U16());
                variables.Add(type switch
                {
                    0 => new OgzVariable(varName, OgzVariableType.Int, _c.I32(), 0, ""),
                    1 => new OgzVariable(varName, OgzVariableType.Float, 0, _c.F32(), ""),
                    2 => new OgzVariable(varName, OgzVariableType.String, 0, 0, Text(_c.U16())),
                    _ => throw new AssetFormatException($"'{name}' is damaged: map variable '{varName}' has type {type}, which no map stores."),
                });
            }
            variables.AddRange(compatVariables);
            if (!string.IsNullOrEmpty(compatTitle)) variables.Add(new OgzVariable("maptitle", OgzVariableType.String, 0, 0, compatTitle));

            _section = "game name";
            string gameIdent = "fps";
            int eif = 0;
            if (_tmap || _version >= 16)
            {
                int len = _c.U8();
                gameIdent = Latin1Z(_c.Bytes(len + 1).AsSpan());
                eif = _c.U16();
                _c.Skip(_c.U16());
            }
            _game = _tmap || gameIdent == "Tesseract" ? CubeGame.Tesseract : CubeGame.Sauerbraten;
            if (!_tmap && !Sauer && _version != SauerbratenVersion)
                throw new AssetFormatException($"'{name}' is a Tesseract map in the OCTA form of version {_version}; Tesseract reads that form only at version {SauerbratenVersion}.");
            _sameGame = gameIdent == (Sauer ? "fps" : "Tesseract");
            if (!_sameGame) _notes.Add($"The map was saved by another game (\"{gameIdent}\"); only the engine's own entities are kept, as {_game} does.");
            NoteVersion();

            _section = "texture list";
            if (!_tmap && _version < 14) _c.Skip(256);
            else _c.Skip(2L * _c.U16());

            _section = "entities";
            var entities = Entities(numEnts, eif, out int dropped);

            _section = "texture slots";
            var vslots = VSlots(numVSlots);

            _section = "octree";
            var octree = new OctreeReader(this, worldSize).Read();

            _section = "lightmaps";
            if ((Sauer && _version >= 7) || (!Sauer && !_tmap)) SkipLightmaps(lightmaps);

            _section = "PVS";
            if (numPvs > 0 && (!Sauer || _version >= 25)) SkipPvs(numPvs);

            _section = "blend map";
            if (blendMap != 0 && (!Sauer || _version >= 28)) SkipBlendMap();
            int trailing = _c.Left;
            if (trailing != 0) _notes.Add($"{trailing} bytes follow the last block; the game ignores them.");

            return new OgzMap
            {
                Name = name,
                Game = _game,
                Magic = magic,
                Version = _version,
                HeaderSize = headerSize,
                WorldSize = worldSize,
                GameIdent = gameIdent,
                Lightmaps = Math.Max(0, lightmaps),
                PvsCells = Math.Max(0, numPvs),
                HasBlendMap = blendMap != 0,
                Variables = variables.ToImmutable(),
                Entities = entities,
                EntitiesDropped = dropped,
                VSlots = vslots,
                Octree = octree,
                InflatedBytes = raw.Length,
                TrailingBytes = trailing,
                Notes = [.. _notes],
            };
        }

        /// <summary>The versions the sample maps cover; others are read by the same rules, with a note.</summary>
        private void NoteVersion()
        {
            int[] checkedVersions = Sauer ? [6, 7, 8, 21, 24, 26, 27, 28, 29, 31, 32, 33] : _tmap ? [1] : [33];
            if (Array.IndexOf(checkedVersions, _version) < 0)
                _notes.Add($"No sample map of {_game} version {_version} was available; it is read by the rules of the game's source.");
        }

        private string Text(int length) => length == 0 ? "" : Encoding.Latin1.GetString(_c.Memory(length).Span);

        /// <summary>Three bytes red, green, blue as the game's colour variables hold them (0xRRGGBB).</summary>
        private int Rgb()
        {
            int r = _c.U8(), g = _c.U8();
            return (r << 16) | (g << 8) | _c.U8();
        }

        private static string Latin1Z(ReadOnlySpan<byte> bytes)
        {
            int end = bytes.IndexOf((byte)0);
            return Encoding.Latin1.GetString(end < 0 ? bytes : bytes[..end]);
        }

        // ---------------------------------------------------------------- entities

        private ImmutableArray<OgzEntity> Entities(int numEnts, int eif, out int dropped)
        {
            int stored = Math.Min(numEnts, MaxEntities);
            int extra = _sameGame ? 0 : eif; // both games store no extra bytes for their own entities
            if ((long)stored * (24 + extra) > _c.Left)
                throw new LvlBodyException($"{numEnts} entities do not fit in the {_c.Left} bytes left");
            var list = ImmutableArray.CreateBuilder<OgzEntity>(stored);
            dropped = 0;
            int firstGameType = CubeEntities.FirstGameType(_game);
            for (int i = 0; i < stored; i++)
            {
                var o = _c.Vec3();
                short a1 = (short)_c.U16(), a2 = (short)_c.U16(), a3 = (short)_c.U16(), a4 = (short)_c.U16(), a5 = (short)_c.U16();
                int type = _c.U8();
                _c.Skip(1 + extra);
                if (Sauer) type = SauerType(type, _version);
                else if (!_tmap && type >= 8) type++; // Tesseract inserted the decal at 8
                if (!_sameGame && (type >= firstGameType || (Sauer && _version <= 14)))
                {
                    dropped++;
                    continue;
                }
                if (Sauer) SauerFixes(type, ref o, ref a1, ref a3, ref a4);
                list.Add(new OgzEntity(CubeEntities.Kind(_game, type), type, o, a1, a2, a3, a4, a5));
            }
            if (numEnts > stored)
            {
                dropped += numEnts - stored;
                _c.Skip((long)(numEnts - stored) * (24 + extra));
                _notes.Add($"The map holds {numEnts} entities; the game loads the first {MaxEntities}.");
            }
            return list.ToImmutable();
        }

        /// <summary>Sauerbraten's renumbering of old entity type ids.</summary>
        internal static int SauerType(int t, int version)
        {
            if (version <= 10 && t >= 7) t++;
            if (version <= 12 && t >= 8) t++;
            if (version <= 14 && t >= 2 && t <= 16) t = t == 16 ? 2 : t + 1;
            if (version <= 20 && t >= 4) t++;
            if (version <= 21 && t >= 5) t++;
            if (version <= 22 && t >= 6) t++;
            if (version <= 23 && t >= 7) t++;
            return t;
        }

        /// <summary>Sauerbraten's yaw fix-ups for old versions (engine and game), and old mapmodels' height offset.</summary>
        private void SauerFixes(int type, ref Vector3 o, ref short a1, ref short a3, ref short a4)
        {
            const int MapModel = 2, PlayerStart = 3, TeleDest = 20, Monster = 21, RespawnPoint = 25, Box = 26, Elevator = 29, Flag = 30;
            bool turned = type is MapModel or PlayerStart;
            bool snapped = type == MapModel;
            if (_sameGame)
            {
                turned |= type is Flag or Monster or TeleDest or RespawnPoint or (>= Box and <= Elevator);
                snapped |= type is >= Box and <= Elevator;
            }
            if (_version <= 30 && turned) a1 = (short)((a1 + 180) % 360);
            if (_version <= 31 && snapped)
            {
                int yaw = (a1 % 360 + 360) % 360 + 7;
                a1 = (short)(yaw - yaw % 15);
            }
            if (_sameGame && _version <= 14 && type == MapModel)
            {
                o.Z += a3;
                a3 = a4 = 0;
            }
        }

        // ---------------------------------------------------------------- virtual slots

        private ImmutableArray<OgzVSlot> VSlots(int count)
        {
            var list = ImmutableArray.CreateBuilder<OgzVSlot>(count);
            int left = count;
            while (left > 0)
            {
                int changed = _c.I32();
                if (changed < 0)
                {
                    if (changed == int.MinValue || list.Count - (long)changed > MaxVSlots)
                        throw new LvlBodyException($"a run of {-(long)changed} slots is more than any map holds");
                    for (int i = 0; i < -changed; i++) list.Add(OgzVSlot.Default);
                    left += changed;
                    continue;
                }
                int prev = _c.I32();
                float scale = 1;
                int rotation = 0, ox = 0, oy = 0;
                var scroll = Vector2.Zero;
                var color = Vector3.One;
                float alphaFront = OgzVSlot.DefaultAlphaFront, alphaBack = 0, refraction = 0;
                ImmutableArray<CubeShaderParam> shaderParams = [];
                if ((changed & (int)OgzVSlotFields.ShaderParams) != 0)
                {
                    int n = _c.U16();
                    var read = new List<CubeShaderParam>();
                    for (int i = 0; i < n; i++)
                        read.Add(new CubeShaderParam(Text(_c.U16()), new Vector4(_c.F32(), _c.F32(), _c.F32(), _c.F32())));
                    shaderParams = [.. read];
                }
                if ((changed & (int)OgzVSlotFields.Scale) != 0) scale = _c.F32();
                if ((changed & (int)OgzVSlotFields.Rotation) != 0) rotation = Math.Clamp(_c.I32(), 0, 7);
                if ((changed & (int)OgzVSlotFields.Offset) != 0)
                {
                    ox = _c.I32();
                    oy = _c.I32();
                }
                if ((changed & (int)OgzVSlotFields.Scroll) != 0) scroll = new Vector2(_c.F32(), _c.F32()) * 1000; // stored per millisecond
                if ((changed & (int)OgzVSlotFields.Layer) != 0) _c.Skip(4);
                if ((changed & (int)OgzVSlotFields.Alpha) != 0)
                {
                    alphaFront = _c.F32();
                    alphaBack = _c.F32();
                }
                if ((changed & (int)OgzVSlotFields.Color) != 0) color = new Vector3(_c.F32(), _c.F32(), _c.F32());
                if (!Sauer)
                {
                    if ((changed & (int)OgzVSlotFields.Refract) != 0)
                    {
                        refraction = _c.F32();
                        _c.Skip(12); // its colour
                    }
                    if ((changed & (int)OgzVSlotFields.Detail) != 0) _c.Skip(4);
                }
                list.Add(new OgzVSlot((OgzVSlotFields)changed, prev, scale, rotation, ox, oy)
                {
                    Scroll = scroll, Color = color, AlphaFront = alphaFront, AlphaBack = alphaBack, Refraction = refraction, Params = shaderParams,
                });
                left--;
            }
            return list.ToImmutable();
        }

        // ---------------------------------------------------------------- after the octree

        private void SkipLightmaps(int pages)
        {
            if (pages <= 0) return;
            if ((long)pages * 3 * 512 * 512 > _c.Left) throw new LvlBodyException($"{pages} lightmap pages do not fit in the {_c.Left} bytes left");
            for (int i = 0; i < pages; i++)
            {
                int type = 0;
                if (!Sauer || _version >= 17)
                {
                    type = _c.U8();
                    if ((!Sauer || _version >= 20) && (type & 0x80) != 0) _c.Skip(4);
                    type &= 0x7F;
                }
                int bpp = (type & 0x10) != 0 && (type & 0x0F) != 2 ? 4 : 3;
                _c.Skip(bpp * 512 * 512);
            }
        }

        private void SkipPvs(int cells)
        {
            uint total = _c.U32();
            if ((total & 0x80000000) != 0)
            {
                total &= 0x7FFFFFFF;
                _c.Skip(4L * _c.U32());
            }
            _c.Skip(2L * cells);
            _c.Skip(total);
            // view cell tree: a mask byte, then per bit set a 4-byte index, per bit clear a child node, in order; it
            // splits the world as the octree does, so it is no deeper than an octree can be
            var stack = new List<(int Mask, int Next)> { (_c.U8(), 0) };
            while (stack.Count > 0)
            {
                var (mask, next) = stack[^1];
                if (next == 8)
                {
                    stack.RemoveAt(stack.Count - 1);
                    continue;
                }
                stack[^1] = (mask, next + 1);
                if ((mask & 1 << next) != 0) _c.Skip(4);
                else if (stack.Count >= MaxDepth)
                    throw new AssetFormatException($"'{name}' is damaged: its PVS view cell tree is nested deeper than any map's (offset {_c.Position}).");
                else stack.Add((_c.U8(), 0));
            }
        }

        private void SkipBlendMap()
        {
            // a quadtree written depth first: counting the nodes still to read is enough
            long pending = 1;
            while (pending > 0)
            {
                pending--;
                int type = _c.U8();
                switch (type)
                {
                    case 0: pending += 4; break;
                    case 1: _c.Skip(1); break;
                    case 2: _c.Skip(64 * 64); break;
                    default: throw new AssetFormatException($"'{name}' is damaged: its blend map has a node of type {type} at offset {_c.Position - 1}.");
                }
            }
        }

        // ---------------------------------------------------------------- octree

        /// <summary>Reads the octree depth first with an explicit stack.</summary>
        private sealed class OctreeReader(Walker w, int worldSize)
        {
            private const int Children = 0, Empty = 1, Solid = 2, Normal = 3, LodCube = 4;

            private static readonly ushort[] OldMaterials = [0, 4, 64, 12 | 64, 32, 8 | 256, 96, 256];

            private readonly LvlCursor _c = w._c;
            private int[] _nodes = new int[1024];
            private int _nodeCount;
            private int _nodesRead;
            private int _leafCount;
            private int[] _origins = new int[3 * 1024];
            private byte[] _scales = new byte[1024];
            private OgzLeafKind[] _kinds = new OgzLeafKind[1024];
            private byte[] _edges = new byte[12 * 1024];
            private ushort[] _textures = new ushort[6 * 1024];
            private ushort[] _materials = new ushort[1024];
            private int _emptied, _solidified, _oldEdges;

            // the leaf being read
            private readonly byte[] _e = new byte[12];
            private readonly ushort[] _t = new ushort[6];
            private ushort _material;

            private struct Frame(int first, int x, int y, int z, int size, bool skip)
            {
                public readonly int First = first, X = x, Y = y, Z = z, Size = size;
                public readonly bool Skip = skip;
                public int Next;
            }

            public OgzOctree Read()
            {
                _nodeCount = 8;
                var stack = new List<Frame> { new(0, 0, 0, 0, worldSize >> 1, false) };
                while (stack.Count > 0)
                {
                    var f = stack[^1];
                    if (f.Next == 8)
                    {
                        stack.RemoveAt(stack.Count - 1);
                        continue;
                    }
                    int i = f.Next++;
                    stack[^1] = f;
                    int size = f.Size;
                    int x = f.X + ((i & 1) != 0 ? size : 0), y = f.Y + ((i & 2) != 0 ? size : 0), z = f.Z + ((i & 4) != 0 ? size : 0);
                    int node = f.First + i;
                    if (++_nodesRead > MaxNodes)
                        throw new AssetFormatException($"'{w.MapName}' has more than {N(MaxNodes)} octree nodes, far more than any map; it is damaged or not a map.");
                    int at = _c.Position;
                    int octsav = _c.U8();
                    int type = octsav & 7;
                    if (type == Children || (type == LodCube && w.Sauer))
                    {
                        if (type == LodCube) LeafData(octsav, type); // its own leaf data comes first; the children replace it
                        if (stack.Count >= MaxDepth)
                            throw new AssetFormatException($"'{w.MapName}' is damaged: its octree is nested deeper than any map's (offset {at}).");
                        if (f.Skip)
                        {
                            stack.Add(new Frame(-1, x, y, z, size >> 1, true));
                        }
                        else if (size <= 1)
                        {
                            // the game turns a node of size 1 with children into a solid cube and drops them
                            Array.Fill(_e, (byte)0x80);
                            Array.Fill(_t, (ushort)1);
                            _material = 0;
                            AddLeaf(node, x, y, z, size);
                            _solidified++;
                            stack.Add(new Frame(-1, x, y, z, size >> 1, true));
                        }
                        else
                        {
                            int first = _nodeCount;
                            EnsureNodes(first + 8);
                            _nodeCount += 8;
                            _nodes[node] = first;
                            stack.Add(new Frame(first, x, y, z, size >> 1, false));
                        }
                        continue;
                    }
                    if (type is not (Empty or Solid or Normal))
                        throw new AssetFormatException($"'{w.MapName}' is damaged: octree node type {type} at offset {at} (the game stops there with \"garbage in map\").");
                    LeafData(octsav, type);
                    if (!f.Skip) AddLeaf(node, x, y, z, size);
                }
                if (_emptied > 0) w._notes.Add($"{N(_emptied)} cubes with impossible edges are empty, as the game makes them.");
                if (_solidified > 0) w._notes.Add($"{N(_solidified)} cubes of size 1 with children are solid, as the game makes them; their textures are the default (slot 1), an approximation of the game's choice.");
                if (_oldEdges > 0) w._notes.Add($"{N(_oldEdges)} deformed cubes are stored in version {w._version}'s old edge form, which Cairn does not convert; their shapes are approximate.");
                return new OgzOctree(worldSize, _nodes, _nodeCount, _origins, _scales, _kinds, _edges, _textures, _materials, _leafCount);
            }

            private void EnsureNodes(int count)
            {
                if (count > _nodes.Length) Array.Resize(ref _nodes, Math.Max(count, _nodes.Length * 2));
            }

            private void LeafData(int octsav, int type)
            {
                if (type == Normal) _c.Memory(12).Span.CopyTo(_e);
                else Array.Fill(_e, type == Solid ? (byte)0x80 : (byte)0);
                bool narrow = w.Sauer && w._version < 14;
                for (int k = 0; k < 6; k++) _t[k] = narrow ? _c.U8() : _c.U16();
                _material = 0;
                if (w.Sauer && w._version <= 31) OldLeafTail(octsav);
                else NewLeafTail(octsav);
            }

            /// <summary>Sauerbraten up to version 31: mask, material, old surfaces, the old corrections, merges.</summary>
            private void OldLeafTail(int octsav)
            {
                int v = w._version;
                if (v < 7)
                {
                    _c.Skip(3);
                    return;
                }
                int mask = _c.U8();
                if ((mask & 0x80) != 0)
                {
                    int mat = _c.U8();
                    _material = v < 27 ? (mat < OldMaterials.Length ? OldMaterials[mat] : (ushort)0) : ConvertOldMaterial(mat);
                }
                if ((mask & 0x3F) != 0)
                {
                    int surfaces = 6;
                    for (int i = 0; i < surfaces; i++)
                    {
                        if (i < 6 && (mask & 1 << i) == 0) continue;
                        var s = _c.Memory(16).Span; // texture coordinates, size, position, lightmap id, layer
                        if (i < 6)
                        {
                            if ((mask & 0x40) != 0) _c.Skip(12); // normals
                            if ((s[15] & 2) != 0) surfaces++; // a blend layer surface follows the six
                        }
                    }
                }
                if (v <= 11)
                {
                    // the X and Z edge groups and their faces were stored the other way round
                    for (int k = 0; k < 4; k++) (_e[k], _e[8 + k]) = (_e[8 + k], _e[k]);
                    (_t[0], _t[4]) = (_t[4], _t[0]);
                    (_t[1], _t[5]) = (_t[5], _t[1]);
                }
                if (v <= 8 && !IsEmptyEdges() && !IsSolidEdges()) _oldEdges++;
                if (v >= 20 && (octsav & 0x80) != 0)
                {
                    int merged = _c.U8();
                    if ((merged & 0x80) != 0) _c.Skip(8 * BitOperations.PopCount((uint)(_c.U8() & 0x3F)));
                }
            }

            /// <summary>Sauerbraten 32 and later, and Tesseract: optional material, merge mask and surfaces.</summary>
            private void NewLeafTail(int octsav)
            {
                if ((octsav & 0x40) != 0) _material = w.Sauer && w._version == 32 ? ConvertOldMaterial(_c.U8()) : _c.U16();
                if ((octsav & 0x80) != 0) _c.Skip(1);
                if ((octsav & 0x20) == 0) return;
                bool lightmapped = !w._tmap; // OCTA surfaces carry lightmap ids and may carry lightmap coordinates
                int surfMask = _c.U8();
                _c.Skip(1); // total vertices
                for (int i = 0; i < 6; i++)
                {
                    if ((surfMask & 1 << i) == 0) continue;
                    if (lightmapped) _c.Skip(2);
                    int vertMask = _c.U8(), numVerts = _c.U8();
                    int n = numVerts & 0x0F;
                    if (n == 0) continue;
                    bool dup = (numVerts & 0x80) != 0;
                    bool xyz = (vertMask & 0x04) != 0, uv = lightmapped && (vertMask & 0x40) != 0, norm = (vertMask & 0x80) != 0;
                    if (n == 4)
                    {
                        if (xyz && (vertMask & 0x01) != 0)
                        {
                            _c.Skip(8);
                            xyz = false;
                        }
                        if (uv && (vertMask & 0x02) != 0)
                        {
                            _c.Skip(dup ? 16 : 8);
                            uv = false;
                        }
                    }
                    if (norm && (vertMask & 0x08) != 0)
                    {
                        _c.Skip(2);
                        norm = false;
                    }
                    if (xyz || uv || norm) _c.Skip(n * ((xyz ? 4 : 0) + (uv ? 4 : 0) + (norm ? 2 : 0)));
                    if (dup && uv) _c.Skip(n * 4);
                }
            }

            private static ushort ConvertOldMaterial(int m) => (ushort)((m & 7) << 2 | ((m >> 3) & 3) << 5 | ((m >> 5) & 7) << 8);

            private bool IsEmptyEdges() => _e[0] == 0 && _e[1] == 0 && _e[2] == 0 && _e[3] == 0;

            private bool IsSolidEdges()
            {
                foreach (byte b in _e) if (b != 0x80) return false;
                return true;
            }

            /// <summary>The game's edge check: each edge must run forwards within the cube and each axis must have one of non-zero length.</summary>
            private bool ValidEdges()
            {
                for (int d = 0; d < 3; d++)
                {
                    uint f = (uint)(_e[4 * d] | _e[4 * d + 1] << 8 | _e[4 * d + 2] << 16 | _e[4 * d + 3] << 24);
                    uint e0 = f & 0x0F0F0F0Fu, e1 = (f >> 4) & 0x0F0F0F0Fu;
                    if (e0 == e1 || (((e1 + 0x07070707u) | (e1 - e0)) & 0xF0F0F0F0u) != 0) return false;
                }
                return true;
            }

            private void AddLeaf(int node, int x, int y, int z, int size)
            {
                OgzLeafKind kind;
                if (IsEmptyEdges()) kind = OgzLeafKind.Empty;
                else if (!ValidEdges())
                {
                    kind = OgzLeafKind.Empty;
                    _emptied++;
                }
                else kind = IsSolidEdges() ? OgzLeafKind.Solid : OgzLeafKind.Deformed;
                if (kind == OgzLeafKind.Empty) Array.Clear(_e);

                int leaf = _leafCount++;
                if (leaf == _kinds.Length)
                {
                    int n = _kinds.Length * 2;
                    Array.Resize(ref _origins, 3 * n);
                    Array.Resize(ref _scales, n);
                    Array.Resize(ref _kinds, n);
                    Array.Resize(ref _edges, 12 * n);
                    Array.Resize(ref _textures, 6 * n);
                    Array.Resize(ref _materials, n);
                }
                _nodes[node] = ~leaf;
                _origins[3 * leaf] = x;
                _origins[3 * leaf + 1] = y;
                _origins[3 * leaf + 2] = z;
                _scales[leaf] = (byte)BitOperations.Log2((uint)size);
                _kinds[leaf] = kind;
                _e.CopyTo(_edges, 12 * leaf);
                _t.CopyTo(_textures, 6 * leaf);
                _materials[leaf] = _material;
            }
        }
    }
}
