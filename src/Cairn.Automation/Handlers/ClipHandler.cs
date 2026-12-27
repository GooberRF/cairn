#if CAIRN_MODULE_RFA
using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using Cairn.Rfa.Formats.Legacy;
using Cairn.Rfa.Formats.Rfa;
using Cairn.Rfa.Interchange;
using Cairn.Rfa.Linting;
using RuleInfo = Cairn.Automation.Findings.RuleInfo;

namespace Cairn.Automation.Handlers;

/// <summary>Animation clips (.rfa), Red Faction II's included, which are only read and converted.</summary>
public sealed class ClipHandler : IFormatHandler
{
    public string Id => "clip";

    public string Title => "Animation clip";

    public IReadOnlyList<string> Extensions { get; } = [".rfa"];

    public FormatCapabilities Capabilities => FormatCapabilities.Inspect | FormatCapabilities.Check | FormatCapabilities.Convert | FormatCapabilities.Fix | FormatCapabilities.Save;

    private static ConversionOptions<MeshConversions.Job> GltfOptions(bool binary) => MeshConversions.GltfOptions(new ConversionOptions<MeshConversions.Job>(new())
        .Text("mesh", "The character mesh to show the clip on: a path, or the name of one in the same packfile, the search folders or the game. When left out, the one the app previews the clip on.",
            j => j.Mesh, (j, v) => j with { Mesh = v }), binary, clips: true);

    private static bool IsGltf(string target) => target is "gltf" or "glb";

    public IReadOnlyList<ConversionSpec> Conversions(FileInput file) =>
        [.. RfaConversions.TargetsFor(file.Name, file.Head(8)).Select(t => new ConversionSpec(t, IsGltf(t.Extension.TrimStart('.')) ? GltfOptions(t.Extension == ".glb").Specs : []))];

    public ConversionPlan Convert(FileInput file, string target, JsonObject? options, Session session) => ModelConversions.Refusals(file, () =>
    {
        byte[] bytes = file.ReadAll();
        if (!IsGltf(target))
        {
            var converted = Rf2AnimationConverter.Convert(bytes, file.Name);
            return new ConversionPlan([new PlannedFile(converted.OutputName, converted.Bytes)], MeshConversions.Approximated(converted.Report, converted.OutputName));
        }
        var job = GltfOptions(target == "glb").Read(options);
        var clip = RfaReader.Read(bytes, file.Name);
        var mesh = job.Mesh is { } given ? session.FindCharacter(given, file) : session.PreviewMeshOf(file, clip);
        var plan = MeshConversions.ToGltf(mesh, $"{RfaConversions.ExportStem(file.Name)}.{target}", [new GltfExportClip(Path.GetFileNameWithoutExtension(file.Name), clip)], job, file, session);
        return plan with { Report = [ConversionNotes.Note($"The clip is on the mesh {mesh.Name}."), .. plan.Report] };
    });

    public int Claim(FileInput file)
    {
        byte[] head = file.Head(4);
        return head.Length == 4 && BinaryPrimitives.ReadUInt32LittleEndian(head) == RfaClip.Signature ? Claims.Recognised
            : Extensions.Contains(file.Extension) ? Claims.ByName : Claims.NotMine;
    }

