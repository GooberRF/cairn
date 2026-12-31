using System.Globalization;
using Cairn.Formats.Imaging;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;

namespace Cairn.Lvl.Conversion;

/// <summary>What became of the textures on cubes with the alpha material, per texture index, and what was left out.</summary>
internal sealed class CubeSeeThroughCounts
{
    /// <summary>Texture indices on such cubes, and those of them that stay see-through.</summary>
    public int Textures, Carried;

    /// <summary>Of those carried: the ones whose opacity an image gives pixel by pixel.</summary>
    public int PerPixel;

    /// <summary>The see-through copies written.</summary>
    public int Files;

    /// <summary>Textures the game draws at opacity 0 (textured invisible), and those it draws opaque.</summary>
    public int Invisible, Opaque;

    /// <summary>Textures whose image could not be read, so that no see-through copy could be made.</summary>
    public int NotCarried;

    // left out, of the textures carried or invisible
    public int BackFaces, Refraction;

    /// <summary>Images that give the opacity and are missing or could not be read (the image's own alpha is used).</summary>
    public SortedSet<string> Missing { get; } = new(StringComparer.Ordinal);
}

/// <summary>
/// The textures of cubes with the alpha material, whose faces the games blend over what is behind them: at the opacity
/// <c>texalpha</c> gives the front, times the opacity an image gives pixel by pixel when the shader reads one. Red
/// Faction blends a detail brush's face by its texture's alpha, so each gets a copy of its image with that opacity as
/// its alpha channel, named after the image with <see cref="SeeThroughSuffix"/>; equal ones share a copy.
/// </summary>
internal sealed partial class CubeTextureSet
{
    /// <summary>What the see-through copy of an image adds to its name.</summary>
    private const string SeeThroughSuffix = "_a";

    /// <summary>How a texture index looks on a cube with the alpha material: the texture's name, and whether that is see-through.</summary>
    private readonly record struct SeeThroughTexture(string Name, bool Blends);

    private readonly Dictionary<int, SeeThroughTexture> _seeThrough = [];
    private readonly Dictionary<string, SeeThroughTexture> _seeThroughByLook = new(StringComparer.Ordinal);

    /// <summary>What was carried and left out, or null when no such cube shows a texture.</summary>
    public CubeSeeThroughCounts? SeeThrough { get; private set; }

    /// <summary>Whether a used index is see-through on a cube with the alpha material.</summary>
    public bool IsSeeThrough(int index) => _seeThrough.TryGetValue(index, out var see) && see.Blends;

    private void PrepareSeeThrough(CancellationToken ct)
    {
        foreach (int index in _usedAlpha)
        {
            ct.ThrowIfCancellationRequested();
            var image = _byIndex[index].Image;
            if (ReferenceEquals(image, _sky)) continue;
            var counts = SeeThrough ??= new CubeSeeThroughCounts();
            counts.Textures++;
            var see = SeeThroughOf(image, materials?.Invoke(index), counts);
            if (see.Name == image.Name) EnsureWritten(image);
            _seeThrough[index] = see;
        }
    }

    private SeeThroughTexture SeeThroughOf(Image image, CubeFaceMaterial? m, CubeSeeThroughCounts counts)
    {
        var plain = new SeeThroughTexture(image.Name, false);
        if (!image.Found || image.Unreadable)
        {
            counts.NotCarried++;
            return plain;
        }
        // Sauerbraten draws a cube whose texture has both opacities 0 with the ordinary ones; Tesseract does not draw it
        if (m is { Game: CubeGame.Sauerbraten, AlphaFront: 0, AlphaBack: 0 })
        {
            counts.Opaque++;
            return plain;
        }
        // an index past the map's slots shows the game's missing-texture image at the opacity no slot changed
        float front = m?.AlphaFront ?? OgzVSlot.DefaultAlphaFront;
        string pixels = "";
        byte[]? opacity = null;
        int width = 0, height = 0;
        if (m is not null && front > 0 && m.Does(CubeShaderUses.Alpha)) (pixels, opacity, width, height) = Opacity(m, counts);
        if (opacity is not null && !opacity.AsSpan().ContainsAnyExcept((byte)255)) (pixels, opacity) = ("", null);
        string look = string.Create(CultureInfo.InvariantCulture, $"{image.Key}|{front:R}|{pixels}");
        if (!_seeThroughByLook.TryGetValue(look, out var see))
        {
            see = Bake(image, plain, front, opacity, width, height, counts);
            _seeThroughByLook[look] = see;
        }
        if (see == plain)
        {
            counts.Opaque++;
            return see;
        }
        if (m?.AlphaBack > 0) counts.BackFaces++;
        if (m?.Refraction > 0) counts.Refraction++;
        if (!see.Blends)
        {
            counts.Invisible++;
            return see;
        }
        counts.Carried++;
        if (opacity is not null) counts.PerPixel++;
        return see;
    }

