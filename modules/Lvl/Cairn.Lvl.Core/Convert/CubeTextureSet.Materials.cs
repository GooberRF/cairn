using System.Globalization;
using Cairn.Atx.Editing;
using Cairn.Atx.Schema;
using Cairn.Formats.Imaging;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;

namespace Cairn.Lvl.Conversion;

/// <summary>What of the texture slots' material maps, scrolling and colours a conversion carried, and what it did not.</summary>
internal sealed class CubeMaterialCounts
{
    /// <summary>The game, whose shine the approximations are stated for.</summary>
    public CubeGame Game { get; init; }

    /// <summary>Texture indices the brushes use that have an image.</summary>
    public int Textures;

    /// <summary>Those of them that name an <c>.atx</c>, and the distinct <c>.atx</c> files.</summary>
    public int Carried, Files;

    // carried, per texture index
    public int Normal, SpecMap, EvenShine, Height, Glow, Pulse, Scroll, Tint;

    // left out, per texture index
    public int Environment, SecondImage, UnusedMaps, OtherCommands, Clamped, SeeThroughUnlit;

    /// <summary>Images a shader uses that the install does not have, or that could not be read.</summary>
    public SortedSet<string> Missing { get; } = new(StringComparer.Ordinal);

    /// <summary>True when there is nothing to say: no slot had anything besides its image.</summary>
    public bool IsEmpty => Carried == 0 && Environment == 0 && SecondImage == 0 && UnusedMaps == 0 && SeeThroughUnlit == 0 && Missing.Count == 0;
}

/// <summary>
/// The <c>.atx</c> files of the slots that have more than an image: the normal, specular, height and glow maps their
/// shaders use, their scroll and their colour, in Alpine Faction 1.6.0's terms. Each is named after its image with
/// <see cref="MaterialSuffix"/>; slots that come to the same text share one. Maps are written under their own images'
/// names, once each.
/// </summary>
internal sealed partial class CubeTextureSet
{
    /// <summary>What an <c>.atx</c> adds to its image's name: the game takes an <c>.atx</c> before an image of the same name, so the two must differ.</summary>
    private const string MaterialSuffix = "_fx";

    private const string AtxExtension = ".atx";

    /// <summary>The gloss of Sauerbraten's shine: its shaders raise the highlight to the 32nd power.</summary>
    private const double SauerbratenGloss = 32;

    /// <summary>What Sauerbraten's <c>specscale</c> is divided by: the two games light walls differently, so its usual 6 is scaled to 0.5, in the usual range for the strength.</summary>
    private const double SauerbratenSpecScaleDivisor = 12;

    /// <summary>
    /// The gloss that looks like each of Tesseract's three gloss levels: 5, 22 and 39 as powers of the reflected
    /// direction, about four times that as powers of the half direction Alpine Faction uses (at most 128).
    /// </summary>
    private static readonly double[] TesseractGloss = [20, 88, AtxSchema.MaxGloss];

    /// <summary>A map as written: its name, or the one value it has everywhere (<see cref="Constant"/>), or neither when it could not be read.</summary>
    private sealed record MapFile(string? Name, byte? Constant = null);

    private readonly Dictionary<(int Index, bool Alpha), string> _atxByUse = [];
    private readonly Dictionary<string, string> _atxByText = new(StringComparer.Ordinal);
    private readonly Dictionary<string, MapFile> _maps = new(StringComparer.Ordinal);

    /// <summary>What was carried and left out, or null without the option.</summary>
    public CubeMaterialCounts? Materials { get; private set; }

    private void PrepareMaterials(Func<int, CubeFaceMaterial?> materialOf, CancellationToken ct)
    {
        foreach (var (index, alpha) in _used.Select(i => (i, false)).Concat(_usedAlpha.Select(i => (i, true))))
        {
            ct.ThrowIfCancellationRequested();
            var image = _byIndex[index].Image;
            if (ReferenceEquals(image, _sky) || !image.Found || image.Unreadable || materialOf(index) is not { } material) continue;
            var counts = Materials ??= new CubeMaterialCounts { Game = material.Game };
            // a texture used on both kinds of cube is counted once
            var tally = alpha && _used.Contains(index) ? new CubeMaterialCounts { Game = material.Game } : counts;
            tally.Textures++;
            bool seeThrough = alpha && IsSeeThrough(index);
            string frame = Name(index, alpha);
            if (frame == InvisibleTexture || Atx(material, frame, seeThrough, tally) is not { } text) continue;
            tally.Carried++;
            if (!_atxByText.TryGetValue(text, out string? name))
            {
                name = AtxName(image);
                _atxByText[text] = name;
                _sides.Add(new LvlSideFile(name, System.Text.Encoding.UTF8.GetBytes(text)));
                counts.Files++;
            }
            _atxByUse[(index, alpha)] = name;
        }
    }

