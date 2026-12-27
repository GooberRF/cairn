using Cairn.Lvl.Conversion;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;
using Cairn.Lvl.Writing;

namespace Cairn.Lvl.Tests;

/// <summary>
/// The <c>.cgz</c> conversion on tiny maps written in memory: each construct (air boxes and their texture rule, corners
/// and corner blocks, heightfields, trigger doors, tag clips, the sky, UVs, objects, the report) and the brush
/// invariants RED needs.
/// </summary>
public sealed class CgzConvertTests
{
    /// <summary>A cube as a test map writes it (solid by default, with the game's solid defaults).</summary>
    internal readonly record struct Sq(CgzCubeType Type, int Floor = 0, int Ceil = 16, int Wall = 2, int FloorTex = 3, int CeilTex = 4, int VDelta = 0, int Upper = 2, int Tag = 0)
    {
        public static Sq Solid(int wall = 2, int vdelta = 0) => new(CgzCubeType.Solid, Wall: wall, VDelta: vdelta);
        public static Sq Space(int floor = 0, int ceil = 8, int wall = 5, int ftex = 6, int ctex = 7, int upper = 5) => new(CgzCubeType.Space, floor, ceil, wall, ftex, ctex, 0, upper);
    }

    /// <summary>A map whose cube at (x, y) is <paramref name="at"/>(x, y), written record by record.</summary>
    internal static CgzTestWriter Grid(Func<int, int, Sq> at, int version = 9, string magic = "ACMP", int sizeFactor = 6)
    {
        var w = new CgzTestWriter { Magic = magic, Version = version, SizeFactor = sizeFactor };
        int n = 1 << sizeFactor;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var s = at(x, y);
                if (s.Type == CgzCubeType.Solid) w.Solid(s.Wall, s.VDelta);
                else w.Open((int)s.Type, s.Floor, s.Ceil, s.Wall, s.FloorTex, s.CeilTex, s.VDelta, s.Upper, s.Tag);
            }
        return w;
    }

    private static bool In(int x, int y, int x0, int y0, int x1, int y1) => x >= x0 && x < x1 && y >= y0 && y < y1;

    /// <summary>One room [x0, x1) x [y0, y1) of <paramref name="room"/> cubes in solid of wall texture <paramref name="wall"/>.</summary>
    private static CgzTestWriter Room(int x0, int y0, int x1, int y1, Sq room, int wall = 9, int version = 9, string magic = "ACMP") =>
        Grid((x, y) => In(x, y, x0, y0, x1, y1) ? room : Sq.Solid(wall), version, magic);

    private static CgzMap Read(CgzTestWriter w) => CgzReader.Read(w.Build(), "test.cgz");

    private static CgzBrushPlan Plan(CgzTestWriter w) => CgzBrushBuilder.Plan(Read(w));

    private static CubePrepared Prepare(CgzTestWriter w, CubeConvertOptions? cube = null) =>
        CubeLevelConversion.PrepareCgz(w.Build(), "test.cgz", new LvlConvertOptions { Cube = cube ?? new CubeConvertOptions() }, []);

    // ---------------------------------------------------------------- invariants

    /// <summary>
    /// Every brush passes <see cref="CubeConvertTests.CheckBrush"/> (closed, convex, planar, facing, at most 16 corners),
    /// and every world vertex is the lattice function's value for its lattice point, so shared corners are bit-identical.
    /// </summary>
    internal static void CheckLevel(RfLevel level, CubeSpace space)
    {
        var seen = new Dictionary<(long, long, long), Vector3>();
        double q = (double)space.MetresPerUnit / space.LatticePerUnit;
        long h = (long)space.WorldSize * space.LatticePerUnit / 2;
        foreach (var b in level.Brushes)
        {
            CubeConvertTests.CheckBrush(b);
            foreach (var v in b.Geometry.Vertices)
            {
                var w = b.Position + v;
                // .cgz: RF (X, Y, Z) = (-x, z, y), centred horizontally
                var key = (h - (long)Math.Round(w.X / q), (long)Math.Round(w.Z / q) + h, (long)Math.Round(w.Y / q));
                var exact = space.Vertex(key.Item1, key.Item2, key.Item3);
                Assert.True(BitConverter.SingleToInt32Bits(exact.X) == BitConverter.SingleToInt32Bits(w.X)
                    && BitConverter.SingleToInt32Bits(exact.Y) == BitConverter.SingleToInt32Bits(w.Y)
                    && BitConverter.SingleToInt32Bits(exact.Z) == BitConverter.SingleToInt32Bits(w.Z), $"a vertex {w} is not the lattice point's value {exact}");
                if (seen.TryGetValue(key, out var before)) Assert.Equal(before, w);
                else seen[key] = w;
            }
        }
    }

    /// <summary>The corners of a cell (cubes).</summary>
    private static (int X, int Y)[] Corners(CgzBrushPlan.AirCell c) => c.Shape switch
    {
        CgzBrushPlan.CellShape.Full => [(c.X, c.Y), (c.X + 1, c.Y), (c.X + 1, c.Y + 1), (c.X, c.Y + 1)],
        CgzBrushPlan.CellShape.LowXLowY => [(c.X, c.Y), (c.X + 1, c.Y), (c.X, c.Y + 1)],
        CgzBrushPlan.CellShape.HighXHighY => [(c.X + 1, c.Y), (c.X + 1, c.Y + 1), (c.X, c.Y + 1)],
        CgzBrushPlan.CellShape.HighXLowY => [(c.X, c.Y), (c.X + 1, c.Y), (c.X + 1, c.Y + 1)],
        _ => [(c.X, c.Y), (c.X + 1, c.Y + 1), (c.X, c.Y + 1)],
    };

    private static long Cross((int X, int Y) o, (int X, int Y) a, (int X, int Y) b) => (long)(a.X - o.X) * (b.Y - o.Y) - (long)(a.Y - o.Y) * (b.X - o.X);

    /// <summary>
    /// Every cell is in one air piece; every piece's footprint is strictly convex (counter-clockwise, no three corners on
    /// a line), holds its cells and has exactly their area, so the pieces are disjoint; its walls run around it end to
    /// end along its sides, at most 16; the carved volume, less the heightfield refill, is the open volume of the cells;
    /// every heightfield prism is convex.
    /// </summary>
    internal static void CheckAir(CgzBrushPlan plan)
    {
        var cells = new HashSet<CgzBrushPlan.AirCell>();
        foreach (var a in plan.Air)
        {
            var p = a.Points;
            int n = p.Length;
            Assert.InRange(n, 3, 8);
            for (int i = 0; i < n; i++) Assert.True(Cross(p[i], p[(i + 1) % n], p[(i + 2) % n]) > 0, $"an air piece's footprint is not strictly convex at {p[(i + 1) % n]}");
            long area2 = 0;
            for (int i = 0; i < n; i++) area2 += Cross((0, 0), p[i], p[(i + 1) % n]);
            Assert.Equal(area2, a.Cells.Sum(c => c.Shape == CgzBrushPlan.CellShape.Full ? 2L : 1L));
            foreach (var c in a.Cells)
            {
                Assert.True(cells.Add(c), $"cell {c} is in two air pieces");
                foreach (var q in Corners(c))
                    for (int i = 0; i < n; i++) Assert.True(Cross(p[i], p[(i + 1) % n], q) >= 0, $"cell {c} lies outside its air piece");
            }
            Assert.InRange(a.Walls.Length, n, RfgBrushBuilder.MaxFaceCorners);
            for (int i = 0; i < a.Walls.Length; i++)
            {
                var w = a.Walls[i];
                var next = a.Walls[(i + 1) % a.Walls.Length];
                Assert.Equal((w.X1, w.Y1), (next.X0, next.Y0));
                Assert.True(Enumerable.Range(0, n).Any(k => Cross(p[k], p[(k + 1) % n], (w.X0, w.Y0)) == 0 && Cross(p[k], p[(k + 1) % n], (w.X1, w.Y1)) == 0),
                    "a wall does not lie on a side of its air piece");
            }
        }
        Assert.Equal(0, plan.AirNotConvex);
        Assert.Equal(plan.Open6, plan.Carved6 - plan.Refill6);
        Assert.Equal(0, plan.RunsNotConvex);
    }

    /// <summary>
    /// The texture check: cell floors, ceilings and wall steps that show a texture when the cell is carved alone (the
    /// unmerged conversion) but show another texture, mirror or none in the plan; and cells not in exactly one piece.
    /// A wall step shows only where the cell across does not carve this cell's whole column.
    /// </summary>
    internal static int WrongTextures(CgzMap map, CgzBrushPlan plan)
    {
        (int Dx, int Dy)[] step8 = [(1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1)];
        var truth = CgzBrushBuilder.Cells(map);
        int wrong = 0;
        var pieceOf = new Dictionary<CgzBrushPlan.AirCell, CgzBrushPlan.AirPiece>();
        foreach (var p in plan.Air)
            foreach (var c in p.Cells)
                if (!pieceOf.TryAdd(c, p)) wrong++;
        var walls = new Dictionary<(int, int, int), (int Texture, int Mirror)>();
        foreach (var p in plan.Air)
            foreach (var w in p.Walls)
            {
                int d = Array.IndexOf(step8, (Math.Sign(w.X1 - w.X0), Math.Sign(w.Y1 - w.Y0)));
                int length = Math.Max(Math.Abs(w.X1 - w.X0), Math.Abs(w.Y1 - w.Y0));
                for (int i = 0; i < length; i++) walls[(w.X0 + i * step8[d].Dx, w.Y0 + i * step8[d].Dy, d)] = (w.Texture, w.Mirror);
            }
        var column = new Dictionary<(int, int, int), (int Bottom, int Top)>();
        foreach (var c in truth)
            foreach (var s in c.Walls) column[(s.X, s.Y, s.Dir)] = (c.Bottom, c.Top);
        foreach (var c in truth)
        {
            if (!pieceOf.TryGetValue(c.Cell, out var p))
            {
                wrong++;
                continue;
            }
            if (c.Floor >= 0 && p.Floor != c.Floor) wrong++;
            if (c.Ceiling >= 0 && p.Ceiling != c.Ceiling) wrong++;
            foreach (var s in c.Walls)
            {
                if (s.Texture < 0) continue;
                var (dx, dy) = step8[s.Dir];
                if (column.TryGetValue((s.X + dx, s.Y + dy, (s.Dir + 4) % 8), out var across) && across.Bottom <= c.Bottom && across.Top >= c.Top) continue;
                if (!walls.TryGetValue((s.X, s.Y, s.Dir), out var shown) || shown != (s.Texture, s.Mirror)) wrong++;
            }
        }
        return wrong;
    }

    private static CubeSpace Space(CgzMap map, float? scale = null) => new(map.Game, map.Grid.Size, scale ?? CubeConvertOptions.DefaultScale(map.Game), 4);

    /// <summary>The plan's air and textures, and every brush of the conversion, with and without split walls.</summary>
    private static void CheckAll(CgzTestWriter w)
    {
        var map = Read(w);
        foreach (bool split in new[] { false, true })
        {
            var plan = CgzBrushBuilder.Plan(map, split);
            CheckAir(plan);
            Assert.Equal(0, WrongTextures(map, plan));
            var p = Prepare(w, new CubeConvertOptions { SplitWalls = split });
            Assert.NotNull(p.Level);
            CheckLevel(p.Level!, Space(map));
        }
    }

    private static Vector3[] World(RfBrush b) => [.. b.Geometry.Vertices.Select(v => b.Position + v)];

    /// <summary>The texture of the wall face over the segment (x0, y0) to (x1, y1), in either direction.</summary>
    private static int WallTexture(CgzBrushPlan.AirPiece piece, int x0, int y0, int x1, int y1) =>
        piece.Walls.Single(w => (w.X0, w.Y0, w.X1, w.Y1) == (x0, y0, x1, y1) || (w.X0, w.Y0, w.X1, w.Y1) == (x1, y1, x0, y0)).Texture;

    /// <summary>The air piece holding the whole cell (x, y).</summary>
    private static CgzBrushPlan.AirPiece PieceAt(CgzBrushPlan plan, int x, int y) =>
        plan.Air.Single(a => a.Cells.Contains(new CgzBrushPlan.AirCell(x, y, CgzBrushPlan.CellShape.Full)));

    // ---------------------------------------------------------------- air pieces

    [Fact]
    public void One_open_room_is_one_air_box_walled_by_its_solid_neighbours()
    {
        var w = Room(10, 10, 20, 15, Sq.Space(0, 8), wall: 9);
        var plan = Plan(w);
        var box = Assert.Single(plan.Air);
        Assert.Equal([(10, 10), (20, 10), (20, 15), (10, 15)], box.Points);
        Assert.Equal((0, 32, 6, 7), (box.Bottom, box.Top, box.Floor, box.Ceiling));
        Assert.Equal([9, 9, 9, 9], box.Walls.Select(x => x.Texture));
        Assert.Equal(0, plan.CornerCells);
        Assert.Empty(plan.Prisms);
        CheckAir(plan);

        var p = Prepare(w);
        var air = Assert.Single(p.Level!.Brushes);
        Assert.True(air.IsAir);
        Assert.Equal(6, air.Geometry.Faces.Length);
        Assert.Equal(new CubeBrushCounts(1, 0, 0), p.Counts);
        CheckLevel(p.Level, Space(Read(w)));
        // 10 x 5 cubes, 8 high, at 0.375 m: x is RF -X, y is RF Z, height RF Y
        var v = World(air);
        Assert.Equal(3.75f, v.Max(q => q.X) - v.Min(q => q.X));
        Assert.Equal(1.875f, v.Max(q => q.Z) - v.Min(q => q.Z));
        Assert.Equal(3f, v.Max(q => q.Y) - v.Min(q => q.Y));
    }

    [Fact]
    public void Squares_join_while_heights_and_textures_stay_one()
    {
        // two floor heights: two boxes
        Assert.Equal(2, Plan(Grid((x, y) => In(x, y, 10, 10, 20, 15) ? Sq.Space(x < 15 ? 0 : 2, 8) : Sq.Solid(9))).Air.Count);
        // two floor textures: two boxes
        Assert.Equal(2, Plan(Grid((x, y) => In(x, y, 10, 10, 20, 15) ? Sq.Space(ftex: x < 15 ? 6 : 8) : Sq.Solid(9))).Air.Count);
        // the -y wall changes texture half way: the boxes split there
        var w = Grid((x, y) => In(x, y, 10, 10, 20, 15) ? Sq.Space() : Sq.Solid(y == 9 && x >= 15 ? 11 : 9));
        var split = Plan(w);
        Assert.Equal(2, split.Air.Count);
        Assert.Equal([9, 11], split.Air.Select(b => b.Walls.Single(x => x.Y0 == 10 && x.Y1 == 10).Texture).Order());
        CheckAir(split);
        // with split walls: one box whose -y side is two faces
        var one = CgzBrushBuilder.Plan(Read(w), splitWalls: true);
        var box = Assert.Single(one.Air);
        Assert.Equal(1, one.SplitSides);
        Assert.Equal((9, 11), (WallTexture(box, 10, 10, 15, 10), WallTexture(box, 15, 10, 20, 10)));
        CheckAll(w);
    }

    [Fact]
    public void A_side_shows_the_neighbours_lower_wall_or_else_its_upper_wall()
    {
        // room A (x 10..14) floor 0, ceiling 8; room B (x 15..19) floor 2: A sees B's lower wall (texture 11)
        Sq b = new(CgzCubeType.Space, 2, 8, 11, 6, 7, 0, 12);
        var lower = Plan(Grid((x, y) => In(x, y, 10, 10, 15, 15) ? Sq.Space(0, 8) : In(x, y, 15, 10, 20, 15) ? b : Sq.Solid(9)));
        Assert.Equal(11, WallTexture(PieceAt(lower, 10, 10), 15, 10, 15, 15));
        Assert.Equal(0, lower.SideConflicts);
        // B's ceiling lower too (6): A also sees its upper wall (12); the lower one is kept and the conflict counted
        var both = Plan(Grid((x, y) => In(x, y, 10, 10, 15, 15) ? Sq.Space(0, 8) : In(x, y, 15, 10, 20, 15) ? b with { Ceil = 6 } : Sq.Solid(9)));
        Assert.Equal(11, WallTexture(PieceAt(both, 10, 10), 15, 10, 15, 15));
        Assert.Equal(5, both.SideConflicts);
        // only the upper wall: B's floor 0, ceiling 6
        var upper = Plan(Grid((x, y) => In(x, y, 10, 10, 15, 15) ? Sq.Space(0, 8) : In(x, y, 15, 10, 20, 15) ? b with { Floor = 0, Ceil = 6 } : Sq.Solid(9)));
        Assert.Equal(12, WallTexture(PieceAt(upper, 10, 10), 15, 10, 15, 15));
        CheckAir(both);
    }

    // ---------------------------------------------------------------- corners

    [Fact]
    public void A_corner_cube_is_cut_on_its_diagonal_and_joins_the_room_with_the_diagonal_from_the_solid_side()
    {
        // the corner at (10, 10) has solid to -x (wall 9) and -y (wall 13): its open half faces +x +y
        var w = Grid((x, y) => x == 10 && y == 10 ? new Sq(CgzCubeType.Corner, 0, 8, 5, 6, 7, 0, 5)
            : In(x, y, 10, 10, 20, 20) ? Sq.Space(0, 8) : Sq.Solid(y == 9 ? 13 : 9));
        var plan = Plan(w);
        Assert.Equal(1, plan.CornerCells);
        Assert.Equal(1, plan.CornerBlocks[1]);
        // the room less the corner's solid half is convex: one air brush, a pentagon
        var room = Assert.Single(plan.Air);
        Assert.Equal([(10, 11), (10, 20), (11, 10), (20, 10), (20, 20)], room.Points.Order());
        Assert.Equal((0, 32), (room.Bottom, room.Top));
        // the diagonal takes the solid -y neighbour's wall and runs u against x (the game draws it from x + 1)
        var diagonal = room.Walls.Single(x => x.X0 != x.X1 && x.Y0 != x.Y1);
        Assert.Equal((13, 21), (diagonal.Texture, diagonal.Mirror));
        CheckAll(w);
        var p = Prepare(w);
        var brush = Assert.Single(p.Level!.Brushes);
        Assert.True(brush.IsAir);
        Assert.Equal(7, brush.Geometry.Faces.Length);
    }

    [Fact]
    public void An_aligned_block_of_corners_is_one_diagonal()
    {
        var w = Grid((x, y) => In(x, y, 10, 10, 12, 12) ? new Sq(CgzCubeType.Corner, 0, 8, 5, 6, 7, 0, 5)
            : In(x, y, 10, 10, 20, 20) ? Sq.Space(0, 8) : Sq.Solid(9));
        var plan = Plan(w);
        Assert.Equal(1, plan.CornerBlocks[2]);
        // the block's open half: a whole cell and two halves along one diagonal from (12, 10) to (10, 12)
        Assert.Equal(3, plan.CornerCells);
        var room = Assert.Single(plan.Air);
        var diagonal = room.Walls.Single(x => x.X0 != x.X1 && x.Y0 != x.Y1);
        Assert.Equal([(10, 12), (12, 10)], new[] { (diagonal.X0, diagonal.Y0), (diagonal.X1, diagonal.Y1) }.Order());
        CheckAll(w);
    }

    [Fact]
    public void A_corner_between_open_cubes_is_cut_in_two_halves()
    {
        var w = Grid((x, y) => x == 14 && y == 14 ? new Sq(CgzCubeType.Corner, 0, 8, 5, 6, 7, 0, 5)
            : In(x, y, 10, 10, 20, 20) ? Sq.Space(0, 8) : Sq.Solid(9));
        var plan = Plan(w);
        Assert.Equal(2, plan.CornerCells);
        Assert.Equal(0, plan.CornerHoles);
        CheckAll(w);
    }

    [Fact]
    public void A_corner_with_one_solid_side_is_left_solid_as_the_games_leave_it_floorless()
    {
        // solid to -x only: neither diagonal case applies
        var w = Grid((x, y) => x == 10 && y == 12 ? new Sq(CgzCubeType.Corner, 0, 8, 5, 6, 7, 0, 5)
            : In(x, y, 10, 10, 20, 20) ? Sq.Space(0, 8) : Sq.Solid(9));
        var plan = Plan(w);
        Assert.Equal(0, plan.CornerCells);
        Assert.Equal(1, plan.CornerHoles);
        Assert.DoesNotContain(plan.Air, a => a.Cells.Any(c => (c.X, c.Y) == (10, 12)));
        CheckAll(w);
    }

    // ---------------------------------------------------------------- joined shapes

    /// <summary>
    /// A room x, y 10..29 cut by a straight diagonal wall of single corner cubes on y - x = 5 (solid above it); with
    /// <paramref name="mirrored"/> the wall runs on x - y = 5 instead (solid below it), a diagonal the games draw from
    /// its larger x, so each corner's texture restarts. The solid's wall texture is <paramref name="wall"/>(x, y).
    /// </summary>
    private static CgzTestWriter Diagonal(bool mirrored, Func<int, int, int> wall) => Grid((x, y) =>
    {
        if (!In(x, y, 10, 10, 30, 30)) return Sq.Solid(wall(x, y));
        int d = mirrored ? x - y : y - x;
        return d == 5 ? new Sq(CgzCubeType.Corner, 0, 8, 5, 6, 7, 0, 5) : d > 5 ? Sq.Solid(wall(x, y)) : Sq.Space(0, 8);
    });

    [Fact]
    public void A_long_diagonal_wall_is_one_face_of_one_air_brush()
    {
        var w = Diagonal(false, (_, _) => 9);
        var plan = Plan(w);
        Assert.Equal(15, plan.CornerBlocks[1]);
        // the room less everything above the diagonal is convex: one brush, its diagonal side one face
        var room = Assert.Single(plan.Air);
        var diagonal = room.Walls.Single(x => x.X0 != x.X1 && x.Y0 != x.Y1);
        Assert.Equal([(10, 15), (25, 30)], new[] { (diagonal.X0, diagonal.Y0), (diagonal.X1, diagonal.Y1) }.Order());
        Assert.Equal(0, diagonal.Mirror);
        CheckAll(w);
    }

    [Fact]
    public void A_diagonal_the_games_draw_from_its_larger_x_keeps_one_face_per_corner()
    {
        // u restarts at every corner, so one face cannot carry the run: one brush per corner row, or with split walls
        // one face per corner on as few brushes as the 16 corners a face may have allow
        var w = Diagonal(true, (_, _) => 9);
        var plan = Plan(w);
        Assert.All(plan.Air.SelectMany(a => a.Walls).Where(x => x.X0 != x.X1 && x.Y0 != x.Y1), x => Assert.Equal(1, Math.Abs(x.X1 - x.X0)));
        Assert.Equal(15, plan.Air.SelectMany(a => a.Walls).Count(x => x.X0 != x.X1 && x.Y0 != x.Y1));
        var split = CgzBrushBuilder.Plan(Read(w), splitWalls: true);
        Assert.InRange(split.Air.Count, 1, 2);
        Assert.True(split.Air.Count < plan.Air.Count);
        CheckAll(w);
    }

    [Fact]
    public void A_diagonal_wall_that_changes_texture_splits_there()
    {
        // the diagonal's texture comes from the solid +y neighbour: 11 up to y 21, 12 from y 22
        var w = Diagonal(false, (_, y) => y < 22 ? 11 : 12);
        var plan = Plan(w);
        // no face of the diagonal shows both textures: the brushes stop where the texture changes
        Assert.Equal([11, 12], plan.Air.SelectMany(a => a.Walls).Where(x => x.X0 != x.X1 && x.Y0 != x.Y1).Select(x => x.Texture).Distinct().Order());
        Assert.True(plan.Air.Count >= 2);
        // with split walls: one brush whose diagonal side is two faces
        var split = CgzBrushBuilder.Plan(Read(w), splitWalls: true);
        var room = Assert.Single(split.Air);
        Assert.Equal([11, 12], room.Walls.Where(x => x.X0 != x.X1 && x.Y0 != x.Y1).Select(x => x.Texture).Order());
        CheckAll(w);
    }

    [Fact]
    public void An_L_shaped_room_is_two_brushes_and_a_ring_four()
    {
        var l = Grid((x, y) => In(x, y, 10, 10, 30, 20) || In(x, y, 10, 20, 20, 30) ? Sq.Space(0, 8) : Sq.Solid(9));
        Assert.Equal(2, Plan(l).Air.Count);
        CheckAll(l);
        var ring = Grid((x, y) => In(x, y, 10, 10, 30, 30) && !In(x, y, 15, 15, 25, 25) ? Sq.Space(0, 8) : Sq.Solid(9));
        Assert.Equal(4, Plan(ring).Air.Count);
        CheckAll(ring);
    }

    // ---------------------------------------------------------------- heightfields

    private static CgzTestWriter Slope(CgzCubeType type)
    {
        // squares x 10..14 of rows y 10..12 drop their floor (or raise their ceiling) by one cube per cube along x
        return Grid((x, y) =>
        {
            int vdelta = x >= 10 && x <= 15 && y >= 10 && y <= 13 ? 4 * (x - 10) : 0;
            if (In(x, y, 10, 10, 15, 13)) return new Sq(type, 0, 8, 5, 6, 7, vdelta, 5);
            if (In(x, y, 8, 10, 18, 13)) return Sq.Space(0, 8) with { VDelta = vdelta };
            return Sq.Solid(9, vdelta);
        });
    }

    [Theory]
    [InlineData(CgzCubeType.FloorHeightfield)]
    [InlineData(CgzCubeType.CeilingHeightfield)]
    public void A_heightfield_slope_on_one_plane_is_refilled_by_one_solid_prism(CgzCubeType type)
    {
        var w = Slope(type);
        var plan = Plan(w);
        Assert.Equal(15, plan.HeightfieldSquares);
        // one plane over three rows of five squares (thirty triangles)
        var prism = Assert.Single(plan.Prisms);
        Assert.Equal(30, prism.Triangles.Count);
        Assert.Equal(type == CgzCubeType.CeilingHeightfield, prism.Ceiling);
        CheckAll(w);
        var p = Prepare(w);
        Assert.Equal(1, p.Counts.Solid);
        // air first, then the solid prisms
        Assert.True(p.Level!.Brushes.Take(p.Counts.Air).All(b => b.IsAir));
        Assert.True(p.Level.Brushes.Skip(p.Counts.Air).All(b => !b.IsAir && !b.IsDetail));
        CheckLevel(p.Level, Space(Read(w)));
        // a floor prism: the slope on top (texture 6), from the lowest carve level up; each prism is a five-sided wedge
        var solid = p.Level.Brushes[^1];
        Assert.Equal(5, solid.Geometry.Faces.Length);
    }

    [Fact]
    public void A_flat_heightfield_triangle_needs_no_prism()
    {
        // one floor heightfield square with only its +x+y corner lowered: both triangles hold that corner, so both slope (two planes)
        var w = Grid((x, y) =>
        {
            if (x == 12 && y == 12) return new Sq(CgzCubeType.FloorHeightfield, 0, 8, 5, 6, 7, 0, 5);
            int vdelta = x == 13 && y == 13 ? 8 : 0;
            return In(x, y, 10, 10, 15, 15) ? Sq.Space(0, 8) with { VDelta = vdelta } : Sq.Solid(9, vdelta);
        });
        var plan = Plan(w);
        Assert.Equal(2, plan.Prisms.Count);
        // every corner lowered but (x+1, y): floors split on (x,y)-(x+1,y+1), so (x,y),(x+1,y+1),(x,y+1) lies flat at the
        // carve level (no prism) and (x,y),(x+1,y),(x+1,y+1) rises to (x+1, y)
        var one = Plan(Grid((x, y) =>
        {
            int vdelta = (x, y) is (12, 12) or (13, 13) or (12, 13) ? 8 : 0;
            if (x == 12 && y == 12) return new Sq(CgzCubeType.FloorHeightfield, 0, 8, 5, 6, 7, vdelta, 5);
            return In(x, y, 10, 10, 15, 15) ? Sq.Space(0, 8) with { VDelta = vdelta } : Sq.Solid(9, vdelta);
        }));
        var only = Assert.Single(one.Prisms);
        Assert.Single(only.Triangles);
        CheckAir(one);
        CheckAir(plan);
        // all four corners lowered alike: a flat floor lower down, carved, no prism
        var flat = Plan(Grid((x, y) =>
        {
            if (x == 12 && y == 12) return new Sq(CgzCubeType.FloorHeightfield, 0, 8, 5, 6, 7, 8, 5);
            int vdelta = x is 12 or 13 && y is 12 or 13 ? 8 : 0;
            return In(x, y, 10, 10, 15, 15) ? Sq.Space(0, 8) with { VDelta = vdelta } : Sq.Solid(9, vdelta);
        }));
        Assert.Empty(flat.Prisms);
        Assert.Contains(flat.Air, b => b.Bottom == -8);
        CheckAir(flat);
    }

    /// <summary>
    /// A floor heightfield ramp over x 10..15, y 10..13 falling one cube per cube in direction (dx, dy), in a room x
    /// 8..17, y 8..15; with <paramref name="diagonal"/> a straight wall of corner cubes on y - x = 3 cuts its high-y,
    /// low-x side (solid beyond it).
    /// </summary>
    private static CgzTestWriter Ramp(int dx, int dy, bool diagonal = false) => Grid((x, y) =>
    {
        // the vdelta of the vertex (x, y): how far it lies down the slope from the ramp's high edge
        int along = dx > 0 ? x - 10 : dx < 0 ? 16 - x : dy > 0 ? y - 10 : 14 - y;
        int vdelta = x >= 10 && x <= 16 && y >= 10 && y <= 14 ? 4 * along : 0;
        Sq s = !In(x, y, 8, 8, 18, 16) || (diagonal && y - x > 3) ? Sq.Solid(9)
            : diagonal && y - x == 3 ? new Sq(CgzCubeType.Corner, 0, 8, 5, 6, 7, 0, 5)
            : In(x, y, 10, 10, 16, 14) ? new Sq(CgzCubeType.FloorHeightfield, 0, 8, 5, 6, 7, 0, 5)
            : Sq.Space(0, 8);
        return s with { VDelta = vdelta };
    });

    [Theory]
    [InlineData(1, 0)]
    [InlineData(-1, 0)]
    [InlineData(0, 1)]
    [InlineData(0, -1)]
    public void A_ramp_is_one_solid_prism_whichever_way_it_falls(int dx, int dy)
    {
        var w = Ramp(dx, dy);
        var prism = Assert.Single(Plan(w).Prisms);
        Assert.Equal(2 * 6 * 4, prism.Triangles.Count);
        CheckAll(w);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, -1)]
    public void A_ramp_meeting_a_diagonal_wall_keeps_every_invariant(int dx, int dy)
    {
        var w = Ramp(dx, dy, diagonal: true);
        var plan = Plan(w);
        Assert.NotEmpty(plan.Prisms);
        Assert.True(plan.CornerCells > 0);
        Assert.Equal(0, plan.CornerHoles);
        CheckAll(w);
    }

    // ---------------------------------------------------------------- cube kinds

    [Fact]
    public void Cube_1_trigger_doors_semisolid_cubes_and_the_border_are_solid()
    {
        // a door (tag 3) across the room at x = 15, a SEMISOLID cube, and an open cube in the border
        var w = Grid((x, y) =>
            x == 15 && In(x, y, 10, 10, 20, 15) ? Sq.Space() with { Tag = 3 }
            : x == 12 && y == 12 ? new Sq(CgzCubeType.SemiSolid, 0, 8, 5, 6, 7)
            : In(x, y, 10, 10, 20, 15) ? Sq.Space()
            : x == 1 && y == 30 ? Sq.Space()
            : Sq.Solid(9), version: 5, magic: "CUBE");
        var map = Read(w);
        Assert.Equal(CubeGame.Cube1, map.Game);
        var plan = CgzBrushBuilder.Plan(map);
        Assert.Equal(5, plan.TriggerDoors);
        Assert.Equal(1, plan.SemiSolid);
        Assert.Equal(1, plan.BorderOpen);
        Assert.Equal(5 * 5 - 1 + 4 * 5, plan.OpenSquares);
        Assert.DoesNotContain(plan.Air.SelectMany(b => b.Cells), c => c.X == 15 || c.X < 2);
        CheckAll(w);
        var p = Prepare(w);
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeGeometry && i.Message.Contains("5 trigger door cubes", StringComparison.Ordinal));
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeGeometry && i.Message.Contains("SEMISOLID", StringComparison.Ordinal));
        // an AssaultCube map's tag is not a door
        Assert.Equal(0, Plan(Grid((x, y) => In(x, y, 10, 10, 20, 15) ? Sq.Space() with { Tag = x == 15 ? 3 : 0 } : Sq.Solid(9), version: 9)).TriggerDoors);
    }

    [Fact]
    public void AssaultCube_1_3_tag_clips_are_counted_and_not_built()
    {
        var w = Grid((x, y) => In(x, y, 10, 10, 20, 15) ? Sq.Space() with { Tag = x == 12 ? 0x40 : x == 13 ? 0x80 : 0 } : Sq.Solid(9), version: 10);
        var plan = Plan(w);
        Assert.Equal(5, plan.ClipCubes);
        Assert.Equal(5, plan.PlayerClipCubes);
        Assert.Single(plan.Air);
        var p = Prepare(w);
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeMaterials && i.Message.StartsWith("Tag clips", StringComparison.Ordinal));
    }

    [Fact]
    public void Faces_with_the_sky_texture_are_invisible_without_show_sky()
    {
        var w = Room(10, 10, 20, 15, Sq.Space(0, 8, ctex: 0));
        var p = Prepare(w);
        var air = Assert.Single(p.Level!.Brushes);
        var sky = Assert.Single(air.Geometry.Faces, f => air.Geometry.TextureOf(f) == CubeTextureSet.SkyTexture);
        Assert.All(air.Geometry.Faces, f => Assert.Equal(RfFaceFlags.None, f.Flags));
        // the ceiling: all its corners at the top
        var v = World(air);
        Assert.All(sky.Corners, c => Assert.Equal(v.Max(q => q.Y), v[c.Vertex].Y));
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeSky && i.Message.Contains("1 face where the map shows the sky is textured sld_invisible01.tga", StringComparison.Ordinal));
    }

    /// <summary>
    /// The sky's faces name <c>sld_invisible01.tga</c>, a stock texture: the sky's own image is not written beside the
    /// group file or counted among the textures, and a map's own image of that name gets another name.
    /// </summary>
    [Fact]
    public void The_sky_texture_is_stock_and_never_copied_or_taken()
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
            static byte[] Image(byte grey)
            {
                var image = new Formats.Imaging.BgraImage(2, 2);
                for (int i = 0; i < image.Pixels.Length; i++) image.Pixels[i] = i % 4 == 3 ? (byte)255 : grey;
                return Formats.Imaging.TgaWriter.Write(image, false);
            }
            // Cube 1: slot 0 the sky, 1 a wall whose image has the stock texture's name, 2 the floor
            Add("data/default_map_settings.cfg", "texturereset\ntexture 0 sky.tga\ntexture 0 sld_invisible01.tga\ntexture 0 floor.tga"u8.ToArray());
            Add("packages/sky.tga", Image(10));
            Add("packages/sld_invisible01.tga", Image(60));
            Add("packages/floor.tga", Image(200));
            var room = new Sq(CgzCubeType.Space, 0, 8, 1, 2, 0, 0, 1);
            byte[] map = Grid((x, y) => In(x, y, 10, 10, 20, 15) ? room : Sq.Solid(1), version: 5, magic: "CUBE").Build();
            var p = CubeLevelConversion.PrepareCgz(map, "sky.cgz", new LvlConvertOptions(), [root]);
            var air = Assert.Single(p.Level!.Brushes);
            Assert.Single(air.Geometry.Faces, f => air.Geometry.TextureOf(f) == CubeTextureSet.SkyTexture);
            Assert.Equal(4, air.Geometry.Faces.Count(f => air.Geometry.TextureOf(f) == "sld_invisible01_2.tga"));
            Assert.All(air.Geometry.Faces, f => Assert.Equal(RfFaceFlags.None, f.Flags));
            Assert.Equal(["floor.tga", "sld_invisible01_2.tga"], p.SideFiles.Select(s => s.FileName).Order(StringComparer.Ordinal));
            Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeTextures && i.Message.StartsWith("Textures: 2 texture names used", StringComparison.Ordinal));
            Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeTextures && i.Message.Contains("sld_invisible01.tga → sld_invisible01_2.tga", StringComparison.Ordinal));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Water_below_the_floors_is_reported_and_not_converted()
    {
        var w = new CgzTestWriter { Version = 9, WaterLevel = 2 };
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
                if (In(x, y, 10, 10, 20, 15)) w.Open(4, 0, 8, 5, 6, 7, 0, 5);
                else w.Solid(9);
        var p = Prepare(w);
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeMaterials && i.Message.Contains("50 open squares", StringComparison.Ordinal));
    }

    // ---------------------------------------------------------------- UVs and textures

    [Fact]
    public void Uvs_follow_the_games_32_texels_per_cube()
    {
        var plain = new CubeFaceTexture(5, 5, "x.png", 1, 0, 0, 0, CubeTextureSource.Slot);
        Assert.Equal(new Vector2(3 * 32 / 256f, -2 * 32 / 128f), CubeUv.Cgz(3, -2, plain, 256, 128));
        // an AssaultCube slot of scale 2 doubles the texels per cube
        Assert.Equal(new Vector2(3 * 64 / 256f, 1 * 64 / 256f), CubeUv.Cgz(3, 1, plain with { Scale = 2 }, 256, 256));

        // without an install the textures are named by index and the UVs assume 256-pixel images
        var w = Room(10, 10, 20, 15, Sq.Space(0, 8));
        var p = Prepare(w);
        var air = p.Level!.Brushes[0];
        Assert.Contains("cube_6.tga", air.Geometry.Textures);
        const double q = 0.375;
        int walls = 0;
        foreach (var f in air.Geometry.Faces)
        {
            string tex = air.Geometry.Textures[f.Texture];
            var corners = f.Corners.Select(c => (Map: (X: 32 - (air.Position + air.Geometry.Vertices[c.Vertex]).X / q, Y: (air.Position + air.Geometry.Vertices[c.Vertex]).Z / q + 32, Z: (air.Position + air.Geometry.Vertices[c.Vertex]).Y / q), c.Uv)).ToList();
            // a wall on an x edge has one x for all its corners
            bool onX = corners.All(c => Math.Abs(c.Map.X - corners[0].Map.X) < 1e-6);
            foreach (var (m, uv) in corners)
            {
                if (tex == "cube_6.tga")
                {
                    // the floor: u from x, v from y
                    Assert.Equal(m.X * 32 / 256, uv.X, 5);
                    Assert.Equal(m.Y * 32 / 256, uv.Y, 5);
                }
                else if (tex == "cube_9.tga")
                {
                    // the walls: u along the wall, v from minus the height
                    Assert.Equal((onX ? m.Y : m.X) * 32 / 256, uv.X, 5);
                    Assert.Equal(-m.Z * 32 / 256, uv.Y, 5);
                }
            }
            if (tex == "cube_9.tga") walls++;
        }
        Assert.Equal(4, walls);
    }

    // ---------------------------------------------------------------- objects

    [Fact]
    public void AssaultCube_entities_become_lights_spawns_flags_and_items()
    {
        var w = Room(10, 10, 20, 15, Sq.Space(2, 10));
        // version 9 ids: 1 light, 2 playerstart, 6 health, 10 mapmodel, 12 ladder, 13 ctf flag
        w.Entity(12, 12, 6, 1, 16, 200)              // a white light of radius 16
         .Entity(13, 12, 9, 2, 90, 1)                // playerstart yaw 90, team 1 (RVSF)
         .Entity(14, 12, 7, 13, 0, 0)                // CLA flag
         .Entity(15, 12, 4, 6, 2)                    // health, 2 cubes above the floor
         .Entity(16, 12, 4, 12, 4)                   // ladder
         .Entity(17, 12, 4, 10, 45, 3, 1);           // map model 3, yaw 45, 1 above the floor
        var p = Prepare(w);
        var o = p.Level!.Objects;
        var light = Assert.Single(o.Lights);
        Assert.Equal(new Formats.Rfl.RflColor(200, 200, 200, 255), light.Color);
        Assert.Equal(6f, light.Range);
        CubeConvertTests.CheckSteadyLight(light, RfLightType.Omni);
        var space = Space(Read(w));
        Assert.Equal(space.Point(12, 12, 6), light.Position);
        var spawn = Assert.Single(o.RespawnPoints);
        Assert.True(spawn.BlueTeam);
        Assert.False(spawn.RedTeam);
        // on the floor (2), raised 1 m; yaw 90 faces +x, which is RF -X
        var lift = new Vector3(0, CubeLevelConversion.CgzObjectLift, 0);
        Assert.Equal(space.Point(13, 12, 2) + lift, spawn.Position);
        Assert.Equal(-1f, spawn.Orientation.Forward.X, 5);
        Assert.Equal(["flag_red", "Medical Kit"], o.Items.Select(i => i.ClassName));
        Assert.Equal(space.Point(14, 12, 2) + lift, o.Items[0].Position);
        Assert.Equal(space.Point(15, 12, 4) + lift, o.Items[1].Position);
        var model = Assert.Single(p.MapModels);
        Assert.Equal(3, model.Slot);
        Assert.Equal(45, model.Yaw);
        Assert.Equal(new Vector3(17, 12, 3), model.SourcePosition);
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeObjects && i.Message.Contains("1 ladder", StringComparison.Ordinal));
        Assert.All(o.All(), x => Assert.True(x.Uid > p.Level.Brushes.Length));
        Assert.Equal(0, Prepare(w, new CubeConvertOptions { Objects = LvlObjectKinds.None }).Level!.Objects.Count);
    }

    /// <summary>
    /// Every game's items (CTF flags included) and respawn points stand exactly 1 m (Red Faction metres, whatever the
    /// scale) above where the game shows them; lights and map models are not moved.
    /// </summary>
    [Theory]
    [InlineData(5, "CUBE", 2, 7, 0, 14)]   // Cube 1: playerstart, health, no flag, mapmodel
    [InlineData(9, "ACMP", 2, 6, 13, 10)]  // AssaultCube 1.2: playerstart, health, flag, mapmodel
    [InlineData(10, "ACMP", 2, 6, 13, 10)] // AssaultCube 1.3
    public void Items_flags_and_respawn_points_are_raised_one_metre(int version, string magic, int start, int health, int flag, int model)
    {
        var w = Room(10, 10, 20, 15, Sq.Space(2, 10), version: version, magic: magic);
        w.Entity(12, 12, 6, 1, 16, 200).Entity(13, 12, 9, start).Entity(15, 12, 4, health).Entity(17, 12, 4, model, 0, 3);
        if (flag != 0) w.Entity(14, 12, 7, flag, 0, 1);
        foreach (float? scale in new float?[] { null, 1f })
        {
            var p = Prepare(w, new CubeConvertOptions { Scale = scale });
            var o = p.Level!.Objects;
            var space = Space(Read(w), scale);
            var floor = space.Point(13, 12, 2);
            Assert.Equal(floor.Y + 1f, Assert.Single(o.RespawnPoints).Position.Y);
            Assert.Equal(space.Point(13, 12, 2) + new Vector3(0, 1f, 0), o.RespawnPoints[0].Position);
            Assert.Equal(space.Point(15, 12, 2) + new Vector3(0, 1f, 0), o.Items.Single(i => i.ClassName == "Medical Kit").Position);
            if (flag != 0) Assert.Equal(space.Point(14, 12, 2) + new Vector3(0, 1f, 0), o.Items.Single(i => i.ClassName == "flag_blue").Position);
            // not moved: the light at its stored height, the map model on the floor
            Assert.Equal(space.Point(12, 12, 6), Assert.Single(o.Lights).Position);
            CubeConvertTests.CheckSteadyLight(o.Lights[0], RfLightType.Omni);
            Assert.Equal(space.Point(17, 12, 2), Assert.Single(p.MapModels).Position);
            Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeObjects && i.Message.Contains("raised 1 m", StringComparison.Ordinal));
            CubeConvertTests.CheckScriptNames(o);
        }
    }

    [Fact]
    public void Cube_1_entities_keep_their_own_kinds_and_jump_pads_push()
    {
        var w = Room(10, 10, 20, 15, Sq.Space(0, 8), version: 5, magic: "CUBE");
        // Cube 1 ids: 1 light, 2 playerstart, 3 shells, 11 quad, 12 teleport, 15 monster, 17 jump pad
        w.Entity(12, 12, 4, 1, 8, 10, 20, 30)
         .Entity(13, 12, 4, 2, 180)
         .Entity(14, 12, 4, 3)
         .Entity(15, 12, 4, 11)
         .Entity(16, 12, 4, 12, 1)
         .Entity(17, 12, 4, 15)
         .Entity(18, 12, 4, 17, 50);
        var p = Prepare(w);
        var o = p.Level!.Objects;
        Assert.Equal(new Formats.Rfl.RflColor(10, 20, 30, 255), Assert.Single(o.Lights).Color);
        CubeConvertTests.CheckSteadyLight(o.Lights[0], RfLightType.Omni);
        var spawn = Assert.Single(o.RespawnPoints);
        Assert.True(spawn.RedTeam && spawn.BlueTeam);
        Assert.Equal(["10gauge_ammo", "Multi Damage Amplifier"], o.Items.Select(i => i.ClassName));
        var pad = Assert.Single(o.PushRegions);
        // the jump pad flag (0x40) and mass independent (0x01)
        Assert.Equal(0x41u, pad.Packed);
        Assert.Equal(1f, pad.Orientation.Forward.Y, 5);
        // 5 up against the jump's 1.7 that lifts 3.7 cubes, at 0.4375 m per cube
        Assert.Equal(5 / 1.7 * Math.Sqrt(2 * 9.8 * 3.7 * 0.4375), pad.Strength, 3);
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeObjects && i.Message.Contains("1 teleport (no teleport destination has its tag", StringComparison.Ordinal));
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeObjects && i.Message.Contains("1 monster", StringComparison.Ordinal));
        CubeConvertTests.CheckScriptNames(o);
    }

    /// <summary>
    /// The level information of an AssaultCube 1.3 map: the header's title, ambient light, water level and colour, the
    /// map info, and what its embedded config sets (fog, fog colour, sky, model shadow yaw, water colour). A Cube 1 map
    /// stores no ambient light or water colour, and an unset fog is the game's default.
    /// </summary>
    [Fact]
    public void The_level_information_lists_the_header_and_what_the_config_sets()
    {
        var w = new CgzTestWriter { Version = 10, Title = "Frost by Someone", Ambient = 0x30, WaterLevel = -25, WaterColor = [75, 75, 100, 178], Flags = CgzMap.AutoMapConfigFlag };
        w.Config("fog 250\nfogcolour 0x102030\nloadsky \"skies/test\"\nshadowyaw 30\nwatercolour 10 20 30\n").MapInfo("cc0", "a comment");
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
                if (In(x, y, 10, 10, 20, 15)) w.Open((int)CgzCubeType.Space, 0, 8, 5, 6, 7, 0, 5);
                else w.Solid(9);
        w.Entity(12, 12, 4, 1, 8, 10, 20, 30).Entity(13, 12, 4, 2, 0, 1);
        var p = Prepare(w);
        var lines = CubeConvertTests.InfoLines(p);
        Assert.Equal(CubeLevelInfo.Header("test.cgz"), lines[0]);
        Assert.Contains("Game: AssaultCube, ACMP version 10", lines);
        Assert.Contains("Scale: 0.375 m per cube (the game's own scale)", lines);
        Assert.Contains("A map point (x, y, z) is at Red Faction (X, Y, Z) = (-(x - 32) * 0.375, z * 0.375, (y - 32) * 0.375) m", lines);
        Assert.Contains("title = \"Frost by Someone\"", lines);
        Assert.Contains("licence (map info) = \"cc0\"", lines);
        Assert.Contains("comment (map info) = \"a comment\"", lines);
        Assert.Contains("Sunlight: not stored in this format (the game lights the grid from its light entities)", lines);
        Assert.Contains("shadowyaw = 30 (config: the direction models' drop shadows fall, degrees; not a light, not converted)", lines);
        Assert.Contains("ambient = 0x000030 (header; a grey level: RGB 48, 48, 48)", lines);
        Assert.Contains("skylight: not stored in this format", lines);
        Assert.Contains("fog = 250 (config; cubes: 93.75 m at the scale used)", lines);
        Assert.Contains("fogcolour = 0x102030 (config; RGB 16, 32, 48)", lines);
        Assert.Contains("loadsky = \"skies/test\" (config)", lines);
        Assert.Contains("Water level = -25 (header, tenths of a cube): -2.5 cubes; -0.9375 m in Red Faction height (Y) at the scale used; the game draws the surface 0.3 cubes lower", lines);
        Assert.Contains("Water colour = 75, 75, 100, 178 (header, RGBA 0-255)", lines);
        Assert.Contains("watercolour = 10 20 30 (config, as written)", lines);
        Assert.Contains("flags = 0x000001 (only the embedded config runs)", lines);
        Assert.Contains("light: 1", lines);
        Assert.Contains("playerstart: 1", lines);
        Assert.Contains($"Brushes: {p.Counts.Air} air, {p.Counts.Solid} solid, 0 detail ({p.Counts.Total} in all)", lines);
        Assert.Contains("Objects placed: 1 light, 0 items, 1 respawn point, 0 push regions (jump pads), 0 triggers and 0 events (teleporters), 0 mesh objects (2 in all)", lines);

        // AssaultCube's ambient 0 is the game's default
        Assert.Contains("ambient = 0 (header; the game's default: RGB 10, 10, 10)", CubeConvertTests.InfoLines(Prepare(Room(10, 10, 20, 15, Sq.Space()))));

        // Cube 1: no ambient light, sun or water colour; fog at the game's default
        var cube1 = CubeConvertTests.InfoLines(Prepare(Room(10, 10, 20, 15, Sq.Space(), version: 5, magic: "CUBE")));
        Assert.Contains("ambient: not stored in this format", cube1);
        Assert.Contains("fog: not set by the configs (the game's default each map: 180 cubes, 78.75 m at the scale used)", cube1);
        Assert.Contains("fogcolour: not set by the configs (the game's default each map: 0x8099B3, RGB 128, 153, 179)", cube1);
        Assert.Contains("loadsky: not set by the configs", cube1);
        Assert.Contains("Water level = -100000 (header, cubes) (below every floor the grid can hold: no water)", cube1);
        Assert.Contains("Water colour: not stored in this format", cube1);
        Assert.DoesNotContain(cube1, l => l.StartsWith("shadowyaw", StringComparison.Ordinal));
    }

    // ---------------------------------------------------------------- the group file and the report

    private static CgzTestWriter Mixed() => Grid((x, y) =>
    {
        int vdelta = x >= 30 && x <= 35 && y >= 10 && y <= 13 ? 2 * (35 - x) + (y - 10) : 0;
        if (x == 10 && y == 10) return new Sq(CgzCubeType.Corner, 0, 8, 5, 6, 7, 0, 5);
        if (In(x, y, 12, 12, 14, 14)) return new Sq(CgzCubeType.Corner, 1, 7, 5, 6, 7, 0, 5);
        if (In(x, y, 30, 10, 35, 13)) return new Sq(CgzCubeType.FloorHeightfield, 0, 8, 5, 8, 7, vdelta, 5);
        if (In(x, y, 30, 13, 35, 16)) return new Sq(CgzCubeType.CeilingHeightfield, 0, 8, 5, 6, 0, vdelta, 5);
        if (In(x, y, 10, 10, 40, 20)) return Sq.Space((x / 7) % 3, 8 + (y / 5) % 2, 5 + x % 2, 6, 7, 5);
        return Sq.Solid(9 + y % 3, vdelta);
    });

    [Fact]
    public void A_mixed_map_keeps_every_invariant()
    {
        var w = Mixed();
        var plan = Plan(w);
        Assert.True(plan.CornerCells > 0);
        Assert.NotEmpty(plan.Prisms);
        CheckAll(w);
    }

    [Fact]
    public void The_group_file_is_deterministic_and_reads_back()
    {
        var w = Mixed();
        w.Entity(20, 15, 4, 1, 16, 255).Entity(21, 15, 4, 2, 0, 0);
        byte[] Bytes()
        {
            var c = CubeLevelConversion.ConvertCgz(w.Build(), "mixed.cgz", null, []);
            Assert.True(c.HasOutput, c.Report.ToText());
            return RfgWriter.Write((RfGroupFile)c.Output!, new RfgWriteOptions { Version = RfgReader.AlpineVersion }).Bytes;
        }
        var first = Bytes();
        Assert.Equal(first, Bytes());

        var prepared = Prepare(w);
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
            Assert.Equal(a.Geometry.Vertices.Length, b.Geometry.Vertices.Length);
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
            CubeConvertTests.CheckBrush(b);
        }
        Assert.Equal(2, read.Groups.Sum(g => g.Objects.Count));
        // the script names survive the group file
        Assert.Equal(["Light"], read.Groups.SelectMany(g => g.Objects.Lights).Select(l => l.ScriptName));
        Assert.Equal(["Multiplayer Respawn Point"], read.Groups.SelectMany(g => g.Objects.RespawnPoints).Select(r => r.ScriptName));
        // the light reads back steady; no face shows the sky, the sky ceilings read back invisible
        CubeConvertTests.CheckSteadyLight(Assert.Single(read.Groups.SelectMany(g => g.Objects.Lights)), RfLightType.Omni);
        Assert.All(brushes.SelectMany(b => b.Geometry.Faces), f => Assert.Equal(0, (int)(f.Flags & RfFaceFlags.ShowSky)));
        Assert.Contains(brushes, b => b.Geometry.Faces.Any(f => b.Geometry.TextureOf(f) == CubeTextureSet.SkyTexture));
    }

    [Fact]
    public void The_report_names_the_game_version_and_counts_first()
    {
        var c = CubeLevelConversion.ConvertCgz(Mixed().Build(), "mixed.cgz", null, []);
        var first = c.Report.Issues[0];
        Assert.Equal(LvlConvertCodes.CubeLevel, first.Code);
        Assert.StartsWith("An AssaultCube map, ACMP version 9: a grid of 64 x 64 cubes, 24 m across at 0.375 m per cube", first.Message, StringComparison.Ordinal);
        Assert.Contains(c.Report.Issues, i => i.Code == LvlConvertCodes.CubeSky);
        Assert.Contains(c.Report.Issues, i => i.Code == LvlRfgCodes.Written);
        Assert.DoesNotContain(c.Report.Issues, i => i.Code == LvlConvertCodes.CubeBrushBudget);
    }

    [Theory]
    [InlineData(2, "CUBE")]
    [InlineData(7, "ACMP")]
    public void Versions_without_samples_say_so(int version, string magic)
    {
        var p = Prepare(Room(10, 10, 20, 15, Sq.Space(0, 8), version: version, magic: magic));
        Assert.NotNull(p.Level);
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeLevel && i.Message.Contains($"No sample map of version {version}", StringComparison.Ordinal));
    }

    [Fact]
    public void Above_the_brush_budget_the_report_warns()
    {
        // a chequerboard of floor heights on a 128-cube grid: no two squares join
        var w = Grid((x, y) => In(x, y, 2, 2, 126, 126) ? Sq.Space((x + y) & 1, 8) : Sq.Solid(9), sizeFactor: 7);
        var p = Prepare(w);
        Assert.Equal(124 * 124, p.Counts.Air);
        var warning = Assert.Single(p.Issues, i => i.Code == LvlConvertCodes.CubeBrushBudget);
        Assert.Equal(LvlIssueSeverity.Warning, warning.Severity);
    }

    [Fact]
    public void Damaged_maps_and_bad_scales_are_refused_with_a_report_and_cancelling_stops()
    {
        var w = Room(10, 10, 20, 15, Sq.Space(0, 8));
        var scale = Prepare(w, new CubeConvertOptions { Scale = 0 });
        Assert.Null(scale.Level);
        Assert.Contains(scale.Issues, i => i.Severity == LvlIssueSeverity.Error);
        var damaged = CubeLevelConversion.ConvertCgz([1, 2, 3], "x.cgz", null, []);
        Assert.False(damaged.HasOutput);
        Assert.True(damaged.Report.HasErrors);
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => CubeLevelConversion.PrepareCgz(w.Build(), "test.cgz", new LvlConvertOptions(), [], cts.Token));
        // the detail level is an .ogz option: noted, not refused
        var level = Prepare(w, new CubeConvertOptions { DetailLevel = 16 });
        Assert.NotNull(level.Level);
        Assert.Contains(level.Issues, i => i.Message.StartsWith("The detail level (16) applies to .ogz", StringComparison.Ordinal));
    }

    /// <summary>
    /// A floor heightfield square whose corners are all level (every vdelta 0, as many maps have) draws its own floor
    /// texture in the game, and nothing refills it, so the air box's floor is what shows: the square keeps its floor
    /// texture in the merge instead of taking a neighbouring space square's.
    /// </summary>
    [Fact]
    public void Flat_floor_heightfield_square_shows_its_own_floor_texture()
    {
        // a room x 10..19, y 10..14, floor 0, ceiling 8: x < 15 space with floor texture 6, x >= 15 flat floor
        // heightfields with floor texture 8
        var fhf = new Sq(CgzCubeType.FloorHeightfield, 0, 8, 5, 8, 7, 0, 5);
        var w = Grid((x, y) => In(x, y, 10, 10, 20, 15) ? (x < 15 ? Sq.Space(0, 8) : fhf) : Sq.Solid(9));
        var map = Read(w);
        var plan = CgzBrushBuilder.Plan(map);
        Assert.Empty(plan.Prisms); // level: nothing refills the squares, so each box's floor is the floor the player sees
        foreach (var b in plan.Air)
            foreach (var (x, y, _) in b.Cells)
                Assert.True(map.Grid.FloorTextures[y * map.Grid.Size + x] == b.Floor,
                    $"square ({x}, {y}) draws floor texture {map.Grid.FloorTextures[y * map.Grid.Size + x]}, its air brush's floor is {b.Floor}");
        Assert.Equal(0, WrongTextures(map, plan));

        // the same in the group file: every floor face over the heightfield squares names texture 8
        var p = CubeLevelConversion.PrepareCgz(w.Build(), "test.cgz", new LvlConvertOptions(), []);
        var space = new CubeSpace(map.Game, map.Grid.Size, CubeConvertOptions.DefaultScale(map.Game), 4);
        float xFar = space.Point(15, 0, 0).X, xNear = space.Point(20, 0, 0).X; // RF X runs against the map's x
        foreach (var brush in p.Level!.Brushes.Where(b => b.IsAir))
            foreach (var f in brush.Geometry.Faces)
            {
                var corners = f.Corners.Select(c => brush.Position + brush.Geometry.Vertices[c.Vertex]).ToList();
                if (corners.Any(c => c.Y != 0)) continue; // floors at height 0 only
                bool overHeightfield = corners.Min(c => c.X) < xFar && corners.Max(c => c.X) > xNear;
                if (overHeightfield) Assert.Equal("cube_8.tga", brush.Geometry.TextureOf(f));
            }
    }

    /// <summary>
    /// Texture names are made unique within one conversion, numbered in the order of the image paths the map uses: a
    /// map using <c>x/wall</c> and <c>y/wall</c> names them <c>wall.tga</c> and <c>wall_2.tga</c>, a map using only
    /// <c>y/wall</c> names that <c>wall.tga</c>. Converting both maps of one install into one folder leaves the first
    /// map's textures as they were: a same-named file with other content gets a free name of its own.
    /// </summary>
    [Fact]
    public void Two_maps_converted_into_one_folder_keep_their_own_textures()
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
            static byte[] Image(byte grey)
            {
                var image = new Formats.Imaging.BgraImage(2, 2);
                for (int i = 0; i < image.Pixels.Length; i++) image.Pixels[i] = i % 4 == 3 ? (byte)255 : grey;
                return Formats.Imaging.TgaWriter.Write(image, false);
            }
            // Cube 1: slot 0 the sky, 1 x/wall, 2 y/wall, 3 the floor
            Add("data/default_map_settings.cfg", "texturereset\ntexture 0 sky.tga\ntexture 0 x/wall.tga\ntexture 0 y/wall.tga\ntexture 0 floor.tga"u8.ToArray());
            Add("packages/sky.tga", Image(10));
            Add("packages/x/wall.tga", Image(60));
            Add("packages/y/wall.tga", Image(120));
            Add("packages/floor.tga", Image(200));
            var room = new Sq(CgzCubeType.Space, 0, 8, 1, 3, 3, 0, 1);
            byte[] Map(Func<int, int> wallAtX) => Grid((x, y) => In(x, y, 10, 10, 20, 15) ? room : Sq.Solid(wallAtX(x)), version: 5, magic: "CUBE").Build();
            byte[] a = Map(x => x < 15 ? 1 : 2), b = Map(_ => 2);
            LvlConversion Convert(byte[] map, string name) => CubeLevelConversion.ConvertCgz(map, name, new LvlConvertOptions(), [root]);

            string alone = Path.Combine(root, "alone"), shared = Path.Combine(root, "shared");
            var aFiles = Convert(a, "a.cgz").WriteTo(Path.Combine(alone, "a.rfg"));
            Convert(a, "a.cgz").WriteTo(Path.Combine(shared, "a.rfg"));
            Convert(b, "b.cgz").WriteTo(Path.Combine(shared, "b.rfg"));
            foreach (string tga in aFiles.Where(f => f.EndsWith(".tga", StringComparison.OrdinalIgnoreCase)).Select(f => Path.GetFileName(f)))
                Assert.True(File.ReadAllBytes(Path.Combine(alone, tga)).AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(shared, tga))),
                    $"{tga}, which a.rfg's faces name, now holds b.cgz's image of that name");
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    /// <summary>
    /// The LC103 count line calls only sloped heightfield squares slopes: a map whose heightfield squares are all level
    /// makes no solid brushes and does not say "the slopes of 25 heightfield squares".
    /// </summary>
    [Fact]
    public void The_count_line_calls_only_sloped_squares_slopes()
    {
        var fhf = new Sq(CgzCubeType.FloorHeightfield, 0, 8, 5, 8, 7, 0, 5);
        var w = Grid((x, y) => In(x, y, 10, 10, 20, 15) ? (x < 15 ? Sq.Space(0, 8) : fhf) : Sq.Solid(9));
        var p = CubeLevelConversion.PrepareCgz(w.Build(), "test.cgz", new LvlConvertOptions(), []);
        Assert.Equal(0, p.Counts.Solid);
        var line = Assert.Single(p.Issues, i => i.Code == LvlConvertCodes.CubeLevel && i.Message.StartsWith("The world is solid", StringComparison.Ordinal));
        Assert.DoesNotContain("the slopes of 25 heightfield squares", line.Message, StringComparison.Ordinal);
    }
}