    /// <summary>The look of an image at an opacity: itself when opaque all over, the invisible texture when nothing of it shows, else a copy with the opacity as its alpha.</summary>
    private SeeThroughTexture Bake(Image image, SeeThroughTexture plain, float front, byte[]? opacity, int width, int height, CubeSeeThroughCounts counts)
    {
        byte Alpha(byte pixel) => (byte)Math.Round((double)front * pixel, MidpointRounding.AwayFromZero);
        var alpha = opacity is null ? [Alpha(255)] : Array.ConvertAll(opacity, Alpha);
        if (!alpha.AsSpan().ContainsAnyExcept((byte)255)) return plain;
        if (!alpha.AsSpan().ContainsAnyExcept((byte)0)) return new SeeThroughTexture(InvisibleTexture, false);
        string name = SuffixedName(image, SeeThroughSuffix, Extension, "see-through");
        if (!copy) return new SeeThroughTexture(name, true);
        var made = ImageDecoder.Decode(files!.Read(image.Path!)!, Path.GetFileName(image.Path!));
        if (alpha.Length > 1 && (width, height) != (made.Width, made.Height))
        {
            // the games size the mask to the image
            var mask = new BgraImage(width, height);
            for (int i = 0; i < alpha.Length; i++) mask.Pixels[4 * i] = mask.Pixels[4 * i + 1] = mask.Pixels[4 * i + 2] = mask.Pixels[4 * i + 3] = alpha[i];
            mask = ImageResampler.Resize(mask, made.Width, made.Height, ResampleFilter.Triangle);
            alpha = new byte[made.Width * made.Height];
            for (int i = 0; i < alpha.Length; i++) alpha[i] = mask.Pixels[4 * i + 3];
        }
        for (int i = 0; i < made.Pixels.Length / 4; i++) made.Pixels[4 * i + 3] = alpha.Length > 1 ? alpha[i] : alpha[0];
        _sides.Add(new LvlSideFile(name, TgaWriter.Write(made, includeAlpha: true)));
        counts.Files++;
        return new SeeThroughTexture(name, true);
    }

    /// <summary>
    /// The opacity a shader reads pixel by pixel, with what it came from. The games put another image of the slot into
    /// the alpha of the one the shader reads (their <c>texture</c> code's combining rules): into the diffuse image's the
    /// specular map's brightness if there is one, else the alpha image; into the normal map's the height map, else the
    /// alpha image. Sauerbraten gives an image to the first that takes it; Tesseract gives the diffuse image none when the
    /// slot has a normal map. Without one the image's own alpha counts.
    /// </summary>
    private (string From, byte[]? Opacity, int Width, int Height) Opacity(CubeFaceMaterial m, CubeSeeThroughCounts counts)
    {
        bool tesseract = m.Game == CubeGame.Tesseract;
        string? Image(CubeMapKind kind) => m.Maps.GetValueOrDefault(kind);
        var tries = new List<(string? Name, Func<CubeMapImage, byte[]> Take)>();
        if (m.AlphaFromNormalMap)
        {
            if (Image(CubeMapKind.Depth) is { } depth) tries.Add((depth, i => i.Grey(0)));
            else if (tesseract || Image(CubeMapKind.Spec) is not null) tries.Add((Image(CubeMapKind.Alpha), i => i.Mask()));
            tries.Add((Image(CubeMapKind.Normal), i => i.Grey(3)));
        }
        else
        {
            if (Image(CubeMapKind.Spec) is { } spec) tries.Add((spec, i => i.Grey(null)));
            else if (!tesseract || Image(CubeMapKind.Normal) is null) tries.Add((Image(CubeMapKind.Alpha), i => i.Mask()));
            tries.Add((m.Diffuse, i => i.Grey(3)));
        }
        foreach (var (name, take) in tries)
        {
            if (name is null || name.StartsWith('<') && name.EndsWith('>') || PathOf(m.Game, name) is not { } path) continue;
            try
            {
                if (files?.Read(path) is { } bytes)
                {
                    var image = CubeMapImage.Decode(bytes, Path.GetFileName(path));
                    // the copy of the diffuse image is made without its commands
                    if (name != m.Diffuse) image.Run(name, normals: false);
                    return (name, take(image), image.Image.Width, image.Image.Height);
                }
            }
            catch (Exception e) when (IsUnreadable(e))
            {
            }
            counts.Missing.Add(path);
        }
        return ("", null, 0, 0);
    }

    /// <summary>Adds the report lines on see-through textures under <paramref name="code"/>.</summary>
    private void ReportSeeThrough(LvlReportBuilder r, string code)
    {
        if (SeeThrough is not { } s) return;
        static string N(int n) => n.ToString("N0", CultureInfo.InvariantCulture);
        r.Info(code, $"See-through geometry: {N(s.Carried)} of {LvlReportBuilder.Count(s.Textures, "texture")} on cubes with the alpha material {(s.Carried == 1 ? "is" : "are")} see-through ({N(s.PerPixel)} pixel by pixel)"
            + (copy ? $", in {LvlReportBuilder.Count(s.Files, "copy", "copies")} of {(s.Files == 1 ? "its image" : "their images")} with the opacity as alpha channel" : "; the copies with the opacity as alpha channel are named, not written")
            + (s.Invisible > 0 ? $"; {N(s.Invisible)} the game draws at opacity 0 {(s.Invisible == 1 ? "is" : "are")} textured {InvisibleTexture}, solid all the same" : "")
            + (s.Opaque > 0 ? $"; {N(s.Opaque)} the game draws opaque {(s.Opaque == 1 ? "stays" : "stay")} so" : "") + ".", LvlIssueKind.Approximated);
        if (s.BackFaces + s.Refraction > 0)
            r.Info(code, $"Not carried of see-through textures: the opacity of the faces' backs on {N(s.BackFaces)} (Red Faction draws no face from behind), the bending of what is behind on {N(s.Refraction)}.", LvlIssueKind.Dropped);
        if (s.NotCarried > 0)
            r.Warning(code, $"{LvlReportBuilder.Count(s.NotCarried, "texture", "textures")} on cubes with the alpha material could not be made see-through (no image to read); drawn opaque.", LvlIssueKind.Dropped);
        if (s.Missing.Count > 0)
            r.Warning(code, $"{LvlReportBuilder.Count(s.Missing.Count, "image that gives", "images that give")} the opacity of a see-through texture {(s.Missing.Count == 1 ? "is" : "are")} missing from the install or could not be read ({List(s.Missing)}); the next image the game would read is used.", LvlIssueKind.Approximated);
    }
}
