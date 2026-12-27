using Cairn.Formats;
using Cairn.Formats.XForge;
using Cairn.Rfa.Formats.Legacy;

namespace Cairn.Rfa.Interchange;

/// <summary>
/// What clips, meshes, glTF and OBJ files convert to, and what the files made are called: for the window's Convert to menu
/// and dialogs and for the command-line program.
/// </summary>
public static class RfaConversions
{
    /// <summary>True for a .gltf or .glb name.</summary>
    public static bool IsGltf(string name) => HasExtension(name, ".gltf") || HasExtension(name, ".glb");

    /// <summary>True for a .obj name.</summary>
    public static bool IsObj(string name) => HasExtension(name, ".obj");

    /// <summary>True for a .v3m or .v3c name.</summary>
    public static bool IsMesh(string name) => HasExtension(name, ".v3m") || HasExtension(name, ".v3c");

    /// <summary>True for a .rfa name.</summary>
    public static bool IsClip(string name) => HasExtension(name, ".rfa");

    /// <summary>The conversions of a file, by its name alone (none for an .xff, whose content decides).</summary>
    public static IReadOnlyList<ConversionTargetInfo> TargetsFor(string sourceName)
    {
        ArgumentNullException.ThrowIfNull(sourceName);
        if (IsObj(sourceName))
        {
            const string preflight = "with the import's pre-flight report first";
            return
            [
                new(".v3m", "Static mesh (.v3m)", $"Build a static mesh from the OBJ's objects ({preflight}), then choose where to save it", false),
                new(".v3c", "Character mesh (.v3c)", $"Build a character mesh on the skeleton of an open character ({preflight}); OBJ has no bones or weights", false),
                new(".gltf", "glTF (.gltf + .bin)", $"Build the mesh from the OBJ ({preflight}), then export it as glTF with its textures as PNG files", false),
                new(".glb", "glTF binary (.glb)", $"Build the mesh from the OBJ ({preflight}), then export it as one .glb file", false),
            ];
        }
        if (IsGltf(sourceName))
            return [new(".obj", "Wavefront OBJ (.obj + .mtl)", "Build the glTF's mesh (the glTF mesh import with its pre-flight report), then write it as OBJ with a .mtl and PNG textures; a skeleton, weights and animations are not kept", true)];
        // an N-Gage scene's targets depend on what it holds (a model, a character or a level): see the overload with the bytes
        if (LegacyMeshSupport.IsXffName(sourceName)) return [];
        bool legacy = LegacyMeshSupport.IsLegacyName(sourceName), clip = IsClip(sourceName);
        if (!legacy && !clip && !IsMesh(sourceName)) return [];
        string what = clip ? "the clip on its preview mesh" : "the mesh";
        var targets = new List<ConversionTargetInfo>();
        if (legacy)
        {
            // by its name: the content decides in the end
            string ext = HasExtension(sourceName, ".vcm") || HasExtension(sourceName, ".rfc") ? ".v3c" : ".v3m";
            targets.Add(LegacyTarget(ext));
        }
        // Converting a legacy mesh approximates it, so its glTF is lossy too; an RFA clip or mesh round-trips.
        targets.Add(new(".gltf", "glTF (.gltf + .bin)", $"Export {what} as glTF with its textures as PNG or TGA files (the export window)", legacy));
        targets.Add(new(".glb", "glTF binary (.glb)", $"Export {what} as one .glb file with the textures inside (the export window)", legacy));
        // One LOD in its static pose: other LODs, a skeleton and weights stay behind (Cairn's metadata lines keep the rest).
        if (IsMesh(sourceName))
            targets.Add(new(".obj", "Wavefront OBJ (.obj + .mtl)", "Export one LOD of the mesh in its static pose as OBJ with a .mtl and PNG textures (the export window); Cairn's metadata lines keep render flags, LODs and prop points for importing back", true));
        return targets;
    }

