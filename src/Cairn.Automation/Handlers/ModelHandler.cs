#if CAIRN_MODULE_RFA || CAIRN_MODULE_VFX || CAIRN_MODULE_LVL
using Cairn.Formats.Gltf;
using Cairn.Formats.Obj;

namespace Cairn.Automation.Handlers;

/// <summary>
/// Models of other programs (.gltf, .glb, .obj): what is in them, and what the modules make of them
/// (<see cref="ModelConversions"/>). They are no Red Faction format, so nothing checks them; the rules are those of importing one.
/// </summary>
public sealed class ModelHandler : IFormatHandler
{
    public string Id => "model";

    public string Title => "3D model";

    public IReadOnlyList<string> Extensions { get; } = [".gltf", ".glb", ".obj"];

    public FormatCapabilities Capabilities => FormatCapabilities.Inspect | FormatCapabilities.Convert;

#if CAIRN_MODULE_RFA
    /// <summary>What importing a mesh reports.</summary>
    public IReadOnlyList<RuleInfo> Rules { get; } = [.. ReferenceRules.WithPrefix("MI")];

#endif
    // an .obj and a .gltf are text without a signature
    public int Claim(FileInput file) =>
        file.Head(4).AsSpan().SequenceEqual("glTF"u8) ? Claims.Recognised : Extensions.Contains(file.Extension) ? Claims.ByName : Claims.NotMine;

    public IReadOnlyList<ConversionSpec> Conversions(FileInput file) => ModelConversions.For(file);

    public ConversionPlan Convert(FileInput file, string target, JsonObject? options, Session session) => ModelConversions.Convert(file, target, options, session);

    public JsonObject Inspect(FileInput file, Session session, DetailLevel detail) => file.Extension == ".obj" ? InspectObj(file, detail) : InspectGltf(file, detail);

    private static JsonObject InspectGltf(FileInput file, DetailLevel detail)
    {
        var doc = GltfReader.Read(file.ReadAll(), file.Name, ModelConversions.Companions(file));
        var primitives = doc.Meshes.SelectMany(m => m.Primitives).ToList();
        int Count(int? accessor) => accessor is { } a && a >= 0 && a < doc.Accessors.Count ? doc.Accessors[a].Count : 0;
        int Vertices(GltfPrimitive p) => Count(p.Attributes.TryGetValue("POSITION", out int a) ? a : null);
        // lists of triangles only (mode 4, the default): lines, points and strips are not counted
        long Triangles(GltfPrimitive p) => p.Mode is null or 4 ? (p.Indices is null ? Vertices(p) : Count(p.Indices)) / 3 : 0;
        var json = new JsonObject
        {
            ["kind"] = file.Head(4).AsSpan().SequenceEqual("glTF"u8) ? "glTF binary" : "glTF",
            ["generator"] = doc.Asset.Generator,
            ["nodes"] = doc.Nodes.Count,
            ["meshes"] = doc.Meshes.Count,
            ["vertices"] = primitives.Sum(p => (long)Vertices(p)),
            ["triangles"] = primitives.Sum(Triangles),
            ["materials"] = doc.Materials.Count,
            ["skins"] = doc.Skins.Count,
            ["joints"] = doc.Skins.Count == 0 ? 0 : doc.Skins.Max(s => s.Joints.Count),
            ["animations"] = doc.Animations.Count,
        };
        if (detail == DetailLevel.Brief) return json;

        json["references"] = JsonOutput.Array(doc.Buffers.Select(b => b.Uri).Concat(doc.Images.Select(i => i.Uri)).OfType<string>()
            .Where(GltfReader.IsSafeRelativeUri).Select(Uri.UnescapeDataString).Distinct(StringComparer.OrdinalIgnoreCase));
        json["meshList"] = new JsonArray([.. doc.Meshes.Select(m => new JsonObject
        {
            ["name"] = m.Name, ["vertices"] = m.Primitives.Sum(p => (long)Vertices(p)), ["triangles"] = m.Primitives.Sum(Triangles),
        })]);
        json["materialNames"] = JsonOutput.Array(doc.Materials.Select(m => m.Name ?? string.Empty));
        json["animationNames"] = JsonOutput.Array(doc.Animations.Select(a => a.Name ?? string.Empty));
        if (detail == DetailLevel.Full) json["nodeList"] = new JsonArray([.. doc.Nodes.Select((n, i) => new JsonObject { ["node"] = i, ["name"] = n.Name, ["mesh"] = n.Mesh, ["skin"] = n.Skin })]);
        return json;
    }

    private static JsonObject InspectObj(FileInput file, DetailLevel detail)
    {
        var obj = ObjReader.Read(file.ReadAll(), file.Name);
        var faces = obj.Objects.SelectMany(o => o.Faces).ToList();
        var json = new JsonObject
        {
            ["kind"] = "Wavefront OBJ",
            ["objects"] = obj.Objects.Count,
            ["vertices"] = obj.Positions.Count,
            ["faces"] = faces.Count,
            ["triangles"] = faces.Sum(f => (long)Math.Max(0, f.Corners.Count - 2)),
            ["materials"] = faces.Select(f => f.Material).OfType<string>().Distinct(StringComparer.Ordinal).Count(),
        };
        if (detail == DetailLevel.Brief) return json;

        json["references"] = JsonOutput.Array(obj.MaterialLibraries.Distinct(StringComparer.OrdinalIgnoreCase));
        json["materialNames"] = JsonOutput.Array(faces.Select(f => f.Material).OfType<string>().Distinct(StringComparer.Ordinal));
        json["objectList"] = new JsonArray([.. obj.Objects.Select(o => new JsonObject { ["name"] = o.Name, ["faces"] = o.Faces.Count })]);
        if (detail == DetailLevel.Full && obj.IgnoredStatements.Count > 0)
        {
            json["ignoredStatements"] = new JsonObject(obj.IgnoredStatements.OrderBy(s => s.Key, StringComparer.Ordinal).Select(s => new KeyValuePair<string, JsonNode?>(s.Key, s.Value)));
        }
        return json;
    }
}
#endif
