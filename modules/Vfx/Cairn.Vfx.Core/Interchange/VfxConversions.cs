using Cairn.Formats;
using Cairn.Rfa.Linting;
using Cairn.Vfx.Linting;
using Cairn.Vfx.Rfe;

namespace Cairn.Vfx.Interchange;

/// <summary>What effects convert to, and the reports of the conversions: for the window's Convert to menu and for the command-line program.</summary>
public static class VfxConversions
{
    /// <summary>What a Red Faction II effect (.rfe) converts to.</summary>
    public static ConversionTargetInfo RfeTarget { get; } = new(".vfx", "Red Faction effect (.vfx)",
        "Convert to a Red Faction effect (version 0x40006): meshes and materials exactly, particles as closely as Red Faction allows, with a report of what was approximated; the window asks where to write it", true);

    /// <summary>What File › Import makes of a glTF or a mesh.</summary>
    public static ConversionTargetInfo ModelTarget { get; } = new(".vfx", "Red Faction effect (.vfx)", "Build an effect from the model's meshes", true);

    /// <summary>The conversions of an effect, by its name.</summary>
    public static IReadOnlyList<ConversionTargetInfo> TargetsFor(string sourceName)
    {
        ArgumentNullException.ThrowIfNull(sourceName);
        if (sourceName.EndsWith(".vfx", StringComparison.OrdinalIgnoreCase))
        {
            return
            [
                new(".gltf", "glTF (.gltf + .bin)", "Export the effect as glTF in REDUX's layout (Cairn reads it back losslessly)", false),
                new(".glb", "glTF binary (.glb)", "Export the effect as one .glb file (Cairn reads it back losslessly)", false),
            ];
        }
        return RfeReader.HasExtension(sourceName) ? [RfeTarget] : [];
    }

    /// <summary>The report of a Red Faction II effect's conversion as problems (information).</summary>
    /// <param name="conversion">The conversion.</param>
    /// <param name="source">The effect's file name.</param>
    public static IReadOnlyList<VfxDiagnostic> Diagnostics(RfeConversion conversion, string source)
    {
        ArgumentNullException.ThrowIfNull(conversion);
        return [.. conversion.Notes.Select(n => new VfxDiagnostic(n.Kind switch { RfeNoteKind.Approximated => "RFE002", RfeNoteKind.Dropped => "RFE003", _ => "RFE001" },
            DiagnosticSeverity.Info, n.ToString(),
            $"From the conversion of the Red Faction II effect {source}. Check approximated and dropped behaviour in the game.", VfxLocation.Document))];
    }
}