    /// <summary>
    /// The name of an <c>.atx</c> for an image: its own with <see cref="MaterialSuffix"/>, within the limit and unique
    /// among the images' names too (whose extension differs), so that no image shares its base name.
    /// </summary>
    private string AtxName(Image image) => SuffixedName(image, MaterialSuffix, AtxExtension, "with its material");

    /// <summary>An image's name with a suffix kept whole when the name is cut, unique as a <c>.tga</c>, with <paramref name="extension"/>.</summary>
    private string SuffixedName(Image image, string suffix, string extension, string what)
    {
        string stem = Stem(image.Path!);
        int room = MaxNameLength - Extension.Length - Prefix.Length - suffix.Length;
        bool cut = stem.Length > room;
        var (name, renamed) = UniqueName(Prefix + (cut ? stem[..room] : stem) + suffix, _taken);
        name = Path.ChangeExtension(name, extension);
        if (cut || renamed) _shortened.Add($"{Path.GetFileName(image.Path)} ({what}) → {name}");
        return name;
    }

    /// <summary>An image's name without its folder and extension; with the option on, only characters of one byte, since the game counts bytes.</summary>
    private string Stem(string path)
    {
        string stem = Path.GetFileNameWithoutExtension(path);
        return materials is null || !materialMaps ? stem : new string([.. stem.Select(c => char.IsAscii(c) && !char.IsControl(c) ? c : '_')]);
    }

    /// <summary>Whether the slot's shader reads how much it shines from the diffuse image's alpha, which is then no transparency.</summary>
    private static bool ShinesByAlpha(CubeFaceMaterial m) =>
        m.Does(CubeShaderUses.Spec | CubeShaderUses.SpecMap) && !m.Maps.ContainsKey(CubeMapKind.Spec);

