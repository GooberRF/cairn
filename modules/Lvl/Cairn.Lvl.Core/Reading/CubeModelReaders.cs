using System.Text;
using Cairn.Formats;
using Cairn.Formats.Obj;

namespace Cairn.Lvl.Reading;

/// <summary>
/// One mesh of a Cube-engine model file in one frame: its vertices as the file stores them (positions in the file's
/// own axes and units), its texture coordinates as the engines use them (origin at the image's top left, V down) and its
/// triangles as the engines build them.
/// </summary>
/// <param name="Name">The mesh name the configs' skin commands match ("" when the format has none).</param>
/// <param name="Positions">One position per vertex.</param>
/// <param name="Uvs">One texture coordinate per vertex.</param>
/// <param name="Indices">Three vertex indices per triangle.</param>
public sealed record CubeModelMesh(string Name, ImmutableArray<Vector3> Positions, ImmutableArray<Vector2> Uvs, ImmutableArray<int> Indices)
{
    public int TriangleCount => Indices.Length / 3;
}

/// <summary>A model file read in one frame.</summary>
/// <param name="Meshes">The meshes, in file order.</param>
/// <param name="Frames">The number of frames the file holds (1 for OBJ).</param>
/// <param name="Frame">The frame read (0 when the frame asked for is not in the file).</param>
public sealed record CubeModelFile(ImmutableArray<CubeModelMesh> Meshes, int Frames, int Frame);

/// <summary>
/// Quake 2 <c>.md2</c> models as the Cube engines load them: the triangles and texture coordinates come from the GL
/// command list (strips and fans, each corner a float pair and a vertex index), the positions from one frame
/// (<c>byte * scale + translate</c>). One mesh with no name.
/// </summary>
public static class Md2Reader
{
    /// <summary>The most frames, vertices and GL command words accepted (the engines' own caps).</summary>
    public const int MaxFrames = 1000, MaxVertices = 1 << 20, MaxCommands = 1 << 20;

    private const int HeaderSize = 68;

