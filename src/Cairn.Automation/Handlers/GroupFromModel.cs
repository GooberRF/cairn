#if CAIRN_MODULE_LVL
using Cairn.Lvl.Conversion;
using Cairn.Rfa.Interchange;

namespace Cairn.Automation.Handlers;

/// <summary>An editor group file from a mesh (.v3m, .v3c), glTF or OBJ file: the levels module's part of <see cref="ModelConversions"/>.</summary>
internal sealed class GroupFromModel : IModelConversions
{
    private static readonly ConversionOptions<RfgImportOptions> Options = Make();
    private static readonly ConversionOptions<RfgImportOptions> GltfOptions = Make()
        .Choices("objects", "The kinds of objects to carry: those Cairn wrote with their fields, and glTF lights.", o => o.Objects, (o, v) => o with { Objects = v });

    private static ConversionOptions<RfgImportOptions> Make() => new ConversionOptions<RfgImportOptions>(new())
        .Choice("brushKind", "What a mesh becomes: a solid brush when it is closed and else a detail brush (auto), or always one of them. Brushes Cairn wrote keep their own flags.", o => o.BrushKind, (o, v) => o with { BrushKind = v })
        .Integer("lod", "The level of detail each submesh is taken from; one with fewer uses its last.", 0, RfgImportOptions.MaxOfferedLod, o => o.Lod, (o, v) => o with { Lod = v!.Value });

    private static ConversionOptions<RfgImportOptions> OptionsFor(FileInput file) => LvlConvertJobs.IsGltfName(file.Name) ? GltfOptions : Options;

    public IReadOnlyList<ConversionSpec> Conversions(FileInput file) =>
        LvlConvertJobs.IsMeshSource(file.Name) ? [.. LvlConvertJobs.Targets(file.Name).Select(t => new ConversionSpec(t, OptionsFor(file).Specs))] : [];

    public ConversionPlan Convert(FileInput file, string target, JsonObject? options, Session session)
    {
        var to = new LvlConvertOptions { Target = LvlConvertTarget.Rfg };
        var import = OptionsFor(file).Read(options);
        return ModelConversions.Refusals(file, () =>
        {
            var plan = LevelConversions.Plan(LvlConvertJobs.Convert(LevelConversions.Source(file, file.ReadAll, session), to, import), LvlConvertJobs.MainName(file.Name, to.Target));
            // a finding the mesh import has too comes with the same advice
            return plan with { Report = [.. plan.Report.Select(f => MeshImportFixes.ForObj(f.Code) is { Length: > 0 } help ? f with { Help = help } : f)] };
        });
    }
}
#endif
