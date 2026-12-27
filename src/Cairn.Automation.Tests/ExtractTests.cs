using System.Globalization;
using System.Text;
using Cairn.Automation.Writing;

namespace Cairn.Automation.Tests;

/// <summary><c>extract</c>: entries land under their own names or not at all.</summary>
public sealed class ExtractTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    private string Out => _bench.File("out");

    private CliRun Extract(string pack, params string[] more) => _bench.Run(["extract", pack, "--out", Out, "--json", "--max-chars", "10000000", .. more]);

    private static string[] Names(string folder) => Directory.Exists(folder) ? [.. Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(folder, f)).Order(StringComparer.Ordinal)] : [];

    /// <summary>What a refused run says: with --json it is an object on standard output.</summary>
    private static string Refusal(CliRun run) => run.Json["error"]!["message"]!.ToString();

    private static string[] Codes(JsonObject json) => [.. json["findings"]!.AsArray().Select(f => f!["code"]!.ToString())];

    [Fact]
    public void Entries_are_written_as_they_are()
    {
        string pack = _bench.SamplePackfile();
        var run = Extract(pack, "--entries", "HAZARD_strip_00.tga", "--entries", "sample_figure.v3c");
        Assert.Equal(ExitCodes.Success, run.ExitCode);
        Assert.Equal(["hazard_strip_00.tga", "sample_figure.v3c"], Names(Out));
        Assert.Equal(Samples.Read("atx", "hazard_strip_00.tga"), File.ReadAllBytes(Path.Combine(Out, "hazard_strip_00.tga")));
        Assert.Equal((2, 6), ((int)run.Json["total"]!, (int)run.Json["entries"]!));
        Assert.Empty(Codes(run.Json));
        // an entry without content is a file without content
        Assert.Equal(ExitCodes.Success, Extract(pack, "--filter", "*.wav").ExitCode);
        Assert.Empty(File.ReadAllBytes(Path.Combine(Out, "empty.wav")));
    }

    [Fact]
    public void A_filter_or_names_choose_the_entries()
    {
        string pack = _bench.SamplePackfile();
        Assert.Equal(["hazard_strip_00.tga"], Extract(pack, "--filter", "*.TGA", "--dry-run").Json["files"]!.AsArray().Select(f => Path.GetFileName(f!["path"]!.ToString())));
        Assert.Equal(["sample_figure.v3c"], Extract(pack, "--filter", "figure", "--dry-run").Json["files"]!.AsArray().Select(f => Path.GetFileName(f!["path"]!.ToString())));
        Assert.Equal(5, (int)Extract(pack, "--filter", "*", "--dry-run").Json["total"]!);
        foreach (var (exit, says, args) in ((int, string, string[])[])
        [
            (ExitCodes.BadCommandLine, "--filter * takes all", []),
            (ExitCodes.BadCommandLine, "not with both", ["--filter", "*", "--entries", "notes.txt"]),
            (ExitCodes.FileError, "no entry named 'gone.tga', 'lost.tga'", ["--entries", "notes.txt", "--entries", "gone.tga", "--entries", "lost.tga"]),
            (ExitCodes.Failed, "matches '*.zip'", ["--filter", "*.zip"]),
        ])
        {
            var run = Extract(pack, args);
            Assert.Equal(exit, run.ExitCode);
            Assert.Contains(says, Refusal(run));
        }
        Assert.Empty(Names(Out));
        Assert.Equal(ExitCodes.Failed, Extract(_bench.Write("text.txt", "text"u8.ToArray()), "--filter", "*").ExitCode);
        Assert.Equal(ExitCodes.Failed, Extract(_bench.Packfile("none.vpp"), "--filter", "*").ExitCode);
    }

    [Theory]
    [InlineData("..\\up.txt", "path")]
    [InlineData("../up.txt", "path")]
    [InlineData("sub/b.txt", "path")]
    [InlineData("\\root.txt", "path")]
    [InlineData("..", "folder")]
    [InlineData("C:\\up.txt", "path")]
    [InlineData("C:up.txt", "colon")]
    [InlineData("a.txt:hidden", "colon")]
    [InlineData("CON", "device")]
    [InlineData("nul.txt", "device")]
    [InlineData("com1.tga", "device")]
    [InlineData("LPT9.a.b", "device")]
    [InlineData("dot.txt.", "dot or a space")]
    [InlineData("space.txt ", "dot or a space")]
    [InlineData("what?.txt", "character")]
    [InlineData("a|b.txt", "character")]
    [InlineData("bell\u0007.txt", "character")]
    public void A_name_that_is_no_plain_file_name_is_reported_and_not_written(string name, string says)
    {
        Assert.Contains(says, SafeNames.Problem(name));
        // the packfile writer refuses most of these, so the name goes into the second entry of the table afterwards
        string pack = _bench.Packfile("bad.vpp", ("good.txt", "good"u8.ToArray()), ("placeholder", "bad"u8.ToArray()));
        byte[] bytes = File.ReadAllBytes(pack);
        var field = bytes.AsSpan(2048 + 64, 60);
        Assert.True(field.StartsWith("placeholder"u8));
        field.Clear();
        Encoding.Latin1.GetBytes(name, field);
        File.WriteAllBytes(pack, bytes);
        var before = Names(_bench.Folder);
        var run = Extract(pack, "--filter", "*");
        Assert.Equal(ExitCodes.Failed, run.ExitCode);
        Assert.Equal(["good.txt"], Names(Out));
        Assert.Equal(before.Append(Path.Combine("out", "good.txt")).Order(StringComparer.Ordinal), Names(_bench.Folder));
        var finding = Assert.Single(run.Json["findings"]!.AsArray())!;
        Assert.Equal(("CLI020", "error"), (finding["code"]!.ToString(), finding["severity"]!.ToString()));
        Assert.Contains(says, finding["message"]!.ToString());
    }

    [Theory]
    [InlineData("rock02.tga")]
    [InlineData("console.txt")]
    [InlineData("com10.txt")]
    [InlineData(".hidden")]
    [InlineData("a b..c.txt")]
    [InlineData("caf\u00E9.txt")]
    public void A_plain_name_is_fine(string name) => Assert.Null(SafeNames.Problem(name));

    [Fact]
    public void Of_two_entries_with_a_name_the_last_is_written_and_said()
    {
        var run = Extract(_bench.SamplePackfile(), "--entries", "weapons.tbl");
        Assert.Equal(ExitCodes.Success, run.ExitCode);
        Assert.Equal("another", File.ReadAllText(Path.Combine(Out, "WEAPONS.TBL")));
        Assert.Single(Names(Out));
        Assert.Equal(["CLI021"], Codes(run.Json));
        Assert.Contains("the game uses the last one", run.Json["findings"]![0]!["message"]!.ToString());
    }

    [Fact]
    public void Two_entries_that_are_one_file_in_a_folder_are_not_extracted_together_by_name()
    {
        // a packfile tells these apart, Windows does not
        string pack = _bench.Packfile("a.vpp", ("\u00DCber.txt", "first"u8.ToArray()), ("\u00FCber.txt", "second"u8.ToArray()));
        var run = Extract(pack, "--entries", "\u00FCber.txt", "--entries", "\u00DCber.txt");
        Assert.Equal(ExitCodes.BadCommandLine, run.ExitCode);
        Assert.False(Directory.Exists(Out));
        // nor by a filter, which would take one for a copy of the other
        run = Extract(pack, "--filter", "*.txt");
        Assert.Equal(ExitCodes.BadCommandLine, run.ExitCode);
        Assert.Contains("one file in a folder", Refusal(run));
        Assert.False(Directory.Exists(Out));
    }

    [Fact]
    public void Nothing_is_written_when_it_would_replace_a_file_or_pass_the_cap()
    {
        string pack = _bench.SamplePackfile(), mine = _bench.Write("out/notes.txt", "mine"u8.ToArray());
        var refused = Extract(pack, "--filter", "*");
        Assert.Equal(ExitCodes.FileError, refused.ExitCode);
        Assert.Contains("--overwrite", Refusal(refused));
        Assert.Equal(["notes.txt"], Names(Out));
        var capped = Extract(pack, "--filter", "*", "--overwrite", "--max-output-bytes", "100");
        Assert.Equal(ExitCodes.Failed, capped.ExitCode);
        Assert.Contains("--max-output-bytes", Refusal(capped));
        Assert.Equal("mine", File.ReadAllText(mine));
        var dry = Extract(pack, "--filter", "*", "--overwrite", "--dry-run");
        Assert.Equal("mine", File.ReadAllText(mine));
        Assert.Equal(["notes.txt"], Names(Out));
        var real = Extract(pack, "--filter", "*", "--overwrite");
        Assert.Equal(dry.Json["files"]!.ToJsonString(), real.Json["files"]!.ToJsonString());
        Assert.Equal("not loaded", File.ReadAllText(mine));
        Assert.Equal(5, Names(Out).Length);
    }

    [Fact]
    public void The_packfile_itself_is_not_written_over()
    {
        string pack = _bench.Packfile("self.vpp", ("self.vpp", "x"u8.ToArray()));
        byte[] before = File.ReadAllBytes(pack);
        var run = _bench.Run("extract", pack, "--filter", "*", "--out", _bench.Folder, "--overwrite");
        Assert.Equal(ExitCodes.FileError, run.ExitCode);
        Assert.Contains("is the source", run.Error);
        Assert.Equal(before, File.ReadAllBytes(pack));
        Assert.Contains("is a file", _bench.Run("extract", pack, "--filter", "*", "--out", pack).Error);
    }

    [Fact]
    public void A_packfile_in_a_packfile_is_extracted_first()
    {
        string outer = _bench.Packfile("outer.vpp", ("inner.vpp", File.ReadAllBytes(_bench.SamplePackfile())));
        Assert.Equal(ExitCodes.Success, Extract(outer, "--entries", "inner.vpp").ExitCode);
        var run = _bench.Run("extract", Path.Combine(Out, "inner.vpp"), "--entries", "notes.txt", "--out", _bench.File("second"));
        Assert.Equal(ExitCodes.Success, run.ExitCode);
        Assert.Equal("not loaded", File.ReadAllText(_bench.File("second/notes.txt")));
    }

    [Fact]
    public void A_damaged_packfile_ends_cleanly()
    {
        byte[] good = File.ReadAllBytes(_bench.SamplePackfile());
        var random = new Random(20261227);
        for (int i = 0; i < 40; i++)
        {
            byte[] bytes = i < 12 ? good[..(good.Length * i / 12)] : [.. good];
            // the header, then the entry table
            if (i >= 12) bytes.AsSpan(i % 2 == 0 ? random.Next(16) : 2048 + random.Next(380), 4).Fill((byte)(i % 3 == 0 ? 0xFF : random.Next(256)));
            string folder = _bench.File("damaged" + i);
            var run = _bench.Run("extract", _bench.Write("damaged.vpp", bytes), "--filter", "*", "--out", folder, "--max-output-bytes", "10000000");
            Assert.True(run.ExitCode is ExitCodes.Success or ExitCodes.Failed, $"input {i}: exit {run.ExitCode} {run.Error}");
            Assert.False(run.Error.Contains("unexpectedly", StringComparison.Ordinal) || run.Error.Contains("   at ", StringComparison.Ordinal), $"input {i}: {run.Error}");
        }
    }

    [Fact]
    public void Output_is_the_same_in_every_culture()
    {
        string pack = _bench.Packfile("mixed.vpp", ("a.txt", new byte[5000]), ("A.TXT", new byte[6000]), ("con.txt", [1]));
        string Run(string culture)
        {
            var before = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            try
            {
                var all = new StringBuilder();
                all.Append(_bench.Run("extract", pack, "--filter", "*", "--out", Out, "--dry-run").Output);
                all.Append(Extract(pack, "--filter", "*", "--dry-run").Output);
                return all.Append(Extract(pack, "--filter", "*", "--max-output-bytes", "2000").Output).ToString();
            }
            finally { CultureInfo.CurrentCulture = before; }
        }
        string english = Run("en-US");
        Assert.Equal(english, Run("de-DE"));
        Assert.Contains("6,000 bytes", english);
    }
}
