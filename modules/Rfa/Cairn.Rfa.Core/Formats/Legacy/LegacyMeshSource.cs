using Cairn.Rfa.Formats.V3d;
using Cairn.Rfa.Linting;

namespace Cairn.Rfa.Formats.Legacy;

/// <summary>
/// The exporter (.v3d, .vcm), PlayStation 2, Red Faction II (.rfm, .rfc) or N-Gage (.xff) file a read-only mesh tab shows: its bytes, the mesh
/// read from them (shown as the .v3m/.v3c converting it makes), or why it could not be read.
/// </summary>
/// <param name="SourceFormat">"v3d", "vcm", "rfm", "rfc" or "xff" (by content when the name says otherwise).</param>
/// <param name="Bytes">The file as read.</param>
/// <param name="Mesh">The mesh, or null when it could not be read.</param>
/// <param name="Error">Why it could not be read, or null.</param>
public sealed record LegacyMeshSource(string SourceFormat, byte[] Bytes, LegacyMesh? Mesh, string? Error)
{
    /// <summary>Problems code of a legacy mesh that could not be read.</summary>
    public const string UnreadableCode = "LEG001";

    /// <summary>Problems code of a note on what converting the mesh approximates.</summary>
    public const string NoteCode = "LEG100";

    /// <summary>The two codes above with their policy.</summary>
    public static IReadOnlyList<RuleInfo> Rules { get; } =
    [
        new(UnreadableCode, DiagnosticSeverity.Error, "Cannot be read or converted", RuleContext.None),
        new(NoteCode, DiagnosticSeverity.Info, "Approximated by the conversion", RuleContext.None),
    ];

    /// <summary>"Exporter static mesh (.v3d)" and so on, for the banner.</summary>
    public string FormatTitle
    {
        get
        {
            string name = Mesh is not null ? LegacyMeshSupport.FormatName(Mesh) : LegacyMeshSupport.FormatName(SourceFormat, LegacyMeshSupport.IsRedFactionII(Bytes));
            return char.ToUpperInvariant(name[0]) + name[1..] + " (." + SourceFormat + ")";
        }
    }

    /// <summary>
    /// Reads a legacy mesh and compiles the mesh converting it makes. Never throws for a file that cannot be read: the
    /// source then says why and the compiled mesh is empty.
    /// </summary>
    public static (LegacyMeshSource Source, V3dFile Compiled) Open(byte[] bytes, string name)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        ArgumentNullException.ThrowIfNull(name);
        var format = LegacyMeshSupport.Identify(bytes, name);
        string sourceFormat = format?.Extension.TrimStart('.') ?? Path.GetExtension(name).TrimStart('.').ToLowerInvariant();
        LegacyMesh? mesh = null;
        V3dFile? compiled = null;
        string? error = null;
        if (LegacyMeshSupport.TryRead(bytes, name, out var read, out var readError))
        {
            try
            {
                compiled = LegacyMeshSupport.Compile(read!);
                mesh = read;
                sourceFormat = read!.SourceFormat;
            }
            catch (AssetFormatException ex)
            {
                error = ex.Message;
            }
        }
        else
        {
            error = readError?.Message ?? "the file could not be read.";
        }
        bool character = mesh?.Description.Kind == V3dKind.Character || sourceFormat is "vcm" or "rfc";
        compiled ??= new V3dFile
        {
            Header = new V3dHeader(character ? V3dHeader.CharacterSignature : V3dHeader.StaticSignature, V3dHeader.CurrentVersion, 0, 0, 0, 0, 0, 0, 0, 0),
        };
        return (new LegacyMeshSource(sourceFormat, bytes, mesh, error), compiled);
    }

    /// <summary>The Problems rows of the source itself: why it could not be read, or what converting it approximates.</summary>
    /// <param name="name">The file's name, for the message.</param>
    public IEnumerable<Diagnostic> Diagnostics(string name)
    {
        if (Mesh is null)
        {
            yield return new Diagnostic(UnreadableCode, DiagnosticSeverity.Error, $"{name} could not be read: {Error}",
                "Cairn reads the exporter meshes (.v3d, .vcm), Red Faction's PlayStation 2 meshes and Red Faction II's meshes (.rfm, .rfc). Damaged files and Red Faction II's early prototype meshes cannot be converted, and the tab cannot be saved: there is no mesh to write.",
                DiagnosticLocation.Document);
            yield break;
        }
        foreach (string note in Mesh.Notes)
            yield return new Diagnostic(NoteCode, DiagnosticSeverity.Info, note,
                "Converting the mesh does this; the converted file is what the game would load.", DiagnosticLocation.Document);
    }

    /// <summary>
    /// The compiled mesh's problems. A Red Faction II character's texture count is left out: converting it makes the atlas,
    /// and its note says so.
    /// </summary>
    public IEnumerable<Diagnostic> Lint(V3dFile compiled, MeshLintContext context)
    {
        bool atlased = Mesh is { IsRedFactionII: true, Description.Kind: V3dKind.Character };
        return [.. MeshLinter.Analyze(compiled, context).Where(d => !atlased || d.Code != MeshRules.TooManyTextures)];
    }
}
