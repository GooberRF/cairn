using System.Text;

namespace Cairn.Automation.Tests;

/// <summary>What crafted names and arguments do to the program's output and exit code.</summary>
public sealed class OutputSafetyTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    // Expected: TextOutput.Clean's own rule, "a crafted one must not break a line or steer the terminal", for every part
    // of a finding, also the id of a repair, which ends with the entry's name.
    [Theory]
    [InlineData("weapons\u001b[2J.tbl", "\u001b")]
    [InlineData("weapons\nerror  forged.tbl", "\nerror  forged")]
    public void The_id_of_a_repair_does_not_steer_the_terminal(string name, string raw)
    {
        // the header without its mark, which the table check offers to repair
        string path = _bench.Write("bad.vpp", CraftedPackfile(name, "#Primary Weapons\r\n\r\n$Name: \"a\r\n\r\n#End\r\n"u8.ToArray()));

        var json = _bench.Run("check", path, "--recursive", "--json", "--max-chars", "1000000");
        Assert.Contains(json.Json["findings"]!.AsArray(), f => f!["file"]!.ToString() == name && f["fixes"] is JsonArray { Count: > 0 });

        var text = _bench.Run("check", path, "--recursive", "--max-chars", "1000000");
        Assert.DoesNotContain(raw, text.Output, StringComparison.Ordinal);
    }

    /// <summary>A packfile whose one name the writer would refuse.</summary>
    private byte[] CraftedPackfile(string name, byte[] data)
    {
        byte[] bytes = File.ReadAllBytes(_bench.Packfile("plain.vpp", (new string('x', name.Length), data)));
        Encoding.Latin1.GetBytes(name).CopyTo(bytes, 2048);
        return bytes;
    }

    // Expected: exit code 2 (a wrong command line), as for every other malformed --edits value; 1 with "failed
    // unexpectedly" would say that the program is defective.
    [Theory]
    [InlineData("""[{"start":1,"start":2,"count":1,"lines":["x"]}]""")] // a key twice
    [InlineData("""[{"start":1,"count":1,"lines":["a\ud800b"]}]""")] // half of a character that takes two
    public void Edits_that_are_json_but_make_no_text_are_a_wrong_command_line(string edits)
    {
        string path = _bench.Write("a.tbl", "one\r\ntwo\r\n"u8.ToArray());
        var run = _bench.Run("write", path, "--force", "--edits", edits);
        Assert.DoesNotContain("unexpectedly", run.Error, StringComparison.Ordinal);
        Assert.Equal(ExitCodes.BadCommandLine, run.ExitCode);
        Assert.Equal("one\r\ntwo\r\n", File.ReadAllText(path));
    }

    // Expected: exit code 2 for --options as well.
    [Theory]
    [InlineData("""{"alpha":true,"alpha":false}""")]
    [InlineData("""{"a\ud800":1}""")]
    [InlineData("""{"format":"a\ud800","lods":["\ud800"]}""")]
    [InlineData("""{"scale":1e999}""")]
    [InlineData("[]")]
    [InlineData("null")]
    public void Options_that_are_json_but_mean_nothing_are_a_wrong_command_line(string options)
    {
        foreach (string[] made in new string[][] { [Samples.File("vfx", "Primitive_Box.vfx"), "glb"], [Samples.File("rfa", "sample_figure.v3c"), "gltf"], [Samples.File("atx", "wrong_size_32.tga"), "dds"] })
        {
            var run = _bench.Run("convert", made[0], "--to", made[1], "--options", options, "--out", _bench.File("out") + "/");
            Assert.DoesNotContain("unexpectedly", run.Error, StringComparison.Ordinal);
            Assert.True(run.ExitCode == ExitCodes.BadCommandLine, $"{made[1]}: {run.ExitCode} {run.Error}{run.Output}");
        }
    }

    [Fact]
    public void Every_error_is_one_json_object()
    {
        string table = _bench.Write("a.tbl", "one\r\n"u8.ToArray());
        string[][] runs =
        [
            ["write", table, "--edits", "[{", "--json"],
            ["write", table, "--edits", "[" + new string('[', 5000) + new string(']', 5000) + "]", "--json"],
            ["write", table, "--edits", "[]", "--if-hash", "zz", "--json"],
            ["write", table, "--text-file", "NUL", "--force", "--json"],
            ["write", table, "--text-file", _bench.File("none"), "--force", "--json"],
            ["convert", table, "--to", "png", "--options", "{", "--json"],
            ["convert", table, "--to", "no\nsuch\u001b[2J", "--json"],
            ["inspect", _bench.File("a\"\u001b.tbl"), "--json"],
            ["inspect", "\0", "--json"],
            ["inspect", "", "--json"],
            ["list", new string('x', 40000), "--json"],
            ["check", _bench.File("*?"), "--json"],
            ["fix", table, "--ids", "x@y", "--force", "--json"],
            ["nosuch", "--json"],
        ];
        foreach (string[] args in runs)
        {
            var run = _bench.Run(args);
            string shown = string.Join(' ', args.Select(a => a.Length > 60 ? a[..60] : a)) + " -> " + run.ExitCode + " " + run.Output + run.Error;
            Assert.True(run.ExitCode != 0, shown);
            Assert.True(JsonNode.Parse(run.Output) is JsonObject, shown);
            Assert.DoesNotContain("unexpectedly", run.Output + run.Error, StringComparison.Ordinal);
            Assert.DoesNotContain("   at Cairn", run.Output + run.Error, StringComparison.Ordinal);
            Assert.DoesNotContain("\u001b", run.Output + run.Error, StringComparison.Ordinal);
        }
        Assert.Equal("one\r\n", File.ReadAllText(table));
    }
}
