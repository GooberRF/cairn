using System.Numerics;
using Cairn.Atx.Model;
using Cairn.Atx.Schema;

namespace Cairn.Atx.Playback;

/// <summary>
/// How a texture is drawn on a surface: the parts of <c>[render]</c> and the map sections that change its
/// pixels. <c>[height]</c> is not among them: seen straight on, as here, it changes nothing.
/// </summary>
/// <param name="WrapU">What shows past the left and right edges.</param>
/// <param name="WrapV">What shows past the top and bottom edges.</param>
/// <param name="AlphaTest">The alpha below which nothing is drawn, 0 to 1; 0 is off.</param>
/// <param name="SelfIllumination">The least light the texture is drawn with, 0 to 1.</param>
/// <param name="DetailScale">How often the detail texture repeats across the width of this one.</param>
/// <param name="DetailStrength">How strongly the detail texture shows; 0 is not at all.</param>
public sealed record SurfaceSettings(
    AtxWrapMode WrapU = AtxWrapMode.Repeat,
    AtxWrapMode WrapV = AtxWrapMode.Repeat,
    double AlphaTest = 0,
    double SelfIllumination = 0,
    double DetailScale = AtxSchema.DefaultDetailScale,
    double DetailStrength = 0)
{
    /// <summary>The light on the surface, 0 (dark) to 1 (the texture's own colours).</summary>
    public double Light { get; init; } = 1;

    /// <summary>What the texture's colours are multiplied by.</summary>
    public AtxColor Tint { get; init; } = AtxColor.White;

    /// <summary>What the glow map is multiplied by now, see <see cref="SurfacePixels.GlowTint"/>; 0 is no glow.</summary>
    public (double R, double G, double B) Glow { get; init; }

    /// <summary>How deep the bumps of the normal map look; 0 is flat.</summary>
    public double NormalStrength { get; init; }

    /// <summary>How bright the highlights are; 0 is none.</summary>
    public double SpecularStrength { get; init; }

    /// <summary>The larger, the smaller the highlights.</summary>
    public double Gloss { get; init; } = AtxSchema.DefaultGloss;

    /// <summary>Whether the highlights need the specular map: the file names one, so without it the game shows none.</summary>
    public bool SpecularNeedsMap { get; init; }

    /// <summary>Where the light hangs over the surface that is shown, 0 to 1 from its left edge.</summary>
    public double LightU { get; init; } = DefaultLightU;

    /// <summary>The same from its top edge.</summary>
    public double LightV { get; init; } = DefaultLightV;

    /// <summary>Where the light hangs at first: to one side, so that bumps show.</summary>
    public const double DefaultLightU = 0.3, DefaultLightV = 0.25;

    /// <summary>
    /// What every colour is multiplied by. The game takes the larger of the lit colour and the
    /// self-illuminated one per channel; with the same texture in both, that is the larger factor.
    /// </summary>
    public double Brightness => Math.Clamp(Math.Max(Light, SelfIllumination), 0, 1);

    /// <summary>
    /// The settings of a document, with the limits and defaults the game applies, in full light and
    /// <paramref name="seconds"/> after the level loaded, which is what a pulsing glow goes by.
    /// </summary>
    public static SurfaceSettings FromModel(AtxModel model, double seconds = 0)
    {
        ArgumentNullException.ThrowIfNull(model);
        var specular = model.Specular;
        return new SurfaceSettings(
            model.Render.EffectiveWrapU, model.Render.EffectiveWrapV,
            model.Render.EffectiveAlphaTest, model.Render.EffectiveSelfIllumination,
            model.Detail.EffectiveScale, model.Detail.EffectiveTexture is null ? 0 : model.Detail.EffectiveStrength)
        {
            Tint = model.Render.EffectiveColor,
            Glow = model.Glow.EffectiveTexture is null ? default : SurfacePixels.GlowTint(model.Glow, seconds),
            NormalStrength = model.Normal.EffectiveTexture is null ? 0 : model.Normal.EffectiveStrength,
            SpecularStrength = specular.IsUsed ? specular.EffectiveStrength : 0,
            Gloss = specular.EffectiveGloss,
            SpecularNeedsMap = specular.EffectiveTexture is not null,
        };
    }
}

/// <summary>An image with its smaller versions, each half the size of the one before, made when they are asked for.</summary>
public sealed class MipImage
{
    private readonly List<BgraImage> _levels;

