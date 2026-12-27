using Cairn.Lvl.Model;

namespace Cairn.Lvl.Reading;

/// <summary>The model formats the Cube engines load, in the order Sauerbraten and Tesseract try them.</summary>
public enum CubeModelFormat
{
    Md2,
    Md3,
    Md5,
    Obj,
    Smd,
    Iqm,
}

/// <summary>A part of a model: the mesh file it loads and the settings that place it.</summary>
/// <param name="File">The mesh file relative to the install root, or null when its path leaves the root.</param>
public sealed record CubeModelPart(string? File)
{
    /// <summary>The frame of the part's <c>mapmodel</c> animation, or -1 when it has none (frame 0 is shown).</summary>
    public int Frame { get; set; } = -1;
    public float PitchScale { get; set; } = 1;
    public float PitchOffset { get; set; }
    public float PitchMin { get; set; }
    public float PitchMax { get; set; }
}

/// <summary>A skin command: the image the named meshes (<c>*</c> for all) of a part draw with.</summary>
/// <param name="Part">The part (the last one loaded when the command ran).</param>
/// <param name="Mesh">The mesh name, or <c>*</c>.</param>
/// <param name="Image">The image relative to the install root, or null when its path leaves the root.</param>
public sealed record CubeModelSkin(int Part, string Mesh, string? Image);

/// <summary>A per-mesh setting of a part (meshes hidden by <c>tricollide</c>, back faces drawn by <c>cullface 0</c>).</summary>
public sealed record CubeModelMeshSetting(int Part, string Mesh, bool Value);

/// <summary>
/// A map model as the game finds and configures it: which format loads (in the game's order), the mesh files of its
/// parts, its skins, and the model settings a still copy needs (scale, translation, yaw, pitch and roll offsets,
/// collision, culling, hidden meshes, the <c>mapmodel</c> animation frame). The model's config (<c>md3.cfg</c>,
/// <c>obj.cfg</c>...) is read with <see cref="CubeScript"/>; commands that only touch shading, animation speed, bounding
/// boxes or the editor are ignored, everything else unknown is skipped and counted. Files are read only inside the
/// install root: a path whose <c>..</c> parts would leave it is refused.
/// </summary>
public sealed class CubeModelConfig : ICubeCommandSink
{
    private static readonly HashSet<string> Generic = new(StringComparer.OrdinalIgnoreCase)
    {
        "spec", "ambient", "glow", "glare", "alphatest", "alphablend", "envmap", "bumpmap", "fullbright", "shader", "scroll",
        "noclip", "gloss", "decal", "color", "emit", "tag", "adjust", "pitchcorrect", "pitchtarget", "animpart", "hitzone",
    };

    private readonly CubeGame _game;
    private readonly string _prefix;
    private string? _dir;
    private readonly CubeScript _script;
    private CubeModelFormat _loading;

    private CubeModelConfig(CubeGame game, string folder, CubeFiles files, CancellationToken cancellationToken = default)
    {
        _game = game;
        _prefix = game == CubeGame.Tesseract ? "media/model/" : "packages/models/";
        Folder = folder;
        _dir = folder;
        _script = new CubeScript(files, this, cancellationToken);
    }

    public CubeGame Game => _game;

    /// <summary>The model's folder relative to the install root.</summary>
    public string Folder { get; }

    /// <summary>The format that loads.</summary>
    public CubeModelFormat Format { get; private set; }

    /// <summary>True when a config file loaded the parts; false when the game's default file did (<c>tris.md2</c>...).</summary>
    public bool Configured { get; private set; }

    /// <summary>The parts, in load order (the games draw part 0, and the others only where a tag links them to it).</summary>
    public List<CubeModelPart> Parts { get; } = [];

    /// <summary>The skin commands in order; a later one wins for the meshes it names.</summary>
    public List<CubeModelSkin> Skins { get; } = [];

    /// <summary>The image a part's meshes draw before any skin command (the default <c>skin.jpg</c>/<c>skin.png</c>), or null for the game's "no texture" image.</summary>
    public string? DefaultSkin { get; private set; }

