using System.IO.Compression;
using Cairn.Formats;

namespace Cairn.Lvl.Reading;

/// <summary>
/// The gzip container of Cube-engine maps (<c>.ogz</c>, <c>.cgz</c>). The header is read here and the body inflated
/// with <see cref="DeflateStream"/>; the CRC and size trailer are ignored, as the games ignore them (some old maps
/// store a wrong CRC that a strict gzip reader rejects).
/// </summary>
public static class CubeGzip
{
    private const int FlagHeaderCrc = 0x02, FlagExtra = 0x04, FlagName = 0x08, FlagComment = 0x10;

    /// <summary>True when the bytes start with the gzip signature.</summary>
    public static bool LooksLikeGzip(ReadOnlySpan<byte> data) => data.Length >= 3 && data[0] == 0x1F && data[1] == 0x8B && data[2] == 8;

    /// <summary>The inflated body.</summary>
    /// <param name="data">The whole file.</param>
    /// <param name="name">The file name, for messages.</param>
    /// <param name="maxBytes">The largest inflated size accepted.</param>
    /// <exception cref="AssetFormatException">Not gzip, a damaged header or body, or the body inflates beyond <paramref name="maxBytes"/>.</exception>
    public static byte[] Inflate(byte[] data, string name, int maxBytes)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.Length < 10 || data[0] != 0x1F || data[1] != 0x8B)
            throw new AssetFormatException($"'{name}' is not a gzip-compressed Cube map.");
        if (data[2] != 8)
            throw new AssetFormatException($"'{name}' uses gzip compression method {data[2]}, which no Cube map uses.");
        int flags = data[3], p = 10;
        if ((flags & FlagExtra) != 0)
        {
            if (p + 2 > data.Length) throw Cut(name);
            p += 2 + (data[p] | data[p + 1] << 8);
        }
        if ((flags & FlagName) != 0) p = AfterZero(data, p, name);
        if ((flags & FlagComment) != 0) p = AfterZero(data, p, name);
        if ((flags & FlagHeaderCrc) != 0) p += 2;
        if (p > data.Length) throw Cut(name);

        using var input = new MemoryStream(data, p, data.Length - p, writable: false);
        using var inflater = new DeflateStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream((int)Math.Min(maxBytes, Math.Max(1 << 16, (long)(data.Length - p) * 4)));
        var buffer = new byte[1 << 16];
        try
        {
            int n;
            while ((n = inflater.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (output.Length + n > maxBytes)
                    throw new AssetFormatException($"'{name}' inflates to more than {maxBytes >> 20} MB, far more than any Cube map; it is damaged or not a map.");
                output.Write(buffer, 0, n);
            }
        }
        catch (InvalidDataException ex)
        {
            throw new AssetFormatException($"'{name}' is damaged: its compressed data cannot be inflated ({ex.Message}).");
        }
        return output.ToArray();
    }

    private static int AfterZero(byte[] data, int p, string name)
    {
        while (p < data.Length && data[p] != 0) p++;
        if (p >= data.Length) throw Cut(name);
        return p + 1;
    }

    private static AssetFormatException Cut(string name) => new($"'{name}' is damaged: its gzip header ends early.");
}
