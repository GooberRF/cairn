using Cairn.Lvl.Model;

namespace Cairn.Lvl.Reading;

/// <summary>A world texture slot a config defined (<c>texture 0 FILE [rot xoff yoff scale]</c> and the <c>tex*</c> commands after it).</summary>
/// <param name="Index">The slot's number (0 is the sky, 1 the default geometry texture).</param>
/// <param name="Name">The diffuse file as written (with any <c>&lt;command&gt;</c> prefixes), or null when it was not a plain value.</param>
/// <param name="Image">The image file relative to the install root, or null.</param>
public sealed record CubeTextureSlot(int Index, string? Name, string? Image);

/// <summary>Where a face's texture came from.</summary>
public enum CubeTextureSource
{
    /// <summary>The face's own slot.</summary>
    Slot,
    /// <summary>The index has no slot: the game draws slot 1, the default geometry texture.</summary>
    DefaultGeometry,
    /// <summary>The game draws its "no texture" image (no slot 1, or a slot the configs removed).</summary>
    NoTexture,
}

/// <summary>
/// What the game draws on a face with a texture index: the image (relative to the install root), and the scale,
/// rotation (0 to 7) and offset (texels) its UVs use. Index 0 is the sky, which the game does not texture.
/// </summary>
public readonly record struct CubeFaceTexture(int Index, int Slot, string? Image, float Scale, int Rotation, int OffsetX, int OffsetY, CubeTextureSource Source)
{
    /// <summary>True for index 0: the sky shows through the face.</summary>
    public bool IsSky => Index == 0;
}

/// <summary>
/// The texture slots of a Sauerbraten or Tesseract map: the configs the game runs (its default map settings, then the
/// map's own) read with <see cref="CubeScript"/>, bound to the map's virtual slots as the game binds them (each new
/// slot takes the next unchanged virtual slot; the changed ones are its variants), and a resolver from a face's texture
/// index to an image, scale, rotation and offset with the game's fallback. Also keeps the map model list and the
/// skybox the configs set. Commands that depend on evaluation (conditions, aliases, loops) are skipped and counted.
/// </summary>
public sealed class CubeTextures : ICubeCommandSink
{
    private const int Unbound = -1, Removed = -2;
    private const int MaxSlots = 0x10000;

    private sealed class VSlot
    {
        public OgzVSlotFields Changed;
        public int Next = -1;
        public int Slot = Unbound;
        public float Scale = 1;
        public int Rotation, OffsetX, OffsetY;
    }

    private sealed class SlotRecord(string? name)
    {
        public string? Name { get; } = name;
        public int Root = -1;
    }

    private static readonly HashSet<string> Materials = new(StringComparer.Ordinal)
    {
        "air", "water", "water1", "water2", "water3", "water4", "glass", "glass1", "glass2", "glass3", "glass4",
        "lava", "lava1", "lava2", "lava3", "lava4", "clip", "noclip", "gameclip", "death", "nogi", "alpha",
    };

    /// <summary>Commands that only touch shaders, materials, decals, sounds or rendering, not world slots or their UVs.</summary>
    private static readonly HashSet<string> NoEffect = new(StringComparer.Ordinal)
    {
        "setshader", "setshaderparam", "setpixelparam", "setvertexparam", "setuniformparam", "materialreset", "decalreset",
        "texcolor", "texscroll", "texalpha", "texlayer", "texdetail", "texrefract", "texsmooth", "texgrass", "autograss",
        "texffenv", "texbumpwrap", "mapsound", "mapsoundreset", "decalload",
    };

    private readonly CubeGame _game;
    private readonly List<VSlot> _vslots = [];
    private readonly List<SlotRecord> _slots = [];
    private readonly List<string?> _mapModels = [];
    private bool _lastWasMaterial; // Sauerbraten: sub-textures after a material's texture belong to the material
    private int _current = -1; // Tesseract: the slot the tex* commands change (-1 none, or not a world slot)
    private readonly CubeScript _script;

