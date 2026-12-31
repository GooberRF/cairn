using System.Globalization;
using Cairn.Formats.Imaging;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;
using Cairn.Rfa.Formats.V3d;

namespace Cairn.Lvl.Conversion;

/// <summary>
/// The textures a Cube-engine conversion names, sizes and copies. Each texture index the brushes use is resolved once;
/// each image gets the RF texture name its file name gives, cut to fit RF's 31 characters with <c>.tga</c> and made
/// unique, in the sorted order of the image paths (so names are the same run to run). An index with no image the
/// install has is named <c>cube_&lt;index&gt;.tga</c>. Images are read once: probed for their size (the UVs need it; 256
/// is assumed when an image is missing) and, when copying, decoded and written as that <c>.tga</c>. The sky (index 0)
/// is named <see cref="SkyTexture"/>, a stock texture: never resolved to an image, copied, counted or reported, and no
/// image of the map takes that name. Every name the conversion makes up (textures, skins, meshes) goes through
/// <see cref="SideName"/>, which puts the name prefix first; stock names never do. With <paramref name="materialMaps"/>
/// (needs <paramref name="copy"/> and <paramref name="materials"/>, what a texture index has besides its image), an index
/// that has something the game's images alone do not show is named an <c>.atx</c> written beside them. The copy of an
/// image never has an alpha channel, which Red Faction would take for transparency: the games ignore it on ordinary
/// cubes (their shaders keep shine there). On a cube with the alpha material an index is named after a copy that is
/// see-through as the game draws it (<see cref="PrepareSeeThrough"/>). A skin given to <see cref="PrepareImages"/>
/// keeps its alpha.
/// </summary>
internal sealed partial class CubeTextureSet(Func<int, CubeFaceTexture> resolve, CubeFiles? files, bool copy, string prefix = "", Func<int, CubeFaceMaterial?>? materials = null,
    bool materialMaps = true)
{
    /// <summary>
    /// The longest texture name, extension included: the game keeps texture names in 31 characters and does not find a
    /// longer one (the packfile check's VPP027 and the mesh import's texture names use the same limit, a mesh material's
    /// name field less its terminator). Meshes are kept to it too.
    /// </summary>
    public const int MaxNameLength = V3dMaterial.NameSize - 1;

    /// <summary>Red Faction's stock invisible texture: a face that has it is not drawn, and RED calculates no lightmap for it.</summary>
    public const string InvisibleTexture = "sld_invisible01.tga";

    /// <summary>The texture of the faces where the map shows the sky (and of faces nobody can see): <see cref="InvisibleTexture"/>.</summary>
    public const string SkyTexture = InvisibleTexture;

    private const string Extension = ".tga";
    private const int Listed = 8;

    private sealed class Image(string key, string? path)
    {
        public string Key { get; } = key;
        public string? Path { get; } = path;
        public string Name = "";
        public int Width = CubeUv.AssumedImageSize, Height = CubeUv.AssumedImageSize;
        public bool Found, Unreadable;
        public int Uses;

        /// <summary>Its copy is written.</summary>
        public bool Written;

        /// <summary>It has an alpha channel that its copy lacks.</summary>
        public bool LostAlpha;
    }

    // the indices used on ordinary cubes, and on cubes with the alpha material
    private readonly SortedSet<int> _used = [], _usedAlpha = [];
    private readonly Dictionary<int, (CubeFaceTexture Face, Image Image)> _byIndex = [];
    private readonly List<Image> _images = [];
    private readonly List<LvlSideFile> _sides = [];
    private readonly Dictionary<string, Image> _byKey = new(StringComparer.Ordinal);
    private readonly HashSet<string> _taken = new(StringComparer.OrdinalIgnoreCase) { SkyTexture };
    private readonly Image _sky = new("s:", null) { Name = SkyTexture };
    private readonly List<string> _shortened = [];

    /// <summary>The name prefix every name made here starts with (empty: none).</summary>
    public string Prefix { get; } = prefix;

    /// <summary>Marks a texture index as used by some face; <paramref name="alpha"/>: of a cube with the alpha material.</summary>
    public void Use(int index, bool alpha = false) => (alpha ? _usedAlpha : _used).Add(index);

    /// <summary>Resolves, names and (when copying) decodes every texture marked as used.</summary>
    public void Prepare(CancellationToken ct)
    {
        var byKey = _byKey;
        var plain = new HashSet<Image>();
        foreach (int index in _used.Union(_usedAlpha).Order())
        {
            var face = resolve(index);
            if (face.IsSky)
            {
                _byIndex[index] = (face, _sky);
                continue;
            }
            bool exists = face.Image is { } p && files?.Exists(p) == true;
            string key = face.Image is { } path && (exists || face.Source != CubeTextureSource.NoTexture) ? "i:" + path : "n:" + index.ToString("D6", CultureInfo.InvariantCulture);
            if (!byKey.TryGetValue(key, out var image))
            {
                image = new Image(key, key.StartsWith("i:", StringComparison.Ordinal) ? face.Image : null);
                byKey[key] = image;
                _images.Add(image);
            }
            image.Uses++;
            if (_used.Contains(index)) plain.Add(image);
            _byIndex[index] = (face, image);
        }
        _images.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
        var taken = _taken;
        foreach (var image in _images)
        {
            ct.ThrowIfCancellationRequested();
            string stem = image.Path is { } path ? Stem(path) :"cube_" + int.Parse(image.Key[2..], CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
            if (stem.Length == 0) stem = "texture";
            image.Name = SideName(stem, Extension, taken, image.Path is { } source ? System.IO.Path.GetFileName(source) : stem + Extension);
            if (image.Path is not null) Load(image, plain.Contains(image));
        }
        PrepareSeeThrough(ct);
        if (materials is not null && materialMaps && copy) PrepareMaterials(materials, ct);
    }

    /// <summary>
    /// The name of a texture, skin or mesh this conversion makes up: <see cref="Prefix"/>, then <paramref name="stem"/>
    /// cut so that the whole name with <paramref name="extension"/> fits <see cref="MaxNameLength"/>, numbered until no
    /// name in <paramref name="taken"/> has it (case ignored; see <see cref="UniqueName(string, HashSet{string}, string)"/>).
    /// A name cut or numbered here, or whose stem was already cut to fit (<paramref name="cut"/>), is listed in the report
    /// as <paramref name="shownAs"/> → the name.
    /// </summary>
    public string SideName(string stem, string extension, HashSet<string> taken, string shownAs, bool cut = false)
    {
        var (name, renamed) = UniqueName(Prefix + stem, taken, extension);
        if (renamed || cut) _shortened.Add($"{shownAs} → {name}");
        return name;
    }

    /// <summary>The RF name of <paramref name="stem"/> + <c>.tga</c>: cut to <see cref="MaxNameLength"/>, then numbered until no earlier name has it (case ignored).</summary>
    public static (string Name, bool Renamed) UniqueName(string stem, HashSet<string> taken) => UniqueName(stem, taken, Extension);

    /// <summary>The RF name of <paramref name="stem"/> + <paramref name="extension"/>: cut to <see cref="MaxNameLength"/>, then numbered until no earlier name has it (case ignored).</summary>
    public static (string Name, bool Renamed) UniqueName(string stem, HashSet<string> taken, string extension)
    {
        int room = MaxNameLength - extension.Length;
        string baseStem = stem.Length > room ? stem[..room] : stem;
        bool renamed = baseStem.Length != stem.Length;
        string name = baseStem + extension;
        for (int n = 2; !taken.Add(name); n++)
        {
            string suffix = "_" + n.ToString(CultureInfo.InvariantCulture);
            name = (baseStem.Length + suffix.Length > room ? baseStem[..(room - suffix.Length)] : baseStem) + suffix + extension;
            renamed = true;
        }
        return (name, renamed);
    }

    /// <summary>
    /// Names and (when copying) decodes images given by path after <see cref="Prepare"/> (map model skins), by the same
    /// rules but with the alpha they have, in path order: an image the brushes already use keeps its name unless its copy
    /// lacks its alpha; a new one is named after <paramref name="stems"/>' stem for it, made unique against every name so
    /// far.
    /// </summary>
    /// <param name="stems">Image paths relative to the install root and the stem each is to be named after.</param>
    /// <param name="ct">Stops the work.</param>
    public void PrepareImages(IReadOnlyDictionary<string, string> stems, CancellationToken ct)
    {
        foreach (var (path, stem) in stems.OrderBy(s => s.Key, StringComparer.Ordinal))
        {
            ct.ThrowIfCancellationRequested();
            if (_byKey.TryGetValue("i:" + path, out var used) && !used.LostAlpha)
            {
                EnsureWritten(used);
                continue;
            }
            var image = new Image("i:" + path, path);
            _byKey[image.Key] = image;
            image.Name = SideName(stem.Length > 0 ? stem : "texture", Extension, _taken, System.IO.Path.GetFileName(path));
            Load(image, keepAlpha: true);
        }
    }

    /// <summary>The RF name of an image given to <see cref="PrepareImages"/>, whether the install has it and whether it could be read.</summary>
    public (string Name, bool Found, bool Unreadable) ImageInfo(string path) =>
        _byKey.TryGetValue("i:" + path, out var image) ? (image.Name, image.Found, image.Unreadable) : throw new KeyNotFoundException(path);

    /// <summary>Writes the copy of a brush image nothing needed so far.</summary>
    private void EnsureWritten(Image image)
    {
        if (copy && image is { Written: false, Found: true, Unreadable: false }) Load(image);
    }

    /// <summary>Reads an image: its size, and when copying its copy, unless not to be written yet (<paramref name="write"/>).</summary>
    private void Load(Image image, bool write = true, bool keepAlpha = false)
    {
        byte[]? bytes = files?.Read(image.Path!);
        if (bytes is null) return;
        image.Found = true;
        string file = System.IO.Path.GetFileName(image.Path!);
        try
        {
            if (copy)
            {
                var decoded = ImageDecoder.Decode(bytes, file);
                (image.Width, image.Height) = (decoded.Width, decoded.Height);
                bool alpha = false;
                for (int i = 3; i < decoded.Pixels.Length && !alpha; i += 4) alpha = decoded.Pixels[i] != 255;
                image.LostAlpha = alpha && !keepAlpha;
                if (write)
                {
                    _sides.Add(new LvlSideFile(image.Name, TgaWriter.Write(decoded, alpha && keepAlpha)));
                    image.Written = true;
                }
            }
            else
            {
                var info = ImageProbe.Probe(bytes, file);
                (image.Width, image.Height) = (info.Width, info.Height);
            }
            if (image.Width <= 0 || image.Height <= 0) throw new ImageDecodeException("no size");
        }
        catch (Exception e) when (IsUnreadable(e))
        {
            image.Unreadable = true;
            (image.Width, image.Height) = (CubeUv.AssumedImageSize, CubeUv.AssumedImageSize);
        }
    }

    private static bool IsUnreadable(Exception e) => e is ImageDecodeException or Cairn.Formats.AssetFormatException or NotSupportedException or InvalidDataException or IOException;

    /// <summary>What the game draws for a used index (after <see cref="Prepare"/>).</summary>
    public CubeFaceTexture Face(int index) => _byIndex[index].Face;

    /// <summary>
    /// The RF texture name of a used index: its <c>.atx</c> where it has one, else its image; on a cube with the alpha
    /// material (<paramref name="alpha"/>) the see-through copy of that image or the one the game's drawing calls for.
    /// </summary>
    public string Name(int index, bool alpha = false) => _atxByUse.TryGetValue((index, alpha), out string? atx) ? atx
        : alpha && _seeThrough.TryGetValue(index, out var see) ? see.Name : _byIndex[index].Image.Name;

    /// <summary>The image size the UVs of a used index are computed with.</summary>
    public (int Width, int Height) Size(int index)
    {
        var image = _byIndex[index].Image;
        return (image.Width, image.Height);
    }

    /// <summary>The <c>.tga</c> copies: the brushes' in name order, the material maps and <c>.atx</c> files, then the images given to <see cref="PrepareImages"/>.</summary>
    public ImmutableArray<LvlSideFile> SideFiles => [.. _sides];

    /// <summary>Distinct images (and fallback names) the brushes use.</summary>
    public int Count => _images.Count;

    /// <summary>Adds the texture lines of the report under <paramref name="code"/>.</summary>
    public void Report(LvlReportBuilder r, string code, bool hasInstall)
    {
        int found = _images.Count(i => i.Found && !i.Unreadable);
        var fallback = _images.Where(i => i.Path is null).Select(i => i.Name).ToList();
        var missing = _images.Where(i => i.Path is not null && !i.Found).Select(i => i.Path!).ToList();
        var unreadable = _images.Where(i => i.Unreadable).Select(i => i.Path!).ToList();
        r.Textures = _sides.Count;
        r.Info(code, $"Textures: {LvlReportBuilder.Count(_images.Count, "texture name")} used by the brushes, {found} found in the game install; each is named after its image file with .tga.");
        if (!hasInstall)
            r.Warning(code, "No game install was found for the map (the folder holding the game's default map settings), so its texture slots are not known: the brushes name each texture index cube_<index>.tga and the UVs assume 256-pixel images.", LvlIssueKind.Approximated);
        else if (fallback.Count > 0)
            r.Info(code, $"{LvlReportBuilder.Count(fallback.Count, "texture index has", "texture indices have")} no image the install holds and {(fallback.Count == 1 ? "is" : "are")} named by index: {List(fallback)}.", LvlIssueKind.Approximated);
        if (missing.Count > 0)
            r.Warning(code, $"{LvlReportBuilder.Count(missing.Count, "texture image is", "texture images are")} missing from the install ({List(missing)}); their UVs assume {CubeUv.AssumedImageSize}-pixel images.", LvlIssueKind.Approximated);
        if (unreadable.Count > 0)
            r.Warning(code, $"{LvlReportBuilder.Count(unreadable.Count, "texture image", "texture images")} could not be read ({List(unreadable)}); not copied, and their UVs assume {CubeUv.AssumedImageSize}-pixel images.", LvlIssueKind.Dropped);
        int written = _sides.Count - (Materials?.Files ?? 0);
        if (copy && written > 0)
            r.Info(code, $"{LvlReportBuilder.Count(written, "texture was", "textures were")} decoded and written beside the group file as .tga.");
        else if (!copy && found > 0)
            r.Info(code, $"The textures were not copied (the option is off); the brushes name them as .tga.");
        ReportSeeThrough(r, code);
        ReportMaterials(r, code);
        foreach (var name in missing.Concat(unreadable)) r.Missing(name);
    }

    /// <summary>
    /// Adds the report lines on the names made (after the map models are named) under <paramref name="code"/>: the name
    /// prefix and how many of the <paramref name="files"/> written beside the group file carry it, and the names cut or
    /// numbered.
    /// </summary>
    public void ReportNames(LvlReportBuilder r, string code, int files)
    {
        if (Prefix.Length > 0)
            r.Info(code, files > 0
                ? $"Name prefix {Prefix}: {LvlReportBuilder.Count(files, "file")} written beside the group file (textures, skins and meshes) {(files == 1 ? "starts" : "start")} with it, and the brushes and meshes name {(files == 1 ? "it" : "them")} so; stock Red Faction textures ({InvisibleTexture}) keep their names."
                : $"Name prefix {Prefix}: no file is written beside the group file; the texture and mesh names the conversion made up start with it, and stock Red Faction textures ({InvisibleTexture}) keep their names.");
        if (_shortened.Count > 0)
            r.Info(code, $"{LvlReportBuilder.Count(_shortened.Count, "name was", "names were")} cut to fit Red Faction's {MaxNameLength} characters (extension{(Prefix.Length > 0 ? " and name prefix" : "")} included) or numbered to keep names unique: {List(_shortened)}.", LvlIssueKind.Approximated);
    }

    private static string List(IReadOnlyCollection<string> items) =>
        string.Join(", ", items.Take(Listed)) + (items.Count > Listed ? $" and {(items.Count - Listed).ToString("N0", CultureInfo.InvariantCulture)} more" : "");
}
