using System.Collections;
using System.Diagnostics;
using System.Reflection;

namespace Cairn.Automation.Tests;

/// <summary>
/// A file of every kind the program converts, cut short and damaged, through every command that reads it and every
/// conversion it has. Each run ends soon, takes no memory out of proportion, and says success or a plain refusal; never
/// "failed unexpectedly". The environment variable CAIRN_DAMAGE_ROUNDS sets how many damaged copies of each are tried.
/// </summary>
public sealed class DamagedFileTests : IDisposable
{
    private const long MaxAllocated = 2L << 30;

    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    /// <summary>The file kinds <see cref="WindowConversionsTests"/> has, with samples for some it has by name only.</summary>
    private static List<(string Name, byte[] Data)> Kinds()
    {
        var kinds = ((IEnumerable)typeof(WindowConversionsTests).GetProperty("Kinds", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!).Cast<(string Name, byte[] Data)>().Where(k => k.Data.Length > 0).ToList();
        kinds.Add(("a.dds", Samples.Read("atx", "dxt_pulse_00.dds")));
        kinds.Add(("a.tbl", Samples.Read("tbl", "weapons.tbl")));
        kinds.Add(("a.atx", Samples.Read("atx", "hazard_strip.atx")));
        return kinds;
    }

    public static TheoryData<string> Names() => [.. Kinds().Select(k => k.Name)];

    private static int Rounds => int.TryParse(Environment.GetEnvironmentVariable("CAIRN_DAMAGE_ROUNDS"), out int n) ? n : 40;

    [Theory]
    [MemberData(nameof(Names))]
    public void A_damaged_file_ends_every_command_plainly(string name)
    {
        byte[] good = Kinds().First(k => k.Name == name).Data;
        string whole = _bench.Write("good/" + name, good);
        string[] targets = [.. (_bench.Run("conversions", whole, "--json", "--max-chars", "1000000").Json["conversions"]?.AsArray() ?? []).Select(c => c!["target"]!.ToString()).Distinct()];
        var random = new Random(name.Sum(c => c));
        var problems = new SortedDictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < Rounds; i++)
        {
            byte[] bytes = i % 4 == 0 ? good[..random.Next(good.Length)] : [.. good];
            for (int edit = random.Next(1, 4); i % 4 != 0 && edit > 0; edit--)
            {
                // most fields that count something are near the start, or near another one
                int at = random.Next(3) == 0 ? random.Next(good.Length) : random.Next(Math.Min(good.Length, 256));
                byte[] value = random.Next(6) switch
                {
                    0 => [0xFF, 0xFF, 0xFF, 0xFF], 1 => [0xFF, 0xFF, 0xFF, 0x7F], 2 => [0, 0, 0, 0], 3 => [0, 0, 0, 0x10], 4 => [0xFF, 0xFF], _ => [(byte)random.Next(256)],
                };
                value.AsSpan(0, Math.Min(value.Length, bytes.Length - at)).CopyTo(bytes.AsSpan(at));
            }
            string path = _bench.Write("bad/" + name, bytes);
            List<string[]> runs = [["inspect", path, "--detail", "full", "--json"], ["check", path, "--json"], ["conversions", path, "--json"],
                .. targets.Select(t => (string[])["convert", path, "--to", t, "--out", _bench.File("out") + "/", "--dry-run", "--json"])];
            foreach (string[] args in runs)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                var watch = Stopwatch.StartNew();
                var run = _bench.Run(args);
                long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                string all = run.Output + run.Error, what = args[0] == "convert" ? "convert to " + args[3] : args[0];
                if (all.Contains("unexpectedly", StringComparison.Ordinal) || all.Contains("CLI003", StringComparison.Ordinal))
                    problems.TryAdd($"{what}: unexpected", $"round {i}: {all[..Math.Min(all.Length, 500)]}");
                // damage can make it a file of another kind, which has other targets
                bool other = run.ExitCode == ExitCodes.BadCommandLine && all.Contains("does not convert to", StringComparison.Ordinal);
                if (!other && run.ExitCode is not (ExitCodes.Success or ExitCodes.Failed)) problems.TryAdd($"{what}: exit {run.ExitCode}", $"round {i}: {all[..Math.Min(all.Length, 500)]}");
                if (allocated > MaxAllocated) problems.TryAdd($"{what}: memory", $"round {i}: {allocated >> 20} MB for a file of {bytes.Length} bytes");
                if (watch.Elapsed.TotalSeconds > 20) problems.TryAdd($"{what}: time", $"round {i}: {watch.Elapsed.TotalSeconds:0} s for a file of {bytes.Length} bytes");
            }
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems.Select(p => p.Key + " - " + p.Value)));
    }
}