    private CubeTextures(CubeGame game, IReadOnlyList<OgzVSlot> fileSlots, CubeFiles files, CancellationToken cancellationToken)
    {
        _game = game;
        foreach (var v in fileSlots)
            _vslots.Add(new VSlot { Changed = v.Changed, Scale = v.Scale, Rotation = v.Rotation, OffsetX = v.OffsetX, OffsetY = v.OffsetY });
        for (int i = 0; i < fileSlots.Count; i++)
            if (fileSlots[i].Previous >= 0 && fileSlots[i].Previous < fileSlots.Count) _vslots[fileSlots[i].Previous].Next = i;
        _script = new CubeScript(files, this, cancellationToken);
    }

    /// <summary>Runs configs (paths relative to the install root, in order) against a map's virtual slots.</summary>
    /// <param name="game">The game whose commands and folders apply.</param>
    /// <param name="fileSlots">The virtual slots stored in the map (<see cref="OgzMap.VSlots"/>; empty for old maps).</param>
    /// <param name="files">The install's files.</param>
    /// <param name="configs">The configs to run; a missing one is listed in <see cref="CubeScript.Missing"/>.</param>
    /// <param name="cancellationToken">Stops the run.</param>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static CubeTextures Run(CubeGame game, IReadOnlyList<OgzVSlot> fileSlots, CubeFiles files, IEnumerable<string> configs, CancellationToken cancellationToken = default)
    {
        var t = new CubeTextures(game, fileSlots, files, cancellationToken);
        foreach (string config in configs) t._script.Exec(config);
        return t;
    }

    /// <summary>Runs the game's default map settings and the map's own config for a map read from <paramref name="mapPath"/>.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static CubeTextures ForMap(OgzMap map, string mapPath, CubeInstall install, CubeFiles files, CancellationToken cancellationToken = default) =>
        Run(map.Game, map.HasFileVSlots ? map.VSlots : [], files, install.Configs(mapPath), cancellationToken);

    /// <summary>The slots with no configs at all (every face falls back): for a map without an install.</summary>
    public static CubeTextures Empty(CubeGame game) => new(game, [], new CubeFiles(_ => null, _ => false), default);

    /// <summary>The script reader's counts: commands run, skipped and ignored, files run and missing, problems.</summary>
    public CubeScript Script => _script;

    public CubeGame Game => _game;

    /// <summary>The world slots defined, in order.</summary>
    public IReadOnlyList<CubeTextureSlot> Slots => [.. _slots.Select((s, i) => new CubeTextureSlot(i, s.Name, ImagePath(s.Name)))];

    public int SlotCount => _slots.Count;

    /// <summary>The map model names (entity attribute indexes this list), null where a name was not a plain value.</summary>
    public IReadOnlyList<string?> MapModels => _mapModels;

    /// <summary>The last skybox a config set (<c>skybox</c>, <c>loadsky</c>), or null; it overrides the map variable.</summary>
    public string? Skybox { get; private set; }

    /// <summary>The folder slot files are relative to.</summary>
    public static string TextureFolder(CubeGame game) => game == CubeGame.Tesseract ? "media/texture/" : "packages/";

    /// <summary>The game's "no texture" image, relative to the install root.</summary>
    public static string NoTextureImage(CubeGame game) => game == CubeGame.Tesseract ? "media/texture/game/notexture.png" : "packages/textures/notexture.png";

    /// <summary>
    /// The image a slot name loads, relative to the install root: the text after the last <c>&gt;</c> (the game's own
    /// rule for <c>&lt;command&gt;</c> prefixes, unlike the model and Cube 1 names' <see cref="CubeFiles.StripCommands"/>), under the texture folder.
    /// </summary>
    public string? ImagePath(string? name)
    {
        if (name is null) return null;
        int gt = name.LastIndexOf('>');
        string file = gt >= 0 ? name[(gt + 1)..] : name;
        return CubeFiles.Normalize(TextureFolder(_game) + file);
    }