    /// <summary>Meshes the game does not draw (Tesseract's <c>tricollide</c>).</summary>
    public List<CubeModelMeshSetting> Hidden { get; } = [];

    /// <summary>Per-mesh culling (<c>cullface</c>): false draws both sides.</summary>
    public List<CubeModelMeshSetting> CullFace { get; } = [];

    /// <summary><c>mdlcullface</c>: false draws every mesh from both sides.</summary>
    public bool ModelCullFace { get; private set; } = true;

    /// <summary>The model scale (<c>mdlscale</c> as the game reads it; 1 when not set).</summary>
    public float Scale { get; private set; } = 1;

    /// <summary><c>mdltrans</c>, as written.</summary>
    public Vector3 Translate { get; private set; }

    /// <summary><c>mdlyaw</c>, <c>mdlpitch</c>, <c>mdlroll</c> in degrees.</summary>
    public float OffsetYaw { get; private set; }
    public float OffsetPitch { get; private set; }
    public float OffsetRoll { get; private set; }

    /// <summary><c>mdlcollide</c> (Sauerbraten, Tesseract): false when the model does not collide.</summary>
    public bool Collide { get; private set; } = true;

    /// <summary>Tag links between parts (<c>link</c> commands).</summary>
    public int Links { get; private set; }

    /// <summary>The script reader's counts.</summary>
    public CubeScript Script => _script;

    /// <summary>
    /// Finds and configures the model in <paramref name="folder"/> as the game does: Sauerbraten and Tesseract try md2
    /// (<c>tris.md2</c> here or in the parent folder, then <c>md2.cfg</c>), md3, md5, obj, smd and iqm (each its
    /// <c>&lt;format&gt;.cfg</c>, else its default file); AssaultCube md2 then md3; Cube 1 only <c>tris.md2</c> with
    /// <c>skin.jpg</c>. Null when nothing loads.
    /// </summary>
    /// <param name="game">The game.</param>
    /// <param name="folder">The model's folder relative to the install root (<see cref="ModelFolder"/>).</param>
    /// <param name="files">The install's files.</param>
    /// <param name="cancellationToken">Stops the reading of the model's config.</param>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static CubeModelConfig? Load(CubeGame game, string folder, CubeFiles files, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(files);
        string parent = folder.Contains('/') ? folder[..folder.LastIndexOf('/')] : "";
        string last = folder[(folder.LastIndexOf('/') + 1)..];
        string? Either(string file) => files.Exists($"{folder}/{file}") ? $"{folder}/{file}" : parent.Length > 0 && files.Exists($"{parent}/{file}") ? $"{parent}/{file}" : null;

        if (game == CubeGame.Cube1)
        {
            if (!files.Exists(folder + "/tris.md2")) return null;
            var c1 = new CubeModelConfig(game, folder, files) { Format = CubeModelFormat.Md2, DefaultSkin = folder + "/skin.jpg" };
            c1.Parts.Add(new CubeModelPart(folder + "/tris.md2"));
            return c1;
        }

