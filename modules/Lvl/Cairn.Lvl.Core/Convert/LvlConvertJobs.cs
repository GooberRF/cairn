using System.Globalization;
using Cairn.Assets;
using Cairn.Formats;
using Cairn.Formats.Gltf;
using Cairn.Formats.Obj;
using Cairn.Formats.XForge;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;
using Cairn.Rfa.Formats.Legacy;
using Cairn.Rfa.Formats.V3d;
using Cairn.Workspace;

namespace Cairn.Lvl.Conversion;

/// <summary>A file to convert, and where what belongs to it is found.</summary>
/// <param name="Name">Its file name; the extension says what it is.</param>
/// <param name="Read">Its content. Called once at most.</param>
public sealed record LvlConvertSource(string Name, Func<byte[]> Read)
{
    /// <summary>Its path on disk: a glTF's buffers, an OBJ's materials, a Red Faction II level's packs and a Cube engine map's configs are looked for from there. Null for an entry of a packfile.</summary>
    public string? FilePath { get; init; }

    /// <summary>The other entries of its packfile, or null for a file on disk.</summary>
    public MeshSiblings? Siblings { get; init; }

    /// <summary>Where a level's textures and files are looked for after <see cref="Siblings"/>: its folder (or its packfile's), the search folders and the game.</summary>
    public AssetResolver? Under { get; init; }

    /// <summary>The Red Faction II install a level belongs to (<see cref="LvlTextureSources.Rf2InstallOf"/>), or null.</summary>
    public string? Rf2Install { get; init; }

    /// <summary>A Cube engine map's install: its folders, searched in order as one; null finds it from <see cref="FilePath"/>, empty uses none.</summary>
    public IReadOnlyList<string>? CubeInstall { get; init; }

    /// <summary>The level or group file when it is read already (a tab's); <see cref="Read"/> is then not called.</summary>
    public LvlSource? Level { get; init; }

    /// <summary>The resolver of <see cref="Level"/>'s textures when it is made already; null makes it from the other properties.</summary>
    public AssetResolver? Textures { get; init; }
}

/// <summary>
/// Every conversion the levels module offers, as one job: what a file converts to (<see cref="Targets"/>), what the main
/// output is called (<see cref="MainName"/>) and the conversion itself (<see cref="Convert"/>), which gives the output's
/// files and its report. The Convert window and the command-line program both run it.
/// </summary>
public static class LvlConvertJobs
{
    /// <summary>The largest mesh, glTF or OBJ file read for a conversion.</summary>
    public const long MaxMeshSourceBytes = 512L << 20;

    /// <summary>The largest Cube engine map read (the largest sample is about 20 MB as stored).</summary>
    public const long MaxCubeMapBytes = 256L << 20;

