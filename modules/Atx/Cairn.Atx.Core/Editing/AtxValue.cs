using System.Globalization;
using Cairn.Atx.Schema;

namespace Cairn.Atx.Editing;

/// <summary>A scalar TOML value to write into a document.</summary>
public readonly struct AtxValue : IEquatable<AtxValue>
{
    private AtxValue(AtxValueKind kind, long number, bool flag, string? text, double fraction = 0)
    {
        Kind = kind;
        Number = number;
        Flag = flag;
        Text = text;
        Fraction = fraction;
    }

    /// <summary>The TOML type that will be written.</summary>
    public AtxValueKind Kind { get; }

    /// <summary>The integer payload, for <see cref="AtxValueKind.Integer"/>.</summary>
    public long Number { get; }

    /// <summary>The boolean payload, for <see cref="AtxValueKind.Boolean"/>.</summary>
    public bool Flag { get; }

    /// <summary>The string payload, for <see cref="AtxValueKind.String"/> and <see cref="AtxValueKind.Color"/>.</summary>
    public string? Text { get; }

    /// <summary>The payload of <see cref="AtxValueKind.Number"/>.</summary>
    public double Fraction { get; }

    public static AtxValue String(string value) => new(AtxValueKind.String, 0, false, value);

    public static AtxValue Integer(long value) => new(AtxValueKind.Integer, value, false, null);

    public static AtxValue Boolean(bool value) => new(AtxValueKind.Boolean, 0, value, null);

    /// <summary>A number that may have a fraction, for <see cref="AtxValueKind.Number"/> keys.</summary>
    public static AtxValue Real(double value) => new(AtxValueKind.Number, 0, false, null, value);

    /// <summary>A colour, written as six digits in capitals and in quotes.</summary>
    public static AtxValue Color(AtxColor value) => new(AtxValueKind.Color, 0, false, value.ToString());

    /// <summary>The value as it should appear in the file, e.g. <c>"name.tga"</c> or <c>80</c>.</summary>
    public string ToToml() => Kind switch
    {
        AtxValueKind.Integer => Number.ToString(CultureInfo.InvariantCulture),
        AtxValueKind.Number => TomlText.Number(Fraction),
        AtxValueKind.Boolean => Flag ? "true" : "false",
        _ => TomlText.QuoteBasicString(Text ?? string.Empty),
    };

    /// <summary>The value the game reads from this text or colour, for a colour key; other values and texts stay as they are.</summary>
    internal AtxValue AsColor() =>
        Kind == AtxValueKind.String && AtxColor.Parse(Text) is { } color ? Color(color) : this;

    public bool Equals(AtxValue other) =>
        Kind == other.Kind && Number == other.Number && Flag == other.Flag &&
        Fraction.Equals(other.Fraction) && string.Equals(Text, other.Text, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is AtxValue v && Equals(v);

    public override int GetHashCode() => HashCode.Combine(Kind, Number, Flag, Text, Fraction);

    public static bool operator ==(AtxValue a, AtxValue b) => a.Equals(b);

    public static bool operator !=(AtxValue a, AtxValue b) => !a.Equals(b);

    public override string ToString() => ToToml();
}

/// <summary>TOML text helpers used when generating document text.</summary>
public static class TomlText
{
    /// <summary>
    /// A number as TOML writes it, with a point whatever the user's culture and without an exponent
    /// where it can be helped. Whole numbers get no point: the game reads both.
    /// </summary>
    public static string Number(double value)
    {
        if (double.IsNaN(value)) return "nan";
        if (double.IsInfinity(value)) return value > 0 ? "inf" : "-inf";
        if (value == 0) return "0"; // -0 too
        string shortest = value.ToString("R", CultureInfo.InvariantCulture);
        return Math.Abs(value) is >= 1e-10 and < 1e15 && shortest.Contains('E', StringComparison.Ordinal)
            ? value.ToString("0.####################", CultureInfo.InvariantCulture)
            : shortest;
    }

    /// <summary>Wraps <paramref name="value"/> in a TOML basic string with correct escaping.</summary>
    public static string QuoteBasicString(string value)
    {
        var sb = new System.Text.StringBuilder(value.Length + 2);
        sb.Append('"');
        foreach (char c in value)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\b': sb.Append("\\b"); break;
                case '\t': sb.Append("\\t"); break;
                case '\n': sb.Append("\\n"); break;
                case '\f': sb.Append("\\f"); break;
                case '\r': sb.Append("\\r"); break;
                default:
                    if (c < 0x20 || c == 0x7F)
                        sb.Append(CultureInfo.InvariantCulture, $"\\u{(int)c:X4}");
                    else
                        sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
        return sb.ToString();
    }
}
