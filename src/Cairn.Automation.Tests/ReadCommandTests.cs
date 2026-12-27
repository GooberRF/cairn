using System.Security.Cryptography;
using System.Text;
using Cairn.Atx.Workspace;
using Cairn.Tbl.Text;

namespace Cairn.Automation.Tests;

/// <summary><c>read</c>: the text, its lines and its facts.</summary>
public sealed class ReadCommandTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    private static List<string> Lines(JsonObject json) => [.. json["lines"]!.AsArray().Select(l => l!["text"]!.GetValue<string>())];

    [Theory]
    [InlineData("\r\n", "CRLF")]
    [InlineData("\n", "LF")]
    [InlineData("\r", "CR")]
    public void The_text_is_what_the_module_decodes(string newLine, string name)
    {
        byte[] bytes = [.. "#Ammo\n$Name: \"caf"u8, 0xE9, .. "\" // "u8, 0x80, .. "\n\t$X: 1\n"u8];
        bytes = Encoding.Latin1.GetBytes(Encoding.Latin1.GetString(bytes).Replace("\n", newLine, StringComparison.Ordinal));
        string path = _bench.Write("ammo.tbl", bytes);
        var decoded = TblTextFiles.Decode(bytes);
        var json = _bench.Run("read", path, "--json").Json;

        Assert.Equal(decoded.Text, string.Join(newLine, Lines(json)));
        Assert.Contains("caf\u00E9\" // \u20AC", decoded.Text);
        Assert.Equal(decoded.EncodingName, json["encoding"]!.ToString());
        Assert.Equal(name, json["newLine"]!.ToString());
        Assert.Null(json["mixedNewLines"]);
        // the text after the last line ending is a line too, as in the editor
        Assert.Equal(4, json["total"]!.GetValue<int>());
        Assert.Equal([1, 2, 3, 4], json["lines"]!.AsArray().Select(l => l!["line"]!.GetValue<int>()));
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), json["sha256"]!.ToString());
        Assert.Equal(json["sha256"]!.ToString(), _bench.Run("check", path, "--json").Json["sha256"]!.ToString());
    }

    [Fact]
    public void An_animated_texture_reads_the_same_way()
    {
        byte[] bytes = [.. "[[frame]]\nfile = \"caf"u8, 0xE9, .. ".tga\"\r\n"u8];
        var json = _bench.Run("read", _bench.Write("a.atx", bytes), "--json").Json;
        Assert.Equal("atx", json["format"]!.ToString());
        Assert.Equal("ANSI (Windows-1252)", json["encoding"]!.ToString());
        Assert.True(json["mixedNewLines"]!.GetValue<bool>());
        Assert.Equal(["[[frame]]", "file = \"caf\u00E9.tga\"", ""], Lines(json));

        string sample = Samples.File("atx", "hazard_strip.atx");
        Assert.Equal(AtxTextFiles.Read(sample).Text.ReplaceLineEndings("\n"), string.Join('\n', Lines(_bench.Run("read", sample, "--json").Json)));
    }

    [Fact]
    public void A_part_is_numbered_as_in_the_whole()
    {
        string path = Samples.File("tbl", "weapons.tbl");
        var whole = Lines(_bench.Run("read", path, "--json").Json);
        var part = _bench.Run("read", path, "--start", "5", "--count", "3", "--json").Json;
        Assert.Equal(whole.Skip(4).Take(3), Lines(part));
        Assert.Equal([5, 6, 7], part["lines"]!.AsArray().Select(l => l!["line"]!.GetValue<int>()));
        Assert.Equal(whole.Count, part["total"]!.GetValue<int>());

        string text = _bench.Run("read", path, "--start", "5", "--count", "3").Output;
        Assert.StartsWith("    5  #Primary Weapons\n    6\n    7  $Name:", text);
        Assert.Contains($"Lines 5-7 of {whole.Count}.", text);
        // more than there is gives what there is; a start past the end is a mistake
        Assert.Single(Lines(_bench.Run("read", path, "--start", $"{whole.Count}", "--count", "2147483647", "--json").Json));
        var past = _bench.Run("read", path, "--start", $"{whole.Count + 1}");
        Assert.Equal(ExitCodes.BadCommandLine, past.ExitCode);
        Assert.Contains($"has {whole.Count} lines", past.Error);
    }

    [Fact]
    public void An_entry_of_a_packfile_is_read()
    {
        string pack = _bench.SamplePackfile();
        var json = _bench.Run("read", pack, "--entry", "hazard_strip_00.tga");
        Assert.Equal(ExitCodes.Failed, json.ExitCode);
        string table = _bench.Packfile("mod.vpp", ("weapons.tbl", Samples.Read("tbl", "weapons.tbl")));
        var entry = _bench.Run("read", table, "--entry", "weapons.tbl", "--json").Json;
        var loose = _bench.Run("read", Samples.File("tbl", "weapons.tbl"), "--json").Json;
        Assert.Equal("weapons.tbl", entry["entry"]!.ToString());
        Assert.Equal(Lines(loose), Lines(entry));
        Assert.Equal(loose["sha256"]!.ToString(), entry["sha256"]!.ToString());
    }

    [Fact]
    public void Other_files_are_refused()
    {
        var run = _bench.Run("read", Samples.File("atx", "hazard_strip_00.tga"));
        Assert.Equal(ExitCodes.Failed, run.ExitCode);
        Assert.Contains("not a table (.tbl) or an animated texture (.atx)", run.Error);
        Assert.Empty(run.Output);
        Assert.Equal(ExitCodes.Failed, _bench.Run("read", _bench.Write("notes.txt", "text"u8.ToArray())).ExitCode);
    }

    [Fact]
    public void A_long_file_is_cut_and_says_how_to_go_on()
    {
        string path = _bench.Write("credits.tbl", Encoding.ASCII.GetBytes(string.Concat(Enumerable.Range(1, 5000).Select(i => $"line {i}\r\n"))));
        var json = _bench.Run("read", path, "--json").Json;
        Assert.True(json["truncated"]!.GetValue<bool>());
        Assert.Equal(5001, json["total"]!.GetValue<int>());
        Assert.Contains("--start", json["hint"]!.ToString());
        int kept = Lines(json).Count;
        Assert.Contains($"Lines 1-{kept} of 5001.", _bench.Run("read", path).Output);
        Assert.Equal($"line {kept + 1}", Lines(_bench.Run("read", path, "--start", $"{kept + 1}", "--count", "1", "--json").Json)[0]);
    }

    [Fact]
    public void Every_handler_with_text_reads_it()
    {
        Assert.All(HandlerRegistry.Default.All, h => Assert.Equal(h is ITextHandler, h.Capabilities.HasFlag(FormatCapabilities.Text)));
        Assert.Equal(["atx", "tbl"], HandlerRegistry.Default.All.OfType<ITextHandler>().Select(h => h.Id).Order());
    }
}
