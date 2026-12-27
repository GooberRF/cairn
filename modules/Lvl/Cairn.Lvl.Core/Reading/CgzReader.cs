using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using Cairn.Formats;
using Cairn.Lvl.Model;

namespace Cairn.Lvl.Reading;

/// <summary>
/// Reads Cube 1 (map versions 1 to 5) and AssaultCube (versions 6 to 10, magic <c>ACMP</c>, or <c>CUBE</c> in early
/// maps) <c>.cgz</c> maps into a <see cref="CgzMap"/>: header, AssaultCube 1.3's header extras, entities and the grid.
/// Versions 1 to 5 are Cube 1 maps and keep Cube 1's entity types; AssaultCube maps are given in AssaultCube 1.3's
/// form (types renumbered and attributes scaled as 1.3 converts older maps on load). The stated header size is used
/// only from version 10, where it is where the entities start. Every count is checked against the bytes left; a file
/// that does not fit throws <see cref="AssetFormatException"/>.
/// </summary>
public static class CgzReader
{
    /// <summary>The largest inflated map accepted (a 2048 x 2048 grid of the largest records is about 40 MB).</summary>
    public const int MaxInflatedBytes = 64 << 20;

    /// <summary>The newest map version (AssaultCube 1.3).</summary>
    public const int NewestVersion = 10;

    /// <summary>The newest Cube 1 map version.</summary>
    public const int Cube1Version = 5;

    /// <summary>The most entities a map holds (as the games check).</summary>
    public const int MaxEntities = 65535;

    /// <summary>The most header extra bytes the game reads (the rest up to the header size is skipped).</summary>
    public const int MaxHeaderExtra = 1 << 20;

    private const int BaseHeader = 916, Header = 980, MediaRequestBytes = 128;
    private const int MinSizeFactor = 6, MaxSizeFactor = 11;
    private const int CodeFullSolid = 253, CodeCopy = 254, CodeRun = 255;

    /// <summary>A count for a message, with thousands separators in every culture.</summary>
    private static string N(long n) => n.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>True when <paramref name="name"/> has the <c>.cgz</c> extension.</summary>
    public static bool HasExtension(string? name) => string.Equals(Path.GetExtension(name), ".cgz", StringComparison.OrdinalIgnoreCase);

