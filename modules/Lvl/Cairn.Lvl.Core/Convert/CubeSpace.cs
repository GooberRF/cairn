using Cairn.Lvl.Model;

namespace Cairn.Lvl.Conversion;

/// <summary>
/// The one place a Cube-engine map's coordinates become Red Faction metres. The maps are Z-up and drawn mirrored
/// against their raw numbers; each game is mapped as its own OBJ export maps it, then into RF space as Cairn's OBJ
/// import does (both steps mirror and reverse the winding, so the whole mapping is a rotation):
/// <list type="bullet">
/// <item><c>.ogz</c> (Sauerbraten, Tesseract): RF (X, Y, Z) = (y, z, x).</item>
/// <item><c>.cgz</c> (Cube 1, AssaultCube): RF (X, Y, Z) = (-x, z, y).</item>
/// </list>
/// The map keeps its look, and a face wound outward in the raw numbers (the right-hand normal pointing out, as the
/// games' face tables are) is still wound outward in RF space, which is how RED stores solid and detail brushes; air
/// brushes take the reverse order. A map point (the <c>centre</c>, in world units) becomes the RF origin: by default the
/// middle of the world horizontally at height 0; <c>.ogz</c> conversions pass the middle of the map's geometry, because
/// RED's geometry build leaves holes more than 1,024 m from the origin, where single precision steps exceed its 1e-4.
/// <para>
/// Geometry is given on an integer lattice (eighths of a unit for <c>.ogz</c>), and <see cref="Vertex"/> is the only
/// function that turns a lattice point into a position: every brush that uses a point gets bit-identical coordinates.
/// With the default scales every lattice point is exact in single precision.
/// </para>
/// </summary>
public sealed class CubeSpace
{
    private readonly bool _octree;
    private readonly double _step;
    private readonly long _cx, _cy, _cz;

    /// <param name="game">The game whose axes apply.</param>
    /// <param name="worldSize">The world's edge in units.</param>
    /// <param name="metresPerUnit">RF metres per world unit.</param>
    /// <param name="latticePerUnit">Lattice steps per world unit (8 for <c>.ogz</c> corners).</param>
    /// <param name="centre">The map point (world units) that becomes the RF origin; null is the middle of the world horizontally at height 0.</param>
    public CubeSpace(CubeGame game, int worldSize, float metresPerUnit, int latticePerUnit, (int X, int Y, int Z)? centre = null)
    {
        if (latticePerUnit <= 0) throw new ArgumentOutOfRangeException(nameof(latticePerUnit));
        if (!CubeConvertOptions.IsValidScale(metresPerUnit)) throw new ArgumentOutOfRangeException(nameof(metresPerUnit));
        Game = game;
        WorldSize = worldSize;
        MetresPerUnit = metresPerUnit;
        LatticePerUnit = latticePerUnit;
        Centre = centre ?? (worldSize / 2, worldSize / 2, 0);
        _octree = game is CubeGame.Sauerbraten or CubeGame.Tesseract;
        _step = (double)metresPerUnit / latticePerUnit;
        (_cx, _cy, _cz) = ((long)Centre.X * latticePerUnit, (long)Centre.Y * latticePerUnit, (long)Centre.Z * latticePerUnit);
    }

    public CubeGame Game { get; }
    public int WorldSize { get; }
    public float MetresPerUnit { get; }
    public int LatticePerUnit { get; }

    /// <summary>The map point (world units) at the RF origin.</summary>
    public (int X, int Y, int Z) Centre { get; }

    /// <summary>The RF position of a lattice point (world coordinates times <see cref="LatticePerUnit"/>).</summary>
    public Vector3 Vertex(long x, long y, long z) => _octree
        ? new Vector3((float)((y - _cy) * _step), (float)((z - _cz) * _step), (float)((x - _cx) * _step))
        : new Vector3((float)(-(x - _cx) * _step), (float)((z - _cz) * _step), (float)((y - _cy) * _step));

    /// <summary>The RF position of a point in world units (entities).</summary>
    public Vector3 Point(double x, double y, double z)
    {
        double m = MetresPerUnit;
        (x, y, z) = (x - Centre.X, y - Centre.Y, z - Centre.Z);
        return _octree
            ? new Vector3((float)(y * m), (float)(z * m), (float)(x * m))
            : new Vector3((float)(-x * m), (float)(z * m), (float)(y * m));
    }

    /// <summary>A direction in world axes as an RF direction (not normalised, not scaled).</summary>
    public Vector3 Direction(double x, double y, double z) => _octree
        ? new Vector3((float)y, (float)z, (float)x)
        : new Vector3((float)-x, (float)z, (float)y);

    /// <summary>An RF direction in world axes (the inverse of <see cref="Direction"/>).</summary>
    public Vector3 WorldDirection(Vector3 rf) => _octree ? new Vector3(rf.Z, rf.X, rf.Y) : new Vector3(-rf.X, rf.Z, rf.Y);

    /// <summary>
    /// The RF orientation of a rotation given in world axes: an object whose local points are RF directions turns as
    /// <paramref name="rotate"/> turns world directions (map models, whose meshes are written in RF axes).
    /// </summary>
    public RfMatrix Orientation(Func<Vector3, Vector3> rotate)
    {
        ArgumentNullException.ThrowIfNull(rotate);
        Vector3 Axis(Vector3 rf)
        {
            var w = rotate(WorldDirection(rf));
            return Direction(w.X, w.Y, w.Z);
        }
        return new RfMatrix(Axis(Vector3.UnitX), Axis(Vector3.UnitY), Axis(Vector3.UnitZ));
    }

    /// <summary>A length in world units in metres.</summary>
    public float Length(double units) => (float)(units * MetresPerUnit);

    /// <summary>
    /// The RF orientation of something facing the game's yaw (degrees): Sauerbraten and Tesseract face
    /// (-sin yaw, cos yaw), so yaw 0 looks along +y; Cube 1 and AssaultCube face (sin yaw, -cos yaw).
    /// </summary>
    public RfMatrix Yaw(double degrees)
    {
        double a = degrees * Math.PI / 180;
        var forward = _octree ? Direction(-Math.Sin(a), Math.Cos(a), 0) : Direction(Math.Sin(a), -Math.Cos(a), 0);
        return Facing(forward);
    }

    /// <summary>The RF orientation whose forward row is <paramref name="forward"/>, up as close to +Y as it can be.</summary>
    public static RfMatrix Facing(Vector3 forward)
    {
        if (!(forward.LengthSquared() > 1e-12f)) return RfMatrix.Identity;
        forward = Vector3.Normalize(forward);
        var up = Math.Abs(forward.Y) > 0.999f ? Vector3.UnitZ : Vector3.UnitY;
        up = Vector3.Normalize(up - Vector3.Dot(up, forward) * forward);
        return new RfMatrix(Vector3.Cross(up, forward), up, forward);
    }
}