    public MipImage(BgraImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        _levels = [image];
    }

    /// <summary>Width in pixels.</summary>
    public int Width => _levels[0].Width;

    /// <summary>Height in pixels.</summary>
    public int Height => _levels[0].Height;

    /// <summary>An image of which only the colour counts. The smaller versions would weigh it by the alpha.</summary>
    public static MipImage WithoutAlpha(BgraImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        var opaque = FormatSimulator.Clone(image);
        for (int i = 3; i < opaque.Pixels.Length; i += 4) opaque.Pixels[i] = 255;
        return new MipImage(opaque);
    }

    /// <summary>The version halved <paramref name="level"/> times, or the smallest there is.</summary>
    internal BgraImage Level(int level)
    {
        lock (_levels)
        {
            while (_levels.Count <= level && _levels[^1] is { } last && (last.Width > 1 || last.Height > 1))
                _levels.Add(ImageResampler.HalveForMip(last, ResampleFilter.Box));
            return _levels[Math.Min(level, _levels.Count - 1)];
        }
    }

    /// <summary>The version to read from when one drawn pixel covers <paramref name="texels"/> of the full-size one.</summary>
    internal BgraImage LevelFor(double texels) => Level(Math.Max(0, (int)Math.Round(Math.Log2(Math.Max(texels, 1)))));
}

/// <summary>The images a surface is drawn with besides the texture itself; null for each that is not there.</summary>
/// <param name="Detail">The detail texture.</param>
/// <param name="Normal">The normal map.</param>
/// <param name="Glow">The glow map.</param>
/// <param name="Specular">The specular map.</param>
public sealed record SurfaceMaps(
    DetailImage? Detail = null, MipImage? Normal = null, MipImage? Glow = null, MipImage? Specular = null)
{
    /// <summary>The texture by itself.</summary>
    public static SurfaceMaps None { get; } = new();
}

/// <summary>A detail texture prepared for drawing: its smaller versions, and the average brightness it is measured against.</summary>
public sealed class DetailImage
{
    /// <summary>Darker than this on average, the game does not use the texture as detail.</summary>
    public const double DarkestMean = 1.0 / 64.0;

    private readonly MipImage _image;

    private DetailImage(BgraImage image, double mean)
    {
        InverseMean = 1 / mean;
        _image = MipImage.WithoutAlpha(image);
    }

    /// <summary>1 divided by the average brightness: a detail pixel of average brightness changes nothing.</summary>
    public double InverseMean { get; }

    /// <summary>Width in pixels.</summary>
    public int Width => _image.Width;

    /// <summary>The average brightness of an image, 0 to 1, as the game measures a detail texture.</summary>
    public static double MeanBrightness(BgraImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        var pixels = image.Pixels;
        double sum = 0;
        for (int i = 0; i < pixels.Length; i += 4)
            sum += (0.114 * pixels[i]) + (0.587 * pixels[i + 1]) + (0.299 * pixels[i + 2]);
        return sum / (255.0 * image.Width * image.Height);
    }

    /// <summary>Prepares a detail texture, or returns null when it is too dark for the game to use.</summary>
    public static DetailImage? Create(BgraImage image)
    {
        double mean = MeanBrightness(image);
        return mean < DarkestMean ? null : new DetailImage(image, mean);
    }

    /// <summary>The version to read from when one drawn pixel covers <paramref name="texels"/> of the full-size one.</summary>
    internal BgraImage LevelFor(double texels) => _image.LevelFor(texels);
}

/// <summary>Which picture a tile of the surface shows. Tiles with equal keys look the same.</summary>
/// <param name="ImageU">0 the texture as it is; mirrored: 1; clamped: -1 or 1 for the left or right edge.</param>
/// <param name="ImageV">The same down the surface.</param>
/// <param name="DetailU">Where in the detail texture the tile starts, 0 to 1.</param>
/// <param name="DetailV">The same down the surface.</param>
public readonly record struct SurfaceTileKey(int ImageU, int ImageV, double DetailU, double DetailV);

/// <summary>The part of a surface that is shown.</summary>
/// <param name="StartU">The texture coordinate at its left edge.</param>
/// <param name="StartV">The texture coordinate at its top edge.</param>
/// <param name="Span">How many tiles it shows across and down.</param>
public readonly record struct SurfaceView(double StartU, double StartV, int Span);