    /// <summary>
    /// The text of a slot's <c>.atx</c> showing the texture <paramref name="frame"/>, or null when it has nothing to
    /// carry. Alpine Faction lights no normal or specular map on a see-through face, so one leaves them out.
    /// </summary>
    private string? Atx(CubeFaceMaterial m, string frame, bool seeThrough, CubeMaterialCounts counts)
    {
        string text = "";
        void Edit(Func<AtxEditor, Cairn.Atx.Text.TextEditBatch> edit) => text = edit(AtxEditor.Create(text)).Apply(text);
        void Set(AtxKeyScope scope, string key, AtxValue value) => Edit(e => e.SetTableValue(scope, key, value));

        // colour and scroll
        if (m.Color != Vector3.One)
        {
            var (tint, over) = Colour(m.Color);
            if (over > 1) counts.Clamped++;
            if (tint != AtxColor.White)
            {
                Set(AtxKeyScope.Render, AtxSchema.KeyColor, AtxValue.Color(tint));
                counts.Tint++;
            }
        }
        var scroll = CubeUv.Scroll(m.Scroll, m.Rotation);
        double u = Rounded(scroll.X, -AtxSchema.MaxScrollSpeed, AtxSchema.MaxScrollSpeed), v = Rounded(scroll.Y, -AtxSchema.MaxScrollSpeed, AtxSchema.MaxScrollSpeed);
        if (u != 0 || v != 0)
        {
            Set(AtxKeyScope.Render, AtxSchema.KeyScrollU, AtxValue.Real(u));
            Set(AtxKeyScope.Render, AtxSchema.KeyScrollV, AtxValue.Real(v));
            counts.Scroll++;
        }

        // the maps the shader uses
        if (seeThrough)
        {
            if (m.Does(CubeShaderUses.Normal) || m.Does(CubeShaderUses.Spec)) counts.SeeThroughUnlit++;
        }
        else
        {
            if (m.Does(CubeShaderUses.Normal) && Map(m, CubeMapKind.Normal, counts) is { Name: { } normal })
            {
                Set(AtxKeyScope.Normal, AtxSchema.KeyTexture, AtxValue.String(normal));
                counts.Normal++;
            }
            if (m.Does(CubeShaderUses.Spec)) Shine();
        }
        if (m.Does(CubeShaderUses.Parallax)) Relief();
        if (m.Does(CubeShaderUses.Glow)) Glow();

        if (m.Does(CubeShaderUses.Env)) counts.Environment++;
        if (m.Does(CubeShaderUses.SecondImage)) counts.SecondImage++;
        if (m.Maps.Keys.Any(Unused)) counts.UnusedMaps++;

        if (text.Length == 0) return null;
        Edit(e => e.InsertFrames(0, [new NewFrame(frame)]));
        return text;

        void Shine()
        {
            bool tesseract = m.Game == CubeGame.Tesseract, mapped = m.Does(CubeShaderUses.SpecMap);
            var scale = m.Param("specscale", new Vector4(mapped ? tesseract ? 2 : 6 : 1));
            double strength, gloss;
            if (tesseract)
            {
                int level = (int)Math.Clamp(m.Param("gloss", Vector4.One).X, 0f, 2f);
                strength = (0.35 + 0.15 * level) * Math.Clamp(scale.X, 0f, 2f);
                gloss = TesseractGloss[level];
            }
            else
            {
                strength = Math.Max(0, (scale.X + scale.Y + scale.Z) / 3 / SauerbratenSpecScaleDivisor);
                gloss = SauerbratenGloss;
            }
            string? map = null;
            if (mapped)
            {
                // without a specular map the game reads the shine from the diffuse image's alpha
                var file = ShinesByAlpha(m) ? Grey(m.Diffuse, "spec-alpha", 3, false, false, counts) : Map(m, CubeMapKind.Spec, counts);
                if (file is null) return;
                if (file.Constant is { } level) strength *= level / 255.0;
                map = file.Name;
            }
            strength = Rounded(strength, 0, AtxSchema.MaxStrength);
            if (strength == 0) return;
            Edit(e => e.AddTable(AtxKeyScope.Specular));
            if (map is not null) Set(AtxKeyScope.Specular, AtxSchema.KeyTexture, AtxValue.String(map));
            Set(AtxKeyScope.Specular, AtxSchema.KeyStrength, AtxValue.Real(strength));
            Set(AtxKeyScope.Specular, AtxSchema.KeyGloss, AtxValue.Real(gloss));
            if (map is null) counts.EvenShine++;
            else counts.SpecMap++;
        }

        void Relief()
        {
            float depth = m.Param("parallaxscale", new Vector4(0.06f, -0.03f, 0, 0)).X;
            double scale = Rounded(Math.Abs(depth), 0, AtxSchema.MaxHeightScale);
            if (scale == 0) return;
            bool inverted = depth < 0;
            // without a height map the game reads the height from the normal map's alpha
            var file = m.Maps.ContainsKey(CubeMapKind.Depth) ? Map(m, CubeMapKind.Depth, counts, inverted)
                : m.Maps.TryGetValue(CubeMapKind.Normal, out string? normal) ? Grey(normal, "height-alpha", 3, inverted, true, counts) : null;
            if (file?.Name is not { } map) return;
            Set(AtxKeyScope.Height, AtxSchema.KeyTexture, AtxValue.String(map));
            Set(AtxKeyScope.Height, AtxSchema.KeyScale, AtxValue.Real(scale));
            counts.Height++;
        }

        void Glow()
        {
            static Vector3 Rgb(Vector4 v) => Vector3.Max(new Vector3(v.X, v.Y, v.Z), Vector3.Zero);
            var color = Rgb(m.Param("glowcolor", Vector4.One));
            var other = color;
            double speed = 0;
            if (m.Does(CubeShaderUses.PulseGlow))
            {
                other = Rgb(m.Param("pulseglowcolor", Vector4.Zero));
                speed = Rounded(Math.Abs(m.Param("pulseglowspeed", Vector4.One).X), 0, AtxSchema.MaxPulseSpeed);
                if (speed == 0) color = other; // a pulse that stands still stands at the second colour
            }
            // colours brighter than white become a strength
            var most = Vector3.Max(color, other);
            float over = Math.Max(1, Math.Max(most.X, Math.Max(most.Y, most.Z)));
            var (first, second) = (Colour(color / over).Color, Colour(other / over).Color);
            if (first == AtxColor.Black && second == AtxColor.Black) return;
            if (over > AtxSchema.MaxStrength) counts.Clamped++;
            if (Map(m, CubeMapKind.Glow, counts) is not { Name: { } map }) return;
            Set(AtxKeyScope.Glow, AtxSchema.KeyTexture, AtxValue.String(map));
            Set(AtxKeyScope.Glow, AtxSchema.KeyColor, AtxValue.Color(first));
            Set(AtxKeyScope.Glow, AtxSchema.KeyStrength, AtxValue.Real(Rounded(over, 0, AtxSchema.MaxStrength)));
            counts.Glow++;
            if (first == second || speed == 0) return;
            Set(AtxKeyScope.Glow, AtxSchema.KeyPulseSpeed, AtxValue.Real(speed));
            Set(AtxKeyScope.Glow, AtxSchema.KeyPulseColor, AtxValue.Color(second));
            counts.Pulse++;
        }

        bool Unused(CubeMapKind kind) => kind switch
        {
            CubeMapKind.Normal => !m.Does(CubeShaderUses.Normal),
            CubeMapKind.Spec => !m.Does(CubeShaderUses.SpecMap),
            CubeMapKind.Depth => !m.Does(CubeShaderUses.Parallax),
            CubeMapKind.Glow => !m.Does(CubeShaderUses.Glow),
            _ => false,
        };
    }

