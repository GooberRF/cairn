using System.Globalization;

namespace Cairn.Atx.Schema;

/// <summary>A colour setting: three bytes, written as six hexadecimal digits in quotes, such as <c>"FF8000"</c>.</summary>
public readonly record struct AtxColor(byte R, byte G, byte B)
{
    /// <summary>What changes nothing when a texture is multiplied by it.</summary>
    public static AtxColor White { get; } = new(255, 255, 255);

    /// <summary>No light at all.</summary>
    public static AtxColor Black { get; }

    /// <summary>
    /// The colour the game reads from a text, or null when it reads none: it takes exactly six hexadecimal
    /// digits, in either case, and no <c>#</c>, short form or alpha.
    /// </summary>
    public static AtxColor? Parse(string? text) =>
        text is { Length: 6 } && text.All(char.IsAsciiHexDigit)
        && int.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int rgb)
            ? new AtxColor((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)
            : null;

    /// <summary>The colour as it is written, in capitals and without the quotes.</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{R:X2}{G:X2}{B:X2}");
}