    /// <summary>
    /// What the game draws on a face with texture index <paramref name="index"/>: the virtual slot when it has a slot,
    /// else slot 1's, else the "no texture" image. Scale, rotation and offset are the virtual slot's own where it
    /// changed them, else its slot's.
    /// </summary>
    public CubeFaceTexture Resolve(int index)
    {
        var source = CubeTextureSource.Slot;
        VSlot? v = index >= 0 && index < _vslots.Count && _vslots[index].Slot != Unbound ? _vslots[index] : null;
        if (v is null)
        {
            source = CubeTextureSource.DefaultGeometry;
            if (_slots.Count > 1 && _slots[1].Root >= 0 && _slots[1].Root < _vslots.Count) v = _vslots[_slots[1].Root];
        }
        if (v is null || v.Slot < 0 || v.Slot >= _slots.Count)
            return new CubeFaceTexture(index, -1, NoTextureImage(_game), 1, 0, 0, 0, CubeTextureSource.NoTexture);
        var slot = _slots[v.Slot];
        var root = slot.Root >= 0 ? _vslots[slot.Root] : v;
        bool Own(OgzVSlotFields f) => (v.Changed & f) != 0;
        return new CubeFaceTexture(index, v.Slot, ImagePath(slot.Name),
            Own(OgzVSlotFields.Scale) ? v.Scale : root.Scale,
            Own(OgzVSlotFields.Rotation) ? v.Rotation : root.Rotation,
            Own(OgzVSlotFields.Offset) ? v.OffsetX : root.OffsetX,
            Own(OgzVSlotFields.Offset) ? v.OffsetY : root.OffsetY,
            source);
    }

    // ---------------------------------------------------------------- commands

    CubeCommandResult ICubeCommandSink.Run(CubeScript script, CubeCommand c)
    {
        bool tesseract = _game == CubeGame.Tesseract;
        switch (c.Name)
        {
            case "texturereset":
                if (c.Arg(0) is null) return CubeCommandResult.Skipped;
                TextureReset(c.Int(0));
                return CubeCommandResult.Run;
            case "texture":
                return Texture(c);
            case "texscale":
            case "texrotate":
            case "texoffset":
                return Modify(c);
            case "mmodel" when !tesseract:
                _mapModels.Add(c.Arg(0));
                return CubeCommandResult.Run;
            case "mapmodel":
                _mapModels.Add(c.Arg(tesseract ? 0 : 3));
                return CubeCommandResult.Run;
            case "mapmodelreset":
                if (c.Arg(0) is null) return CubeCommandResult.Skipped;
                int keep = Math.Clamp(c.Int(0), 0, _mapModels.Count);
                _mapModels.RemoveRange(keep, _mapModels.Count - keep);
                return CubeCommandResult.Run;
            case "skybox":
            case "loadsky":
                if (c.Arg(0) is not { } sky) return CubeCommandResult.Skipped;
                Skybox = sky.Length > 0 ? sky : null;
                return CubeCommandResult.Run;
            // Tesseract's helper aliases (config/stdlib.cfg), taken as built in
            case "texsky" when tesseract:
                _current = NewSlot("game/sky.png", 0, 0, 0, 0);
                return CubeCommandResult.Run;
            case "texerror" when tesseract:
                _current = NewSlot("game/notexture.png", 0, 0, 0, 0);
                return CubeCommandResult.Run;
            case "texnorender" when tesseract:
                _current = NewSlot("game/norender.png", 0, 0, 0, 0);
                return CubeCommandResult.Run;
            case "texload" when tesseract:
                if (c.Arg(0) is not { Length: > 0 } tex) return CubeCommandResult.Skipped;
                if (!script.Exec($"media/texture/{tex}.tex")) _current = NewSlot("game/notexture.png", 0, 0, 0, 0);
                return CubeCommandResult.Run;
            default:
                return NoEffect.Contains(c.Name) ? CubeCommandResult.Ignored : CubeCommandResult.Skipped;
        }
    }

    private CubeCommandResult Texture(CubeCommand c)
    {
        if (c.Arg(0) is not { } type) return CubeCommandResult.Skipped;
        if (_game == CubeGame.Tesseract)
        {
            if (type is "0" or "c")
            {
                if (_slots.Count >= MaxSlots) return CubeCommandResult.Run;
                _current = NewSlot(c.Arg(1), c.Int(2), c.Int(3), c.Int(4), c.Float(5));
            }
            else if (type == "decal" || Materials.Contains(type)) _current = -1;
            return CubeCommandResult.Run;
        }

        // Sauerbraten: a letter, else the number (atoi: a word that is not a number is 0, the diffuse map)
        if (_slots.Count >= MaxSlots) return CubeCommandResult.Run;
        int tnum = type switch { "c" => 0, "u" => 1, "d" => 2, "n" => 3, "g" => 4, "s" => 5, "z" => 6, "a" => 7, "e" => 8, _ => CubeScript.Atoi(type) };
        bool material = Materials.Contains(type);
        if (tnum == 0) _lastWasMaterial = material;
        else if (_lastWasMaterial) material = true;
        else if (_slots.Count == 0) return CubeCommandResult.Run;
        if (tnum == 0 && !material) NewSlot(c.Arg(1), c.Int(2), c.Int(3), c.Int(4), c.Float(5));
        return CubeCommandResult.Run;
    }