    /// <summary>A colour in the file's terms: normalised when it is brighter than white, by the factor returned with it.</summary>
    private static (AtxColor Color, float Over) Colour(Vector3 c)
    {
        static float Finite(float v) => float.IsFinite(v) ? Math.Max(v, 0) : 0;
        c = new Vector3(Finite(c.X), Finite(c.Y), Finite(c.Z));
        float over = Math.Max(1, Math.Max(c.X, Math.Max(c.Y, c.Z)));
        static byte Byte(float v) => (byte)Math.Clamp((int)MathF.Round(v * 255), 0, 255);
        return (new AtxColor(Byte(c.X / over), Byte(c.Y / over), Byte(c.Z / over)), over);
    }

    /// <summary>A number within a key's range, to four places; one that is not finite is 0.</summary>
    private static double Rounded(double v, double min, double max) => double.IsFinite(v) ? Math.Round(Math.Clamp(v, min, max), 4) + 0.0 : 0;

    /// <summary>The map of a kind a slot has, written once; null when the slot has none or it could not be read.</summary>
    private MapFile? Map(CubeFaceMaterial m, CubeMapKind kind, CubeMaterialCounts counts, bool inverted = false)
    {
        if (!m.Maps.TryGetValue(kind, out string? name) || name is null) return null;
        return kind switch
        {
            CubeMapKind.Spec => Grey(name, "spec", null, false, false, counts),
            CubeMapKind.Depth => Grey(name, "height", 0, inverted, false, counts),
            CubeMapKind.Glow when !name.StartsWith('<') => Plain(m.Game, name, counts),
            _ => Made(name, kind.ToString(), counts, (image, path) =>
            {
                if (kind == CubeMapKind.Normal) image.FlipGreen();
                else if (IsBlack(image.Image)) return new MapFile(null, 0);
                return new MapFile(Write(path, TgaWriter.Write(image.Image, includeAlpha: false)));
            }, normals: kind == CubeMapKind.Normal),
        };
    }

    /// <summary>An image used as it is, under the name it has as a texture (map models and other slots may use it too).</summary>
    private MapFile? Plain(CubeGame game, string name, CubeMaterialCounts counts)
    {
        if (PathOf(game, name) is not { } path) return null;
        if (!_byKey.TryGetValue("i:" + path, out var image))
        {
            if (files?.Exists(path) != true)
            {
                counts.Missing.Add(path);
                return null;
            }
            image = new Image("i:" + path, path);
            _byKey[image.Key] = image;
            image.Name = SideName(Stem(path), Extension, _taken, Path.GetFileName(path));
            Load(image);
        }
        if (image.Found && !image.Unreadable) return new MapFile(image.Name);
        counts.Missing.Add(path);
        return null;
    }

