using Cairn.Lvl.Conversion;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;
using Cairn.Lvl.Writing;

namespace Cairn.Lvl.Tests;

/// <summary>
/// The <c>.ogz</c> conversion on tiny maps written in memory: each construct (air boxes and their texture rule, convex
/// pieces and runs, concave cubes, the detail level, the sky, textures, objects) and the brush invariants RED needs.
/// </summary>
public sealed class CubeConvertTests
{
    private const byte E = OgzTestWriter.Empty, S = OgzTestWriter.Solid, D = OgzTestWriter.Normal;

    /// <summary>A world of 16 units made of its eight root cubes (8 units each; child i is at x = i&amp;1, y = i&amp;2, z = i&amp;4).</summary>
    internal static OgzTestWriter Roots(params (byte Type, byte[]? Edges, ushort[]? Tex)[] cubes)
    {
        var w = new OgzTestWriter { WorldSize = 16 };
        foreach (var (type, edges, tex) in cubes) w.Leaf(type, edges, tex);
        return w;
    }

    private static (byte, byte[]?, ushort[]?) C(byte type, byte[]? edges = null, ushort[]? tex = null) => (type, edges, tex);

    /// <summary>A cube with its (1, 1, 1) corner pushed in to the middle: a dent, so concave.</summary>
    internal static byte[] Dented()
    {
        var e = Enumerable.Repeat((byte)0x80, 12).ToArray();
        e[3] = e[7] = e[11] = 0x40;
        return e;
    }

    private static OgzMap Map(OgzTestWriter w) => OgzReader.Read(w.Bytes(), "test.ogz");

    private static OgzBrushPlan Plan(OgzTestWriter w, int level = 1) => OgzBrushBuilder.Plan(Map(w).Octree, level, CancellationToken.None).Plan;

    private static CubePrepared Prepare(OgzTestWriter w, CubeConvertOptions? cube = null) =>
        CubeLevelConversion.PrepareOgz(w.Bytes(), "test.ogz", new LvlConvertOptions { Cube = cube ?? new CubeConvertOptions() }, []);

    // ---------------------------------------------------------------- invariants

    /// <summary>Checks one brush against RED's brush rules; boolean brushes must be closed, convex and face the right way.</summary>
    internal static void CheckBrush(RfBrush b)
    {
        Assert.Equal(RfMatrix.Identity, b.Orientation);
        var g = b.Geometry;
        var world = g.Vertices.Select(v => b.Position + v).ToArray();
        Assert.NotEmpty(g.Faces);
        foreach (var f in g.Faces)
        {
            Assert.InRange(f.Corners.Length, 3, RfgBrushBuilder.MaxFaceCorners);
            Assert.True(f.Corners.Select(c => c.Vertex).Distinct().Count() == f.Corners.Length, "a face repeats a corner");
            var (n, d) = Plane(f, world);
            foreach (var c in f.Corners) Assert.True(Math.Abs(Vector3d(world[c.Vertex], n) + d) <= 5e-5, $"a corner is {Math.Abs(Vector3d(world[c.Vertex], n) + d)} m off its face's plane");
            // the stored plane (brush space) is the winding's
            var stored = Assert.NotNull(f.Plane);
            Assert.True(stored.Normal.X * n.X + stored.Normal.Y * n.Y + stored.Normal.Z * n.Z > 0.9999, "a face's stored normal is not its winding's");
            foreach (var c in f.Corners) Assert.True(Math.Abs(Vector3.Dot(stored.Normal, g.Vertices[c.Vertex]) + stored.Distance) <= 1e-4, "a corner is off its face's stored plane");
            for (int k = 0; k < f.Corners.Length; k++)
            {
                var a = world[f.Corners[k].Vertex];
                var p = world[f.Corners[(k + 1) % f.Corners.Length].Vertex];
                var q = world[f.Corners[(k + 2) % f.Corners.Length].Vertex];
                var turn = Vector3.Cross(p - a, q - p);
                Assert.True(turn.X * n.X + turn.Y * n.Y + turn.Z * n.Z >= -1e-9, "a face is not convex");
            }
        }
        if (b.IsDetail) return;
        var (closed, volume) = RfgBrushBuilder.Closure(g);
        Assert.True(closed, "a boolean brush is not closed");
        if (b.IsAir) Assert.True(volume < 0, "an air brush faces outward");
        else Assert.True(volume > 0, "a solid brush faces inward");
        double sign = b.IsAir ? -1 : 1;
        foreach (var f in g.Faces)
        {
            var (n, d) = Plane(f, world);
            foreach (var v in world) Assert.True(sign * (Vector3d(v, n) + d) <= 5e-5, "a boolean brush is not convex");
        }
    }

    /// <summary>
    /// No face of a boolean brush can collect more than 16 corners in RED's build: its four plus every distinct point
    /// inside one of its edges where a side of another boolean brush touching that edge meets it (where RED's t-joint
    /// pass adds a corner). RED splits a face of more corners, which left holes where they ran along one edge.
    /// </summary>
    internal static void CheckFaceCorners(RfLevel level)
    {
        var boxes = new List<(double[] Lo, double[] Hi, int Uid)>();
        foreach (var b in level.Brushes.Where(b => !b.IsDetail))
        {
            var w = b.Geometry.Vertices.Select(v => b.Position + v).ToList();
            boxes.Add(([w.Min(v => v.X), w.Min(v => v.Y), w.Min(v => v.Z)], [w.Max(v => v.X), w.Max(v => v.Y), w.Max(v => v.Z)], b.Uid));
        }
        boxes.Sort((p, q) => p.Lo[0].CompareTo(q.Lo[0]));
        // detail corners per axis line (RED's t-joint pass puts them into the boxes' edges too)
        var lines = new Dictionary<(int, double, double), List<double>>();
        foreach (var b in level.Brushes.Where(b => b.IsDetail))
            foreach (var v in b.Geometry.Vertices.Select(v => b.Position + v).Distinct())
            {
                double[] c = [v.X, v.Y, v.Z];
                for (int d = 0; d < 3; d++)
                {
                    var key = (d, c[d == 0 ? 1 : 0], c[d == 2 ? 1 : 2]);
                    if (!lines.TryGetValue(key, out var list)) lines[key] = list = [];
                    list.Add(c[d]);
                }
            }
        var points = new HashSet<double>();
        for (int i = 0; i < boxes.Count; i++)
        {
            var (lo, hi, uid) = boxes[i];
            var near = new List<int>();
            for (int j = 0; j < boxes.Count; j++)
            {
                // sorted by low x: nothing from here on can reach back to this box
                if (boxes[j].Lo[0] > hi[0]) break;
                if (j == i || boxes[j].Hi[0] < lo[0]) continue;
                if (boxes[j].Lo[1] <= hi[1] && boxes[j].Hi[1] >= lo[1] && boxes[j].Lo[2] <= hi[2] && boxes[j].Hi[2] >= lo[2]) near.Add(j);
            }
            for (int o = 0; o < 6; o++)
            {
                int n = o >> 1;
                double at = (o & 1) != 0 ? hi[n] : lo[n];
                int corners = 4;
                for (int d = 0; d < 3; d++)
                {
                    if (d == n) continue;
                    int e = 3 - n - d;
                    foreach (double eAt in new[] { lo[e], hi[e] })
                    {
                        points.Clear();
                        foreach (int j in near)
                        {
                            var (jl, jh, _) = boxes[j];
                            if (jl[n] > at || jh[n] < at || jl[e] > eAt || jh[e] < eAt) continue;
                            if (jl[d] > lo[d] && jl[d] < hi[d]) points.Add(jl[d]);
                            if (jh[d] > lo[d] && jh[d] < hi[d]) points.Add(jh[d]);
                        }
                        int a1 = d == 0 ? 1 : 0, a2 = d == 2 ? 1 : 2;
                        if (lines.TryGetValue((d, a1 == n ? at : eAt, a2 == n ? at : eAt), out var onLine))
                            foreach (double t in onLine)
                                if (t > lo[d] && t < hi[d]) points.Add(t);
                        corners += points.Count;
                    }
                }
                Assert.True(corners <= RfgBrushBuilder.MaxFaceCorners, $"a side of boolean brush uid {uid} can collect {corners} corners in RED's build");
            }
        }
    }

    /// <summary>
    /// The <c>.ogz</c> boolean (air and solid) brushes are boxes: every face is square to the axes and no two faces lie
    /// on one plane. RED cuts faces in single precision, exactly only where the planes are axis planes through lattice
    /// points (sloped solids left hundreds of holes on large maps).
    /// </summary>
    internal static void CheckSquareBoolean(RfLevel level)
    {
        foreach (var b in level.Brushes.Where(b => !b.IsDetail))
        {
            var planes = new HashSet<(Vector3, float)>();
            foreach (var f in b.Geometry.Faces)
            {
                var plane = f.Plane!.Value;
                var n = plane.Normal;
                int axes = (n.X != 0 ? 1 : 0) + (n.Y != 0 ? 1 : 0) + (n.Z != 0 ? 1 : 0);
                Assert.True(axes == 1, $"a boolean brush (uid {b.Uid}) has a sloped face, normal {n}");
                Assert.True(planes.Add((n, plane.Distance)), $"a boolean brush (uid {b.Uid}) has two faces on one plane");
            }
        }
    }

    private static double Vector3d(Vector3 v, (double X, double Y, double Z) n) => v.X * n.X + v.Y * n.Y + v.Z * n.Z;

