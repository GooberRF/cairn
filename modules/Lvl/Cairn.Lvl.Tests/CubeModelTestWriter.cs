using System.Buffers.Binary;
using System.Text;

namespace Cairn.Lvl.Tests;

/// <summary>Tiny <c>.md2</c> and <c>.md3</c> models built in memory for the map model tests.</summary>
internal static class CubeModelTestWriter
{
    /// <summary>One GL command: a strip (or a fan) of (s, t, vertex) corners.</summary>
    internal sealed record GlCommand(bool Fan, (float S, float T, int Vertex)[] Corners);

    /// <summary>
    /// An md2: <paramref name="frames"/> holds each frame's vertices as (x, y, z) bytes; every frame uses
    /// <paramref name="scale"/> and <paramref name="translate"/>.
    /// </summary>
    public static byte[] Md2(Vector3 scale, Vector3 translate, IReadOnlyList<(byte X, byte Y, byte Z)[]> frames, IReadOnlyList<GlCommand> commands)
    {
        int vertices = frames[0].Length;
        int frameSize = 40 + 4 * vertices;
        var words = new List<int>();
        foreach (var c in commands)
        {
            words.Add(c.Fan ? -c.Corners.Length : c.Corners.Length);
            foreach (var (s, t, v) in c.Corners) words.AddRange([BitConverter.SingleToInt32Bits(s), BitConverter.SingleToInt32Bits(t), v]);
        }
        words.Add(0);
        int frameOffset = 68, commandOffset = frameOffset + frames.Count * frameSize;
        var m = new MemoryStream();
        foreach (int v in new[] { 0x32504449, 8, 64, 64, frameSize, 0, vertices, 0, 0, words.Count, frames.Count, 68, 68, 68, frameOffset, commandOffset, commandOffset + words.Count * 4 }) I32(m, v);
        foreach (var frame in frames)
        {
            F32(m, scale.X); F32(m, scale.Y); F32(m, scale.Z);
            F32(m, translate.X); F32(m, translate.Y); F32(m, translate.Z);
            m.Write(new byte[16]);
            foreach (var (x, y, z) in frame) m.Write([x, y, z, 0]);
        }
        foreach (int w in words) I32(m, w);
        return m.ToArray();
    }

    /// <summary>A one-triangle md2 (frame 0): corners (0, 0, 0), (16, 0, 0), (0, 32, 0) with UVs (0, 0), (1, 0), (0, 1).</summary>
    public static byte[] Triangle() => Md2(Vector3.One, Vector3.Zero, [[(0, 0, 0), (16, 0, 0), (0, 32, 0)]],
        [new GlCommand(false, [(0f, 0f, 0), (1f, 0f, 1), (0f, 1f, 2)])]);

    /// <summary>One md3 surface: its name, positions per frame (md3 units), texture coordinates and triangles.</summary>
    internal sealed record Md3Surface(string Name, Vector3[][] Frames, Vector2[] Uvs, int[] Triangles);

    public static byte[] Md3(params Md3Surface[] surfaces)
    {
        int frames = surfaces.Length > 0 ? surfaces[0].Frames.Length : 1;
        var m = new MemoryStream();
        m.Write("IDP3"u8);
        I32(m, 15);
        m.Write(new byte[64]);
        I32(m, 0);
        I32(m, frames); I32(m, 0); I32(m, surfaces.Length); I32(m, 0);
        int framesOffset = 108;
        int meshOffset = framesOffset + frames * 56;
        int size = surfaces.Sum(Size);
        I32(m, framesOffset); I32(m, meshOffset); I32(m, meshOffset); I32(m, meshOffset + size);
        m.Write(new byte[frames * 56]);
        foreach (var s in surfaces)
        {
            int vertices = s.Uvs.Length;
            int tris = 108, uvs = tris + s.Triangles.Length * 4, xyz = uvs + vertices * 8;
            m.Write("IDP3"u8);
            var name = new byte[64];
            Encoding.Latin1.GetBytes(s.Name).CopyTo(name, 0);
            m.Write(name);
            I32(m, 0); I32(m, frames); I32(m, 0); I32(m, vertices); I32(m, s.Triangles.Length / 3);
            I32(m, tris); I32(m, tris); I32(m, uvs); I32(m, xyz); I32(m, Size(s));
            foreach (int i in s.Triangles) I32(m, i);
            foreach (var uv in s.Uvs) { F32(m, uv.X); F32(m, uv.Y); }
            foreach (var frame in s.Frames)
                foreach (var p in frame) { I16(m, (short)(p.X * 64)); I16(m, (short)(p.Y * 64)); I16(m, (short)(p.Z * 64)); I16(m, 0); }
        }
        return m.ToArray();

        static int Size(Md3Surface s) => 108 + s.Triangles.Length * 4 + s.Uvs.Length * 8 + s.Frames.Length * s.Uvs.Length * 8;
    }

    /// <summary>A 2 x 2 opaque image as a <c>.tga</c>.</summary>
    public static byte[] Image()
    {
        var image = new Formats.Imaging.BgraImage(2, 2);
        for (int i = 0; i < image.Pixels.Length; i++) image.Pixels[i] = (byte)(i % 4 == 3 ? 255 : 128);
        return Formats.Imaging.TgaWriter.Write(image, false);
    }

    private static void I32(Stream s, int v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteInt32LittleEndian(b, v); s.Write(b); }
    private static void I16(Stream s, short v) { Span<byte> b = stackalloc byte[2]; BinaryPrimitives.WriteInt16LittleEndian(b, v); s.Write(b); }
    private static void F32(Stream s, float v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteSingleLittleEndian(b, v); s.Write(b); }
}
