using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Cairn.Lvl.Tests;

/// <summary>
/// Writes tiny Cube 1 and AssaultCube maps in memory for the reader tests (never game data): the header for the chosen
/// magic and version, AssaultCube 1.3's header extras, entities in the version's record size, and grid records the test
/// writes one by one in the version's layout (<see cref="FillSolid"/> completes the grid with runs).
/// </summary>
internal sealed class CgzTestWriter
{
    public string Magic { get; init; } = "ACMP";
    public int Version { get; init; } = 9;
    public int SizeFactor { get; init; } = 6;
    public string Title { get; init; } = "";
    public int WaterLevel { get; init; } = -100000;
    public byte[] WaterColor { get; init; } = [0, 0, 0, 0];
    public int Revision { get; init; }
    public int Ambient { get; init; }
    public int Flags { get; init; }
    public int Timestamp { get; init; }
    public string MediaRequest { get; init; } = "";

    /// <summary>Overrides for header fields (to test stale and bad values).</summary>
    public int? HeaderSizeOverride { get; set; }
    public int? EntityCountOverride { get; set; }

    private readonly MemoryStream _extras = new();
    private readonly MemoryStream _ents = new();
    private int _numEnts;
    private readonly MemoryStream _cubes = new();

    /// <summary>Cubes written so far (runs included).</summary>
    public int Cubes { get; private set; }

    private int GridCubes => 1 << (2 * SizeFactor);
    private int LightBytes => Version <= 2 ? 2 : 0;

    private static void I32(Stream s, int v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteInt32LittleEndian(b, v); s.Write(b); }
    private static void I16(Stream s, int v) { Span<byte> b = stackalloc byte[2]; BinaryPrimitives.WriteInt16LittleEndian(b, (short)v); s.Write(b); }

    /// <summary>The engine's variable-length unsigned int.</summary>
    public static void PutUInt(Stream s, int n)
    {
        if (n < 0 || n >= 1 << 21)
        {
            s.WriteByte((byte)(0x80 | (n & 0x7F)));
            s.WriteByte((byte)(0x80 | ((n >> 7) & 0x7F)));
            s.WriteByte((byte)(0x80 | ((n >> 14) & 0x7F)));
            s.WriteByte((byte)(n >> 21));
        }
        else if (n < 1 << 7) s.WriteByte((byte)n);
        else if (n < 1 << 14)
        {
            s.WriteByte((byte)(0x80 | (n & 0x7F)));
            s.WriteByte((byte)(n >> 7));
        }
        else
        {
            s.WriteByte((byte)(0x80 | (n & 0x7F)));
            s.WriteByte((byte)(0x80 | ((n >> 7) & 0x7F)));
            s.WriteByte((byte)(n >> 14));
        }
    }

    /// <summary>The engine's variable-length signed int.</summary>
    public static void PutInt(Stream s, int n)
    {
        if (n is < 128 and > -127) s.WriteByte(unchecked((byte)n));
        else if (n is < 0x8000 and >= -0x8000) { s.WriteByte(0x80); I16(s, n); }
        else { s.WriteByte(0x81); I32(s, n); }
    }

    /// <summary>A header extra record (version 10).</summary>
    public CgzTestWriter Extra(int flags, byte[] data)
    {
        PutUInt(_extras, data.Length);
        PutUInt(_extras, flags);
        _extras.Write(data);
        return this;
    }

    /// <summary>Raw bytes in the header extras (a damaged record).</summary>
    public CgzTestWriter ExtraBytes(params byte[] bytes) { _extras.Write(bytes); return this; }

    public CgzTestWriter Config(string text) => Extra(0x45, [.. Encoding.Latin1.GetBytes(text), 0]);

    public CgzTestWriter MapInfo(string license, string comment)
    {
        var m = new MemoryStream();
        foreach (char c in license + "\0" + comment + "\0") PutInt(m, c);
        return Extra(0x41, m.ToArray());
    }

    public CgzTestWriter Vantage(int x16, int y16, int z16, int yaw, int pitch)
    {
        var m = new MemoryStream();
        foreach (int v in new[] { x16, y16, z16, yaw, pitch }) PutInt(m, v);
        return Extra(0x46, m.ToArray());
    }

