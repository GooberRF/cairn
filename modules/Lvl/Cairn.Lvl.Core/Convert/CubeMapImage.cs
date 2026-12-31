using Cairn.Formats.Imaging;
using Cairn.Lvl.Reading;

namespace Cairn.Lvl.Conversion;

/// <summary>
/// An image of a Cube-engine texture slot in memory, with the <c>&lt;command&gt;</c> prefixes of its name run on it the
/// way the games run them when they load it (channels are red 0, green 1, blue 2, alpha 3). The commands used on normal,
/// specular, height and glow maps are followed; the rest (<see cref="Run"/> tells) leave the image as it is.
/// </summary>
internal sealed class CubeMapImage
{
    private BgraImage _image;
    private bool _alpha; // false: the file has no alpha channel, so reading it gives red (the game reads the next byte)
    private bool _grey; // a command left one or two channels

    public CubeMapImage(BgraImage image, bool hasAlpha)
    {
        _image = image;
        _alpha = hasAlpha;
    }

    public BgraImage Image => _image;

    /// <summary>Reads an image file.</summary>
    /// <exception cref="ImageDecodeException">It could not be read.</exception>
    public static CubeMapImage Decode(byte[] bytes, string name)
    {
        var format = ImageProbe.Probe(bytes, name).Format;
        return new CubeMapImage(ImageDecoder.Decode(bytes, name), EngineFormats.HasAlpha(format) && !EngineFormats.IsEightBitMask(format));
    }

    /// <summary>The byte of a BGRA pixel that holds a channel of the games (red first).</summary>
    private static int At(int channel) => channel switch { 0 => 2, 1 => 1, 2 => 0, _ => 3 };

    /// <summary>
    /// Runs the commands of a texture name in order; <paramref name="normals"/> turns the directions too when a normal
    /// map is turned. False when one of them changes the image and is not followed.
    /// </summary>
    public bool Run(string name, bool normals)
    {
        bool all = true;
        for (int p = name.StartsWith('<') ? 0 : -1; p >= 0;)
        {
            int end = name.IndexOf('>', p);
            if (end < 0) break;
            string command = name[(p + 1)..end];
            p = name.IndexOf('<', end);
            int colon = command.IndexOf(':', StringComparison.Ordinal);
            string[] args = colon < 0 ? [] : command[(colon + 1)..].Split(',');
            string Arg(int i) => i < args.Length ? args[i] : "";
            int Int(int i) => CubeScript.Atoi(Arg(i));
            switch (colon < 0 ? command : command[..colon])
            {
                case "mad":
                    Mad(Triple(Arg(0)), Triple(Arg(1)));
                    break;
                case "colorify":
                    Colorify(Triple(Arg(0)), Triple(Arg(1)));
                    break;
                case "normal":
                    Normal(Int(0) > 0 ? Int(0) : 3);
                    break;
                case "dup":
                    Dup(Int(0), Int(1));
                    break;
                case "mix":
                    Mix([.. Enumerable.Range(0, 4).TakeWhile(i => Arg(i).Length > 0 && Int(i) >= 0).Select(Int)]);
                    break;
                case "grey":
                    Mix(_alpha ? [0, 3] : [0]);
                    break;
                case "offset":
                    Offset(Int(0), Int(1));
                    break;
                case "rotate":
                    if (Int(0) is >= 1 and <= 7)
                    {
                        var (flipX, flipY, swap) = CubeUv.Rotations[Int(0)];
                        Reorient(flipX, flipY, swap, normals);
                    }
                    break;
                case "reorient":
                    Reorient(Int(0) > 0, Int(1) > 0, Int(2) > 0, normals);
                    break;
                // how the image is stored in video memory or shown in menus, not what it shows
                case "dds" or "compress" or "nocompress" or "noswizzle" or "thumbnail":
                    break;
                default:
                    all = false;
                    break;
            }
        }
        return all;
    }

    /// <summary>Three numbers as the games read them: <c>a/b/c</c>, or one for all three.</summary>
    private static Vector3 Triple(string text)
    {
        if (text.Length == 0) return Vector3.Zero;
        string[] parts = text.Split('/');
        float x = CubeScript.ParseFloat(parts[0]);
        return parts.Length == 1 ? new Vector3(x) : new Vector3(x, CubeScript.ParseFloat(parts[1]), parts.Length > 2 ? CubeScript.ParseFloat(parts[2]) : 0);
    }

    private static byte Byte(float v) => (byte)Math.Clamp(v, 0f, 255f);

    private void Mad(Vector3 mul, Vector3 add)
    {
        var px = _image.Pixels;
        for (int i = 0; i < px.Length; i += 4)
            for (int k = 0; k < 3; k++) px[i + At(k)] = Byte(px[i + At(k)] * mul[k] + 255 * add[k]);
    }

