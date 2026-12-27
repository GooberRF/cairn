using System.Globalization;
using System.Text.RegularExpressions;
using Cairn.Lvl.Conversion;
using Cairn.Rfa.Formats.V3d;
using Cairn.Rfa.Linting;
using Cairn.Workspace;
using Xunit.Abstractions;

namespace Cairn.Lvl.Tests;

/// <summary>
/// Map models on the sample maps of each game (<see cref="LocalPaths"/>; each test returns early when its samples are
/// not there): every placement becomes an Alpine static mesh with a lint-clean <c>.v3m</c> or is reported with its
/// reason, and the share converted does not fall below what was measured when the conversion was written.
/// </summary>
public sealed partial class CubeMapModelSampleTests(ITestOutputHelper output)
{
    [GeneratedRegex(@"^(\d[\d,]*) map model placements? (?:is|are) not converted because ")]
    private static partial Regex NotConverted();

    [GeneratedRegex(@"^(\d[\d,]*) teleporter models? (?:is|are) not placed ")]
    private static partial Regex TeleporterModelNotPlaced();

    [GeneratedRegex(@"^(\d[\d,]*) teleports? ha(?:s|ve) no destination ")]
    private static partial Regex NoDestination();

    private static int Sum(CubePrepared p, Regex regex) =>
        p.Issues.Select(i => regex.Match(i.Message)).Where(m => m.Success).Sum(m => int.Parse(m.Groups[1].Value, NumberStyles.AllowThousands, CultureInfo.InvariantCulture));

    /// <summary>
    /// Converts the maps (detail 16, no texture copies) and checks every placement; returns (placements, placed) of the map
    /// models. Teleporters too: each teleport becomes a trigger linked to an event or is reported (no destination), and
    /// each teleporter model a lint-clean looping <c>.vfx</c> of one turn or is reported.
    /// </summary>
    private (int Placements, int Placed) Check(IReadOnlyList<string> maps, IReadOnlyList<string> roots)
    {
        int placements = 0, placed = 0, teleportCount = 0, triggerCount = 0;
        foreach (string path in maps)
        {
            byte[] bytes = File.ReadAllBytes(path);
            var options = new LvlConvertOptions { Cube = new CubeConvertOptions { DetailLevel = 16, CopyTextures = false } };
            bool ogz = path.EndsWith(".ogz", StringComparison.OrdinalIgnoreCase);
            var p = ogz
                ? CubeLevelConversion.PrepareOgz(bytes, path, options, roots)
                : CubeLevelConversion.PrepareCgz(bytes, path, options, roots);
            Assert.True(p.Level is not null, path);
            string mapName = Path.GetFileName(path);
            var still = p.MapModels.Where(m => !m.Spins).ToList();
            var meshes = p.Level!.Objects.AlpineMeshes.Where(m => m.MeshFile.EndsWith(".v3m", StringComparison.OrdinalIgnoreCase)).ToList();
            int reported = Sum(p, NotConverted());
            Assert.True(meshes.Count + reported == still.Count, $"{mapName}: {still.Count} placements, {meshes.Count} placed, {reported} reported");

            // teleporters: placed or reported, linked, and their models' effects
            var o = p.Level.Objects;
            int teleports = ogz
                ? Reading.OgzReader.Read(bytes, mapName).Entities.Count(e => e.Kind == Model.CubeEntityKind.Teleport)
                : Reading.CgzReader.Read(bytes, mapName).Entities.Count(e => e.Kind == Model.CubeEntityKind.Teleport);
            Assert.True(o.Triggers.Length + Sum(p, NoDestination()) == teleports, $"{mapName}: {teleports} teleports, {o.Triggers.Length} triggers");
            var events = o.Events.Select(e => e.Uid).ToHashSet();
            Assert.All(o.Triggers, t => Assert.True(t.Links.Length == 1 && events.Contains(t.Links[0]), $"{mapName}: trigger {t.Uid}"));
            var effects = o.AlpineMeshes.Where(m => m.MeshFile.EndsWith(".vfx", StringComparison.OrdinalIgnoreCase)).ToList();
            Assert.True(effects.Count + Sum(p, TeleporterModelNotPlaced()) == p.MapModels.Count(m => m.Spins), $"{mapName}: {p.MapModels.Count(m => m.Spins)} teleporter models, {effects.Count} placed");
            foreach (var side in p.SideFiles.Where(s => s.FileName.EndsWith(".vfx", StringComparison.OrdinalIgnoreCase)))
            {
                var vfx = Vfx.Formats.VfxReader.Read(side.Bytes, side.FileName);
                var lint = Vfx.Linting.VfxLinter.Lint(vfx).Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
                Assert.True(lint.Count == 0 && vfx.EndFrame == CubeMapModels.SpinFrames, $"{mapName} {side.FileName}: end {vfx.EndFrame}; {string.Join("; ", lint)}");
            }
            teleportCount += teleports;
            triggerCount += o.Triggers.Length;
            var files = p.SideFiles.Where(s => s.FileName.EndsWith(".v3m", StringComparison.OrdinalIgnoreCase)).ToDictionary(s => s.FileName, StringComparer.OrdinalIgnoreCase);
            Assert.All(meshes, m => Assert.True(files.ContainsKey(m.MeshFile), m.MeshFile));
            foreach (var (name, side) in files)
            {
                var file = V3dReader.Read(side.Bytes, name);
                var errors = MeshLinter.Analyze(file, new MeshLintContext { FileName = name }).Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
                Assert.True(errors.Count == 0, $"{Path.GetFileName(path)} {name}: {string.Join("; ", errors.Select(e => e.Code + " " + e.Message))}");
                // the origin is the middle of the mesh's box
                var min = file.Submeshes.Select(s => s.Offset + s.AabbMin).Aggregate(Vector3.Min);
                var max = file.Submeshes.Select(s => s.Offset + s.AabbMax).Aggregate(Vector3.Max);
                Assert.True(((min + max) / 2).Length() <= 1e-5f * Math.Max(1, (max - min).Length()), $"{Path.GetFileName(path)} {name}: bounds {min} to {max}");
            }
            placements += still.Count;
            placed += meshes.Count;
        }
        output.WriteLine($"{maps.Count} maps: {placements} placements, {placed} placed ({100.0 * placed / Math.Max(1, placements):0.0}%); {teleportCount} teleports, {triggerCount} triggers");
        return (placements, placed);
    }

