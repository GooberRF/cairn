using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Cairn.Automation.Output;

/// <summary>How results are written as JSON.</summary>
public static class JsonOutput
{
    private static readonly JsonSerializerOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>
    /// One line of plain ASCII: characters outside it are written as <c>\uXXXX</c>, so a shell that reads the output
    /// with another encoding still gets every name right.
    /// </summary>
    public static string Serialize(JsonNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        string json = node.ToJsonString(Options);
        if (Ascii.IsValid(json)) return json;
        var text = new StringBuilder(json.Length + 64);
        foreach (char c in json)
        {
            if (c < 0x7F) text.Append(c);
            else text.Append("\\u").Append(((int)c).ToString("x4", System.Globalization.CultureInfo.InvariantCulture));
        }
        return text.ToString();
    }

    /// <summary>A path with forward slashes, which every Windows program and shell takes and JSON does not escape.</summary>
    public static string Path(string path) => path.Replace('\\', '/');

    public static JsonArray Array(IEnumerable<string> values) => [.. values.Select(v => (JsonNode?)JsonValue.Create(v))];
}