    private void Colorify(Vector3 color, Vector3 weights)
    {
        if (weights == Vector3.Zero) weights = new Vector3(0.21f, 0.72f, 0.07f);
        var px = _image.Pixels;
        for (int i = 0; i < px.Length; i += 4)
        {
            float lum = px[i + 2] * weights.X + px[i + 1] * weights.Y + px[i] * weights.Z;
            for (int k = 0; k < 3; k++) px[i + At(k)] = Byte(lum * color[k]);
        }
    }

    private void Dup(int from, int to)
    {
        if (from < 0 || to < 0 || from == to || Math.Max(from, to) >= (_alpha ? 4 : 3)) return;
        var px = _image.Pixels;
        for (int i = 0; i < px.Length; i += 4) px[i + At(to)] = px[i + At(from)];
    }

    /// <summary>New channels from old ones: one gives grey, two grey and alpha, three a colour, four a colour and alpha.</summary>
    private void Mix(int[] channels)
    {
        if (channels.Length == 0) return;
        var from = channels.Select(c => At(c > 2 && !_alpha ? 0 : c)).ToArray();
        bool grey = from.Length < 3;
        var px = _image.Pixels;
        for (int i = 0; i < px.Length; i += 4)
        {
            byte r = px[i + from[0]], g = grey ? r : px[i + from[1]], b = grey ? r : px[i + from[2]];
            byte a = from.Length is 2 or 4 ? px[i + from[^1]] : (byte)255;
            (px[i], px[i + 1], px[i + 2], px[i + 3]) = (b, g, r, a);
        }
        (_alpha, _grey) = (from.Length is 2 or 4, grey);
    }

    /// <summary>A normal map from the heights in the red channel.</summary>
    private void Normal(int emphasis)
    {
        int w = _image.Width, h = _image.Height;
        var made = new BgraImage(w, h);
        int Red(int x, int y) => _image.Pixels[(y * w + x) * 4 + 2];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var n = Vector3.Normalize(new Vector3(Red((x + w - 1) % w, y) - Red((x + 1) % w, y), Red(x, (y + h - 1) % h) - Red(x, (y + 1) % h), 255f / emphasis));
                made.Set(x, y, Byte(127.5f + n.Z * 127.5f), Byte(127.5f + n.Y * 127.5f), Byte(127.5f + n.X * 127.5f), 255);
            }
        (_image, _alpha, _grey) = (made, false, false);
    }

    private void Offset(int offsetX, int offsetY)
    {
        int w = _image.Width, h = _image.Height, ox = Math.Max(offsetX, 0) % w, oy = Math.Max(offsetY, 0) % h;
        if (ox != 0 || oy != 0) Move(w, h, (x, y) => ((x + ox) % w, (y + oy) % h));
    }

    private void Reorient(bool flipX, bool flipY, bool swap, bool normals)
    {
        int w = _image.Width, h = _image.Height;
        if (normals)
        {
            var px = _image.Pixels;
            for (int i = 0; i < px.Length; i += 4)
            {
                byte nx = flipX ? (byte)(255 - px[i + 2]) : px[i + 2], ny = flipY ? (byte)(255 - px[i + 1]) : px[i + 1];
                (px[i + 2], px[i + 1]) = swap ? (ny, nx) : (nx, ny);
            }
        }
        Move(swap ? h : w, swap ? w : h, (x, y) =>
        {
            int tx = flipX ? w - 1 - x : x, ty = flipY ? h - 1 - y : y;
            return swap ? (ty, tx) : (tx, ty);
        });
    }

    private void Move(int width, int height, Func<int, int, (int X, int Y)> to)
    {
        var moved = new BgraImage(width, height);
        for (int y = 0; y < _image.Height; y++)
            for (int x = 0; x < _image.Width; x++)
            {
                var (b, g, r, a) = _image.Get(x, y);
                var (tx, ty) = to(x, y);
                moved.Set(tx, ty, b, g, r, a);
            }
        _image = moved;
    }

    /// <summary>
    /// One value per pixel: how much the image shines as a specular map (the mean of its colours), or a channel
    /// (<paramref name="channel"/>: 0 red, 3 alpha; 255 everywhere for the alpha of an image without one).
    /// </summary>
    public byte[] Grey(int? channel)
    {
        var px = _image.Pixels;
        var grey = new byte[px.Length / 4];
        for (int i = 0, p = 0; i < grey.Length; i++, p += 4)
            grey[i] = channel is { } c ? px[p + At(c)] : (byte)((px[p] + px[p + 1] + px[p + 2]) / 3);
        return grey;
    }

    /// <summary>One value per pixel as the games take an image given as another's alpha: its alpha channel, else how bright it is.</summary>
    public byte[] Mask() => Grey(_alpha && !_grey ? 3 : null);

    /// <summary>Turns a normal map whose green points down the image, as the Cube engines read it, into one whose green points up.</summary>
    public void FlipGreen()
    {
        var px = _image.Pixels;
        for (int i = 1; i < px.Length; i += 4) px[i] = (byte)(255 - px[i]);
    }
}
