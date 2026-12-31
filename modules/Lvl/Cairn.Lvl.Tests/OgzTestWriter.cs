using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Cairn.Lvl.Tests;

/// <summary>
/// Writes tiny Sauerbraten and Tesseract maps in memory for the reader tests (never game data): the header for the
/// chosen magic and version, variables, game name, entities, virtual slots, an octree the test writes node by node in
/// the version's encoding, and optional lightmaps, PVS and blend map.
/// </summary>
internal sealed class OgzTestWriter
{
    public string Magic { get; init; } = "OCTA";
    public int Version { get; init; } = 33;
    public int WorldSize { get; init; } = 16;
    public string GameIdent { get; init; } = "fps";
    public int Eif { get; init; }
    public string Title { get; init; } = "";

    private readonly MemoryStream _vars = new();
    private int _numVars;
    private readonly MemoryStream _ents = new();
    private int _numEnts;
    private readonly MemoryStream _vslots = new();
    private int _numVSlots;
    private readonly MemoryStream _tree = new();
    private readonly MemoryStream _tail = new();
    private int _lightmaps, _pvs;
    private bool _blend;

    /// <summary>Overrides for the header's counts (to test bad counts).</summary>
    public int? EntityCountOverride { get; set; }
    public int? VariableCountOverride { get; set; }
    public int? VSlotCountOverride { get; set; }

    private bool Tmap => Magic == "TMAP";
    private bool Tesseract => Tmap || GameIdent == "Tesseract";
    private bool NewEncoding => Tesseract || Version >= 32;

    private static void I32(Stream s, int v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteInt32LittleEndian(b, v); s.Write(b); }
    private static void U16(Stream s, int v) { Span<byte> b = stackalloc byte[2]; BinaryPrimitives.WriteUInt16LittleEndian(b, (ushort)v); s.Write(b); }
    private static void F32(Stream s, float v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteSingleLittleEndian(b, v); s.Write(b); }
    private static void Str16(Stream s, string t) { U16(s, t.Length); s.Write(Encoding.Latin1.GetBytes(t)); }

    public OgzTestWriter IntVar(string name, int value) { _vars.WriteByte(0); Str16(_vars, name); I32(_vars, value); _numVars++; return this; }
    public OgzTestWriter FloatVar(string name, float value) { _vars.WriteByte(1); Str16(_vars, name); F32(_vars, value); _numVars++; return this; }
    public OgzTestWriter StringVar(string name, string value) { _vars.WriteByte(2); Str16(_vars, name); Str16(_vars, value); _numVars++; return this; }

    public OgzTestWriter Entity(float x, float y, float z, int type, short a1 = 0, short a2 = 0, short a3 = 0, short a4 = 0, short a5 = 0)
    {
        F32(_ents, x); F32(_ents, y); F32(_ents, z);
        foreach (short a in new[] { a1, a2, a3, a4, a5 }) U16(_ents, a);
        _ents.WriteByte((byte)type);
        _ents.WriteByte(0);
        if (GameIdent != (Tesseract ? "Tesseract" : "fps")) _ents.Write(new byte[Eif]);
        _numEnts++;
        return this;
    }

    /// <summary>A run of unchanged virtual slots.</summary>
    public OgzTestWriter DefaultVSlots(int count) { I32(_vslots, -count); _numVSlots += count; return this; }

    /// <summary>A changed virtual slot; every field's payload is written for the bits set (unused ones as zeros, without parameters one named specscale).</summary>
    public OgzTestWriter VSlot(int changed, int prev, float scale = 1, int rotation = 0, int offsetX = 0, int offsetY = 0, Vector2 scroll = default, Vector3 color = default, (string Name, Vector4 Value)[]? parameters = null,
        float alphaFront = 0, float alphaBack = 0, float refraction = 0)
    {
        I32(_vslots, changed);
        I32(_vslots, prev);
        if ((changed & 1) != 0)
        {
            parameters ??= [("specscale", Vector4.One)];
            U16(_vslots, parameters.Length);
            foreach (var (name, value) in parameters)
            {
                Str16(_vslots, name);
                for (int i = 0; i < 4; i++) F32(_vslots, value[i]);
            }
        }
        if ((changed & 2) != 0) F32(_vslots, scale);
        if ((changed & 4) != 0) I32(_vslots, rotation);
        if ((changed & 8) != 0) { I32(_vslots, offsetX); I32(_vslots, offsetY); }
        if ((changed & 16) != 0) { F32(_vslots, scroll.X); F32(_vslots, scroll.Y); }
        if ((changed & 32) != 0) I32(_vslots, 0);
        if ((changed & 64) != 0) { F32(_vslots, alphaFront); F32(_vslots, alphaBack); }
        if ((changed & 128) != 0) for (int i = 0; i < 3; i++) F32(_vslots, color[i]);
        if (Tesseract && (changed & 512) != 0) { F32(_vslots, refraction); _vslots.Write(new byte[12]); }
        if (Tesseract && (changed & 1024) != 0) I32(_vslots, 0);
        _numVSlots++;
        return this;
    }

