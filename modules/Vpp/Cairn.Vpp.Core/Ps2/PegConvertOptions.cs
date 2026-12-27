using Cairn.Assets;
using Cairn.Formats;
using Cairn.Formats.Imaging;

namespace Cairn.Vpp.Ps2;

/// <summary>What can be chosen for converting a PEG texture pack, with the defaults of the app's settings.</summary>
public sealed record PegConvertOptions
{
    /// <summary>Decode the MPEG-2 compressed backgrounds; false leaves them out.</summary>
    public bool DecodeMpeg2 { get; init; } = true;

    /// <summary>Treat black as transparent in decoded MPEG-2 backgrounds (32-bit .tga with alpha); false gives opaque 24-bit.</summary>
    public bool BlackTransparent { get; init; }

    /// <summary>Pixels whose red, green and blue are all below this become transparent (0 to <see cref="PegBlackKey.MaxThreshold"/>).</summary>
    public int BlackThreshold { get; init; } = PegBlackKey.GameThreshold;

    /// <summary>A half-transparent band up to twice the threshold.</summary>
    public bool SoftEdge { get; init; }

    /// <summary>The key MPEG-2 backgrounds are decoded with, or null when black stays black.</summary>
    public PegBlackKey? BlackKey => BlackTransparent ? new PegBlackKey(BlackThreshold, SoftEdge) : null;

    /// <summary>What a PEG texture pack converts to.</summary>
    public static ConversionTargetInfo Target { get; } =
        new(".tga", "Texture files (.tga)", "Convert the PEG texture pack (PlayStation 2 or Red Faction II) to the .tga files the PC game loads (numbered frames plus an .atx for animated ones)", false);

    /// <summary>
    /// The PC game's frame rate for an animated texture of this name (its stock <c>.vbm</c>, through
    /// <paramref name="resolver"/>), or null when there is none.
    /// </summary>
    public static int? FpsFor(AssetResolver? resolver, string textureName)
    {
        try
        {
            if (resolver is null) return null;
            string stem = Path.GetFileNameWithoutExtension(textureName);
            if (resolver.Resolve(stem + ".vbm") is not { } location || !location.ResolvedName.EndsWith(".vbm", StringComparison.OrdinalIgnoreCase)) return null;
            byte[] head;
            using (var stream = location.Open())
            {
                head = new byte[32];
                if (stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false) < head.Length) return null;
            }
            var info = VbmCodec.ReadInfo(head, location.ResolvedName);
            return info.FrameCount > 1 && info.Fps is > 0 and <= 120 ? info.Fps : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ImageDecodeException or AssetFormatException or InvalidOperationException)
        {
            return null;
        }
    }
}