    /// <summary>Reads frame <paramref name="frame"/> (frame 0 when the file has no such frame).</summary>
    /// <param name="data">The file.</param>
    /// <param name="name">The file name, for messages.</param>
    /// <param name="frame">The frame to read.</param>
    /// <param name="snap">Cube 1's map model snap: each scaled coordinate is rounded to a multiple of this many model units before the translation is added (0: none).</param>
    /// <exception cref="AssetFormatException">Not an md2, or a count or offset that does not fit the file.</exception>
    public static CubeModelFile Read(byte[] data, string name, int frame = 0, int snap = 0)
    {
        ArgumentNullException.ThrowIfNull(data);
        var c = new BinaryCursor(data, name);
        c.Need(HeaderSize, "the md2 header");
        if (c.ReadInt32() != 0x32504449) throw new AssetFormatException($"'{name}' is not an md2 model (no IDP2 signature).");
        int version = c.ReadInt32();
        if (version != 8) throw new AssetFormatException($"'{name}' is md2 version {version}; the games read version 8.");
        c.Skip(8); // skin size
        int frameSize = c.ReadInt32();
        c.Skip(4); // skins
        int vertices = c.ReadInt32();
        c.Skip(8); // texture coordinates, triangles (the games use the GL commands)
        int commands = c.ReadInt32();
        int frames = c.ReadInt32();
        c.Skip(8); // skin, texture coordinate offsets
        c.Skip(4); // triangle offset
        int frameOffset = c.ReadInt32();
        int commandOffset = c.ReadInt32();
        if (frames <= 0 || frames > MaxFrames) throw c.Fail($"{frames} frames (1 to {MaxFrames} are read).");
        if (vertices < 0 || vertices > MaxVertices) throw c.Fail($"{vertices} vertices (0 to {MaxVertices} are read).");
        if (commands < 0 || commands > MaxCommands) throw c.Fail($"{commands} GL command words (0 to {MaxCommands} are read).");
        if (frameSize < 40 + 4L * vertices) throw c.Fail($"a frame of {frameSize} bytes cannot hold {vertices} vertices.");
        int f = frame >= 0 && frame < frames ? frame : 0;
        // an empty model (the games' invisible clip models): nothing to draw
        if (vertices == 0 || commands == 0) return new CubeModelFile([], frames, f);

        // positions of the frame
        c.Seek(frameOffset + (long)f * frameSize, "frame " + f);
        c.Need(40 + 4L * vertices, "frame " + f);
        var scale = c.ReadVector3("frame scale");
        var translate = c.ReadVector3("frame translation");
        c.Skip(16); // frame name
        var stored = new Vector3[vertices];
        for (int i = 0; i < vertices; i++)
        {
            var b = c.ReadBytes(4, "vertex");
            stored[i] = new Vector3(Snap(b[0] * scale.X, snap), Snap(b[1] * scale.Y, snap), Snap(b[2] * scale.Z, snap)) + translate;
        }
        if (!Finite(scale) || !Finite(translate)) throw c.Fail("the frame's scale or translation is not a number.");

        // GL commands: strips (count > 0) and fans (count < 0) of (s, t, vertex), ended by 0
        c.Seek(commandOffset, "the GL commands");
        c.EnsureCount(commands, 4, "the GL commands");
        var words = new int[commands];
        for (int i = 0; i < commands; i++) words[i] = c.ReadInt32();
        var positions = new List<Vector3>();
        var uvs = new List<Vector2>();
        var indices = new List<int>();
        var byKey = new Dictionary<(int S, int T, int V), int>();
        var strip = new List<int>();
        int p = 0;
        while (p < words.Length && words[p] != 0)
        {
            int count = words[p++];
            bool fan = count < 0;
            long n = Math.Abs((long)count);
            if (n * 3 > words.Length - p) throw c.Fail("a GL command runs past the command list.");
            strip.Clear();
            for (int i = 0; i < n; i++)
            {
                int s = words[p++], t = words[p++], v = words[p++];
                if ((uint)v >= (uint)vertices) throw c.Fail($"a GL command names vertex {v} of {vertices}.");
                if (!byKey.TryGetValue((s, t, v), out int index))
                {
                    index = positions.Count;
                    byKey[(s, t, v)] = index;
                    positions.Add(stored[v]);
                    uvs.Add(new Vector2(BitConverter.Int32BitsToSingle(s), BitConverter.Int32BitsToSingle(t)));
                }
                strip.Add(index);
            }
            for (int i = 0; i + 2 < strip.Count; i++)
            {
                if (fan) indices.AddRange([strip[0], strip[i + 1], strip[i + 2]]);
                else if ((i & 1) == 0) indices.AddRange([strip[i], strip[i + 1], strip[i + 2]]);
                else indices.AddRange([strip[i], strip[i + 2], strip[i + 1]]);
            }
        }
        if (uvs.Any(uv => !Finite(uv))) throw c.Fail("a texture coordinate is not a number.");
        return new CubeModelFile([new CubeModelMesh("", [.. positions], [.. uvs], [.. indices])], frames, f);
    }

    /// <summary>Cube 1's snap: the value plus half the step, truncated, with the step's low bits cleared.</summary>
    private static float Snap(float value, int step)
    {
        if (step <= 0 || !float.IsFinite(value) || Math.Abs(value) > int.MaxValue / 2) return value;
        return (int)(value + step * 0.5f) & ~(step - 1);
    }

    internal static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    internal static bool Finite(Vector2 v) => float.IsFinite(v.X) && float.IsFinite(v.Y);
}

/// <summary>
/// Quake 3 <c>.md3</c> models as the Cube engines load them: one mesh per surface, named by the surface, with the
/// positions of one frame in md3 units (the stored shorts / 64) and the stored texture coordinates and triangles.
/// </summary>
public static class Md3Reader
{
    /// <summary>The most frames and surfaces accepted.</summary>
    public const int MaxFrames = 1024, MaxMeshes = 1024;