    private CubeCommandResult Modify(CubeCommand c)
    {
        int target = _game == CubeGame.Tesseract ? _current : _slots.Count - 1;
        if (target < 0 || target >= _slots.Count) return CubeCommandResult.Run; // the game ignores it too
        if (c.Arg(0) is null || (c.Name == "texoffset" && c.Arg(1) is null)) return CubeCommandResult.Skipped;
        if (_slots[target].Root < 0) return CubeCommandResult.Run; // its root was removed (see TextureReset): nothing to change
        var root = _vslots[_slots[target].Root];
        switch (c.Name)
        {
            case "texscale":
                float s = c.Float(0);
                root.Scale = s <= 0 ? 1 : s;
                break;
            case "texrotate":
                root.Rotation = Math.Clamp(c.Int(0), 0, 7);
                break;
            default:
                root.OffsetX = Math.Max(0, c.Int(0));
                root.OffsetY = Math.Max(0, c.Int(1));
                break;
        }
        return CubeCommandResult.Run;
    }

    /// <summary>A new world slot, bound to the next unchanged virtual slot after the last slot's root (or a new one).</summary>
    private int NewSlot(string? name, int rotation, int offsetX, int offsetY, float scale)
    {
        int k = _slots.Count;
        var slot = new SlotRecord(name);
        _slots.Add(slot);
        int offset = 0;
        for (int i = k - 1; i >= 0; i--)
        {
            if (_slots[i].Root >= 0)
            {
                offset = _slots[i].Root + 1;
                break;
            }
        }
        int root = -1;
        for (int i = offset; i < _vslots.Count; i++)
        {
            if (_vslots[i].Changed == OgzVSlotFields.None)
            {
                root = i;
                break;
            }
        }
        if (root < 0)
        {
            root = _vslots.Count;
            _vslots.Add(new VSlot());
        }
        slot.Root = root;
        // the root and its variant chain now belong to the slot (a chain is walked at most once round)
        for (int v = root, steps = 0; v >= 0 && steps < _vslots.Count; v = _vslots[v].Next, steps++) _vslots[v].Slot = k;
        var r = _vslots[root];
        r.Rotation = Math.Clamp(rotation, 0, 7);
        r.OffsetX = Math.Max(0, offsetX);
        r.OffsetY = Math.Max(0, offsetY);
        r.Scale = scale <= 0 ? 1 : scale;
        _lastWasMaterial = false;
        return k;
    }

    /// <summary>Keeps the first <paramref name="keep"/> slots; the rest's virtual slots lose their slot, and unchanged ones at the end go.</summary>
    private void TextureReset(int keep)
    {
        int limit = Math.Clamp(keep, 0, _slots.Count);
        for (int i = limit; i < _slots.Count; i++)
            for (int v = _slots[i].Root, steps = 0; v >= 0 && steps < _vslots.Count; v = _vslots[v].Next, steps++) _vslots[v].Slot = Removed;
        _slots.RemoveRange(limit, _slots.Count - limit);
        int count = _vslots.Count;
        while (_vslots.Count > 0 && _vslots[^1].Slot == Removed && _vslots[^1].Changed == OgzVSlotFields.None) _vslots.RemoveAt(_vslots.Count - 1);
        if (_vslots.Count < count)
        {
            // A map's links may join chains (an unchanged vslot can name a previous one), so a removed vslot can still be
            // linked from one that stays or be a kept slot's root. The game keeps such dangling pointers to freed vslots;
            // here the links end and such a slot loses its root (texscale and the like then do nothing, and as slot 1 it
            // no longer stands in for indices without a slot: they draw "no texture").
            foreach (var v in _vslots)
                if (v.Next >= _vslots.Count) v.Next = -1;
            foreach (var s in _slots)
                if (s.Root >= _vslots.Count) s.Root = -1;
        }
        _current = -1;
    }
}
