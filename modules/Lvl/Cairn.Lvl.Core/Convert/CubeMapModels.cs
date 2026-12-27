using System.Globalization;
using System.Text;
using Cairn.Formats;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;
using Cairn.Rfa.Formats.V3d;
using Cairn.Rfa.Linting;
using Cairn.Vfx.Animation;
using Cairn.Vfx.Editing;
using Cairn.Vfx.Formats;

namespace Cairn.Lvl.Conversion;

/// <summary>What a map model slot says beyond the model's name.</summary>
/// <param name="Name">The model's name in the configs' list, or null when the slot has none.</param>
/// <param name="Snap">Cube 1: vertices snapped to this many model units (0 none).</param>
/// <param name="Collides">Cube 1 and AssaultCube: the slot gives the model a collision box (height above 0).</param>
internal sealed record CubeModelSlot(string? Name, int Snap = 0, bool Collides = true);

/// <summary>A rotation in a Cube map's world axes (Z up), by its columns: the images of the X, Y and Z axes.</summary>
internal readonly record struct CubeRotation(Vector3 X, Vector3 Y, Vector3 Z)
{
    public static CubeRotation Identity { get; } = new(Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ);

    public Vector3 Apply(Vector3 v) => X * v.X + Y * v.Y + Z * v.Z;

    public static CubeRotation operator *(CubeRotation a, CubeRotation b) => new(a.Apply(b.X), a.Apply(b.Y), a.Apply(b.Z));

    /// <summary>Right-handed rotations by degrees about the world axes (the engines' <c>rotate_around_*</c>).</summary>
    public static CubeRotation Rz(double degrees)
    {
        var (s, c) = SinCos(degrees);
        return new(new Vector3(c, s, 0), new Vector3(-s, c, 0), Vector3.UnitZ);
    }

    public static CubeRotation Ry(double degrees)
    {
        var (s, c) = SinCos(degrees);
        return new(new Vector3(c, 0, -s), Vector3.UnitY, new Vector3(s, 0, c));
    }

    public static CubeRotation Rx(double degrees)
    {
        var (s, c) = SinCos(degrees);
        return new(Vector3.UnitX, new Vector3(0, c, s), new Vector3(0, -s, c));
    }

    private static (float Sin, float Cos) SinCos(double degrees)
    {
        double a = degrees * Math.PI / 180;
        return ((float)Math.Sin(a), (float)Math.Cos(a));
    }
}

/// <summary>
/// Map models of a Cube-engine map as Alpine static meshes. Each model a map places is found and configured as the
/// game does it (<see cref="CubeModelConfig"/>), read in the frame the game shows (md2, md3 and OBJ; the other formats
/// are listed as not converted), and written once per size as a <c>.v3m</c> beside the group file, with its skins
/// through the map's <see cref="CubeTextureSet"/>. The model's own settings (scale, translation, yaw, pitch and roll
/// offsets) and the placement's size are built into the mesh, in RF axes and metres, with the mesh's origin moved to
/// the middle of its bounding box: the game gives an object the room its origin is in and draws it only there, and
/// maps often place a model with its origin on or just under a floor. Each placement becomes an
/// <see cref="RfAlpineMesh"/> turned by its yaw, pitch and roll as the game turns it, at the placement's position plus
/// that middle turned the same way, so the mesh shows where the game shows it.
/// A teleporter's model (<see cref="CubeMapModelPlacement.Spins"/>) is written as a looping <c>.vfx</c> instead, its
/// mesh keyframed to turn about the vertical axis through the placement as the game spins it, with its origin on that
/// axis at the middle of the model's height; its mesh object is not turned.
/// A model that cannot be converted is reported with its reason; nothing here stops the conversion.
/// </summary>
internal static class CubeMapModels
{
    /// <summary>The frames (1/15 s) of one turn of a teleporter's model: 360 degrees at the games' speed.</summary>
    public static readonly int SpinFrames = (int)Math.Round(360 / CubeLevelConversion.TeleportSpinDegreesPerSecond * VfxTime.FramesPerSecond);

    /// <summary>The rotation keys of one turn: one every quarter turn, so the shortest-path interpolation turns the right way.</summary>
    public const int SpinKeys = 4;

    /// <summary>The most triangles a converted model may have.</summary>
    public const int MaxTriangles = 1 << 18;

    /// <summary>The largest model file read.</summary>
    public const int MaxModelBytes = 64 << 20;

    /// <summary>Faces meeting at a vertex at more than this angle keep separate normals.</summary>
    private const float SmoothingAngle = 60;

    private const string MeshExtension = ".v3m";
    private const string EffectExtension = ".vfx";
    private const int Listed = 8;

    /// <summary>Room enough for any model's whole name as a mesh stem (the stem it would have without the length limit).</summary>
    private const int MaxModelNameLength = 4096;