    /// <summary>The most vertices of a surface (the engines index them with 16 bits).</summary>
    public const int MaxVertices = 0xFFFF;

    /// <summary>
    /// The most triangles read, over all surfaces together (surfaces may share one stored block, so the file's size
    /// does not bound them); four times the most a converted map model may have.
    /// </summary>
    public const int MaxTriangles = 1 << 20;

    /// <summary>The most vertices read, over all surfaces together.</summary>
    public const int MaxTotalVertices = 1 << 20;

    private const int HeaderSize = 108, MeshHeaderSize = 108;

    /// <summary>Reads frame <paramref name="frame"/> (frame 0 when the file has no such frame).</summary>
    /// <exception cref="AssetFormatException">Not an md3, or a count or offset that does not fit the file.</exception>
    public static CubeModelFile Read(byte[] data, string name, int frame = 0)
    {
        ArgumentNullException.ThrowIfNull(data);
        var c = new BinaryCursor(data, name);
        c.Need(HeaderSize, "the md3 header");
        if (c.ReadInt32() != 0x33504449) throw new AssetFormatException($"'{name}' is not an md3 model (no IDP3 signature).");
        int version = c.ReadInt32();
        if (version != 15) throw new AssetFormatException($"'{name}' is md3 version {version}; the games read version 15.");
        c.Skip(64 + 4); // name, flags
        int frames = c.ReadInt32();
        c.Skip(4); // tags
        int meshes = c.ReadInt32();
        c.Skip(4 + 4 + 4); // skins, frame and tag offsets
        int meshOffset = c.ReadInt32();
        if (frames <= 0 || frames > MaxFrames) throw c.Fail($"{frames} frames (1 to {MaxFrames} are read).");
        if (meshes < 0 || meshes > MaxMeshes) throw c.Fail($"{meshes} surfaces (0 to {MaxMeshes} are read).");
        int f = frame >= 0 && frame < frames ? frame : 0;

        var list = ImmutableArray.CreateBuilder<CubeModelMesh>(meshes);
        long offset = meshOffset;
        long totalTriangles = 0, totalVertices = 0;
        for (int m = 0; m < meshes; m++)
        {
            c.Seek(offset, $"surface {m}");
            c.Need(MeshHeaderSize, $"surface {m}'s header");
            c.Skip(4); // the surface signature (the games do not check it)
            string meshName = Name(c.ReadBytes(64));
            c.Skip(4 + 4 + 4); // flags, frames, shaders
            int vertices = c.ReadInt32();
            int triangles = c.ReadInt32();
            int triangleOffset = c.ReadInt32();
            c.Skip(4); // shaders
            int uvOffset = c.ReadInt32();
            int vertexOffset = c.ReadInt32();
            int size = c.ReadInt32();
            if (vertices < 0 || vertices > MaxVertices) throw c.Fail($"surface '{meshName}' has {vertices} vertices (0 to {MaxVertices} are read).");
            if (triangles < 0) throw c.Fail($"surface '{meshName}' has {triangles} triangles.");
            if (size <= 0) throw c.Fail($"surface '{meshName}' has a size of {size}.");
            if ((totalTriangles += triangles) > MaxTriangles) throw c.Fail($"its surfaces have more than {MaxTriangles} triangles together.");
            if ((totalVertices += vertices) > MaxTotalVertices) throw c.Fail($"its surfaces have more than {MaxTotalVertices} vertices together.");

            c.Seek(offset + triangleOffset, $"surface '{meshName}''s triangles");
            c.EnsureCount(triangles, 12, $"surface '{meshName}''s triangles");
            var indices = new int[triangles * 3];
            for (int i = 0; i < indices.Length; i++)
            {
                int v = c.ReadInt32();
                if ((uint)v >= (uint)vertices) throw c.Fail($"a triangle of surface '{meshName}' names vertex {v} of {vertices}.");
                indices[i] = v;
            }
            c.Seek(offset + uvOffset, $"surface '{meshName}''s texture coordinates");
            c.EnsureCount(vertices, 8, $"surface '{meshName}''s texture coordinates");
            var uvs = new Vector2[vertices];
            for (int i = 0; i < vertices; i++)
            {
                uvs[i] = c.ReadVector2();
                if (!Md2Reader.Finite(uvs[i])) throw c.Fail($"a texture coordinate of surface '{meshName}' is not a number.");
            }
            c.Seek(offset + vertexOffset + (long)f * vertices * 8, $"surface '{meshName}''s vertices");
            c.EnsureCount(vertices, 8, $"surface '{meshName}''s vertices of frame {f}");
            var positions = new Vector3[vertices];
            for (int i = 0; i < vertices; i++)
            {
                short x = c.ReadInt16(), y = c.ReadInt16(), z = c.ReadInt16();
                c.Skip(2); // normal
                positions[i] = new Vector3(x, y, z) / 64f;
            }
            list.Add(new CubeModelMesh(meshName, [.. positions], [.. uvs], [.. indices]));
            offset += size;
        }
        return new CubeModelFile(list.MoveToImmutable(), frames, f);
    }

