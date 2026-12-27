using System.Globalization;

namespace Cairn.Automation.Tests;

/// <summary>What the tests of the font, bitmap, sound and image handlers share.</summary>
internal static class MediaTestSupport
{
    /// <summary>A finding as "CODE severity message", with its location in brackets when it has one.</summary>
    public static string[] Found(this Workbench bench, string path, params string[] more)
    {
        var run = bench.Run(["check", path, "--json", "--max-chars", "10000000", .. more]);
        Assert.True(run.ExitCode == ExitCodes.Success, run.Error + run.Output);
        return [.. run.Json["findings"]!.AsArray().Select(f => Line(f!["code"]!.ToString(), f["severity"]!.ToString(), f["message"]!.ToString(), (f["location"] as JsonObject)?.First().Value!.ToString()))];
    }

    public static string Line(string code, string severity, string message, string? at = null) => $"{code} {severity} {message}{(at is null ? "" : $" [{at}]")}";

    /// <summary>What a module's own checker said, in the order <c>check</c> lists it: the worst first.</summary>
    public static string[] Expected<T>(IEnumerable<T> problems, Func<T, (string Code, string Severity, string Message, int? At)> map) =>
        [.. problems.Select(map).Select(p => p with { Severity = p.Severity == "Information" ? "info" : p.Severity.ToLowerInvariant() })
            .OrderBy(p => p.Severity switch { "error" => 0, "warning" => 1, _ => 2 })
            .Select(p => Line(p.Code, p.Severity, p.Message, p.At?.ToString(CultureInfo.InvariantCulture)))];

    /// <summary>The details <c>inspect</c> gives.</summary>
    public static JsonObject Details(this Workbench bench, string path, string detail, params string[] more)
    {
        var run = bench.Run(["inspect", path, "--detail", detail, "--json", "--max-chars", "10000000", .. more]);
        Assert.True(run.ExitCode == ExitCodes.Success, run.Error);
        return run.Json["details"]!.AsObject();
    }

    /// <summary>That a file is refused by both commands in a sentence: a finding of <c>check</c> and an error of <c>inspect</c>.</summary>
    public static void AssertRefused(this Workbench bench, string path, string code, string says)
    {
        Assert.Contains(bench.Found(path), f => f.StartsWith(code + " error", StringComparison.Ordinal) && f.Contains(says, StringComparison.Ordinal));
        var run = bench.Run("inspect", path);
        Assert.Equal(ExitCodes.Failed, run.ExitCode);
        Assert.Contains(says, run.Error);
        Assert.DoesNotContain("unexpectedly", run.Error);
        Assert.DoesNotContain("   at ", run.Error);
    }

    /// <summary>That what the commands print does not depend on the culture of the thread.</summary>
    public static void AssertSameInEveryCulture(this Workbench bench, string path)
    {
        string[] Run(string culture)
        {
            var before = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            try
            {
                return [.. new[] { "check", "inspect" }.SelectMany(c => new[] { bench.Run(c, path).Output, bench.Run(c, path, "--json").Output }),
                    bench.Run("inspect", path, "--detail", "full").Output, bench.Run("list", path).Output];
            }
            finally { CultureInfo.CurrentCulture = before; }
        }
        Assert.Equal(Run("en-US"), Run("de-DE"));
    }

    /// <summary>That every code a module's source names is among the rules, and none besides.</summary>
    public static void AssertRulesCover(IFormatHandler handler, string pattern, params string[] sources)
    {
        string root = Path.GetDirectoryName(Samples.Folder)!;
        var inCode = sources.Select(s => Path.Combine(root, s))
            .SelectMany(s => Directory.Exists(s) ? Directory.GetFiles(s, "*.cs", SearchOption.AllDirectories) : [s])
            .SelectMany(f => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), $"\"({pattern})\"").Select(m => m.Groups[1].Value))
            .Distinct().Order(StringComparer.Ordinal);
        Assert.Equal(inCode, handler.Rules.Select(r => r.Code).Where(c => System.Text.RegularExpressions.Regex.IsMatch(c, $"^{pattern}$")).Order(StringComparer.Ordinal));
        Assert.All(handler.Rules, r => Assert.NotEqual(r.Code, r.Title));
    }
}