    private static ((double X, double Y, double Z) N, double D) Plane(RfFace f, Vector3[] world)
    {
        double nx = 0, ny = 0, nz = 0, cx = 0, cy = 0, cz = 0;
        int k = f.Corners.Length;
        for (int i = 0; i < k; i++)
        {
            var a = world[f.Corners[i].Vertex];
            var b = world[f.Corners[(i + 1) % k].Vertex];
            nx += ((double)a.Y - b.Y) * ((double)a.Z + b.Z);
            ny += ((double)a.Z - b.Z) * ((double)a.X + b.X);
            nz += ((double)a.X - b.X) * ((double)a.Y + b.Y);
            cx += a.X; cy += a.Y; cz += a.Z;
        }
        double len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
        Assert.True(len > 0, "a face has no area");
        (nx, ny, nz) = (nx / len, ny / len, nz / len);
        return ((nx, ny, nz), -(nx * cx + ny * cy + nz * cz) / k);
    }

    /// <summary>Every brush passes <see cref="CheckBrush"/>, and every world vertex is the lattice function's value for its lattice point (so shared corners are bit-identical).</summary>
    internal static void CheckLevel(RfLevel level, CubeSpace space)
    {
        CheckSquareBoolean(level);
        CheckFaceCorners(level);
        var seen = new Dictionary<(long, long, long), Vector3>();
        double q = (double)space.MetresPerUnit / space.LatticePerUnit;
        long l = space.LatticePerUnit;
        foreach (var b in level.Brushes)
        {
            CheckBrush(b);
            foreach (var v in b.Geometry.Vertices)
            {
                var w = b.Position + v;
                var key = ((long)Math.Round(w.Z / q) + space.Centre.X * l, (long)Math.Round(w.X / q) + space.Centre.Y * l, (long)Math.Round(w.Y / q) + space.Centre.Z * l);
                var exact = space.Vertex(key.Item1, key.Item2, key.Item3);
                Assert.True(BitConverter.SingleToInt32Bits(exact.X) == BitConverter.SingleToInt32Bits(w.X)
                    && BitConverter.SingleToInt32Bits(exact.Y) == BitConverter.SingleToInt32Bits(w.Y)
                    && BitConverter.SingleToInt32Bits(exact.Z) == BitConverter.SingleToInt32Bits(w.Z), $"a vertex {w} is not the lattice point's value {exact}");
                if (seen.TryGetValue(key, out var before)) Assert.Equal(before, w);
                else seen[key] = w;
            }
        }
    }

    /// <summary>The air boxes are pairwise disjoint and their volume is the volume of the cells that are not solid.</summary>
    internal static void CheckAir(OgzBrushPlan plan)
    {
        long volume = 0;
        var boxes = plan.Boxes.OrderBy(b => b.Lo[0]).ToList();
        for (int i = 0; i < boxes.Count; i++)
        {
            var a = boxes[i];
            volume += (long)(a.Hi[0] - a.Lo[0]) * (a.Hi[1] - a.Lo[1]) * (a.Hi[2] - a.Lo[2]);
            for (int j = i + 1; j < boxes.Count && boxes[j].Lo[0] < a.Hi[0]; j++)
            {
                var b = boxes[j];
                bool overlap = a.Lo[1] < b.Hi[1] && b.Lo[1] < a.Hi[1] && a.Lo[2] < b.Hi[2] && b.Lo[2] < a.Hi[2];
                Assert.False(overlap, $"air boxes {i} and {j} overlap");
            }
        }
        Assert.Equal(plan.AirVolume, volume);
    }

    /// <summary>
    /// Every detail-brush face textured invisible is covered, checked from the planned brushes alone (not the game's
    /// visibility test that chose them): points spread over the face, a sixty-fourth of a lattice step in front of it,
    /// lie in uncarved solid (in no air box) or inside a detail brush. A face wrongly made invisible would be a hole
    /// in the scenery. Returns the number of faces that fail and the number checked.
    /// </summary>
    internal static (int Uncovered, int Checked) HiddenFacesUncovered(OgzBrushBuilder builder, OgzBrushPlan plan) => HiddenFacesUncovered(builder, plan, []);

    /// <inheritdoc cref="HiddenFacesUncovered(OgzBrushBuilder, OgzBrushPlan)"/>
    /// <param name="examples">Gets the first uncovered faces (direction and corners in units).</param>
    internal static (int Uncovered, int Checked) HiddenFacesUncovered(OgzBrushBuilder builder, OgzBrushPlan plan, List<string> examples)
    {
        var faces = builder.DetailFaces(plan).ToList();
        long cell = Math.Max(64, 8L * builder.WorldSize / 64);
        static long C(double v, long cell) => (long)Math.Floor(v / cell);
        // air boxes and detail brushes by the grid cells their bounds cover
        var airGrid = new Dictionary<(long, long, long), List<int>>();
        var brushGrid = new Dictionary<(long, long, long), List<int>>();
        void Insert(Dictionary<(long, long, long), List<int>> grid, int i, double[] lo, double[] hi)
        {
            for (long x = C(lo[0], cell); x <= C(hi[0], cell); x++)
                for (long y = C(lo[1], cell); y <= C(hi[1], cell); y++)
                    for (long z = C(lo[2], cell); z <= C(hi[2], cell); z++)
                    {
                        if (!grid.TryGetValue((x, y, z), out var list)) grid[(x, y, z)] = list = [];
                        list.Add(i);
                    }
        }
        for (int i = 0; i < plan.Boxes.Count; i++)
        {
            var b = plan.Boxes[i];
            Insert(airGrid, i, [8.0 * b.Lo[0], 8.0 * b.Lo[1], 8.0 * b.Lo[2]], [8.0 * b.Hi[0], 8.0 * b.Hi[1], 8.0 * b.Hi[2]]);
        }
        var triangles = new Dictionary<int, List<double[][]>>();
        var bounds = new Dictionary<int, (double[] Lo, double[] Hi)>();
        foreach (var (face, brush, _) in faces)
        {
            if (!triangles.TryGetValue(brush, out var list))
            {
                triangles[brush] = list = [];
                bounds[brush] = ([double.MaxValue, double.MaxValue, double.MaxValue], [double.MinValue, double.MinValue, double.MinValue]);
            }
            var p = face.Points.Select(q => new double[] { q.X, q.Y, q.Z }).ToArray();
            foreach (var part in OgzBrushBuilder.ConvexParts(face.Points))
                for (int k = 1; k + 1 < part.Length; k++) list.Add([[part[0].X, part[0].Y, part[0].Z], [part[k].X, part[k].Y, part[k].Z], [part[k + 1].X, part[k + 1].Y, part[k + 1].Z]]);
            var (lo, hi) = bounds[brush];
            foreach (var q in p)
                for (int d = 0; d < 3; d++) (lo[d], hi[d]) = (Math.Min(lo[d], q[d]), Math.Max(hi[d], q[d]));
        }
        foreach (var (brush, (lo, hi)) in bounds) Insert(brushGrid, brush, lo, hi);

        bool InAir(double[] p) =>
            airGrid.TryGetValue((C(p[0], cell), C(p[1], cell), C(p[2], cell)), out var list) && list.Any(i =>
            {
                // air boxes are in units, the faces in lattice points (eighths)
                var b = plan.Boxes[i];
                return 8.0 * b.Lo[0] < p[0] && p[0] < 8.0 * b.Hi[0] && 8.0 * b.Lo[1] < p[1] && p[1] < 8.0 * b.Hi[1] && 8.0 * b.Lo[2] < p[2] && p[2] < 8.0 * b.Hi[2];
            });
        // a ray along an odd direction crosses a closed surface an odd number of times from inside; three rays vote, so
        // one that grazes an edge between two triangles does not decide
        double[][] dirs = [[0.5772, 0.6180, 0.5338], [-0.7071, 0.3090, 0.6366], [0.2718, -0.8414, -0.4677]];
        bool Inside(int brush, double[] p)
        {
            var (lo, hi) = bounds[brush];
            for (int d = 0; d < 3; d++) if (p[d] <= lo[d] || p[d] >= hi[d]) return false;
            return dirs.Count(dir => Odd(brush, p, dir)) >= 2;
        }
        bool Odd(int brush, double[] p, double[] dir)
        {
            int crossings = 0;
            foreach (var t in triangles[brush])
            {
                double[] e1 = [t[1][0] - t[0][0], t[1][1] - t[0][1], t[1][2] - t[0][2]], e2 = [t[2][0] - t[0][0], t[2][1] - t[0][1], t[2][2] - t[0][2]];
                double[] h = [dir[1] * e2[2] - dir[2] * e2[1], dir[2] * e2[0] - dir[0] * e2[2], dir[0] * e2[1] - dir[1] * e2[0]];
                double a = e1[0] * h[0] + e1[1] * h[1] + e1[2] * h[2];
                if (Math.Abs(a) < 1e-12) continue;
                double[] s = [p[0] - t[0][0], p[1] - t[0][1], p[2] - t[0][2]];
                double u = (s[0] * h[0] + s[1] * h[1] + s[2] * h[2]) / a;
                if (u < 0 || u > 1) continue;
                double[] q = [s[1] * e1[2] - s[2] * e1[1], s[2] * e1[0] - s[0] * e1[2], s[0] * e1[1] - s[1] * e1[0]];
                double v = (dir[0] * q[0] + dir[1] * q[1] + dir[2] * q[2]) / a;
                if (v < 0 || u + v > 1) continue;
                if ((e2[0] * q[0] + e2[1] * q[1] + e2[2] * q[2]) / a > 0) crossings++;
            }
            return (crossings & 1) != 0;
        }
        // the point is in front of its own face, so outside its own cube; another cube of the same brush may cover it
        bool InBrush(double[] p) =>
            brushGrid.TryGetValue((C(p[0], cell), C(p[1], cell), C(p[2], cell)), out var list) && list.Any(b => Inside(b, p));

        int uncovered = 0, checkedFaces = 0;
        foreach (var (face, _, hidden) in faces)
        {
            if (!hidden) continue;
            checkedFaces++;
            int axis = face.Orient >> 1;
            double off = (face.Orient & 1) != 0 ? 1 / 64.0 : -1 / 64.0;
            // points spread over each triangle of the face (barycentric, off the lattice so none sits on an edge where
            // cubes meet with no thickness), a sixty-fourth of a lattice step in front of it
            var samples = new List<double[]>();
            foreach (var part in OgzBrushBuilder.ConvexParts(face.Points))
                for (int k = 1; k + 1 < part.Length; k++)
                {
                    // a fan triangle of three corners in a row has no area (and its samples would lie on an edge)
                    var (e1, e2) = (new Vector3(part[k].X - part[0].X, part[k].Y - part[0].Y, part[k].Z - part[0].Z), new Vector3(part[k + 1].X - part[0].X, part[k + 1].Y - part[0].Y, part[k + 1].Z - part[0].Z));
                    if (Vector3.Cross(e1, e2) == Vector3.Zero) continue;
                    for (int i = 0; i < 4; i++)
                        for (int j = 0; i + j < 4; j++)
                        {
                            double a = (i + 0.31) / 4.6, b = (j + 0.37) / 4.6, g = 1 - a - b;
                            samples.Add([a * part[0].X + b * part[k].X + g * part[k + 1].X, a * part[0].Y + b * part[k].Y + g * part[k + 1].Y, a * part[0].Z + b * part[k].Z + g * part[k + 1].Z]);
                        }
                }
            double[]? open = null;
            foreach (var p in samples)
            {
                // nudged off the planes where neighbouring cubes meet, and in front of the face
                (p[0], p[1], p[2]) = (p[0] + 0.000731, p[1] + 0.000417, p[2] + 0.000593);
                p[axis] = p[axis] - (axis == 0 ? 0.000731 : axis == 1 ? 0.000417 : 0.000593) + off;
                if (InAir(p) && !InBrush(p)) open ??= p;
            }
            if (open is null) continue;
            uncovered++;
            if (examples.Count < 8)
                examples.Add($"direction {face.Orient}: " + string.Join(" ", face.Points.Select(q => $"({q.X / 8.0}, {q.Y / 8.0}, {q.Z / 8.0})")) + $", open at ({open[0] / 8:F4}, {open[1] / 8:F4}, {open[2] / 8:F4})");
        }
        return (uncovered, checkedFaces);
    }