    /// <summary>The Alpine static meshes, the <c>.v3m</c> files to write, how many placements and models converted.</summary>
    public sealed record Result(ImmutableArray<RfAlpineMesh> Meshes, ImmutableArray<LvlSideFile> Files, int Models);

    private sealed record VisibleMesh(CubeModelMesh Mesh, string Image, bool DoubleSided);

    private sealed class Model(string key, string name)
    {
        public string Key { get; } = key;
        public string Name { get; } = name;
        public CubeModelConfig? Config;
        public CubeModelFile? File;
        public List<VisibleMesh> Meshes = [];
        public string? Problem;
        public int Hidden;
        public bool Collides = true;
    }

    private sealed class Variant(Model model, float size, bool spins)
    {
        public Model Model { get; } = model;
        public float Size { get; } = size;
        /// <summary>A teleporter's spinning <c>.vfx</c>, not a <c>.v3m</c>.</summary>
        public bool Spins { get; } = spins;
        /// <summary>Spinning: how its placements turn the model before the spin, built into the mesh (they all turn it alike).</summary>
        public CubeRotation Turn = CubeRotation.Identity;
        public string FileName = "";
        public string? Problem;
        public int Placements;
        /// <summary>The middle of the model's bounding box (RF axes, metres), taken out of the mesh: its origin (spinning: on the axis, at the middle of its height).</summary>
        public Vector3 Centre;
    }

    /// <summary>Converts the placements (see the class summary); the report lines go under <see cref="LvlConvertCodes.CubeObjects"/>.</summary>
    /// <param name="game">The game.</param>
    /// <param name="space">The map's space (RF axes, metres per unit).</param>
    /// <param name="placements">The map models the map places.</param>
    /// <param name="slotOf">The slot of a placement.</param>
    /// <param name="files">The install's files (model files and images), or null without an install.</param>
    /// <param name="textures">The map's texture set (after its <see cref="CubeTextureSet.Prepare"/>); the skins are added to it, and the meshes named through it.</param>
    /// <param name="taken">File names already used beside the group file (made unique against).</param>
    /// <param name="firstUid">The uid of the first mesh object.</param>
    /// <param name="solidAt">Whether a map point (world units) is known to be inside solid geometry, or null to not check; placements whose origin is are reported.</param>
    /// <param name="r">The report.</param>
    /// <param name="ct">Stops the work.</param>
    public static Result Convert(CubeGame game, CubeSpace space, IReadOnlyList<CubeMapModelPlacement> placements, Func<CubeMapModelPlacement, CubeModelSlot> slotOf,
        CubeFiles? files, CubeTextureSet textures, HashSet<string> taken, int firstUid, Func<Vector3, bool>? solidAt, LvlReportBuilder r, CancellationToken ct)
    {
        var notConverted = new SortedDictionary<(bool Spins, string Reason), SortedDictionary<string, int>>();
        void NotConverted(bool spins, string reason, string name, int count = 1)
        {
            if (!notConverted.TryGetValue((spins, reason), out var names)) notConverted[(spins, reason)] = names = new SortedDictionary<string, int>(StringComparer.Ordinal);
            names[name] = names.GetValueOrDefault(name) + count;
        }

        // 1. Find, configure and read each model once.
        var models = new Dictionary<string, Model>(StringComparer.Ordinal);
        var placed = new List<(CubeMapModelPlacement Placement, Model Model)>();
        foreach (var p in placements)
        {
            ct.ThrowIfCancellationRequested();
            var slot = slotOf(p);
            if (files is null)
            {
                NotConverted(p.Spins, "no game install was found, so the model files are not known", slot.Name ?? $"slot {p.Slot.ToString(CultureInfo.InvariantCulture)}");
                continue;
            }
            if (string.IsNullOrEmpty(slot.Name))
            {
                NotConverted(p.Spins, "the slot names no model, so the game draws nothing", $"slot {p.Slot.ToString(CultureInfo.InvariantCulture)}");
                continue;
            }
            string? folder = CubeModelConfig.ModelFolder(game, slot.Name);
            if (folder is null)
            {
                NotConverted(p.Spins, "its path leaves the game's folder", slot.Name);
                continue;
            }
            string key = folder + "|" + slot.Snap.ToString(CultureInfo.InvariantCulture);
            if (!models.TryGetValue(key, out var model))
            {
                models[key] = model = new Model(key, slot.Name);
                Load(model, game, folder, slot, files, ct);
            }
            if (model.Problem is not null) NotConverted(p.Spins, model.Problem, model.Name);
            else placed.Add((p, model));
        }

        // 2. Name the skins (and copy them) through the texture set.
        var stems = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var model in models.Values.Where(m => m.Problem is null))
            foreach (var mesh in model.Meshes)
                stems.TryAdd(mesh.Image, SkinStem(mesh.Image));
        textures.PrepareImages(stems, ct);

