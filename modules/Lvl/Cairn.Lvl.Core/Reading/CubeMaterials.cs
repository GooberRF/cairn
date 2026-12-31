using System.Text.RegularExpressions;
using Cairn.Lvl.Model;

namespace Cairn.Lvl.Reading;

/// <summary>What an image of a texture slot is for (the first word of a <c>texture</c> command; numbers as Sauerbraten's).</summary>
public enum CubeMapKind
{
    Diffuse = 0,
    Unknown = 1,
    Decal = 2,
    Normal = 3,
    Glow = 4,
    Spec = 5,
    Depth = 6,
    Alpha = 7,
    EnvMap = 8,
}

/// <summary>What a world shader does with a slot's images.</summary>
[Flags]
public enum CubeShaderUses
{
    None = 0,
    /// <summary>Bends the light by the normal map.</summary>
    Normal = 1 << 0,
    /// <summary>Shines, evenly unless <see cref="SpecMap"/> is set too.</summary>
    Spec = 1 << 1,
    /// <summary>Shines by the specular map (without one, by the diffuse image's alpha).</summary>
    SpecMap = 1 << 2,
    /// <summary>Shifts the image by the height map (without one, by the normal map's alpha).</summary>
    Parallax = 1 << 3,
    /// <summary>Adds the glow map.</summary>
    Glow = 1 << 4,
    /// <summary>Fades the glow between two colours.</summary>
    PulseGlow = 1 << 5,
    /// <summary>Reflects an environment map.</summary>
    Env = 1 << 6,
    /// <summary>Mixes in a second image (Sauerbraten's decal and pulse shaders).</summary>
    SecondImage = 1 << 7,
    /// <summary>Projects the image along three axes, with a detail image in some of them (Tesseract).</summary>
    Triplanar = 1 << 8,
    /// <summary>Takes how opaque a see-through face is from an image, pixel by pixel (see <see cref="CubeFaceMaterial.AlphaFromNormalMap"/> for which).</summary>
    Alpha = 1 << 9,
}

/// <summary>
/// The world shaders of Sauerbraten and Tesseract by name. The names are built from what the shader does, so a name is
/// read rather than listed; a name the game does not define gives null (the game then keeps the shader set before).
/// </summary>
public static partial class CubeWorldShaders
{
    /// <summary>The shader of a slot no <c>setshader</c> came before.</summary>
    public const string Default = "stdworld";

    /// <summary>What the shader <paramref name="name"/> does, or null when the game has no such world shader.</summary>
    public static CubeShaderUses? Find(CubeGame game, string? name)
    {
        if (name is null) return null;
        bool tesseract = game == CubeGame.Tesseract;
        switch (name)
        {
            case Default:
                return CubeShaderUses.None;
            case "alphaworld":
                return CubeShaderUses.Alpha;
            case "glowworld":
                return CubeShaderUses.Glow;
            case "glowalphaworld":
                return CubeShaderUses.Glow | CubeShaderUses.Alpha;
            case "pulseglowworld":
                return CubeShaderUses.Glow | CubeShaderUses.PulseGlow;
            case "pulseglowalphaworld":
                return CubeShaderUses.Glow | CubeShaderUses.PulseGlow | CubeShaderUses.Alpha;
            case "envworld":
            case "envworldfast" or "envworldalt" when !tesseract:
                return CubeShaderUses.Env;
            case "decalworld" or "pulseworld" when !tesseract:
                return CubeShaderUses.SecondImage;
            case "specworld" when tesseract:
                return CubeShaderUses.Spec;
            case "specmapworld" when tesseract:
                return CubeShaderUses.Spec | CubeShaderUses.SpecMap;
            case "envspecworld" when tesseract:
                return CubeShaderUses.Env | CubeShaderUses.Spec;
            case "envspecmapworld" when tesseract:
                return CubeShaderUses.Env | CubeShaderUses.Spec | CubeShaderUses.SpecMap;
            case "envglowworld" when tesseract:
                return CubeShaderUses.Env | CubeShaderUses.Glow;
            case "envpulseglowworld" when tesseract:
                return CubeShaderUses.Env | CubeShaderUses.Glow | CubeShaderUses.PulseGlow;
            case "triplanarworld" or "triplanardetailworld" when tesseract:
                return CubeShaderUses.Triplanar;
        }
        var m = Bump().Match(name);
        if (!m.Success) return null;
        bool Has(string part) => m.Groups[part].Length > 0;
        bool env = Has("env"), spec = Has("spec"), parallax = Has("parallax"), glow = Has("glow"), alpha = Has("alpha"), triplanar = Has("triplanar"), alt = Has("alt");
        // the combinations the games do not define
        if (triplanar && (!tesseract || env || glow || alpha)) return null;
        if (alpha && (env || parallax || glow)) return null;
        if (alt && (tesseract || !env || spec)) return null;
        var uses = CubeShaderUses.Normal;
        if (env) uses |= CubeShaderUses.Env;
        if (spec) uses |= CubeShaderUses.Spec;
        if (Has("map")) uses |= CubeShaderUses.SpecMap;
        if (parallax) uses |= CubeShaderUses.Parallax;
        if (glow) uses |= CubeShaderUses.Glow;
        if (Has("pulse")) uses |= CubeShaderUses.PulseGlow;
        if (triplanar) uses |= CubeShaderUses.Triplanar;
        if (alpha) uses |= CubeShaderUses.Alpha;
        return uses;
    }