    private static readonly Lazy<bool> RfgWriterThere = new(() =>
    {
        // The group-file writer fills a hook in the converters; without it the target reports itself unavailable.
        try
        {
            var probe = LvlConverter.Convert(LvlConvertInput.FromGroupFile(new RfGroupFile { Name = "probe.rfg" }), new LvlConvertOptions { Target = LvlConvertTarget.Rfg });
            return !probe.Report.WithCode(LvlConvertCodes.TargetUnavailable).Any();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { return false; }
    });

    /// <summary>True when this version writes group files (.rfg), so a level can be converted to one.</summary>
    public static bool RfgAvailable => RfgWriterThere.Value;

    // ── what a file is, by its name ───────────────────────────────────────────────────────────────────────────

    /// <summary>True when <paramref name="name"/> is a mesh, glTF or OBJ file, which converts to a group file.</summary>
    public static bool IsMeshSource(string name) => Path.GetExtension(name).ToLowerInvariant() is ".v3m" or ".v3c" or ".obj" or ".gltf" or ".glb";

    /// <summary>True when <paramref name="name"/> is a glTF file (the only mesh source with objects to carry).</summary>
    public static bool IsGltfName(string name) => Path.GetExtension(name).ToLowerInvariant() is ".gltf" or ".glb";

    /// <summary>True when <paramref name="name"/> is a Cube engine map (Sauerbraten and Tesseract <c>.ogz</c>, Cube and AssaultCube <c>.cgz</c>).</summary>
    public static bool IsCubeMap(string name) => OgzReader.HasExtension(name) || CgzReader.HasExtension(name);

    /// <summary>True when a level converts to a group file: a level is; a group file is one already.</summary>
    public static bool MakesGroupFile(string levelName) => (LvlSource.IsLevelName(levelName) || LvlSource.IsXffName(levelName)) && RfgAvailable;

    /// <summary>The game a Cube engine map is for (read in full: Sauerbraten and Tesseract maps name their game after the variables).</summary>
    /// <exception cref="AssetFormatException">The map cannot be read.</exception>
    public static CubeGame CubeGameOf(byte[] bytes, string name) =>
        OgzReader.HasExtension(name) ? OgzReader.Read(bytes, name).Game : CgzReader.Read(bytes, name).Game;

    // ── targets ───────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// What a file converts to, by its name: glTF, OBJ and static mesh for levels and group files, a group file for levels,
    /// meshes (.v3m, .v3c), glTF and OBJ files and Cube engine maps; empty for any other. An <c>.xff</c> is taken as a level,
    /// which its content decides (<see cref="LvlSource.IsXffLevel"/>).
    /// </summary>
    public static IReadOnlyList<ConversionTargetInfo> Targets(string sourceName)
    {
        ArgumentNullException.ThrowIfNull(sourceName);
        if (IsCubeMap(sourceName)) return RfgAvailable ? [CubeMapToGroupFile] : [];
        if (IsMeshSource(sourceName)) return RfgAvailable ? [MeshToGroupFile(sourceName)] : [];
        if (!LvlSource.Handles(sourceName)) return [];
        return MakesGroupFile(sourceName) ? [.. LevelToModel, LevelToGroupFile] : LevelToModel;
    }

    private static readonly ImmutableArray<ConversionTargetInfo> LevelToModel =
    [
        new(".gltf", "glTF (.gltf + .bin)", "glTF 2.0 with the textures as PNG beside it; brushes, flags, groups and objects are kept in its extras", false),
        new(".glb", "glTF binary (.glb)", "glTF 2.0 in one file, textures inside; brushes, flags, groups and objects are kept in its extras", false),
        new(".obj", "Wavefront OBJ (.obj + .mtl)", "Geometry and textures for other 3D tools (objects and most flags are dropped)", true),
        new(".v3m", "Static mesh (.v3m)", "A Red Faction static mesh of the level's geometry (objects and flags are dropped)", true),
    ];

    private static readonly ConversionTargetInfo LevelToGroupFile =
        new(".rfg", "Group file (.rfg)", "The level's brushes and objects as an editor group file (the compiled geometry and the level's settings are dropped)", true);

    private static readonly ConversionTargetInfo CubeMapToGroupFile =
        new(".rfg", "Group file (.rfg)", "The map as air, solid and detail brushes with its lights, items and spawn points, as an editor group file for Alpine Faction's level editor", true);

    private static ConversionTargetInfo MeshToGroupFile(string sourceName) => new(".rfg", "Group file (.rfg)",
        Path.GetExtension(sourceName).ToLowerInvariant() switch
        {
            ".obj" => "An editor group file for Alpine Faction's level editor: one brush per object or group (Cairn's comment lines restore its brush and face flags)",
            ".gltf" or ".glb" => "An editor group file for Alpine Faction's level editor: one brush per mesh node (Cairn's extras restore brushes, groups and objects)",
            _ => "An editor group file for Alpine Faction's level editor: one brush per submesh, from the chosen level of detail",
        }, true);

    // ── output names ──────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>The main output's name: the source's with the target's extension.</summary>
    public static string MainName(string sourceName, LvlConvertTarget target) => Path.GetFileNameWithoutExtension(sourceName) + LvlConvertOptions.ExtensionOf(target);

    /// <summary>The first of <c>name</c>, <c>name (2)</c>, <c>name (3)</c> ... that <paramref name="folder"/> does not have and <paramref name="used"/> does not hold.</summary>
    public static string FreeName(string folder, string name, IReadOnlySet<string> used)
    {
        ArgumentNullException.ThrowIfNull(used);
        return FreeName(name, candidate => Exists(Path.Combine(folder, candidate)) || used.Contains(candidate));
    }

    /// <summary>The first of <c>name</c>, <c>name (2)</c>, <c>name (3)</c> ... that is not <paramref name="taken"/>.</summary>
    public static string FreeName(string name, Func<string, bool> taken)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(taken);
        string stem = Path.GetFileNameWithoutExtension(name), ext = Path.GetExtension(name);
        string candidate = name;
        for (int n = 2; taken(candidate); n++) candidate = $"{stem} ({n.ToString(CultureInfo.InvariantCulture)}){ext}";
        return candidate;
    }

    /// <summary>The same for an entry of a packfile that holds <paramref name="existing"/>: <c>name_2</c>, <c>name_3</c> ...</summary>
    public static string FreeEntryName(IReadOnlySet<string> existing, string name, IReadOnlySet<string> used)
    {
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(used);
        // packfile names have no spaces in stock data; keep them short and plain
        string stem = Path.GetFileNameWithoutExtension(name), ext = Path.GetExtension(name);
        string candidate = name;
        for (int n = 2; existing.Contains(candidate) || used.Contains(candidate); n++) candidate = $"{stem}_{n.ToString(CultureInfo.InvariantCulture)}{ext}";
        return candidate;
    }

    /// <summary>True when there is a file at <paramref name="path"/>; false for a path that cannot be one.</summary>
    public static bool Exists(string path)
    {
        try { return File.Exists(path); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return false; }
    }

