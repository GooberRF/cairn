using Cairn.Lvl.Model;

namespace Cairn.Lvl.Conversion;

/// <summary>Cube-engine map options of a conversion (Sauerbraten and Tesseract <c>.ogz</c>, Cube 1 and AssaultCube <c>.cgz</c>).</summary>
public sealed record CubeConvertOptions
{
    /// <summary>The smallest scale accepted (metres per world unit).</summary>
    public const float MinScale = 0.001f;

    /// <summary>The largest scale accepted (metres per world unit).</summary>
    public const float MaxScale = 10f;

    /// <summary>Sauerbraten: the engine says 8 units to a metre.</summary>
    public const float SauerbratenScale = 0.125f;

    /// <summary>Tesseract: derived from the player's size (eye height 18 units), not stated by the game.</summary>
    public const float TesseractScale = 0.09375f;

    /// <summary>AssaultCube: metres per cube, derived from the player's size.</summary>
    public const float AssaultCubeScale = 0.375f;

    /// <summary>Cube 1: metres per cube, derived from the player's size.</summary>
    public const float Cube1Scale = 0.4375f;

    /// <summary>The detail levels offered: 1 keeps every cube; larger values merge cubes smaller than that many units.</summary>
    public static ImmutableArray<int> DetailLevels { get; } = [1, 2, 4, 8, 16];

    /// <summary>Metres per world unit; null uses the game's default (<see cref="DefaultScale"/>).</summary>
    public float? Scale { get; init; }

    /// <summary>
    /// <c>.ogz</c>: cubes smaller than this many units merge into their parent cube, which becomes solid when at least
    /// half of it is solid, else empty (1, the default, keeps every cube; see <see cref="DetailLevels"/>).
    /// </summary>
    public int DetailLevel { get; init; } = 1;

    /// <summary>Copy the textures the map uses beside the group file, each decoded and written as the <c>.tga</c> the brushes name.</summary>
    public bool CopyTextures { get; init; } = true;

    /// <summary>
    /// <c>.ogz</c>: write an <c>.atx</c> for each texture that has more than an image (normal, specular, height and glow
    /// maps, scrolling, a colour), which its faces name; Alpine Faction 1.6.0 shows them. Needs <see cref="CopyTextures"/>.
    /// </summary>
    public bool MaterialMaps { get; init; } = true;

    /// <summary>
    /// The kinds of objects converted (lights, items, spawns, regions for jump pads, <see cref="TeleporterKinds"/> for
    /// teleporters, Alpine meshes for map models and teleporter models).
    /// </summary>
    public LvlObjectKinds Objects { get; init; } = LvlObjectKinds.All;

    /// <summary>The kinds <see cref="Objects"/> must hold for teleporters to be converted (their triggers and events).</summary>
    public const LvlObjectKinds TeleporterKinds = LvlObjectKinds.Triggers | LvlObjectKinds.Events;

    /// <summary>The longest <see cref="NamePrefix"/> accepted, so that a useful part of each name always remains.</summary>
    public const int MaxNamePrefixLength = 8;

    /// <summary>What a <see cref="NamePrefix"/> may be, in the words the report and the Convert window use.</summary>
    public const string NamePrefixRule = "the name prefix may hold only letters, digits, _ and -, at most 8 characters";

    /// <summary>
    /// Put before the name of every texture, skin and mesh the conversion names (the files written beside the group file
    /// and every reference to them), so they do not clash with another installed map's; never before stock Red Faction
    /// names. Empty (the default): none. See <see cref="IsValidNamePrefix"/>.
    /// </summary>
    public string NamePrefix { get; init; } = "";

    /// <summary>
    /// <c>.cgz</c>: let an air brush's side show several textures as several wall faces instead of ending the brush
    /// where the texture changes (see <see cref="CgzBrushBuilder.SplitWallsByDefault"/>; not offered to users).
    /// </summary>
    internal bool SplitWalls { get; init; } = CgzBrushBuilder.SplitWallsByDefault;

    /// <summary>The default scale of a game, in metres per world unit (one cube in Cube 1 and AssaultCube).</summary>
    public static float DefaultScale(CubeGame game) => game switch
    {
        CubeGame.Sauerbraten => SauerbratenScale,
        CubeGame.Tesseract => TesseractScale,
        CubeGame.AssaultCube => AssaultCubeScale,
        CubeGame.Cube1 => Cube1Scale,
        _ => throw new ArgumentOutOfRangeException(nameof(game)),
    };

    /// <summary>The scale used for a game's map: <see cref="Scale"/>, else the game's default.</summary>
    public float ScaleFor(CubeGame game) => Scale ?? DefaultScale(game);

    /// <summary>True when a scale is finite and from <see cref="MinScale"/> to <see cref="MaxScale"/>.</summary>
    public static bool IsValidScale(float scale) => float.IsFinite(scale) && scale >= MinScale && scale <= MaxScale;

    /// <summary>True when a detail level is one of <see cref="DetailLevels"/>.</summary>
    public static bool IsValidDetailLevel(int level) => DetailLevels.Contains(level);

    /// <summary>True when a name prefix is empty or up to <see cref="MaxNamePrefixLength"/> letters, digits, <c>_</c> and <c>-</c> (characters safe in the file names).</summary>
    public static bool IsValidNamePrefix(string? prefix) =>
        prefix is not null && prefix.Length <= MaxNamePrefixLength && prefix.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');

    /// <summary>The name prefix offered for a map: the first four letters or digits of its file name, lower case, and <c>_</c> (<c>another_way.ogz</c>: <c>anot_</c>); empty when it has none.</summary>
    public static string DefaultNamePrefix(string mapName)
    {
        string stem = Path.GetFileNameWithoutExtension(mapName ?? "");
        string start = new([.. stem.Where(char.IsAsciiLetterOrDigit).Take(4).Select(char.ToLowerInvariant)]);
        return start.Length == 0 ? "" : start + "_";
    }
}
