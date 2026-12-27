#if CAIRN_MODULE_RFA
using System.Buffers.Binary;
using Cairn.Formats;
using Cairn.Formats.XForge;
using Cairn.Rfa.Formats.Legacy;
using Cairn.Rfa.Formats.V3d;
using Cairn.Rfa.Linting;
using RuleInfo = Cairn.Automation.Findings.RuleInfo;

namespace Cairn.Automation.Handlers;

/// <summary>
/// Meshes (.v3m, .v3c), and the older and other games' formats that are only read and converted: exporter meshes, the
/// PlayStation 2 version's, Red Faction II's and Red Faction for N-Gage's.
/// </summary>
public sealed class MeshHandler : IFormatHandler
{
    public string Id => "mesh";

    public string Title => "Mesh";

    public IReadOnlyList<string> Extensions { get; } = [".v3m", ".v3c", .. LegacyMeshSupport.Extensions];

    public FormatCapabilities Capabilities => FormatCapabilities.Inspect | FormatCapabilities.Check | FormatCapabilities.Convert | FormatCapabilities.Fix | FormatCapabilities.Save;

    public FormatCapabilities CapabilitiesOf(string extension) => extension is ".v3m" or ".v3c" ? Capabilities : Capabilities & ~(FormatCapabilities.Fix | FormatCapabilities.Save);

    public IReadOnlyList<ConversionSpec> Conversions(FileInput file) => ModelConversions.For(file);

    public ConversionPlan Convert(FileInput file, string target, JsonObject? options, Session session) => ModelConversions.Convert(file, target, options, session);

    public int BatchRank(FileInput file) => LegacyMeshSupport.BatchRank(file.Name);

    public int Claim(FileInput file)
    {
        // an N-Gage scene can also be a level: what it holds decides, as in the window
        if (LegacyMeshSupport.IsXffName(file.Name))
            return XffClassifier.TryClassify(file.ReadAll(), file.Name) is XffKind.Model or XffKind.Character ? Claims.Recognised : Claims.NotMine;
        byte[] head = file.Head(4);
        uint signature = head.Length == 4 ? BinaryPrimitives.ReadUInt32LittleEndian(head) : 0;
        return signature is V3dHeader.StaticSignature or V3dHeader.CharacterSignature or LegacyMeshSupport.Ps2Magic ? Claims.Recognised
            : Extensions.Contains(file.Extension) ? Claims.ByName : Claims.NotMine;
    }

    public JsonObject Inspect(FileInput file, Session session, DetailLevel detail)
    {
        var (mesh, source) = Read(file);
        if (source is { Mesh: null }) throw new AssetFormatException($"{file.Name} could not be read: {source.Error}");
        var submeshes = mesh.Submeshes.ToList();
        var first = submeshes.Where(s => s.Lods.Length > 0).Select(s => s.Lods[0]).ToList();
        var json = new JsonObject
        {
            ["kind"] = source is not null ? source.FormatTitle : mesh.Kind == V3dKind.Character ? "Character mesh" : "Static mesh",
            ["readOnly"] = source is not null,
            ["submeshes"] = submeshes.Count,
            ["lods"] = submeshes.Count == 0 ? 0 : submeshes.Max(s => s.Lods.Length),
            // of the most detailed LODs
            ["vertices"] = first.Sum(l => l.Batches.Sum(b => b.VertexCount)),
            ["triangles"] = first.Sum(l => l.Batches.Sum(b => b.TriangleCount)),
            ["bones"] = mesh.Bones.Length,
            ["collisionSpheres"] = mesh.CollisionSpheres.Count(),
        };
        if (source?.Mesh is { } legacy)
        {
            // the numbers above are those of the mesh the conversion makes
            json["convertsTo"] = LegacyMeshSupport.TargetExtension(legacy);
            if (legacy.Xff is { ClipName: { } clip }) json["convertsWithClip"] = clip;
        }
        if (detail == DetailLevel.Brief) return json;

        json["references"] = JsonOutput.Array(References(submeshes));
        json["submeshList"] = new JsonArray([.. submeshes.Select(s => new JsonObject
        {
            ["name"] = s.Name.Text,
            ["lods"] = new JsonArray([.. s.Lods.Select((l, i) => Lod(s, l, i, detail))]),
            ["materials"] = new JsonArray([.. s.Materials.Select(Material)]),
        })]);
        if (source?.Mesh is { } noted && !noted.Notes.IsDefaultOrEmpty) json["notes"] = JsonOutput.Array(noted.Notes);
        if (detail == DetailLevel.Normal) return json;

        json["boneList"] = new JsonArray([.. mesh.Bones.Select((b, i) => new JsonObject { ["bone"] = i, ["name"] = b.Name.Text, ["parent"] = b.ParentIndex })]);
        json["collisionSphereList"] = new JsonArray([.. mesh.CollisionSpheres.Select(s => new JsonObject
        {
            ["name"] = s.Name.Text, ["bone"] = s.BoneIndex, ["radius"] = float.IsFinite(s.Radius) ? s.Radius : null,
        })]);
        return json;
    }

