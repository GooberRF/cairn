using Cairn.Assets;

namespace Cairn.Automation.Tests;

/// <summary>What the tests of the clip, mesh and effect handlers share.</summary>
internal static class MeshClipVfxTestSupport
{
    /// <summary>The findings of <c>check --json</c>, as the program lists them.</summary>
    public static IReadOnlyList<JsonObject> Findings(this Workbench bench, string path, params string[] more)
    {
        var run = bench.Run(["check", path, "--json", "--max-chars", "10000000", .. more]);
        Assert.True(run.ExitCode == ExitCodes.Success, run.Error + run.Output);
        return [.. run.Json["findings"]!.AsArray().Select(f => f!.AsObject())];
    }

    /// <summary>A finding as "CODE severity message".</summary>
    public static string Line(JsonObject finding) => MediaTestSupport.Line(finding["code"]!.ToString(), finding["severity"]!.ToString(), finding["message"]!.ToString());

    /// <summary>The one finding with a code, or the first of several.</summary>
    public static JsonObject With(this IEnumerable<JsonObject> findings, string code) => findings.First(f => f["code"]!.ToString() == code);

    /// <summary>That <c>check</c> reports what the module's linter does, in the program's order.</summary>
    public static IReadOnlyList<JsonObject> AssertFindings(this Workbench bench, IEnumerable<string> expected, string path, params string[] more)
    {
        var found = bench.Findings(path, more);
        Assert.Equal(expected, found.Select(Line));
        return found;
    }

    /// <summary>The lookup the program makes for a loose file: its folder, the folders given, and no game.</summary>
    public static AssetResolver Resolver(string file, params string[] search) =>
        new(new AssetResolverOptions { DocumentFolder = Path.GetDirectoryName(file), SearchFolders = [.. search] });

    /// <summary>The samples with one of these extensions, wherever they are.</summary>
    public static IReadOnlyList<string> SampleFiles(params string[] extensions)
    {
        var files = Directory.GetFiles(Samples.Folder, "*", SearchOption.AllDirectories)
            .Where(f => extensions.Contains(Path.GetExtension(f).ToLowerInvariant())).Order(StringComparer.Ordinal).ToList();
        Assert.NotEmpty(files);
        return files;
    }

    /// <summary>
    /// A file cut short at many places and with bytes damaged (the same ones every time): each is read, or refused with a
    /// finding, by both commands, and never with an unexpected error.
    /// </summary>
    public static void AssertSurvivesDamage(this Workbench bench, byte[] good, string extension)
    {
        var random = new Random(20261226);
        var damaged = Enumerable.Range(0, 24).Select(i => good[..(good.Length * i / 24)]).ToList();
        for (int i = 0; i < 40; i++)
        {
            byte[] bytes = [.. good];
            int at = random.Next(bytes.Length), length = Math.Min(random.Next(1, 9), bytes.Length - at);
            bytes.AsSpan(at, length).Fill((byte)(i % 4 == 0 ? 0xFF : i % 4 == 1 ? 0x7F : i % 4 == 2 ? 0 : random.Next(256)));
            damaged.Add(bytes);
        }
        for (int i = 0; i < damaged.Count; i++)
        {
            string path = bench.Write($"damaged{i}{extension}", damaged[i]);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            foreach (var run in new[] { bench.Run("check", path, "--json"), bench.Run("inspect", path, "--json", "--detail", "full") })
            {
                Assert.True(run.ExitCode is ExitCodes.Success or ExitCodes.Failed, $"input {i}: exit {run.ExitCode} {run.Error}");
                string all = run.Output + run.Error;
                Assert.False(all.Contains("unexpectedly", StringComparison.Ordinal) || all.Contains("   at ", StringComparison.Ordinal) || all.Contains("CLI003", StringComparison.Ordinal), $"input {i}: {all}");
            }
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"input {i} took {watch.Elapsed}");
        }
    }
}