    // ── the conversion ────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Converts <paramref name="source"/> to <see cref="LvlConvertOptions.Target"/> (a mesh, glTF, OBJ file or Cube engine map
    /// always to a group file) in memory. Any thread; it reads files, and writes none.
    /// </summary>
    /// <param name="source">The file.</param>
    /// <param name="options">What a level, group file or Cube engine map becomes.</param>
    /// <param name="import">What a mesh, glTF or OBJ file becomes; null for the defaults.</param>
    /// <param name="mainName">The main output's name when it is not <see cref="MainName"/>.</param>
    /// <param name="ct">Stops the conversion.</param>
    /// <exception cref="AssetFormatException">The file cannot be read.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static LvlConversion Convert(LvlConvertSource source, LvlConvertOptions options, RfgImportOptions? import = null, string? mainName = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(options);
        string name = source.Name;
        if (IsCubeMap(name)) return CubeMapToRfg(source.Read(), source.FilePath ?? name, options, source.CubeInstall, ct);
        if (IsMeshSource(name)) return MeshToRfg(source.Read(), name, source.FilePath, source.Siblings is { } files ? files.Read : null, import ?? new RfgImportOptions(), ct);

        // the files beside a packfile entry are the packfile's
        string? filePath = source.Siblings is null ? source.FilePath : null;
        var level = source.Level ?? LvlSource.Read(source.Read(), name, LvlSource.IsXffName(name)
            ? new XffLevelReadOptions { Scale = XffSpace.IsValidScale(options.Xff.Scale) ? options.Xff.Scale : XffSpace.RfScale, ReadFile = LvlTextureSources.FilesBeside(source.Siblings, source.Under) }
            : null);
        var o = options with { TextureResolver = source.Textures ?? LvlTextureSources.ForConversion(level, filePath, source.Siblings, source.Under, source.Rf2Install) };
        if (level.Level?.IsRf2 == true) o = o with { Rf2 = LvlTextureSources.Complete(o.Rf2, name, filePath, source.Siblings, source.Rf2Install) };
        return LvlConverter.Convert(level.Input, o, mainName ?? MainName(name, options.Target), ct);
    }

    /// <summary>
    /// Converts a Cube engine map to a group file with the Cube engine options (the objects carried are its own). Any
    /// thread; cancelling <paramref name="ct"/> stops it with <see cref="OperationCanceledException"/>.
    /// </summary>
    public static LvlConversion CubeMapToRfg(byte[] bytes, string mapPath, LvlConvertOptions options, IReadOnlyList<string>? install, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        var o = options with { Target = LvlConvertTarget.Rfg, Objects = options.Cube.Objects, TextureResolver = null };
        return OgzReader.HasExtension(mapPath)
            ? CubeLevelConversion.ConvertOgz(bytes, mapPath, o, install, ct)
            // a .cgz grid has no detail level: one remembered from an .ogz conversion is not passed on
            : CubeLevelConversion.ConvertCgz(bytes, mapPath, o with { Cube = o.Cube with { DetailLevel = new CubeConvertOptions().DetailLevel } }, install, ct);
    }

    /// <summary>
    /// Reads a mesh (.v3m, .v3c), glTF (.gltf, .glb) or OBJ file and converts it to a group file. A .gltf's buffers and
    /// images and an OBJ's .mtl come from beside <paramref name="filePath"/>, else through <paramref name="sibling"/>
    /// (the rest of a packfile). Any thread.
    /// </summary>
    /// <exception cref="AssetFormatException">The file cannot be read.</exception>
    public static LvlConversion MeshToRfg(byte[] bytes, string name, string? filePath, Func<string, byte[]?>? sibling, RfgImportOptions options, CancellationToken ct = default)
    {
        string? folder = filePath is null ? null : Path.GetDirectoryName(Path.GetFullPath(filePath));
        byte[]? Beside(string relative)
        {
            if (folder is not null)
            {
                // what a file names stays inside its folder
                string target;
                try { target = Path.GetFullPath(Path.Combine(folder, relative)); }
                catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return null; }
                string prefix = Path.EndsInDirectorySeparator(folder) ? folder : folder + Path.DirectorySeparatorChar;
                if (target.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && File.Exists(target)) return AtomicFile.ReadAllBytes(target, MaxMeshSourceBytes);
                return null;
            }
            if (sibling is null) return null;
            // packfiles have no folders: a path inside one is looked up by its file name
            return sibling(relative) ?? sibling(Path.GetFileName(relative));
        }
        switch (Path.GetExtension(name).ToLowerInvariant())
        {
            case ".v3m":
            case ".v3c":
                return LvlConverter.MeshToRfg(V3dReader.Read(bytes, name), name, options, ct);
            case ".gltf":
            case ".glb":
                return LvlConverter.GltfToRfg(GltfReader.Read(bytes, name, Beside), name, options, ct);
            case ".obj":
            {
                var obj = ObjReader.Read(bytes, name);
                var (materials, missing) = folder is not null ? ObjReader.ReadMaterialLibraries(obj, folder, MaxMeshSourceBytes) : ObjReader.ReadMaterialLibraries(obj, Beside);
                return LvlConverter.ObjToRfg(obj, materials, name, options, ct, missing);
            }
            default:
                throw new AssetFormatException($"'{name}' is not a glTF, OBJ or mesh file.");
        }
    }
}
