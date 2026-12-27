using System.Globalization;
using Cairn.Automation.Writing;
using Cairn.Cli;
using Cairn.Vpp.Model;
using Cairn.Vpp.Writing;

namespace Cairn.Automation.Tests;

/// <summary>What a run of the program returned and printed.</summary>
public sealed record CliRun(int ExitCode, string Output, string Error)
{
    /// <summary>The one JSON object on standard output.</summary>
    public JsonObject Json => JsonNode.Parse(Output)!.AsObject();
}

/// <summary>
/// A temporary folder with an empty settings file and an empty game folder, and the program run against them: no test
/// reads the settings or the game of the machine it runs on.
/// </summary>
public sealed class Workbench : IDisposable
{
    public Workbench()
    {
        Folder = Path.Combine(Path.GetTempPath(), "cairn-cli-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(Folder, "game"));
        SettingsPath = Write("settings.json", """{ "searchFolders": [], "recentFiles": ["kept.vpp"] }"""u8.ToArray());
    }

    /// <summary>What a run without <c>--backup-dir</c> takes for the user's own backup folder.</summary>
    public static string DefaultBackups { get; } = Path.Combine(Path.GetTempPath(), "cairn-cli-tests", "default-backups-" + Guid.NewGuid().ToString("N"));

    public string Folder { get; }

    public string SettingsPath { get; }

    public string File(string name) => Path.Combine(Folder, name);

    public string Write(string name, byte[] bytes)
    {
        string path = File(name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        System.IO.File.WriteAllBytes(path, bytes);
        return path;
    }

    /// <summary>Writes a packfile, names and sizes as given, however wrong.</summary>
    public string Packfile(string name, params (string Name, byte[] Data)[] entries)
    {
        using var stream = new MemoryStream();
        VppWriter.Write([.. entries.Select(e => new VppItem(e.Name, new MemorySource(e.Data), VppItemState.Added))], stream);
        return Write(name, stream.ToArray());
    }

    /// <summary>A packfile of the repository's samples with some of the mistakes the validator reports.</summary>
    public string SamplePackfile(string name = "sample.vpp") => Packfile(name,
        ("hazard_strip_00.tga", Samples.Read("atx", "hazard_strip_00.tga")),
        ("weapons.tbl", Samples.Read("tbl", "weapons.tbl")),
        ("sample_figure.v3c", Samples.Read("rfa", "sample_figure.v3c")),
        ("notes.txt", "not loaded"u8.ToArray()),
        ("WEAPONS.TBL", "another"u8.ToArray()),
        ("empty.wav", []));

    /// <summary>Where <see cref="Run(string[])"/> keeps the originals of changed files.</summary>
    public string Backups => File("backups");

    /// <summary>The files in <see cref="Backups"/>, by name.</summary>
    public string[] BackupFiles => Directory.Exists(Backups) ? [.. Directory.GetFiles(Backups).Order(StringComparer.Ordinal)] : [];

    /// <summary>
    /// Runs the program; a command that looks assets up gets this folder's settings and game, and one that changes files
    /// its backup folder.
    /// </summary>
    public CliRun Run(params string[] args) => Run(null, args);

    public CliRun Run(HandlerRegistry? handlers, params string[] args)
    {
        var command = args.Length > 0 ? CommandCatalog.Find(args[0]) : null;
        bool isolate = command is { ResolvesAssets: true };
        bool keep = command?.Arguments.Any(a => a.Name == "backup-dir") == true && !args.Contains("--backup-dir");
        return Cli([.. args, .. isolate ? (string[])["--settings", SettingsPath, "--game-dir", File("game")] : [], .. keep ? (string[])["--backup-dir", Backups] : []], handlers);
    }

    /// <summary>
    /// Runs the program with exactly these arguments. Without <c>--backup-dir</c> the originals go to a temporary folder,
    /// and every run is checked to have left the user's own backup folder alone.
    /// </summary>
    public static CliRun Cli(IReadOnlyList<string> args, HandlerRegistry? handlers = null)
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var error = new StringWriter(CultureInfo.InvariantCulture);
        int code = CliApp.Run(args, output, error, handlers, DefaultBackups);
        RealBackups.RequireUntouched();
        return new CliRun(code, output.ToString(), error.ToString());
    }

    public void Dispose()
    {
        try { Directory.Delete(Folder, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}

/// <summary>The backup folder of the user who runs the tests, which no test may make or write to.</summary>
internal static class RealBackups
{
    private static string s_before = string.Empty;

    // before the first test
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void Remember() => s_before = Listing();

    public static void RequireUntouched() => Assert.Equal(s_before, Listing());

    private static string Listing() => Directory.Exists(WriteGuard.DefaultBackupFolder)
        ? "there: " + string.Join('|', Directory.GetFiles(WriteGuard.DefaultBackupFolder).Order(StringComparer.Ordinal))
        : "not there";
}

/// <summary>The repository's sample files.</summary>
internal static class Samples
{
    public static string Folder { get; } = Path.Combine(LocalPaths.RepositoryRoot ?? throw new InvalidOperationException("The tests need the repository's samples folder."), "samples");

    public static string File(params string[] parts) => Path.Combine([Folder, .. parts]);

    public static byte[] Read(params string[] parts) => System.IO.File.ReadAllBytes(File(parts));
}

/// <summary>A handler for tests: takes <c>.fake</c> files and does what it is told.</summary>
internal sealed class FakeHandler(string id = "fake", int claim = Claims.ByName) : IFormatHandler
{
    public Func<FileInput, Session, IReadOnlyList<Finding>> OnCheck { get; init; } = (_, _) => [];

    public Func<FileInput, int>? OnClaim { get; init; }

    public string Id => id;

    public string Title => "Fake";

    public IReadOnlyList<string> Extensions => [".fake"];

    public FormatCapabilities Capabilities => FormatCapabilities.Inspect | FormatCapabilities.Check | FormatCapabilities.Convert | (OnFix is null ? 0 : FormatCapabilities.Fix | FormatCapabilities.Save);

    /// <summary>What a repair makes of a file, by the place of the finding and of its repair; with none, the format is only read.</summary>
    public Func<FileInput, int, int, byte[]>? OnFix { get; init; }

    public bool CanChange(FileInput file) => OnFix is not null;

    public byte[] Fix(FileInput file, int finding, int fix, Session session) => OnFix!(file, finding, fix);

    public IReadOnlyList<ConversionSpec> Specs { get; init; } = [];

    public int Claim(FileInput file) => OnClaim is not null ? OnClaim(file) : file.Extension == ".fake" ? claim : Claims.NotMine;

    public JsonObject Inspect(FileInput file, Session session, DetailLevel detail) => new() { ["by"] = id, ["detail"] = detail.ToString() };

    public IReadOnlyList<Finding> Check(FileInput file, Session session) => OnCheck(file, session);

    public IReadOnlyList<RuleInfo> Rules { get; } = [new("FAK001", "A fault"), new("FAK002", "Another fault"), new("FAKE1", "A third")];

    public Func<JsonObject?, ConversionPlan>? OnConvert { get; init; }

    public IReadOnlyList<ConversionSpec> Conversions(FileInput file) => Specs;

    public ConversionPlan Convert(FileInput file, string target, JsonObject? options, Session session) => OnConvert!(options);
}