/// <summary>
/// How finely a view is drawn. Its pixels are those of the texture, each one drawn several times or, for a
/// texture larger than it shows, those of a smaller version of it.
/// </summary>
/// <param name="Level">How many times the texture is halved.</param>
/// <param name="Enlarge">Drawn pixels across and down for each pixel of that version.</param>
public readonly record struct SurfaceGrid(int Level, int Enlarge);

/// <summary>
/// The arithmetic of a texture on a surface, as the game's Direct3D 11 renderer does it: scrolling,
/// what shows past the edges, the alpha cutoff, tint, light with self-illumination, bumps and highlights, glow,
/// and the detail texture as seen from up close. Texture coordinates are counted in tiles: tile 0 is the
/// texture itself. The surface is flat and seen straight on.
/// </summary>
public static class SurfacePixels
{
    /// <summary>
    /// What a scroll speed has added to the texture coordinate after <paramref name="seconds"/>. It starts
    /// again after two tiles, where a mirrored texture repeats too.
    /// </summary>
    public static double ScrollOffset(double seconds, double tilesPerSecond) =>
        tilesPerSecond == 0 ? 0 : seconds * tilesPerSecond % 2.0;

    /// <summary>
    /// How far a pulsing glow is towards its <c>pulse_color</c> after <paramref name="seconds"/>, 0 to 1. A
    /// cycle starts at <c>color</c>, reaches <c>pulse_color</c> halfway and goes back, at an even pace; a
    /// speed of 0 stays at <c>color</c>.
    /// </summary>
    public static double PulseShare(double seconds, double cyclesPerSecond)
    {
        if (!(cyclesPerSecond > 0)) return 0;
        double cycles = seconds * cyclesPerSecond;
        return 1 - Math.Abs((2 * (cycles - Math.Floor(cycles))) - 1);
    }

    /// <summary>
    /// What the game multiplies each channel of the glow map (0 to 1) by after <paramref name="seconds"/>,
    /// before it adds the result to the lit colour. It can be more than 1.
    /// </summary>
    public static (double R, double G, double B) GlowTint(AtxGlow glow, double seconds)
    {
        ArgumentNullException.ThrowIfNull(glow);
        double share = PulseShare(seconds, glow.EffectivePulseSpeed), strength = glow.EffectiveStrength;
        AtxColor steady = glow.EffectiveColor, pulse = glow.EffectivePulseColor;
        return (Channel(steady.R, pulse.R), Channel(steady.G, pulse.G), Channel(steady.B, pulse.B));

        double Channel(byte from, byte to) => (from + ((to - from) * share)) / 255.0 * strength;
    }

    /// <summary>The pixel of a texture <paramref name="size"/> pixels wide that shows at <paramref name="texel"/>, counted across tiles.</summary>
    public static int WrapTexel(AtxWrapMode mode, long texel, int size)
    {
        switch (mode)
        {
            case AtxWrapMode.Clamp:
                return (int)Math.Clamp(texel, 0, size - 1);
            case AtxWrapMode.Mirror:
                int there = (int)Mod(texel, 2L * size);
                return there < size ? there : (2 * size) - 1 - there;
            default:
                return (int)Mod(texel, size);
        }
    }

    /// <summary>Whether a pixel with this alpha is drawn.</summary>
    public static bool PassesAlphaTest(byte alpha, double alphaTest) => alpha / 255f >= (float)alphaTest;

    /// <summary>What a detail pixel (0 to 1) multiplies the texture's colour by.</summary>
    public static double DetailFactor(double detail, double inverseMean, double strength) =>
        Math.Max(1 + (((detail * inverseMean) - 1) * strength), 0);

    /// <summary>
    /// The light of the preview: one white lamp over the surface and a little light from everywhere. Lengths are in
    /// the longer side of what is shown. Right below the lamp a flat surface shows its own colours.
    /// </summary>
    private const float Ambient = 0.3f, LampPower = 0.875f, LampHeight = 0.5f, LampReach = 2.5f, EyeHeight = 2f;

