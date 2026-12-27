namespace Cairn.Automation.Findings;

/// <summary>How serious a finding is, from least to most.</summary>
public enum Severity
{
    Info,
    Warning,
    Error,
}

/// <summary>The names of <see cref="Severity"/> and the mapping from the modules' own severity types.</summary>
public static class Severities
{
    /// <summary>"info", "warning" or "error".</summary>
    public static string ToText(this Severity severity) => severity switch
    {
        Severity.Error => "error",
        Severity.Warning => "warning",
        _ => "info",
    };

    /// <summary>
    /// A module's severity as one of the three. The modules' types order and name them differently ("Info",
    /// "Information"), so they are matched by name, never by number.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The name is none of those the modules use.</exception>
    public static Severity From<T>(T severity) where T : struct, Enum => Parse(severity.ToString());

    /// <summary>Reads "info", "information", "note", "warning" or "error", ignoring case.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Any other text.</exception>
    public static Severity Parse(string text) => text.ToLowerInvariant() switch
    {
        "error" => Severity.Error,
        "warning" => Severity.Warning,
        "info" or "information" or "note" => Severity.Info,
        _ => throw new ArgumentOutOfRangeException(nameof(text), text, "Not a severity."),
    };
}
