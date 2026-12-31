#if CAIRN_MODULE_ATX
using Cairn.Atx.Editing;
using Cairn.Atx.Schema;

namespace Cairn.Automation.Commands;

/// <summary>What an animated texture (.atx) holds, in the form <c>schema</c> gives a table.</summary>
internal static class AtxSchemaOutput
{
    public static bool IsMeant(string name) => name.Equals("atx", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".atx", StringComparison.OrdinalIgnoreCase);

    public static JsonObject Head() => new() { ["format"] = "atx", ["title"] = "Animated texture (.atx)" };

    public static JsonObject Json(string? filter)
    {
        var json = Head();
        json["doc"] = "A TOML file. Keys are case-sensitive, and texts from a fixed set are not. A setting that is left out has its default.";
        AtxKeyScope[] scopes = [.. AtxSchema.TableScopes, AtxKeyScope.Frame];
        json["sections"] = new JsonArray([.. scopes.Select(Section)]);
        var fields = scopes.SelectMany(AtxSchema.KeysOf)
            .Where(k => InputFiles.Matches(filter, k.Name) || InputFiles.Matches(filter, AtxSchema.SectionText(k.Scope))).Select(Field).ToList();
        json["total"] = fields.Count;
        json["fields"] = new JsonArray([.. fields]);
        return json;
    }

    private static JsonObject Section(AtxKeyScope scope)
    {
        var json = new JsonObject { ["name"] = AtxSchema.SectionText(scope), ["required"] = scope == AtxKeyScope.Frame };
        if (scope == AtxKeyScope.Frame) json["repeat"] = true;
        if (AtxSchema.AlpineSince(scope) is { } since) json["alpineSince"] = since;
        json["doc"] = AtxSchema.SectionSummary(scope);
        return json;
    }

    private static JsonObject Field(AtxKeyInfo key)
    {
        var json = new JsonObject
        {
            ["section"] = AtxSchema.SectionText(key.Scope),
            ["name"] = key.Name,
            ["type"] = key.Kind switch
            {
                AtxValueKind.Integer => "int",
                AtxValueKind.Number => "float",
                AtxValueKind.Boolean => "bool",
                AtxValueKind.Color => "color",
                _ => "string",
            },
            ["required"] = key.Required,
        };
        string[] values = Values(key);
        if (values.Length > 0) json["values"] = JsonOutput.Array(values);
        // the modes say their own numbers
        if (values.Length == 0 && key.Minimum is { } min) json["min"] = min;
        if (values.Length == 0 && key.Maximum is { } max) json["max"] = max;
        if (key.Name is AtxSchema.KeyFile or AtxSchema.KeyAlphaMask or AtxSchema.KeyTexture) json["maxLength"] = AtxSchema.MaxBitmapNameLength;
        if (key.Name == AtxSchema.KeyFrameTime) json["unit"] = "ms";
        if (key.Default is { } usual) json["default"] = usual.Text ?? usual.ToToml();
        if (key.AlpineSince is { } since) json["alpineSince"] = since;
        json["doc"] = $"{key.Summary} {key.Details}";
        return json;
    }

    private static string[] Values(AtxKeyInfo key) => key.Name switch
    {
        AtxSchema.KeyAnimationMode => [.. AtxSchema.AnimationModes.Select(m => $"{(int)m.Mode} {m.Label}{(m.AlpineSince is { } since ? $" (Alpine Faction {since})" : "")}")],
        AtxSchema.KeyFormat => [.. AtxSchema.AllFormatSpellings],
        AtxSchema.KeyMaterial => [.. AtxSchema.AllMaterialTokens],
        _ => [.. (key.Options ?? []).Select(o => o.Token)],
    };
}
#endif
