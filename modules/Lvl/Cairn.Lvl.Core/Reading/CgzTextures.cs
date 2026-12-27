using Cairn.Lvl.Model;

namespace Cairn.Lvl.Reading;

/// <summary>A texture slot of a <c>.cgz</c> map's configs (<c>texture SCALE FILE</c>; in Cube 1 <c>texture FRAME FILE</c>).</summary>
/// <param name="Index">The slot's number (0 is the sky).</param>
/// <param name="Name">The file as written, or null when it was not a plain value.</param>
/// <param name="Image">The image relative to the install root (<c>packages/...</c>), or null.</param>
/// <param name="Scale">The slot's texture scale (1 in Cube 1: 32 texels per cube; AssaultCube: 32 x scale).</param>
public sealed record CgzTextureSlot(int Index, string? Name, string? Image, float Scale);

/// <summary>A map model slot (<c>mapmodel RAD H ZOFF SNAP|SCALE NAME [FLAGS]</c>); a map model entity's attribute 2 indexes the list.</summary>
/// <param name="Index">The slot's number.</param>
/// <param name="Radius">Half the side of the square collision box, in cubes (0 with height 0: no collision box).</param>
/// <param name="Height">The collision box's height, in cubes.</param>
/// <param name="ZOffset">Height above the floor, in cubes.</param>
/// <param name="Snap">Cube 1: vertices are snapped to this many model units (0 none). Unused by AssaultCube.</param>
/// <param name="Scale">AssaultCube 1.3: the model's scale (1 elsewhere).</param>
/// <param name="Flags">AssaultCube 1.3: flags (1: needed by another model).</param>
/// <param name="Name">The model's name as written, or null when it was not a plain value.</param>
/// <param name="Folder">The model's folder relative to the install root (<c>packages/models/...</c>), or null.</param>
public sealed record CgzMapModel(int Index, int Radius, int Height, int ZOffset, int Snap, float Scale, int Flags, string? Name, string? Folder);

/// <summary>
/// The texture slots, map model slots and sky of a Cube 1 or AssaultCube map, from the configs the game runs when it
/// loads the map (read with <see cref="CubeScript"/>), and a resolver from a texture index to an image and scale.
/// <list type="bullet">
/// <item>Cube 1: <c>data/default_map_settings.cfg</c>, <c>package.cfg</c> and the map's <c>.cfg</c> beside it; images under
/// <c>packages/</c>. <c>texturereset</c> only restarts the slot counter, so slots a map's config does not redefine keep
/// the default config's image, as in the game. At most 256 slots; an index never defined draws the crosshair image.</item>
/// <item>AssaultCube up to 1.2 (map versions 6 to 9): <c>config/default_map_settings.cfg</c>, <c>package.cfg</c> and the
/// map's <c>.cfg</c>; images under <c>packages/textures/</c>, scale 0 to 2.</item>
/// <item>AssaultCube 1.3 (version 10): only the embedded config when the map's header says so (every sample); otherwise
/// the default settings and the map's <c>.cfg</c>, then the embedded config; scale 0 to 4. An index past the list
/// draws the "no texture" image (<c>loadnotexture</c> may set it).</item>
/// </list>
/// </summary>
public sealed class CgzTextures : ICubeCommandSink
{
    /// <summary>Cube 1's slot count.</summary>
    public const int Cube1Slots = 256;

    /// <summary>The most slots (and map models) kept for AssaultCube.</summary>
    public const int MaxSlots = 0x10000;

    /// <summary>Commands that only touch fog, water, sounds, music or messages.</summary>
    private static readonly HashSet<string> NoEffect = new(StringComparer.Ordinal)
    {
        "fog", "fogcolour", "shadowyaw", "watercolour", "mapsound", "mapsoundreset", "music", "musicvol", "registersound",
        "watersubdiv", "echo",
    };

    private readonly CubeGame _game;
    private readonly bool _ac13;
    private readonly string?[] _cube1Names = new string?[Cube1Slots];
    private int _cube1Counter;
    private readonly List<(string? Name, float Scale)> _slots = [];
    private readonly List<CgzMapModel> _mapModels = [];
    private string? _noTexture;
    private readonly CubeScript _script;

    private CgzTextures(CubeGame game, int version, CubeFiles files, CancellationToken cancellationToken)
    {
        _game = game;
        _ac13 = game == CubeGame.AssaultCube && version >= 10;
        _script = new CubeScript(files, this, cancellationToken);
    }

