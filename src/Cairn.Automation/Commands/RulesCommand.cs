namespace Cairn.Automation.Commands;

/// <summary><c>rules</c>: what the codes of <c>check</c> mean.</summary>
public sealed class RulesCommand : ICommand
{
    public string Name => "rules";

    public CommandResult Run(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        // a rule that several formats share is listed once, with all of them; the program's own have none
        var all = context.Handlers.All.SelectMany(h => h.Rules.Select(r => (Format: (string?)h.Id, Rule: r)))
            .Concat(CommonRules.All.Select(r => (Format: (string?)null, Rule: r)))
            .GroupBy(r => r.Rule.Code, StringComparer.OrdinalIgnoreCase)
            .Select(g => (Formats: g.Select(r => r.Format).OfType<string>().Distinct(StringComparer.Ordinal).ToList(), g.First().Rule))
            .OrderBy(r => r.Rule.Code, StringComparer.Ordinal).ToList();
        if (context.Arguments.Text("code") is { } code)
        {
            var exact = all.Where(r => string.Equals(r.Rule.Code, code, StringComparison.OrdinalIgnoreCase)).ToList();
            all = exact.Count > 0 ? exact : [.. all.Where(r => r.Rule.Code.StartsWith(code, StringComparison.OrdinalIgnoreCase))];
            if (all.Count == 0) throw AutomationException.Failed($"No rule has the code '{code}' or one that starts with it.");
        }
        var json = new JsonObject
        {
            ["total"] = all.Count,
            ["rules"] = new JsonArray([.. all.Select(r => Json(r.Formats, r.Rule))]),
        };
        return new CommandResult(json, WriteText);
    }

    private static JsonObject Json(IReadOnlyList<string> formats, RuleInfo rule)
    {
        var json = new JsonObject { ["code"] = rule.Code };
        if (formats.Count > 0) json["formats"] = JsonOutput.Array(formats);
        if (rule.Severity is { } severity) json["severity"] = severity.ToText();
        json["title"] = rule.Title;
        if (!string.IsNullOrEmpty(rule.Help)) json["help"] = rule.Help;
        return json;
    }

    private static void WriteText(JsonObject json, TextWriter output)
    {
        foreach (var rule in json["rules"]!.AsArray().OfType<JsonObject>())
        {
            output.WriteLine($"{rule["code"]}  {rule["severity"]?.ToString() ?? "varies",-7}  {rule["title"]}{(rule["formats"] is JsonArray formats ? $" ({string.Join(", ", formats.Select(f => f!.ToString()))})" : string.Empty)}");
            if (rule["help"] is { } help) output.WriteLine($"         {help}");
        }
    }
}
