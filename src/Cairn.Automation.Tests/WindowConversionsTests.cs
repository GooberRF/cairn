using System.Reflection;
using Cairn.Rfa.Formats.Legacy;
using Cairn.Snd;
using Cairn.Ui.Modules;
using Cairn.Vfx.Rfe;
using Cairn.Vpp.Alpine;
using Cairn.Vpp.Ps2;
using Cairn.Vpp.XForge;

namespace Cairn.Automation.Tests;

/// <summary>
/// The program converts what the app converts. Every module of the app is asked what it offers for a file of each kind, and
/// the program for the same file; a difference fails unless it is on one of the lists below with its reason. The modules are
/// built as they are, without a running app: what they offer depends on the file alone.
/// </summary>
public sealed class WindowConversionsTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    // ── The lists ───────────────────────────────────────────────────────────

    private const string ByContent = "The menu does not list it: the converter takes the name, and what the file holds then decides (the target the program has).";

    /// <summary>What the app offers, or takes when asked, and the program does not, with the reason.</summary>
    private static readonly Dictionary<(string Source, string Target), string> Deferred = new()
    {
        [(".v3d", "v3c")] = ByContent, [(".vcm", "v3m")] = ByContent, [(".rfm", "v3c")] = ByContent, [(".rfc", "v3m")] = ByContent,
        [("model.xff", "v3c")] = ByContent, [("character.xff", "v3m")] = ByContent, [("level.xff", "v3c")] = ByContent,
        [("model.xff", "rfg")] = ByContent, [("character.xff", "rfg")] = ByContent, [("rf1.rfa", "rfa")] = ByContent,
        // only the packfile window's sound batch reaches it, for .wav files the game does not play (24-bit)
        [(".wav", "wav")] = "The menu does not list it. Converting a .wav to the kind of .wav the game plays, under another name, is left for later.",
        [(".ogg", "ogg")] = "The menu does not list it: there is nothing to convert.",
    };

    // What no target shows, and the program does not have either: bones paired by hand for glTF to rfa (the import window's
    // bone map; the program pairs them by name), and results added to the open packfile.

    /// <summary>What the program offers and File › Convert to… does not, with where the app has it.</summary>
    private static readonly Dictionary<(string Source, string Target), string> ProgramOnly = new()
    {
        [(".v3m", "vfx")] = "File › Import › Effect › Geometry from mesh.", [(".v3c", "vfx")] = "File › Import › Effect › Geometry from mesh.",
        [(".gltf", "v3m")] = "File › Import.", [(".gltf", "v3c")] = "File › Import.", [(".gltf", "rfa")] = "File › Import.", [(".gltf", "vfx")] = "File › Import.",
        [(".glb", "v3m")] = "File › Import.", [(".glb", "v3c")] = "File › Import.", [(".glb", "rfa")] = "File › Import.", [(".glb", "vfx")] = "File › Import.",
        [(".ogz", "rfg")] = "File › Import.", [(".cgz", "rfg")] = "File › Import.",
    };

    /// <summary>
    /// A file of every kind a module converts, by what tells the kinds apart: the extension, and for some the content. The
    /// name before the dot is the key's when an extension has several kinds.
    /// </summary>
    private static IReadOnlyList<(string Name, byte[] Data)> Kinds { get; } =
    [
        ("a.tga", Samples.Read("atx", "wrong_size_32.tga")), ("a.vbm", ConversionTests.Vbm()), ("a.vf", ConversionTests.Font()), ("a.peg", SyntheticPeg.Sample()),
        ("a.vfx", Samples.Read("vfx", "Primitive_Box.vfx")), ("a.rfe", SyntheticRfe.Write(SyntheticRfe.Sample())),
        ("a.v3m", LegacyMeshSupport.Convert(SyntheticExporterMesh.SampleStatic(), "a.v3d").Bytes), ("a.v3c", Samples.Read("rfa", "sample_figure.v3c")),
        ("a.v3d", SyntheticExporterMesh.SampleStatic()), ("a.vcm", SyntheticExporterMesh.SampleCharacter()),
        ("a.rfm", SyntheticRf2Mesh.SampleStatic()), ("a.rfc", SyntheticRf2Mesh.SampleCharacter()),
        ("model.xff", SyntheticXffMesh.SampleModel()), ("character.xff", SyntheticXffMesh.SampleCharacter()), ("level.xff", LevelHandlerTests.Bytes("level_01.xff")),
        ("rf1.rfa", Samples.Read("rfa", "sample_figure_walk.rfa")), ("rf2.rfa", SyntheticRf2Clip.SampleSwing()),
        ("rf1.rfl", LevelHandlerTests.Bytes("stock.rfl")), ("rf2.rfl", LevelHandlerTests.Bytes("second.rfl")), ("a.rfg", LevelHandlerTests.Bytes("group.rfg")),
        ("a.ogz", LevelHandlerTests.Bytes("octa.ogz")), ("a.cgz", LevelHandlerTests.Bytes("assault.cgz")),
        ("a.gltf", """{"asset":{"version":"2.0"}}"""u8.ToArray()), ("a.obj", "v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3\n"u8.ToArray()),
        ("a.wav", SyntheticSounds.Wav24(SyntheticSounds.Sine(400), 1, 22050)), ("a.vse", SyntheticSounds.OneShotVse()), ("a.vmu", SyntheticSounds.Music()),
        ("a.aif", SyntheticSounds.Aiff(SyntheticSounds.Sine(400), 1, 22050)), ("a.xm", SyntheticSounds.Xm()),
        ("a.pcx", SyntheticNgage.Pcx(16, 16)), ("a.jpg", SyntheticCachePack.JpegHead()), ("a.jpeg", SyntheticCachePack.JpegHead()),
        // by their names alone
        ("a.png", []), ("a.glb", []), ("a.ogg", []), ("a.aiff", []), ("a.aifc", []),
    ];

    // ── The comparison ──────────────────────────────────────────────────────

    private static string KindOf(string name) => name.StartsWith("a.", StringComparison.Ordinal) ? name[1..] : name;

    /// <summary>The app's modules, one of each. Some make their settings pages at once, which takes a thread for windows.</summary>
    private static List<IModule> Modules()
    {
        List<IModule> modules = [];
        Exception? failed = null;
        var thread = new Thread(() =>
        {
            try
            {
                modules = [.. Directory.GetFiles(AppContext.BaseDirectory, "Cairn.*.Ui.dll").Select(Assembly.LoadFrom).SelectMany(a => a.GetExportedTypes())
                    .Where(t => typeof(IModule).IsAssignableFrom(t) && !t.IsAbstract).Select(t => (IModule)Activator.CreateInstance(t)!)];
            }
            catch (Exception ex) { failed = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return failed is null ? modules : throw new InvalidOperationException("The app's modules cannot be made.", failed);
    }

    /// <summary>What <paramref name="modules"/> list for a file, as the Convert to menu asks them.</summary>
    private static IEnumerable<ConversionTarget> Listed(IEnumerable<IModule> modules, string name, byte[] data) =>
        modules.OfType<IAssetConverter>().SelectMany(m => m.TargetsFor(name, data.AsSpan(0, Math.Min(data.Length, m.HeadLengthFor(name)))).ToArray());

    /// <summary>
    /// Every difference between the two, a line each: a target only one has, a target both have that they describe
    /// differently, a file the app's packfile window converts in a batch and the program converts to nothing.
    /// </summary>
    private List<string> Differences(IReadOnlyList<IModule> modules, HandlerRegistry handlers, IReadOnlyList<(string Name, byte[] Data)> kinds,
        IReadOnlyDictionary<(string, string), string> deferred, IReadOnlyDictionary<(string, string), string> programOnly)
    {
        var found = new List<string>();
        var used = new HashSet<(string, string)>();
        string[] targets = [.. kinds.SelectMany(k => Listed(modules, k.Name, k.Data)).Select(t => t.Extension.TrimStart('.')).Distinct()];
        foreach (var (name, data) in kinds)
        {
            string kind = KindOf(name);
            var app = Listed(modules, name, data).ToDictionary(t => t.Extension.TrimStart('.'));
            var file = FileInput.FromDisk(_bench.Write("kinds/" + name, data));
            var program = (handlers.For(file)?.Conversions(file) ?? []).ToDictionary(c => c.Target);
            // what a module takes when asked counts too: a converter may do more than its menu lists
            var taken = targets.Where(t => modules.OfType<IAssetConverter>().Any(m => m.CanConvert(name, "." + t)));
            foreach (string target in app.Keys.Union(taken).Except(program.Keys))
                if (deferred.ContainsKey((kind, target))) used.Add((kind, target));
                else found.Add($"The app converts {kind} to {target} and the program does not.");
            foreach (string target in program.Keys.Except(app.Keys))
                if (programOnly.ContainsKey((kind, target))) used.Add((kind, target));
                else found.Add($"The program converts {kind} to {target} and the app does not list it.");
            foreach (string target in app.Keys.Intersect(program.Keys))
                if ((app[target].DisplayName, app[target].Lossy) != (program[target].Title, program[target].Lossy))
                    found.Add($"The two describe {kind} to {target} differently: '{app[target].DisplayName}' and '{program[target].Title}'.");
            if (program.Count == 0 && modules.OfType<IArchiveBatchConverter>().Any(m => m.CanConvert(name)))
                found.Add($"The app converts {kind} files of a packfile and the program does not.");
        }
        foreach (var stale in deferred.Keys.Concat(programOnly.Keys).Except(used)) found.Add($"There is no such difference any more: {stale.Item1} to {stale.Item2}. Take it off its list.");
        return found;
    }

    // ── The tests ───────────────────────────────────────────────────────────

    [Fact]
    public void The_program_converts_what_the_app_converts()
    {
        var found = Differences(Modules(), HandlerRegistry.Default, Kinds, Deferred, ProgramOnly);
        Assert.True(found.Count == 0, string.Join(Environment.NewLine, found));
    }

    [Fact]
    public void Every_kind_of_file_a_module_converts_is_compared()
    {
        var modules = Modules();
        Assert.True(modules.Count >= 9, string.Join(' ', modules.Select(m => m.Id)));
        // every extension either side knows, and the plain ones that only an import or a converter takes
        var extensions = modules.SelectMany(m => m.DocumentKinds).SelectMany(k => k.Extensions).Concat(modules.SelectMany(m => m.Importers).SelectMany(i => i.Extensions))
            .Concat(HandlerRegistry.Default.All.SelectMany(h => h.Extensions)).Select(e => e.ToLowerInvariant()).ToHashSet();
        var compared = Kinds.Select(k => Path.GetExtension(k.Name)).ToHashSet();
        var missing = extensions.Except(compared).Where(e => Listed(modules, "a" + e, []).Any() || modules.OfType<IArchiveBatchConverter>().Any(m => m.CanConvert("a" + e)) || modules.SelectMany(m => m.Importers).Any(i => i.Extensions.Contains(e)));
        Assert.Equal(string.Empty, string.Join(' ', missing));
    }

    [Fact]
    public void A_batch_reads_the_copy_of_a_name_that_is_used()
    {
        ArchiveBatchEntry first = new("a.tga", 1, () => [1]), last = new("A.TGA", 1, () => [2]), other = new("b.tga", 1, () => [3]);
        var request = new ArchiveBatchRequest("a.vpp", null, [first, other]) { AllEntries = [first, last] };
        Assert.Same(last, request.EntriesByName()["a.tga"]);
        Assert.Same(other, request.EntriesByName()["b.tga"]);
        Assert.Same(first, (request with { FirstEntryWins = true }).EntriesByName()["a.tga"]);
    }

    private sealed class FakeModule : ModuleBase, IAssetConverter, IArchiveBatchConverter
    {
        public override string Id => "fake";
        public override string DisplayName => "Fake";
        public string CommandText => "Fake";
        public string CommandToolTip => "Fake";
        public bool CanConvert(string entryName) => entryName.EndsWith(".fake", StringComparison.Ordinal);
        public bool CanConvert(string sourceName, string targetExtension) => CanConvert(sourceName) && targetExtension == ".one";
        public IReadOnlyList<ConversionTarget> TargetsFor(string sourceName) => CanConvert(sourceName) ? [new(".one", "One", "", false)] : [];
        public Task<string?> ConvertAsync(AssetConversionRequest request) => throw new NotSupportedException();
        public Task<string?> ConvertAsync(ArchiveBatchRequest request) => throw new NotSupportedException();
    }

    [Fact]
    public void A_target_the_program_lacks_is_found()
    {
        (string, byte[])[] kinds = [("a.fake", [1])];
        var none = new Dictionary<(string, string), string>();
        List<string> Compare(Dictionary<(string, string), string>? deferred, Dictionary<(string, string), string>? programOnly, params ConversionSpec[] specs) =>
            Differences([new FakeModule()], new HandlerRegistry([new FakeHandler { Specs = specs }]), kinds, deferred ?? none, programOnly ?? none);

        ConversionSpec one = new("one", "One", false, []), two = new("two", "Two", false, []);
        Assert.Empty(Compare(null, null, one));
        // the program's target taken away
        Assert.Equal(["The app converts .fake to one and the program does not.", "The program converts .fake to two and the app does not list it."], Compare(null, null, two));
        Assert.Equal(["The app converts .fake to one and the program does not.", "The app converts .fake files of a packfile and the program does not."], Compare(null, null));
        Assert.StartsWith("The two describe .fake to one differently", Assert.Single(Compare(null, null, one with { Lossy = true })));
        // on its list it is no failure, and a list that is out of date is one
        Assert.Empty(Compare(new() { [(".fake", "one")] = "later" }, new() { [(".fake", "two")] = "elsewhere" }, two));
        Assert.StartsWith("There is no such difference any more: .fake to one.", Assert.Single(Compare(new() { [(".fake", "one")] = "later" }, null, one)));
        // and a handler of this build taken away
        var fewer = new HandlerRegistry([.. HandlerRegistry.Default.All.Where(h => h.Id != "vf")]);
        Assert.Contains("The app converts .vf to png and the program does not.", Differences(Modules(), fewer, Kinds, Deferred, ProgramOnly));
    }
}