    public CgzTestWriter Entity(int x, int y, int z, int type, int a1 = 0, int a2 = 0, int a3 = 0, int a4 = 0, int a5 = 0, int a6 = 0, int a7 = 0)
    {
        I16(_ents, x); I16(_ents, y); I16(_ents, z); I16(_ents, a1);
        _ents.WriteByte((byte)type); _ents.WriteByte((byte)a2); _ents.WriteByte((byte)a3); _ents.WriteByte((byte)a4);
        if (Version >= 10) { I16(_ents, a5); _ents.WriteByte(unchecked((byte)a6)); _ents.WriteByte((byte)a7); }
        _numEnts++;
        return this;
    }

    /// <summary>A solid record (code 0).</summary>
    public CgzTestWriter Solid(int wtex, int vdelta = 0)
    {
        _cubes.WriteByte(0); _cubes.WriteByte((byte)wtex); _cubes.WriteByte((byte)vdelta);
        _cubes.Write(new byte[LightBytes]);
        Cubes++;
        return this;
    }

    /// <summary>An open record (codes 1 to 5), or a full solid one (253), in the version's layout.</summary>
    public CgzTestWriter Open(int code, int floor, int ceil, int wtex, int ftex, int ctex, int vdelta = 0, int utex = 0, int tag = 0)
    {
        _cubes.WriteByte((byte)code);
        _cubes.WriteByte(unchecked((byte)floor)); _cubes.WriteByte(unchecked((byte)ceil));
        _cubes.WriteByte((byte)wtex); _cubes.WriteByte((byte)ftex); _cubes.WriteByte((byte)ctex);
        _cubes.Write(new byte[LightBytes]);
        _cubes.WriteByte((byte)vdelta);
        if (Version >= 2) _cubes.WriteByte((byte)utex);
        if (Version >= 5) _cubes.WriteByte((byte)tag);
        Cubes++;
        return this;
    }

    /// <summary>A copy of the previous cube with a light byte (code 254).</summary>
    public CgzTestWriter Copy(int light = 0) { _cubes.WriteByte(254); _cubes.WriteByte((byte)light); _cubes.WriteByte(0); Cubes++; return this; }

    /// <summary>A run repeating the previous cube (code 255).</summary>
    public CgzTestWriter Run(int count) { _cubes.WriteByte(255); _cubes.WriteByte((byte)count); Cubes += count; return this; }

    /// <summary>Raw grid bytes (counted as no cubes).</summary>
    public CgzTestWriter RawCubes(params byte[] bytes) { _cubes.Write(bytes); return this; }

    /// <summary>Completes the grid: a solid cube (wall texture 2) and runs of it.</summary>
    public CgzTestWriter FillSolid()
    {
        if (Cubes >= GridCubes) return this;
        Solid(2);
        while (Cubes < GridCubes) Run(Math.Min(255, GridCubes - Cubes));
        return this;
    }

    /// <summary>The header's own size: 916, 980, 1108 (versions 7 and 8), or 980 + the extras (version 10).</summary>
    public int NaturalHeaderSize => Version < 4 ? 916 : Version is 7 or 8 ? 1108 : Version >= 10 ? 980 + (int)_extras.Length : 980;

    /// <summary>The map once inflated.</summary>
    public byte[] Inflated()
    {
        var s = new MemoryStream();
        s.Write(Encoding.Latin1.GetBytes(Magic.PadRight(4)[..4]));
        I32(s, Version);
        I32(s, HeaderSizeOverride ?? NaturalHeaderSize);
        I32(s, SizeFactor);
        I32(s, EntityCountOverride ?? _numEnts);
        var title = new byte[128];
        Encoding.Latin1.GetBytes(Title).AsSpan(0, Math.Min(127, Title.Length)).CopyTo(title);
        s.Write(title);
        s.Write(new byte[768]);
        if (Version >= 4)
        {
            I32(s, WaterLevel);
            s.Write(WaterColor);
            I32(s, Revision);
            I32(s, Ambient);
            I32(s, Flags);
            I32(s, Timestamp);
            s.Write(new byte[40]);
        }
        if (Version is 7 or 8)
        {
            var m = new byte[128];
            Encoding.Latin1.GetBytes(MediaRequest).CopyTo(m, 0);
            s.Write(m);
        }
        if (Version >= 10) s.Write(_extras.ToArray());
        s.Write(_ents.ToArray());
        s.Write(_cubes.ToArray());
        return s.ToArray();
    }

    /// <summary>The map as stored (gzip).</summary>
    public byte[] Build()
    {
        var o = new MemoryStream();
        using (var gz = new GZipStream(o, CompressionLevel.Fastest, leaveOpen: true)) gz.Write(Inflated());
        return o.ToArray();
    }
}