    /// <summary>
    /// The conversions of a file with these first bytes (all of them for an .xff). A Red Faction II clip (version 9) also
    /// converts to a Red Faction clip; its glTF is lossy, as the clip's interpolation is inferred.
    /// </summary>
    public static IReadOnlyList<ConversionTargetInfo> TargetsFor(string sourceName, ReadOnlySpan<byte> head)
    {
        if (LegacyMeshSupport.IsXffName(sourceName)) return XffTargets(sourceName, head);
        var targets = TargetsFor(sourceName);
        if (!IsClip(sourceName) || !Rf2AnimationConverter.IsRedFactionII(head)) return targets;
        return
        [
            new(".rfa", "Red Faction clip (.rfa)", "Convert to the version 8 clip Red Faction plays, keeping every key, with a report of what was approximated; the window asks where to write it", true),
            .. targets.Select(t => t.Extension is ".gltf" or ".glb" ? t with { Lossy = true } : t),
        ];
    }

    /// <summary>A read-only mesh as the format the game loads.</summary>
    /// <param name="extension">.v3m or .v3c.</param>
    public static ConversionTargetInfo LegacyTarget(string extension) => new(extension, extension == ".v3c" ? "Character mesh (.v3c)" : "Static mesh (.v3m)",
        "Convert to the PC format the game loads, with a report of what was approximated: into its packfile, next to it or into a folder", true);

    /// <summary>What File › Import makes of a glTF: a mesh of either kind, or clips.</summary>
    public static IReadOnlyList<ConversionTargetInfo> GltfImports { get; } =
    [
        new(".v3m", "Static mesh (.v3m)", "Build a static mesh from the glTF's meshes, with a pre-flight report", false),
        new(".v3c", "Character mesh (.v3c)", "Build a character mesh from the glTF's skinned meshes and skeleton, with a pre-flight report", false),
        new(".rfa", "Red Faction clips (.rfa)", "Convert the glTF's animations to clips for a character mesh, one file each", false),
    ];

    /// <summary>
    /// An N-Gage scene's targets: a model to .v3m, a character to .v3c with its clip, both to glTF and OBJ; none for a level
    /// (the Levels module's) or for bytes that are not a scene.
    /// </summary>
    private static IReadOnlyList<ConversionTargetInfo> XffTargets(string sourceName, ReadOnlySpan<byte> data)
    {
        var kind = XffClassifier.TryClassify(data, sourceName);
        if (kind is not (XffKind.Model or XffKind.Character)) return [];
        string clip = XffMeshConverter.ClipName(sourceName);
        return
        [
            kind == XffKind.Character
                ? new(".v3c", "Character mesh (.v3c) and clip (.rfa)", $"Convert to the character mesh and its animation as one looping clip ({clip}) the PC game loads, with its textures and a report of what was approximated: into its packfile, next to it or into a folder", true)
                : new(".v3m", "Static mesh (.v3m)", "Convert to the static mesh the PC game loads, with its textures and a report of what was approximated: into its packfile, next to it or into a folder", true),
            new(".gltf", "glTF (.gltf + .bin)", "Export the converted mesh as glTF with its textures as PNG or TGA files (the export window)", true),
            new(".glb", "glTF binary (.glb)", "Export the converted mesh as one .glb file with the textures inside (the export window)", true),
            new(".obj", "Wavefront OBJ (.obj + .mtl)", "Export the converted mesh in its bind pose as OBJ with a .mtl and PNG textures (the export window)", true),
        ];
    }

    /// <summary>The stem of a file made from <paramref name="sourceName"/> by an export.</summary>
    public static string ExportStem(string sourceName) => SafeFileName(Path.GetFileNameWithoutExtension(sourceName), "export");

    /// <summary>The stem of a glTF or OBJ made of the other.</summary>
    public static string ConvertedStem(string sourceName) => SafeFileName(Path.GetFileNameWithoutExtension(sourceName), "converted");

    /// <summary>The stem of a mesh imported from <paramref name="sourceName"/>.</summary>
    public static string ImportStem(string sourceName) => SafeFileName(Path.GetFileNameWithoutExtension(sourceName));

    /// <summary>A name usable as a file name (invalid characters become '_').</summary>
    public static string SafeFileName(string? name, string fallback = "imported")
    {
        if (string.IsNullOrWhiteSpace(name)) return fallback;
        var invalid = Path.GetInvalidFileNameChars();
        var chars = name.Trim().Select(c => invalid.Contains(c) ? '_' : c).ToArray();
        string result = new string(chars).Trim('.', ' ');
        return result.Length == 0 ? fallback : result;
    }

    private static bool HasExtension(string name, string extension) => name.EndsWith(extension, StringComparison.OrdinalIgnoreCase);
}
