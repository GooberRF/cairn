#if CAIRN_MODULE_VFX
using Cairn.Formats.Gltf;
using Cairn.Rfa.Formats.V3d;
using Cairn.Rfa.Interchange;
using Cairn.Vfx.Editing;
using Cairn.Vfx.Formats;
using Cairn.Vfx.Interchange;

namespace Cairn.Automation.Handlers;

/// <summary>The effect module's imports: a new effect from a glTF or from a mesh's geometry.</summary>
internal sealed class EffectFromModel : IModelConversions
{
    private static readonly ConversionOptions<VfxFromV3dOptions> MeshOptions = new ConversionOptions<VfxFromV3dOptions>(new())
        .Integer("submesh", "The number of the submesh to convert, from 0; all of them when left out.", 0, null, o => o.SubmeshIndex, (o, v) => o with { SubmeshIndex = v })
        .Integer("lod", "The level of detail, 0 the most detailed; past the last one the last is used.", 0, null, o => o.LodIndex, (o, v) => o with { LodIndex = v!.Value })
        .Boolean("additive", "The materials blend additively.", o => o.Additive, (o, v) => o with { Additive = v });

    public IReadOnlyList<ConversionSpec> Conversions(FileInput file) =>
        RfaConversions.IsGltf(file.Name) ? [new(VfxConversions.ModelTarget, [])]
            : RfaConversions.IsMesh(file.Name) ? [new(VfxConversions.ModelTarget, MeshOptions.Specs)] : [];

    public ConversionPlan Convert(FileInput file, string target, JsonObject? options, Session session)
    {
        string name = Path.GetFileNameWithoutExtension(file.Name) + ".vfx";
        try
        {
            if (RfaConversions.IsGltf(file.Name))
            {
                var result = VfxGltfImport.Import(GltfReader.Read(file.ReadAll(), file.Name, ModelConversions.Companions(file)));
                return new ConversionPlan([new PlannedFile(name, VfxWriter.Write(result.File))],
                    [.. result.Messages.Select(m => result.Warnings.Contains(m) ? ConversionNotes.Changed(m) : ConversionNotes.Note(m))]);
            }
            var effect = VfxFromV3d.CreateFile(V3dReader.Read(file.ReadAll(), file.Name), MeshOptions.Read(options));
            return new ConversionPlan([new PlannedFile(name, VfxWriter.Write(effect))], []);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or OverflowException)
        {
            throw AutomationException.Failed($"'{file.Name}' could not be converted: {ex.Message}", ex);
        }
    }
}
#endif
