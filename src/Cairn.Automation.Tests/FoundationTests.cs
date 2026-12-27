using System.Reflection;
using Cairn.Cli;
using Cairn.Formats;

namespace Cairn.Automation.Tests;

/// <summary>What the handlers build on: references, the registry, the session, findings and file input.</summary>
public sealed class FoundationTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    [Fact]
    public void No_user_interface_assembly_is_referenced()
    {
        // through every Cairn assembly the program loads, not only its own references
        var seen = new Dictionary<string, Assembly>();
        var next = new Queue<Assembly>([typeof(CommandCatalog).Assembly, typeof(CliApp).Assembly]);
        while (next.TryDequeue(out var assembly))
        {
            if (!seen.TryAdd(assembly.GetName().Name!, assembly)) continue;
            foreach (var reference in assembly.GetReferencedAssemblies().Where(r => r.Name!.StartsWith("Cairn", StringComparison.Ordinal))) next.Enqueue(Assembly.Load(reference));
        }
        Assert.Contains("Cairn.Vpp.Core", seen.Keys);
        Assert.DoesNotContain(seen.Keys, n => n == "Cairn" || n.EndsWith("Ui", StringComparison.Ordinal) || n.Contains("Viewport") || n.Contains("Previews") || n.Contains("Shell"));

        // a reference that no code uses yet is not in the assembly, so the project files are read too
        foreach (string project in (string[])["Cairn.Automation", "Cairn.Cli"])
        {
            string text = File.ReadAllText(Path.Combine(LocalPaths.RepositoryRoot!, "src", project, project + ".csproj"));
            foreach (string line in text.Split('\n').Where(l => l.Contains("<ProjectReference")))
                Assert.DoesNotMatch(@"\.Ui|\.Viewport|\.Previews|\.Shell", line);
        }
    }

    [Fact]
    public void Every_known_format_has_a_handler_and_every_working_one_its_capabilities()
    {
        Assert.Equal(HandlerRegistry.Known.Select(k => k.Id), HandlerRegistry.Default.All.Select(h => h.Id));
        foreach (var handler in HandlerRegistry.Default.All)
        {
            Assert.Equal(handler is IContainerHandler, handler.Capabilities.HasFlag(FormatCapabilities.Container));
            Assert.Equal(handler.Capabilities == FormatCapabilities.None, handler.Extensions.Count == 0);
            Assert.All(handler.Extensions, e => Assert.Matches(@"^\.[a-z0-9_]+$", e));
            if (handler.Capabilities.HasFlag(FormatCapabilities.Check)) Assert.NotEmpty(handler.Rules);
        }
    }

    [Fact]
    public void The_highest_claim_wins_and_the_first_on_a_tie()
    {
        var file = FileInput.FromDisk(_bench.Write("a.fake", [1]));
        IFormatHandler Best(params FakeHandler[] handlers) => new HandlerRegistry(handlers).For(file)!;
        Assert.Equal("b", Best(new("a"), new("b", Claims.Recognised), new("c", Claims.Recognised)).Id);
        Assert.Equal("a", Best(new("a"), new("b")).Id);
        Assert.Equal("b", Best(new("a") { OnClaim = _ => throw new FormatException() }, new("b")).Id);
        Assert.Null(new HandlerRegistry([new FakeHandler("a", Claims.NotMine)]).For(file));
        Assert.Null(HandlerRegistry.Default.For(file));
    }

    [Fact]
    public void A_packfile_is_known_by_its_content_and_a_damaged_one_by_its_name()
    {
        byte[] bytes = File.ReadAllBytes(_bench.SamplePackfile());
        int Claim(string name, byte[] data) => new VppHandler().Claim(FileInput.FromDisk(_bench.Write(name, data)));
        Assert.Equal(Claims.Recognised, Claim("a.vpp", bytes));
        Assert.Equal(Claims.Recognised, Claim("a.vpp_old", bytes));
        Assert.Equal(Claims.ByName, Claim("b.vpp", [1]));
        Assert.Equal(Claims.NotMine, Claim("b.tga", [1, 2, 3, 4]));
    }

    [Fact]
    public void The_session_takes_the_command_line_before_the_settings()
    {
        string search = Directory.CreateDirectory(_bench.File("search")).FullName, other = Directory.CreateDirectory(_bench.File("other")).FullName, game = _bench.File("game");
        string settings = _bench.Write("own.json", System.Text.Encoding.UTF8.GetBytes(new JsonObject { ["gameDirectory"] = game, ["searchFolders"] = new JsonArray(search, "") }.ToJsonString()));

        var plain = new Session(new SessionOptions { SettingsPath = settings });
        Assert.Equal((game, GameFolderSource.Settings), (plain.Game.Path, plain.Game.Source));
        Assert.Equal([search], plain.SearchFolders);

        var given = new Session(new SessionOptions { SettingsPath = settings, GameDirectory = other, SearchFolders = [other] });
        Assert.Equal((other, GameFolderSource.CommandLine), (given.Game.Path, given.Game.Source));
        Assert.Equal([other], given.SearchFolders);

        // with a settings file given, the machine is not searched for a game
        var none = new Session(new SessionOptions { SettingsPath = _bench.SettingsPath });
        Assert.Equal((null, GameFolderSource.None), (none.Game.Path, none.Game.Source));
    }

    [Fact]
    public void Assets_are_found_beside_the_file_and_then_in_the_search_folders()
    {
        string file = _bench.Write("work/a.fake", [1]);
        _bench.Write("work/near.tga", [1]);
        _bench.Write("search/near.tga", [1]);
        string far = _bench.Write("search/far.tga", [1]);
        var session = new Session(new SessionOptions { SettingsPath = _bench.SettingsPath, SearchFolders = [_bench.File("search")] });
        var resolver = session.ResolverFor(FileInput.FromDisk(file));
        Assert.Equal(_bench.File("work/near.tga").Replace('/', '\\'), resolver.Resolve("near.tga")!.FilePath);
        Assert.Equal(far.Replace('/', '\\'), resolver.Resolve("far.tga")!.FilePath);
    }

    [Fact]
    public void A_command_that_looks_nothing_up_builds_no_lookup()
    {
        Session? used = null;
        var handlers = new HandlerRegistry([new FakeHandler { OnCheck = (_, s) => { used = s; return []; } }]);
        Assert.Equal(ExitCodes.Success, _bench.Run(handlers, "check", _bench.Write("a.fake", [1])).ExitCode);
        Assert.False(used!.IsResolverBuilt);
        _ = used.Resolver;
        Assert.True(used.IsResolverBuilt);
    }

    private enum Oddly { Error, Warning, Information }

    [Fact]
    public void Severities_are_matched_by_name()
    {
        Assert.Equal([Severity.Error, Severity.Warning, Severity.Info], new[] { Oddly.Error, Oddly.Warning, Oddly.Information }.Select(Severities.From));
        Assert.Equal(Severity.Error, Severities.From(Vpp.Validation.VppSeverity.Error));
        Assert.Throws<ArgumentOutOfRangeException>(() => Severities.From(DayOfWeek.Friday));
    }

    [Fact]
    public void A_finding_has_the_agreed_shape()
    {
        var file = FileInput.FromDisk(_bench.Write("weapons.tbl", [1]));
        var finding = Assert.Single(Finding.Attach([new Finding("TBL105", Severity.Error, "Value of the wrong type")
        {
            Help = "Write a number.",
            Location = new() { ["line"] = 412, ["column"] = 9 },
            Fixes = [new("0", "Set to 1")],
            Manual = ["Locate the missing file: rock02.tga"],
        }], file));
        Assert.Equal("""{"id":"TBL105@weapons.tbl:412:9","code":"TBL105","severity":"error","message":"Value of the wrong type","help":"Write a number.","file":"weapons.tbl","location":{"line":412,"column":9},"fixes":[{"id":"TBL105@weapons.tbl:412:9/0","title":"Set to 1"}],"manual":["Locate the missing file: rock02.tga"]}""",
            finding.ToJson().ToJsonString());
    }

    [Fact]
    public void Conversions_are_listed_with_their_options()
    {
        var spec = new ConversionSpec("dds", "DirectDraw Surface image", true, [new("format", ArgumentType.Choice, "The pixel format.", "auto", ["auto", "dxt1"])]);
        string path = _bench.Write("a.fake", [1]);
        var handlers = new HandlerRegistry([new FakeHandler { Specs = [spec] }]);
        var json = _bench.Run(handlers, "conversions", path, "--json").Json;
        Assert.Equal("""[{"target":"dds","title":"DirectDraw Surface image","lossy":true,"options":[{"name":"format","type":"choice","summary":"The pixel format.","default":"auto","choices":["auto","dxt1"]}]}]""", json["conversions"]!.ToJsonString());
        Assert.Contains("dds: DirectDraw Surface image (loses detail)", _bench.Run(handlers, "conversions", path).Output);
        Assert.Equal(0, _bench.Run("conversions", _bench.SamplePackfile(), "--json").Json["total"]!.GetValue<int>());
    }

    [Fact]
    public void A_size_a_packfile_lists_is_not_trusted()
    {
        // an entry that claims far more than the file holds
        byte[] bytes = File.ReadAllBytes(_bench.Packfile("a.vpp", ("a.tga", [1, 2, 3])));
        BitConverter.GetBytes(200_000_000).CopyTo(bytes, 2048 + 60);
        string pack = _bench.Write("lying.vpp", bytes);
        var entry = new VppHandler().OpenContainer(FileInput.FromDisk(pack)).Entries[0].ToInput();
        Assert.ThrowsAny<Exception>(() => entry.ReadAll());
        Assert.Contains("VPP011", _bench.Run("check", pack).Output);

        using var big = new FileStream(_bench.File("big.fake"), FileMode.Create);
        big.SetLength(FileInput.MaxBytes + 1L);
        big.Flush();
        Assert.Throws<AssetFormatException>(() => FileInput.FromDisk(_bench.File("big.fake")).ReadAll());
    }

    [Fact]
    public void Info_says_what_this_build_lacks()
    {
        var info = _bench.Run("info", "--json").Json;
        Assert.Equal("the command line", info["game"]!["from"]!.ToString());
        Assert.Contains(info["formats"]!.AsArray(), f => f!["id"]!.ToString() == "vpp");
        string[] lacks = [.. info["unavailable"]!.AsArray().Select(u => u!["what"]!.ToString())];
        // the libraries for Ogg Vorbis and .xm come with the program
        Assert.DoesNotContain(lacks, l => l.Contains("Ogg") || l.Contains(".xm"));
        foreach (var handler in HandlerRegistry.Default.All)
            Assert.Equal(handler.Capabilities == FormatCapabilities.None, lacks.Contains("format " + handler.Id));
    }
}