    private bool Skip(string? folder, string variable, string key)
    {
        if (folder is not null && Directory.Exists(folder)) return false;
        output.WriteLine("Skipped: " + LocalPaths.HowToSet(variable, key));
        return true;
    }

    private static string[] Maps(string folder, string pattern) =>
        [.. Directory.GetFiles(folder, pattern, SearchOption.AllDirectories).Order(StringComparer.OrdinalIgnoreCase)];

    [Fact]
    public void Sauerbraten_map_models_convert_or_are_reported()
    {
        string? maps = LocalPaths.SauerbratenDirectories.Count > 0 ? Path.Combine(LocalPaths.SauerbratenDirectories[0], "packages", "base") : null;
        if (Skip(maps, LocalPaths.SauerbratenDirectoryVariable, "sauerbratenDirectory")) return;
        // every tenth map in name order
        var spread = Maps(maps!, "*.ogz").Where((_, i) => i % 10 == 0).ToList();
        var (placements, placed) = Check(spread, LocalPaths.SauerbratenDirectories);
        // measured: 1,060 of these 1,065; 94.0% over all 335 maps (the rest: slots without a model, iqm and md5 models)
        Assert.True(placed >= 1060 && placements == 1065, $"{placed} of {placements}");
    }

    [Fact]
    public void Tesseract_map_models_convert_or_are_reported()
    {
        string? maps = LocalPaths.TesseractDirectory is { } t ? Path.Combine(t, "media", "map") : null;
        if (Skip(maps, LocalPaths.TesseractDirectoryVariable, "tesseractDirectory")) return;
        var (placements, placed) = Check(Maps(maps!, "*.ogz"), [LocalPaths.TesseractDirectory!]);
        // measured: 1,027 of 1,034 (4 slots without a model, 3 md5 models)
        Assert.True(placed >= 1027 && placements == 1034, $"{placed} of {placements}");
    }

    [Fact]
    public void Cube_1_map_models_convert_or_are_reported()
    {
        string? maps = LocalPaths.Cube1Directory is { } c ? Path.Combine(c, "packages") : null;
        if (Skip(maps, LocalPaths.Cube1DirectoryVariable, "cube1Directory")) return;
        var (placements, placed) = Check(Maps(maps!, "*.cgz"), [LocalPaths.Cube1Directory!]);
        // measured: 2,523 of 2,561 (34 placements of an empty clip model, 4 slots without a model)
        Assert.True(placed >= 2523 && placements == 2561, $"{placed} of {placements}");
    }

    [Fact]
    public void AssaultCube_map_models_convert_or_are_reported()
    {
        foreach (var (root, variable, key, minimum, total) in new[]
        {
            (LocalPaths.AssaultCubeDirectory, LocalPaths.AssaultCubeDirectoryVariable, "assaultCubeDirectory", 6792, 6820),
            (LocalPaths.AssaultCube13Directory, LocalPaths.AssaultCube13DirectoryVariable, "assaultCube13Directory", 7376, 7381),
        })
        {
            string? maps = root is { } r ? Path.Combine(r, "packages", "maps") : null;
            if (Skip(maps, variable, key)) continue;
            var (placements, placed) = Check(Maps(maps!, "*.cgz"), [root!]);
            // measured: 1.2 6,792 of 6,820, 1.3 7,376 of 7,381 (empty clip models, slots without a model, two missing models)
            Assert.True(placed >= minimum && placements == total, $"{placed} of {placements}");
        }
    }
}
