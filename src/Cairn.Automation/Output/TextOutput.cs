using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Cairn.Automation.Output;

/// <summary>How results are written as text for a person.</summary>
public static class TextOutput
{
    /// <summary>
    /// The text with control and formatting characters written as <c>\xNN</c> or <c>\uNNNN</c>. Names and messages can come
    /// from files, and a crafted one must not break a line or steer the terminal.
    /// </summary>
    public static string Clean(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        if (!text.Any(IsUnsafe)) return text;
        var clean = new StringBuilder(text.Length + 16);
        foreach (char c in text)
        {
            if (!IsUnsafe(c)) clean.Append(c);
            else if (c < 0x100) clean.Append("\\x").Append(((int)c).ToString("X2", CultureInfo.InvariantCulture));
            else clean.Append("\\u").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
        }
        return clean.ToString();
    }

    private static bool IsUnsafe(char c) =>
        char.GetUnicodeCategory(c) is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;

    /// <summary>Writes findings, as <see cref="Finding.ToJson"/> gives them, a line each with what to do below it.</summary>
    public static void WriteFindings(JsonArray findings, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(findings);
        ArgumentNullException.ThrowIfNull(output);
        foreach (var finding in findings.OfType<JsonObject>())
        {
            string Value(string name) => Clean(finding[name]?.ToString());
            string where = finding["archive"] is null ? Value("file") : $"{Path.GetFileName(Value("archive"))}/{Value("file")}";
            if (finding["location"] is JsonObject location) where += $" ({string.Join(", ", location.Select(p => $"{p.Key} {Clean(p.Value?.ToString())}"))})";
            output.WriteLine($"{Value("severity"),-7}  {Value("code")}  {where}: {Value("message")}");
            if (Value("help") is { Length: > 0 } help) output.WriteLine($"         {help}");
            foreach (var fix in finding["fixes"]?.AsArray() ?? []) output.WriteLine($"         Fix {Clean(fix!["id"]?.ToString())}: {Clean(fix["title"]?.ToString())}");
            foreach (var step in finding["manual"]?.AsArray() ?? []) output.WriteLine($"         By hand: {Clean(step?.ToString())}");
        }
    }

    /// <summary>Writes any JSON object as indented "name: value" lines; what commands without a layout of their own use.</summary>
    public static void WriteObject(JsonObject json, TextWriter output, int indent = 0)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(output);
        foreach (var (key, value) in json) WriteValue(Clean(key) + ":", value, output, indent);
    }

    private static void WriteValue(string label, JsonNode? value, TextWriter output, int indent)
    {
        string margin = new(' ', indent);
        switch (value)
        {
            case JsonObject { Count: > 0 } o:
                output.WriteLine(margin + label);
                WriteObject(o, output, indent + 2);
                break;
            case JsonArray a when a.Count > 0 && a.All(v => v is not (JsonObject or JsonArray)) && a.Sum(v => Scalar(v).Length + 2) <= 100:
                output.WriteLine($"{margin}{label} {string.Join(", ", a.Select(Scalar))}");
                break;
            case JsonArray { Count: > 0 } a:
                output.WriteLine(margin + label);
                foreach (var item in a)
                {
                    // a small object is one line; a larger one its own block
                    if (item is JsonObject o && o.All(p => p.Value is not (JsonObject or JsonArray)))
                        output.WriteLine($"{margin}  - {string.Join(", ", o.Select(p => $"{Clean(p.Key)}: {Scalar(p.Value)}"))}");
                    else if (item is JsonObject or JsonArray) WriteValue("-", item, output, indent + 2);
                    else output.WriteLine($"{margin}  - {Scalar(item)}");
                }
                break;
            default:
                output.WriteLine($"{margin}{label} {Scalar(value)}");
                break;
        }
    }

    private static string Scalar(JsonNode? value) => value?.GetValueKind() switch
    {
        null or JsonValueKind.Null => "none",
        JsonValueKind.True => "yes",
        JsonValueKind.False => "no",
        JsonValueKind.Object or JsonValueKind.Array => "none",
        _ => Clean(value.ToString()),
    };
}