        // 3. One mesh per model, size and kind (spinning or not), named in a stable order.
        var variants = new Dictionary<(string, float, bool), Variant>();
        foreach (var (p, model) in placed)
        {
            float size = Size(p.Scale);
            if (!variants.TryGetValue((model.Key, size, p.Spins), out var v))
                variants[(model.Key, size, p.Spins)] = v = new Variant(model, size, p.Spins) { Turn = p.Spins ? Placement(game, model, p) : CubeRotation.Identity };
            v.Placements++;
        }
        var files3 = new List<LvlSideFile>();
        foreach (var v in variants.Values.OrderBy(v => v.Model.Name, StringComparer.Ordinal).ThenBy(v => v.Model.Key, StringComparer.Ordinal).ThenBy(v => v.Size).ThenBy(v => v.Spins))
        {
            ct.ThrowIfCancellationRequested();
            string extension = v.Spins ? EffectExtension : MeshExtension;
            string suffix = v.Size == 1 ? "" : "_s" + Math.Round(v.Size * 100).ToString(CultureInfo.InvariantCulture);
            string stem = MeshStem(v.Model.Name, CubeTextureSet.MaxNameLength - extension.Length - textures.Prefix.Length - suffix.Length);
            string whole = MeshStem(v.Model.Name, MaxModelNameLength);
            v.FileName = textures.SideName(stem + suffix, extension, taken, whole + suffix + extension, cut: stem != whole);
            var bytes = Build(game, space, v, textures, out string? problem);
            if (bytes is null)
            {
                v.Problem = problem;
                NotConverted(v.Spins, problem!, v.Model.Name, v.Placements);
                continue;
            }
            files3.Add(new LvlSideFile(v.FileName, bytes));
        }

        // 4. Each placement as an Alpine mesh object, moved by its mesh's origin turned as the placement turns (a
        // spinning model's turn is in its mesh, and its origin is straight above the placement).
        var meshes = ImmutableArray.CreateBuilder<RfAlpineMesh>();
        var inSolid = new SortedDictionary<string, int>(StringComparer.Ordinal);
        int uid = firstUid;
        foreach (var (p, model) in placed)
        {
            var v = variants[(model.Key, Size(p.Scale), p.Spins)];
            if (v.Problem is not null) continue;
            var orientation = v.Spins ? RfMatrix.Identity : space.Orientation(Placement(game, model, p).Apply);
            var offset = orientation.Rotate(v.Centre);
            if (solidAt is not null && solidAt(p.SourcePosition + space.WorldDirection(offset) / space.MetresPerUnit))
            {
                string name = v.Spins ? model.Name + " at a teleport" : model.Name;
                inSolid[name] = inSolid.GetValueOrDefault(name) + 1;
            }
            meshes.Add(new RfAlpineMesh
            {
                Uid = uid++,
                Position = p.Position + offset,
                Orientation = orientation,
                MeshFile = v.FileName,
                // Alpine does not collide with animated (.vfx) meshes; the games' teleporter models do not collide either
                Collision = (byte)(model.Collides && !v.Spins ? 2 : 0),
                Material = 0,
            });
        }