    [GeneratedRegex("^(?<triplanar>triplanar(detail)?)?bump(?<env>env)?(?<spec>spec(?<map>map)?)?(?<parallax>parallax)?(?<alpha>alpha)?(?<glow>(?<pulse>pulse)?glow)?world(?<alt>alt)?\\z", RegexOptions.CultureInvariant)]
    private static partial Regex Bump();
}

/// <summary>
/// What a slot has besides its diffuse image, as the game draws a face with it: what its shader does, the images the
/// configs gave it, the shader's parameters, and the scroll and colour of its virtual slot.
/// </summary>
/// <param name="Game">The game, whose parameter defaults apply.</param>
/// <param name="Shader">The slot's shader.</param>
/// <param name="Uses">What that shader does.</param>
/// <param name="Diffuse">The diffuse image as written, with any <c>&lt;command&gt;</c> prefixes.</param>
/// <param name="Maps">The other images as written, by kind (the first of each; null where the name was not a plain value).</param>
/// <param name="Params">The parameters set, the virtual slot's before the slot's.</param>
/// <param name="Scroll">The scroll in repeats per second along the image as the slot's rotation 0 has it.</param>
/// <param name="Color">The colour the diffuse image is multiplied by.</param>
/// <param name="Rotation">The rotation the face's texture has (0 to 7).</param>
public sealed record CubeFaceMaterial(CubeGame Game, string Shader, CubeShaderUses Uses, string? Diffuse, IReadOnlyDictionary<CubeMapKind, string?> Maps,
    ImmutableArray<CubeShaderParam> Params, Vector2 Scroll, Vector3 Color, int Rotation)
{
    /// <summary>How opaque the face is from the front when its cube has the alpha material, 0 to 1 (<c>texalpha</c>).</summary>
    public float AlphaFront { get; init; } = OgzVSlot.DefaultAlphaFront;

    /// <summary>How opaque it is from behind then (0: not drawn).</summary>
    public float AlphaBack { get; init; }

    /// <summary>Tesseract: how much it bends what is seen through it then (0: not at all).</summary>
    public float Refraction { get; init; }

    /// <summary>True when the shader does all of <paramref name="uses"/>.</summary>
    public bool Does(CubeShaderUses uses) => (Uses & uses) == uses;

    /// <summary>
    /// Whether a shader that uses <see cref="CubeShaderUses.Alpha"/> reads it from the normal map's alpha, not the diffuse
    /// image's: Sauerbraten's bump shader with a specular map (whose diffuse alpha is the shine), all of Tesseract's.
    /// </summary>
    public bool AlphaFromNormalMap => Does(CubeShaderUses.Alpha | CubeShaderUses.Normal) && (Game == CubeGame.Tesseract || Does(CubeShaderUses.SpecMap));

    /// <summary>A parameter as the shader sees it: the one set, else <paramref name="usual"/>, the shader's own. A number that is not finite counts as 0.</summary>
    public Vector4 Param(string name, Vector4 usual)
    {
        foreach (var p in Params)
        {
            if (p.Name != name) continue;
            var v = p.Value;
            return new Vector4(Finite(v.X), Finite(v.Y), Finite(v.Z), Finite(v.W));
        }
        return usual;
    }

    private static float Finite(float v) => float.IsFinite(v) ? v : 0;
}