    public JsonObject Inspect(FileInput file, Session session, DetailLevel detail)
    {
        var clip = RfaReader.Read(file.ReadAll(), file.Name);
        var json = new JsonObject
        {
            ["kind"] = clip.IsRedFactionII ? "Red Faction II clip" : "Red Faction clip",
            ["readOnly"] = clip.IsRedFactionII,
            ["version"] = clip.Version,
            ["bones"] = clip.BoneCount,
            ["rotationKeys"] = clip.Bones.Sum(b => b.RotationKeys.Length),
            ["positionKeys"] = clip.Bones.Sum(b => b.PositionKeys.Length),
            ["frames"] = Math.Round(clip.Duration / (double)RfaClip.TicksPerFrame, 3),
            ["seconds"] = Math.Round(clip.DurationSeconds, 4),
        };
        if (clip.IsRedFactionII) json["convertsTo"] = "a Red Faction clip (.rfa version 8)";
        if (detail == DetailLevel.Brief) return json;

        // times as stored: 4800 ticks a second, 160 a frame
        json["ticks"] = new JsonObject { ["start"] = clip.StartTime, ["end"] = clip.EndTime, ["rampIn"] = clip.RampIn, ["rampOut"] = clip.RampOut };
        json["morph"] = clip.Morph.IsEmpty ? null : new JsonObject { ["vertices"] = clip.Morph.VertexCount, ["keyframes"] = clip.Morph.KeyframeCount };
        if (detail == DetailLevel.Normal) return json;

        // what the clip is checked against means reading the clips and meshes of the search folders and the game
        var context = session.ClipContextFor(file, clip);
        json["checkedOn"] = context.Lint.PreviewMeshName;
        json["notChecked"] = new JsonArray([.. context.NotChecked.Select(n => new JsonObject { ["rules"] = JsonOutput.Array(n.Rules), ["why"] = n.Why })]);
        var names = context.Lint.Skeleton is { } skeleton && skeleton.Count == clip.BoneCount ? skeleton : null;
        json["boneTracks"] = new JsonArray([.. clip.Bones.Select((b, i) =>
        {
            var track = new JsonObject { ["bone"] = i };
            if (names is not null) track["name"] = names.Names[i];
            // a damaged weight can be NaN, which JSON has no number for
            track["weight"] = float.IsFinite(b.Weight) ? b.Weight : null;
            track["rotationKeys"] = b.RotationKeys.Length;
            track["positionKeys"] = b.PositionKeys.Length;
            return track;
        })]);
        return json;
    }

    // kept from the check for its notes: finding a clip's mesh can mean reading a folder
    private readonly ConditionalWeakTable<FileInput, ClipCheckContext> _checkedAgainst = new();

    public IReadOnlyList<string> CheckNotes(FileInput file, IReadOnlyList<Finding> findings, Session session)
    {
        if (!_checkedAgainst.TryGetValue(file, out var context)) return [];
        return [.. context.NotChecked.Select(n => $"Clips: {string.Join(", ", n.Rules)} did not run. {n.Why}")];
    }

    public IReadOnlyList<Finding> Check(FileInput file, Session session)
    {
        var clip = RfaReader.Read(file.ReadAll(), file.Name);
        var context = session.ClipContextFor(file, clip);
        _checkedAgainst.AddOrUpdate(file, context);
        IEnumerable<Diagnostic> problems = ClipLinter.Analyze(clip, context.Lint);
        if (clip.IsRedFactionII) problems = problems.Concat(Rf2AnimationConverter.Diagnostics(clip, file.Name));
        return [.. problems.Select(p => RfaFindings.From(p, clip.IsRedFactionII))];
    }

    // Red Faction II's clips are version 9
    public bool CanChange(FileInput file) => Extensions.Contains(file.Extension) && file.Head(8) is { Length: 8 } head
        && BinaryPrimitives.ReadUInt32LittleEndian(head) == RfaClip.Signature && BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(4)) is 7 or 8;

    public byte[] Fix(FileInput file, int finding, int fix, Session session) => BinaryRepair.Apply(file, () =>
    {
        var clip = RfaReader.Read(file.ReadAll(), file.Name);
        // the list Check made its findings from
        var problem = ClipLinter.Analyze(clip, session.ClipContextFor(file, clip).Lint)[finding];
        return RfaWriter.Write(RfaFindings.Repair(problem, fix).Apply(clip));
    });

    public string? RewriteNote(FileInput file) => BinaryRepair.Note(file, bytes => RfaWriter.Write(RfaReader.Read(bytes, file.Name)), bytes =>
        RfaReader.CountUnusedBytes(bytes, file.Name) is > 0 and var unused
            ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Its {unused} bytes that belong to no part of a clip are left out; the original has them.")
            : "Its parts are put in the order the game's own clips have; every key and value is kept.");

    public IReadOnlyList<RuleInfo> Rules { get; } = [.. ClipRules.All.Concat(LegacyMeshSource.Rules).Select(RfaFindings.Rule)];
}
#endif
