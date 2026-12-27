using Cairn.Rfa.Formats.Legacy;

namespace Cairn.Rfa.Ui.ViewModels;

/// <summary>The meshes Cairn only reads and converts: .v3d and .vcm (exporter), .rfm and .rfc (PlayStation 2).</summary>
public sealed partial class RfaWorkspace
{
    private LegacyMeshTools? _legacyTools;

    /// <summary>Converting exporter and PS2 meshes to .v3m/.v3c.</summary>
    public LegacyMeshTools Legacy => _legacyTools ??= new LegacyMeshTools(this);

    /// <summary>True when the bytes (or, for unreadable bytes, the name) are an exporter or PS2 mesh.</summary>
    internal static bool IsLegacyMesh(byte[] bytes, string name) =>
        LegacyMeshSupport.IsLegacyMesh(bytes, name);

    /// <summary>
    /// A read-only tab for a legacy mesh, showing the mesh converting it makes. A file that cannot be read (Red
    /// Faction II's meshes, damaged files) still opens, empty, with the reason in Problems and on the banner.
    /// </summary>
    private MeshDocumentViewModel CreateLegacyDocument(byte[] bytes, string name, string? path, AssetLocation? origin)
    {
        var (source, compiled) = LegacyMeshSource.Open(bytes, name);
        return new MeshDocumentViewModel(this, compiled, name, path, origin, source);
    }
}