    public IReadOnlyList<Finding> Check(FileInput file, Session session)
    {
        var (mesh, source) = Read(file);
        if (source is null)
            return [.. Problems(mesh, file, session).Select(p => RfaFindings.From(p, readOnly: false))];

        IEnumerable<Diagnostic> problems = source.Diagnostics(file.Name);
        if (source.Mesh is not null)
        {
            // checked as the mesh the conversion makes
            var resolver = session.TexturesOf(source, file);
            string name = Path.ChangeExtension(file.Name, LegacyMeshSupport.TargetExtension(source.Mesh));
            problems = problems.Concat(source.Lint(mesh, new MeshLintContext { FileName = name, Resolver = resolver }));
        }
        return [.. problems.Select(p => RfaFindings.From(p, readOnly: true))];
    }

    private static IReadOnlyList<Diagnostic> Problems(V3dFile mesh, FileInput file, Session session) =>
        MeshLinter.Analyze(mesh, new MeshLintContext { FileName = file.Name, Resolver = session.ResolverFor(file) });

    public bool CanChange(FileInput file)
    {
        if (file.Extension is not (".v3m" or ".v3c") || file.Head(4) is not { Length: 4 } head) return false;
        return BinaryPrimitives.ReadUInt32LittleEndian(head) is V3dHeader.StaticSignature or V3dHeader.CharacterSignature
            && !LegacyMeshSupport.IsLegacyMesh(file.ReadAll(), file.Name);
    }

    public byte[] Fix(FileInput file, int finding, int fix, Session session) => BinaryRepair.Apply(file, () =>
    {
        var mesh = V3dReader.Read(file.ReadAll(), file.Name);
        return V3dWriter.Write(RfaFindings.Repair(Problems(mesh, file, session)[finding], fix).Apply(mesh));
    });

    public string? RewriteNote(FileInput file) => BinaryRepair.Note(file, bytes => V3dWriter.Write(V3dReader.Read(bytes, file.Name)),
        _ => "Bytes that only fill space between the parts become zero; every section, field and value is kept, those Cairn does not know too.");

    public IReadOnlyList<string> CheckNotes(FileInput file, IReadOnlyList<Finding> findings, Session session) => TextureNotes(findings.Select(f => f.Code), session);

    // every rule runs, but without a game or search folder a texture the game has is reported as missing
    internal static IReadOnlyList<string> TextureNotes(IEnumerable<string> codes, Session session) =>
        !session.HasAssetSources && codes.Contains(MeshRules.MissingTexture)
            ? [$"Meshes: there is no game folder and no search folder, so {MeshRules.MissingTexture} looked for textures only beside the mesh or in its packfile. Give --game-dir or --search."]
            : [];

    public IReadOnlyList<RuleInfo> Rules { get; } = [.. MeshRules.All.Concat(LegacyMeshSource.Rules).Select(RfaFindings.Rule)];

    /// <summary>The mesh, and for a format that is only read where it came from (its mesh is then the one its conversion makes, empty when it cannot be read).</summary>
    private static (V3dFile Mesh, LegacyMeshSource? Source) Read(FileInput file)
    {
        byte[] bytes = file.ReadAll();
        if (!LegacyMeshSupport.IsLegacyMesh(bytes, file.Name)) return (V3dReader.Read(bytes, file.Name), null);
        var (source, compiled) = LegacyMeshSource.Open(bytes, file.Name);
        return (compiled, source);
    }

    /// <summary>The textures the LODs draw with, then those only a material names.</summary>
    private static IEnumerable<string> References(List<V3dSubmesh> submeshes) =>
        submeshes.SelectMany(s => s.Lods).SelectMany(l => l.Textures).Select(t => t.FileName)
            .Concat(submeshes.SelectMany(s => s.Materials).SelectMany(m => new[] { m.DiffuseMap.Text, m.ReflectionMap.Text }))
            .Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase);

    private static JsonObject Lod(V3dSubmesh submesh, V3dLod lod, int index, DetailLevel detail)
    {
        var json = new JsonObject
        {
            ["distance"] = index < submesh.LodDistances.Length && float.IsFinite(submesh.LodDistances[index]) ? submesh.LodDistances[index] : null,
            ["vertices"] = lod.Batches.Sum(b => b.VertexCount),
            ["triangles"] = lod.Batches.Sum(b => b.TriangleCount),
            ["batches"] = lod.Batches.Length,
            ["textures"] = JsonOutput.Array(lod.Textures.Select(t => t.FileName)),
        };
        if (detail != DetailLevel.Full) return json;
        json["batchList"] = new JsonArray([.. lod.Batches.Select(b => new JsonObject { ["texture"] = b.TextureIndex, ["vertices"] = b.VertexCount, ["triangles"] = b.TriangleCount })]);
        json["propPoints"] = new JsonArray([.. lod.PropPoints.Select(p => new JsonObject { ["name"] = p.Name.Text, ["bone"] = p.ParentIndex })]);
        return json;
    }

    private static JsonObject Material(V3dMaterial material)
    {
        var json = new JsonObject { ["texture"] = material.DiffuseMap.Text };
        if (material.ReflectionMap.Text.Length > 0) json["reflection"] = material.ReflectionMap.Text;
        return json;
    }
}
#endif
