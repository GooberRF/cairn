using Cairn.Formats.Imaging;
using Cairn.Ui.Modules;

// Not "Cairn.Vpp.Ui.Convert": a namespace of that name would hide System.Convert in the module's other files.
namespace Cairn.Vpp.Ui.Conversion;

/// <summary>The converter's settings, persisted under <c>vpp.dds.</c> keys.</summary>
public sealed record DdsConvertSettings
{
    public DdsEncodeOptions Encode { get; init; } = new();
    public DdsOutputMode Output { get; init; } = DdsOutputMode.ReplaceOriginals;
    public DdsExistingPolicy Existing { get; init; } = DdsExistingPolicy.Replace;
    public string? Folder { get; init; }

    /// <summary>Reads the saved settings (defaults for anything absent).</summary>
    public static DdsConvertSettings Load(ModuleSettings? store)
    {
        if (store is null) return new();
        T E<T>(string key, T fallback) where T : struct, Enum =>
            Enum.TryParse<T>(store.Get<string>("dds." + key), out var v) ? v : fallback;
        var d = new DdsEncodeOptions();
        return new DdsConvertSettings
        {
            Encode = d with
            {
                Format = E("format", d.Format),
                Mips = E("mips", d.Mips),
                MipCount = Math.Clamp(store.Get("dds.mipCount", d.MipCount), 1, DdsConversion.MaxMipCount),
                MipFilter = E("mipFilter", d.MipFilter),
                Quality = E("quality", d.Quality),
                Resize = E("resize", d.Resize),
                Rounding = E("rounding", d.Rounding),
                PremultiplyAlpha = store.Get("dds.premultiply", false),
            },
            Output = E("output", DdsOutputMode.ReplaceOriginals),
            Existing = E("existing", DdsExistingPolicy.Replace),
            Folder = store.Get<string>("dds.folder"),
        };
    }

    /// <summary>Saves the settings.</summary>
    public void Save(ModuleSettings? store)
    {
        if (store is null) return;
        store.Set("dds.format", Encode.Format.ToString());
        store.Set("dds.mips", Encode.Mips.ToString());
        store.Set("dds.mipCount", Encode.MipCount);
        store.Set("dds.mipFilter", Encode.MipFilter.ToString());
        store.Set("dds.quality", Encode.Quality.ToString());
        store.Set("dds.resize", Encode.Resize.ToString());
        store.Set("dds.rounding", Encode.Rounding.ToString());
        store.Set("dds.premultiply", Encode.PremultiplyAlpha);
        store.Set("dds.output", Output.ToString());
        store.Set("dds.existing", Existing.ToString());
        store.Set("dds.folder", Folder);
    }
}