    /// <summary>
    /// Which way a point of the surface faces by its normal map: x to the right, y down the picture and z out of
    /// it, with a length of 1. The map's green points up.
    /// </summary>
    /// <param name="red">The map's red, 0 to 1.</param>
    /// <param name="green">The map's green, 0 to 1.</param>
    /// <param name="blue">The map's blue, 0 to 1.</param>
    /// <param name="strengthU">What the sideways part is multiplied by; below 0 on a tile that is mirrored across.</param>
    /// <param name="strengthV">The same for the up and down part.</param>
    public static Vector3 BumpNormal(float red, float green, float blue, float strengthU, float strengthV) =>
        Vector3.Normalize(new Vector3(
            ((red * 2) - 1) * strengthU, -((green * 2) - 1) * strengthV, Math.Max((blue * 2) - 1, 0.01f)));

    /// <summary>
    /// How directly a point faces a light, and how much of the light it mirrors to the eye, both 0 to 1. The
    /// surface itself faces (0, 0, 1); a light behind it reaches no bump on it.
    /// </summary>
    /// <param name="normal">Which way the point faces.</param>
    /// <param name="toLight">The direction of the light.</param>
    /// <param name="toEye">The direction of the eye.</param>
    /// <param name="gloss">The larger, the smaller the highlight.</param>
    public static (float Facing, float Mirrored) Shade(Vector3 normal, Vector3 toLight, Vector3 toEye, float gloss)
    {
        float facing = Facing(normal, toLight);
        if (facing <= 0) return (0, 0);
        float towards = Saturate(Vector3.Dot(normal, Vector3.Normalize(toLight + toEye)));
        return (facing, MathF.Pow(towards, gloss) * Saturate(facing * 8) * Saturate(Vector3.Dot(normal, toEye) * 8));
    }

    private static float Facing(Vector3 normal, Vector3 toLight) =>
        Math.Min(Saturate(Vector3.Dot(normal, toLight)), 4 * Saturate(toLight.Z));

    private static float Saturate(float value) => Math.Clamp(value, 0f, 1f);

    /// <summary>The picture a tile shows.</summary>
    /// <param name="settings">How the surface is drawn.</param>
    /// <param name="maps">What it is drawn with, or null for the texture alone.</param>
    /// <param name="width">Width of the texture in pixels.</param>
    /// <param name="height">Height of the texture in pixels.</param>
    /// <param name="tileU">The tile across; 0 is the texture itself.</param>
    /// <param name="tileV">The tile down.</param>
    public static SurfaceTileKey KeyOf(
        SurfaceSettings settings, SurfaceMaps? maps, int width, int height, int tileU, int tileV)
    {
        ArgumentNullException.ThrowIfNull(settings);
        bool detailed = ShowsDetail(settings, maps);
        return new SurfaceTileKey(
            Side(settings.WrapU, tileU), Side(settings.WrapV, tileV),
            detailed ? Phase(tileU * settings.DetailScale) : 0,
            detailed ? Phase(tileV * settings.DetailScale * height / width) : 0);
    }