    // ---------------------------------------------------------------- constructs

    [Fact]
    public void One_empty_cube_is_one_air_box_with_invisible_sky_on_the_world_edge()
    {
        var w = Roots(C(E), C(S), C(S), C(S), C(S), C(S), C(S), C(S));
        var plan = Plan(w);
        Assert.Single(plan.Boxes);
        Assert.Equal(512, plan.AirVolume);
        var box = plan.Boxes[0];
        // -X, -Y and -Z are the world's edge (sky); +X, +Y and +Z meet the solid cubes' drawn faces (texture 1)
        Assert.Equal([OgzBrushBuilder.Sky, 1, OgzBrushBuilder.Sky, 1, OgzBrushBuilder.Sky, 1], box.Side);
        Assert.Equal(3, plan.SkySides);

        var p = Prepare(w);
        Assert.NotNull(p.Level);
        var air = Assert.Single(p.Level!.Brushes);
        Assert.True(air.IsAir);
        // the sky sides: Red Faction's invisible texture, no show sky (no face flags at all)
        Assert.Equal(3, air.Geometry.Faces.Count(f => air.Geometry.TextureOf(f) == CubeTextureSet.SkyTexture));
        Assert.All(air.Geometry.Faces, f => Assert.Equal(RfFaceFlags.None, f.Flags));
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeSky && i.Message.Contains("3 faces where the map shows the sky are textured sld_invisible01.tga", StringComparison.Ordinal));
        CheckLevel(p.Level, p.Space!);
        // 8 units at 0.125 m: a 1 m box, centred on the origin (the middle of the drawn walls, at (4, 4, 4), is the origin)
        var world = air.Geometry.Vertices.Select(v => air.Position + v).ToList();
        Assert.Equal(1f, world.Max(v => v.X) - world.Min(v => v.X));
        Assert.Equal((4, 4, 4), p.Space!.Centre);
        Assert.Equal(new Vector3(-0.5f), world.Aggregate(Vector3.Min));
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeLevel && i.Message.Contains("the map's point (4, 4, 4), is the group file's origin", StringComparison.Ordinal));
    }

    [Fact]
    public void Air_cells_join_when_each_side_keeps_one_texture()
    {
        var joined = Plan(Roots(C(E), C(E), C(S), C(S), C(S), C(S), C(S), C(S)));
        var box = Assert.Single(joined.Boxes);
        Assert.Equal([0, 0, 0], box.Lo);
        Assert.Equal([16, 8, 8], box.Hi);

        // the +Y side would meet two textures (5 and 6): the cells stay apart
        ushort[] five = [1, 1, 5, 1, 1, 1], six = [1, 1, 6, 1, 1, 1];
        var apart = Plan(Roots(C(E), C(E), C(S, null, five), C(S, null, six), C(S), C(S), C(S), C(S)));
        Assert.Equal(2, apart.Boxes.Count);
        CheckAir(apart);
    }

    [Fact]
    public void A_cell_whose_side_meets_two_textures_is_split()
    {
        // world of 32: root 0 empty (16 units); across its +X side the root cube is subdivided into solid cubes of two textures
        var w = new OgzTestWriter { WorldSize = 32 };
        w.Leaf(E);
        w.Branch();
        for (int i = 0; i < 8; i++) w.Leaf(S, null, [(ushort)(i % 2 == 0 && (i & 2) == 0 ? 7 : 8), 1, 1, 1, 1, 1]);
        for (int i = 2; i < 8; i++) w.Leaf(S);
        var plan = Plan(w);
        Assert.True(plan.TextureSplits > 0);
        Assert.All(plan.Boxes, b => Assert.True(b.Side[1] is 7 or 8 or OgzBrushBuilder.NoSide));
        CheckAir(plan);
    }

    [Fact]
    public void A_convex_cube_is_carved_and_filled_with_a_detail_brush()
    {
        // a cube squashed to half: its face flush on the carved wall left holes in RED's build as a solid brush
        var w = Roots(C(D, OgzTestWriter.Squashed(4)), C(S), C(S), C(S), C(S), C(S), C(S), C(S));
        var plan = Plan(w);
        Assert.Equal(1, plan.Convex);
        Assert.Single(plan.Boxes);
        Assert.Single(plan.Pieces);
        var p = Prepare(w);
        Assert.Equal(new CubeBrushCounts(1, 0, 1), p.Counts);
        // air first, then detail
        Assert.True(p.Level!.Brushes[0].IsAir);
        Assert.True(p.Level.Brushes[1].IsDetail);
        CheckLevel(p.Level, p.Space!);
        var solid = p.Level.Brushes[1];
        var (closed, volume) = RfgBrushBuilder.Closure(solid.Geometry);
        Assert.True(closed && volume > 0);
        var world = solid.Geometry.Vertices.Select(v => solid.Position + v).ToList();
        // squashed to half along x, which is RF's Z: 0.5 m deep, 1 m wide and high
        Assert.Equal(0.5f, world.Max(v => v.Z) - world.Min(v => v.Z));
        Assert.Equal(1f, world.Max(v => v.X) - world.Min(v => v.X));
    }

    /// <summary>Edge bytes of a cube whose top is pushed down to half: it fills the lower half of its cell.</summary>
    private static byte[] LowerHalf()
    {
        var e = Enumerable.Repeat((byte)0x80, 12).ToArray();
        for (int k = 8; k < 12; k++) e[k] = 0x40;
        return e;
    }

    [Fact]
    public void A_cube_with_a_sloped_face_is_a_detail_brush_inside_box_air()
    {
        // The smallest construct RED left a hole in (shipwreck): a cube with one top corner lowered by an eighth, so its
        // top folds into a flat and a sloped triangle, with air above it and beside it. As a solid brush RED cut the
        // sloped plane through the air's faces in single precision and left an open edge.
        var bent = Enumerable.Repeat((byte)0x80, 12).ToArray();
        bent[11] = 0x70; // the z edge at x = 1, y = 1 ends at 7/8
        var w = Roots(C(D, bent), C(E), C(S), C(S), C(E), C(E), C(S), C(S));
        var plan = Plan(w);
        Assert.Equal(1, plan.Convex);
        Assert.Single(plan.Pieces);
        var p = Prepare(w);
        Assert.Equal(0, p.Counts.Solid);
        Assert.Equal(1, p.Counts.Detail);
        CheckLevel(p.Level!, p.Space!);
        var detail = Assert.Single(p.Level!.Brushes, b => b.IsDetail);
        // a closed convex piece wound outward: five sides and the top's flat and sloped triangles
        var (closed, volume) = RfgBrushBuilder.Closure(detail.Geometry);
        Assert.True(closed);
        Assert.True(volume > 0);
        var normals = detail.Geometry.Faces.Select(f => f.Plane!.Value.Normal).ToList();
        Assert.Equal(7, normals.Count);
        Assert.Single(normals, n => n == new Vector3(0, 1, 0)); // the flat triangle on top
        Assert.Single(normals, n => n == new Vector3(0, -1, 0)); // the bottom
        Assert.Single(normals, n => n.X != 0 && n.Y > 0 && n.Z != 0); // the sloped triangle
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeGeometry && i.Message.StartsWith("1 convex deformed cube became 1 detail brush", StringComparison.Ordinal));
    }

    /// <summary>Edge bytes of a cube with its top corner at (1, 1) lowered by an eighth: its top folds into a flat and a sloped triangle.</summary>
    private static byte[] Bent()
    {
        var e = Enumerable.Repeat((byte)0x80, 12).ToArray();
        e[11] = 0x70;
        return e;
    }

    [Fact]
    public void Equal_extruded_cubes_in_a_row_become_one_brush()
    {
        // roots 0 and 2 sit next to each other along y, both squashed along x: one extrusion along y
        var w = Roots(C(D, OgzTestWriter.Squashed(4)), C(E), C(D, OgzTestWriter.Squashed(4)), C(E), C(S), C(S), C(S), C(S));
        var plan = Plan(w);
        var piece = Assert.Single(plan.Pieces);
        Assert.Equal(2, piece.Count);
        Assert.Equal(1, piece.Axis);
        var b = OgzBrushBuilder.Plan(Map(w).Octree, 1, CancellationToken.None).Builder;
        var (volume, leaves) = b.PieceVolume(piece);
        Assert.Equal(leaves, volume);
        Assert.True(b.PieceConvex(piece));
        var p = Prepare(w);
        CheckLevel(p.Level!, p.Space!);
        // the run's -X face, its bottom and both its ends lie on the world's edge and its top under solid cubes: textured
        // invisible on every leaf of the run; its +X face (pushed in, facing the air) keeps its texture
        Assert.Equal(1 << 0 | 1 << 2 | 1 << 3 | 1 << 4 | 1 << 5, piece.Hidden);
    }

    [Fact]
    public void A_detail_brush_face_against_solid_is_invisible_and_an_exposed_one_keeps_its_texture()
    {
        // The sloped cube, textured per side: its -X, -Y and -Z faces lie on the world's edge (solid), its +Y face on a
        // solid cube; the game draws none of them, nor can the player see them in Red Faction. Its +X face (an empty
        // cube beside it) and its top keep their textures. The brush stays closed.
        ushort[] tex = [2, 3, 4, 5, 6, 7];
        var w = Roots(C(D, Bent(), tex), C(E), C(S), C(S), C(E), C(E), C(S), C(S));
        var plan = Plan(w);
        var piece = Assert.Single(plan.Pieces);
        Assert.Equal(1 << 0 | 1 << 2 | 1 << 3 | 1 << 4, piece.Hidden);
        Assert.Equal(4, plan.HiddenFaces);
        var (builder, _) = OgzBrushBuilder.Plan(Map(w).Octree, 1, CancellationToken.None);
        Assert.Equal((0, 4), HiddenFacesUncovered(builder, plan));
        var p = Prepare(w);
        CheckLevel(p.Level!, p.Space!);
        var detail = Assert.Single(p.Level!.Brushes, b => b.IsDetail);
        var (closed, _) = RfgBrushBuilder.Closure(detail.Geometry);
        Assert.True(closed);
        var names = detail.Geometry.Faces.Select(f => detail.Geometry.TextureOf(f)).ToList();
        Assert.Equal(4, names.Count(n => n == CubeTextureSet.InvisibleTexture));
        Assert.Single(names, n => n == "cube_3.tga");       // +X
        Assert.Equal(2, names.Count(n => n == "cube_7.tga")); // the top's flat and sloped triangles
        Assert.DoesNotContain(names, n => n is "cube_2.tga" or "cube_4.tga" or "cube_5.tga" or "cube_6.tga");
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeGeometry && i.Message.StartsWith("4 faces of detail brushes the map never shows", StringComparison.Ordinal));
    }

    [Fact]
    public void A_partly_covered_detail_brush_face_keeps_its_texture()
    {
        // The sloped cube with a cube beside it (+X) that fills only the lower half of its cell: that cube's -X face
        // covers half of the sloped cube's +X face, so the face is drawn and keeps its texture.
        ushort[] tex = [2, 3, 4, 5, 6, 7];
        var half = Roots(C(D, Bent(), tex), C(D, LowerHalf()), C(S), C(S), C(E), C(E), C(S), C(S));
        // the sloped cube's piece is the one textured 2..7 (the half cube beside it is a piece of its own)
        var (halfBuilder, halfPlan) = OgzBrushBuilder.Plan(Map(half).Octree, 1, CancellationToken.None);
        var piece = Assert.Single(halfPlan.Pieces, x => x.Hint[1] == 3);
        Assert.Equal(0, piece.Hidden & 1 << 1);
        Assert.Equal(0, HiddenFacesUncovered(halfBuilder, halfPlan).Uncovered);
        var p = Prepare(half);
        CheckLevel(p.Level!, p.Space!);
        var detail = Assert.Single(p.Level!.Brushes, b => b.IsDetail && b.Geometry.Textures.Contains("cube_7.tga"));
        Assert.Contains("cube_3.tga", detail.Geometry.Textures);

        // with a concave cube beside it whose -X face is whole, the face is covered by that brush's face: invisible
        var whole = Roots(C(D, Bent(), tex), C(D, Dented()), C(S), C(S), C(E), C(E), C(S), C(S));
        var (builder, covered) = OgzBrushBuilder.Plan(Map(whole).Octree, 1, CancellationToken.None);
        Assert.NotEqual(0, Assert.Single(covered.Pieces).Hidden & 1 << 1);
        Assert.Equal(0, HiddenFacesUncovered(builder, covered).Uncovered);
        var q = Prepare(whole);
        var bent = q.Level!.Brushes.First(b => b.IsDetail);
        Assert.DoesNotContain("cube_3.tga", bent.Geometry.Textures);
    }

    [Fact]
    public void A_concave_cube_becomes_a_detail_brush_after_the_others()
    {
        var w = Roots(C(D, Dented()), C(E), C(S), C(S), C(S), C(S), C(S), C(S));
        var plan = Plan(w);
        Assert.Equal(1, plan.Concave);
        Assert.Single(plan.DetailGroups);
        var p = Prepare(w);
        Assert.Equal(1, p.Counts.Detail);
        Assert.True(p.Level!.Brushes[^1].IsDetail);
        CheckLevel(p.Level, p.Space!);
        // a closed surface wound outward
        var (closed, volume) = RfgBrushBuilder.Closure(p.Level.Brushes[^1].Geometry);
        Assert.True(closed);
        Assert.True(volume > 0);
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeGeometry && i.Message.Contains("detail brush", StringComparison.Ordinal));
    }

    [Fact]
    public void A_corner_inside_another_faces_edge_is_added_to_that_edge()
    {
        // where a side collapses to a line and is dropped, its middle corner sits inside a neighbour's edge
        static CubeLatticePoint P(long x, long y, long z) => new(x, y, z);
        OgzBrushBuilder.Poly[] polys =
        [
            new(4, [P(0, 0, 0), P(8, 0, 0), P(8, 8, 0), P(0, 8, 0)], true),
            new(2, [P(4, 0, 0), P(8, 0, 8), P(0, 0, 8)], true),
        ];
        var fixedPolys = OgzBrushBuilder.WithEdgeCorners(polys);
        Assert.Equal([P(0, 0, 0), P(4, 0, 0), P(8, 0, 0), P(8, 8, 0), P(0, 8, 0)], fixedPolys[0].Points);
        Assert.Same(polys[1].Points, fixedPolys[1].Points);
    }

    [Fact]
    public void The_detail_level_merges_small_cubes()
    {
        // world of 32: root 0 is 8 cubes of 8 units, five solid; root 1 empty
        var w = new OgzTestWriter { WorldSize = 32 };
        w.Branch();
        foreach (byte t in new[] { S, E, S, E, S, E, S, S }) w.Leaf(t);
        w.Leaf(E);
        for (int i = 2; i < 8; i++) w.Leaf(S);
        var full = Plan(w, 1);
        Assert.Equal(3 * 512 + 4096, full.AirVolume);
        var coarse = Plan(w, 16);
        Assert.Equal(4096, coarse.AirVolume);
        Assert.Equal(8, coarse.Leaves);
        var p = Prepare(w, new CubeConvertOptions { DetailLevel = 16 });
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeGeometry && i.Message.StartsWith("Detail level 16", StringComparison.Ordinal));
        CheckAir(full);
        CheckAir(coarse);
    }

    /// <summary>A world of 32 units split down to 1-unit cubes, solid and empty alternating like a chequerboard.</summary>
    private static OgzTestWriter Chequerboard()
    {
        var w = new OgzTestWriter { WorldSize = 32 };
        void Node(int x, int y, int z, int size)
        {
            if (size == 1)
            {
                w.Leaf(((x + y + z) & 1) == 0 ? S : E);
                return;
            }
            w.Branch();
            int h = size / 2;
            for (int i = 0; i < 8; i++) Node(x + (i & 1) * h, y + ((i >> 1) & 1) * h, z + ((i >> 2) & 1) * h, h);
        }
        for (int i = 0; i < 8; i++) Node((i & 1) * 16, ((i >> 1) & 1) * 16, ((i >> 2) & 1) * 16, 16);
        return w;
    }

    /// <summary>A world of 32 units split down to 1-unit cubes, each solid or empty as <paramref name="empty"/> says.</summary>
    private static OgzTestWriter Cells(Func<int, int, int, bool> empty)
    {
        var w = new OgzTestWriter { WorldSize = 32 };
        void Node(int x, int y, int z, int size)
        {
            if (size == 1)
            {
                w.Leaf(empty(x, y, z) ? E : S);
                return;
            }
            w.Branch();
            int h = size / 2;
            for (int i = 0; i < 8; i++) Node(x + (i & 1) * h, y + ((i >> 1) & 1) * h, z + ((i >> 2) & 1) * h, h);
        }
        for (int i = 0; i < 8; i++) Node((i & 1) * 16, ((i >> 1) & 1) * 16, ((i >> 2) & 1) * 16, 16);
        return w;
    }

    [Fact]
    public void A_side_that_would_collect_more_than_16_corners_is_cut()
    {
        // A corridor 32 units long (one air box) over a row of single empty cubes at every other unit: RED's t-joint
        // pass gives the corridor's floor a corner at each of their sides (31 along each long edge), then splits that
        // face; with its corners in a row the split left a sliver and a hole (forgotten, akaritori, frozen).
        var w = Cells((x, y, z) => y == 4 && (z == 5 || z == 4 && x % 2 == 0));
        var plan = Plan(w);
        Assert.True(plan.CornerCuts > 0);
        CheckAir(plan);
        var p = Prepare(w);
        CheckLevel(p.Level!, new CubeSpace(CubeGame.Sauerbraten, 32, 0.125f, 8));
        Assert.Equal(plan.Boxes.Count, p.Counts.Air);
    }

    [Fact]
    public void Above_the_brush_budget_the_report_names_no_detail_level_that_converts_to_nothing()
    {
        var p = Prepare(Chequerboard());
        Assert.Equal(32 * 32 * 32 / 2, p.Counts.Air);
        var warning = Assert.Single(p.Issues, i => i.Code == LvlConvertCodes.CubeBrushBudget);
        Assert.Equal(LvlIssueSeverity.Warning, warning.Severity);
        // at detail level 2 each 2-unit cube is half solid, so solid: nothing is carved
        Assert.Contains("No coarser detail level helps: from detail level 2 the map converts to nothing.", warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("makes 0 brushes", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_cancelled_conversion_stops()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() =>
            CubeLevelConversion.PrepareOgz(Chequerboard().Bytes(), "test.ogz", new LvlConvertOptions(), [], cts.Token));
    }

    [Fact]
    public void Bad_options_and_damaged_maps_are_refused_with_a_report()
    {
        var w = Roots(C(E), C(S), C(S), C(S), C(S), C(S), C(S), C(S));
        var level = Prepare(w, new CubeConvertOptions { DetailLevel = 3 });
        Assert.Null(level.Level);
        Assert.Contains(level.Issues, i => i.Severity == LvlIssueSeverity.Error);
        var scale = Prepare(w, new CubeConvertOptions { Scale = 0 });
        Assert.Null(scale.Level);
        var damaged = CubeLevelConversion.PrepareOgz([1, 2, 3], "x.ogz", new LvlConvertOptions(), []);
        Assert.Null(damaged.Level);
        var conversion = CubeLevelConversion.ToRfg(damaged, "x.ogz", new LvlConvertOptions());
        Assert.False(conversion.HasOutput);
        Assert.True(conversion.Report.HasErrors);
    }

    // ---------------------------------------------------------------- space, textures, UVs

    [Fact]
    public void The_lattice_maps_to_rf_as_a_rotation()
    {
        var s = new CubeSpace(CubeGame.Sauerbraten, 1024, 0.125f, 8);
        // cube (x, y, z) -> RF (y, z, x), centred horizontally
        Assert.Equal(new Vector3(0, 0, 0), s.Vertex(4096, 4096, 0));
        Assert.Equal(new Vector3(0, 0, 1), s.Vertex(4096 + 8 * 8, 4096, 0));
        Assert.Equal(new Vector3(1, 0, 0), s.Vertex(4096, 4096 + 64, 0));
        Assert.Equal(new Vector3(0, 1, 0), s.Vertex(4096, 4096, 64));
        // a rotation keeps the winding: raw +X x +Y = +Z maps to RF Z x X = Y
        var x = s.Direction(1, 0, 0);
        var y = s.Direction(0, 1, 0);
        Assert.Equal(s.Direction(0, 0, 1), Vector3.Cross(x, y));
        // yaw 0 looks along +y (RF +X); yaw 90 along -x (RF -Z)
        Assert.Equal(1f, s.Yaw(0).Forward.X, 5);
        Assert.Equal(-1f, s.Yaw(90).Forward.Z, 5);
        Assert.Equal(new Vector3(0, 1, 0), s.Yaw(37).Up);
        // AssaultCube and Cube 1: RF (-x, z, y), also a rotation
        var c = new CubeSpace(CubeGame.AssaultCube, 64, 0.375f, 1);
        Assert.Equal(c.Direction(0, 0, 1), Vector3.Cross(c.Direction(1, 0, 0), c.Direction(0, 1, 0)));
    }

    [Fact]
    public void Texture_names_fit_31_characters_and_stay_unique()
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Assert.Equal(("wall.tga", false), CubeTextureSet.UniqueName("wall", taken));
        Assert.Equal(("WALL_2.tga", true), CubeTextureSet.UniqueName("WALL", taken));
        var (cut, renamed) = CubeTextureSet.UniqueName(new string('a', 40), taken);
        Assert.Equal(31, cut.Length);
        Assert.True(renamed);
        var (again, _) = CubeTextureSet.UniqueName(new string('a', 40), taken);
        Assert.Equal(31, again.Length);
        Assert.NotEqual(cut, again);
    }

    [Fact]
    public void Without_an_install_textures_are_named_by_index_with_256_pixel_uvs()
    {
        var w = Roots(C(E), C(S, null, [3, 3, 3, 3, 3, 3]), C(S), C(S), C(S), C(S), C(S), C(S));
        var p = Prepare(w);
        var air = p.Level!.Brushes[0];
        Assert.Contains("cube_3.tga", air.Geometry.Textures);
        Assert.Contains(CubeTextureSet.SkyTexture, air.Geometry.Textures); // the sky: the stock texture, not named by index
        Assert.DoesNotContain("cube_0.tga", air.Geometry.Textures);
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeTextures && i.Severity == LvlIssueSeverity.Warning);
        // the +X wall (the solid's -X face, texture 3): Sauerbraten X faces take s from y and t from -z, 8 texels per unit
        var wall = air.Geometry.Faces.Single(f => air.Geometry.Textures[f.Texture] == "cube_3.tga");
        foreach (var c in wall.Corners)
        {
            var v = air.Position + air.Geometry.Vertices[c.Vertex];
            double y = v.X / 0.125 + p.Space!.Centre.Y, z = v.Y / 0.125 + p.Space.Centre.Z;
            Assert.Equal(y * 8 / 256, c.Uv.X, 5);
            Assert.Equal(-z * 8 / 256, c.Uv.Y, 5);
        }
        Assert.Empty(p.SideFiles);
    }

    [Fact]
    public void Uvs_follow_each_games_rules()
    {
        var plain = new CubeFaceTexture(5, 5, "x.png", 1, 0, 0, 0, CubeTextureSource.Slot);
        // Sauerbraten: both sides of a wall map alike; Tesseract: by facing sign, 16 texels per unit
        Assert.Equal(CubeUv.Ogz(CubeGame.Sauerbraten, 0, 1, 2, 3, plain, 256, 256), CubeUv.Ogz(CubeGame.Sauerbraten, 1, 1, 2, 3, plain, 256, 256));
        Assert.Equal(new Vector2(2 * 16 / 256f, -3 * 16 / 256f), CubeUv.Ogz(CubeGame.Tesseract, 0, 1, 2, 3, plain, 256, 256));
        Assert.Equal(new Vector2(-2 * 16 / 256f, -3 * 16 / 256f), CubeUv.Ogz(CubeGame.Tesseract, 1, 1, 2, 3, plain, 256, 256));
        // scale 2 halves the repeats; an offset of 32 texels shifts by 1/8; rotation 1 (90 degrees) swaps and flips
        var scaled = plain with { Scale = 2, OffsetX = 32 };
        Assert.Equal(new Vector2(1 * 4 / 256f - 32 / 256f, 2 * 4 / 256f), CubeUv.Ogz(CubeGame.Sauerbraten, 5, 1, 2, 3, scaled, 256, 256));
        var turned = plain with { Rotation = 1 };
        Assert.Equal(new Vector2(2 * 8 / 256f, -1 * 8 / 256f), CubeUv.Ogz(CubeGame.Sauerbraten, 5, 1, 2, 3, turned, 256, 256));
    }

    // ---------------------------------------------------------------- objects

    [Fact]
    public void Entities_become_lights_spawns_flags_items_and_jump_pads()
    {
        var w = Roots(C(E), C(S), C(S), C(S), C(S), C(S), C(S), C(S));
        w.Entity(4, 4, 4, 1, 16, 255, 0, 0)          // a grey light of radius 16
         .Entity(4, 4, 6, 1, 0, 10, 20, 30)          // an infinite light
         .Entity(2, 2, 2, 3, 90, 1)                  // playerstart, yaw 90, team 1
         .Entity(3, 3, 2, 30, 0, 2)                  // flag of team 2
         .Entity(5, 5, 2, 8)                         // shells
         .Entity(6, 6, 2, 18)                        // quad damage
         .Entity(4, 6, 1, 23, 10, 0, 0)              // jump pad straight up
         .Entity(1, 1, 1, 19, 1)                     // teleport
         .Entity(2, 6, 1, 2, 45, 3);                 // map model 3, yaw 45
        var p = Prepare(w);
        var o = p.Level!.Objects;
        Assert.Equal(2, o.Lights.Length);
        Assert.Equal(new Formats.Rfl.RflColor(255, 255, 255, 255), o.Lights[0].Color);
        Assert.Equal(2f, o.Lights[0].Range);
        Assert.Equal(100f, o.Lights[1].Range);
        // a point light and the infinite one: both steady
        Assert.All(o.Lights, l => CheckSteadyLight(l, RfLightType.Omni));
        var spawn = Assert.Single(o.RespawnPoints);
        Assert.True(spawn.BlueTeam);
        Assert.False(spawn.RedTeam);
        Assert.Equal(-1f, spawn.Orientation.Forward.Z, 5);
        Assert.Equal(["flag_red", "10gauge_ammo", "Multi Damage Amplifier"], o.Items.Select(i => i.ClassName));
        var pad = Assert.Single(o.PushRegions);
        // the jump pad flag (0x40) and mass independent (0x01), as the author sets them in RED
        Assert.Equal(0x41u, pad.Packed);
        Assert.Equal(1f, pad.Orientation.Forward.Y, 5);
        // 125 units/s at 0.125 m, for 25 m/s² against 9.8
        Assert.Equal(125 * 0.125 * Math.Sqrt(9.8 / 25), pad.Strength, 3);
        var model = Assert.Single(p.MapModels);
        Assert.Equal(3, model.Slot);
        Assert.Equal(45, model.Yaw);
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeObjects && i.Message.Contains("1 teleport", StringComparison.Ordinal));
        // uids follow the brushes
        Assert.All(o.All(), x => Assert.True(x.Uid > p.Level.Brushes.Length));
        Assert.Equal(o.All().Count(), o.All().Select(x => x.Uid).Distinct().Count());
        // the object filter
        var none = Prepare(w, new CubeConvertOptions { Objects = LvlObjectKinds.None });
        Assert.Equal(0, none.Level!.Objects.Count);
    }

    /// <summary>
    /// A light as Red Faction's editor places a steady one (the values its levels and group files hold for ordinary
    /// lights): flags 0x21C for a point light, 0x22C for a spot light (shadow casting, enabled, the type, initially on;
    /// not dynamic, no fade); on intensity 1, on and off times 1 s without variation, off intensity 0; tube width 4,
    /// linear dropoff, no intensity at the range's end; a point light's field of view and dropoff 15 degrees (a spot
    /// light keeps its cone, without dropoff).
    /// </summary>
    internal static void CheckSteadyLight(RfLight l, RfLightType type)
    {
        Assert.Equal(type, l.Type);
        Assert.Equal(type == RfLightType.Spot ? 0x22Cu : 0x21Cu, (uint)l.Flags);
        Assert.Equal((1f, 1f, 0f), (l.OnIntensity, l.OnTime, l.OnTimeVariation));
        Assert.Equal((0f, 1f, 0f), (l.OffIntensity, l.OffTime, l.OffTimeVariation));
        Assert.Equal((4f, 0, 0f), (l.TubeWidth, l.DropoffType, l.IntensityAtMaxRange));
        if (type == RfLightType.Spot) Assert.Equal(0f, l.FovDropoff);
        else Assert.Equal((15f, 15f), (l.Fov, l.FovDropoff));
    }

    [Theory]
    [InlineData("OCTA", 33, "fps")]
    [InlineData("TMAP", 1, "Tesseract")]
    public void Lights_and_spot_lights_are_steady(string magic, int version, string game)
    {
        var w = new OgzTestWriter { Magic = magic, Version = version, GameIdent = game, WorldSize = 16 };
        w.Leaf(E);
        for (int i = 1; i < 8; i++) w.Leaf(S);
        // two lights of radius 16; a spot light (7) of cone 30 beside the second
        w.Entity(2, 2, 2, 1, 16, 255, 128, 0).Entity(6, 6, 6, 1, 16, 0, 128, 255).Entity(6, 6, 5, 7, 30);
        var lights = Prepare(w).Level!.Objects.Lights;
        Assert.Equal(2, lights.Length);
        CheckSteadyLight(lights[0], RfLightType.Omni);
        CheckSteadyLight(lights[1], RfLightType.Spot);
        Assert.Equal(60f, lights[1].Fov);
    }

    /// <summary>
    /// Every object a Cube-engine conversion places has the script name Red Faction's editor gives a new one: lights,
    /// items, flags and push regions their class name, respawn points "Multiplayer Respawn Point" (static meshes "Mesh":
    /// <see cref="CubeMapModelTests"/>).
    /// </summary>
    internal static void CheckScriptNames(RfObjectSet o)
    {
        Assert.All(o.Lights, x => Assert.Equal(("Light", "Light"), (x.ClassName, x.ScriptName)));
        Assert.All(o.Items, x => Assert.Equal(x.ClassName, x.ScriptName));
        Assert.All(o.Items, x => Assert.NotEmpty(x.ClassName));
        Assert.All(o.PushRegions, x => Assert.Equal(("Push Region", "Push Region"), (x.ClassName, x.ScriptName)));
        Assert.All(o.RespawnPoints, x => Assert.Equal("Multiplayer Respawn Point", x.ScriptName));
        Assert.All(o.AlpineMeshes, x => Assert.Equal("Mesh", x.ScriptName));
        // teleporters: the trigger and its event carry the tag that pairs them
        Assert.All(o.Triggers, x => Assert.StartsWith(CubeLevelConversion.TeleportTriggerName + " ", x.ScriptName, StringComparison.Ordinal));
        Assert.All(o.Events, x => Assert.Equal(x.ClassName + " ", x.ScriptName[..(x.ClassName.Length + 1)]));
    }

    [Theory]
    [InlineData("OCTA", 33, "fps")]
    [InlineData("TMAP", 1, "Tesseract")]
    public void Objects_are_named_as_the_editor_names_new_ones(string magic, int version, string game)
    {
        var w = new OgzTestWriter { Magic = magic, Version = version, GameIdent = game, WorldSize = 16 };
        w.Leaf(E);
        for (int i = 1; i < 8; i++) w.Leaf(S);
        bool tesseract = game == "Tesseract";
        // light 1, playerstart 3; Sauerbraten: flag 30, shells 8, jump pad 23; Tesseract: flag 12, jump pad 11
        w.Entity(4, 4, 4, 1, 16, 255, 0, 0).Entity(2, 2, 2, 3, 90, 1).Entity(3, 3, 2, tesseract ? 12 : 30, 0, 2).Entity(4, 6, 1, tesseract ? 11 : 23, 10, 0, 0);
        if (!tesseract) w.Entity(5, 5, 2, 8);
        var o = Prepare(w).Level!.Objects;
        Assert.Single(o.Lights);
        Assert.Single(o.RespawnPoints);
        Assert.Single(o.PushRegions);
        Assert.Equal(tesseract ? 1 : 2, o.Items.Length);
        CheckScriptNames(o);
    }

    // ---------------------------------------------------------------- the group file

    private static OgzTestWriter Mixed()
    {
        var w = Roots(C(D, OgzTestWriter.Squashed(4)), C(E), C(D, OgzTestWriter.Squashed(4)), C(E), C(D, Dented()), C(E, null, null), C(S, null, [2, 2, 2, 2, 2, 2]), C(S));
        w.Entity(12, 12, 4, 1, 16, 255, 255, 255).Entity(12, 4, 2, 3, 0, 0);
        return w;
    }

    [Fact]
    public void The_group_file_is_deterministic_and_reads_back()
    {
        var w = Mixed();
        byte[] Bytes()
        {
            var c = CubeLevelConversion.ConvertOgz(w.Bytes(), "mixed.ogz", null, []);
            Assert.True(c.HasOutput, c.Report.ToText());
            return RfgWriter.Write((RfGroupFile)c.Output!, new RfgWriteOptions { Version = RfgReader.AlpineVersion }).Bytes;
        }
        var first = Bytes();
        Assert.Equal(first, Bytes());

        var prepared = Prepare(w);
        CheckLevel(prepared.Level!, prepared.Space!);
        var read = RfgReader.Read(first, "mixed.rfg");
        Assert.Empty(read.Problems);
        var brushes = read.Groups.SelectMany(g => g.Brushes).ToList();
        Assert.Equal(prepared.Level!.Brushes.Length, brushes.Count);
        for (int i = 0; i < brushes.Count; i++)
        {
            var a = prepared.Level.Brushes[i];
            var b = brushes[i];
            Assert.Equal(a.SolidFlags, b.SolidFlags);
            Assert.Equal(a.Position, b.Position);
            Assert.True(a.Geometry.Vertices.Length == b.Geometry.Vertices.Length, $"brush {i}: {a.Geometry.Vertices.Length} vertices, read back {b.Geometry.Vertices.Length}: [{string.Join(" ", a.Geometry.Vertices)}] vs [{string.Join(" ", b.Geometry.Vertices)}]");
            Assert.Equal(a.Geometry.Faces.Length, b.Geometry.Faces.Length);
            for (int f = 0; f < a.Geometry.Faces.Length; f++)
            {
                var fa = a.Geometry.Faces[f];
                var fb = b.Geometry.Faces[f];
                Assert.Equal(a.Geometry.TextureOf(fa), b.Geometry.TextureOf(fb));
                Assert.Equal(fa.Flags, fb.Flags);
                Assert.Equal(fa.Corners.Select(c => a.Geometry.Vertices[c.Vertex]), fb.Corners.Select(c => b.Geometry.Vertices[c.Vertex]));
                Assert.Equal(fa.Corners.Select(c => c.Uv), fb.Corners.Select(c => c.Uv));
            }
            CheckBrush(b);
        }
        Assert.Equal(prepared.Level.Objects.Count, read.Groups.Sum(g => g.Objects.Count));
        // no face shows the sky (the world's edge reads back invisible); the lights read back steady
        Assert.All(brushes.SelectMany(b => b.Geometry.Faces), f => Assert.Equal(0, (int)(f.Flags & RfFaceFlags.ShowSky)));
        Assert.Contains(brushes, b => b.Geometry.Faces.Any(f => b.Geometry.TextureOf(f) == CubeTextureSet.SkyTexture));
        CheckSteadyLight(Assert.Single(read.Groups.SelectMany(g => g.Objects.Lights)), RfLightType.Omni);
    }

    [Fact]
    public void The_report_names_the_map_and_its_counts_first()
    {
        var c = CubeLevelConversion.ConvertOgz(Mixed().Bytes(), "mixed.ogz", null, []);
        var first = c.Report.Issues[0];
        Assert.Equal(LvlConvertCodes.CubeLevel, first.Code);
        Assert.StartsWith("A Sauerbraten map", first.Message, StringComparison.Ordinal);
        Assert.Contains(c.Report.Issues, i => i.Code == LvlConvertCodes.CubeSky);
        Assert.Contains(c.Report.Issues, i => i.Code == LvlRfgCodes.Written);
    }

    /// <summary>
    /// A world of 16 units: root 0 (x 0..8) empty; root 1 (x 8..16) holds a 4-unit cube at (8, 0, 0) split down to
    /// 1-unit solid cubes. They are all solid, so nothing changes shape at any detail level. The wall they show to the
    /// empty root (their -X faces at x = 8) is painted <paramref name="painted"/>; the -X faces inside the block, which
    /// the game never draws, keep texture 1 (what new geometry gets).
    /// </summary>
    private static OgzTestWriter PaintedWall(ushort painted)
    {
        var w = new OgzTestWriter { WorldSize = 16 };
        w.Leaf(E);
        w.Branch();                       // root 1
        w.Branch();                       // its child 0: x 8..12, y 0..4, z 0..4
        for (int j = 0; j < 8; j++)
        {
            w.Branch();                   // 2-unit cubes
            for (int k = 0; k < 8; k++)
            {
                int x = 8 + (j & 1) * 2 + (k & 1);
                w.Leaf(S, null, [(ushort)(x == 8 ? painted : 1), 1, 1, 1, 1, 1]);
            }
        }
        for (int i = 1; i < 8; i++) w.Leaf(S); // the rest of root 1
        for (int i = 2; i < 8; i++) w.Leaf(S); // roots 2..7
        return w;
    }

    /// <summary>
    /// At detail levels above 1 a collapsed solid cube's side takes the texture its small cubes show on that side, not
    /// the faces hidden inside it, so a painted wall built of small cubes keeps its paint.
    /// </summary>
    [Fact]
    public void A_collapsed_solid_cube_keeps_the_texture_its_wall_shows()
    {
        var w = PaintedWall(5);
        static int Shown(OgzBrushPlan plan)
        {
            // the air box sides on x = 8 over y 0..4, z 0..4 show the wall
            var sides = plan.Boxes.Where(b => b.Hi[0] == 8 && b.Lo[1] < 4 && b.Lo[2] < 4).Select(b => b.Side[1]).Distinct().ToList();
            return Assert.Single(sides);
        }
        Assert.Equal(5, Shown(Plan(w, 1)));
        // the block is solid at every level: the same wall, so the same texture
        Assert.Equal(5, Shown(Plan(w, 4)));
    }

    /// <summary>
    /// Above the brush budget the LC105 warning may name a coarser detail level; converting at every level it names
    /// gives a group file (never a map that converts to nothing).
    /// </summary>
    [Fact]
    public void The_brush_budget_warning_names_no_detail_level_that_converts_to_nothing()
    {
        var w = Chequerboard();
        var p = CubeLevelConversion.PrepareOgz(w.Bytes(), "checker.ogz", new LvlConvertOptions(), []);
        var warning = Assert.Single(p.Issues, i => i.Code == LvlConvertCodes.CubeBrushBudget);
        foreach (int level in CubeConvertOptions.DetailLevels.Where(l => warning.Message.Contains($"Detail level {l} makes", StringComparison.Ordinal)))
        {
            var c = CubeLevelConversion.ConvertOgz(w.Bytes(), "checker.ogz", new LvlConvertOptions { Cube = new CubeConvertOptions { DetailLevel = level } }, []);
            Assert.True(c.HasOutput, $"the warning \"{warning.Message}\" names detail level {level}, which converts to nothing: {c.Report.Issues.FirstOrDefault(i => i.Severity == LvlIssueSeverity.Error)?.Message}");
        }
    }

    /// <summary>
    /// A map model's <c>.v3m</c> has the map's scale built in. Converting the same map again into the same folder at
    /// another scale (the Convert window then gives the new group file a free name, <c>room (2).rfg</c>) leaves the first
    /// group file's mesh as it was: the second mesh gets a free name of its own.
    /// </summary>
    [Fact]
    public void Converting_again_at_another_scale_leaves_the_first_group_files_meshes_alone()
    {
        string root = Path.Combine(Path.GetTempPath(), "cairn-cube-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            void Add(string path, byte[] bytes)
            {
                string full = Path.Combine(root, path);
                Directory.CreateDirectory(Path.GetDirectoryName(full)!);
                File.WriteAllBytes(full, bytes);
            }
            Add("data/default_map_settings.cfg", "mmodel \"box\""u8.ToArray());
            Add("packages/models/box/tris.md2", CubeModelTestWriter.Triangle());
            var w = new OgzTestWriter { WorldSize = 16 };
            w.Leaf(E);
            for (int i = 1; i < 8; i++) w.Leaf(S);
            w.Entity(4, 4, 4, 2, 0, 0); // map model 0
            LvlConversion At(float scale) => CubeLevelConversion.ConvertOgz(w.Bytes(), "room.ogz", new LvlConvertOptions { Cube = new CubeConvertOptions { Scale = scale } }, [root]);

            // what the first conversion's group file is meant to use
            string alone = Path.Combine(root, "alone");
            var first = At(0.125f);
            first.WriteTo(Path.Combine(alone, "room.rfg"));
            string out1 = Path.Combine(root, "out");
            string main = first.WriteTo(Path.Combine(out1, "room.rfg"))[0];
            string mesh = Assert.Single(RfgReader.Read(File.ReadAllBytes(main), "room.rfg").Groups.SelectMany(g => g.Objects.AlpineMeshes)).MeshFile;
            byte[] meant = File.ReadAllBytes(Path.Combine(alone, mesh));

            // the same map again, twice the size, beside it
            At(0.25f).WriteTo(Path.Combine(out1, "room (2).rfg"));
            Assert.True(meant.AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(out1, mesh))), $"{mesh}, which room.rfg places, now holds the model at the second conversion's scale");
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    // ---------------------------------------------------------------- level information

    /// <summary>The level information text's lines.</summary>
    internal static string[] InfoLines(CubePrepared p)
    {
        Assert.NotNull(p.Info);
        Assert.EndsWith("\r\n", p.Info);
        Assert.DoesNotContain("\n", p.Info.Replace("\r\n", "", StringComparison.Ordinal), StringComparison.Ordinal);
        return p.Info.Split("\r\n");
    }

    /// <summary>
    /// Sunlight, ambient light, fog, sky and title come out as stored and converted, and a variable Cairn does not know
    /// is listed as stored under its heading. The sun direction pins the engines' convention: Sauerbraten's
    /// <c>setsunlightdir</c> (engine/lightmap.cpp; Tesseract's engine/light.cpp) sets <c>sunlightdir = vec(yaw, pitch)</c>,
    /// and shared/geom.h's <c>vec(yaw, pitch)</c> is (-sin yaw * cos pitch, cos yaw * cos pitch, sin pitch), the
    /// direction from the map towards the sun (surfaces facing it are lit; shadow rays are cast along it). Yaw 90 and
    /// pitch 45 point to the sun along map (-0.7071, 0, 0.7071), Red Faction (y, z, x) = (0, 0.7071, -0.7071).
    /// </summary>
    [Fact]
    public void The_level_information_lists_sun_ambient_fog_sky_and_every_variable()
    {
        var w = Roots(C(E), C(S), C(S), C(S), C(S), C(S), C(S), C(S))
            .StringVar("maptitle", "Test Map by Someone")
            .IntVar("sunlight", 0xFFE0C0)
            .IntVar("sunlightyaw", 90)
            .IntVar("sunlightpitch", 45)
            .FloatVar("sunlightscale", 1.5f)
            .IntVar("ambient", 40)
            .IntVar("skylight", 0x7EA6B5)
            .IntVar("fog", 2000)
            .IntVar("fogcolour", 0x102030)
            .StringVar("skybox", "skyboxes/test")
            .FloatVar("spinsky", 2.5f)
            .FloatVar("mysteryvar", 0.75f)
            .IntVar("lightprecision", 32);
        w.Entity(4, 4, 4, 1, 16, 255, 0, 0).Entity(4, 4, 6, 1, 0, 10, 20, 30).Entity(2, 2, 2, 3, 90, 1);
        var p = Prepare(w);
        var lines = InfoLines(p);
        Assert.Equal(CubeLevelInfo.Header("test.ogz"), lines[0]);
        Assert.Contains("Game: Sauerbraten, OCTA version 33", lines);
        Assert.Contains("Scale: 0.125 m per unit (the game's own scale)", lines);
        Assert.Contains($"Map point at the group file's origin: ({p.Space!.Centre.X}, {p.Space.Centre.Y}, {p.Space.Centre.Z}) (units: x, y, z, z up; the middle of the map's geometry)", lines);
        Assert.Contains("maptitle = \"Test Map by Someone\"", lines);
        Assert.Contains("sunlight = 0xFFE0C0 (RGB 255, 224, 192)", lines);
        Assert.Contains("sunlightyaw = 90 (degrees)", lines);
        Assert.Contains("sunlightpitch = 45 (degrees)", lines);
        Assert.Contains("sunlightscale = 1.5 (multiplies the sunlight colour)", lines);
        Assert.Contains("Direction to the sun, map axes (x, y, z): (-0.7071, 0, 0.7071)", lines);
        Assert.Contains("Direction to the sun, Red Faction axes (X, Y, Z): (0, 0.7071, -0.7071)", lines);
        Assert.Contains("Sunlight travels along, Red Faction axes (X, Y, Z): (0, -0.7071, 0.7071)", lines);
        Assert.Contains("ambient = 40 (a grey level: RGB 40, 40, 40)", lines);
        Assert.Contains("skylight = 0x7EA6B5 (RGB 126, 166, 181)", lines);
        Assert.Contains("fog = 2000 (units; 250 m at the scale used)", lines);
        Assert.Contains("fogcolour = 0x102030 (RGB 16, 32, 48)", lines);
        Assert.Contains("skybox = \"skyboxes/test\"", lines);
        Assert.Contains("spinsky = 2.5 (degrees per second)", lines);
        Assert.Contains("watercolour: not set (the game's default 0x144650, RGB 20, 70, 80)", lines);
        // the variables Cairn does not show above, as stored, in file order, after their heading
        int heading = Array.IndexOf(lines, "[Other map variables, as stored]");
        Assert.True(heading > 0);
        Assert.Equal(new[] { "mysteryvar = 0.75", "lightprecision = 32" }, lines.Skip(heading + 2).Take(2));
        Assert.Single(lines, l => l.StartsWith("sunlight =", StringComparison.Ordinal));
        // entities by kind, and what the conversion made
        Assert.Contains("light: 2", lines);
        Assert.Contains("playerstart: 1", lines);
        Assert.Contains($"Brushes: {p.Counts.Air} air, {p.Counts.Solid} solid, {p.Counts.Detail} detail ({p.Counts.Total} in all)", lines);
        Assert.Contains("Objects placed: 2 lights, 0 items, 1 respawn point, 0 push regions (jump pads), 0 triggers and 0 events (teleporters), 0 mesh objects (3 in all)", lines);
        // the report names the file
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeLevel && i.Severity == LvlIssueSeverity.Info && i.Message.Contains("test_info.txt", StringComparison.Ordinal));
    }

    [Fact]
    public void The_level_information_says_what_the_map_does_not_set()
    {
        var lines = InfoLines(Prepare(Roots(C(E), C(S), C(S), C(S), C(S), C(S), C(S), C(S))));
        Assert.Contains("maptitle: not set", lines);
        Assert.Contains("sunlight: not set (the game's default 0: no sunlight)", lines);
        Assert.Contains("sunlightyaw: not set (the game's default 0)", lines);
        Assert.Contains("sunlightpitch: not set (the game's default 90: the sun straight overhead)", lines);
        Assert.Contains("Direction to the sun, Red Faction axes (X, Y, Z): (0, 1, 0)", lines);
        Assert.Contains("ambient: not set (the game's default 0x191919, RGB 25, 25, 25)", lines);
        Assert.Contains("skylight: not set (the game's default 0: no sky light)", lines);
        Assert.Contains("fog: not set (the game's default 4,000 units, 500 m at the scale used)", lines);
        Assert.Contains("fogcolour: not set (the game's default 0x8099B3, RGB 128, 153, 179)", lines);
        Assert.Contains("skybox: not set (Sauerbraten draws its default, skyboxes/remus/sky01)", lines);
        int heading = Array.IndexOf(lines, "[Other map variables, as stored]");
        Assert.Equal("(none)", lines[heading + 2]);
        Assert.Contains("(none)", lines.SkipWhile(l => l != "[Entities in the map]"));
    }

    [Fact]
    public void Old_Sauerbraten_header_values_become_the_variables_the_game_makes_of_them()
    {
        var w = new OgzTestWriter { Version = 28, WorldSize = 16, Title = "Old" };
        w.Leaf(E);
        for (int i = 1; i < 8; i++) w.Leaf(S);
        var raw = w.Raw();
        // the old header (from byte 28): light precision, error and lod, ambient, water colour, blend map, lerp angle,
        // subdivision and its size, bump error, sky light, lava and waterfall colours
        BitConverter.GetBytes(32).CopyTo(raw, 28);
        raw[40] = 50;
        raw[41] = 1; raw[42] = 2; raw[43] = 3;
        raw[45] = 44; raw[47] = 4;
        raw[49] = 0x7E; raw[50] = 0xA6; raw[51] = 0xB5;
        var map = OgzReader.Read(OgzTestWriter.Gzip(raw), "old.ogz");
        Assert.Equal(new[] { "lightprecision", "lightlod", "ambient", "skylight", "watercolour", "waterfallcolour", "lavacolour", "lerpangle", "lerpsubdiv", "lerpsubdivsize", "maptitle" },
            map.Variables.Select(v => v.Name));
        Assert.Equal(50, map.Variable("ambient")!.Int);
        Assert.Equal(0x7EA6B5, map.Variable("skylight")!.Int);
        Assert.Equal(0x010203, map.Variable("watercolour")!.Int);
        Assert.Equal("Old", map.Title);
    }

    /// <summary>
    /// The level information file is Cairn's own: one there whose first line is its header is replaced; any other file
    /// of that name is never written over, the text then takes the next free name.
    /// </summary>
    [Fact]
    public void The_level_information_file_replaces_its_own_and_never_a_foreign_file()
    {
        string root = Path.Combine(Path.GetTempPath(), "cairn-cube-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            Directory.CreateDirectory(root);
            var w = Roots(C(E), C(S), C(S), C(S), C(S), C(S), C(S), C(S)).StringVar("maptitle", "First");
            var c = CubeLevelConversion.ConvertOgz(w.Bytes(), "room.ogz", null, []);
            string info = Path.Combine(root, "room_info.txt");
            string header = CubeLevelInfo.Header("room.ogz");

            // an older one of Cairn's own is replaced
            File.WriteAllText(info, header + "\r\nstale\r\n");
            Assert.Contains(info, c.PlannedFiles(Path.Combine(root, "room.rfg")));
            var written = c.WriteTo(Path.Combine(root, "room.rfg"));
            Assert.Contains(info, written);
            string text = File.ReadAllText(info);
            Assert.StartsWith(header + "\r\n", text, StringComparison.Ordinal);
            Assert.Contains("maptitle = \"First\"", text, StringComparison.Ordinal);

            // a file of the same name that is not Cairn's (nor the same map's) is left alone
            File.WriteAllText(info, "my own notes");
            string second = Path.Combine(root, "room_info_2.txt");
            Assert.Contains(second, c.PlannedFiles(Path.Combine(root, "room.rfg")));
            written = c.WriteTo(Path.Combine(root, "room.rfg"));
            Assert.Equal("my own notes", File.ReadAllText(info));
            Assert.Contains(second, written);
            Assert.DoesNotContain(info, written);
            Assert.StartsWith(header + "\r\n", File.ReadAllText(second), StringComparison.Ordinal);
            File.WriteAllText(Path.Combine(root, "room_info_3.txt"), "keep");

            // converting again replaces its own numbered file and still leaves the foreign one alone
            written = c.WriteTo(Path.Combine(root, "room.rfg"));
            Assert.Contains(second, written);
            Assert.Equal("my own notes", File.ReadAllText(info));
            Assert.Equal("keep", File.ReadAllText(Path.Combine(root, "room_info_3.txt")));
            Assert.Equal(CubeLevelInfo.Bytes(File.ReadAllText(second)), File.ReadAllBytes(second));

            // another map's text of the same name is foreign too
            File.Delete(second);
            File.WriteAllText(info, CubeLevelInfo.Header("other.ogz") + "\r\n");
            written = c.WriteTo(Path.Combine(root, "room.rfg"));
            Assert.Contains(second, written);
            Assert.Equal(CubeLevelInfo.Header("other.ogz") + "\r\n", File.ReadAllText(info));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}
