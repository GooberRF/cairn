using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Cairn.Atx.Workspace;
using Cairn.Vfx.Rfe;

namespace Cairn.Automation.Tests;

/// <summary>Commands agree with each other, with their help and with the window.</summary>
public sealed class CommandConsistencyTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    // Expected: "rules [code]" gives title, severity and help of every rule, also of those only a conversion reports
    // (RFE001-RFE003).
    [Fact]
    public void Every_code_an_effect_conversion_reports_is_explained_by_rules()
    {
        string path = _bench.Write("blast.rfe", SyntheticRfe.Write(SyntheticRfe.Sample()));
        var run = _bench.Run("convert", path, "--to", "vfx", "--out", _bench.File("out"), "--dry-run", "--json");
        string[] codes = [.. run.Json["findings"]!.AsArray().Select(f => f!["code"]!.ToString()).Distinct()];
        Assert.NotEmpty(codes);
        Assert.DoesNotContain(codes, c => _bench.Run("rules", c, "--json").ExitCode != ExitCodes.Success);
    }

    // Expected: SoundHandler.Claim's own rule, content is recognised whatever the name, as for .wav, .ogg and .aif. The mark
    // of a FastTracker 2 module is 17 bytes ("Extended Module: "), longer than the others.
    [Fact]
    public void A_module_under_another_name_is_recognised_as_a_wave_is()
    {
        byte[] module = [.. "Extended Module: "u8, .. new byte[400]];
        byte[] wave = [.. "RIFF"u8, 36, 0, 0, 0, .. "WAVEfmt "u8, .. new byte[28]];
        string Format(string name, byte[] bytes)
        {
            var file = FileInput.FromDisk(_bench.Write(name, bytes));
            return HandlerRegistry.Default.For(file)?.Id ?? "none";
        }
        Assert.Equal("sound", Format("wave.dat", wave));
        Assert.Equal("sound", Format("song.dat", module));
    }

    // Expected: CLI001 says "the file is damaged, cut short, or not what its name says". A packfile inside a packfile is
    // none of these: it was not looked into, which is a note or a finding of its own, not an error in the file.
    [Fact]
    public void A_sound_packfile_inside_a_packfile_is_not_called_damaged()
    {
        byte[] inner = File.ReadAllBytes(_bench.Packfile("inner.vpp", ("a.tga", Samples.Read("atx", "hazard_strip_00.tga"))));
        Assert.Empty(_bench.Run("check", _bench.File("inner.vpp"), "--json").Json["findings"]!.AsArray());
        string outer = _bench.Packfile("outer.vpp", ("inner.vpp", inner));
        var run = _bench.Run("check", outer, "--recursive", "--json");
        Assert.DoesNotContain(run.Json["findings"]!.AsArray(), f => f!["code"]!.ToString() == "CLI001");
    }

    // Expected: refused as a wrong command line, as "rules ZZZ999" refuses it. A mistyped code would otherwise look like a
    // clean mod, also to a script that relies on --fail-on.
    [Fact]
    public void A_code_that_no_rule_has_is_refused_by_check()
    {
        string path = _bench.Write("broken.atx", Samples.Read("atx", "broken_example.atx"));
        Assert.Equal(ExitCodes.FindingsFound, _bench.Run("check", path, "--codes", "ATX005", "--fail-on", "error").ExitCode);
        Assert.NotEqual(ExitCodes.Success, _bench.Run("check", path, "--codes", "ATX0O5", "--fail-on", "error").ExitCode);
    }

    // Expected: the same warning extract and a batch conversion give (CLI021) when the packfile holds the name twice.
    [Fact]
    public void Converting_one_of_two_entries_with_a_name_says_so()
    {
        byte[] image = Samples.Read("atx", "hazard_strip_00.tga");
        string path = _bench.Packfile("twice.vpp", ("a.tga", image), ("A.TGA", image));
        string Convert(string choice)
        {
            var run = _bench.Run("convert", path, "--to", "dds", "--out", _bench.File("out"), "--dry-run", choice, "a.tga");
            Assert.Equal(ExitCodes.Success, run.ExitCode);
            return run.Output;
        }
        Assert.Contains("CLI021", Convert("--entries"), StringComparison.Ordinal);
        Assert.Contains("CLI021", Convert("--entry"), StringComparison.Ordinal);
    }

    // Expected: the help of write, "keeping its encoding and newline style". An .atx is always saved as UTF-8, as the window
    // does; either the help says so or the encoding is kept.
    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-16")]
    public void Write_keeps_the_encoding_of_an_animated_texture_or_the_help_says_that_it_does_not(string encoding)
    {
        var marked = Encoding.GetEncoding(encoding);
        string text = Encoding.UTF8.GetString(Samples.Read("atx", "hazard_strip.atx"));
        string path = _bench.Write("strip.atx", [.. marked.GetPreamble(), .. marked.GetBytes(text)]);
        string Encoded() => _bench.Run("read", path, "--json").Json["encoding"]!.ToString();
        string before = Encoded();
        var run = _bench.Run("write", path, "--force", "--edits", """[{"start":1,"count":0,"lines":["# a comment"]}]""");
        Assert.Equal(ExitCodes.Success, run.ExitCode);

        string help = _bench.Run("help", "write").Output;
        bool promised = Regex.Replace(help, @"\s+", " ").Contains("keeping its encoding", StringComparison.Ordinal) && !help.Contains("UTF-8 without", StringComparison.Ordinal);
        Assert.True(!promised || Encoded() == before, $"The file was {before} and is {Encoded()}; the help says that the encoding is kept.");
    }

    // Expected: the text the window shows (AtxTextFiles.Decode under the user's culture), although the program itself runs
    // under the invariant culture, whose ANSI code page is 1252.
    [Fact]
    public void An_ANSI_animated_texture_reads_as_in_the_window()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            byte[] bytes = [.. "# "u8, 0xCF, 0xF0, 0xE8, 0xE2, 0xE5, 0xF2, .. "\r\n"u8, .. Samples.Read("atx", "hazard_strip.atx")];
            string window = AtxTextFiles.Decode(bytes).Text.Split('\r', '\n')[0];
            Assert.Equal("# Привет", window);
            Assert.Contains(window, _bench.Run("read", _bench.Write("cyrillic.atx", bytes), "--count", "1").Output, StringComparison.Ordinal);
        }
        finally { CultureInfo.CurrentCulture = culture; }
    }

    // Expected: text and --json carry the same facts. The JSON result names the packfile, so the text does too, as findings
    // do ("outer.vpp/bad.vf"); two files of one name would otherwise read the same.
    [Fact]
    public void A_batch_says_in_text_which_packfile_a_failed_entry_is_in()
    {
        byte[] font = [.. "VFNT"u8, 255, 255, 255, 255, .. new byte[16]];
        _bench.Write("mod/bad.vf", font);
        _bench.Packfile("mod/outer.vpp", ("bad.vf", font));
        string[] args = ["convert", _bench.File("mod"), "--recursive", "--filter", "*.vf", "--to", "png", "--out", _bench.File("out"), "--dry-run"];
        Assert.Contains(_bench.Run([.. args, "--json"]).Json["results"]!.AsArray(), r => r!["archive"]?.ToString().EndsWith("outer.vpp", StringComparison.Ordinal) == true);
        Assert.Contains("outer.vpp", _bench.Run(args).Output, StringComparison.Ordinal);
    }

    // Expected: every argument the catalog lists for a command works. help is never cut, on purpose (CatalogTests), so it
    // should not take --max-chars, or not list it.
    [Fact]
    public void An_argument_that_help_lists_for_itself_has_an_effect()
    {
        string all = _bench.Run("help", "--json").Output;
        var cut = _bench.Run("help", "--json", "--max-chars", "1000");
        bool listed = _bench.Run("help", "help").Output.Contains("--max-chars", StringComparison.Ordinal);
        Assert.False(listed && cut.Output == all, "help lists --max-chars, takes it, and prints the same.");
    }

    // Expected: the keys of a JSON object have no order (RFC 8259), so the same options give the same files.
    [Fact]
    public void The_order_of_conversion_options_does_not_matter()
    {
        string path = _bench.Write("figure.v3c", Samples.Read("rfa", "sample_figure.v3c"));
        string Convert(string options, string folder)
        {
            var run = _bench.Run("convert", path, "--to", "obj", "--out", _bench.File(folder), "--options", options);
            return run.ExitCode == ExitCodes.Success ? File.ReadAllText(Directory.GetFiles(_bench.File(folder), "*.obj").Single()) : run.Error;
        }
        Assert.Equal(Convert("""{"allLods":true,"lod":0}""", "one"), Convert("""{"lod":0,"allLods":true}""", "two"));
    }
}