    /// <summary>Whether tile 0 is the texture with nothing changed, so that it needs no picture of its own.</summary>
    public static bool IsUnchanged(SurfaceSettings settings, SurfaceMaps? maps)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.Brightness >= 1 && settings.AlphaTest <= 0 && settings.Tint == AtxColor.White
            && !ShowsDetail(settings, maps) && !NeedsView(settings, maps);
    }

    /// <summary>
    /// Whether a surface is drawn as a whole, with <see cref="RenderView"/>, and not from tiles that are kept: with
    /// bumps or highlights every place looks different under the lamp, and a glow may change all the time.
    /// </summary>
    public static bool NeedsView(SurfaceSettings settings, SurfaceMaps? maps)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return NeedsLamp(settings, maps) || ShowsGlow(settings, maps);
    }

    /// <summary>Whether it matters where the lamp is: there are bumps or highlights.</summary>
    public static bool NeedsLamp(SurfaceSettings settings, SurfaceMaps? maps)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return ShowsNormal(settings, maps) || ShowsSpecular(settings, maps);
    }

    /// <summary>
    /// How many drawn pixels each texture pixel gets across and down: more than one only where a detail
    /// texture finer than the texture itself has to show. The result stays within <paramref name="maxSide"/>.
    /// </summary>
    public static int Enlargement(SurfaceSettings settings, SurfaceMaps? maps, int width, int height, int maxSide)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!ShowsDetail(settings, maps)) return 1;
        double needed = Math.Ceiling(maps!.Detail!.Width * settings.DetailScale / width);
        return (int)Math.Clamp(needed, 1, Math.Max(1, maxSide / Math.Max(width, height)));
    }

    /// <summary>
    /// Draws one tile in even light, without bumps and highlights (see <see cref="NeedsView"/>). An edge that is
    /// stretched over a whole clamped tile comes out one pixel wide (or high) when there is no detail over it, for
    /// the caller to stretch.
    /// </summary>
    public static BgraImage RenderTile(
        BgraImage texture, SurfaceMaps? maps, SurfaceSettings settings, int tileU, int tileV, int maxSide)
    {
        ArgumentNullException.ThrowIfNull(texture);
        ArgumentNullException.ThrowIfNull(settings);
        int width = texture.Width, height = texture.Height;
        bool detailed = ShowsDetail(settings, maps);
        int enlarge = Enlargement(settings, maps, width, height, maxSide);
        var result = new BgraImage(
            !detailed && settings.WrapU == AtxWrapMode.Clamp && tileU != 0 ? 1 : width * enlarge,
            !detailed && settings.WrapV == AtxWrapMode.Clamp && tileV != 0 ? 1 : height * enlarge);
        var part = new Part(texture, enlarge, (long)tileU * width * enlarge, (long)tileV * height * enlarge, (double)height / width);
        Draw(part, maps ?? SurfaceMaps.None, settings, null, result);
        return result;
    }

    /// <summary>
    /// How finely to draw a view: with about the pixels it takes up on screen, and never more than
    /// <paramref name="maxPixels"/> in all.
    /// </summary>
    /// <param name="width">Width of the texture in pixels.</param>
    /// <param name="height">Height of the texture in pixels.</param>
    /// <param name="span">Tiles across and down.</param>
    /// <param name="tileWidth">How wide a tile is on screen, in pixels.</param>
    /// <param name="maxPixels">The most pixels the whole view may have.</param>
    public static SurfaceGrid GridFor(int width, int height, int span, double tileWidth, long maxPixels)
    {
        double tilePixels = (double)width * height * span * span;
        double fits = Math.Sqrt(maxPixels / tilePixels), shown = Math.Max(tileWidth, 1) / width;
        double scale = Math.Min(fits, shown) + 1e-6; // a whole number of times stays one
        if (scale >= 1) return new SurfaceGrid(0, (int)scale);
        // A smaller version is chosen so that it still has a pixel for each one on screen, if that many are allowed.
        double halvings = Math.Log2(1 / scale);
        return new SurfaceGrid((int)(fits < shown ? Math.Ceiling(halvings) : Math.Floor(halvings)), 1);
    }

    /// <summary>
    /// Draws the part of a surface that is shown, with the lamp over it, as one picture. Its first pixel is the one
    /// the view starts in, which <see cref="ViewStart"/> places; more than one tile across, it is a pixel wider and
    /// higher than the view, so that it covers a view that starts between two pixels.
    /// </summary>
    /// <param name="texture">The texture.</param>
    /// <param name="maps">What it is drawn with, or null for the texture alone.</param>
    /// <param name="settings">How the surface is drawn.</param>
    /// <param name="view">The part that is shown.</param>
    /// <param name="grid">How finely, see <see cref="GridFor"/>.</param>
    /// <param name="reuse">An earlier picture to draw over when it has the right size, or null.</param>
    public static BgraImage RenderView(
        MipImage texture, SurfaceMaps? maps, SurfaceSettings settings, SurfaceView view, SurfaceGrid grid, BgraImage? reuse = null)
    {
        ArgumentNullException.ThrowIfNull(texture);
        ArgumentNullException.ThrowIfNull(settings);
        maps ??= SurfaceMaps.None;
        var image = texture.Level(grid.Level);
        int width = image.Width * grid.Enlarge, height = image.Height * grid.Enlarge, more = view.Span > 1 ? 1 : 0;
        int columns = (view.Span * width) + more, rows = (view.Span * height) + more;
        var result = reuse is { } old && old.Width == columns && old.Height == rows ? old : new BgraImage(columns, rows);
        var part = new Part(image, grid.Enlarge,
            (long)Math.Floor(view.StartU * width), (long)Math.Floor(view.StartV * height), (double)texture.Height / texture.Width);
        var lamp = NeedsLamp(settings, maps) ? new Lamp(settings, view, part, texture.Width, texture.Height) : null;
        Draw(part, maps, settings, lamp, result);
        return result;
    }

    /// <summary>
    /// Where the picture of <see cref="RenderView"/> lies: the texture coordinates of its left and top edge, and its
    /// width and height in tiles.
    /// </summary>
    public static (double U, double V, double Width, double Height) ViewStart(
        MipImage texture, SurfaceView view, SurfaceGrid grid, BgraImage picture)
    {
        ArgumentNullException.ThrowIfNull(texture);
        ArgumentNullException.ThrowIfNull(picture);
        var image = texture.Level(grid.Level);
        double width = image.Width * grid.Enlarge, height = image.Height * grid.Enlarge;
        return (Math.Floor(view.StartU * width) / width, Math.Floor(view.StartV * height) / height,
            picture.Width / width, picture.Height / height);
    }

    /// <summary>What a picture shows: from which image, how large its pixels are drawn, and where on the surface it starts.</summary>
    /// <param name="Image">The texture, or a smaller version of it.</param>
    /// <param name="Enlarge">Drawn pixels across and down for each of its pixels.</param>
    /// <param name="FirstX">The first drawn pixel, counted from the left edge of tile 0.</param>
    /// <param name="FirstY">The same from its top edge.</param>
    /// <param name="Aspect">Height of the texture divided by its width.</param>
    private sealed record Part(BgraImage Image, int Enlarge, long FirstX, long FirstY, double Aspect)
    {
        /// <summary>Drawn pixels across a tile.</summary>
        public int Width => Image.Width * Enlarge;

        /// <summary>Drawn pixels down a tile.</summary>
        public int Height => Image.Height * Enlarge;
    }

    /// <summary>Where the lamp and the eye are, seen from the pixels of a picture.</summary>
    private sealed class Lamp
    {
        private readonly float _firstX, _firstY, _perPixelX, _perPixelY;
        private readonly Vector3 _lamp, _eye;

        public Lamp(SurfaceSettings settings, SurfaceView view, Part part, int textureWidth, int textureHeight)
        {
            double longer = Math.Max(textureWidth, textureHeight) * (double)view.Span;
            double tileWidth = textureWidth / longer, tileHeight = textureHeight / longer;
            _perPixelX = (float)(tileWidth / part.Width);
            _perPixelY = (float)(tileHeight / part.Height);
            _firstX = (float)((((part.FirstX + 0.5) / part.Width) - view.StartU) * tileWidth);
            _firstY = (float)((((part.FirstY + 0.5) / part.Height) - view.StartV) * tileHeight);
            float across = (float)(tileWidth * view.Span), down = (float)(tileHeight * view.Span);
            _lamp = new Vector3((float)settings.LightU * across, (float)settings.LightV * down, LampHeight);
            _eye = new Vector3(across / 2, down / 2, EyeHeight);
            // One repeat of the texture is as wide and as high as its pixels say; the bumps of its longer side are flatter.
            double shorter = Math.Min(textureWidth, textureHeight);
            BumpU = (float)(settings.NormalStrength * shorter / textureWidth);
            BumpV = (float)(settings.NormalStrength * shorter / textureHeight);
        }

        public float BumpU { get; }

        public float BumpV { get; }

        /// <summary>The direction of the lamp and of the eye from a pixel, and how much of the lamp's light arrives.</summary>
        public (Vector3 ToLamp, Vector3 ToEye, float Power) From(int x, int y)
        {
            var point = new Vector3(_firstX + (x * _perPixelX), _firstY + (y * _perPixelY), 0);
            var toLamp = _lamp - point;
            float distance = toLamp.Length();
            return (toLamp / distance, Vector3.Normalize(_eye - point), LampPower * Saturate(1 - (distance / LampReach)));
        }
    }

    /// <summary>A map stretched over the texture, read with the texture's own wrapping.</summary>
    private sealed class Layer
    {
        private readonly BgraImage _image;
        private readonly Sample[] _across;
        private readonly Part _part;
        private readonly AtxWrapMode _wrapV;

        public Layer(MipImage map, SurfaceSettings settings, Part part, int columns)
        {
            _part = part;
            _wrapV = settings.WrapV;
            _image = map.LevelFor(Math.Max((double)map.Width / part.Width, (double)map.Height / part.Height));
            _across = new Sample[columns];
            for (int x = 0; x < columns; x++)
                _across[x] = Sample.At((part.FirstX + x + 0.5) / part.Width, _image.Width, settings.WrapU);
        }

        public Sample Down(int y) => Sample.At((_part.FirstY + y + 0.5) / _part.Height, _image.Height, _wrapV);

        /// <summary>One channel, 0 to 1.</summary>
        public double At(int x, Sample down, int channel) => Read(_image, _across[x], down, channel);
    }

    /// <summary>
    /// Draws the pixels of a picture in the order the game does: the texture with its tint and detail, light with
    /// highlights, self-illumination as the least there is, and the glow on top.
    /// </summary>
    private static void Draw(Part part, SurfaceMaps maps, SurfaceSettings settings, Lamp? lamp, BgraImage result)
    {
        var image = part.Image;
        int width = image.Width, height = image.Height, enlarge = part.Enlarge;
        var columns = new int[result.Width];
        for (int x = 0; x < columns.Length; x++)
            columns[x] = WrapTexel(settings.WrapU, FloorDivide(part.FirstX + x, enlarge), width) * 4;

        double brightness = settings.Brightness, light = settings.Light, self = settings.SelfIllumination;
        double[] tint = [settings.Tint.B / 255.0, settings.Tint.G / 255.0, settings.Tint.R / 255.0];
        var drawn = new bool[256];
        var lit = new byte[3 * 256];
        for (int i = 0; i < 256; i++)
        {
            drawn[i] = PassesAlphaTest((byte)i, settings.AlphaTest);
            for (int c = 0; c < 3; c++) lit[(c * 256) + i] = (byte)((i * tint[c] * brightness) + 0.5);
        }

        // Both axes of the detail are measured in widths of the texture, so its tiles keep their shape
        // whatever the shape of the texture. It runs on across tiles: it is not mirrored or clamped.
        double perColumn = settings.DetailScale / part.Width, perRow = settings.DetailScale * part.Aspect / part.Height;
        var detail = ShowsDetail(settings, maps) ? maps.Detail : null;
        var level = detail?.LevelFor(detail.Width * perColumn);
        var across = level is null ? [] : new Sample[result.Width];
        for (int x = 0; x < across.Length; x++) across[x] = Sample.At((part.FirstX + x + 0.5) * perColumn, level!.Width);

        var glow = ShowsGlow(settings, maps) ? new Layer(maps.Glow!, settings, part, result.Width) : null;
        double[] glowTint = [settings.Glow.B * 255, settings.Glow.G * 255, settings.Glow.R * 255];
        var normal = lamp is not null && ShowsNormal(settings, maps) ? new Layer(maps.Normal!, settings, part, result.Width) : null;
        var mirrored = new bool[normal is null || settings.WrapU != AtxWrapMode.Mirror ? 0 : result.Width];
        for (int x = 0; x < mirrored.Length; x++) mirrored[x] = IsOdd(FloorDivide(part.FirstX + x, part.Width));
        bool shines = lamp is not null && ShowsSpecular(settings, maps);
        var shine = shines && maps.Specular is { } map ? new Layer(map, settings, part, result.Width) : null;
        float gloss = (float)settings.Gloss;
        bool plain = level is null && glow is null && lamp is null;

        void Row(int y)
        {
            int source = WrapTexel(settings.WrapV, FloorDivide(part.FirstY + y, enlarge), height) * image.Stride;
            var from = image.Pixels;
            var to = result.Pixels;
            int at = y * result.Stride;
            var detailDown = level is null ? default : Sample.At((part.FirstY + y + 0.5) * perRow, level.Height);
            var glowDown = glow?.Down(y) ?? default;
            var normalDown = normal?.Down(y) ?? default;
            var shineDown = shine?.Down(y) ?? default;
            float bumpV = lamp is null ? 0
                : settings.WrapV == AtxWrapMode.Mirror && IsOdd(FloorDivide(part.FirstY + y, part.Height)) ? -lamp.BumpV : lamp.BumpV;
            for (int x = 0; x < columns.Length; x++, at += 4)
            {
                int pixel = source + columns[x];
                byte alpha = from[pixel + 3];
                if (!drawn[alpha])
                {
                    to[at] = to[at + 1] = to[at + 2] = to[at + 3] = 0;
                    continue;
                }
                to[at + 3] = alpha;
                if (plain)
                {
                    to[at] = lit[from[pixel]];
                    to[at + 1] = lit[256 + from[pixel + 1]];
                    to[at + 2] = lit[512 + from[pixel + 2]];
                    continue;
                }

                double factor = brightness, highlight = 0;
                if (lamp is not null)
                {
                    var (toLamp, toEye, power) = lamp.From(x, y);
                    var facing = normal is null ? Vector3.UnitZ : BumpNormal(
                        (float)normal.At(x, normalDown, 2), (float)normal.At(x, normalDown, 1), (float)normal.At(x, normalDown, 0),
                        mirrored.Length > 0 && mirrored[x] ? -lamp.BumpU : lamp.BumpU, bumpV);
                    if (shines)
                    {
                        var (direct, shown) = Shade(facing, toLamp, toEye, gloss);
                        factor = light * (Ambient + (power * direct));
                        highlight = 255 * light * power * shown * settings.SpecularStrength * (shine?.At(x, shineDown, 2) ?? 1);
                    }
                    else factor = light * (Ambient + (power * Facing(facing, toLamp)));
                }
                for (int c = 0; c < 3; c++)
                {
                    double colour = from[pixel + c] * tint[c];
                    if (level is not null) colour *= DetailFactor(Read(level, across[x], detailDown, c), detail!.InverseMean, settings.DetailStrength);
                    double value = Math.Max((colour * factor) + highlight, colour * self);
                    if (glow is not null) value += glow.At(x, glowDown, c) * glowTint[c];
                    to[at + c] = (byte)Math.Min(255, value + 0.5);
                }
            }
        }

        if ((long)result.Width * result.Height < 64 * 1024) for (int y = 0; y < result.Height; y++) Row(y);
        else Parallel.For(0, result.Height, Row);
    }

    private static bool ShowsDetail(SurfaceSettings settings, SurfaceMaps? maps) =>
        maps?.Detail is not null && settings.DetailStrength > 0;

    private static bool ShowsNormal(SurfaceSettings settings, SurfaceMaps? maps) =>
        maps?.Normal is not null && settings.NormalStrength > 0;

    private static bool ShowsSpecular(SurfaceSettings settings, SurfaceMaps? maps) =>
        settings.SpecularStrength > 0 && (maps?.Specular is not null || !settings.SpecularNeedsMap);

    private static bool ShowsGlow(SurfaceSettings settings, SurfaceMaps? maps) =>
        maps?.Glow is not null && settings.Glow is not (0, 0, 0);

    private static bool IsOdd(long tile) => (tile & 1) != 0;

    private static long FloorDivide(long value, int by) => value >= 0 ? value / by : -((-value + by - 1) / by);

    private static int Side(AtxWrapMode mode, int tile) => mode switch
    {
        AtxWrapMode.Clamp => Math.Sign(tile),
        AtxWrapMode.Mirror => tile & 1,
        _ => 0,
    };

    private static double Phase(double repeats)
    {
        double phase = Math.Round(repeats - Math.Floor(repeats), 6);
        return phase >= 1 ? 0 : phase;
    }

    private static long Mod(long value, long size) => ((value % size) + size) % size;

    /// <summary>The two neighbouring pixels a position falls between, and how far it is towards the second.</summary>
    private readonly record struct Sample(int First, int Second, double Share)
    {
        public static Sample At(double repeats, int size)
        {
            double at = ((repeats - Math.Floor(repeats)) * size) - 0.5;
            int first = (int)Math.Floor(at);
            return new Sample((int)Mod(first, size), (int)Mod(first + 1L, size), at - first);
        }

        public static Sample At(double repeats, int size, AtxWrapMode mode)
        {
            if (mode == AtxWrapMode.Repeat) return At(repeats, size);
            double at = (repeats * size) - 0.5;
            long first = (long)Math.Floor(at);
            return new Sample(WrapTexel(mode, first, size), WrapTexel(mode, first + 1, size), at - first);
        }
    }

    /// <summary>One channel of the image between four pixels, 0 to 1.</summary>
    private static double Read(BgraImage image, Sample across, Sample down, int channel)
    {
        var pixels = image.Pixels;
        int top = (down.First * image.Stride) + channel, bottom = (down.Second * image.Stride) + channel;
        double upper = pixels[top + (across.First * 4)] + ((pixels[top + (across.Second * 4)] - pixels[top + (across.First * 4)]) * across.Share);
        double lower = pixels[bottom + (across.First * 4)] + ((pixels[bottom + (across.Second * 4)] - pixels[bottom + (across.First * 4)]) * across.Share);
        return (upper + ((lower - upper) * down.Share)) / 255.0;
    }
}
