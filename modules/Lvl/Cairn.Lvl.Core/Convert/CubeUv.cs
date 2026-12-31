using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;

namespace Cairn.Lvl.Conversion;

/// <summary>
/// Texture coordinates of Cube-engine world faces, from the world position as the games compute them (planar per face
/// direction: texels per unit, the slot's scale, rotation 0 to 7 and offset in texels), given the way RF brush faces
/// store them: in texture repeats, V down the image (the games' t also runs down from the first image row).
/// </summary>
internal static class CubeUv
{
    /// <summary>The image size assumed when a texture's image is missing.</summary>
    public const int AssumedImageSize = 256;

    /// <summary>Texels per world unit at scale 1: Sauerbraten 8, Tesseract 16.</summary>
    public static int TexelsPerUnit(CubeGame game) => game == CubeGame.Tesseract ? 16 : 8;

    /// <summary>Rotation 0 to 7 as (flip x, flip y, swap): none, 90, 180, 270, flip x, flip y, transpose, flip x + y + transpose.</summary>
    internal static readonly (bool FlipX, bool FlipY, bool Swap)[] Rotations =
    [
        (false, false, false), (false, true, true), (true, true, false), (true, false, true),
        (true, false, false), (false, true, false), (false, false, true), (true, true, true),
    ];

    /// <summary>
    /// The UV of a point (world units) on an <c>.ogz</c> face of direction <paramref name="orient"/> (0 -X, 1 +X, 2 -Y,
    /// 3 +Y, 4 -Z, 5 +Z: the direction the drawn face looks).
    /// </summary>
    public static Vector2 Ogz(CubeGame game, int orient, double x, double y, double z, in CubeFaceTexture t, int width, int height)
    {
        var (flipX, flipY, swap) = Rotations[t.Rotation & 7];
        double scale = t.Scale > 0 && float.IsFinite(t.Scale) ? t.Scale : 1;
        double k = TexelsPerUnit(game) / scale;
        double xs = flipX ? -width : width, ys = flipY ? -height : height;
        double sk = k / xs, tk = k / ys;
        double soff = -(swap ? t.OffsetY : t.OffsetX) / xs;
        double toff = -(swap ? t.OffsetX : t.OffsetY) / ys;
        double s, u;
        int dim = orient >> 1;
        if (game == CubeGame.Tesseract)
        {
            // Tesseract's directions differ by facing sign
            (double a, double b) = orient switch
            {
                0 => (y, -z),
                1 => (-y, -z),
                2 => (-x, -z),
                3 => (x, -z),
                4 => (x, -y),
                _ => (x, y),
            };
            if (!swap)
            {
                s = a * sk;
                u = b * tk;
            }
            else
            {
                s = b * sk;
                u = a * tk;
            }
        }
        else
        {
            // s from y on X faces, else from x; t from z on X and Y faces (negated), else from y
            double ps = dim == 0 ? y : x, pt = dim <= 1 ? z : y;
            if (!swap)
            {
                s = sk * ps;
                u = (dim <= 1 ? -tk : tk) * pt;
            }
            else
            {
                s = (dim <= 1 ? -sk : sk) * pt;
                u = tk * ps;
            }
        }
        return new Vector2((float)(s + soff), (float)(u + toff));
    }

    /// <summary>
    /// How a slot's scroll (repeats per second along the unturned image) moves the UVs of <see cref="Ogz"/>: turned and
    /// mirrored with its rotation, the same at every scale.
    /// </summary>
    public static Vector2 Scroll(Vector2 scroll, int rotation)
    {
        var (flipX, flipY, swap) = Rotations[rotation & 7];
        var (u, v) = swap ? (scroll.Y, scroll.X) : (scroll.X, scroll.Y);
        return new Vector2(flipX ? -u : u, flipY ? -v : v);
    }

    /// <summary>Texels per cube at scale 1 in Cube 1 and AssaultCube.</summary>
    public const int CgzTexelsPerCube = 32;

    /// <summary>
    /// The UV of a <c>.cgz</c> face point: <paramref name="u"/> and <paramref name="v"/> in cubes as the games take
    /// them (floors and ceilings: world x and y; walls: the position along the wall, and minus the height), at 32
    /// texels per cube times the slot's scale (always 1 in Cube 1).
    /// </summary>
    public static Vector2 Cgz(double u, double v, in CubeFaceTexture t, int width, int height)
    {
        double k = CgzTexelsPerCube * (t.Scale > 0 && float.IsFinite(t.Scale) ? t.Scale : 1);
        return new Vector2((float)(u * k / width), (float)(v * k / height));
    }
}
