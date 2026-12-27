using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;

namespace Cairn.Lvl.Conversion;

/// <summary>
/// What <see cref="CgzBrushBuilder"/> makes of a <c>.cgz</c> grid: air pieces over the open squares and corner cubes,
/// solid prisms under (or over) heightfields, with the counts the report and the tests use. Heights are in quarter
/// cubes, horizontal positions in cubes.
/// </summary>
internal sealed class CgzBrushPlan
{
    /// <summary>
    /// The part of a square a cell of open space covers: all of it, or the half on one side of a diagonal, named by
    /// the square's corner the half holds (low or high x, low or high y).
    /// </summary>
    internal enum CellShape : byte { Full, LowXLowY, HighXHighY, HighXLowY, LowXHighY }

    /// <summary>A cell of an air piece: the square (x, y), or the half of it <see cref="Shape"/> names.</summary>
    internal readonly record struct AirCell(int X, int Y, CellShape Shape);

    /// <summary>
    /// A wall face of an air piece over the segment (X0, Y0) to (X1, Y1) (cubes, counter-clockwise around the piece
    /// seen from above), its texture and how its u runs (<see cref="Mirror"/>: 0 along the wall's axis, else
    /// u = <c>Mirror - x</c> on a diagonal the game draws from its larger x).
    /// </summary>
    internal readonly record struct AirWall(int X0, int Y0, int X1, int Y1, int Texture, int Mirror);

    /// <summary>
    /// An air brush: a vertical prism over a convex footprint (corners in cubes, counter-clockwise seen from above, no
    /// three on a line) from <see cref="Bottom"/> to <see cref="Top"/> (quarter cubes), with its floor and ceiling
    /// texture, its wall faces in order around it (one per side, or more where a side is split between textures), and
    /// the cells it carves.
    /// </summary>
    internal sealed record AirPiece((int X, int Y)[] Points, int Bottom, int Top, int Floor, int Ceiling, AirWall[] Walls, AirCell[] Cells);

    /// <summary>One heightfield triangle (cubes, quarter-cube heights) and the flat level its square is carved to.</summary>
    internal readonly record struct HeightTriangle((int X, int Y, int Z) A, (int X, int Y, int Z) B, (int X, int Y, int Z) C, int Ref);

    /// <summary>
    /// A solid prism between heightfield triangles on one plane, whose footprint is convex, and the flat level (floor
    /// heightfields: the lowest carve level of its triangles, below; ceiling heightfields: the highest, above).
    /// </summary>
    internal sealed record HeightPrism(bool Ceiling, (long A, long B, long C, long D) Plane, int Texture, int Wall, List<HeightTriangle> Triangles)
    {
        /// <summary>The flat side's level (quarter cubes).</summary>
        public int Base => Ceiling ? Triangles.Max(t => t.Ref) : Triangles.Min(t => t.Ref);
    }

    public List<AirPiece> Air { get; } = [];
    public List<HeightPrism> Prisms { get; } = [];

    public int BrushCount => Air.Count + Prisms.Count;

    /// <summary>Corner cells (whole squares inside a corner block's triangle, and halves along its diagonal) carved.</summary>
    public int CornerCells { get; set; }
    /// <summary>Wall faces beyond one per side: air piece sides split because they show several textures.</summary>
    public int SplitSides { get; set; }
    /// <summary>Air pieces whose footprint is not exactly their cells (expected 0).</summary>
    public int AirNotConvex { get; set; }

    /// <summary>Open squares carved (heightfields included).</summary>
    public int OpenSquares { get; set; }
    /// <summary>Floor and ceiling heightfield squares.</summary>
    public int HeightfieldSquares { get; set; }
    /// <summary>Heightfield squares with a sloped triangle (the rest lie flat).</summary>
    public int SlopedSquares { get; set; }
    /// <summary>Sides of open squares that meet both a lower and an upper wall of different textures (the lower one is kept).</summary>
    public int SideConflicts { get; set; }
    /// <summary>Corner blocks by size (1, 2, 4, 8, 16, 32 cubes).</summary>
    public SortedDictionary<int, int> CornerBlocks { get; } = [];
    /// <summary>Corner blocks the game draws no floor for (a neighbour off the grid, or a solid side without its matching solid side): left solid.</summary>
    public int CornerHoles { get; set; }
    /// <summary>Cube 1 trigger door cubes (stored open, solid when the map starts) built solid.</summary>
    public int TriggerDoors { get; set; }
    /// <summary>SEMISOLID cubes built solid.</summary>
    public int SemiSolid { get; set; }
    /// <summary>Open cubes in the unused border (two cubes wide) left solid.</summary>
    public int BorderOpen { get; set; }
    /// <summary>AssaultCube 1.3 clip (0x40) and player clip (0x80) cubes (not geometry).</summary>
    public int ClipCubes { get; set; }
    public int PlayerClipCubes { get; set; }
    /// <summary>Volumes x6 in cube² x quarter cubes: carved by the air pieces, refilled by the prisms inside their squares, and the cells' true open volume.</summary>
    public long Carved6 { get; set; }
    public long Refill6 { get; set; }
    public long Open6 { get; set; }
    /// <summary>Heightfield prisms whose triangles do not make a convex shape (expected 0).</summary>
    public int RunsNotConvex { get; set; }
}

/// <summary>
/// Turns a Cube 1 or AssaultCube height grid into Red Faction brushes. The world is solid and the open columns are
/// carved out of it, which is how RED builds levels:
/// <list type="number">
/// <item>Open space is cut into unit cells: each open square (space and heightfield cubes, a heightfield square carved
/// from its lowest floor corner, or highest ceiling corner), and each corner cube's open half (an aligned 2x2 to 32x32
/// block of corners is one triangle, as the games' mip levels draw it, with the diagonal wall textured from the solid
/// neighbour; a corner between open cubes has two). Every cell side carries the wall the games draw there: the
/// neighbour's lower wall texture where the neighbour's floor is higher, else its upper texture where its ceiling is
/// lower.</item>
/// <item>Cells are joined into air pieces, vertical prisms over convex footprints, while they keep one floor and one
/// ceiling height and one floor and one ceiling texture: first greedily in row order into trapezoids (runs along a row
/// that grow row by row while their ends follow a straight or diagonal line), then any two pieces that share a whole
/// side whose union stays convex, until nothing joins. Each side of a piece shows one wall texture (or, with split
/// walls, one wall face per texture along it), so a straight diagonal wall becomes one long face.</item>
/// <item>Each sloped heightfield triangle refills the carved space with solid up to the slope (down for ceilings);
/// triangles on one plane are joined into solid prisms over convex footprints, along rows and then across them.</item>
/// </list>
/// Cube 1 trigger doors and SEMISOLID cubes are solid; the unused two-cube border stays solid; AssaultCube 1.3 tag clips
/// are not geometry. Brushes come air first, then solid, in grid order: the same map gives the same brushes.
/// </summary>
internal sealed class CgzBrushBuilder
{
    /// <summary>No texture constraint.</summary>
    public const int None = -1;

    /// <summary>
    /// Whether an air piece's side may show several textures as several coplanar wall faces (fewer brushes) instead of
    /// the piece stopping where a side's texture changes.
    /// </summary>
    public const bool SplitWallsByDefault = false;

    private const byte Solid = (byte)CgzCubeType.Solid, Corner = (byte)CgzCubeType.Corner, Fhf = (byte)CgzCubeType.FloorHeightfield,
        Chf = (byte)CgzCubeType.CeilingHeightfield, Space = (byte)CgzCubeType.Space, SemiSolid = (byte)CgzCubeType.SemiSolid;

    /// <summary>The unused border the games keep solid, in cubes.</summary>
    public const int Border = 2;

    private const int MaxMip = 5;

    private readonly CgzGrid _g;
    private readonly int _n;
    private readonly byte[] _type;
    private readonly CancellationToken _ct;

    // per square: open column (quarter cubes), or bottom > top when closed
    private readonly int[] _bottom, _top;
    private readonly bool[] _open;
    private readonly Dictionary<int, int[]> _hf = [];
    // heightfield squares whose carved floor (ceiling) is refilled everywhere: no triangle lies level at the carve height
    private readonly HashSet<int> _hidden = [];
    private readonly short[] _side;
    private readonly bool _split;

    // the corner cells; per square the index + 1 of its whole corner cell, of its half holding the low-x side and of
    // its half holding the high-x side (0: none); the open squares taken by a piece
    private readonly List<CornerCell> _cells = [];
    private readonly int[] _whole, _lowHalf, _highHalf;
    private readonly bool[] _used;