    // ---------------------------------------------------------------- octree

    public const byte Children = 0, Empty = 1, Solid = 2, Normal = 3, LodCube = 4;

    /// <summary>A node with 8 children; write them next.</summary>
    public OgzTestWriter Branch() { _tree.WriteByte(Children); return this; }

    /// <summary>Raw octree bytes (for bad node types).</summary>
    public OgzTestWriter Raw(params byte[] bytes) { _tree.Write(bytes); return this; }

    /// <summary>
    /// A leaf (or a LODCUBE's own data) in the version's encoding. <paramref name="surfaces"/> are raw surface bytes for
    /// the new encoding (written after setting bit 0x20) or the old encoding's mask byte and records (when given, they
    /// replace the default mask byte).
    /// </summary>
    public OgzTestWriter Leaf(byte type, byte[]? edges = null, ushort[]? tex = null, int material = -1, int merged = -1, byte[]? surfaces = null, byte extraOctsav = 0)
    {
        tex ??= [1, 1, 1, 1, 1, 1];
        int octsav = type | extraOctsav;
        if (NewEncoding)
        {
            if (material >= 0) octsav |= 0x40;
            if (merged >= 0) octsav |= 0x80;
            if (surfaces is not null) octsav |= 0x20;
        }
        else if (merged >= 0) octsav |= 0x80;
        _tree.WriteByte((byte)octsav);
        if (type == Normal) _tree.Write(edges ?? throw new ArgumentNullException(nameof(edges)));
        foreach (ushort t in tex)
        {
            if (!NewEncoding && Version < 14) _tree.WriteByte((byte)t);
            else U16(_tree, t);
        }
        if (NewEncoding)
        {
            if (material >= 0)
            {
                if (!Tesseract && Version == 32) _tree.WriteByte((byte)material);
                else U16(_tree, material);
            }
            if (merged >= 0) _tree.WriteByte((byte)merged);
            if (surfaces is not null) _tree.Write(surfaces);
            return this;
        }
        if (Version < 7)
        {
            _tree.Write(new byte[3]);
            return this;
        }
        if (surfaces is not null) _tree.Write(surfaces);
        else if (material >= 0) { _tree.WriteByte(0x80); _tree.WriteByte((byte)material); }
        else _tree.WriteByte(0);
        if (Version >= 20 && merged >= 0)
        {
            _tree.WriteByte((byte)merged);
            if ((merged & 0x80) != 0) { _tree.WriteByte(0x01); _tree.Write(new byte[8]); }
        }
        return this;
    }

    public OgzTestWriter Leaves(byte type, int count)
    {
        for (int i = 0; i < count; i++) Leaf(type);
        return this;
    }

    // ---------------------------------------------------------------- after the octree

    /// <summary>A lightmap page (with a type byte from version 17; 4 bytes per pixel when <paramref name="alpha"/>).</summary>
    public OgzTestWriter Lightmap(bool alpha = false, bool unlit = false)
    {
        bool typed = Tesseract || Version >= 17;
        if (typed)
        {
            _tail.WriteByte((byte)((alpha ? 0x10 : 0) | (unlit ? 0x80 : 0)));
            if (unlit) { U16(_tail, 0); U16(_tail, 0); }
        }
        _tail.Write(new byte[(alpha && typed ? 4 : 3) * 512 * 512]);
        _lightmaps++;
        return this;
    }