    /// <summary>Reads a map file (gzip-compressed, as stored).</summary>
    /// <exception cref="AssetFormatException">Not a Cube 1 or AssaultCube map, a version no game wrote, or a damaged file.</exception>
    public static CgzMap Read(byte[] data, string name)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(name);
        return ReadInflated(CubeGzip.Inflate(data, name, MaxInflatedBytes), name);
    }

    /// <summary>Reads an already inflated map.</summary>
    /// <exception cref="AssetFormatException">As <see cref="Read"/>.</exception>
    public static CgzMap ReadInflated(byte[] raw, string name)
    {
        ArgumentNullException.ThrowIfNull(raw);
        ArgumentNullException.ThrowIfNull(name);
        return new Walker(raw, name).Run();
    }

    /// <summary>Where the entities start, as AssaultCube 1.3 decides it (the stated size is trusted only from version 10).</summary>
    public static int EntityOffset(int version, int headerSize) =>
        version < 4 ? BaseHeader
        : version is 7 or 8 ? Header + MediaRequestBytes
        : version < 10 || headerSize < Header ? Header
        : headerSize;

    private sealed class Walker(byte[] raw, string name)
    {
        private readonly List<string> _notes = [];

        private AssetFormatException Damaged(string what) => new($"'{name}' is damaged: {what}.");

        private int I32(int at) => BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(at));
        private short I16(int at) => BinaryPrimitives.ReadInt16LittleEndian(raw.AsSpan(at));

        public CgzMap Run()
        {
            if (raw.Length < 20) throw new AssetFormatException($"'{name}' is too short to be a map ({raw.Length} bytes once inflated).");
            string magic = Encoding.Latin1.GetString(raw, 0, 4);
            if (magic is not ("CUBE" or "ACMP"))
                throw new AssetFormatException($"'{name}' is not a Cube 1 or AssaultCube map (its signature is not CUBE or ACMP).");
            int version = I32(4), headerSize = I32(8), sizeFactor = I32(12), numEnts = I32(16);
            if (version > NewestVersion)
                throw new AssetFormatException($"'{name}' is a map of version {version}, newer than any Cairn reads (up to {NewestVersion}, AssaultCube 1.3).");
            if (version < 1) throw Damaged($"its map version is {version}");
            if (sizeFactor < MinSizeFactor || sizeFactor > MaxSizeFactor)
                throw Damaged($"its grid size factor is {sizeFactor}, not {MinSizeFactor} to {MaxSizeFactor}");
            if (numEnts < 0 || numEnts > MaxEntities) throw Damaged($"it says it holds {numEnts} entities (at most {MaxEntities})");
            var game = version <= Cube1Version ? CubeGame.Cube1 : CubeGame.AssaultCube;
            if (game == CubeGame.Cube1 && magic != "CUBE") _notes.Add($"A version {version} map with the ACMP signature: Cube 1 wrote only CUBE; it is read as a Cube 1 map.");
            if (version is 1 or 2 or 7) _notes.Add($"No sample map of version {version} was available; it is read by the rules of the game's source.");

            int entityOffset = EntityOffset(version, headerSize);
            int fixedHeader = version < 4 ? BaseHeader : version is 7 or 8 ? Header + MediaRequestBytes : Header;
            if (raw.Length < fixedHeader) throw Damaged($"its {fixedHeader}-byte header ends early ({raw.Length} bytes)");
            if (entityOffset > raw.Length) throw Damaged($"its header size {entityOffset} is beyond the end of the map ({raw.Length} bytes)");
            string title = Latin1Z(raw.AsSpan(20, 128));

            int waterLevel = -100000, revision = 0, ambient = 0, flags = 0, timestamp = 0;
            (byte, byte, byte, byte) waterColor = default;
            string mediaRequest = "";
            if (version >= 4)
            {
                waterLevel = I32(916);
                if (game == CubeGame.AssaultCube)
                {
                    waterColor = (raw[920], raw[921], raw[922], raw[923]);
                    revision = I32(924);
                    ambient = I32(928);
                    if (version >= 10)
                    {
                        flags = I32(932);
                        timestamp = I32(936);
                    }
                }
            }
            if (version is 7 or 8) mediaRequest = Latin1Z(raw.AsSpan(Header, MediaRequestBytes));

            var extras = ImmutableArray<CgzHeaderExtra>.Empty;
            string? license = null, comment = null;
            CgzVantagePoint? vantage = null;
            var configs = ImmutableArray.CreateBuilder<string>();
            if (version >= 9 && entityOffset > Header)
            {
                int end = Math.Min(entityOffset, Header + MaxHeaderExtra);
                if (entityOffset > end) _notes.Add($"The header extras are {N(entityOffset - Header)} bytes; the game reads the first {N(MaxHeaderExtra)} and skips the rest.");
                extras = Extras(raw.AsSpan(Header, end - Header));
                foreach (var x in extras)
                {
                    switch (x.Type)
                    {
                        case CgzHeaderExtra.MapInfo:
                            (license, comment) = MapInfo(x.Data.AsSpan());
                            break;
                        case CgzHeaderExtra.VantagePoint:
                            vantage = Vantage(x.Data.AsSpan());
                            break;
                        case CgzHeaderExtra.Config:
                            if (x.Data.Length > 0 && x.Data[^1] == 0) configs.Add(Encoding.Latin1.GetString(x.Data.AsSpan(0, x.Data.Length - 1)));
                            else _notes.Add("An embedded config does not end in a zero byte; the game does not run it, nor does Cairn.");
                            break;
                    }
                }
            }

            var entities = Entities(game, version, entityOffset, numEnts, out int notConverted);
            int p = entityOffset + numEnts * (version >= 10 ? 16 : 12);
            var (grid, records, end2) = Cubes(version, sizeFactor, p);
            int trailing = raw.Length - end2;
            if (trailing != 0) _notes.Add($"{trailing} bytes follow the grid; the game ignores them.");
            if (notConverted > 0) _notes.Add($"{notConverted} entities have an attribute too large to convert to AssaultCube 1.3's scaled form; they keep the old value, as the game does.");

            return new CgzMap
            {
                Name = name,
                Game = game,
                Magic = magic,
                Version = version,
                HeaderSize = headerSize,
                EntityOffset = entityOffset,
                Title = title,
                WaterLevelStored = waterLevel,
                WaterColor = waterColor,
                MapRevision = revision,
                Ambient = ambient,
                Flags = flags,
                Timestamp = timestamp,
                MediaRequest = mediaRequest,
                Extras = extras,
                License = license,
                Comment = comment,
                VantagePoint = vantage,
                EmbeddedConfigs = configs.ToImmutable(),
                Entities = entities,
                EntitiesNotConverted = notConverted,
                Grid = grid,
                Records = records,
                InflatedBytes = raw.Length,
                TrailingBytes = trailing,
                Notes = [.. _notes],
            };
        }

        private static string Latin1Z(ReadOnlySpan<byte> bytes)
        {
            int end = bytes.IndexOf((byte)0);
            return Encoding.Latin1.GetString(end < 0 ? bytes : bytes[..end]);
        }

        // ---------------------------------------------------------------- header extras

        /// <summary>Records of (variable-length length, variable-length flags, data); stops silently at a record that does not fit, as the game.</summary>
        private ImmutableArray<CgzHeaderExtra> Extras(ReadOnlySpan<byte> buf)
        {
            var list = ImmutableArray.CreateBuilder<CgzHeaderExtra>();
            int q = 0;
            while (true)
            {
                if (!GetUInt(buf, ref q, out int len) || !GetUInt(buf, ref q, out int flags) || len < 0 || flags < 0 || len > buf.Length - q)
                {
                    if (q < buf.Length) _notes.Add($"The header extras stop at a record that does not fit ({buf.Length - q} bytes left unread), as the game stops.");
                    break;
                }
                list.Add(new CgzHeaderExtra(flags & 0x3F, flags & ~0x3F, [.. buf.Slice(q, len)]));
                q += len;
            }
            return list.ToImmutable();
        }

        /// <summary>The engine's variable-length unsigned int: 7 bits a byte, low bits first, at most 4 bytes (bit 28 sign-extends).</summary>
        internal static bool GetUInt(ReadOnlySpan<byte> b, ref int p, out int value)
        {
            value = 0;
            if (p >= b.Length) return false;
            int n = b[p++];
            if ((n & 0x80) != 0)
            {
                if (p >= b.Length) return false;
                n += (b[p++] << 7) - 0x80;
                if ((n & (1 << 14)) != 0)
                {
                    if (p >= b.Length) return false;
                    n += (b[p++] << 14) - (1 << 14);
                    if ((n & (1 << 21)) != 0)
                    {
                        if (p >= b.Length) return false;
                        n += (b[p++] << 21) - (1 << 21);
                        if ((n & (1 << 28)) != 0) n |= unchecked((int)0xF0000000);
                    }
                }
            }
            value = n;
            return true;
        }

        /// <summary>The engine's variable-length signed int: one byte, or 0x80 and an int16, or 0x81 and an int32.</summary>
        private static bool GetInt(ReadOnlySpan<byte> b, ref int p, out int value)
        {
            value = 0;
            if (p >= b.Length) return false;
            sbyte c = unchecked((sbyte)b[p++]);
            if (c == -128)
            {
                if (p + 2 > b.Length) return false;
                value = BinaryPrimitives.ReadInt16LittleEndian(b[p..]);
                p += 2;
            }
            else if (c == -127)
            {
                if (p + 4 > b.Length) return false;
                value = BinaryPrimitives.ReadInt32LittleEndian(b[p..]);
                p += 4;
            }
            else value = c;
            return true;
        }

        /// <summary>Map info: two strings sent one int per character, each ending in 0: the licence, then the comment.</summary>
        private static (string?, string?) MapInfo(ReadOnlySpan<byte> d)
        {
            var strings = new List<string>(2);
            var sb = new StringBuilder();
            int r = 0;
            while (strings.Count < 2 && GetInt(d, ref r, out int c))
            {
                if (c == 0)
                {
                    strings.Add(sb.ToString());
                    sb.Clear();
                }
                else sb.Append((char)(c & 0xFF));
            }
            return (strings.Count > 0 ? strings[0] : null, strings.Count > 1 ? strings[1] : null);
        }

        /// <summary>Vantage point: x, y, z in sixteenths of a cube, yaw and pitch in degrees.</summary>
        private static CgzVantagePoint? Vantage(ReadOnlySpan<byte> d)
        {
            Span<int> v = stackalloc int[5];
            int r = 0;
            for (int i = 0; i < 5; i++)
                if (!GetInt(d, ref r, out v[i])) return null;
            return new CgzVantagePoint(new Vector3(v[0] / 16f, v[1] / 16f, v[2] / 16f), v[3], v[4]);
        }

        // ---------------------------------------------------------------- entities

        private ImmutableArray<CgzEntity> Entities(CubeGame game, int version, int at, int count, out int notConverted)
        {
            int size = version >= 10 ? 16 : 12;
            if ((long)count * size > raw.Length - at)
                throw Damaged($"its {count} entities ({count * size} bytes) do not fit in the {raw.Length - at} bytes after the header");
            var list = ImmutableArray.CreateBuilder<CgzEntity>(count);
            notConverted = 0;
            for (int i = 0; i < count; i++, at += size)
            {
                short x = I16(at), y = I16(at + 2), z = I16(at + 4);
                int a1 = I16(at + 6), type = raw[at + 8], a2 = raw[at + 9], a3 = raw[at + 10], a4 = raw[at + 11];
                short a5 = 0;
                sbyte a6 = 0;
                byte a7 = 0;
                if (version >= 10)
                {
                    a5 = I16(at + 12);
                    a6 = unchecked((sbyte)raw[at + 14]);
                    a7 = raw[at + 15];
                }
                byte unscaled = 0;
                if (game == CubeGame.Cube1)
                {
                    // Cube 1's own fix-ups for lights saved by its betas
                    if (type == 1)
                    {
                        if (a2 == 0) a2 = 255;
                        if (a1 > 32) a1 = 32;
                    }
                }
                else
                {
                    if (type == 1 && a1 >= 0)
                    {
                        if (a2 == 0) a2 = 255;
                        if (a1 > 32) a1 = 32;
                    }
                    if (version < 8 && type is >= 7 and <= 15) type++; // the helmet was inserted at 7 in version 8
                    if (version < 10 && type < CgzEntities.TypeCount) unscaled = ToVersion10(type, ref a1, ref a2, ref a3, ref a4);
                    if (unscaled != 0) notConverted++;
                }
                list.Add(new CgzEntity(game, CubeEntities.Kind(game, type), type, x, y, z, (short)a1, (byte)a2, (byte)a3, (byte)a4, a5, a6, a7, unscaled));
            }
            return list.MoveToImmutable();
        }

        /// <summary>
        /// AssaultCube 1.3's conversion of an older entity: flag and map model yaws rounded to 15 degrees, negative light
        /// radii to 0, then attributes 1 to 4 wrapped and multiplied by the type's scale. An attribute whose product does
        /// not fit keeps its value from before wrapping; its bit is set in the result.
        /// </summary>
        private static byte ToVersion10(int type, ref int a1, ref int a2, ref int a3, ref int a4)
        {
            const int Light = 1, MapModel = 10, Flag = 13;
            if (type is Flag or MapModel) a1 = a1 + 7 - (a1 + 7) % 15;
            if (type == Light && a1 < 0) a1 = 0;
            byte unscaled = 0;
            if (!Scale(type, 1, ref a1, short.MinValue, short.MaxValue)) unscaled |= 1;
            if (!Scale(type, 2, ref a2, 0, 255)) unscaled |= 2;
            if (!Scale(type, 3, ref a3, 0, 255)) unscaled |= 4;
            if (!Scale(type, 4, ref a4, 0, 255)) unscaled |= 8;
            return unscaled;

            static bool Scale(int type, int index, ref int a, int min, int max)
            {
                int scale = CgzEntities.Scale(CubeGame.AssaultCube, type, index);
                int wrap = Math.Abs(CgzEntities.Wrap(type, index) / scale);
                int v = wrap != 0 ? (a % wrap + wrap) % wrap : a;
                v *= scale;
                if (v < min || v > max) return false;
                a = v;
                return true;
            }
        }

        // ---------------------------------------------------------------- grid

        private (CgzGrid, CgzRecordCounts, int) Cubes(int version, int sizeFactor, int p)
        {
            int n = 1 << (2 * sizeFactor);
            var types = new CgzCubeType[n];
            var floors = new sbyte[n];
            var ceilings = new sbyte[n];
            var wall = new byte[n];
            var floorTex = new byte[n];
            var ceilTex = new byte[n];
            var upper = new byte[n];
            var vdelta = new byte[n];
            var tags = new byte[n];
            int solid = 0, open = 0, full = 0, copies = 0, runs = 0, runCubes = 0;
            int lightBytes = version <= 2 ? 2 : 0;
            int openBytes = 5 + lightBytes + 1 + (version >= 2 ? 1 : 0) + (version >= 5 ? 1 : 0);
            int k = 0, prev = -1;
            while (k < n)
            {
                if (p >= raw.Length) throw Damaged($"the grid ends early: {N(k)} of {N(n)} cubes read");
                int code = raw[p++];
                if (code == CodeRun)
                {
                    if (prev < 0) throw Damaged("the grid starts with a run, which repeats no cube");
                    Need(p, 1, k, n);
                    int count = raw[p++];
                    if (count > n - k) throw Damaged($"a run of {count} cubes at cube {N(k)} passes the end of the grid ({N(n)} cubes)");
                    types.AsSpan(k, count).Fill(types[prev]);
                    floors.AsSpan(k, count).Fill(floors[prev]);
                    ceilings.AsSpan(k, count).Fill(ceilings[prev]);
                    wall.AsSpan(k, count).Fill(wall[prev]);
                    floorTex.AsSpan(k, count).Fill(floorTex[prev]);
                    ceilTex.AsSpan(k, count).Fill(ceilTex[prev]);
                    upper.AsSpan(k, count).Fill(upper[prev]);
                    vdelta.AsSpan(k, count).Fill(vdelta[prev]);
                    tags.AsSpan(k, count).Fill(tags[prev]);
                    k += count;
                    runs++;
                    runCubes += count;
                    continue;
                }
                if (code == CodeCopy)
                {
                    // a copy of the previous cube with a stored light (Cube betas); the light is recomputed, so both bytes go
                    if (prev < 0) throw Damaged("the grid starts with a copy record, which copies no cube");
                    Need(p, 2, k, n);
                    p += 2;
                    (types[k], floors[k], ceilings[k], wall[k], floorTex[k], ceilTex[k], upper[k], vdelta[k], tags[k]) =
                        (types[prev], floors[prev], ceilings[prev], wall[prev], floorTex[prev], ceilTex[prev], upper[prev], vdelta[prev], tags[prev]);
                    copies++;
                }
                else if (code == 0)
                {
                    Need(p, 2 + lightBytes, k, n);
                    types[k] = CgzCubeType.Solid;
                    wall[k] = upper[k] = raw[p];
                    vdelta[k] = raw[p + 1];
                    p += 2 + lightBytes;
                    floors[k] = 0;
                    ceilings[k] = 16;
                    floorTex[k] = 3;
                    ceilTex[k] = 4;
                    solid++;
                }
                else if (code is >= 1 and <= 5 or CodeFullSolid)
                {
                    Need(p, openBytes, k, n);
                    types[k] = code == CodeFullSolid ? CgzCubeType.Solid : (CgzCubeType)code;
                    sbyte floor = unchecked((sbyte)raw[p]), ceiling = unchecked((sbyte)raw[p + 1]);
                    if (floor >= ceiling) floor = unchecked((sbyte)(ceiling - 1)); // as the games fix maps older than 2001
                    floors[k] = floor;
                    ceilings[k] = ceiling;
                    wall[k] = raw[p + 2];
                    floorTex[k] = raw[p + 3];
                    ceilTex[k] = raw[p + 4];
                    int q = p + 5 + lightBytes;
                    vdelta[k] = raw[q++];
                    upper[k] = version >= 2 ? raw[q++] : wall[k];
                    tags[k] = version >= 5 ? raw[q++] : (byte)0;
                    p = q;
                    if (code == CodeFullSolid) full++;
                    else open++;
                }
                else throw Damaged($"cube {N(k)} has record code {code}, which no map stores");
                prev = k++;
            }
            var grid = new CgzGrid(sizeFactor, types, floors, ceilings, wall, floorTex, ceilTex, upper, vdelta, tags);
            return (grid, new CgzRecordCounts(solid, open, full, copies, runs, runCubes), p);
        }

        private void Need(int p, int bytes, int k, int n)
        {
            if (p + bytes > raw.Length) throw Damaged($"the grid ends early, inside the record of cube {N(k)} of {N(n)}");
        }
    }
}