        Report(game, models.Values, variants.Values, placed.Where(x => variants[(x.Model.Key, Size(x.Placement.Scale), x.Placement.Spins)].Problem is null).Select(x => x.Placement.Spins).ToList(),
            inSolid, notConverted, textures, r);
        return new Result(meshes.ToImmutable(), [.. files3], variants.Values.Where(v => v.Problem is null).Select(v => v.Model).Distinct().Count());
    }

    private static float Size(float scale) => float.IsFinite(scale) && scale > 0 ? (float)Math.Round(scale, 4) : 1;

    /// <summary>Finds, configures and reads a model; sets <see cref="Model.Problem"/> when it cannot be converted.</summary>
    private static void Load(Model model, CubeGame game, string folder, CubeModelSlot slot, CubeFiles files, CancellationToken ct)
    {
        var config = CubeModelConfig.Load(game, folder, files, ct);
        if (config is null)
        {
            model.Problem = $"the game finds no model file in {folder}";
            return;
        }
        model.Config = config;
        if (config.Format is not (CubeModelFormat.Md2 or CubeModelFormat.Md3 or CubeModelFormat.Obj))
        {
            model.Problem = $"it is a .{CubeModelConfig.Extension(config.Format)} model, a format this conversion does not read";
            return;
        }
        var part = config.Parts[0];
        if (part.File is null)
        {
            model.Problem = "its mesh file's path leaves the game's folder";
            return;
        }
        byte[]? bytes = files.Read(part.File);
        if (bytes is null)
        {
            model.Problem = $"{part.File} could not be read";
            return;
        }
        if (bytes.Length > MaxModelBytes)
        {
            model.Problem = $"{part.File} is larger than {MaxModelBytes >> 20} MB";
            return;
        }
        int frame = Math.Max(0, part.Frame);
        try
        {
            model.File = config.Format switch
            {
                CubeModelFormat.Md2 => Md2Reader.Read(bytes, part.File, frame, game == CubeGame.Cube1 ? slot.Snap : 0),
                CubeModelFormat.Md3 => Md3Reader.Read(bytes, part.File, frame),
                _ => CubeObjModelReader.Read(bytes, part.File),
            };
        }
        catch (AssetFormatException e)
        {
            model.Problem = "its mesh file is damaged (" + e.Message.TrimEnd('.') + ")";
            return;
        }
        model.Collides = game is CubeGame.Sauerbraten or CubeGame.Tesseract ? config.Collide : slot.Collides;

        // which meshes draw, with which skin, from which sides (the commands for part 0, in order)
        static bool Names(string pattern, string mesh) => pattern == "*" || pattern.Length > 0 && pattern == mesh;
        string noTexture = game switch
        {
            CubeGame.Sauerbraten or CubeGame.Tesseract => CubeTextures.NoTextureImage(game),
            CubeGame.AssaultCube => "packages/misc/notexture.jpg",
            _ => "data/crosshair.png",
        };
        int triangles = 0;
        foreach (var mesh in model.File.Meshes)
        {
            if (config.Hidden.Any(h => h.Part == 0 && Names(h.Mesh, mesh.Name)))
            {
                model.Hidden++;
                continue;
            }
            if (mesh.TriangleCount == 0) continue;
            string? image = config.DefaultSkin;
            foreach (var skin in config.Skins)
                if (skin.Part == 0 && Names(skin.Mesh, mesh.Name)) image = skin.Image;
            bool cull = config.ModelCullFace;
            foreach (var setting in config.CullFace)
                if (setting.Part == 0 && Names(setting.Mesh, mesh.Name)) cull = setting.Value;
            model.Meshes.Add(new VisibleMesh(mesh, image ?? noTexture, !cull));
            triangles += mesh.TriangleCount;
        }
        if (model.Meshes.Count == 0) model.Problem = "it has no mesh the game draws";
        else if (triangles > MaxTriangles) model.Problem = $"it has {triangles.ToString("N0", CultureInfo.InvariantCulture)} triangles, more than the {MaxTriangles.ToString("N0", CultureInfo.InvariantCulture)} converted";
    }

    // ---------------------------------------------------------------- space

    /// <summary>
    /// A model vertex (a file position) in the map's world axes and units, relative to the placement and before its
    /// turn: the format's axes as the game reads them, then the model's translation, scale and offsets, then the size.
    /// </summary>
    private static Vector3 Bake(CubeGame game, Model model, float size, Vector3 p)
    {
        var c = model.Config!;
        var t = new Vector3(c.Translate.X, -c.Translate.Y, c.Translate.Z); // the games flip the translation's y with the model's
        switch (game)
        {
            case CubeGame.Sauerbraten:
            case CubeGame.Tesseract:
            {
                var v = c.Format == CubeModelFormat.Obj ? new Vector3(p.Z, -p.X, p.Y) : new Vector3(p.X, -p.Y, p.Z);
                if (game == CubeGame.Sauerbraten)
                {
                    // Sauerbraten keeps a quarter of the model scale; mdlpitch turns about -y, after mdlyaw
                    var part = c.Parts[0];
                    float pitch = Clamp(part, part.PitchScale * c.OffsetPitch + part.PitchOffset, sauerbraten: true);
                    return (CubeRotation.Ry(-pitch) * CubeRotation.Rz(c.OffsetYaw)).Apply((v + t) * (c.Scale / 4 * size));
                }
                return (CubeRotation.Rz(c.OffsetYaw) * CubeRotation.Rx(c.OffsetPitch) * CubeRotation.Ry(-c.OffsetRoll)).Apply((v + t) * (c.Scale * size));
            }
            case CubeGame.AssaultCube:
            {
                var v = c.Format == CubeModelFormat.Md3 ? new Vector3(p.Y, p.X, p.Z) : new Vector3(p.X, -p.Y, p.Z);
                return (v + t) * (c.Scale / 16 * size);
            }
            default:
                return new Vector3(p.X, -p.Y, p.Z) / 16 * size;
        }
    }

    /// <summary>How a placement turns its model, in world axes (the games' yaw, pitch and roll and the model's pitch settings).</summary>
    private static CubeRotation Placement(CubeGame game, Model model, CubeMapModelPlacement p)
    {
        switch (game)
        {
            case CubeGame.Sauerbraten:
                return CubeRotation.Rz(p.Yaw);
            case CubeGame.Tesseract:
            {
                var part = model.Config!.Parts[0];
                if (part.PitchScale != 0)
                    return CubeRotation.Rz(p.Yaw) * CubeRotation.Rx(Clamp(part, part.PitchScale * p.Pitch + part.PitchOffset, sauerbraten: false)) * CubeRotation.Ry(-p.Roll);
                return CubeRotation.Rz(p.Yaw) * CubeRotation.Ry(-p.Roll) * CubeRotation.Rx(Clamp(part, part.PitchOffset, sauerbraten: false));
            }
            case CubeGame.AssaultCube:
                return CubeRotation.Rz(p.Yaw + 180) * CubeRotation.Ry(-p.Pitch) * CubeRotation.Rx(-p.Roll);
            default:
            {
                // Cube 1 draws map models at their yaw rounded to 15 degrees
                int yaw = (int)p.Yaw;
                return CubeRotation.Rz(yaw + 7 - (yaw + 7) % 15 + 180);
            }
        }
    }

    private static float Clamp(CubeModelPart part, float pitch, bool sauerbraten)
    {
        if (part.PitchMin == 0 && part.PitchMax == 0) return pitch;
        if (sauerbraten && part.PitchMin > part.PitchMax) return pitch;
        return Math.Max(part.PitchMin, Math.Min(part.PitchMax, pitch)); // as the games clamp (the minimum wins when the range is upside down)
    }

    // ---------------------------------------------------------------- mesh

    private sealed class Group
    {
        public readonly List<V3dMeshVertex> Vertices = [];
        public readonly List<V3dMeshTriangle> Triangles = [];
        private readonly Dictionary<(Vector3, Vector3, Vector2), int> _map = [];

        public int Vertex(Vector3 position, Vector3 normal, Vector2 uv)
        {
            var key = (position, normal, uv);
            if (_map.TryGetValue(key, out int index)) return index;
            index = Vertices.Count;
            Vertices.Add(new V3dMeshVertex(position, normal, uv));
            _map[key] = index;
            return index;
        }
    }

    /// <summary>The <c>.v3m</c> of a variant (spinning: its <c>.vfx</c>), or null with the reason.</summary>
    private static byte[]? Build(CubeGame game, CubeSpace space, Variant v, CubeTextureSet textures, out string? problem)
    {
        problem = null;
        var model = v.Model;
        var materials = new List<string>();
        var groupOf = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var groups = new List<Group>();
        float m = space.MetresPerUnit;
        float cos = MathF.Cos(SmoothingAngle * MathF.PI / 180);

        // the positions in RF axes and metres, less the middle of the box around the drawn triangles (the mesh's origin)
        var positions = new List<Vector3[]>(model.Meshes.Count);
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        foreach (var visible in model.Meshes)
        {
            var mesh = visible.Mesh;
            var rf = new Vector3[mesh.Positions.Length];
            for (int i = 0; i < rf.Length; i++)
            {
                var w = v.Turn.Apply(Bake(game, model, v.Size, mesh.Positions[i]));
                rf[i] = space.Direction(w.X, w.Y, w.Z) * m;
            }
            for (int k = 0; k < 3 * mesh.TriangleCount; k++)
            {
                min = Vector3.Min(min, rf[mesh.Indices[k]]);
                max = Vector3.Max(max, rf[mesh.Indices[k]]);
            }
            positions.Add(rf);
        }
        // a spinning model keeps its origin on the axis it turns about (RF's vertical, through the placement)
        v.Centre = v.Spins ? new Vector3(0, (min.Y + max.Y) / 2, 0) : (min + max) / 2;
        foreach (var rf in positions)
            for (int i = 0; i < rf.Length; i++) rf[i] -= v.Centre;

        for (int at = 0; at < model.Meshes.Count; at++)
        {
            var visible = model.Meshes[at];
            var mesh = visible.Mesh;
            var rf = positions[at];
            string texture = textures.ImageInfo(visible.Image).Name;
            if (!groupOf.TryGetValue(texture, out int g))
            {
                g = materials.Count;
                groupOf[texture] = g;
                materials.Add(texture);
                groups.Add(new Group());
            }
            var group = groups[g];
            // face normals, and the faces at each position, for normals smoothed below the angle
            int count = mesh.TriangleCount;
            var faceNormals = new Vector3[count];
            var atPosition = new Dictionary<Vector3, List<int>>();
            for (int f = 0; f < count; f++)
            {
                var (a, b, c) = (rf[mesh.Indices[3 * f]], rf[mesh.Indices[3 * f + 1]], rf[mesh.Indices[3 * f + 2]]);
                faceNormals[f] = Vector3.Cross(b - a, c - a);
                foreach (var corner in new[] { a, b, c })
                {
                    if (!atPosition.TryGetValue(corner, out var list)) atPosition[corner] = list = [];
                    list.Add(f);
                }
            }
            ushort flags = visible.DoubleSided ? V3dTriangle.DoubleSided : (ushort)0;
            for (int f = 0; f < count; f++)
            {
                var own = Unit(faceNormals[f]);
                var corners = new int[3];
                for (int k = 0; k < 3; k++)
                {
                    int index = mesh.Indices[3 * f + k];
                    var sum = Vector3.Zero;
                    foreach (int other in atPosition[rf[index]])
                        if (Vector3.Dot(Unit(faceNormals[other]), own) >= cos) sum += faceNormals[other];
                    var normal = Unit(sum) is { } n && n != Vector3.Zero ? n : own == Vector3.Zero ? Vector3.UnitY : own;
                    corners[k] = group.Vertex(rf[index], normal, mesh.Uvs[index]);
                }
                group.Triangles.Add(new V3dMeshTriangle(corners[0], corners[1], corners[2], flags));
            }
        }

        // seven textures per submesh at most (the engine's limit per LOD)
        var submeshes = ImmutableArray.CreateBuilder<V3dSubmeshDescription>();
        string stem = Path.GetFileNameWithoutExtension(v.FileName);
        for (int first = 0, chunk = 0; first < materials.Count; first += MeshRules.MaxTexturesPerLod, chunk++)
        {
            int n = Math.Min(MeshRules.MaxTexturesPerLod, materials.Count - first);
            var mats = ImmutableArray.CreateBuilder<V3dMaterial>(n);
            var lodGroups = ImmutableArray.CreateBuilder<V3dMaterialGroup>();
            for (int k = 0; k < n; k++)
            {
                mats.Add(new V3dMaterial(FixedString.FromText(materials[first + k], V3dMaterial.NameSize), 0f, 0f, 0f, 0f, FixedString.FromText("", V3dMaterial.NameSize), 1u));
                var group = groups[first + k];
                if (group.Triangles.Count > 0)
                    lodGroups.Add(new V3dMaterialGroup { Material = k, Vertices = [.. group.Vertices], Triangles = [.. group.Triangles] });
            }
            string suffix = chunk == 0 ? "" : "_" + (chunk + 1).ToString(CultureInfo.InvariantCulture);
            string name = Latin1(stem);
            if (name.Length + suffix.Length > V3dSubmesh.NameSize - 1) name = name[..(V3dSubmesh.NameSize - 1 - suffix.Length)];
            submeshes.Add(new V3dSubmeshDescription
            {
                Name = FixedString.FromText(name + suffix, V3dSubmesh.NameSize),
                Lods = [new V3dLodDescription { Distance = 0f, Groups = lodGroups.ToImmutable() }],
                Materials = mats.MoveToImmutable(),
            });
        }

        V3dFile file;
        try
        {
            file = V3dBuilder.Build(new V3dMeshDescription { Kind = V3dKind.StaticMesh, Submeshes = submeshes.ToImmutable() });
        }
        catch (ArgumentException e)
        {
            problem = "its mesh could not be built: " + e.Message;
            return null;
        }
        var errors = MeshLinter.Analyze(file, new MeshLintContext { FileName = v.FileName }).Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        if (errors.Count > 0)
        {
            problem = "its mesh breaks the mesh rules: " + string.Join("; ", errors.Take(3).Select(d => $"{d.Code} {d.Message}"));
            return null;
        }
        if (!v.Spins) return V3dWriter.Write(file);
        try
        {
            return VfxWriter.Write(Spinning(file, SpinSign(space)));
        }
        catch (ArgumentException e)
        {
            problem = "its effect could not be built: " + e.Message;
            return null;
        }
    }

    /// <summary>
    /// The way the games' spin (yaw growing with time) turns about RF's up axis: +1 when a quarter turn takes RF's X axis
    /// to -Z (a positive angle about +Y for <see cref="Quaternion.CreateFromAxisAngle"/>), else -1.
    /// </summary>
    internal static float SpinSign(CubeSpace space) => space.Orientation(CubeRotation.Rz(90).Apply).Right.Z < 0 ? 1 : -1;

    /// <summary>
    /// A looping effect of <paramref name="mesh"/>: each submesh as a keyframed effect mesh turning once about the vertical
    /// axis (RF's +Y through the origin) in <see cref="SpinFrames"/> frames, a rotation key every quarter turn with no
    /// easing (an even speed), the last key a whole turn on, at the effect's end frame, where it wraps to the first.
    /// </summary>
    /// <param name="mesh">The model's mesh, in RF axes, its origin on the axis.</param>
    /// <param name="sign">The way it turns (<see cref="SpinSign"/>).</param>
    internal static VfxFile Spinning(V3dFile mesh, float sign)
    {
        var vfx = VfxFromV3d.CreateFile(mesh);
        int quarter = SpinFrames * VfxTime.TicksPerFrame / SpinKeys;
        foreach (int i in VfxEdit.FindByType<VfxMesh>(vfx).ToList())
        {
            vfx = VfxEdit.SetFrameCount(vfx, i, SpinFrames + 1);
            vfx = VfxEdit.ToKeyframes(vfx, i);
            for (int k = 0; k <= SpinKeys; k++)
                vfx = VfxEdit.SetRotationKey(vfx, i, new VfxRotationKey(k * quarter, Quaternion.CreateFromAxisAngle(Vector3.UnitY, sign * k * 2 * MathF.PI / SpinKeys), 0, 0, 0, 0, 0));
        }
        return VfxEdit.SetEndFrame(vfx, SpinFrames);
    }

    private static Vector3 Unit(Vector3 v) => v.LengthSquared() > 1e-30f ? Vector3.Normalize(v) : Vector3.Zero;

    private static string Latin1(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (char c in s) sb.Append(c is > (char)0 and <= (char)0xFF ? c : '_');
        return sb.ToString();
    }

    // ---------------------------------------------------------------- names

    /// <summary>The stem a model's <c>.v3m</c> is named after: the last parts of its name joined with '_', as many as fit <paramref name="room"/>.</summary>
    internal static string MeshStem(string name, int room)
    {
        var parts = name.Replace('\\', '/').Split('/').Select(Clean).Where(p => p.Length > 0 && p != "." && p != "..").ToList();
        if (parts.Count == 0) return "mapmodel";
        string stem = parts[^1].Length > room ? parts[^1][..room] : parts[^1];
        for (int i = parts.Count - 2; i >= 0 && parts[i].Length + 1 + stem.Length <= room; i--) stem = parts[i] + "_" + stem;
        return stem;
    }

    /// <summary>The stem a skin is named after: its file name, with its folder's name before generic names (<c>skin</c>, <c>diffuse</c>...).</summary>
    internal static string SkinStem(string image)
    {
        string stem = Clean(Path.GetFileNameWithoutExtension(image));
        if (stem.ToLowerInvariant() is "skin" or "diffuse" or "texture" or "tex" or "base" or "color" or "colour" or "notexture" or "tris")
        {
            string folder = Path.GetFileName(Path.GetDirectoryName(image.Replace('/', Path.DirectorySeparatorChar)) ?? "");
            if (Clean(folder) is { Length: > 0 } f) stem = f + "_" + stem;
        }
        return stem;
    }

    private static string Clean(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (char c in s) sb.Append(char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.' ? c : '_');
        return sb.ToString();
    }

    // ---------------------------------------------------------------- report

    /// <summary>The report's lines on the models; <paramref name="placed"/> holds, for each placement placed, whether it spins (a teleporter's model).</summary>
    private static void Report(CubeGame game, IEnumerable<Model> models, IEnumerable<Variant> variants, IReadOnlyList<bool> placed, SortedDictionary<string, int> inSolid,
        SortedDictionary<(bool Spins, string Reason), SortedDictionary<string, int>> notConverted, CubeTextureSet textures, LvlReportBuilder r)
    {
        var all = variants.Where(v => v.Problem is null).ToList();
        var done = all.Where(v => !v.Spins).ToList();
        var spun = all.Where(v => v.Spins).ToList();
        var good = all.Select(v => v.Model).Distinct().ToList();
        int still = placed.Count(s => !s), spinning = placed.Count(s => s);
        if (still > 0)
        {
            var names = done.Select(v => v.FileName).Order(StringComparer.OrdinalIgnoreCase).ToList();
            r.Info(LvlConvertCodes.CubeObjects, $"Map models: {LvlReportBuilder.Count(still, "placement")} became Alpine static meshes of {LvlReportBuilder.Count(done.Select(v => v.Model).Distinct().Count(), "model")}, written beside the group file as {LvlReportBuilder.Count(names.Count, "mesh", "meshes")} ({List(names)}). They are placed and turned as the game draws them; they do not animate or break.", LvlIssueKind.Approximated);
            r.Info(LvlConvertCodes.CubeObjects, "Each mesh's origin is the middle of its bounding box, and its objects are moved to match: the game draws an object only in the room its origin is in, and maps often place a model with its origin on or under a floor.");
        }
        if (spinning > 0)
        {
            var names = spun.Select(v => v.FileName).Order(StringComparer.OrdinalIgnoreCase).ToList();
            r.Info(LvlConvertCodes.CubeObjects, $"Teleporter models: {LvlReportBuilder.Count(spinning, "teleport")} {(spinning == 1 ? "shows its" : "show their")} model as an Alpine mesh object playing {LvlReportBuilder.Count(names.Count, "looping effect")} written beside the group file ({List(names)}): "
                + $"the mesh turns about the vertical axis at {F(CubeLevelConversion.TeleportSpinDegreesPerSecond)} degrees a second as the game turns it (one turn in {F(SpinFrames / (double)VfxTime.FramesPerSecond)} s), {F(CubeLevelConversion.TeleportModelLift)} unit above the teleport; the game's slight bob is left out. "
                + "Each effect's origin is on that axis at the middle of the model's height; the meshes do not collide.", LvlIssueKind.Approximated);
        }
        if (still + spinning > 0)
        {
            int buried = inSolid.Values.Sum();
            if (buried > 0)
                r.Warning(LvlConvertCodes.CubeObjects, $"{LvlReportBuilder.Count(buried, "map model placement has its", "map model placements have their")} origin (the middle of the mesh) inside solid geometry, so the game finds no room for {(buried == 1 ? "it" : "them")} and does not draw {(buried == 1 ? "it" : "them")} (RED does); move {(buried == 1 ? "it" : "them")} in RED: {string.Join(", ", inSolid.Select(n => $"{n.Key} ({n.Value})"))}.", LvlIssueKind.Approximated);
            var sized = done.Where(v => v.Size != 1).ToList();
            if (sized.Count > 0)
                r.Info(LvlConvertCodes.CubeObjects, $"{LvlReportBuilder.Count(sized.Count, "mesh is", "meshes are")} a model at another size (the size is built into the mesh, its name ends in _s and the size in percent).");
            var animated = good.Where(m => m.File!.Frames > 1).ToList();
            if (animated.Count > 0)
                r.Info(LvlConvertCodes.CubeObjects, $"{LvlReportBuilder.Count(animated.Count, "model is", "models are")} animated in the game and {(animated.Count == 1 ? "shows" : "show")} one still frame (its map model animation's first frame, else frame 0): {List(animated.Select(m => m.Name))}.", LvlIssueKind.Approximated);
            var parts = good.Where(m => m.Config!.Parts.Count > 1).ToList();
            if (parts.Count > 0)
                r.Info(LvlConvertCodes.CubeObjects, $"{LvlReportBuilder.Count(parts.Count, "model has", "models have")} more parts linked to the first; only the first part is converted: {List(parts.Select(m => m.Name))}.", LvlIssueKind.Dropped);
            int hidden = good.Sum(m => m.Hidden);
            if (hidden > 0)
                r.Info(LvlConvertCodes.CubeObjects, $"{LvlReportBuilder.Count(hidden, "mesh", "meshes")} the game does not draw (collision only) {(hidden == 1 ? "is" : "are")} left out of the models.", LvlIssueKind.Dropped);
            var twoSided = good.Where(m => m.Meshes.Any(x => x.DoubleSided)).ToList();
            if (twoSided.Count > 0)
                r.Info(LvlConvertCodes.CubeObjects, $"{LvlReportBuilder.Count(twoSided.Count, "model draws", "models draw")} faces from both sides, as in the game (double-sided triangles): {List(twoSided.Select(m => m.Name))}.");
            var skins = good.SelectMany(m => m.Meshes.Select(x => x.Image)).Distinct(StringComparer.Ordinal).ToList();
            var missing = skins.Where(s => !textures.ImageInfo(s).Found).Order(StringComparer.Ordinal).ToList();
            var unreadable = skins.Where(s => textures.ImageInfo(s).Unreadable).Order(StringComparer.Ordinal).ToList();
            r.Info(LvlConvertCodes.CubeObjects, $"The models use {LvlReportBuilder.Count(skins.Count, "skin")}, named and copied as the map's textures are.");
            if (missing.Count > 0)
                r.Warning(LvlConvertCodes.CubeObjects, $"{LvlReportBuilder.Count(missing.Count, "skin image is", "skin images are")} missing from the install ({List(missing)}); the meshes name them as .tga.", LvlIssueKind.Approximated);
            if (unreadable.Count > 0)
                r.Warning(LvlConvertCodes.CubeObjects, $"{LvlReportBuilder.Count(unreadable.Count, "skin image", "skin images")} could not be read ({List(unreadable)}); not copied.", LvlIssueKind.Dropped);
            foreach (string s in missing.Concat(unreadable)) r.Missing(s);
            if (still > 0 && game is CubeGame.Cube1 or CubeGame.AssaultCube)
                r.Info(LvlConvertCodes.CubeObjects, "Map models collide in Alpine where their slot gives them a collision box in the game (as whole meshes, not boxes).", LvlIssueKind.Approximated);
        }
        foreach (var ((spins, reason), names) in notConverted)
        {
            int count = names.Values.Sum();
            r.Warning(LvlConvertCodes.CubeObjects, spins
                ? $"{LvlReportBuilder.Count(count, "teleporter model is", "teleporter models are")} not placed (the teleport's trigger and event are) because {reason}: {string.Join(", ", names.Select(n => $"{n.Key} ({n.Value})"))}."
                : $"{LvlReportBuilder.Count(count, "map model placement is", "map model placements are")} not converted because {reason}: {string.Join(", ", names.Select(n => $"{n.Key} ({n.Value})"))}.", LvlIssueKind.Dropped);
        }
    }

    private static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private static string List(IEnumerable<string> items)
    {
        var list = items.ToList();
        return string.Join(", ", list.Take(Listed)) + (list.Count > Listed ? $" and {(list.Count - Listed).ToString("N0", CultureInfo.InvariantCulture)} more" : "");
    }
}