    /// <summary>
    /// The config files the game runs for a map, in order (relative to the install root): see the class summary. A
    /// <c>package.cfg</c> is listed only when it is there.
    /// </summary>
    public static IReadOnlyList<string> Configs(CgzMap map, string mapPath, CubeInstall install, CubeFiles files)
    {
        ArgumentNullException.ThrowIfNull(map);
        var list = new List<string>();
        if (map.AutoMapConfig) return list;
        if (install.HasDefaultSettings) list.Add(CubeInstall.DefaultSettings(map.Game));
        string? mapConfig = install.MapConfig(mapPath);
        if (mapConfig is not null && map.Version < 10)
        {
            // package.cfg of the map's package (official AssaultCube maps belong to packages/maps)
            string folder = mapConfig.Contains('/') ? mapConfig[..mapConfig.LastIndexOf('/')] : "";
            if (map.Game == CubeGame.AssaultCube && folder.Equals("packages/maps/official", StringComparison.OrdinalIgnoreCase)) folder = "packages/maps";
            string package = folder.Length > 0 ? folder + "/package.cfg" : "package.cfg";
            if (files.Exists(package)) list.Add(package);
        }
        if (mapConfig is not null) list.Add(mapConfig);
        return list;
    }

    /// <summary>Runs config files (paths relative to the install root, in order), then the map's embedded configs.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static CgzTextures Run(CgzMap map, CubeFiles files, IEnumerable<string> configs, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(map);
        var t = new CgzTextures(map.Game, map.Version, files, cancellationToken);
        foreach (string config in configs) t._script.Exec(config);
        foreach (string text in map.EmbeddedConfigs) t._script.RunText(text, "(embedded config)");
        return t;
    }

    /// <summary>Runs what the game runs for a map read from <paramref name="mapPath"/> in <paramref name="install"/>.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static CgzTextures ForMap(CgzMap map, string mapPath, CubeInstall install, CubeFiles files, CancellationToken cancellationToken = default) =>
        Run(map, files, Configs(map, mapPath, install, files), cancellationToken);

    /// <summary>The slots of the map's embedded configs only (no files): for a map without an install.</summary>
    public static CgzTextures Empty(CgzMap map) => Run(map, new CubeFiles(_ => null, _ => false), []);

    /// <summary>The script reader's counts: commands run, skipped and ignored, files run and missing, problems.</summary>
    public CubeScript Script => _script;

    public CubeGame Game => _game;

    /// <summary>The slots defined, in order (Cube 1: the slots 0 to 255 that have an image name).</summary>
    public IReadOnlyList<CgzTextureSlot> Slots =>
        _game == CubeGame.Cube1
            ? [.. _cube1Names.Select((n, i) => (n, i)).Where(s => s.n is not null).Select(s => new CgzTextureSlot(s.i, s.n, ImagePath(s.n), 1))]
            : [.. _slots.Select((s, i) => new CgzTextureSlot(i, s.Name, ImagePath(s.Name), s.Scale))];

    /// <summary>The number of slots (Cube 1: one past the highest slot with an image name).</summary>
    public int SlotCount => _game == CubeGame.Cube1 ? Array.FindLastIndex(_cube1Names, n => n is not null) + 1 : _slots.Count;

    /// <summary>The map model slots in order.</summary>
    public IReadOnlyList<CgzMapModel> MapModels => _mapModels;

    /// <summary>The sky the configs set (<c>loadsky</c>), as written, or null.</summary>
    public string? Sky { get; private set; }

    /// <summary>The sky images' common path relative to the install root, without the <c>_ft.jpg</c>-style side suffix, or null.</summary>
    public string? SkyBase => Sky is null ? null
        : _ac13 ? Join("packages/textures/skymaps/", Clean(Sky.StartsWith("textures/skymaps/", StringComparison.Ordinal) ? Sky["textures/skymaps/".Length..] : Sky))
        : Join("packages/", Clean(Sky));

    /// <summary>A sky image (<paramref name="side"/>: <c>ft bk lf rt dn up</c>) relative to the install root, or null.</summary>
    public string? SkyImage(string side) => SkyBase is { } b ? $"{b}_{side}.jpg" : null;

    /// <summary>
    /// What the game draws for an index without a slot: Cube 1's crosshair image, AssaultCube's "no texture" image (or
    /// the one <c>loadnotexture</c> set).
    /// </summary>
    public string NoTextureImage => _game == CubeGame.Cube1 ? "data/crosshair.png" : _noTexture ?? "packages/misc/notexture.jpg";

    /// <summary>The folder slot files are relative to.</summary>
    public static string TextureFolder(CubeGame game) => game == CubeGame.Cube1 ? "packages/" : "packages/textures/";

    /// <summary>The image a slot name loads, relative to the install root (<c>&lt;command&gt;</c> prefixes and a leading <c>./</c> removed).</summary>
    public string? ImagePath(string? name) => Join(TextureFolder(_game), Clean(name));

    /// <summary>
    /// A folder and a name as the game joins them (<see cref="CubeFiles.Join"/>: <c>..</c> steps back out of the folder,
    /// as one sample slot's <c>../models/...</c> does); null when the result would leave the install root.
    /// </summary>
    private static string? Join(string folder, string? name) => CubeFiles.Join(folder, name);

    private static string? Clean(string? name) => CubeFiles.StripCommands(name);

    /// <summary>
    /// What the game draws on a face with texture index <paramref name="index"/>: its slot's image and scale, or the
    /// <see cref="NoTextureImage"/> when the index has no slot. Index 0 is the sky.
    /// </summary>
    public CubeFaceTexture Resolve(int index)
    {
        if (_game == CubeGame.Cube1)
        {
            if ((uint)index < Cube1Slots && _cube1Names[index] is { } name)
                return new CubeFaceTexture(index, index, ImagePath(name), 1, 0, 0, 0, CubeTextureSource.Slot);
        }
        else if ((uint)index < (uint)_slots.Count)
        {
            var s = _slots[index];
            return new CubeFaceTexture(index, index, ImagePath(s.Name), s.Scale, 0, 0, 0, CubeTextureSource.Slot);
        }
        return new CubeFaceTexture(index, -1, NoTextureImage, 1, 0, 0, 0, CubeTextureSource.NoTexture);
    }

    // ---------------------------------------------------------------- commands

    CubeCommandResult ICubeCommandSink.Run(CubeScript script, CubeCommand c)
    {
        bool cube1 = _game == CubeGame.Cube1;
        switch (c.Name)
        {
            case "texturereset":
                if (cube1) _cube1Counter = 0;
                else _slots.Clear();
                return CubeCommandResult.Run;
            case "texture":
                return cube1 ? Cube1Texture(c) : Texture(c);
            case "mapmodelreset":
                _mapModels.Clear();
                return CubeCommandResult.Run;
            case "mapmodel":
                return MapModel(c);
            case "loadsky":
                if (c.Arg(0) is not { } sky) return CubeCommandResult.Skipped;
                Sky = sky.Length > 0 ? sky : null;
                return CubeCommandResult.Run;
            case "loadnotexture" when !cube1:
                if (c.Arg(0) is not { } file) return CubeCommandResult.Skipped;
                _noTexture = file.Length > 0 ? Join("packages/textures/", Clean(file)) : null;
                return CubeCommandResult.Run;
            default:
                if (!NoEffect.Contains(c.Name)) return CubeCommandResult.Skipped;
                if (Recorded.Contains(c.Name)) _settings[c.Name] = c.Arguments;
                return CubeCommandResult.Ignored;
        }
    }

    /// <summary>The look-and-feel commands whose last arguments <see cref="Settings"/> keeps.</summary>
    private static readonly HashSet<string> Recorded = new(StringComparer.Ordinal) { "fog", "fogcolour", "shadowyaw", "watercolour" };

    private readonly Dictionary<string, ImmutableArray<string?>> _settings = new(StringComparer.Ordinal);

    /// <summary>
    /// The arguments the configs last gave <c>fog</c>, <c>fogcolour</c>, <c>shadowyaw</c> and <c>watercolour</c> (each
    /// as written; null for one that was not a plain value); a command never run is absent.
    /// </summary>
    public IReadOnlyDictionary<string, ImmutableArray<string?>> Settings => _settings;

    /// <summary>Cube 1: each <c>texture</c> takes the next slot number; only frame 0 is drawn, and slots from 256 on are ignored.</summary>
    private CubeCommandResult Cube1Texture(CubeCommand c)
    {
        int num = _cube1Counter++;
        int frame = c.Int(0);
        if (num >= Cube1Slots || frame != 0) return CubeCommandResult.Run;
        _cube1Names[num] = c.Arg(1);
        return CubeCommandResult.Run;
    }

    /// <summary>AssaultCube: each <c>texture</c> adds a slot; a scale outside (0, 2] (1.3: (0, 4]) is 1.</summary>
    private CubeCommandResult Texture(CubeCommand c)
    {
        if (_slots.Count >= MaxSlots) return CubeCommandResult.Run;
        float scale = c.Float(0);
        float max = _ac13 ? 4 : 2;
        _slots.Add((c.Arg(1), scale > 0 && scale <= max ? scale : 1));
        return CubeCommandResult.Run;
    }

    private CubeCommandResult MapModel(CubeCommand c)
    {
        if (_mapModels.Count >= MaxSlots) return CubeCommandResult.Run;
        string? name = c.Arg(4);
        if (_ac13 && (c.Arg(3) is "" || name is ""))
            return CubeCommandResult.Ignored; // 1.3 ignores a mapmodel without a scale or a name
        float scale = 1;
        int snap = 0, flags = 0;
        if (_game == CubeGame.Cube1) snap = c.Int(3);
        else if (_ac13)
        {
            scale = c.Float(3);
            if (scale < 0.25f || scale > 4) scale = 1;
            if (c.Arg(5) is { Length: > 0 }) flags = c.Int(5);
        }
        string? folder = Join(_game == CubeGame.Cube1 ? "packages/models/" : "packages/models/mapmodels/", Clean(name));
        _mapModels.Add(new CgzMapModel(_mapModels.Count, c.Int(0), c.Int(1), c.Int(2), snap, scale, flags, name, folder));
        return CubeCommandResult.Run;
    }
}
