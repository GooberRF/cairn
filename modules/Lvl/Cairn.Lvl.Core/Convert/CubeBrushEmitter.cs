using Cairn.Lvl.Model;

namespace Cairn.Lvl.Conversion;

/// <summary>A point of the lattice a Cube-engine builder works on (see <see cref="CubeSpace.Vertex"/>).</summary>
internal readonly record struct CubeLatticePoint(long X, long Y, long Z);

/// <summary>
/// One face on its way to a brush: corners on the lattice, wound outward in the source's raw axes (the right-hand
/// normal pointing out of the solid), with each corner's UV, the RF texture name and face flags.
/// </summary>
internal sealed record CubeBrushFace(CubeLatticePoint[] Corners, Vector2[] Uvs, string Texture, RfFaceFlags Flags);

/// <summary>
/// Turns lattice faces into RF brushes the way RED's brush rules need them: every position comes from
/// <see cref="CubeSpace.Vertex"/>, so neighbouring brushes share vertices bit for bit; brushes are unrotated, placed at
/// the lattice point nearest their centre (when the lattice is exact, position plus corner gives the vertex back
/// exactly; else the brush is placed at the origin); solid and detail brushes keep the outward winding and air brushes
/// are reversed to face inward; faces of more than 16 corners are split by <see cref="RfgBrushBuilder"/>. Brushes get
/// uids 1, 2, 3 ... in the order they are added, which is their order in time.
/// </summary>
internal sealed class CubeBrushEmitter(CubeSpace space, LvlReportBuilder report)
{
    private readonly RfgBrushBuilder _builder = new(RfgBrushKind.Detail, report);
    private readonly List<RfBrush> _brushes = [];
    private int _atOrigin;

    public IReadOnlyList<RfBrush> Brushes => _brushes;

    /// <summary>Brushes placed at the origin because the lattice is not exact at the chosen scale.</summary>
    public int AtOrigin => _atOrigin;

    /// <summary>Adds a brush of <paramref name="faces"/> with <paramref name="flags"/> (air, detail or none for solid); false when no face was usable.</summary>
    public bool Add(string name, RfSolidFlags flags, IReadOnlyList<CubeBrushFace> faces)
    {
        if (faces.Count == 0) return false;
        long minX = long.MaxValue, minY = long.MaxValue, minZ = long.MaxValue, maxX = long.MinValue, maxY = long.MinValue, maxZ = long.MinValue;
        foreach (var f in faces)
            foreach (var p in f.Corners)
            {
                minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X);
                minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y);
                minZ = Math.Min(minZ, p.Z); maxZ = Math.Max(maxZ, p.Z);
            }
        var position = space.Vertex(Mid(minX, maxX), Mid(minY, maxY), Mid(minZ, maxZ));
        if (!Exact(faces, position))
        {
            position = Vector3.Zero;
            _atOrigin++;
        }
        bool air = (flags & RfSolidFlags.Air) != 0;
        var source = new RfgSourceBrush { Name = name, Position = position, SolidFlags = flags };
        foreach (var f in faces)
        {
            int n = f.Corners.Length;
            var corners = new RfgSourceCorner[n];
            for (int k = 0; k < n; k++)
            {
                int i = air ? n - 1 - k : k;
                var p = f.Corners[i];
                corners[k] = new RfgSourceCorner(space.Vertex(p.X, p.Y, p.Z) - position, f.Uvs[i]);
            }
            source.Faces.Add(new RfgSourceFace(corners, f.Texture) { Flags = f.Flags, Smoothing = 0 });
        }
        if (_builder.Build(source, _brushes.Count + 1) is not { } brush) return false;
        _brushes.Add(brush);
        return true;
    }

    /// <summary>Adds the brush builder's findings (degenerate faces dropped, faces split) to the report.</summary>
    public void Summarise() => _builder.Summarise();

    private static long Mid(long a, long b) => (long)Math.Floor((a + (double)b) / 2);

    /// <summary>True when every corner, made local to <paramref name="position"/>, adds back to its exact vertex.</summary>
    private bool Exact(IReadOnlyList<CubeBrushFace> faces, Vector3 position)
    {
        foreach (var f in faces)
            foreach (var p in f.Corners)
            {
                var v = space.Vertex(p.X, p.Y, p.Z);
                if (position + (v - position) != v) return false;
            }
        return true;
    }
}
