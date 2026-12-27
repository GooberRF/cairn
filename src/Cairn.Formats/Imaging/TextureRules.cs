namespace Cairn.Formats.Imaging;

/// <summary>What Cairn says about an image that is meant to be a texture of the game.</summary>
public static class TextureRules
{
    /// <summary>
    /// The warning for a texture whose sides are not powers of two, or null. It is said of the original game's texture
    /// types only (.tga, .vbm, .pcx). An image of an N-Gage archive can be any size, so do not ask for one.
    /// </summary>
    /// <param name="extension">The lower-case extension with its dot.</param>
    /// <param name="width">Width in pixels.</param>
    /// <param name="height">Height in pixels.</param>
    public static string? SizeWarning(string extension, int width, int height) =>
        extension is ".tga" or ".vbm" or ".pcx" && (!DdsEncoder.IsPowerOfTwo(width) || !DdsEncoder.IsPowerOfTwo(height))
            ? "The dimensions are not powers of two, which RF's renderer expects for textures."
            : null;
}
