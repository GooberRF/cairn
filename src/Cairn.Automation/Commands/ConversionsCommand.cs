namespace Cairn.Automation.Commands;

/// <summary><c>conversions</c>: what a file can be converted to.</summary>
public sealed class ConversionsCommand : ICommand
{
    public string Name => "conversions";

    public CommandResult Run(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var file = InputFiles.Open(context);
        var handler = context.Handlers.For(file);
        var conversions = handler?.Conversions(file) ?? [];
        var json = new JsonObject
        {
            ["name"] = file.Name,
            ["format"] = handler?.Id,
            ["total"] = conversions.Count,
            ["conversions"] = new JsonArray([.. conversions.Select(c => c.ToJson())]),
        };
        return new CommandResult(json, WriteText);
    }

    private static void WriteText(JsonObject json, TextWriter output)
    {
        var conversions = json["conversions"]!.AsArray().OfType<JsonObject>().ToList();
        if (conversions.Count == 0) output.WriteLine($"{TextOutput.Clean(json["name"]!.ToString())} converts to nothing in this build.");
        foreach (var conversion in conversions)
        {
            output.WriteLine($"{conversion["target"]}: {conversion["title"]}{(conversion["lossy"]!.GetValue<bool>() ? " (loses detail)" : string.Empty)}{(conversion["unavailable"] is { } why ? $" - unavailable: {why}" : string.Empty)}");
            foreach (var option in conversion["options"]!.AsArray().OfType<JsonObject>())
            {
                string choices = option["choices"] is JsonArray c ? $" One of {string.Join(", ", c.Select(v => v!.ToString()))}." : string.Empty;
                string range = (option["min"], option["max"]) switch
                {
                    ({ } min, { } max) when option["aboveMin"] is not null => $" Greater than {min.ToJsonString()} and at most {max.ToJsonString()}.",
                    ({ } min, { } max) => $" From {min.ToJsonString()} to {max.ToJsonString()}.",
                    ({ } min, null) => $" At least {min.ToJsonString()}.",
                    _ => string.Empty,
                };
                string fallback = option["default"] is { } d ? $" Default: {d.ToJsonString()}." : string.Empty;
                output.WriteLine($"  {option["name"]} ({option["type"]}{(option["many"] is null ? string.Empty : ", an array")}): {option["summary"]}{choices}{range}{fallback}");
            }
        }
    }
}