    private static string Name(ReadOnlySpan<byte> field)
    {
        int nul = field.IndexOf((byte)0);
        return Encoding.Latin1.GetString(nul >= 0 ? field[..nul] : field);
    }
}

/// <summary>
/// Wavefront <c>.obj</c> models as the Cube engines load them (read with <see cref="ObjReader"/>): a new mesh at each
/// group (<c>g</c>) named by it, polygons as fans from their first corner with the order reversed (the engines'
/// triangles), texture coordinates as <c>(u, 1 - v)</c> and <c>(0, 0)</c> where a corner has none. Positions stay in the
/// file's axes.
/// </summary>
public static class CubeObjModelReader
{
    /// <summary>The most triangles accepted.</summary>
    public const int MaxTriangles = 1 << 22;

    /// <exception cref="AssetFormatException">Not a readable OBJ.</exception>
    public static CubeModelFile Read(byte[] data, string name)
    {
        var obj = ObjReader.Read(data, name);
        var meshes = ImmutableArray.CreateBuilder<CubeModelMesh>();
        string? current = null;
        List<Vector3> positions = [];
        List<Vector2> uvs = [];
        List<int> indices = [];
        Dictionary<(int, int), int> byKey = [];
        IReadOnlyList<string>? groups = null;
        int triangles = 0;

        void Flush()
        {
            if (current is not null) meshes.Add(new CubeModelMesh(current, [.. positions], [.. uvs], [.. indices]));
            positions = [];
            uvs = [];
            indices = [];
            byKey = [];
        }

        foreach (var o in obj.Objects)
        {
            foreach (var face in o.Faces)
            {
                // each g line starts a new mesh (the reader makes a new group list for each)
                if (current is null || !ReferenceEquals(face.Groups, groups))
                {
                    Flush();
                    current = string.Join(" ", face.Groups);
                    groups = face.Groups;
                }
                int first = -1, previous = -1;
                foreach (var corner in face.Corners)
                {
                    var key = (corner.Position, corner.HasTexCoord ? corner.TexCoord : -1);
                    if (!byKey.TryGetValue(key, out int index))
                    {
                        index = positions.Count;
                        byKey[key] = index;
                        positions.Add(obj.Positions[corner.Position]);
                        uvs.Add(corner.HasTexCoord ? new Vector2(obj.TexCoords[corner.TexCoord].X, 1 - obj.TexCoords[corner.TexCoord].Y) : Vector2.Zero);
                    }
                    if (first < 0) first = index;
                    else if (previous < 0) previous = index;
                    else
                    {
                        indices.AddRange([index, previous, first]);
                        previous = index;
                        if (++triangles > MaxTriangles) throw new AssetFormatException($"'{name}' has more than {MaxTriangles} triangles.");
                    }
                }
            }
        }
        Flush();
        return new CubeModelFile(meshes.ToImmutable(), 1, 0);
    }
}
