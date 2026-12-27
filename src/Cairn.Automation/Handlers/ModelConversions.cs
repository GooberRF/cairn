#if CAIRN_MODULE_RFA || CAIRN_MODULE_VFX || CAIRN_MODULE_LVL
using Cairn.Formats;

namespace Cairn.Automation.Handlers;

/// <summary>
/// What one module makes of a mesh or a model file (.v3m, .v3c, .v3d, .vcm, .rfm, .rfc, .xff, .gltf, .glb, .obj). Several
/// modules convert these files, so the handler that claims one asks each of them: see <see cref="ModelConversions"/>.
/// </summary>
internal interface IModelConversions
{
    /// <summary>What it makes of the file; none when the file is not for it.</summary>
    IReadOnlyList<ConversionSpec> Conversions(FileInput file);

    /// <inheritdoc cref="IFormatHandler.Convert"/>
    ConversionPlan Convert(FileInput file, string target, JsonObject? options, Session session);
}

/// <summary>The conversions of meshes and model files, from every module of the build that has some.</summary>
internal static class ModelConversions
{
    // in the order the window's Convert to menu lists them; two modules never make the same target of one file
    private static readonly IReadOnlyList<IModelConversions> All =
    [
#if CAIRN_MODULE_RFA
        new MeshConversions(),
#endif
#if CAIRN_MODULE_VFX
        new EffectFromModel(),
#endif
#if CAIRN_MODULE_LVL
        new GroupFromModel(),
#endif
    ];

    /// <summary>Everything the file converts to.</summary>
    public static IReadOnlyList<ConversionSpec> For(FileInput file) => [.. All.SelectMany(m => m.Conversions(file))];

    /// <summary>Converts with the module that offers <paramref name="target"/>.</summary>
    public static ConversionPlan Convert(FileInput file, string target, JsonObject? options, Session session) =>
        (All.FirstOrDefault(m => m.Conversions(file).Any(c => c.Target == target)) ?? throw AutomationException.Failed($"'{file.Name}' has no conversion to '{target}'."))
            .Convert(file, target, options, session);

    /// <summary>Runs a conversion; what Core refuses as a wrong argument (a mesh that does not hold together) is the file's fault.</summary>
    internal static ConversionPlan Refusals(FileInput file, Func<ConversionPlan> convert)
    {
        try { return convert(); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or OverflowException)
        {
            throw AutomationException.Failed($"'{file.Name}' could not be converted: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// The files a model names (a .gltf's .bin and images, an .obj's .mtl): beside a loose file and never outside its
    /// folder, or for an entry the other entries of its packfile. Null when there is no such file.
    /// </summary>
    public static Func<string, byte[]?> Companions(FileInput file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (file.DiskPath is not { } path) return name => file.Container?.Find(Path.GetFileName(name))?.ToInput().ReadAll();
        string folder = Path.GetDirectoryName(path)!;
        string inside = Path.EndsInDirectorySeparator(folder) ? folder : folder + Path.DirectorySeparatorChar;
        return name =>
        {
            string full;
            try { full = Path.GetFullPath(Path.Combine(folder, name)); }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return null; }
            if (!full.StartsWith(inside, StringComparison.OrdinalIgnoreCase))
                throw new AssetFormatException($"'{file.Name}' refers to a file outside its folder ('{name}'), which is not allowed.");
            return File.Exists(full) ? FileInput.FromDisk(full).ReadAll() : null;
        };
    }
}
#endif
