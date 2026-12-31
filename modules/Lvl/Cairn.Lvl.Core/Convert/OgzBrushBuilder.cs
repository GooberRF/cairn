using Cairn.Lvl.Model;

namespace Cairn.Lvl.Conversion;

/// <summary>What the brush builder made of an <c>.ogz</c> octree, before any brush is emitted (counts and pieces).</summary>
internal sealed class OgzBrushPlan
{
    /// <summary>An air box in world units, with the texture index each side must show (or <see cref="OgzBrushBuilder.NoSide"/>) and a fallback texture per side.</summary>
    public sealed class AirBox
    {
        public readonly int[] Lo = new int[3], Hi = new int[3];
        public readonly int[] Side = new int[6], Hint = new int[6];
    }

    /// <summary>A run of <see cref="Count"/> equal deformed leaves of edge <see cref="Size"/> from (X, Y, Z), extruded along <see cref="Axis"/> (-1 for a single leaf).</summary>
    public sealed class ConvexPiece
    {
        public int X, Y, Z, Size, Leaf, Axis = -1, Count = 1;
        /// <summary>The directions (bit per direction) whose faces the map never shows: textured invisible.</summary>
        public int Hidden;
        public readonly int[] Side = new int[6], Hint = new int[6];
        public int Origin(int d) => d == 0 ? X : d == 1 ? Y : Z;
    }

    public required int DetailLevel { get; init; }
    public required int WorldSize { get; init; }
    public int Leaves, Empty, Solid, Convex, Concave;
    public int AirCells, AirCellsAfterSplit, TextureSplits, MergeRounds, SkySides;
    /// <summary>Air boxes cut so that no side collects more than 16 corners in RED's build (<see cref="OgzBrushBuilder.LimitCorners"/>).</summary>
    public int CornerCuts;
    /// <summary>Faces of detail brushes the map never shows (against solid or another brush's face), textured invisible.</summary>
    public int HiddenFaces;
    public long AirVolume;
    public List<AirBox> Boxes { get; } = [];
    /// <summary>The convex pieces, written as closed detail brushes inside the air carved for them.</summary>
    public List<ConvexPiece> Pieces { get; } = [];
    /// <summary>Concave leaves per detail brush, each group in one 64-unit cell, at most 2,000 triangles.</summary>
    public List<List<int>> DetailGroups { get; } = [];
    public int DetailTriangles;
    /// <summary>
    /// The solid cubes with the alpha material, joined, each written as a closed detail brush inside the air carved for
    /// it. A side of <see cref="OgzBrushBuilder.Sky"/> or less is never shown.
    /// </summary>
    public List<AirBox> SeeThroughBoxes { get; } = [];
    /// <summary>The cubes with the alpha material (solid or deformed).</summary>
    public int SeeThroughCubes;

    public int BrushCount => Boxes.Count + Pieces.Count + DetailGroups.Count + SeeThroughBoxes.Count;
}

/// <summary>
/// Turns a Sauerbraten or Tesseract octree into brushes. The world is
/// solid and carved: every empty leaf, and the whole cell of every deformed leaf, is air; air cells merge into boxes
/// that keep one texture per side (a side takes the texture of the solid faces it meets that the game draws; the edge
/// of the world counts as solid sky); convex deformed leaves become closed detail brushes that fill part of their
/// carved cell, joined into runs along an axis where they are equal extrusions; the remaining (concave) leaves become
/// closed detail brushes, grouped per 64-unit cell. Brushes come in that order: air, then detail. RED's geometry build
/// (the boolean) so sees only axis-aligned boxes on exact lattice points: solid pieces in it left holes, where a sloped
/// plane cut the faces around it in single precision and where a piece's face lay flush on the carved wall. Air boxes
/// are cut where a side could collect more than 16 corners (<see cref="LimitCorners"/>). A detail brush's face the game
/// never draws (covered by the cube beside it) is textured invisible. A solid cube with the alpha material (glass) is
/// air to the carving, since the game draws the walls against it, and becomes a closed detail brush of its own, joined
/// with its like into boxes: Red Faction blends detail brushes only. Everything is sorted, so the output is the same
/// run to run.
/// </summary>
internal sealed class OgzBrushBuilder
{
    /// <summary>A side with no texture constraint.</summary>
    public const int NoSide = -1;

    /// <summary>Texture index 0 is the sky; the world's edge counts as sky.</summary>
    public const int Sky = 0;

    /// <summary>A see-through box's side that another see-through cube covers: invisible, and equal to no texture.</summary>
    public const int Covered = int.MaxValue;

    /// <summary>The game's default geometry texture, for sides that show nothing.</summary>
    public const int DefaultTexture = 1;

    /// <summary>Detail brushes group concave leaves per cell of this many units.</summary>
    public const int DetailCell = 64;

    /// <summary>The most triangles a detail brush gets.</summary>
    public const int DetailTriangles = 2000;

    // ClsSeeThrough: a solid cube with the alpha material
    private const byte ClsEmpty = 0, ClsSolid = 1, ClsConvex = 2, ClsConcave = 3, ClsSeeThrough = 4;
    private const ushort MatAlpha = OgzLeaf.AlphaMaterial;

    // faces: corner bits per corner (x, y, z), wound outward in the raw axes
    private static readonly (int X, int Y, int Z)[][] FaceCorners =
    [
        [(0, 1, 1), (0, 1, 0), (0, 0, 0), (0, 0, 1)],
        [(1, 1, 1), (1, 0, 1), (1, 0, 0), (1, 1, 0)],
        [(1, 0, 1), (0, 0, 1), (0, 0, 0), (1, 0, 0)],
        [(0, 1, 0), (0, 1, 1), (1, 1, 1), (1, 1, 0)],
        [(0, 0, 0), (0, 1, 0), (1, 1, 0), (1, 0, 0)],
        [(0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1)],
    ];
    private static readonly int[][] FaceEdgeBytes = [[4, 5, 8, 10], [6, 7, 9, 11], [8, 9, 0, 2], [10, 11, 1, 3], [0, 1, 4, 6], [2, 3, 5, 7]];
    private static readonly int[] AxisC = [2, 0, 1], AxisR = [1, 2, 0];
    private static readonly int[,] NoTouch = { { 3, 3, 3, 3, 3, 3, 3, 2, 3, 3, 3, 3, 3, 1, 3, 0 }, { 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 1, 3, 3, 2, 0 } };
    private static readonly byte[] SolidEdges = [0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80];

    private readonly int _worldSize, _worldScale;
    private readonly CancellationToken _ct;

    // the working tree: nodes 0..7 are the roots; a node holds the index of its first child (8 in a row) or ~leaf
    private int[] _child;
    private int _nodeCount;
    private int[] _lx, _ly, _lz;
    private byte[] _lscale;
    private byte[] _edges;
    private ushort[] _tex;
    private ushort[] _mat;
    private byte[] _cls;
    private sbyte[] _vis;
    // per leaf of a detail group: the directions (bit per direction) whose faces the game never draws
    private byte[] _hidden;
    private int _leafCount;
    private readonly Dictionary<EdgeKey, Shape> _shapes = [];

    private OgzBrushBuilder(OgzOctree tree, int detailLevel, CancellationToken ct)
    {
        _worldSize = tree.WorldSize;
        _worldScale = System.Numerics.BitOperations.Log2((uint)tree.WorldSize);
        _ct = ct;
        _child = new int[Math.Max(8, tree.NodeCount)];
        int n = Math.Max(1, tree.LeafCount);
        _lx = new int[n]; _ly = new int[n]; _lz = new int[n];
        _lscale = new byte[n];
        _edges = new byte[12 * n];
        _tex = new ushort[6 * n];
        _mat = new ushort[n];
        Copy(tree, detailLevel);
        _cls = new byte[_leafCount];
        _vis = new sbyte[6 * _leafCount];
        _hidden = new byte[_leafCount];
    }

    // ---------------------------------------------------------------- shapes of deformed leaves

    private readonly record struct EdgeKey(ulong Low, uint High)
    {
        public static EdgeKey Of(ReadOnlySpan<byte> e) => new(BitConverter.ToUInt64(e), BitConverter.ToUInt32(e[8..]));
    }

    /// <summary>A face polygon of a cube-like hexahedron, in lattice points, with the direction it belongs to.</summary>
    internal readonly record struct Poly(int Orient, CubeLatticePoint[] Points, bool Planar);

    /// <summary>A deformed leaf's shape in eighths of the leaf: faces after the game's split of non-planar ones, convexity, six times the volume, triangles, and whether it is an extrusion along each axis.</summary>
    private sealed class Shape
    {
        public required Poly[] Polys;
        public bool Convex;
        public long Volume6;
        public int Triangles;
        public required bool[] Extruded;
    }

    private Shape ShapeOf(int leaf) => ShapeOf(_edges.AsSpan(12 * leaf, 12));

    private Shape ShapeOf(ReadOnlySpan<byte> e)
    {
        var key = EdgeKey.Of(e);
        if (_shapes.TryGetValue(key, out var shape)) return shape;
        byte[] edges = e.ToArray();
        var polys = FacePolys(edges, (x, y, z) => Corner(edges, x, y, z));
        var (convex, volume6, triangles) = Analyse(polys, (x, y, z) => Corner(edges, x, y, z), default);
        shape = new Shape { Polys = polys, Convex = convex, Volume6 = volume6, Triangles = triangles, Extruded = [Extruded(edges, 0), Extruded(edges, 1), Extruded(edges, 2)] };
        _shapes[key] = shape;
        return shape;
    }

    private static CubeLatticePoint Corner(byte[] e, int x, int y, int z) => new(
        x != 0 ? e[2 * z + y] >> 4 : e[2 * z + y] & 15,
        y != 0 ? e[4 + 2 * x + z] >> 4 : e[4 + 2 * x + z] & 15,
        z != 0 ? e[8 + 2 * y + x] >> 4 : e[8 + 2 * y + x] & 15);

    private static bool FlatAxis(byte[] e, int o)
    {
        int d = (o >> 1) * 4;
        int v0 = (o & 1) != 0 ? e[d] >> 4 : e[d] & 15;
        for (int k = 1; k < 4; k++)
            if (((o & 1) != 0 ? e[d + k] >> 4 : e[d + k] & 15) != v0) return false;
        return true;
    }