    /// <summary>A PVS of <paramref name="cells"/> cells with two water planes and a two-level view cell tree.</summary>
    public OgzTestWriter Pvs(int cells)
    {
        I32(_tail, unchecked((int)(5 | 0x80000000)));
        I32(_tail, 2); I32(_tail, 10); I32(_tail, 20);
        for (int i = 0; i < cells; i++) U16(_tail, 5);
        _tail.Write(new byte[5]);
        _tail.WriteByte(0xFE); // bit 0 clear: a child node first, then 7 indices
        _tail.WriteByte(0xFF); for (int i = 0; i < 8; i++) I32(_tail, i);
        for (int i = 0; i < 7; i++) I32(_tail, i);
        _pvs = cells;
        return this;
    }

    /// <summary>A blend map: a branch of a solid node, an image node and two solid nodes; <paramref name="badType"/> replaces the last.</summary>
    public OgzTestWriter BlendMap(int badType = -1)
    {
        _tail.WriteByte(0);
        _tail.WriteByte(1); _tail.WriteByte(7);
        _tail.WriteByte(2); _tail.Write(new byte[64 * 64]);
        _tail.WriteByte(1); _tail.WriteByte(7);
        if (badType >= 0) _tail.WriteByte((byte)badType);
        else { _tail.WriteByte(1); _tail.WriteByte(7); }
        _blend = true;
        return this;
    }

    public OgzTestWriter Trailing(int bytes) { _tail.Write(new byte[bytes]); return this; }

    // ---------------------------------------------------------------- assembly

    /// <summary>The inflated map.</summary>
    public byte[] Raw()
    {
        var s = new MemoryStream();
        s.Write(Encoding.Latin1.GetBytes(Magic));
        I32(s, Version);
        int numVars = VariableCountOverride ?? _numVars, numEnts = EntityCountOverride ?? _numEnts, numVSlots = VSlotCountOverride ?? _numVSlots;
        if (Tmap)
        {
            I32(s, 36); I32(s, WorldSize); I32(s, numEnts); I32(s, _pvs); I32(s, _blend ? 1 : 0); I32(s, numVars); I32(s, numVSlots);
        }
        else if (Version <= 28)
        {
            I32(s, 196); I32(s, WorldSize); I32(s, numEnts); I32(s, _pvs); I32(s, _lightmaps);
            s.Write(new byte[16]);
            s.WriteByte((byte)(_blend ? 1 : 0));
            s.Write(new byte[23]);
            var title = new byte[128];
            Encoding.Latin1.GetBytes(Title).CopyTo(title, 0);
            s.Write(title);
        }
        else
        {
            I32(s, Version >= 30 ? 40 : 36); I32(s, WorldSize); I32(s, numEnts); I32(s, _pvs); I32(s, _lightmaps); I32(s, _blend ? 1 : 0); I32(s, numVars);
            if (Version >= 30) I32(s, numVSlots);
        }
        if (Tmap || Version >= 29) _vars.WriteTo(s);
        if (Tmap || Version >= 16)
        {
            s.WriteByte((byte)GameIdent.Length);
            s.Write(Encoding.Latin1.GetBytes(GameIdent));
            s.WriteByte(0);
            U16(s, Eif);
            U16(s, 0);
        }
        if (!Tmap && Version < 14) s.Write(new byte[256]);
        else { U16(s, 2); U16(s, 0); U16(s, 1); }
        _ents.WriteTo(s);
        if (Tmap || Version >= 30) _vslots.WriteTo(s);
        _tree.WriteTo(s);
        _tail.WriteTo(s);
        return s.ToArray();
    }

    /// <summary>The map as stored: gzip with a valid trailer.</summary>
    public byte[] Bytes() => Gzip(Raw());

    public static byte[] Gzip(byte[] raw)
    {
        var o = new MemoryStream();
        using (var z = new GZipStream(o, CompressionLevel.Fastest, leaveOpen: true)) z.Write(raw);
        return o.ToArray();
    }

    /// <summary>Edge bytes for a cube whose +X face is pushed in to <paramref name="x"/> eighths (a ramp-free, valid deformed cube).</summary>
    public static byte[] Squashed(int x)
    {
        var e = Enumerable.Repeat((byte)0x80, 12).ToArray();
        for (int k = 0; k < 4; k++) e[k] = (byte)(x << 4);
        return e;
    }
}