    /// <summary>One channel of an image (null: how bright it is) as an 8-bit file, or its value when it is the same everywhere.</summary>
    private MapFile? Grey(string? name, string use, int? channel, bool inverted, bool normals, CubeMaterialCounts counts) => name is null ? null :
        Made(name, use + (inverted ? "-inverted" : ""), counts, (image, path) =>
        {
            var grey = image.Grey(channel);
            if (inverted)
                for (int i = 0; i < grey.Length; i++) grey[i] = (byte)(255 - grey[i]);
            return grey.AsSpan().ContainsAnyExcept(grey[0]) ? new MapFile(Write(path, TgaWriter.WriteGrey(image.Image.Width, image.Image.Height, grey))) : new MapFile(null, grey[0]);
        }, normals);

    /// <summary>Reads an image, runs its name's commands and lets <paramref name="make"/> write what is used of it; each use of a name once.</summary>
    private MapFile? Made(string name, string use, CubeMaterialCounts counts, Func<CubeMapImage, string, MapFile> make, bool normals)
    {
        if (PathOf(counts.Game, name) is not { } path) return null;
        string key = use + ":" + name;
        if (!_maps.TryGetValue(key, out var made))
        {
            made = new MapFile(null);
            try
            {
                if (files?.Read(path) is { } bytes)
                {
                    var image = CubeMapImage.Decode(bytes, Path.GetFileName(path));
                    if (!image.Run(name, normals)) counts.OtherCommands++;
                    made = make(image, path);
                }
            }
            catch (Exception e) when (IsUnreadable(e))
            {
            }
            _maps[key] = made;
        }
        if (made is not { Name: null, Constant: null }) return made;
        counts.Missing.Add(path);
        return null;
    }

    private static string? PathOf(CubeGame game, string name) =>
        CubeFiles.Normalize(CubeTextures.TextureFolder(game) + name[(name.LastIndexOf('>') + 1)..]);

    private string Write(string path, byte[] tga)
    {
        string stem = Stem(path);
        string name = SideName(stem.Length > 0 ? stem : "map", Extension, _taken, Path.GetFileName(path));
        _sides.Add(new LvlSideFile(name, tga));
        return name;
    }

    private static bool IsBlack(BgraImage image)
    {
        for (int i = 0; i < image.Pixels.Length; i += 4)
            if ((image.Pixels[i] | image.Pixels[i + 1] | image.Pixels[i + 2]) != 0) return false;
        return true;
    }

    /// <summary>Adds the report lines on the material maps under <paramref name="code"/>.</summary>
    private void ReportMaterials(LvlReportBuilder r, string code)
    {
        if (Materials is not { IsEmpty: false } m) return;
        static string N(int n) => n.ToString("N0", CultureInfo.InvariantCulture);
        if (m.Carried > 0)
            r.Info(code, $"Material maps and scrolling: {N(m.Carried)} of {LvlReportBuilder.Count(m.Textures, "texture")} name one of {LvlReportBuilder.Count(m.Files, ".atx file")} written beside the group file, shown by Alpine Faction 1.6.0 and later: "
                + $"{N(m.Normal)} with a normal map, {N(m.SpecMap)} with a specular map, {N(m.EvenShine)} with even shine, {N(m.Height)} with a height map, {N(m.Glow)} with glow ({N(m.Pulse)} pulsing), {N(m.Scroll)} scrolling, {N(m.Tint)} coloured. "
                + "Shine and relief are approximate; the level information file says how.", LvlIssueKind.Approximated);
        if (m.Environment + m.SecondImage > 0)
            r.Info(code, $"Not carried: environment reflections of {LvlReportBuilder.Count(m.Environment, "texture")}, a second image mixed in on {N(m.SecondImage)}.", LvlIssueKind.Dropped);
        if (m.SeeThroughUnlit > 0)
            r.Info(code, $"Not carried: the normal map or shine of {LvlReportBuilder.Count(m.SeeThroughUnlit, "see-through texture")}, which Alpine Faction does not show on see-through faces.", LvlIssueKind.Dropped);
        if (m.Missing.Count > 0)
            r.Warning(code, $"{LvlReportBuilder.Count(m.Missing.Count, "material map is", "material maps are")} missing from the install or could not be read ({List(m.Missing)}); left out.", LvlIssueKind.Dropped);
    }
}