    private static bool Extruded(byte[] e, int d)
    {
        for (int x = 0; x < 2; x++)
            for (int y = 0; y < 2; y++)
            {
                var p0 = Corner(e, d == 0 ? 0 : x, d == 1 ? 0 : d == 0 ? x : y, d == 2 ? 0 : y);
                var p1 = Corner(e, d == 0 ? 1 : x, d == 1 ? 1 : d == 0 ? x : y, d == 2 ? 1 : y);
                if (Get(p0, d) != 0 || Get(p1, d) != 8) return false;
                for (int k = 0; k < 3; k++)
                    if (k != d && Get(p0, k) != Get(p1, k)) return false;
            }
        return true;
    }

    private static long Get(CubeLatticePoint p, int axis) => axis == 0 ? p.X : axis == 1 ? p.Y : p.Z;
    private static CubeLatticePoint Sub(CubeLatticePoint a, CubeLatticePoint b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    private static CubeLatticePoint Cross(CubeLatticePoint a, CubeLatticePoint b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    private static Int128 Dot(CubeLatticePoint a, CubeLatticePoint b) => (Int128)a.X * b.X + (Int128)a.Y * b.Y + (Int128)a.Z * b.Z;
    private static bool IsZero(CubeLatticePoint a) => a.X == 0 && a.Y == 0 && a.Z == 0;

    private static CubeLatticePoint Newell(IReadOnlyList<CubeLatticePoint> poly)
    {
        long nx = 0, ny = 0, nz = 0;
        var o = poly[0];
        for (int i = 0; i < poly.Count; i++)
        {
            var a = Sub(poly[i], o);
            var b = Sub(poly[(i + 1) % poly.Count], o);
            nx += (a.Y - b.Y) * (a.Z + b.Z);
            ny += (a.Z - b.Z) * (a.X + b.X);
            nz += (a.X - b.X) * (a.Y + b.Y);
        }
        return new CubeLatticePoint(nx, ny, nz);
    }

    /// <summary>
    /// The faces of a cube-like hexahedron with corners <paramref name="corner"/>: repeated corners removed, faces with
    /// no area dropped, a planar face kept whole and a non-planar one split into two triangles on the game's diagonal
    /// (v0-v2, or v1-v3 where the face folds inward).
    /// </summary>
    internal static Poly[] FacePolys(byte[] edges, Func<int, int, int, CubeLatticePoint> corner)
    {
        var result = new List<Poly>(8);
        var v = new CubeLatticePoint[4];
        var poly = new List<CubeLatticePoint>(4);
        for (int o = 0; o < 6; o++)
        {
            for (int k = 0; k < 4; k++) v[k] = corner(FaceCorners[o][k].X, FaceCorners[o][k].Y, FaceCorners[o][k].Z);
            poly.Clear();
            foreach (var p in v)
                if (poly.Count == 0 || poly[^1] != p) poly.Add(p);
            while (poly.Count > 1 && poly[0] == poly[^1]) poly.RemoveAt(poly.Count - 1);
            if (poly.Count < 3) continue;
            var n = Newell(poly);
            if (IsZero(n)) continue;
            bool planar = true;
            foreach (var p in poly)
                if (Dot(n, Sub(p, poly[0])) != 0) { planar = false; break; }
            if (planar)
            {
                result.Add(new Poly(o, [.. poly], true));
                continue;
            }
            Int128 convexity = FlatAxis(edges, o) ? 0 : Dot(Sub(v[0], v[3]), Cross(Sub(v[1], v[0]), Sub(v[2], v[0])));
            int order = convexity < 0 ? 1 : 0;
            CubeLatticePoint[][] tris = [[v[order], v[order + 1], v[order + 2]], [v[order], v[order + 2], v[(order + 3) & 3]]];
            foreach (var t in tris)
                if (!IsZero(Cross(Sub(t[1], t[0]), Sub(t[2], t[0])))) result.Add(new Poly(o, t, false));
        }
        return [.. result];
    }

    /// <summary>Convex (positive volume, no corner outside any face plane, every face a convex polygon), six times the volume (summed about <paramref name="origin"/>), and the triangles of the faces.</summary>
    private static (bool Convex, long Volume6, int Triangles) Analyse(Poly[] polys, Func<int, int, int, CubeLatticePoint> corner, CubeLatticePoint origin)
    {
        Int128 vol6 = 0;
        int triangles = 0;
        foreach (var p in polys)
        {
            var a = Sub(p.Points[0], origin);
            for (int i = 1; i + 1 < p.Points.Length; i++)
            {
                vol6 += Dot(a, Cross(Sub(p.Points[i], origin), Sub(p.Points[i + 1], origin)));
                triangles++;
            }
        }
        bool convex = vol6 > 0;
        if (convex)
        {
            var pts = new CubeLatticePoint[8];
            for (int i = 0; i < 8; i++) pts[i] = corner(i & 1, (i >> 1) & 1, (i >> 2) & 1);
            foreach (var p in polys)
            {
                var n = Newell(p.Points);
                foreach (var q in p.Points)
                    if (Dot(n, Sub(q, p.Points[0])) != 0) return (false, (long)vol6, triangles);
                foreach (var q in pts)
                    if (Dot(n, Sub(q, p.Points[0])) > 0) return (false, (long)vol6, triangles);
                int k = p.Points.Length;
                if (k > 3)
                    for (int i = 0; i < k; i++)
                    {
                        var a = p.Points[i];
                        var b = p.Points[(i + 1) % k];
                        var c = p.Points[(i + 2) % k];
                        if (Dot(Cross(Sub(b, a), Sub(c, b)), n) < 0) return (false, (long)vol6, triangles);
                    }
            }
        }
        return (convex, (long)vol6, triangles);
    }

    // ---------------------------------------------------------------- the working tree

    private static (int X, int Y, int Z) Child(int i, int x, int y, int z, int size) =>
        (x + ((i & 1) != 0 ? size : 0), y + ((i & 2) != 0 ? size : 0), z + ((i & 4) != 0 ? size : 0));

    /// <summary>
    /// Copies the octree, collapsing nodes of at most <paramref name="detail"/> units into one leaf (solid when at least
    /// half solid, each side textured as <see cref="Collapse"/> says; else empty). Leaves are numbered in a fixed walk order
    /// (a stack, so the last child first), which fixes the order of detail brushes from run to run.
    /// </summary>
    private void Copy(OgzOctree tree, int detail)
    {
        var stack = new Stack<(int Src, int Dst, int X, int Y, int Z, int Size)>();
        int half = tree.WorldSize >> 1;
        _nodeCount = 8;
        for (int i = 0; i < 8; i++)
        {
            var (x, y, z) = Child(i, 0, 0, 0, half);
            stack.Push((i, i, x, y, z, half));
        }
        int popped = 0;
        while (stack.Count > 0)
        {
            if ((++popped & 0xFFFF) == 0) _ct.ThrowIfCancellationRequested();
            var (src, dst, x, y, z, size) = stack.Pop();
            int node = tree.Nodes[src];
            if (node < 0)
            {
                int from = ~node, leaf = NewLeaf(x, y, z, size);
                tree.EdgeBytes.AsSpan(12 * from, 12).CopyTo(_edges.AsSpan(12 * leaf, 12));
                tree.TextureIndices.AsSpan(6 * from, 6).CopyTo(_tex.AsSpan(6 * leaf, 6));
                _mat[leaf] = tree.Materials[from];
                _child[dst] = ~leaf;
            }
            else if (detail > 1 && size <= detail)
            {
                _child[dst] = ~Collapse(tree, src, x, y, z, size);
            }
            else
            {
                int first = _nodeCount;
                _nodeCount += 8;
                if (_nodeCount > _child.Length) Array.Resize(ref _child, Math.Max(_nodeCount, _child.Length * 2));
                _child[dst] = first;
                int h = size >> 1;
                for (int i = 0; i < 8; i++)
                {
                    var (cx, cy, cz) = Child(i, x, y, z, h);
                    stack.Push((node + i, first + i, cx, cy, cz, h));
                }
            }
        }
    }

    private int NewLeaf(int x, int y, int z, int size)
    {
        int leaf = _leafCount++;
        if (leaf == _lx.Length)
        {
            int n = _lx.Length * 2;
            Array.Resize(ref _lx, n); Array.Resize(ref _ly, n); Array.Resize(ref _lz, n);
            Array.Resize(ref _lscale, n); Array.Resize(ref _edges, 12 * n); Array.Resize(ref _tex, 6 * n); Array.Resize(ref _mat, n);
        }
        _lx[leaf] = x; _ly[leaf] = y; _lz[leaf] = z;
        _lscale[leaf] = (byte)System.Numerics.BitOperations.Log2((uint)size);
        return leaf;
    }

    /// <summary>
    /// Collapses the node <paramref name="src"/> (at x, y, z, size) into one leaf: solid when at least half its volume is
    /// solid, else empty. A solid leaf's side takes the texture its small cubes show on that side of it: of the faces
    /// lying on that side (the inner ones are never drawn), the visible ones (open across in the map) by area, else all
    /// of them by area, else (no small cube reaches that side) every face of that direction by area; equal areas go to
    /// the lower texture index. The leaf has the alpha material when more than half of what is solid has it, and takes
    /// its textures from the small cubes that are like it in that.
    /// </summary>
    private int Collapse(OgzOctree tree, int src, int x, int y, int z, int size)
    {
        // without and with the alpha material
        var solid6 = new Int128[2];
        // of those, per side: every face of the direction, the faces on the side, the visible faces on the side
        var weights = new Dictionary<ushort, long>[2, 3, 6];
        for (int a = 0; a < 2; a++)
            for (int k = 0; k < 3; k++)
                for (int o = 0; o < 6; o++) weights[a, k, o] = [];
        int[] origin = [x, y, z];
        var stack = new Stack<(int Node, int X, int Y, int Z, int Size)>();
        stack.Push((src, x, y, z, size));
        while (stack.Count > 0)
        {
            var (n, cx, cy, cz, s) = stack.Pop();
            int node = tree.Nodes[n];
            if (node >= 0)
            {
                for (int i = 0; i < 8; i++)
                {
                    var (ix, iy, iz) = Child(i, cx, cy, cz, s >> 1);
                    stack.Push((node + i, ix, iy, iz, s >> 1));
                }
                continue;
            }
            int leaf = ~node;
            var e = tree.EdgeBytes.AsSpan(12 * leaf, 12);
            if (e[0] == 0 && e[1] == 0 && e[2] == 0 && e[3] == 0) continue;
            long s3 = (long)s * s * s;
            bool solid = e.SequenceEqual(SolidEdges);
            int alpha = (tree.Materials[leaf] & MatAlpha) != 0 ? 1 : 0;
            if (solid) solid6[alpha] += (Int128)6 * 512 * s3;
            else solid6[alpha] += (Int128)ShapeOf(e).Volume6 * s3;
            int[] at = [cx, cy, cz];
            for (int o = 0; o < 6; o++)
            {
                ushort t = tree.TextureIndices[6 * leaf + o];
                long area = (long)s * s;
                Add(weights[alpha, 0, o], t, area);
                int dim = o >> 1;
                bool onSide = (o & 1) == 0 ? at[dim] == origin[dim] : at[dim] + s == origin[dim] + size;
                // a deformed cube's face counts when it lies flat on the side
                if (!onSide || !solid && !FlatOnSide(e, o)) continue;
                Add(weights[alpha, 1, o], t, area);
                if (OpenAcross(tree, cx, cy, cz, s, o, alpha == 0)) Add(weights[alpha, 2, o], t, area);
            }
        }
        int result = NewLeaf(x, y, z, size);
        _mat[result] = 0;
        var full6 = (Int128)6 * 512 * size * size * size;
        if (2 * (solid6[0] + solid6[1]) >= full6)
        {
            int a = solid6[1] > solid6[0] ? 1 : 0;
            if (a == 1) _mat[result] = MatAlpha;
            SolidEdges.CopyTo(_edges.AsSpan(12 * result, 12));
            for (int o = 0; o < 6; o++)
            {
                var pick = weights[a, 2, o].Count > 0 ? weights[a, 2, o] : weights[a, 1, o].Count > 0 ? weights[a, 1, o] : weights[a, 0, o];
                ushort best = DefaultTexture;
                long weight = -1;
                foreach (var (t, w) in pick)
                    if (w > weight || (w == weight && t < best)) (best, weight) = (t, w);
                _tex[6 * result + o] = best;
            }
        }
        else
        {
            _edges.AsSpan(12 * result, 12).Clear();
            _tex.AsSpan(6 * result, 6).Clear();
        }
        return result;
    }

    private static void Add(Dictionary<ushort, long> weights, ushort texture, long area) => weights[texture] = weights.GetValueOrDefault(texture) + area;

    /// <summary>Whether a deformed cube's face <paramref name="orient"/> lies flat on its cube's side (every edge along the axis ends there).</summary>
    private static bool FlatOnSide(ReadOnlySpan<byte> e, int orient)
    {
        uint f = BitConverter.ToUInt32(e[(4 * (orient >> 1))..]);
        return (orient & 1) != 0 ? (f & 0xF0F0F0F0u) == 0x80808080u : (f & 0x0F0F0F0Fu) == 0;
    }

    /// <summary>
    /// Whether the source map is open across side <paramref name="orient"/> of the cube at (x, y, z, size): some cube
    /// touching it there is not solid (outside the world counts as solid), or, with <paramref name="throughAlpha"/>, has
    /// the alpha material (an ordinary cube is seen through it, another see-through one is not drawn against it).
    /// </summary>
    private bool OpenAcross(OgzOctree tree, int x, int y, int z, int size, int orient, bool throughAlpha)
    {
        int[] p = [x, y, z];
        int dim = orient >> 1;
        p[dim] += (orient & 1) != 0 ? size : -size;
        if ((uint)p[0] >= (uint)_worldSize || (uint)p[1] >= (uint)_worldSize || (uint)p[2] >= (uint)_worldSize) return false;
        int s = _worldSize >> 1, slot = 0;
        while (true)
        {
            slot += ((p[0] & s) != 0 ? 1 : 0) | ((p[1] & s) != 0 ? 2 : 0) | ((p[2] & s) != 0 ? 4 : 0);
            int node = tree.Nodes[slot];
            if (node < 0) return IsOpen(tree, ~node, throughAlpha);
            if (s <= size) return OpenFacing(tree, node, orient ^ 1, throughAlpha);
            s >>= 1;
            slot = node;
        }
    }

    private static bool IsOpen(OgzOctree tree, int leaf, bool throughAlpha) =>
        !tree.EdgeBytes.AsSpan(12 * leaf, 12).SequenceEqual(SolidEdges) || throughAlpha && (tree.Materials[leaf] & MatAlpha) != 0;

    /// <summary>Whether a node's cubes on its side <paramref name="orient"/> leave anything open (see <see cref="OpenAcross"/>).</summary>
    private static bool OpenFacing(OgzOctree tree, int first, int orient, bool throughAlpha)
    {
        int dim = orient >> 1, coord = orient & 1;
        for (int i = 0; i < 8; i++)
        {
            if (((i >> dim) & 1) != coord) continue;
            int node = tree.Nodes[first + i];
            if (node < 0 ? IsOpen(tree, ~node, throughAlpha) : OpenFacing(tree, node, orient, throughAlpha)) return true;
        }
        return false;
    }

    private int Size(int leaf) => 1 << _lscale[leaf];

    private bool IsEmpty(int leaf) => _edges[12 * leaf] == 0 && _edges[12 * leaf + 1] == 0 && _edges[12 * leaf + 2] == 0 && _edges[12 * leaf + 3] == 0;

    private uint Faces(int leaf, int dim) => BitConverter.ToUInt32(_edges, 12 * leaf + 4 * dim);

    /// <summary>Whether a leaf has the alpha material (the game then blends its faces over what is behind them).</summary>
    private bool IsAlpha(int leaf) => (_mat[leaf] & MatAlpha) != 0;

    private bool IsSolidEdges(int leaf) => Faces(leaf, 0) == 0x80808080u && Faces(leaf, 1) == 0x80808080u && Faces(leaf, 2) == 0x80808080u;

    /// <summary>
    /// The cube at the point (the leaf there, or a node of exactly <paramref name="size"/> with children): its node, origin
    /// and size; node -1 outside the world.
    /// </summary>
    private (int Node, int X, int Y, int Z, int Size) Find(int x, int y, int z, int size)
    {
        if ((uint)x >= (uint)_worldSize || (uint)y >= (uint)_worldSize || (uint)z >= (uint)_worldSize) return (-1, x, y, z, size);
        int s = _worldSize >> 1, first = 0;
        while (true)
        {
            int node = first + (((x & s) != 0 ? 1 : 0) | ((y & s) != 0 ? 2 : 0) | ((z & s) != 0 ? 4 : 0));
            int c = _child[node];
            if (c < 0 || s <= size)
            {
                int mask = ~(s - 1);
                return (node, x & mask, y & mask, z & mask, s);
            }
            first = c;
            s >>= 1;
        }
    }

    // ---------------------------------------------------------------- which faces the game draws

    private CubeLatticePoint LeafCorner(int leaf, int x, int y, int z)
    {
        int e = 12 * leaf;
        return new(
            x != 0 ? _edges[e + 2 * z + y] >> 4 : _edges[e + 2 * z + y] & 15,
            y != 0 ? _edges[e + 4 + 2 * x + z] >> 4 : _edges[e + 4 + 2 * x + z] & 15,
            z != 0 ? _edges[e + 8 + 2 * y + x] >> 4 : _edges[e + 8 + 2 * y + x] & 15);
    }

    private bool TouchingFace(int leaf, int orient)
    {
        uint f = Faces(leaf, orient >> 1);
        return (orient & 1) != 0 ? (f & 0xF0F0F0F0u) == 0x80808080u : (f & 0x0F0F0F0Fu) == 0;
    }

    private bool NoTouchingFace(int leaf, int orient)
    {
        uint f = Faces(leaf, orient >> 1);
        return (orient & 1) != 0 ? (f & 0x80808080u) == 0 : unchecked((0x88888888u - f) & 0x08080808u) == 0;
    }

    private bool FullFace(int leaf, int orient)
    {
        var idx = FaceEdgeBytes[orient];
        int e = 12 * leaf;
        return _edges[e + idx[0]] == 0x80 && _edges[e + idx[1]] == 0x80 && _edges[e + idx[2]] == 0x80 && _edges[e + idx[3]] == 0x80;
    }

    /// <summary>The face's outline on its plane (2D, eighths of a unit), corners on the cube's side only, as the game compares faces.</summary>
    private List<(long X, long Y)> FaceVecs(int leaf, int orient, int px, int py, int pz, int size)
    {
        int dim = orient >> 1, cc = AxisC[dim], rr = AxisR[dim];
        long[] pos = [px, py, pz];
        var outline = new List<(long, long)>(4);
        (long, long)? prev = null;
        for (int i = 0; i < 4; i++)
        {
            int k = (orient & 1) != 0 ? i : 3 - i;
            var b = FaceCorners[orient][k];
            var v = LeafCorner(leaf, b.X, b.Y, b.Z);
            if (Get(v, dim) != (orient & 1) * 8) continue;
            var f = (Get(v, cc) * size + (pos[cc] << 3), Get(v, rr) * size + (pos[rr] << 3));
            if (prev != f)
            {
                prev = f;
                outline.Add(f);
            }
        }
        if (outline.Count > 0 && outline[0] == prev) outline.RemoveAt(outline.Count - 1);
        return outline;
    }

    private static long Cross2((long X, long Y) a, (long X, long Y) b) => a.X * b.Y - a.Y * b.X;

    private static bool InsideFace(List<(long X, long Y)> p, List<(long X, long Y)> o)
    {
        if (o.Count == 0) return false;
        int bounds = 0;
        var prev = o[^1];
        foreach (var cur in o)
        {
            var d = (cur.X - prev.X, cur.Y - prev.Y);
            long off = Cross2(d, prev);
            foreach (var q in p)
                if (Cross2(d, q) > off) return false;
            bounds++;
            prev = cur;
        }
        return bounds >= 3;
    }

    private static long TDiv(long a, long b) => a / b; // C# truncates toward zero, as C does

    private static (long, long)? ClipY((long X, long Y) o, (long X, long Y) d, long cx, long cy, long size)
    {
        if (d.X >= 0)
        {
            if (cx <= o.X || cx >= o.X + d.X) return null;
        }
        else if (cx <= o.X + d.X || cx >= o.X) return null;
        long t = (o.Y - cy) + TDiv((cx - o.X) * d.Y, d.X);
        if (t <= 0 || t >= size) return null;
        return (cx, cy + t);
    }

    private static (long, long)? ClipX((long X, long Y) o, (long X, long Y) d, long cx, long cy, long size)
    {
        if (d.Y >= 0)
        {
            if (cy <= o.Y || cy >= o.Y + d.Y) return null;
        }
        else if (cy <= o.Y + d.Y || cy >= o.Y) return null;
        long t = (o.X - cx) + TDiv((cy - o.Y) * d.X, d.Y);
        if (t <= 0 || t >= size) return null;
        return (cx + t, cy);
    }

    private static List<(long X, long Y)> ClipFaceVecs(List<(long X, long Y)> o, long cx, long cy, long size)
    {
        cx <<= 3; cy <<= 3; size <<= 3;
        var r = new List<(long X, long Y)>();
        if (o.Count == 0) return r;
        var prev = o[^1];
        foreach (var cur in o)
        {
            var d = (cur.X - prev.X, cur.Y - prev.Y);
            if (cx <= prev.X && prev.X <= cx + size && cy <= prev.Y && prev.Y <= cy + size
                && ((prev.X != cx && prev.X != cx + size) || (prev.Y != cy && prev.Y != cy + size)))
                r.Add(prev);
            if (ClipX(prev, d, cx, cy, size) is { } a) r.Add(a);
            if (ClipX(prev, d, cx, cy + size, size) is { } b) r.Add(b);
            if (ClipY(prev, d, cx, cy, size) is { } c) r.Add(c);
            if (ClipY(prev, d, cx + size, cy, size) is { } e) r.Add(e);
            prev = cur;
        }
        foreach (var corner in new (long, long)[] { (cx, cy), (cx + size, cy), (cx + size, cy + size), (cx, cy + size) })
            if (InsideFace([corner], o)) r.Add(corner);
        return r;
    }

    /// <summary>True when the cube <paramref name="node"/> (at x, y, z, size) covers the outline <paramref name="vf"/> with its face <paramref name="orient"/>.</summary>
    private bool OccludesFace(int node, int orient, int x, int y, int z, int size, bool alphaMatters, List<(long X, long Y)> vf)
    {
        int dim = orient >> 1;
        int c = _child[node];
        if (c < 0)
        {
            int leaf = ~c;
            int[] p = [x, y, z];
            if (_mat[leaf] != 0 && alphaMatters && (_mat[leaf] & MatAlpha) == MatAlpha)
                return ClipFaceVecs(vf, p[AxisC[dim]], p[AxisR[dim]], size).Count < 3;
            if (IsSolidEdges(leaf)) return true;
            if (TouchingFace(leaf, orient) && FullFace(leaf, orient)) return true;
            var cf = ClipFaceVecs(vf, p[AxisC[dim]], p[AxisR[dim]], size);
            if (cf.Count < 3) return true;
            if (IsEmpty(leaf) || NoTouchingFace(leaf, orient)) return false;
            var of = FaceVecs(leaf, orient, x, y, z, size);
            return of.Count >= 3 && InsideFace(cf, of);
        }
        int h = size >> 1, coord = orient & 1;
        for (int i = 0; i < 8; i++)
        {
            if (((i >> dim) & 1) != coord) continue;
            var (cx, cy, cz) = Child(i, x, y, z, h);
            if (!OccludesFace(c + i, orient, cx, cy, cz, h, alphaMatters, vf)) return false;
        }
        return true;
    }

    /// <summary>
    /// True when the game draws face <paramref name="orient"/> of a non-empty leaf (its visibility test against the
    /// neighbour across it; outside the world counts as solid, so nothing on the world's edge is drawn or carved).
    /// </summary>
    private bool Visible(int leaf, int orient)
    {
        int slot = 6 * leaf + orient;
        if (_vis[slot] != 0) return _vis[slot] > 0;
        bool visible = ComputeVisible(leaf, orient);
        _vis[slot] = (sbyte)(visible ? 1 : -1);
        return visible;
    }

    private bool ComputeVisible(int leaf, int orient)
    {
        int vis = 3, touching = 0xF;
        var b = FaceCorners[orient];
        var v0 = LeafCorner(leaf, b[0].X, b[0].Y, b[0].Z);
        var v1 = LeafCorner(leaf, b[1].X, b[1].Y, b[1].Z);
        var v2 = LeafCorner(leaf, b[2].X, b[2].Y, b[2].Z);
        var v3 = LeafCorner(leaf, b[3].X, b[3].Y, b[3].Z);
        var e1 = Sub(v1, v0);
        var e2 = Sub(v2, v0);
        var n = Cross(e1, e2);
        var e3 = Sub(v0, v3);
        Int128 convex = Dot(e3, n);
        if (convex == 0)
        {
            if (IsZero(Cross(e3, e2)) || v1 == v3)
            {
                if (IsZero(n)) return false;
                vis = 1;
                touching = 0xF & ~(1 << 3);
            }
            else if (IsZero(n))
            {
                vis = 2;
                touching = 0xF & ~(1 << 1);
            }
        }
        int dim = orient >> 1, coord = orient & 1;
        CubeLatticePoint[] v = [v0, v1, v2, v3];
        for (int k = 0; k < 4; k++)
            if (Get(v[k], dim) != coord * 8) touching &= ~(1 << k);
        int order = convex < 0 ? 1 : 0;
        int notouch = NoTouch[order, touching];
        if ((vis & notouch) == vis) return true;

        int size = Size(leaf);
        int[] n3 = [_lx[leaf], _ly[leaf], _lz[leaf]];
        n3[dim] += coord != 0 ? size : -size;
        var (node, nx, ny, nz, nsize) = Find(n3[0], n3[1], n3[2], size);
        if (node < 0) return (vis & notouch) != 0; // outside: solid
        bool alphaMatters = (_mat[leaf] & MatAlpha) != MatAlpha;
        int opp = orient ^ 1;
        int nc = _child[node];
        var cf = FaceVecs(leaf, orient, _lx[leaf], _ly[leaf], _lz[leaf], size);
        if (nc < 0)
        {
            int o = ~nc;
            if (_mat[o] != 0 && alphaMatters && (_mat[o] & MatAlpha) == MatAlpha) return true;
            if (IsEmpty(o) || NoTouchingFace(o, opp)) return true;
            if (IsSolidEdges(o) || (TouchingFace(o, opp) && FullFace(o, opp))) return (vis & notouch) != 0;
            var of = FaceVecs(o, opp, nx, ny, nz, nsize);
            if (of.Count < 3) return true;
            if (InsideFace(cf, of)) return (vis & notouch) != 0;
            return true;
        }
        if (OccludesFace(node, opp, nx, ny, nz, nsize, alphaMatters, cf)) return (vis & notouch) != 0;
        return true;
    }

    // ---------------------------------------------------------------- the plan

    /// <summary>Plans the brushes of a map at a detail level (1, 2, 4, 8 or 16).</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static (OgzBrushBuilder Builder, OgzBrushPlan Plan) Plan(OgzOctree tree, int detailLevel, CancellationToken ct)
    {
        var b = new OgzBrushBuilder(tree, detailLevel, ct);
        return (b, b.MakePlan(detailLevel));
    }

    private OgzBrushPlan MakePlan(int detailLevel)
    {
        var plan = new OgzBrushPlan { DetailLevel = detailLevel, WorldSize = _worldSize, Leaves = _leafCount };
        for (int leaf = 0; leaf < _leafCount; leaf++)
        {
            if ((leaf & 0xFFFF) == 0) _ct.ThrowIfCancellationRequested();
            byte cls = IsEmpty(leaf) ? ClsEmpty : IsSolidEdges(leaf) ? IsAlpha(leaf) ? ClsSeeThrough : ClsSolid : ShapeOf(leaf).Convex ? ClsConvex : ClsConcave;
            _cls[leaf] = cls;
            if (cls != ClsEmpty && IsAlpha(leaf)) plan.SeeThroughCubes++;
            switch (cls)
            {
                case ClsEmpty: plan.Empty++; break;
                case ClsSolid or ClsSeeThrough: plan.Solid++; break;
                case ClsConvex: plan.Convex++; break;
                default: plan.Concave++; break;
            }
        }
        AirBoxes(plan);
        ConvexPieces(plan);
        DetailGroups(plan);
        SeeThroughBoxes(plan);
        HiddenFaces(plan);
        // the detail brushes' corners also land in the air boxes' edges in RED's t-joint pass
        var detailCorners = new HashSet<CubeLatticePoint>();
        foreach (var p in plan.Pieces)
            foreach (var poly in PiecePolys(p))
                detailCorners.UnionWith(poly.Points);
        foreach (var group in plan.DetailGroups)
            foreach (int leaf in group)
            {
                int s = Size(leaf);
                foreach (var poly in ShapeOf(leaf).Polys)
                    foreach (var q in poly.Points)
                        detailCorners.Add(new CubeLatticePoint(8L * _lx[leaf] + q.X * s, 8L * _ly[leaf] + q.Y * s, 8L * _lz[leaf] + q.Z * s));
            }
        foreach (var box in plan.SeeThroughBoxes)
            for (int o = 0; o < 6; o++) detailCorners.UnionWith(BoxCorners(box, o));
        plan.CornerCuts = LimitCorners(plan.Boxes, detailCorners, _worldSize, _ct);
        return plan;
    }

    /// <summary>The most corners a face keeps in RED's build before RED splits it.</summary>
    private const int MaxFaceCorners = 16;

    /// <summary>
    /// Corners kept free for the ones RED adds that the count cannot foresee: it cuts a side along the planes of the
    /// boxes touching it across the whole side, so planes of boxes near an edge can end in it too (river_keep).
    /// </summary>
    private const int CornerMargin = 4;

    /// <summary>
    /// Marks the faces of detail brushes the game never draws: a face of a deformed leaf that its visibility test against
    /// the cube beside it hides (that cube is solid, or its face covers this one, or the cubes there cover it together).
    /// Such a face is never seen in Red Faction either: what covers it is solid world (a solid cube, outside the world)
    /// or another detail brush's face. A run's face along the run is hidden only
    /// where every leaf's face is. The face stays (the brush stays closed); it is textured invisible.
    /// </summary>
    private void HiddenFaces(OgzBrushPlan plan)
    {
        foreach (var p in plan.Pieces)
        {
            _ct.ThrowIfCancellationRequested();
            for (int o = 0; o < 6; o++)
            {
                bool hidden = true;
                if (p.Axis >= 0 && o >> 1 == p.Axis)
                    hidden = !Visible(RunLeaf(p, (o & 1) != 0 ? p.Count - 1 : 0), o);
                else
                    for (int k = 0; k < p.Count && hidden; k++) hidden = !Visible(RunLeaf(p, k), o);
                if (hidden) p.Hidden |= 1 << o;
            }
            foreach (var poly in PiecePolys(p))
                if ((p.Hidden >> poly.Orient & 1) != 0) plan.HiddenFaces++;
        }
        foreach (var group in plan.DetailGroups)
            foreach (int leaf in group)
            {
                for (int o = 0; o < 6; o++)
                    if (!Visible(leaf, o)) _hidden[leaf] |= (byte)(1 << o);
                foreach (var poly in ShapeOf(leaf).Polys)
                    if ((_hidden[leaf] >> poly.Orient & 1) != 0) plan.HiddenFaces += ConvexParts(poly.Points).Count();
            }
        plan.HiddenFaces += plan.SeeThroughBoxes.Sum(b => b.Side.Count(IsHiddenSide));
    }

    /// <summary>The leaf at position <paramref name="k"/> of a convex piece's run.</summary>
    private int RunLeaf(OgzBrushPlan.ConvexPiece p, int k)
    {
        if (k == 0) return p.Leaf;
        int[] at = [p.X, p.Y, p.Z];
        at[p.Axis] += k * p.Size;
        int c = _child[Find(at[0], at[1], at[2], p.Size).Node];
        return ~c;
    }

    /// <summary>
    /// Cuts air boxes until no side can collect more than <see cref="MaxFaceCorners"/> corners in RED's build. RED's
    /// t-joint pass puts a corner into a face's edge wherever another brush's side meets that edge, then splits every face
    /// of more than 16 corners; where most of the corners run along one edge, that split can leave a piece of no area and
    /// an open edge (a hole). A side's corners are counted as its four plus every distinct point inside one of its edges
    /// where the side of a box on that edge meets it, or where a detail brush has a corner (<paramref name="detailCorners"/>,
    /// lattice points), and a side may count <see cref="CornerMargin"/> fewer than the limit. A box is cut at a whole
    /// unit near the middle of the points of its busiest edge; rounds repeat
    /// until nothing is cut. The cut sides meet each other (air against air), so the carved space does not change.
    /// Returns the number of cuts.
    /// </summary>
    internal static int LimitCorners(List<OgzBrushPlan.AirBox> boxes, IReadOnlyCollection<CubeLatticePoint> detailCorners, int worldSize, CancellationToken ct)
    {
        int cuts = 0;
        long cell = 8L * Math.Max(8, worldSize / 128);
        // the detail corners on each axis line: (direction, the two other coordinates) -> sorted coordinates along it
        var lines = new Dictionary<(int, long, long), List<long>>();
        foreach (var q in detailCorners)
            for (int d = 0; d < 3; d++)
            {
                var key = d == 0 ? (0, q.Y, q.Z) : d == 1 ? (1, q.X, q.Z) : (2, q.X, q.Y);
                if (!lines.TryGetValue(key, out var list)) lines[key] = list = [];
                list.Add(Get(q, d));
            }
        foreach (var list in lines.Values) list.Sort();
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            int n = boxes.Count;
            var lo = new long[n][];
            var hi = new long[n][];
            for (int i = 0; i < n; i++)
            {
                var b = boxes[i];
                lo[i] = [8L * b.Lo[0], 8L * b.Lo[1], 8L * b.Lo[2]];
                hi[i] = [8L * b.Hi[0], 8L * b.Hi[1], 8L * b.Hi[2]];
            }

            // every brush in the grid cells along its surface: two brushes that touch share a surface cell
            var grid = new Dictionary<(long, long, long), List<int>>();
            void Surface(int i, Action<(long, long, long)> visit)
            {
                long[] a = [Math.DivRem(lo[i][0], cell).Quotient, Math.DivRem(lo[i][1], cell).Quotient, Math.DivRem(lo[i][2], cell).Quotient];
                long[] z = [hi[i][0] / cell, hi[i][1] / cell, hi[i][2] / cell];
                for (long x = a[0]; x <= z[0]; x++)
                    for (long y = a[1]; y <= z[1]; y++)
                    {
                        bool edgeXy = x == a[0] || x == z[0] || y == a[1] || y == z[1];
                        if (edgeXy)
                            for (long w = a[2]; w <= z[2]; w++) visit((x, y, w));
                        else
                        {
                            visit((x, y, a[2]));
                            if (z[2] != a[2]) visit((x, y, z[2]));
                        }
                    }
            }
            for (int i = 0; i < lo.Length; i++)
                Surface(i, c =>
                {
                    if (!grid.TryGetValue(c, out var list)) grid[c] = list = [];
                    list.Add(i);
                });

            // the boxes touching each box (closed)
            var nearOf = new List<int>[n];
            var seen = new HashSet<int>();
            for (int i = 0; i < n; i++)
            {
                if ((i & 0x3FF) == 0) ct.ThrowIfCancellationRequested();
                seen.Clear();
                Surface(i, c =>
                {
                    foreach (int j in grid[c])
                        if (j != i && lo[j][0] <= hi[i][0] && hi[j][0] >= lo[i][0] && lo[j][1] <= hi[i][1] && hi[j][1] >= lo[i][1] && lo[j][2] <= hi[i][2] && hi[j][2] >= lo[i][2])
                            seen.Add(j);
                });
                nearOf[i] = [.. seen];
            }

            var cutsThisRound = new List<(int Box, int Axis, long At)>();
            var points = new HashSet<long>();
            const long step = 8; // a box is cut at a whole unit
            for (int i = 0; i < n; i++)
            {
                if ((i & 0x3FF) == 0) ct.ThrowIfCancellationRequested();
                int bestAxis = -1, bestCount = 0;
                long bestMid = 0;
                bool over = false;
                for (int o = 0; o < 6 && !over; o++)
                {
                    int nAxis = o >> 1;
                    long at = (o & 1) != 0 ? hi[i][nAxis] : lo[i][nAxis];
                    int corners = 4;
                    for (int d = 0; d < 3; d++)
                    {
                        if (d == nAxis) continue;
                        int e = 3 - nAxis - d;
                        foreach (long eAt in new[] { lo[i][e], hi[i][e] })
                        {
                            points.Clear();
                            void Add(long q, int k)
                            {
                                // inside this edge, and on the part of box k's side that reaches it
                                if (q > lo[i][d] && q < hi[i][d] && q >= lo[k][d] && q <= hi[k][d]) points.Add(q);
                            }
                            // every box with a side on this edge
                            foreach (int k in nearOf[i])
                            {
                                if (lo[k][nAxis] > at || hi[k][nAxis] < at || lo[k][e] > eAt || hi[k][e] < eAt) continue;
                                Add(lo[k][d], k);
                                Add(hi[k][d], k);
                            }
                            long a1 = d == 0 ? 1 : 0, a2 = d == 2 ? 1 : 2;
                            var key = (d, a1 == nAxis ? at : eAt, a2 == nAxis ? at : eAt);
                            if (lines.TryGetValue(key, out var onLine))
                            {
                                int k = onLine.BinarySearch(lo[i][d] + 1);
                                for (k = k < 0 ? ~k : k; k < onLine.Count && onLine[k] < hi[i][d]; k++) points.Add(onLine[k]);
                            }
                            corners += points.Count;
                            if (points.Count > bestCount && hi[i][d] - lo[i][d] >= 2 * step)
                            {
                                // a step strictly inside the box near the middle of the points
                                var sorted = points.Order().ToList();
                                long mid = (long)Math.Round(sorted[sorted.Count / 2] / (double)step) * step;
                                mid = Math.Clamp(mid, lo[i][d] + step, hi[i][d] - step);
                                (bestAxis, bestCount, bestMid) = (d, points.Count, mid);
                            }
                        }
                    }
                    over = corners > MaxFaceCorners - CornerMargin;
                }
                if (over && bestAxis >= 0) cutsThisRound.Add((i, bestAxis, bestMid));
            }
            if (cutsThisRound.Count == 0) return cuts;
            foreach (var (i, d, at) in cutsThisRound)
            {
                var a = boxes[i];
                var b = new OgzBrushPlan.AirBox();
                Array.Copy(a.Lo, b.Lo, 3);
                Array.Copy(a.Hi, b.Hi, 3);
                Array.Copy(a.Side, b.Side, 6);
                Array.Copy(a.Hint, b.Hint, 6);
                a.Hi[d] = (int)(at / step);
                b.Lo[d] = (int)(at / step);
                // the new sides face each other inside the carved space: never drawn
                (a.Side[2 * d + 1], a.Hint[2 * d + 1]) = (NoSide, NoSide);
                (b.Side[2 * d], b.Hint[2 * d]) = (NoSide, NoSide);
                boxes.Add(b);
            }
            cuts += cutsThisRound.Count;
        }
    }

    /// <summary>The leaves across face <paramref name="o"/> of a region (the leaf there, or every leaf touching it when that cube is subdivided); null outside the world.</summary>
    private List<(int Leaf, int X, int Y, int Z, int Size)>? Across(int x, int y, int z, int size, int o)
    {
        int dim = o >> 1;
        int[] n = [x, y, z];
        n[dim] += (o & 1) != 0 ? size : -size;
        if (n[dim] < 0 || n[dim] >= _worldSize) return null;
        var (node, nx, ny, nz, s) = Find(n[0], n[1], n[2], size);
        var result = new List<(int, int, int, int, int)>();
        int want = (o & 1) != 0 ? 0 : 1;
        var stack = new Stack<(int Node, int X, int Y, int Z, int Size)>();
        stack.Push((node, nx, ny, nz, s));
        while (stack.Count > 0)
        {
            var (c, cx, cy, cz, cs) = stack.Pop();
            int child = _child[c];
            if (child < 0)
            {
                result.Add((~child, cx, cy, cz, cs));
                continue;
            }
            int h = cs >> 1;
            for (int i = 0; i < 8; i++)
            {
                if (((i >> dim) & 1) != want) continue;
                var (ax, ay, az) = Child(i, cx, cy, cz, h);
                stack.Push((child + i, ax, ay, az, h));
            }
        }
        return result;
    }

    /// <summary>
    /// The texture constraint of a side of an air region: the distinct textures of the drawn solid faces across it
    /// (sky outside the world), as a count and the first, and a fallback texture (a solid face across it, drawn or not).
    /// </summary>
    private (int Count, int Value, int Hint) SideSet(int x, int y, int z, int size, int o)
    {
        var across = Across(x, y, z, size, o);
        if (across is null) return (1, Sky, Sky);
        int count = 0, value = NoSide, hint = NoSide, opp = o ^ 1;
        foreach (var (leaf, lx, ly, lz, ls) in across)
        {
            if (_cls[leaf] != ClsSolid) continue;
            int t = _tex[6 * leaf + opp];
            if (hint < 0) hint = t;
            if (!Visible(leaf, opp)) continue;
            if (count == 0)
            {
                value = t;
                count = 1;
            }
            else if (t != value) count = 2;
        }
        if (value >= 0) hint = value;
        return (count, value, hint);
    }

    private void AirBoxes(OgzBrushPlan plan)
    {
        var stack = new Stack<(int X, int Y, int Z, int Size)>();
        for (int leaf = 0; leaf < _leafCount; leaf++)
        {
            if (_cls[leaf] == ClsSolid) continue;
            int s = Size(leaf);
            stack.Push((_lx[leaf], _ly[leaf], _lz[leaf], s));
            plan.AirCells++;
            plan.AirVolume += (long)s * s * s;
        }
        int done = 0;
        while (stack.Count > 0)
        {
            if ((++done & 0x3FFF) == 0) _ct.ThrowIfCancellationRequested();
            var (x, y, z, s) = stack.Pop();
            var box = new OgzBrushPlan.AirBox();
            bool bad = false;
            for (int o = 0; o < 6 && !bad; o++)
            {
                var (count, value, hint) = SideSet(x, y, z, s, o);
                if (count > 1) bad = true;
                box.Side[o] = count == 1 ? value : NoSide;
                box.Hint[o] = hint;
            }
            if (bad && s > 1)
            {
                // a side meets two textures: split the cell until each side has one
                plan.TextureSplits++;
                int h = s >> 1;
                for (int i = 0; i < 8; i++)
                {
                    var (cx, cy, cz) = Child(i, x, y, z, h);
                    stack.Push((cx, cy, cz, h));
                }
                continue;
            }
            if (bad)
            {
                Array.Fill(box.Side, NoSide);
                Array.Fill(box.Hint, NoSide);
            }
            (box.Lo[0], box.Lo[1], box.Lo[2]) = (x, y, z);
            (box.Hi[0], box.Hi[1], box.Hi[2]) = (x + s, y + s, z + s);
            plan.Boxes.Add(box);
        }
        plan.AirCellsAfterSplit = plan.Boxes.Count;
        plan.MergeRounds = MergeBoxes(plan.Boxes, _ct);
        plan.SkySides = plan.Boxes.Sum(q => q.Side.Count(t => t == Sky));
    }

    /// <summary>
    /// Joins boxes that share a whole face when each of the four side planes they extend keeps at most one texture;
    /// sweeps X, Y, Z in sorted order until nothing joins. Returns the number of rounds.
    /// </summary>
    internal static int MergeBoxes(List<OgzBrushPlan.AirBox> boxes, CancellationToken ct)
    {
        int rounds = 0;
        var lateral = new int[4];
        while (true)
        {
            bool changed = false;
            for (int d = 0; d < 3; d++)
            {
                ct.ThrowIfCancellationRequested();
                int a = d == 0 ? 1 : 0, b = d == 2 ? 1 : 2;
                int li = 0;
                for (int o = 0; o < 6; o++)
                    if (o >> 1 != d) lateral[li++] = o;
                boxes.Sort((p, q) =>
                {
                    int c = p.Lo[a].CompareTo(q.Lo[a]);
                    if (c == 0) c = p.Hi[a].CompareTo(q.Hi[a]);
                    if (c == 0) c = p.Lo[b].CompareTo(q.Lo[b]);
                    if (c == 0) c = p.Hi[b].CompareTo(q.Hi[b]);
                    if (c == 0) c = p.Lo[d].CompareTo(q.Lo[d]);
                    return c;
                });
                var kept = new List<OgzBrushPlan.AirBox>(boxes.Count);
                OgzBrushPlan.AirBox? prev = null;
                foreach (var q in boxes)
                {
                    if (prev is not null && prev.Hi[d] == q.Lo[d] && prev.Lo[a] == q.Lo[a] && prev.Hi[a] == q.Hi[a] && prev.Lo[b] == q.Lo[b] && prev.Hi[b] == q.Hi[b])
                    {
                        bool ok = true;
                        foreach (int o in lateral)
                            if (prev.Side[o] >= 0 && q.Side[o] >= 0 && prev.Side[o] != q.Side[o]) { ok = false; break; }
                        if (ok)
                        {
                            prev.Hi[d] = q.Hi[d];
                            prev.Side[2 * d + 1] = q.Side[2 * d + 1];
                            prev.Hint[2 * d + 1] = q.Hint[2 * d + 1];
                            foreach (int o in lateral)
                            {
                                if (prev.Side[o] < 0) prev.Side[o] = q.Side[o];
                                if (prev.Hint[o] < 0) prev.Hint[o] = q.Hint[o];
                            }
                            changed = true;
                            continue;
                        }
                    }
                    kept.Add(q);
                    prev = q;
                }
                boxes.Clear();
                boxes.AddRange(kept);
            }
            rounds++;
            if (!changed) return rounds;
        }
    }

    /// <summary>The constraint of a convex leaf's own face: its texture when the game draws it.</summary>
    private int OwnSide(int leaf, int o)
    {
        int s = Size(leaf), dim = o >> 1;
        int c = dim == 0 ? _lx[leaf] : dim == 1 ? _ly[leaf] : _lz[leaf];
        c += (o & 1) != 0 ? s : -s;
        if (c < 0 || c >= _worldSize) return NoSide;
        return Visible(leaf, o) ? _tex[6 * leaf + o] : NoSide;
    }

    private void ConvexPieces(OgzBrushPlan plan)
    {
        var pieces = new List<OgzBrushPlan.ConvexPiece>();
        for (int leaf = 0; leaf < _leafCount; leaf++)
        {
            if (_cls[leaf] != ClsConvex) continue;
            if ((pieces.Count & 0x3FFF) == 0) _ct.ThrowIfCancellationRequested();
            var p = new OgzBrushPlan.ConvexPiece { X = _lx[leaf], Y = _ly[leaf], Z = _lz[leaf], Size = Size(leaf), Leaf = leaf };
            for (int o = 0; o < 6; o++)
            {
                p.Side[o] = OwnSide(leaf, o);
                p.Hint[o] = _tex[6 * leaf + o];
            }
            pieces.Add(p);
        }
        for (int d = 0; d < 3; d++)
        {
            _ct.ThrowIfCancellationRequested();
            int a = d == 0 ? 1 : 0, b = d == 2 ? 1 : 2;
            var cand = new List<OgzBrushPlan.ConvexPiece>();
            var rest = new List<OgzBrushPlan.ConvexPiece>();
            foreach (var p in pieces)
                ((p.Axis == -1 || p.Axis == d) && ShapeOf(p.Leaf).Extruded[d] ? cand : rest).Add(p);
            cand.Sort((p, q) =>
            {
                int c = p.Size.CompareTo(q.Size);
                if (c == 0) c = IsAlpha(p.Leaf).CompareTo(IsAlpha(q.Leaf));
                if (c == 0) c = CompareEdges(p.Leaf, q.Leaf);
                if (c == 0) c = p.Origin(a).CompareTo(q.Origin(a));
                if (c == 0) c = p.Origin(b).CompareTo(q.Origin(b));
                if (c == 0) c = p.Origin(d).CompareTo(q.Origin(d));
                return c;
            });
            var kept = new List<OgzBrushPlan.ConvexPiece>(cand.Count);
            OgzBrushPlan.ConvexPiece? prev = null;
            foreach (var p in cand)
            {
                if (prev is not null && prev.Size == p.Size && IsAlpha(prev.Leaf) == IsAlpha(p.Leaf) && CompareEdges(prev.Leaf, p.Leaf) == 0 && prev.Origin(a) == p.Origin(a) && prev.Origin(b) == p.Origin(b)
                    && prev.Origin(d) + prev.Size * prev.Count == p.Origin(d))
                {
                    bool ok = true;
                    for (int o = 0; o < 6 && ok; o++)
                        if (o >> 1 != d && prev.Side[o] >= 0 && p.Side[o] >= 0 && prev.Side[o] != p.Side[o]) ok = false;
                    if (ok)
                    {
                        prev.Count++;
                        prev.Axis = d;
                        prev.Side[2 * d + 1] = p.Side[2 * d + 1];
                        prev.Hint[2 * d + 1] = p.Hint[2 * d + 1];
                        for (int o = 0; o < 6; o++)
                            if (o >> 1 != d && prev.Side[o] < 0) prev.Side[o] = p.Side[o];
                        continue;
                    }
                }
                kept.Add(p);
                prev = p;
            }
            pieces = [.. kept, .. rest];
        }
        plan.Pieces.AddRange(pieces);
    }

    private int CompareEdges(int a, int b) => _edges.AsSpan(12 * a, 12).SequenceCompareTo(_edges.AsSpan(12 * b, 12));

    private void DetailGroups(OgzBrushPlan plan)
    {
        var cells = new SortedDictionary<(int, int, int, bool), List<int>>();
        for (int leaf = 0; leaf < _leafCount; leaf++)
        {
            if (_cls[leaf] != ClsConcave) continue;
            var key = (_lx[leaf] / DetailCell, _ly[leaf] / DetailCell, _lz[leaf] / DetailCell, IsAlpha(leaf));
            if (!cells.TryGetValue(key, out var list)) cells[key] = list = [];
            list.Add(leaf);
        }
        foreach (var leaves in cells.Values)
        {
            var group = new List<int>();
            int triangles = 0;
            plan.DetailGroups.Add(group);
            foreach (int leaf in leaves)
            {
                int t = ShapeOf(leaf).Triangles;
                if (triangles + t > DetailTriangles)
                {
                    group = [];
                    plan.DetailGroups.Add(group);
                    triangles = 0;
                }
                triangles += t;
                plan.DetailTriangles += t;
                group.Add(leaf);
            }
        }
    }

    /// <summary>
    /// The solid cubes with the alpha material as boxes, joined where every side they extend keeps one texture. A side
    /// the game does not draw because another see-through cube covers it is <see cref="Covered"/> (invisible), so it
    /// is never joined with a drawn one: inside the glass it would show. Against anything else it takes any texture.
    /// </summary>
    private void SeeThroughBoxes(OgzBrushPlan plan)
    {
        for (int leaf = 0; leaf < _leafCount; leaf++)
        {
            if (_cls[leaf] != ClsSeeThrough) continue;
            int s = Size(leaf);
            var box = new OgzBrushPlan.AirBox();
            (box.Lo[0], box.Lo[1], box.Lo[2]) = (_lx[leaf], _ly[leaf], _lz[leaf]);
            (box.Hi[0], box.Hi[1], box.Hi[2]) = (_lx[leaf] + s, _ly[leaf] + s, _lz[leaf] + s);
            for (int o = 0; o < 6; o++)
            {
                box.Side[o] = OwnSide(leaf, o);
                if (box.Side[o] < 0 && Across(_lx[leaf], _ly[leaf], _lz[leaf], s, o)?.Any(a => IsAlpha(a.Leaf)) == true) box.Side[o] = Covered;
                box.Hint[o] = NoSide;
            }
            plan.SeeThroughBoxes.Add(box);
        }
        MergeBoxes(plan.SeeThroughBoxes, _ct);
    }

    // ---------------------------------------------------------------- brushes

    /// <summary>
    /// The middle of the map's geometry in world units (rounded down): the bounding box of the convex pieces, the
    /// concave cubes and the air box sides that show a drawn wall (not the sky). The world's middle when there is none.
    /// </summary>
    public (int X, int Y, int Z) Centre(OgzBrushPlan plan)
    {
        long[] lo = [long.MaxValue, long.MaxValue, long.MaxValue], hi = [long.MinValue, long.MinValue, long.MinValue];
        void Add(long x0, long y0, long z0, long x1, long y1, long z1)
        {
            lo[0] = Math.Min(lo[0], x0); lo[1] = Math.Min(lo[1], y0); lo[2] = Math.Min(lo[2], z0);
            hi[0] = Math.Max(hi[0], x1); hi[1] = Math.Max(hi[1], y1); hi[2] = Math.Max(hi[2], z1);
        }
        foreach (var box in plan.Boxes)
            for (int o = 0; o < 6; o++)
            {
                if (box.Side[o] <= Sky) continue;
                int d = o >> 1, at = (o & 1) != 0 ? box.Hi[d] : box.Lo[d];
                Add(d == 0 ? at : box.Lo[0], d == 1 ? at : box.Lo[1], d == 2 ? at : box.Lo[2],
                    d == 0 ? at : box.Hi[0], d == 1 ? at : box.Hi[1], d == 2 ? at : box.Hi[2]);
            }
        foreach (var p in plan.Pieces)
        {
            long run = (long)p.Size * (p.Count - 1);
            Add(p.X, p.Y, p.Z, p.X + p.Size + (p.Axis == 0 ? run : 0), p.Y + p.Size + (p.Axis == 1 ? run : 0), p.Z + p.Size + (p.Axis == 2 ? run : 0));
        }
        foreach (var group in plan.DetailGroups)
            foreach (int leaf in group)
                Add(_lx[leaf], _ly[leaf], _lz[leaf], _lx[leaf] + Size(leaf), _ly[leaf] + Size(leaf), _lz[leaf] + Size(leaf));
        foreach (var box in plan.SeeThroughBoxes) Add(box.Lo[0], box.Lo[1], box.Lo[2], box.Hi[0], box.Hi[1], box.Hi[2]);
        if (lo[0] > hi[0]) return (_worldSize / 2, _worldSize / 2, _worldSize / 2);
        return ((int)((lo[0] + hi[0]) >> 1), (int)((lo[1] + hi[1]) >> 1), (int)((lo[2] + hi[2]) >> 1));
    }

    /// <summary>
    /// Every texture index the planned brushes' faces use (a hidden face uses the sky's, Red Faction's invisible
    /// texture), and whether on a cube with the alpha material.
    /// </summary>
    public IEnumerable<(int Index, bool Alpha)> UsedTextures(OgzBrushPlan plan)
    {
        foreach (var box in plan.Boxes)
            for (int o = 0; o < 6; o++) yield return (BoxTexture(box, o), false);
        foreach (var p in plan.Pieces)
            for (int o = 0; o < 6; o++) yield return (PieceTexture(p, o), IsAlpha(p.Leaf));
        foreach (var group in plan.DetailGroups)
            foreach (int leaf in group)
                for (int o = 0; o < 6; o++) yield return (DetailTexture(leaf, o), IsAlpha(leaf));
        foreach (var box in plan.SeeThroughBoxes)
            for (int o = 0; o < 6; o++) yield return (SeeThroughTexture(box, o), true);
    }

    private static int SeeThroughTexture(OgzBrushPlan.AirBox box, int o) => IsHiddenSide(box.Side[o]) ? Sky : box.Side[o];

    // of a see-through box: a side the game never draws
    private static bool IsHiddenSide(int side) => side is < 0 or Covered;

    // a face the game never draws is textured as the sky is: Red Faction's invisible texture, which RED does not light
    private static int PieceTexture(OgzBrushPlan.ConvexPiece p, int o) =>
        (p.Hidden >> o & 1) != 0 ? Sky : p.Side[o] >= 0 ? p.Side[o] : p.Hint[o];

    private int DetailTexture(int leaf, int o) => (_hidden[leaf] >> o & 1) != 0 ? Sky : _tex[6 * leaf + o];

    private static int BoxTexture(OgzBrushPlan.AirBox box, int o) =>
        box.Side[o] >= 0 ? box.Side[o] : box.Hint[o] > Sky ? box.Hint[o] : DefaultTexture;

    /// <summary>The corners of a box's side in lattice points, wound outward.</summary>
    private static CubeLatticePoint[] BoxCorners(OgzBrushPlan.AirBox box, int o)
    {
        var corners = new CubeLatticePoint[4];
        for (int k = 0; k < 4; k++)
        {
            var bit = FaceCorners[o][k];
            corners[k] = new CubeLatticePoint(8L * (bit.X != 0 ? box.Hi[0] : box.Lo[0]), 8L * (bit.Y != 0 ? box.Hi[1] : box.Lo[1]), 8L * (bit.Z != 0 ? box.Hi[2] : box.Lo[2]));
        }
        return corners;
    }

    /// <summary>Emits the planned brushes in order: air boxes, convex solids, detail groups, see-through boxes.</summary>
    public void Emit(OgzBrushPlan plan, CubeGame game, CubeTextureSet textures, CubeBrushEmitter emitter, out int skyFaces)
    {
        skyFaces = 0;
        var faces = new List<CubeBrushFace>();
        int n = 0;
        foreach (var box in plan.Boxes)
        {
            if ((++n & 0xFFF) == 0) _ct.ThrowIfCancellationRequested();
            faces.Clear();
            for (int o = 0; o < 6; o++)
            {
                int t = BoxTexture(box, o);
                if (t == Sky) skyFaces++;
                // the wall a side shows is the solid face looking back into the box
                faces.Add(Face(game, o ^ 1, BoxCorners(box, o), t, false, textures));
            }
            emitter.Add($"air box {n}", RfSolidFlags.Air, faces);
        }
        // Convex pieces as solid brushes broke RED's build: it cut a sloped plane through its neighbours' faces in single
        // precision (hundreds of holes on large maps), and a face flush on the carved wall left holes too. As detail
        // brushes the pieces stay out of the boolean, which then holds only air boxes on exact lattice points.
        n = 0;
        foreach (var p in plan.Pieces)
        {
            if ((++n & 0xFFF) == 0) _ct.ThrowIfCancellationRequested();
            PieceFaces(p, game, textures, faces, ref skyFaces);
            emitter.Add($"piece {n}", RfSolidFlags.Detail, faces);
        }
        n = 0;
        foreach (var group in plan.DetailGroups)
        {
            n++;
            _ct.ThrowIfCancellationRequested();
            faces.Clear();
            foreach (int leaf in group)
            {
                int s = Size(leaf);
                long ox = 8L * _lx[leaf], oy = 8L * _ly[leaf], oz = 8L * _lz[leaf];
                foreach (var poly in ShapeOf(leaf).Polys)
                {
                    var world = poly.Points.Select(q => new CubeLatticePoint(ox + q.X * s, oy + q.Y * s, oz + q.Z * s)).ToArray();
                    int t = DetailTexture(leaf, poly.Orient);
                    if (t == Sky && (_hidden[leaf] >> poly.Orient & 1) == 0) skyFaces++;
                    foreach (var piece in ConvexParts(world))
                        faces.Add(Face(game, poly.Orient, piece, t, IsAlpha(leaf), textures));
                }
            }
            emitter.Add($"detail {n}", RfSolidFlags.Detail, faces);
        }
        n = 0;
        foreach (var box in plan.SeeThroughBoxes)
        {
            if ((++n & 0xFFF) == 0) _ct.ThrowIfCancellationRequested();
            faces.Clear();
            for (int o = 0; o < 6; o++)
            {
                if (box.Side[o] == Sky) skyFaces++;
                faces.Add(Face(game, o, BoxCorners(box, o), SeeThroughTexture(box, o), true, textures));
            }
            emitter.Add($"see-through {n}", RfSolidFlags.Detail, faces);
        }
    }

    /// <summary>A convex piece's faces (a closed surface) into <paramref name="faces"/>.</summary>
    private void PieceFaces(OgzBrushPlan.ConvexPiece p, CubeGame game, CubeTextureSet textures, List<CubeBrushFace> faces, ref int skyFaces)
    {
        faces.Clear();
        byte[] edges = _edges.AsSpan(12 * p.Leaf, 12).ToArray();
        foreach (var poly in WithEdgeCorners(FacePolys(edges, (x, y, z) => PieceCorner(p, edges, x, y, z))))
        {
            int t = PieceTexture(p, poly.Orient);
            if (t == Sky && (p.Hidden >> poly.Orient & 1) == 0) skyFaces++;
            faces.Add(Face(game, poly.Orient, poly.Points, t, IsAlpha(p.Leaf), textures));
        }
    }

    /// <summary>
    /// The faces with every corner of the shape that lies inside one of their edges added to that edge. Where a side of
    /// a deformed cube collapses to a line it has no area and is dropped, and its corners would otherwise sit in the
    /// middle of a neighbouring face's edge (a T-junction inside the brush, so the brush would not be closed).
    /// </summary>
    internal static Poly[] WithEdgeCorners(Poly[] polys)
    {
        var points = polys.SelectMany(p => p.Points).Distinct().ToArray();
        var result = new Poly[polys.Length];
        var inside = new List<(Int128 T, CubeLatticePoint P)>();
        for (int i = 0; i < polys.Length; i++)
        {
            var poly = polys[i].Points;
            List<CubeLatticePoint>? grown = null;
            for (int k = 0; k < poly.Length; k++)
            {
                var a = poly[k];
                var b = poly[(k + 1) % poly.Length];
                var ab = Sub(b, a);
                Int128 length = Dot(ab, ab);
                inside.Clear();
                foreach (var q in points)
                {
                    var aq = Sub(q, a);
                    if (!IsZero(Cross(ab, aq))) continue;
                    Int128 t = Dot(aq, ab);
                    if (t > 0 && t < length) inside.Add((t, q));
                }
                if (grown is null && inside.Count > 0) grown = [.. poly[..k]];
                if (grown is null) continue;
                grown.Add(a);
                foreach (var (_, q) in inside.OrderBy(x => x.T)) grown.Add(q);
            }
            result[i] = grown is null ? polys[i] : polys[i] with { Points = [.. grown] };
        }
        return result;
    }

    /// <summary>A corner of a convex piece in lattice points (eighths of a unit), stretched along its run.</summary>
    internal static CubeLatticePoint PieceCorner(OgzBrushPlan.ConvexPiece p, byte[] edges, int x, int y, int z)
    {
        var c = Corner(edges, x, y, z);
        long wx = 8L * p.X + c.X * p.Size, wy = 8L * p.Y + c.Y * p.Size, wz = 8L * p.Z + c.Z * p.Size;
        if (p.Axis >= 0 && (p.Axis == 0 ? x : p.Axis == 1 ? y : z) != 0)
        {
            long add = 8L * (p.Count - 1) * p.Size;
            if (p.Axis == 0) wx += add;
            else if (p.Axis == 1) wy += add;
            else wz += add;
        }
        return new CubeLatticePoint(wx, wy, wz);
    }

    /// <summary>A planar polygon as convex pieces: itself when convex, else split on the diagonal that keeps both halves facing its way.</summary>
    internal static IEnumerable<CubeLatticePoint[]> ConvexParts(CubeLatticePoint[] poly)
    {
        if (poly.Length <= 3)
        {
            yield return poly;
            yield break;
        }
        var n = Newell(poly);
        bool convex = true;
        for (int i = 0; i < poly.Length && convex; i++)
            if (Dot(Cross(Sub(poly[(i + 1) % poly.Length], poly[i]), Sub(poly[(i + 2) % poly.Length], poly[(i + 1) % poly.Length])), n) < 0) convex = false;
        if (convex)
        {
            yield return poly;
            yield break;
        }
        // a concave quadrilateral: cut from its reflex corner
        int k = poly.Length;
        for (int r = 0; r < k; r++)
        {
            var prev = poly[(r + k - 1) % k];
            if (Dot(Cross(Sub(poly[r], prev), Sub(poly[(r + 1) % k], poly[r])), n) >= 0) continue;
            for (int j = 1; j + 1 < k; j++)
            {
                CubeLatticePoint[] t = [poly[r], poly[(r + j) % k], poly[(r + j + 1) % k]];
                if (!IsZero(Cross(Sub(t[1], t[0]), Sub(t[2], t[0])))) yield return t;
            }
            yield break;
        }
        yield return poly;
    }

    /// <summary>
    /// A face with its texture (<paramref name="alpha"/>: on a cube with the alpha material) and UVs; a sky face (and a
    /// hidden one) is named <see cref="CubeTextureSet.SkyTexture"/> like any other (no face flags).
    /// </summary>
    private static CubeBrushFace Face(CubeGame game, int orient, CubeLatticePoint[] corners, int texture, bool alpha, CubeTextureSet textures)
    {
        var face = textures.Face(texture);
        var (w, h) = textures.Size(texture);
        var uvs = new Vector2[corners.Length];
        for (int k = 0; k < corners.Length; k++)
            uvs[k] = CubeUv.Ogz(game, orient, corners[k].X / 8.0, corners[k].Y / 8.0, corners[k].Z / 8.0, face, w, h);
        return new CubeBrushFace(corners, uvs, textures.Name(texture, alpha), alpha && textures.IsSeeThrough(texture) ? RfFaceFlags.HasAlpha : RfFaceFlags.None);
    }

    // ---------------------------------------------------------------- checks (tests)

    /// <summary>The corners of a planned convex piece's faces, for checks.</summary>
    internal Poly[] PiecePolys(OgzBrushPlan.ConvexPiece p)
    {
        byte[] edges = _edges.AsSpan(12 * p.Leaf, 12).ToArray();
        return FacePolys(edges, (x, y, z) => PieceCorner(p, edges, x, y, z));
    }

    /// <summary>Six times a planned convex piece's volume, in eighths cubed, and six times the volume of the leaves it stands for.</summary>
    internal (long Piece, long Leaves) PieceVolume(OgzBrushPlan.ConvexPiece p)
    {
        byte[] edges = _edges.AsSpan(12 * p.Leaf, 12).ToArray();
        var polys = FacePolys(edges, (x, y, z) => PieceCorner(p, edges, x, y, z));
        long piece = Analyse(polys, (x, y, z) => PieceCorner(p, edges, x, y, z), PieceCorner(p, edges, 0, 0, 0)).Volume6;
        return (piece, ShapeOf(p.Leaf).Volume6 * (long)p.Size * p.Size * p.Size * p.Count);
    }

    /// <summary>True when a planned convex piece passes the convexity test.</summary>
    internal bool PieceConvex(OgzBrushPlan.ConvexPiece p)
    {
        byte[] edges = _edges.AsSpan(12 * p.Leaf, 12).ToArray();
        var polys = FacePolys(edges, (x, y, z) => PieceCorner(p, edges, x, y, z));
        return Analyse(polys, (x, y, z) => PieceCorner(p, edges, x, y, z), PieceCorner(p, edges, 0, 0, 0)).Convex;
    }

    /// <summary>
    /// The faces of the planned detail brushes in lattice points (a concave leaf's faces before their convex split),
    /// with the detail brush each belongs to (pieces, groups, see-through boxes, as emitted) and whether it is textured invisible,
    /// for checks.
    /// </summary>
    internal IEnumerable<(Poly Face, int Brush, bool Hidden)> DetailFaces(OgzBrushPlan plan)
    {
        int brush = 0;
        foreach (var p in plan.Pieces)
        {
            foreach (var poly in PiecePolys(p)) yield return (poly, brush, (p.Hidden >> poly.Orient & 1) != 0);
            brush++;
        }
        foreach (var group in plan.DetailGroups)
        {
            foreach (int leaf in group)
            {
                int s = Size(leaf);
                long ox = 8L * _lx[leaf], oy = 8L * _ly[leaf], oz = 8L * _lz[leaf];
                foreach (var poly in ShapeOf(leaf).Polys)
                    yield return (poly with { Points = [.. poly.Points.Select(q => new CubeLatticePoint(ox + q.X * s, oy + q.Y * s, oz + q.Z * s))] }, brush, (_hidden[leaf] >> poly.Orient & 1) != 0);
            }
            brush++;
        }
        foreach (var box in plan.SeeThroughBoxes)
        {
            for (int o = 0; o < 6; o++) yield return (new Poly(o, BoxCorners(box, o), true), brush, IsHiddenSide(box.Side[o]));
            brush++;
        }
    }

    /// <summary>The world size the plan was made for.</summary>
    public int WorldSize => _worldSize;

    /// <summary>The leaves (non-solid ones are carved), for checks: origin, size and whether it is solid (one with the alpha material is not).</summary>
    internal IEnumerable<(int X, int Y, int Z, int Size, bool Solid)> LeafCells()
    {
        for (int leaf = 0; leaf < _leafCount; leaf++) yield return (_lx[leaf], _ly[leaf], _lz[leaf], Size(leaf), _cls[leaf] == ClsSolid);
    }
}