    private CgzBrushBuilder(CgzMap map, bool splitWalls, CancellationToken ct)
    {
        _g = map.Grid;
        _n = _g.Size;
        _split = splitWalls;
        _ct = ct;
        int count = _n * _n;
        _type = new byte[count];
        _bottom = new int[count];
        _top = new int[count];
        _open = new bool[count];
        _side = new short[4 * count];
        _whole = new int[count];
        _lowHalf = new int[count];
        _highHalf = new int[count];
        _used = new bool[count];
    }

    private readonly CgzBrushPlan _plan = new();

    /// <summary>Plans the brushes of a map.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static CgzBrushPlan Plan(CgzMap map, CancellationToken ct = default) => Plan(map, SplitWallsByDefault, ct);

    /// <summary>Plans the brushes of a map, with or without split walls (see <see cref="SplitWallsByDefault"/>).</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static CgzBrushPlan Plan(CgzMap map, bool splitWalls, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(map);
        var b = new CgzBrushBuilder(map, splitWalls, ct);
        b.Classify(map);
        b.Columns();
        b.Sides();
        b.Corners();
        b.Pieces();
        b.Heightfields();
        b.JoinPrisms();
        b.Volumes();
        return b._plan;
    }

    /// <summary>
    /// What each open cell shows when it is carved alone, as an unmerged conversion would carve it: its column, its
    /// floor and ceiling texture (<see cref="None"/> where heightfield solid covers it), and per outline step (start
    /// corner, direction 0 to 7 counter-clockwise from +x) the wall texture and mirror the games draw there
    /// (<see cref="None"/> where they draw no wall). The checks compare the merged plan against this.
    /// </summary>
    internal static List<(CgzBrushPlan.AirCell Cell, int Bottom, int Top, int Floor, int Ceiling, (int X, int Y, int Dir, int Texture, int Mirror)[] Walls)> Cells(CgzMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        var b = new CgzBrushBuilder(map, false, CancellationToken.None);
        b.Classify(map);
        b.Columns();
        b.Sides();
        b.Corners();
        var ids = Enumerable.Range(0, b.Squares).Where(k => b._open[k]).Concat(Enumerable.Range(b.Squares, b._cells.Count));
        return [.. ids.Select(id =>
        {
            var cell = b.CellOf(id);
            var (bottom, top, floor, ceiling) = b.KeyOf(id);
            return (cell, bottom, top, floor, ceiling, Outlines[(int)cell.Shape].Select(d => (cell.X + Start[d].Dx, cell.Y + Start[d].Dy, d, b.EdgeOf(id, d).Texture, b.EdgeOf(id, d).Mirror)).ToArray());
        })];
    }

    private int I(int x, int y) => y * _n + x;

    // ---------------------------------------------------------------- types and columns

    private void Classify(CgzMap map)
    {
        var types = _g.Types;
        var tags = _g.Tags;
        bool cube1 = map.Game == CubeGame.Cube1;
        for (int y = 0; y < _n; y++)
            for (int x = 0; x < _n; x++)
            {
                int k = I(x, y);
                byte t = (byte)types[k];
                if (t == SemiSolid)
                {
                    _plan.SemiSolid++;
                    t = Solid;
                }
                else if (t != Solid && cube1 && tags[k] != 0)
                {
                    _plan.TriggerDoors++;
                    t = Solid;
                }
                if (t != Solid && (x < Border || y < Border || x >= _n - Border || y >= _n - Border))
                {
                    _plan.BorderOpen++;
                    t = Solid;
                }
                if (!cube1 && map.Version >= 10 && t != Solid)
                {
                    if ((tags[k] & 0x40) != 0) _plan.ClipCubes++;
                    else if ((tags[k] & 0x80) != 0) _plan.PlayerClipCubes++;
                }
                _type[k] = t > SemiSolid ? Solid : t;
            }
    }

    private int VDelta(int x, int y) => _g.VDeltas[I(x, y)];

    private void Columns()
    {
        var floors = _g.Floors;
        var ceilings = _g.Ceilings;
        for (int y = 0; y < _n - 1; y++)
            for (int x = 0; x < _n - 1; x++)
            {
                int k = I(x, y);
                byte t = _type[k];
                int b, top;
                if (t == Space)
                {
                    b = 4 * floors[k];
                    top = 4 * ceilings[k];
                }
                else if (t is Fhf or Chf)
                {
                    int[] vd = [VDelta(x, y), VDelta(x + 1, y), VDelta(x + 1, y + 1), VDelta(x, y + 1)];
                    var hv = new int[4];
                    if (t == Fhf)
                    {
                        for (int i = 0; i < 4; i++) hv[i] = 4 * floors[k] - vd[i];
                        b = hv.Min();
                        top = 4 * ceilings[k];
                    }
                    else
                    {
                        for (int i = 0; i < 4; i++) hv[i] = 4 * ceilings[k] + vd[i];
                        b = 4 * floors[k];
                        top = hv.Max();
                    }
                    _hf[k] = hv;
                    // the triangles as Heightfields splits them; one level at the carve height leaves the box's own face showing
                    int r = t == Fhf ? b : top;
                    bool Level(int i, int j, int l) => hv[i] == r && hv[j] == r && hv[l] == r;
                    bool first = t == Fhf ? Level(0, 2, 3) : Level(0, 1, 3), second = t == Fhf ? Level(0, 1, 2) : Level(1, 2, 3);
                    if (!first && !second) _hidden.Add(k);
                    if (!(first && second)) _plan.SlopedSquares++;
                }
                else continue;
                if (b >= top) continue;
                _open[k] = true;
                _bottom[k] = b;
                _top[k] = top;
                _plan.OpenSquares++;
            }
        _plan.HeightfieldSquares = _hf.Count;
    }

    private static readonly (int Dx, int Dy)[] Dirs = [(-1, 0), (1, 0), (0, -1), (0, 1)];

    /// <summary>The wall texture each side of each open square shows: from a solid neighbour its wall, else the neighbour's lower wall below its floor or upper wall above its ceiling.</summary>
    private void Sides()
    {
        var floors = _g.Floors;
        var ceilings = _g.Ceilings;
        var wall = _g.WallTextures;
        var upper = _g.UpperTextures;
        for (int k = 0; k < _open.Length; k++)
        {
            if (!_open[k]) continue;
            int x = k % _n, y = k / _n;
            for (int d = 0; d < 4; d++)
            {
                int q = I(x + Dirs[d].Dx, y + Dirs[d].Dy);
                int first = None, second = None;
                if (_type[q] == Solid) first = wall[q];
                else
                {
                    int nb, nt;
                    if (_open[q]) (nb, nt) = (_bottom[q], _top[q]);
                    else (nb, nt) = (4 * floors[q], 4 * ceilings[q]);
                    if (_bottom[k] < nb) first = wall[q];
                    if (_top[k] > nt)
                    {
                        if (first == None) first = upper[q];
                        else if (upper[q] != first) second = upper[q];
                    }
                }
                if (second != None) _plan.SideConflicts++;
                _side[4 * k + d] = (short)first;
            }
        }
    }

    private static bool Compat(int a, int b) => a < 0 || b < 0 || a == b;

    private static int Comb(int a, int b) => a >= 0 ? a : b;

    /// <summary>
    /// A square's merge key: its column and its floor and ceiling texture. Only a heightfield square whose carved floor
    /// (ceiling) is refilled everywhere leaves that texture free; where any of its triangles lies level at the carve
    /// height, the box's own face is what the player sees.
    /// </summary>
    private (int B, int T, int F, int C) Key(int k)
    {
        bool hidden = _hidden.Contains(k);
        return (_bottom[k], _top[k], _type[k] == Fhf && hidden ? None : _g.FloorTextures[k], _type[k] == Chf && hidden ? None : _g.CeilingTextures[k]);
    }

    // ---------------------------------------------------------------- cells

    /// <summary>
    /// One unit step of a cell's outline: the wall texture the games draw there (<see cref="None"/> where no wall
    /// shows), the texture a face takes there when nothing constrains it, and the mirror of a diagonal the games draw
    /// from its larger x (else 0).
    /// </summary>
    private readonly record struct Edge(int Texture, int Fallback, int Mirror);

    /// <summary>A corner cell: the cell, its column and textures, and its outline's steps by direction.</summary>
    private sealed class CornerCell(CgzBrushPlan.AirCell cell, int bottom, int top, int floor, int ceiling)
    {
        public readonly CgzBrushPlan.AirCell Cell = cell;
        public readonly int Bottom = bottom, Top = top, Floor = floor, Ceiling = ceiling;
        public readonly Edge[] Edges = new Edge[8];
        public bool Used;
    }

    // directions 0 to 7, counter-clockwise from +x; an outline step in direction d starts at the cell's corner Start[d]
    private static readonly (int Dx, int Dy)[] Step8 = [(1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1)];
    private static readonly (int Dx, int Dy)[] Start = [(0, 0), (0, 0), (1, 0), (1, 0), (1, 1), (1, 1), (0, 1), (0, 1)];

    /// <summary>The directions of a cell shape's outline, counter-clockwise: a whole square's four sides, a half's two sides and diagonal.</summary>
    private static int[] Outline(CgzBrushPlan.CellShape shape) => shape switch
    {
        CgzBrushPlan.CellShape.Full => [0, 2, 4, 6],
        CgzBrushPlan.CellShape.LowXLowY => [0, 3, 6],
        CgzBrushPlan.CellShape.HighXHighY => [2, 4, 7],
        CgzBrushPlan.CellShape.HighXLowY => [0, 2, 5],
        _ => [1, 4, 6],
    };

    private static readonly int[][] Outlines = [.. Enumerable.Range(0, 5).Select(s => Outline((CgzBrushPlan.CellShape)s))];

    private static bool Has(CgzBrushPlan.CellShape shape, int d) => Array.IndexOf(Outlines[(int)shape], d) >= 0;

    /// <summary>Twice a cell's area in square cubes.</summary>
    private static int Area2(CgzBrushPlan.CellShape shape) => shape == CgzBrushPlan.CellShape.Full ? 2 : 1;

    /// <summary>The direction (0 to 7) from p to q, which lie on one axis or diagonal.</summary>
    private static int Dir((int X, int Y) p, (int X, int Y) q) => Array.IndexOf(Step8, (Math.Sign(q.X - p.X), Math.Sign(q.Y - p.Y)));

    // A cell is named by an id: an open square k is the whole cell k; corner cell i is n² + i.

    private void Register(CornerCell cell)
    {
        _cells.Add(cell);
        int k = I(cell.Cell.X, cell.Cell.Y);
        var slots = cell.Cell.Shape switch
        {
            CgzBrushPlan.CellShape.Full => _whole,
            CgzBrushPlan.CellShape.LowXLowY or CgzBrushPlan.CellShape.LowXHighY => _lowHalf,
            _ => _highHalf,
        };
        slots[k] = _cells.Count;
    }

    private int Squares => _open.Length;

    private CgzBrushPlan.AirCell CellOf(int id) => id < Squares ? new(id % _n, id / _n, CgzBrushPlan.CellShape.Full) : _cells[id - Squares].Cell;

    private CgzBrushPlan.CellShape ShapeOf(int id) => id < Squares ? CgzBrushPlan.CellShape.Full : _cells[id - Squares].Cell.Shape;

    /// <summary>A cell's column and merge key (floor and ceiling texture <see cref="None"/> where free).</summary>
    private (int B, int T, int F, int C) KeyOf(int id)
    {
        if (id < Squares) return Key(id);
        var c = _cells[id - Squares];
        return (c.Bottom, c.Top, c.Floor, c.Ceiling);
    }

    /// <summary>A cell's own floor and ceiling texture.</summary>
    private (int F, int C) OwnOf(int id)
    {
        if (id < Squares) return (_g.FloorTextures[id], _g.CeilingTextures[id]);
        var c = _cells[id - Squares];
        return (c.Floor, c.Ceiling);
    }

    /// <summary>
    /// A cell's outline step in direction d. An open square's sides (directions 0, 2, 4 and 6: Sides' -y, +x, +y and
    /// -x) carry the wall they show and, for a side no wall shows on, the wall texture of the cube across.
    /// </summary>
    private Edge EdgeOf(int id, int d)
    {
        if (id >= Squares) return _cells[id - Squares].Edges[d];
        int x = id % _n, y = id / _n;
        var wall = _g.WallTextures;
        return d switch
        {
            0 => new Edge(_side[4 * id + 2], wall[I(x, y - 1)], 0),
            2 => new Edge(_side[4 * id + 1], wall[I(x + 1, y)], 0),
            4 => new Edge(_side[4 * id + 3], wall[I(x, y + 1)], 0),
            _ => new Edge(_side[4 * id], wall[I(x - 1, y)], 0),
        };
    }

    private void Use(int id)
    {
        if (id < Squares) _used[id] = true;
        else _cells[id - Squares].Used = true;
    }

    /// <summary>The free cell of a shape at square (x, y), or -1.</summary>
    private int CellAt(int x, int y, CgzBrushPlan.CellShape shape)
    {
        if ((uint)x >= (uint)_n || (uint)y >= (uint)_n) return -1;
        int k = I(x, y);
        if (shape == CgzBrushPlan.CellShape.Full && _open[k]) return _used[k] ? -1 : k;
        int i = shape switch
        {
            CgzBrushPlan.CellShape.Full => _whole[k],
            CgzBrushPlan.CellShape.LowXLowY or CgzBrushPlan.CellShape.LowXHighY => _lowHalf[k],
            _ => _highHalf[k],
        };
        return i > 0 && _cells[i - 1] is { Used: false } c && c.Cell.Shape == shape ? Squares + i - 1 : -1;
    }

    /// <summary>The cell whose outline has the step starting at (sx, sy) in direction d, or -1.</summary>
    private int CellWithStep(int sx, int sy, int d)
    {
        int x = sx - Start[d].Dx, y = sy - Start[d].Dy;
        if ((uint)x >= (uint)_n || (uint)y >= (uint)_n) return -1;
        int k = I(x, y);
        if (_open[k]) return d % 2 == 0 ? k : -1;
        foreach (int i in (ReadOnlySpan<int>)[_whole[k], _lowHalf[k], _highHalf[k]])
            if (i > 0 && Has(_cells[i - 1].Cell.Shape, d)) return Squares + i - 1;
        return -1;
    }

    /// <summary>
    /// Cuts a corner triangle (cubes, counter-clockwise) of the block at (ox, oy) of the given size into cells: whole
    /// squares inside it and halves along its diagonal. A cell step on the triangle's edge e takes that edge's wall;
    /// steps inside the block show none.
    /// </summary>
    private void CornerCells((int X, int Y)[] pts, int bottom, int top, int floor, int ceiling, int[] edgeTex, int[] edgeMirror, int ox, int oy, int size)
    {
        var edgeOf = new int[8];
        Array.Fill(edgeOf, -1);
        int diagonal = 0;
        for (int e = 0; e < 3; e++)
        {
            int d = Dir(pts[e], pts[(e + 1) % 3]);
            edgeOf[d] = e;
            if ((d & 1) == 1) diagonal = e;
        }
        // the diagonal's direction around the triangle names the half it is
        var half = Dir(pts[diagonal], pts[(diagonal + 1) % 3]) switch
        {
            3 => CgzBrushPlan.CellShape.LowXLowY,
            7 => CgzBrushPlan.CellShape.HighXHighY,
            5 => CgzBrushPlan.CellShape.HighXLowY,
            _ => CgzBrushPlan.CellShape.LowXHighY,
        };
        for (int j = 0; j < size; j++)
            for (int i = 0; i < size; i++)
            {
                CgzBrushPlan.CellShape? shape = half switch
                {
                    CgzBrushPlan.CellShape.LowXLowY => i + j <= size - 2 ? CgzBrushPlan.CellShape.Full : i + j == size - 1 ? half : null,
                    CgzBrushPlan.CellShape.HighXHighY => i + j >= size ? CgzBrushPlan.CellShape.Full : i + j == size - 1 ? half : null,
                    CgzBrushPlan.CellShape.HighXLowY => i - j >= 1 ? CgzBrushPlan.CellShape.Full : i == j ? half : null,
                    _ => j - i >= 1 ? CgzBrushPlan.CellShape.Full : i == j ? half : null,
                };
                if (shape is not { } s) continue;
                int x = ox + i, y = oy + j;
                var cell = new CornerCell(new CgzBrushPlan.AirCell(x, y, s), bottom, top, floor, ceiling);
                foreach (int d in Outlines[(int)s])
                {
                    var (sx, sy) = (x + Start[d].Dx, y + Start[d].Dy);
                    int e = edgeOf[d];
                    bool on = false;
                    if (e >= 0)
                    {
                        var (p, q) = (pts[e], pts[(e + 1) % 3]);
                        on = (long)(q.X - p.X) * (sy - p.Y) - (long)(q.Y - p.Y) * (sx - p.X) == 0;
                    }
                    cell.Edges[d] = on ? new Edge(edgeTex[e], edgeTex[e], edgeMirror[e]) : new Edge(None, edgeTex[diagonal], 0);
                }
                Register(cell);
                _plan.CornerCells++;
            }
    }

    // ---------------------------------------------------------------- air pieces

    /// <summary>The wall textures along one side of a growing piece: how many runs of one texture it holds, and the last.</summary>
    private struct SideTextures
    {
        public int Runs;
        public (int Texture, int Mirror) Last;

        /// <summary>Adds a step; false when the side may show only one texture and this step shows another.</summary>
        public bool Add(Edge e, bool split)
        {
            if (e.Texture == None) return true;
            var t = (e.Texture, e.Mirror);
            if (Runs == 0)
            {
                Runs = 1;
                Last = t;
                return true;
            }
            if (t == Last) return true;
            if (!split) return false;
            Runs++;
            Last = t;
            return true;
        }

        public readonly int Walls => Math.Max(Runs, 1);
    }

    /// <summary>
    /// A wall face of a piece being built: its segment and direction; the texture a wall shows on it, its mirror and
    /// the first step that shows it; or, where no wall shows anywhere on it (<see cref="Texture"/> is
    /// <see cref="None"/>), its lowest step and that step's fallback texture.
    /// </summary>
    private readonly record struct Segment(int X0, int Y0, int X1, int Y1, int Dir, int Texture, int Mirror, (int X, int Y) First, (int X, int Y) Low, int Fallback)
    {
        public CgzBrushPlan.AirWall Wall => Texture == None ? new(X0, Y0, X1, Y1, Fallback, 0) : new(X0, Y0, X1, Y1, Texture, Mirror);
    }

    /// <summary>A piece being built: its cells, column and key, footprint and walls (counter-clockwise from the footprint's first corner).</summary>
    private sealed class Piece(List<int> cells, int bottom, int top, int floor, int ceiling, (int X, int Y)[] points, Segment[] walls)
    {
        public readonly List<int> Cells = cells;
        public readonly int Bottom = bottom, Top = top, Floor = floor, Ceiling = ceiling;
        public readonly (int X, int Y)[] Points = points;
        public readonly Segment[] Walls = walls;
    }

    private bool Joins(int id, int bottom, int top, ref int floor, ref int ceiling)
    {
        var (b, t, f, c) = KeyOf(id);
        if (b != bottom || t != top || !Compat(floor, f) || !Compat(ceiling, c)) return false;
        floor = Comb(floor, f);
        ceiling = Comb(ceiling, c);
        return true;
    }

    // cells tried as a piece's first, per square: the half on the low-x side, the whole square, the half on the high-x side
    private static readonly CgzBrushPlan.CellShape[] ScanOrder =
        [CgzBrushPlan.CellShape.LowXLowY, CgzBrushPlan.CellShape.LowXHighY, CgzBrushPlan.CellShape.Full, CgzBrushPlan.CellShape.HighXHighY, CgzBrushPlan.CellShape.HighXLowY];

    /// <summary>Joins the cells into trapezoids in row order, then joins pieces sharing a side while they stay convex, and lists them.</summary>
    private void Pieces()
    {
        var pieces = new List<Piece?>();
        for (int y = 0; y < _n; y++)
        {
            if ((y & 63) == 0) _ct.ThrowIfCancellationRequested();
            for (int x = 0; x < _n; x++)
                foreach (var shape in ScanOrder)
                    if (CellAt(x, y, shape) is >= 0 and var start) pieces.Add(Trapezoid(start));
        }
        JoinPieces(pieces);
        foreach (var p in pieces)
        {
            if (p is null) continue;
            // a texture nothing constrains: the first cell's own
            var (ownFloor, ownCeiling) = OwnOf(p.Cells[0]);
            int floor = p.Floor == None ? ownFloor : p.Floor, ceiling = p.Ceiling == None ? ownCeiling : p.Ceiling;
            _plan.Air.Add(new CgzBrushPlan.AirPiece(p.Points, p.Bottom, p.Top, floor, ceiling, [.. p.Walls.Select(w => w.Wall)], [.. p.Cells.Select(CellOf)]));
            _plan.SplitSides += p.Walls.Length - p.Points.Length;
        }
    }

    /// <summary>
    /// Grows a piece from its first cell: along the row while the cells join (ending at a half whose diagonal is its
    /// right side), then row by row while the next row's cells between the left and right lines are free and join.
    /// The lines are vertical or diagonal, so the piece is a trapezoid (or a triangle).
    /// </summary>
    private Piece Trapezoid(int start)
    {
        var first = CellOf(start);
        int y0 = first.Y, x0 = first.X;
        var (bottom, top, floor, ceiling) = KeyOf(start);
        var cells = new List<int> { start };
        SideTextures sb = default, st = default, sl = default, sr = default;
        // xl, xr: the left and right x at the bottom of row y0; dl, dr: their change per row
        int xl = x0, dl = 0, xr, dr;
        bool ended = false;
        switch (first.Shape)
        {
            case CgzBrushPlan.CellShape.HighXHighY:
                (xl, dl) = (x0 + 1, -1);
                break;
            case CgzBrushPlan.CellShape.HighXLowY:
                dl = 1;
                break;
            case CgzBrushPlan.CellShape.LowXLowY:
                ended = true;
                break;
            case CgzBrushPlan.CellShape.LowXHighY:
                ended = true;
                break;
        }
        if (Has(first.Shape, 0)) sb.Add(EdgeOf(start, 0), _split);
        if (Has(first.Shape, 4)) st.Add(EdgeOf(start, 4), _split);
        (xr, dr) = first.Shape switch
        {
            CgzBrushPlan.CellShape.LowXLowY => (x0 + 1, -1),
            CgzBrushPlan.CellShape.LowXHighY => (x0, 1),
            _ => (x0 + 1, 0),
        };
        if (!ended)
        {
            int x = x0 + 1;
            while (true)
            {
                int f = floor, c = ceiling;
                SideTextures b2 = sb, t2 = st;
                if (CellAt(x, y0, CgzBrushPlan.CellShape.Full) is >= 0 and var whole && Joins(whole, bottom, top, ref f, ref c)
                    && b2.Add(EdgeOf(whole, 0), _split) && t2.Add(EdgeOf(whole, 4), _split) && Fits(b2, t2, sl, sr))
                {
                    (floor, ceiling, sb, st) = (f, c, b2, t2);
                    cells.Add(whole);
                    x++;
                    continue;
                }
                (f, c, b2, t2) = (floor, ceiling, sb, st);
                if (CellAt(x, y0, CgzBrushPlan.CellShape.LowXLowY) is >= 0 and var low && Joins(low, bottom, top, ref f, ref c)
                    && b2.Add(EdgeOf(low, 0), _split) && Fits(b2, t2, sl, sr))
                {
                    (floor, ceiling, sb) = (f, c, b2);
                    cells.Add(low);
                    (xr, dr) = (x + 1, -1);
                    break;
                }
                (f, c, b2, t2) = (floor, ceiling, sb, st);
                if (CellAt(x, y0, CgzBrushPlan.CellShape.LowXHighY) is >= 0 and var high && Joins(high, bottom, top, ref f, ref c)
                    && t2.Add(EdgeOf(high, 4), _split) && Fits(b2, t2, sl, sr))
                {
                    (floor, ceiling, st) = (f, c, t2);
                    cells.Add(high);
                    (xr, dr) = (x, 1);
                    break;
                }
                (xr, dr) = (x, 0);
                break;
            }
        }
        sl.Add(EdgeOf(cells[0], dl == 0 ? 6 : dl > 0 ? 5 : 7), _split);
        sr.Add(EdgeOf(cells[^1], dr == 0 ? 2 : dr > 0 ? 1 : 3), _split);
        foreach (int c in cells) Use(c);

        // grow row by row while the top is wider than a point and the lines do not cross
        int y1 = y0;
        var row = new List<int>();
        while (y1 + 1 < _n)
        {
            int r = y1 + 1, h = r - y0;
            int left = xl + dl * h, right = xr + dr * h;
            if (right - left <= 0 || right + dr - (left + dl) < 0) break;
            row.Clear();
            bool ok = true;
            void Take(int x, CgzBrushPlan.CellShape shape)
            {
                int c = CellAt(x, r, shape);
                if (c < 0) ok = false;
                else row.Add(c);
            }
            if (dl > 0) Take(left, CgzBrushPlan.CellShape.HighXLowY);
            else if (dl < 0) Take(left - 1, CgzBrushPlan.CellShape.HighXHighY);
            for (int x = dl > 0 ? left + 1 : left, end = dr < 0 ? right - 1 : right; ok && x < end; x++) Take(x, CgzBrushPlan.CellShape.Full);
            if (ok && dr > 0) Take(right, CgzBrushPlan.CellShape.LowXHighY);
            else if (ok && dr < 0) Take(right - 1, CgzBrushPlan.CellShape.LowXLowY);
            if (!ok || row.Count == 0) break;
            int f = floor, c2 = ceiling;
            SideTextures t2 = default, l2 = sl, r2 = sr;
            foreach (int c in row)
            {
                if (!Joins(c, bottom, top, ref f, ref c2) || (Has(ShapeOf(c), 4) && !t2.Add(EdgeOf(c, 4), _split)))
                {
                    ok = false;
                    break;
                }
            }
            if (!ok || !l2.Add(EdgeOf(row[0], dl == 0 ? 6 : dl > 0 ? 5 : 7), _split) || !r2.Add(EdgeOf(row[^1], dr == 0 ? 2 : dr > 0 ? 1 : 3), _split)
                || !Fits(sb, t2, l2, r2))
                break;
            (floor, ceiling, st, sl, sr) = (f, c2, t2, l2, r2);
            foreach (int c in row) Use(c);
            cells.AddRange(row);
            y1 = r;
        }

        int rows = y1 + 1 - y0;
        var points = new List<(int X, int Y)> { (xl, y0), (xr, y0), (xr + dr * rows, y1 + 1), (xl + dl * rows, y1 + 1) };
        for (int i = points.Count - 1; i >= 0 && points.Count > 3; i--)
            if (points[i] == points[(i + 1) % points.Count]) points.RemoveAt(i);
        var pts = points.ToArray();
        var walls = Walls(pts) ?? throw new InvalidOperationException("An air piece's walls do not follow its cells.");
        return new Piece(cells, bottom, top, floor, ceiling, pts, walls);
    }

    /// <summary>
    /// True when a growing trapezoid's wall faces stay within the corners a face may have, counting a side it does not
    /// have yet as one face (with split walls; else every side shows one texture already).
    /// </summary>
    private bool Fits(SideTextures bottom, SideTextures top, SideTextures left, SideTextures right) =>
        !_split || bottom.Walls + top.Walls + left.Walls + right.Walls <= RfgBrushBuilder.MaxFaceCorners;

    /// <summary>The wall faces of a footprint: the steps the outlines of the cells inside it put along its sides, made into faces by <see cref="Walls(List{Segment})"/>.</summary>
    private Segment[]? Walls((int X, int Y)[] points)
    {
        var ring = new List<Segment>();
        for (int e = 0; e < points.Length; e++)
        {
            var p = points[e];
            var q = points[(e + 1) % points.Length];
            int d = Dir(p, q);
            var (dx, dy) = Step8[d];
            int length = Math.Max(Math.Abs(q.X - p.X), Math.Abs(q.Y - p.Y));
            for (int i = 0; i < length; i++)
            {
                (int X, int Y) s = (p.X + i * dx, p.Y + i * dy);
                int cell = CellWithStep(s.X, s.Y, d);
                if (cell < 0) return null;
                var edge = EdgeOf(cell, d);
                ring.Add(new Segment(s.X, s.Y, s.X + dx, s.Y + dy, d, edge.Texture, edge.Mirror, s, s, edge.Fallback));
            }
        }
        return Walls(ring);
    }

    /// <summary>
    /// The wall faces of a ring of segments (counter-clockwise, starting at a corner): one face per side (null when a
    /// side would show two textures), or with split walls one per run of one texture, split where the next texture is
    /// first shown (null past the corners a face may have). A side no wall shows on takes the fallback of its lowest
    /// step.
    /// </summary>
    private Segment[]? Walls(List<Segment> ring)
    {
        var walls = new List<Segment>();
        var runs = new List<Segment>();
        for (int i = 0; i < ring.Count;)
        {
            int d = ring[i].Dir, j = i;
            runs.Clear();
            (int X, int Y) low = ring[i].Low;
            int fallback = ring[i].Fallback;
            for (; j < ring.Count && ring[j].Dir == d; j++)
            {
                var s = ring[j];
                if (s.Texture == None)
                {
                    if (s.Low.X < low.X || (s.Low.X == low.X && s.Low.Y < low.Y)) (low, fallback) = (s.Low, s.Fallback);
                    continue;
                }
                if (runs.Count > 0 && runs[^1].Texture == s.Texture && runs[^1].Mirror == s.Mirror) continue;
                if (runs.Count > 0 && !_split) return null;
                runs.Add(s);
            }
            var (x0, y0, x1, y1) = (ring[i].X0, ring[i].Y0, ring[j - 1].X1, ring[j - 1].Y1);
            if (runs.Count == 0) walls.Add(new Segment(x0, y0, x1, y1, d, None, 0, default, low, fallback));
            for (int r = 0; r < runs.Count; r++)
            {
                var (from, to) = (r == 0 ? (x0, y0) : runs[r].First, r + 1 < runs.Count ? runs[r + 1].First : (x1, y1));
                walls.Add(runs[r] with { X0 = from.Item1, Y0 = from.Item2, X1 = to.Item1, Y1 = to.Item2 });
            }
            i = j;
        }
        return walls.Count <= RfgBrushBuilder.MaxFaceCorners ? [.. walls] : null;
    }

    /// <summary>
    /// Joins pieces that share a whole side, keep one column and compatible floor and ceiling textures, and whose
    /// union is convex with walls that fit (see <see cref="Walls(List{Segment})"/>), until nothing joins; the joined piece takes the
    /// earlier one's place.
    /// </summary>
    private void JoinPieces(List<Piece?> pieces)
    {
        var owner = new Dictionary<((int, int), (int, int)), int>();
        void Own(int i, bool add)
        {
            var pts = pieces[i]!.Points;
            for (int e = 0; e < pts.Length; e++)
            {
                var key = (pts[e], pts[(e + 1) % pts.Length]);
                if (add) owner[key] = i;
                else owner.Remove(key);
            }
        }
        for (int i = 0; i < pieces.Count; i++) Own(i, true);
        bool changed = true;
        while (changed)
        {
            changed = false;
            _ct.ThrowIfCancellationRequested();
            for (int i = 0; i < pieces.Count; i++)
            {
                bool again = true;
                while (again && pieces[i] is { } a)
                {
                    again = false;
                    for (int e = 0; e < a.Points.Length; e++)
                    {
                        var p = a.Points[e];
                        var q = a.Points[(e + 1) % a.Points.Length];
                        if (!owner.TryGetValue((q, p), out int j) || j == i || pieces[j] is not { } b) continue;
                        if (Union(a, b, e) is not { } joined) continue;
                        Own(i, false);
                        Own(j, false);
                        int keep = Math.Min(i, j);
                        pieces[Math.Max(i, j)] = null;
                        pieces[keep] = joined;
                        Own(keep, true);
                        changed = true;
                        again = keep == i;
                        break;
                    }
                }
            }
        }
    }

    /// <summary>The union of piece a and piece b across a's side e, when it is one convex piece whose walls fit; else null.</summary>
    private Piece? Union(Piece a, Piece b, int e)
    {
        int floor = a.Floor, ceiling = a.Ceiling;
        if (a.Bottom != b.Bottom || a.Top != b.Top || !Compat(floor, b.Floor) || !Compat(ceiling, b.Ceiling)) return null;
        floor = Comb(floor, b.Floor);
        ceiling = Comb(ceiling, b.Ceiling);
        int na = a.Points.Length, nb = b.Points.Length;
        var p = a.Points[e];
        int f = Array.IndexOf(b.Points, p);
        if (f < 0 || b.Points[(f + nb - 1) % nb] != a.Points[(e + 1) % na]) return null;
        // a from the side's end around to its start, then b's corners between them
        var ring = new List<(int X, int Y)>(na + nb);
        for (int i = 1; i <= na; i++) ring.Add(a.Points[(e + i) % na]);
        for (int i = 1; i < nb - 1; i++) ring.Add(b.Points[(f + i) % nb]);
        static long Cross((int X, int Y) o, (int X, int Y) u, (int X, int Y) v) => (long)(u.X - o.X) * (v.Y - u.Y) - (long)(u.Y - o.Y) * (v.X - u.X);
        for (int i = ring.Count - 1; i >= 0 && ring.Count >= 3; i--)
        {
            long cross = Cross(ring[(i + ring.Count - 1) % ring.Count], ring[i], ring[(i + 1) % ring.Count]);
            if (cross < 0) return null;
            if (cross == 0) ring.RemoveAt(i);
        }
        for (int i = 0; i < ring.Count; i++)
            if (Cross(ring[(i + ring.Count - 1) % ring.Count], ring[i], ring[(i + 1) % ring.Count]) <= 0) return null;
        // start where a sorted ring would: the lowest y, then x
        int first = 0;
        for (int i = 1; i < ring.Count; i++)
            if (ring[i].Y < ring[first].Y || (ring[i].Y == ring[first].Y && ring[i].X < ring[first].X)) first = i;
        (int X, int Y)[] points = [.. ring.Skip(first), .. ring.Take(first)];
        // the walls of a after the shared side, then b's, from the first corner on
        int shared = Dir(p, a.Points[(e + 1) % na]);
        var segments = new List<Segment>(a.Walls.Length + b.Walls.Length);
        segments.AddRange(After(a.Walls, shared));
        segments.AddRange(After(b.Walls, (shared + 4) % 8));
        int start = segments.FindIndex(s => (s.X0, s.Y0) == points[0]);
        if (start < 0 || Walls([.. segments.Skip(start), .. segments.Take(start)]) is not { } walls) return null;
        var cells = new List<int>(a.Cells.Count + b.Cells.Count);
        cells.AddRange(a.Cells);
        cells.AddRange(b.Cells);
        return new Piece(cells, a.Bottom, a.Top, floor, ceiling, points, walls);

        // a piece's walls in order from the one after its side of direction d, without that side's
        static IEnumerable<Segment> After(Segment[] walls, int d)
        {
            int n = walls.Length, from = 0;
            for (int i = 0; i < n; i++)
                if (walls[i].Dir == d && walls[(i + 1) % n].Dir != d) from = i + 1;
            for (int i = 0; i < n; i++)
                if (walls[(from + i) % n] is { } w && w.Dir != d) yield return w;
        }
    }

    // ---------------------------------------------------------------- corners

    /// <summary>A cell of a mip level: its type (mixed children make SEMISOLID), floor and ceiling in cubes, and the cube its textures come from.</summary>
    private readonly record struct Cell(byte Type, int Floor, int Ceiling, int Source);

    /// <summary>The games' mip levels 0 to 5 as far as corners need them: a level's cell is its four children's common type (else SEMISOLID), lowest floor and highest ceiling, textures of the top-left child.</summary>
    private Cell[][] Mips()
    {
        var floors = _g.Floors;
        var ceilings = _g.Ceilings;
        var levels = new Cell[MaxMip + 1][];
        var l0 = new Cell[_n * _n];
        for (int k = 0; k < l0.Length; k++) l0[k] = new Cell(_type[k], floors[k], ceilings[k], k);
        levels[0] = l0;
        int size = _n;
        for (int lvl = 1; lvl <= MaxMip; lvl++)
        {
            var prev = levels[lvl - 1];
            int ns = size / 2;
            var cur = new Cell[Math.Max(ns, 1) * Math.Max(ns, 1)];
            for (int y = 0; y < ns; y++)
                for (int x = 0; x < ns; x++)
                {
                    Cell[] o = [prev[2 * y * size + 2 * x], prev[2 * y * size + 2 * x + 1], prev[(2 * y + 1) * size + 2 * x + 1], prev[(2 * y + 1) * size + 2 * x]];
                    byte typ = o[1].Type == o[0].Type && o[2].Type == o[0].Type && o[3].Type == o[0].Type ? o[0].Type : SemiSolid;
                    int fl = o[0].Floor, ce = o[0].Ceiling;
                    if (typ != Solid)
                    {
                        fl = 127;
                        ce = -128;
                        foreach (var c in o)
                        {
                            if (c.Type == Solid) continue;
                            int fh = c.Floor, ch = c.Ceiling;
                            if (typ == SemiSolid)
                            {
                                if (c.Type == Fhf) fh -= _g.VDeltas[c.Source] / 4 + 2;
                                if (c.Type == Chf) ch += _g.VDeltas[c.Source] / 4 + 2;
                            }
                            fl = Math.Min(fl, fh);
                            ce = Math.Max(ce, ch);
                        }
                    }
                    cur[y * ns + x] = new Cell(typ, fl, ce, o[0].Source);
                }
            levels[lvl] = cur;
            size = ns;
        }
        return levels;
    }

    private void Corners()
    {
        if (!_type.Contains(Corner)) return;
        var levels = Mips();
        var seen = new HashSet<(int, int, int)>();
        var wall = _g.WallTextures;
        var upper = _g.UpperTextures;
        for (int k = 0; k < _type.Length; k++)
        {
            if (_type[k] != Corner) continue;
            if ((k & 0xFFFF) == 0) _ct.ThrowIfCancellationRequested();
            int x = k % _n, y = k / _n;
            int lvl = 0;
            while (lvl < MaxMip && levels[lvl + 1][(y >> (lvl + 1)) * (_n >> (lvl + 1)) + (x >> (lvl + 1))].Type == Corner) lvl++;
            int bx = x >> lvl, by = y >> lvl;
            if (!seen.Add((lvl, bx, by))) continue;
            int size = 1 << lvl;
            _plan.CornerBlocks[size] = _plan.CornerBlocks.GetValueOrDefault(size) + 1;
            int m = _n >> lvl;
            var level = levels[lvl];
            Cell? At(int cx, int cy) => cx < 0 || cy < 0 || cx >= m || cy >= m ? null : level[cy * m + cx];
            var me = At(bx, by)!.Value;
            if (At(bx - 1, by) is not { } z || At(bx + 1, by) is not { } t || At(bx, by - 1) is not { } w || At(bx, by + 1) is not { } v)
            {
                _plan.CornerHoles++;
                continue;
            }
            int ox = bx * size, oy = by * size;
            static bool Sol(Cell c) => c.Type == Solid;
            // triangles in block units; the diagonal case the game draws (4 and 6 run u against x)
            var tris = new List<((int, int) A, (int, int) B, (int, int) C, Cell H, int Diagonal, bool Reversed)>(2);
            if (Sol(z) && Sol(w)) tris.Add(((1, 0), (1, 1), (0, 1), me, wall[w.Source], true));
            else if (Sol(z) && Sol(v)) tris.Add(((0, 0), (1, 0), (1, 1), me, wall[v.Source], false));
            else if (Sol(t) && Sol(w)) tris.Add(((1, 1), (0, 1), (0, 0), me, wall[w.Source], true));
            else if (Sol(t) && Sol(v)) tris.Add(((0, 0), (1, 0), (0, 1), me, wall[v.Source], false));
            else if (!Sol(z) && !Sol(t))
            {
                static int Open(Cell c) => c.Ceiling - c.Floor;
                bool zt = Open(z) < Open(t), wv = Open(w) < Open(v);
                var other = wv ? v : w;
                var (first, second) = (zt, wv) switch
                {
                    (true, true) => (((0, 0), (1, 0), (0, 1)), ((1, 0), (1, 1), (0, 1))),
                    (true, false) => (((1, 1), (0, 1), (0, 0)), ((0, 0), (1, 0), (1, 1))),
                    (false, true) => (((0, 0), (1, 0), (1, 1)), ((1, 1), (0, 1), (0, 0))),
                    _ => (((1, 0), (1, 1), (0, 1)), ((0, 0), (1, 0), (0, 1))),
                };
                bool reversed = wv; // cases 4 and 6
                // the game draws the diagonal wall from this corner's side: its lower wall where it is higher, its upper where the other is higher
                int fromMe = me.Floor > other.Floor ? wall[me.Source] : other.Ceiling > me.Ceiling ? upper[me.Source] : wall[me.Source];
                int toOther = other.Floor > me.Floor ? wall[me.Source] : me.Ceiling > other.Ceiling ? upper[me.Source] : wall[me.Source];
                tris.Add((first.Item1, first.Item2, first.Item3, me, toOther, reversed));
                if (!Sol(other)) tris.Add((second.Item1, second.Item2, second.Item3, other, fromMe, reversed));
            }
            else
            {
                _plan.CornerHoles++;
            }
            foreach (var (a, b, c, h, diagonal, reversed) in tris)
            {
                if (h.Type == Solid || h.Floor >= h.Ceiling) continue;
                (int X, int Y)[] pts = [(ox + a.Item1 * size, oy + a.Item2 * size), (ox + b.Item1 * size, oy + b.Item2 * size), (ox + c.Item1 * size, oy + c.Item2 * size)];
                long area = (long)(pts[1].X - pts[0].X) * (pts[2].Y - pts[0].Y) - (long)(pts[2].X - pts[0].X) * (pts[1].Y - pts[0].Y);
                if (area < 0) (pts[1], pts[2]) = (pts[2], pts[1]);
                int bottom = 4 * h.Floor, top = 4 * h.Ceiling;
                var edgeTex = new int[3];
                var edgeMirror = new int[3];
                for (int e = 0; e < 3; e++)
                {
                    var p = pts[e];
                    var q = pts[(e + 1) % 3];
                    if (p.X != q.X && p.Y != q.Y)
                    {
                        edgeTex[e] = diagonal;
                        edgeMirror[e] = reversed ? 2 * ox + size : 0;
                        continue;
                    }
                    var across = p.X == q.X ? (p.X == ox ? z : t) : (p.Y == oy ? w : v);
                    edgeTex[e] = across.Type == Solid ? wall[across.Source]
                        : bottom < 4 * across.Floor ? wall[across.Source]
                        : top > 4 * across.Ceiling ? upper[across.Source]
                        : wall[across.Source];
                }
                CornerCells(pts, bottom, top, _g.FloorTextures[h.Source], _g.CeilingTextures[h.Source], edgeTex, edgeMirror, ox, oy, size);
            }
        }
    }

    // ---------------------------------------------------------------- heightfields

    /// <summary>The plane through three lattice points, as integers divided by their common factor and pointing up (or +y, +x).</summary>
    internal static (long A, long B, long C, long D) Plane3((int X, int Y, int Z) p0, (int X, int Y, int Z) p1, (int X, int Y, int Z) p2)
    {
        long ux = p1.X - p0.X, uy = p1.Y - p0.Y, uz = p1.Z - p0.Z, vx = p2.X - p0.X, vy = p2.Y - p0.Y, vz = p2.Z - p0.Z;
        long a = uy * vz - uz * vy, b = uz * vx - ux * vz, c = ux * vy - uy * vx;
        long g = Gcd(Gcd(Math.Abs(a), Math.Abs(b)), Math.Abs(c));
        if (g == 0) g = 1;
        (a, b, c) = (a / g, b / g, c / g);
        if (c < 0 || (c == 0 && (b < 0 || (b == 0 && a < 0)))) (a, b, c) = (-a, -b, -c);
        return (a, b, c, a * p0.X + b * p0.Y + c * p0.Z);
    }

    private static long Gcd(long a, long b)
    {
        while (b != 0) (a, b) = (b, a % b);
        return a;
    }

    private void Heightfields()
    {
        var run = new List<CgzBrushPlan.HeightTriangle>();
        (byte Type, (long, long, long, long) Plane, int Tex, int Wall) runKey = default;
        void Flush()
        {
            if (run.Count > 0)
                _plan.Prisms.Add(new CgzBrushPlan.HeightPrism(runKey.Type == Chf, runKey.Plane, runKey.Tex, runKey.Wall, [.. run]));
            run.Clear();
        }
        for (int y = 0; y < _n; y++)
        {
            if ((y & 63) == 0) _ct.ThrowIfCancellationRequested();
            for (int x = 0; x < _n; x++)
            {
                int k = I(x, y);
                if (!_hf.TryGetValue(k, out var hv))
                {
                    Flush();
                    continue;
                }
                byte type = _type[k];
                (int, int, int) c00 = (x, y, hv[0]), c10 = (x + 1, y, hv[1]), c11 = (x + 1, y + 1, hv[2]), c01 = (x, y + 1, hv[3]);
                // the games split floors on (x, y)-(x+1, y+1) and ceilings on (x+1, y)-(x, y+1)
                ((int, int, int), (int, int, int), (int, int, int))[] tris = type == Fhf ? [(c00, c11, c01), (c00, c10, c11)] : [(c00, c10, c01), (c10, c11, c01)];
                int @ref = type == Fhf ? hv.Min() : hv.Max();
                foreach (var (a, b, c) in tris)
                {
                    if (a.Item3 == @ref && b.Item3 == @ref && c.Item3 == @ref)
                    {
                        Flush();
                        continue;
                    }
                    var key = (type, Plane3(a, b, c), type == Fhf ? (int)_g.FloorTextures[k] : _g.CeilingTextures[k], (int)_g.WallTextures[k]);
                    if (run.Count > 0 && runKey != key) Flush();
                    runKey = key;
                    run.Add(new CgzBrushPlan.HeightTriangle(a, b, c, @ref));
                }
            }
            Flush();
        }
    }

    /// <summary>
    /// Joins heightfield prisms of one kind, plane, texture and wall texture whose footprints share a whole side while
    /// the joined footprint stays convex (its hull covers exactly their triangles), until nothing joins; the joined
    /// prism takes the earlier one's place.
    /// </summary>
    private void JoinPrisms()
    {
        var prisms = _plan.Prisms;
        if (prisms.Count < 2) return;
        var joined = new List<CgzBrushPlan.HeightPrism?>(prisms);
        var hulls = prisms.Select(p => Hull(p.Triangles.SelectMany(t => new[] { (t.A.X, t.A.Y), (t.B.X, t.B.Y), (t.C.X, t.C.Y) }))).ToList();
        var owner = new Dictionary<((int, int), (int, int)), int>();
        void Own(int i, bool add)
        {
            var h = hulls[i];
            for (int e = 0; e < h.Count; e++)
            {
                var key = (h[e], h[(e + 1) % h.Count]);
                if (add) owner[key] = i;
                else owner.Remove(key);
            }
        }
        for (int i = 0; i < joined.Count; i++) Own(i, true);
        bool changed = true;
        while (changed)
        {
            changed = false;
            _ct.ThrowIfCancellationRequested();
            for (int i = 0; i < joined.Count; i++)
            {
                bool again = true;
                while (again && joined[i] is { } a)
                {
                    again = false;
                    var h = hulls[i];
                    for (int e = 0; e < h.Count; e++)
                    {
                        if (!owner.TryGetValue((h[(e + 1) % h.Count], h[e]), out int j) || j == i || joined[j] is not { } b) continue;
                        if (a.Ceiling != b.Ceiling || a.Plane != b.Plane || a.Texture != b.Texture || a.Wall != b.Wall) continue;
                        var hull = Hull(h.Concat(hulls[j]));
                        // every triangle is half a square: twice its area is 1
                        if (Area2(hull) != a.Triangles.Count + b.Triangles.Count) continue;
                        Own(i, false);
                        Own(j, false);
                        int keep = Math.Min(i, j);
                        var (first, second) = keep == i ? (a, b) : (b, a);
                        joined[Math.Max(i, j)] = null;
                        joined[keep] = first with { Triangles = [.. first.Triangles, .. second.Triangles] };
                        hulls[keep] = hull;
                        Own(keep, true);
                        changed = true;
                        again = keep == i;
                        break;
                    }
                }
            }
        }
        prisms.Clear();
        prisms.AddRange(joined.OfType<CgzBrushPlan.HeightPrism>());
    }

    // ---------------------------------------------------------------- checks

    /// <summary>The convex hull of points in the plane, counter-clockwise, without collinear points (Andrew's monotone chain).</summary>
    internal static List<(int X, int Y)> Hull(IEnumerable<(int X, int Y)> points)
    {
        var pts = points.Distinct().OrderBy(p => p.X).ThenBy(p => p.Y).ToList();
        if (pts.Count < 3) return pts;
        static long Cr((int X, int Y) o, (int X, int Y) a, (int X, int Y) b) => (long)(a.X - o.X) * (b.Y - o.Y) - (long)(a.Y - o.Y) * (b.X - o.X);
        var lo = new List<(int X, int Y)>();
        var up = new List<(int X, int Y)>();
        foreach (var p in pts)
        {
            while (lo.Count >= 2 && Cr(lo[^2], lo[^1], p) <= 0) lo.RemoveAt(lo.Count - 1);
            lo.Add(p);
        }
        for (int i = pts.Count - 1; i >= 0; i--)
        {
            var p = pts[i];
            while (up.Count >= 2 && Cr(up[^2], up[^1], p) <= 0) up.RemoveAt(up.Count - 1);
            up.Add(p);
        }
        return [.. lo.Take(lo.Count - 1), .. up.Take(up.Count - 1)];
    }

    private static long Area2(List<(int X, int Y)> poly)
    {
        long s = 0;
        for (int i = 0; i < poly.Count; i++)
        {
            var a = poly[i];
            var b = poly[(i + 1) % poly.Count];
            s += (long)a.X * b.Y - (long)b.X * a.Y;
        }
        return Math.Abs(s);
    }

    /// <summary>The volume checks: what the air pieces carve, what the prisms refill inside their squares, and the cells' true open volume (all x6); and that every piece's footprint is exactly its cells.</summary>
    private void Volumes()
    {
        long carved = 0, open = 0, refill = 0;
        foreach (var a in _plan.Air)
        {
            long area2 = Area2([.. a.Points]);
            if (area2 != a.Cells.Sum(c => Area2(c.Shape))) _plan.AirNotConvex++;
            carved += 3L * area2 * (a.Top - a.Bottom);
        }
        foreach (var c in _cells)
            open += 3L * Area2(c.Cell.Shape) * (c.Top - c.Bottom);
        for (int k = 0; k < _open.Length; k++)
        {
            if (!_open[k]) continue;
            if (_hf.TryGetValue(k, out var hv))
            {
                int c00 = hv[0], c10 = hv[1], c11 = hv[2], c01 = hv[3];
                open += _type[k] == Fhf
                    ? 6L * _top[k] - (c00 + c11 + c01) - (c00 + c10 + c11)
                    : (long)(c00 + c10 + c01) + (c10 + c11 + c01) - 6L * _bottom[k];
            }
            else open += 6L * (_top[k] - _bottom[k]);
        }
        foreach (var p in _plan.Prisms)
        {
            var hull = Hull(p.Triangles.SelectMany(t => new[] { (t.A.X, t.A.Y), (t.B.X, t.B.Y), (t.C.X, t.C.Y) }));
            if (Area2(hull) != p.Triangles.Count) _plan.RunsNotConvex++;
            int sign = p.Ceiling ? -1 : 1;
            foreach (var t in p.Triangles) refill += sign * ((long)t.A.Z + t.B.Z + t.C.Z - 3L * t.Ref);
        }
        _plan.Carved6 = carved;
        _plan.Refill6 = refill;
        _plan.Open6 = open;
    }

    // ---------------------------------------------------------------- brushes

    /// <summary>How a face's u runs: from x or y along a wall, or against x on the diagonals the games draw from their larger x; floors and ceilings take u from x and v from y.</summary>
    private enum UvKind { Flat, AlongX, AlongY, Mirrored }

    private readonly record struct FaceSpec(CubeLatticePoint[] Corners, int Texture, UvKind Uv, int Mirror);

    private static CubeLatticePoint L(int x, int y, int z) => new(4L * x, 4L * y, z);

    /// <summary>The brushes in order (air pieces, solid heightfield prisms), as faces wound outward in the map's axes.</summary>
    private static IEnumerable<(string Name, RfSolidFlags Flags, List<FaceSpec> Faces)> Brushes(CgzBrushPlan plan, CancellationToken ct)
    {
        int n = 0;
        foreach (var a in plan.Air)
        {
            if ((++n & 0xFFF) == 0) ct.ThrowIfCancellationRequested();
            var w = a.Walls;
            // floor and ceiling through every wall's start, so a side split between textures stays closed
            var floor = new CubeLatticePoint[w.Length];
            var ceiling = new CubeLatticePoint[w.Length];
            for (int i = 0; i < w.Length; i++)
            {
                floor[i] = L(w[w.Length - 1 - i].X0, w[w.Length - 1 - i].Y0, a.Bottom);
                ceiling[i] = L(w[i].X0, w[i].Y0, a.Top);
            }
            var faces = new List<FaceSpec>(w.Length + 2)
            {
                new(floor, a.Floor, UvKind.Flat, 0),
                new(ceiling, a.Ceiling, UvKind.Flat, 0),
            };
            foreach (var wall in w)
                faces.Add(Wall((wall.X0, wall.Y0), (wall.X1, wall.Y1), a.Bottom, a.Bottom, a.Top, a.Top, wall.Texture, wall.Mirror));
            yield return ($"air {n}", RfSolidFlags.Air, faces);
        }
        n = 0;
        foreach (var prism in plan.Prisms)
        {
            if ((++n & 0xFFF) == 0) ct.ThrowIfCancellationRequested();
            var heights = new Dictionary<(int X, int Y), int>();
            foreach (var t in prism.Triangles)
            {
                heights[(t.A.X, t.A.Y)] = t.A.Z;
                heights[(t.B.X, t.B.Y)] = t.B.Z;
                heights[(t.C.X, t.C.Y)] = t.C.Z;
            }
            var hull = Hull(heights.Keys);
            int level = prism.Base;
            var faces = new List<FaceSpec>(hull.Count + 2);
            // the slope and the flat side; a floor prism has the slope on top, a ceiling prism below
            var slope = hull.Select(q => L(q.X, q.Y, heights[q])).ToArray();
            var flat = hull.Select(q => L(q.X, q.Y, level)).ToArray();
            if (!prism.Ceiling)
            {
                AddFace(faces, slope, prism.Texture, UvKind.Flat, 0);
                AddFace(faces, [.. flat.Reverse()], prism.Texture, UvKind.Flat, 0);
            }
            else
            {
                AddFace(faces, flat, prism.Texture, UvKind.Flat, 0);
                AddFace(faces, [.. slope.Reverse()], prism.Texture, UvKind.Flat, 0);
            }
            for (int e = 0; e < hull.Count; e++)
            {
                var a = hull[e];
                var b = hull[(e + 1) % hull.Count];
                var f = prism.Ceiling
                    ? Wall(a, b, heights[a], heights[b], level, level, prism.Wall, 0)
                    : Wall(a, b, level, level, heights[a], heights[b], prism.Wall, 0);
                AddFace(faces, f.Corners, f.Texture, f.Uv, f.Mirror);
            }
            yield return ($"solid {n}", RfSolidFlags.None, faces);
        }
    }

    /// <summary>A vertical face over the edge a to b (counter-clockwise around its brush seen from above), from the low heights to the high ones, wound outward.</summary>
    private static FaceSpec Wall((int X, int Y) a, (int X, int Y) b, int lowA, int lowB, int highA, int highB, int texture, int mirror)
    {
        var kind = a.X == b.X ? UvKind.AlongY : a.Y == b.Y || mirror == 0 ? UvKind.AlongX : UvKind.Mirrored;
        return new FaceSpec(Distinct([L(a.X, a.Y, lowA), L(b.X, b.Y, lowB), L(b.X, b.Y, highB), L(a.X, a.Y, highA)]), texture, kind, mirror);
    }

    /// <summary>The corners without repeats (a wall side whose height is zero at one end is a triangle).</summary>
    private static CubeLatticePoint[] Distinct(CubeLatticePoint[] corners)
    {
        var list = new List<CubeLatticePoint>(corners.Length);
        foreach (var c in corners)
            if (list.Count == 0 || list[^1] != c) list.Add(c);
        while (list.Count > 1 && list[0] == list[^1]) list.RemoveAt(list.Count - 1);
        return [.. list];
    }

    private static void AddFace(List<FaceSpec> faces, CubeLatticePoint[] corners, int texture, UvKind uv, int mirror)
    {
        var c = Distinct(corners);
        if (c.Length < 3) return;
        // a face whose corners lie on one line has no area
        var a = c[0];
        for (int i = 1; i + 1 < c.Length; i++)
        {
            long ux = c[i].X - a.X, uy = c[i].Y - a.Y, uz = c[i].Z - a.Z, vx = c[i + 1].X - a.X, vy = c[i + 1].Y - a.Y, vz = c[i + 1].Z - a.Z;
            if (uy * vz - uz * vy != 0 || uz * vx - ux * vz != 0 || ux * vy - uy * vx != 0)
            {
                faces.Add(new FaceSpec(c, texture, uv, mirror));
                return;
            }
        }
    }

    /// <summary>Every texture index the planned brushes' faces use.</summary>
    public static IEnumerable<int> UsedTextures(CgzBrushPlan plan, CancellationToken ct = default)
    {
        foreach (var (_, _, faces) in Brushes(plan, ct))
            foreach (var f in faces) yield return f.Texture;
    }

    /// <summary>Emits the planned brushes in order with their textures and UVs; faces of texture 0 (the sky) are counted and named <see cref="CubeTextureSet.SkyTexture"/>.</summary>
    public static void Emit(CgzBrushPlan plan, CubeTextureSet textures, CubeBrushEmitter emitter, out int skyFaces, CancellationToken ct = default)
    {
        skyFaces = 0;
        var faces = new List<CubeBrushFace>();
        foreach (var (name, flags, specs) in Brushes(plan, ct))
        {
            faces.Clear();
            foreach (var f in specs)
            {
                if (f.Corners.Length < 3) continue;
                var face = textures.Face(f.Texture);
                var (w, h) = textures.Size(f.Texture);
                var uvs = new Vector2[f.Corners.Length];
                for (int k = 0; k < uvs.Length; k++)
                {
                    var c = f.Corners[k];
                    double x = c.X / 4.0, y = c.Y / 4.0, z = c.Z / 4.0;
                    uvs[k] = f.Uv switch
                    {
                        UvKind.Flat => CubeUv.Cgz(x, y, face, w, h),
                        UvKind.AlongX => CubeUv.Cgz(x, -z, face, w, h),
                        UvKind.AlongY => CubeUv.Cgz(y, -z, face, w, h),
                        _ => CubeUv.Cgz(f.Mirror - x, -z, face, w, h),
                    };
                }
                if (f.Texture == 0) skyFaces++;
                faces.Add(new CubeBrushFace(f.Corners, uvs, textures.Name(f.Texture), RfFaceFlags.None));
            }
            emitter.Add(name, flags, faces);
        }
    }
}