        var formats = game == CubeGame.AssaultCube
            ? new[] { CubeModelFormat.Md2, CubeModelFormat.Md3 }
            : [CubeModelFormat.Md2, CubeModelFormat.Md3, CubeModelFormat.Md5, CubeModelFormat.Obj, CubeModelFormat.Smd, CubeModelFormat.Iqm];
        foreach (var format in formats)
        {
            string ext = Extension(format);
            var c = new CubeModelConfig(game, folder, files, cancellationToken) { Format = format, _loading = format };
            if (format == CubeModelFormat.Md2)
            {
                // md2 always loads its default file, then runs md2.cfg (here, else the parent's)
                if (Either("tris.md2") is not { } tris) continue;
                c.Parts.Add(new CubeModelPart(tris));
                c.DefaultSkin = FindSkin(folder, parent, files);
                if (!c._script.Exec(folder + "/md2.cfg") && parent.Length > 0) c._script.Exec(parent + "/md2.cfg");
                return c;
            }
            if (files.Exists($"{folder}/{ext}.cfg"))
            {
                c._script.Exec($"{folder}/{ext}.cfg");
                if (c.Parts.Count > 0 && c.Parts.All(p => p.File is not null && files.Exists(p.File)))
                {
                    c.Configured = true;
                    return c;
                }
            }
            var d = new CubeModelConfig(game, folder, files) { Format = format };
            string? file = format is CubeModelFormat.Md3 or CubeModelFormat.Obj ? Either("tris." + ext)
                : files.Exists($"{folder}/{last}.{(format == CubeModelFormat.Md5 ? "md5mesh" : ext)}") ? $"{folder}/{last}.{(format == CubeModelFormat.Md5 ? "md5mesh" : ext)}" : null;
            if (file is null) continue;
            d.Parts.Add(new CubeModelPart(file));
            if (format is CubeModelFormat.Md3 or CubeModelFormat.Obj) d.DefaultSkin = FindSkin(folder, parent, files);
            return d;
        }
        return null;
    }

    /// <summary>
    /// The folder of a map model slot's name relative to the install root (Sauerbraten <c>packages/models/NAME</c>,
    /// Tesseract <c>media/model/mapmodel/NAME</c>, Cube 1 <c>packages/models/NAME</c>, AssaultCube
    /// <c>packages/models/mapmodels/NAME</c>), with <c>&lt;...&gt;</c> prefixes and a leading <c>./</c> removed; null when the
    /// name is empty or its <c>..</c> parts leave the root.
    /// </summary>
    public static string? ModelFolder(CubeGame game, string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        string folder = game switch
        {
            CubeGame.Tesseract => "media/model/mapmodel/",
            CubeGame.AssaultCube => "packages/models/mapmodels/",
            _ => "packages/models/",
        };
        return Join(folder, name);
    }

    /// <summary>The file extension of a format (<c>md5mesh</c> is the md5 mesh).</summary>
    public static string Extension(CubeModelFormat format) => format.ToString().ToLowerInvariant();

    /// <summary>
    /// A folder and a file name as the games join them: <c>&lt;...&gt;</c> prefixes and a leading <c>./</c> removed,
    /// <c>..</c> stepping back out of the folder; null when the result is empty or would leave the install root.
    /// </summary>
    public static string? Join(string folder, string? name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        string n = CubeFiles.StripCommands(name)!;
        if (n.StartsWith('/') || n.Contains(':')) return null;
        return CubeFiles.Join(folder, n.Length > 0 ? n : "."); // a name that was only prefixes names the folder itself
    }

    /// <summary>The default skin the games look for: <c>skin.jpg</c>, <c>skin.png</c> in the folder, then in its parent.</summary>
    private static string? FindSkin(string folder, string parent, CubeFiles files)
    {
        foreach (string dir in parent.Length > 0 ? [folder, parent] : new[] { folder })
            foreach (string ext in new[] { "jpg", "png" })
                if (files.Exists($"{dir}/skin.{ext}")) return $"{dir}/skin.{ext}";
        return null;
    }

    // ---------------------------------------------------------------- commands

    CubeCommandResult ICubeCommandSink.Run(CubeScript script, CubeCommand c)
    {
        string name = c.Name;
        if (name.StartsWith("mdl", StringComparison.Ordinal)) return Model(c, name[3..]);
        string prefix = Extension(_loading);
        if (!name.StartsWith(prefix, StringComparison.Ordinal))
        {
            // another format's commands (a config shared between formats) and the games' other model commands
            return Enum.GetNames<CubeModelFormat>().Any(f => name.StartsWith(f.ToLowerInvariant(), StringComparison.Ordinal))
                || name is "mapmodel" or "mmodel" or "mapmodelreset" or "rdvert" or "rdeye" or "rdtri" or "rdjoint" or "rdlimitdist" or "rdlimitrot" or "rdanimjoints"
                ? CubeCommandResult.Ignored : CubeCommandResult.Skipped;
        }
        string what = name[prefix.Length..];
        switch (what)
        {
            case "load":
                if (c.Arg(0) is not { } file) return CubeCommandResult.Skipped;
                Parts.Add(new CubeModelPart(_dir is null ? null : Join(_dir, file)));
                if (Parts.Count > 1) Parts[^1].PitchScale = 0; // the games pitch only the first part
                return CubeCommandResult.Run;
            case "skin":
                if (Parts.Count == 0) return CubeCommandResult.Run; // the game reports "not loading" and does nothing
                if (c.Arg(0) is not { } mesh || c.Arg(1) is not { } tex) return CubeCommandResult.Skipped;
                Skins.Add(new CubeModelSkin(Parts.Count - 1, mesh, _dir is null ? null : Join(_dir, tex)));
                return CubeCommandResult.Run;
            case "dir":
                if (c.Arg(0) is not { } dir) return CubeCommandResult.Skipped;
                _dir = Join(_prefix, dir);
                return CubeCommandResult.Run;
            case "anim":
                if (Parts.Count == 0) return CubeCommandResult.Run;
                if (c.Arg(0) is not { } anims) return CubeCommandResult.Skipped;
                if (anims.Split('|', ' ').Any(a => a.Equals("mapmodel", StringComparison.OrdinalIgnoreCase)) && Parts[^1].Frame < 0)
                    Parts[^1].Frame = Math.Max(0, c.Int(1));
                return CubeCommandResult.Run;
            case "pitch":
                if (Parts.Count == 0) return CubeCommandResult.Run;
                var part = Parts[^1];
                part.PitchScale = c.Float(0);
                part.PitchOffset = c.Float(1);
                (part.PitchMin, part.PitchMax) = c.Float(2) != 0 || c.Float(3) != 0 ? (c.Float(2), c.Float(3))
                    : (-360 * Math.Abs(part.PitchScale) + part.PitchOffset, 360 * Math.Abs(part.PitchScale) + part.PitchOffset);
                return CubeCommandResult.Run;
            case "tricollide":
                if (Parts.Count == 0) return CubeCommandResult.Run;
                if (c.Arg(0) is not { } hidden) return CubeCommandResult.Skipped;
                Hidden.Add(new CubeModelMeshSetting(Parts.Count - 1, hidden, true));
                return CubeCommandResult.Run;
            case "cullface":
                if (Parts.Count == 0) return CubeCommandResult.Run;
                if (c.Arg(0) is not { } culled) return CubeCommandResult.Skipped;
                CullFace.Add(new CubeModelMeshSetting(Parts.Count - 1, culled, c.Int(1) != 0));
                return CubeCommandResult.Run;
            case "link":
                Links++;
                return CubeCommandResult.Run;
            default:
                return Generic.Contains(what) || what.StartsWith("anim", StringComparison.Ordinal) ? CubeCommandResult.Ignored : CubeCommandResult.Skipped;
        }
    }

    private CubeCommandResult Model(CubeCommand c, string what)
    {
        switch (what)
        {
            case "scale":
                if (_game == CubeGame.AssaultCube)
                {
                    int percent = c.Int(0);
                    Scale = percent > 0 ? percent / 100f : percent < 0 ? 0 : 0.3f;
                }
                else
                {
                    float percent = _game == CubeGame.Tesseract ? c.Float(0) : c.Int(0);
                    Scale = percent > 0 ? percent / 100f : 1;
                }
                return CubeCommandResult.Run;
            case "trans":
                Translate = new Vector3(c.Float(0), c.Float(1), c.Float(2));
                return CubeCommandResult.Run;
            case "yaw":
                OffsetYaw = c.Float(0);
                return CubeCommandResult.Run;
            case "pitch":
                OffsetPitch = c.Float(0);
                return CubeCommandResult.Run;
            case "roll" when _game == CubeGame.Tesseract:
                OffsetRoll = c.Float(0);
                return CubeCommandResult.Run;
            case "collide":
                Collide = c.Int(0) != 0;
                return CubeCommandResult.Run;
            case "cullface":
                ModelCullFace = c.Int(0) != 0;
                return CubeCommandResult.Run;
            default:
                return CubeCommandResult.Ignored; // shading, shadows, bounding boxes, spin, the editor's attributes
        }
    }
}
