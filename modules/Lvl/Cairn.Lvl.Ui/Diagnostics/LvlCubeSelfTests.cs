using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Windows;
using Cairn.Lvl.Conversion;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;
using Cairn.Lvl.Ui.Dialogs;
using Cairn.Ui.Diagnostics;
using Cairn.Ui.Modules;
using Cairn.Workspace;

namespace Cairn.Lvl.Ui.Diagnostics;

/// <summary>
/// Self-tests of the Cube engine map import (File › Import › Group file from Cube engine map…), run with
/// <c>Cairn.exe --selftest-only lvl.cube*</c>. Tiny maps are written in memory (never game data); the real maps come
/// from the sample installs named in <c>research/local-paths.json</c> and are skipped without them.
/// </summary>
internal static class LvlCubeSelfTests
{
    private static LvlModule? Module(SelfTestContext ctx) => ctx.Shell.Modules.OfType<LvlModule>().FirstOrDefault();

    private static string TempFolder(string what)
    {
        string folder = Path.Combine(Path.GetTempPath(), $"cairn-lvl-{what}-{Environment.ProcessId}-{Guid.NewGuid().ToString("N")[..6]}");
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static void TryDelete(string folder)
    {
        try { Directory.Delete(folder, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    /// <summary>A choice as the Convert window makes it: a group file into <paramref name="folder"/> with <paramref name="cube"/>.</summary>
    private static LvlConvertChoice Choice(string folder, CubeConvertOptions? cube = null) =>
        new(new LvlConvertOptions { Target = LvlConvertTarget.Rfg, Cube = cube ?? new CubeConvertOptions() }, LvlOutputPlace.Folder, folder, Replace: false);

    [SelfTest("lvl.cube-import")]
    public static async Task Import(SelfTestContext ctx)
    {
        if (Module(ctx) is not { } module) { ctx.Skip("no levels module in this build"); return; }
        if (!ctx.Check(LvlModule.RfgAvailable, "this version writes group files")) return;

        // the command, and what maps are not: no tab, no preview, no packfile Convert to
        ctx.Check(module.Menus.Any(m => m.Slot == MenuSlot.FileImport && m.Item is System.Windows.Controls.MenuItem item
                && System.Windows.Automation.AutomationProperties.GetName(item) == "Group file from Cube engine map"),
            "File › Import › Group file from Cube engine map… is contributed");
        ctx.Check(LvlModule.CubeMapFilter.Contains("*.ogz;*.cgz", StringComparison.Ordinal), $"its file dialog offers .ogz and .cgz ({LvlModule.CubeMapFilter})");
        ctx.Check(LvlModule.IsCubeMap("map.ogz") && LvlModule.IsCubeMap("MAP.CGZ") && !LvlModule.IsCubeMap("L1S1.rfl") && !LvlModule.IsCubeMap("crate.v3m"), "the import takes .ogz and .cgz");
        ctx.Check(!module.DocumentKinds.Any(k => k.Extensions.Any(e => e.Equals(".ogz", StringComparison.OrdinalIgnoreCase) || e.Equals(".cgz", StringComparison.OrdinalIgnoreCase))),
            "maps are not a document kind (no tab, no file association)");
        ctx.Check(module.TargetsFor("map.ogz").Count == 0 && module.TargetsFor("map.cgz").Count == 0 && !module.CanPreview("map.ogz") && !module.CanConvert("map.cgz"),
            "maps get no preview and no packfile Convert to");

        string folder = TempFolder("cube");
        try
        {
            // a tiny Sauerbraten map, through the same call File › Import makes once the window has a choice
            string ogz = Path.Combine(folder, "tiny.ogz");
            File.WriteAllBytes(ogz, TinyOgz());
            string into = Path.Combine(folder, "out");
            var main = await module.ConvertFileToRfgAsync(ogz, Choice(into));
            var outcome = module.LastOutcomes?.FirstOrDefault();
            ctx.Check(main == Path.Combine(into, "tiny.rfg") && File.Exists(main) && outcome is { Report.HasErrors: false },
                $"tiny.ogz to .rfg without a dialog ({main}; {outcome?.Error})");
            if (main is not null && File.Exists(main))
            {
                var group = RfgReader.Read(File.ReadAllBytes(main), "tiny.rfg");
                var brushes = group.AllBrushes.ToList();
                ctx.Check(group.Problems.Length == 0 && brushes.Count > 0 && brushes.Any(b => b.IsAir), $"... which reads back with air brushes ({brushes.Count} brushes, {brushes.Count(b => b.IsAir)} air)");
                ctx.Check(outcome!.Written.Any(f => f.EndsWith(".tga", StringComparison.OrdinalIgnoreCase)) || outcome.Report!.Issues.Any(i => i.Code == LvlConvertCodes.CubeTextures),
                    $"... the textures are copied or reported ({outcome.Written.Count} files)");
                ctx.Check(outcome.Report!.Issues.FirstOrDefault()?.Code == LvlConvertCodes.CubeLevel, $"... the report leads with the map ({outcome.Report.Issues.FirstOrDefault()})");
                string text = LvlReportWindow.ReportText("Converted tiny.ogz to .rfg", [outcome]);
                ctx.Check(text.Contains("LC103", StringComparison.Ordinal) && text.Contains("Wrote", StringComparison.Ordinal), "... and the report window's text shows its LC103 entries");
            }

            // many brushes: the warning speaks of the coarser detail levels (never one that converts to nothing), and the report shows it
            string many = Path.Combine(folder, "checker.ogz");
            File.WriteAllBytes(many, CheckerOgz(32));
            var watch = Stopwatch.StartNew();
            var manyMain = await module.ConvertFileToRfgAsync(many, Choice(into, new CubeConvertOptions { CopyTextures = false }));
            var manyOutcome = module.LastOutcomes?.FirstOrDefault();
            var warning = manyOutcome?.Report?.Issues.FirstOrDefault(i => i.Code == LvlConvertCodes.CubeBrushBudget);
            ctx.Check(manyMain is not null && warning is { Severity: LvlIssueSeverity.Warning } && warning.Message.Contains("detail level", StringComparison.OrdinalIgnoreCase)
                && !warning.Message.Contains("makes 0 brushes", StringComparison.Ordinal),
                $"a map over the brush budget converts with an LC105 warning about the coarser detail levels ({warning?.Message}; {watch.ElapsedMilliseconds} ms)");
            if (manyOutcome is not null)
            {
                var window = new LvlReportWindow("Converted checker.ogz to .rfg", [manyOutcome]);
                ctx.Check(window.Text.Contains(warning?.ToString() ?? "LC105", StringComparison.Ordinal), "... the report window lists the warning");
                window.Close();
            }

            // cancelling stops the work the job runs on its worker thread
            byte[] large = CheckerOgz(64);
            using (var cts = new CancellationTokenSource())
            {
                cts.CancelAfter(150);
                var cancelWatch = Stopwatch.StartNew();
                bool cancelled = false;
                try { await Task.Run(() => LvlModule.CubeMapToRfg(large, Path.Combine(folder, "large.ogz"), Choice(into).Options, [], cts.Token)); }
                catch (OperationCanceledException) { cancelled = true; }
                ctx.Check(cancelled, $"cancelling stops a conversion ({cancelWatch.ElapsedMilliseconds} ms)");
            }

            // a Cube 1 map: converted once .cgz conversion is in, else its error is reported cleanly
            string cgz = Path.Combine(folder, "tiny.cgz");
            File.WriteAllBytes(cgz, TinyCgz());
            string cgzInto = Path.Combine(folder, "out-cgz");
            var cgzMain = await module.ConvertFileToRfgAsync(cgz, Choice(cgzInto));
            var cgzOutcome = module.LastOutcomes?.FirstOrDefault();
            if (cgzMain is null && cgzOutcome?.Report?.Issues.FirstOrDefault(i => i.Severity == LvlIssueSeverity.Error) is { } refused && refused.Message.Contains("not converted yet", StringComparison.Ordinal))
            {
                ctx.Check(cgzOutcome.Error == refused.Message && cgzOutcome.Written.Count == 0 && !File.Exists(Path.Combine(cgzInto, "tiny.rfg")),
                    $".cgz conversion is not in yet: the outcome carries its error and nothing is written ({cgzOutcome.Error})");
                string text = LvlReportWindow.ReportText("tiny.cgz was not converted.", [cgzOutcome]);
                ctx.Check(text.Contains("Not converted: " + refused.Message, StringComparison.Ordinal) && text.Contains(refused.ToString(), StringComparison.Ordinal),
                    "... and the report window shows it");
            }
            else
            {
                ctx.Check(cgzMain == Path.Combine(cgzInto, "tiny.rfg") && cgzOutcome is { Report.HasErrors: false }, $"tiny.cgz to .rfg without a dialog ({cgzMain}; {cgzOutcome?.Error})");
                if (cgzMain is not null && File.Exists(cgzMain))
                {
                    var group = RfgReader.Read(File.ReadAllBytes(cgzMain), "tiny.rfg");
                    ctx.Check(group.AllBrushes.Any(b => b.IsAir), $"... which reads back with air brushes ({group.AllBrushes.Count()} brushes)");
                }
            }

            ctx.Check(await module.ConvertFileToRfgAsync(Path.Combine(folder, "missing.ogz"), Choice(into)) is null, "a map that cannot be read converts to nothing (the error is reported)");
        }
        finally { TryDelete(folder); }
    }

    [SelfTest("lvl.cube-window")]
    public static Task ConvertWindowChoices(SelfTestContext ctx)
    {
        if (Module(ctx) is not { } module) { ctx.Skip("no levels module in this build"); return Task.CompletedTask; }
        string temp = Path.Combine(Path.GetTempPath(), "levels");
        var window = new LvlConvertWindow(ctx.Shell.Dialogs, ["turbine.ogz"], null, temp, module.Settings, LvlConvertTarget.Rfg, rfgAvailable: true, cubeGame: CubeGame.Tesseract);
        try
        {
            ctx.Check(window.Options.Target == LvlConvertTarget.Rfg && window.Title.Contains("group file", StringComparison.Ordinal), $"the map's window converts to a group file ({window.Title})");
            window.Select(LvlConvertTarget.Glb);
            ctx.Check(window.Options.Target == LvlConvertTarget.Rfg, "no other target can be picked for a map");
            ctx.Check(window.OffersDetailLevel, "an .ogz offers the detail level");
            var box = window.CubeScaleBox;
            ctx.Check(box is not null && box.Text == CubeConvertOptions.TesseractScale.ToString("0.######", CultureInfo.CurrentCulture), $"the scale starts at the game's default ({box?.Text})");
            if (box is not null)
            {
                box.Text = "0";
                ctx.Check(!window.ConvertButton.IsEnabled, "a scale of 0 turns Convert off");
                box.Text = 0.2f.ToString(CultureInfo.CurrentCulture);
                ctx.Check(window.ConvertButton.IsEnabled && window.Current() is { Options.Cube.Scale: 0.2f }, $"a valid scale reaches the choice ({window.Options.Cube.Scale})");
            }
        }
        finally { window.Close(); }

        var cgz = new LvlConvertWindow(ctx.Shell.Dialogs, ["ac_desert.cgz"], null, temp, module.Settings, LvlConvertTarget.Rfg, rfgAvailable: true, cubeGame: CubeGame.AssaultCube);
        ctx.Check(!cgz.OffersDetailLevel && cgz.CubeScaleBox?.Text == CubeConvertOptions.AssaultCubeScale.ToString("0.######", CultureInfo.CurrentCulture),
            $"a .cgz offers no detail level and starts at its game's scale ({cgz.CubeScaleBox?.Text})");
        cgz.Close();
        var level = new LvlConvertWindow(ctx.Shell.Dialogs, ["L1S1.rfl"], null, temp, module.Settings, LvlConvertTarget.Rfg, rfgAvailable: true);
        ctx.Check(level.CubeScaleBox is null, "levels get no Cube engine section");
        level.Close();

        // the settings shape: the scale is kept per game, a damaged value falls back
        var chosen = new CubeConvertOptions { Scale = 0.2f, DetailLevel = 8, CopyTextures = false, MaterialMaps = false, Objects = LvlObjectKinds.Lights };
        var dto = new LvlSettings.CubeDto().With(CubeGame.Tesseract, chosen);
        ctx.Check(dto.ToOptions(CubeGame.Tesseract) == chosen, "the Cube engine options survive the settings round trip");
        ctx.Check(new LvlSettings.CubeDto().ToOptions(CubeGame.Sauerbraten).MaterialMaps, "material maps and scrolling are on until turned off");
        ctx.Check(dto.ToOptions(CubeGame.Sauerbraten).Scale is null, "a scale chosen for one game is not used for another");
        ctx.Check(new LvlSettings.CubeDto().With(CubeGame.Sauerbraten, chosen with { Scale = CubeConvertOptions.SauerbratenScale }).SauerbratenScale is null, "the game's own scale is not stored");
        ctx.Check(new LvlSettings.CubeDto { DetailLevel = 3, TesseractScale = float.NaN }.ToOptions(CubeGame.Tesseract) is { DetailLevel: 1, Scale: null }, "damaged settings fall back to the defaults");
        return Task.CompletedTask;
    }

    /// <summary>
    /// The name prefix as a user meets it: the Convert window of <c>another_way.ogz</c> offers <c>anot_</c>; converting
    /// with it writes the map's texture as <c>anot_stone01b.tga</c> and the group file names that; a bad prefix turns
    /// Convert off; cleared, the texture is written as <c>stone01b.tga</c>. The map sits in a tiny install written here.
    /// </summary>
    [SelfTest("lvl.cube-name-prefix")]
    public static async Task NamePrefix(SelfTestContext ctx)
    {
        if (Module(ctx) is not { } module) { ctx.Skip("no levels module in this build"); return; }
        string root = TempFolder("cube-prefix");
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "data"));
            Directory.CreateDirectory(Path.Combine(root, "packages", "a"));
            Directory.CreateDirectory(Path.Combine(root, "packages", "base"));
            File.WriteAllText(Path.Combine(root, "data", "default_map_settings.cfg"), "texture 0 sky.tga\ntexture 0 a/stone01b.tga\n");
            File.WriteAllBytes(Path.Combine(root, "packages", "a", "stone01b.tga"), Cairn.Formats.Imaging.TgaWriter.Write(new Cairn.Formats.Imaging.BgraImage(2, 2), false));
            string map = Path.Combine(root, "packages", "base", "another_way.ogz");
            File.WriteAllBytes(map, TinyOgz());

            var window = new LvlConvertWindow(ctx.Shell.Dialogs, ["another_way.ogz"], null, Path.GetDirectoryName(map), module.Settings, LvlConvertTarget.Rfg, rfgAvailable: true, cubeGame: CubeGame.Sauerbraten);
            LvlConvertOptions withPrefix, cleared;
            try
            {
                var box = window.CubeNamePrefixBox;
                bool wasCleared = module.Settings.CubeOptions(CubeGame.Sauerbraten, "x.ogz").NamePrefix.Length == 0;
                ctx.Check(box is not null && box.Text == (wasCleared ? "" : "anot_"), $"the Name prefix box starts at the map's default, anot_ (or empty when it was last cleared: {wasCleared}; it shows '{box?.Text}')");
                if (box is null) return;
                ctx.Check(box.ToolTip is string tip && tip.Contains("clash", StringComparison.Ordinal) && tip.Contains("31", StringComparison.Ordinal), "its tooltip says what it is for and the 31-character rule");
                box.Text = "a b";
                ctx.Check(!window.ConvertButton.IsEnabled && window.PlanText.Contains("name prefix", StringComparison.Ordinal), $"a prefix with a space turns Convert off and says why ({window.PlanText})");
                box.Text = "anot_";
                ctx.Check(window.ConvertButton.IsEnabled && window.Options.Cube.NamePrefix == "anot_", "a valid prefix turns Convert back on and reaches the choice");
                withPrefix = window.Options;
                box.Text = "";
                cleared = window.Options;
                ctx.Check(window.ConvertButton.IsEnabled && cleared.Cube.NamePrefix.Length == 0, "cleared, the choice has no prefix");
            }
            finally { window.Close(); }

            async Task<List<string>> Convert(LvlConvertOptions options, string into)
            {
                var main = await module.ConvertFileToRfgAsync(map, new LvlConvertChoice(options, LvlOutputPlace.Folder, into, Replace: false));
                var outcome = module.LastOutcomes?.FirstOrDefault();
                var names = outcome?.Written.Select(Path.GetFileName).OfType<string>().ToList() ?? [];
                ctx.Check(main is not null && outcome is { Report.HasErrors: false }, $"another_way.ogz converts into {Path.GetFileName(into)} ({string.Join(", ", names)}; {outcome?.Error})");
                if (main is not null && File.Exists(main))
                {
                    var used = RfgReader.Read(File.ReadAllBytes(main), "another_way.rfg").AllBrushes.SelectMany(b => b.Geometry.Textures).Distinct().Where(n => n != CubeTextureSet.InvisibleTexture).ToList();
                    ctx.Check(used.Count > 0 && used.All(n => File.Exists(Path.Combine(into, n))), $"... and every texture its brushes name is beside it ({string.Join(", ", used)})");
                }
                return names;
            }
            var prefixed = await Convert(withPrefix, Path.Combine(root, "out-prefixed"));
            // the level information keeps the group file's name: it is no asset, so it takes no prefix
            ctx.Check(prefixed.Contains("anot_stone01b.tga") && prefixed.Contains("another_way_info.txt")
                && prefixed.Where(n => !n.EndsWith(".rfg", StringComparison.OrdinalIgnoreCase) && !n.EndsWith(CubeLevelInfo.Suffix, StringComparison.OrdinalIgnoreCase)).All(n => n.StartsWith("anot_", StringComparison.Ordinal)),
                "with the prefix the texture is written as anot_stone01b.tga (and the level information as another_way_info.txt)");
            var plain = await Convert(cleared, Path.Combine(root, "out-plain"));
            ctx.Check(plain.Contains("stone01b.tga") && !plain.Any(n => n.StartsWith("anot_", StringComparison.Ordinal)), "cleared, it is written as stone01b.tga");

            // the settings remember only that the prefix was cleared; the prefix itself comes from each map's name
            var dto = new LvlSettings.CubeDto();
            ctx.Check(dto.With(CubeGame.Sauerbraten, withPrefix.Cube with { NamePrefix = "mine_" }).ToOptions(CubeGame.Sauerbraten, "ac_douze.cgz").NamePrefix == "acdo_",
                "a prefix typed for one map is not used for the next: that map's own default is");
            ctx.Check(dto.With(CubeGame.Sauerbraten, cleared.Cube).ToOptions(CubeGame.Sauerbraten, "ac_douze.cgz").NamePrefix.Length == 0, "a cleared prefix stays off for the next map");
        }
        finally { TryDelete(root); }
    }

    /// <summary>
    /// Teleporters as a user meets them: the Convert window offers "Teleporters" among the objects to carry (not for
    /// AssaultCube, which has none) and the choice reaches the options; converting a map with a teleport and its
    /// destination, in a tiny install with the game's teleporter model, writes a group file with the trigger linked to
    /// the AF_Teleport_Player event and the model's spinning .vfx beside it; without the choice, none of them.
    /// </summary>
    [SelfTest("lvl.cube-teleporters")]
    public static async Task Teleporters(SelfTestContext ctx)
    {
        if (Module(ctx) is not { } module) { ctx.Skip("no levels module in this build"); return; }
        static System.Windows.Controls.CheckBox? Box(DependencyObject root, string text) =>
            LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>().Select(c => c is System.Windows.Controls.CheckBox { Content: string s } box && s == text ? box : Box(c, text)).FirstOrDefault(b => b is not null);
        string root = TempFolder("cube-tele");
        try
        {
            var ac = new LvlConvertWindow(ctx.Shell.Dialogs, ["ac_desert.cgz"], null, root, module.Settings, LvlConvertTarget.Rfg, rfgAvailable: true, cubeGame: CubeGame.AssaultCube);
            ctx.Check(Box(ac, "Teleporters") is null, "an AssaultCube map is not offered teleporters (the game has none)");
            ac.Close();

            Directory.CreateDirectory(Path.Combine(root, "data"));
            Directory.CreateDirectory(Path.Combine(root, "packages", "models", "teleporter"));
            Directory.CreateDirectory(Path.Combine(root, "packages", "base"));
            File.WriteAllText(Path.Combine(root, "data", "default_map_settings.cfg"), "texture 0 sky.tga\n");
            File.WriteAllText(Path.Combine(root, "packages", "models", "teleporter", "tris.obj"), "v 0 0 0\nv 0 0 8\nv -8 0 0\nf 1 2 3\n");
            File.WriteAllBytes(Path.Combine(root, "packages", "models", "teleporter", "skin.tga"), Cairn.Formats.Imaging.TgaWriter.Write(new Cairn.Formats.Imaging.BgraImage(2, 2), false));
            string map = Path.Combine(root, "packages", "base", "tele.ogz");
            File.WriteAllBytes(map, TeleporterOgz());

            var window = new LvlConvertWindow(ctx.Shell.Dialogs, ["tele.ogz"], null, Path.GetDirectoryName(map), module.Settings, LvlConvertTarget.Rfg, rfgAvailable: true, cubeGame: CubeGame.Sauerbraten);
            LvlConvertOptions on, off;
            try
            {
                var box = Box(window, "Teleporters");
                ctx.Check(box is { ToolTip: string tip } && tip.Contains("AF_Teleport_Player", StringComparison.Ordinal), "a Sauerbraten map is offered Teleporters, its tooltip naming the Alpine event");
                if (box is null) return;
                void Click(bool value)
                {
                    box.IsChecked = value;
                    box.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, box));
                }
                Click(false);
                off = window.Options with { Cube = window.Options.Cube with { CopyTextures = false } };
                ctx.Check((off.Cube.Objects & CubeConvertOptions.TeleporterKinds) == 0, $"unticked, the choice carries no triggers or events ({off.Cube.Objects})");
                Click(true);
                on = window.Options with { Cube = window.Options.Cube with { CopyTextures = false, Objects = window.Options.Cube.Objects | LvlObjectKinds.AlpineMeshes } };
                ctx.Check((window.Options.Cube.Objects & CubeConvertOptions.TeleporterKinds) == CubeConvertOptions.TeleporterKinds, "ticked, it carries both");
            }
            finally { window.Close(); }

            async Task<RfObjectSet?> Convert(LvlConvertOptions options, string into)
            {
                var main = await module.ConvertFileToRfgAsync(map, new LvlConvertChoice(options, LvlOutputPlace.Folder, into, Replace: false));
                var outcome = module.LastOutcomes?.FirstOrDefault();
                ctx.Check(main is not null && outcome is { Report.HasErrors: false }, $"tele.ogz converts into {Path.GetFileName(into)} ({string.Join(", ", outcome?.Written.Select(Path.GetFileName) ?? [])}; {outcome?.Error})");
                if (main is null || !File.Exists(main)) return null;
                var group = RfgReader.Read(File.ReadAllBytes(main), "tele.rfg");
                var o = group.Groups.Select(g => g.Objects).ToList();
                return RfObjectSet.Empty with { Triggers = [.. o.SelectMany(x => x.Triggers)], Events = [.. o.SelectMany(x => x.Events)], AlpineMeshes = [.. o.SelectMany(x => x.AlpineMeshes)] };
            }
            string onInto = Path.Combine(root, "out-on");
            string effect = on.Cube.NamePrefix + "teleporter.vfx";
            var carried = await Convert(on, onInto);
            if (carried is not null)
            {
                var ev = carried.Events.FirstOrDefault();
                ctx.Check(carried.Triggers.Length == 1 && carried.Events.Length == 1 && ev is { ClassName: "AF_Teleport_Player", Orientation: not null } && carried.Triggers[0].Links.SequenceEqual([ev.Uid]),
                    $"... with the teleport's trigger linked to its destination's AF_Teleport_Player event ({carried.Triggers.Length} triggers, {carried.Events.Length} events)");
                ctx.Check(carried.AlpineMeshes.Length == 1 && carried.AlpineMeshes[0].MeshFile == effect && File.Exists(Path.Combine(onInto, effect)),
                    $"... and the teleporter's model as a spinning {effect} beside it ({string.Join(", ", carried.AlpineMeshes.Select(m => m.MeshFile))})");
                ctx.Check(module.LastOutcomes?.FirstOrDefault()?.Report?.Issues.Any(i => i.Code == LvlConvertCodes.CubeObjects && i.Message.StartsWith("Teleporters: 1 teleport", StringComparison.Ordinal)) == true,
                    "... and the report says what the teleporter became");
            }
            var without = await Convert(off, Path.Combine(root, "out-off"));
            ctx.Check(without is { Triggers.Length: 0, Events.Length: 0 } && !without.AlpineMeshes.Any(m => m.MeshFile.EndsWith(".vfx", StringComparison.OrdinalIgnoreCase)),
                "unticked, the group file has no teleporter objects");
        }
        finally { TryDelete(root); }
    }

    [SelfTest("lvl.cube-tesseract")]
    public static Task Tesseract(SelfTestContext ctx) => RealMap(ctx, LocalPaths.TesseractDirectory is { } d ? [d] : [], "media/map", "*.ogz", "turbine.ogz",
        LocalPaths.TesseractDirectoryVariable, "tesseractDirectory", passInstall: false);

    [SelfTest("lvl.cube-sauerbraten")]
    public static Task Sauerbraten(SelfTestContext ctx) => RealMap(ctx, LocalPaths.SauerbratenDirectories, "packages/base", "*.ogz", "ladder.ogz",
        LocalPaths.SauerbratenDirectoryVariable, "sauerbratenDirectory", passInstall: true);

    [SelfTest("lvl.cube-assaultcube")]
    public static Task AssaultCube(SelfTestContext ctx) => RealMap(ctx, LocalPaths.AssaultCubeDirectory is { } d ? [d] : [], "packages/maps", "*.cgz", null,
        LocalPaths.AssaultCubeDirectoryVariable, "assaultCubeDirectory", passInstall: false);

    [SelfTest("lvl.cube1")]
    public static Task Cube1(SelfTestContext ctx) => RealMap(ctx, LocalPaths.Cube1Directory is { } d ? [d] : [], "packages/base", "*.cgz", null,
        LocalPaths.Cube1DirectoryVariable, "cube1Directory", passInstall: false);

    [SelfTest("lvl.cube-models-tesseract")]
    public static Task TesseractModels(SelfTestContext ctx) => RealMap(ctx, LocalPaths.TesseractDirectory is { } d ? [d] : [], "media/map", "*.ogz", "test_model.ogz",
        LocalPaths.TesseractDirectoryVariable, "tesseractDirectory", passInstall: false, models: true);

    [SelfTest("lvl.cube-models-assaultcube")]
    public static Task AssaultCubeModels(SelfTestContext ctx) => RealMap(ctx, LocalPaths.AssaultCube13Directory is { } d ? [d] : [], "packages/maps", "*.cgz", "ac_complex.cgz",
        LocalPaths.AssaultCube13DirectoryVariable, "assaultCube13Directory", passInstall: false, models: true);

    /// <summary>
    /// One real map of a game converts through the import with its textures copied: <paramref name="preferred"/> when the
    /// install has it, else the smallest map. The install is found from the map as a user's import finds it, except where
    /// the sample install is split over several folders (<paramref name="passInstall"/>).
    /// </summary>
    private static async Task RealMap(SelfTestContext ctx, IReadOnlyList<string> roots, string maps, string pattern, string? preferred, string variable, string key, bool passInstall, bool models = false)
    {
        if (Module(ctx) is not { } module) { ctx.Skip("no levels module in this build"); return; }
        if (roots.Count == 0) { ctx.Skip("no sample install: " + LocalPaths.HowToSet(variable, key)); return; }
        string mapFolder = Path.Combine(roots[0], maps);
        if (!Directory.Exists(mapFolder)) { ctx.Skip($"no {maps} folder in {roots[0]}"); return; }
        var files = Directory.EnumerateFiles(mapFolder, pattern, SearchOption.AllDirectories).ToList();
        string? map = files.FirstOrDefault(f => preferred is not null && Path.GetFileName(f).Equals(preferred, StringComparison.OrdinalIgnoreCase))
            ?? files.OrderBy(f => new FileInfo(f).Length).ThenBy(f => f, StringComparer.Ordinal).FirstOrDefault();
        if (map is null) { ctx.Skip($"no {pattern} map in {mapFolder}"); return; }

        string folder = TempFolder("cube-real");
        try
        {
            var watch = Stopwatch.StartNew();
            var main = await module.ConvertFileToRfgAsync(map, Choice(folder), passInstall ? roots : null);
            var outcome = module.LastOutcomes?.FirstOrDefault();
            string name = Path.GetFileName(map);
            if (main is null && outcome?.Report?.Issues.FirstOrDefault(i => i.Severity == LvlIssueSeverity.Error) is { } refused && refused.Message.Contains("not converted yet", StringComparison.Ordinal))
            {
                ctx.Check(outcome.Error == refused.Message && outcome.Written.Count == 0, $"{name}: .cgz conversion is not in yet, reported cleanly ({outcome.Error})");
                return;
            }
            var tgas = outcome?.Written.Where(f => f.EndsWith(".tga", StringComparison.OrdinalIgnoreCase)).ToList() ?? [];
            ctx.Check(main is not null && outcome is { Report.HasErrors: false } && tgas.Count > 0 && tgas.All(File.Exists),
                $"{name} to .rfg with {tgas.Count} textures copied ({watch.ElapsedMilliseconds} ms; {outcome?.Error})");
            if (main is not null && File.Exists(main))
            {
                var group = RfgReader.Read(File.ReadAllBytes(main), Path.GetFileName(main));
                ctx.Check(group.Problems.Length == 0 && group.AllBrushes.Any(b => b.IsAir), $"... which reads back ({group.AllBrushes.Count()} brushes, {group.AllBrushes.Count(b => b.IsAir)} air)");
                var meshes = group.Groups.SelectMany(g => g.Objects.AlpineMeshes).ToList();
                var v3ms = outcome!.Written.Where(f => f.EndsWith(".v3m", StringComparison.OrdinalIgnoreCase) && File.Exists(f)).Select(Path.GetFileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
                ctx.Check(meshes.All(m => v3ms.Contains(m.MeshFile)) && (!models || meshes.Count > 0 && v3ms.Count > 0), $"... with {meshes.Count} map models as Alpine static meshes of {v3ms.Count} .v3m files written beside it");
            }
            if (models && outcome?.Report is { } modelReport)
                foreach (var issue in modelReport.Issues.Where(i => i.Code == LvlConvertCodes.CubeObjects && i.Message.Contains("map model", StringComparison.OrdinalIgnoreCase)).Take(4)) ctx.Log("    " + issue);
            if (outcome?.Report is { } report)
                foreach (var issue in report.Issues.Where(i => i.Code is LvlConvertCodes.CubeLevel or LvlConvertCodes.CubeBrushBudget or LvlConvertCodes.CubeTextures).Take(6)) ctx.Log("    " + issue);
        }
        finally { TryDelete(folder); }
    }

    [ScreenshotDialog("lvl.convert-cube")]
    public static Window? ConvertDialogCube(ScreenshotContext ctx) => CubeWindow(ctx, "turbine.ogz", CubeGame.Tesseract);

    [ScreenshotDialog("lvl.convert-cube-cgz")]
    public static Window? ConvertDialogCubeCgz(ScreenshotContext ctx) => CubeWindow(ctx, "ac_desert.cgz", CubeGame.AssaultCube);

    private static Window? CubeWindow(ScreenshotContext ctx, string name, CubeGame game)
    {
        if (ctx.Shell.Modules.OfType<LvlModule>().FirstOrDefault() is not { } module) return null;
        return new LvlConvertWindow(ctx.Shell.Dialogs, [name], null, Path.Combine(Path.GetTempPath(), "maps"), module.Settings, LvlConvertTarget.Rfg, LvlModule.RfgAvailable, cubeGame: game)
        {
            Owner = ctx.MainWindow,
        };
    }

    [ScreenshotDialog("lvl.report-cube")]
    public static Window? ReportDialogCube(ScreenshotContext ctx)
    {
        // a map over the brush budget, so the warning shows among the notes
        var conversion = LvlModule.CubeMapToRfg(CheckerOgz(32), Path.Combine(Path.GetTempPath(), "checker.ogz"), new LvlConvertOptions(), [], CancellationToken.None);
        var outcome = new LvlConvertOutcome("checker.ogz", conversion.Report, [Path.Combine(Path.GetTempPath(), "maps", "checker.rfg")], null);
        return new LvlReportWindow("Converted checker.ogz to .rfg: 1 file written.", [outcome]) { Owner = ctx.MainWindow };
    }

    // ---------------------------------------------------------------- tiny maps (written here, never game data)

    private static void I32(Stream s, int v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteInt32LittleEndian(b, v); s.Write(b); }
    private static void U16(Stream s, int v) { Span<byte> b = stackalloc byte[2]; BinaryPrimitives.WriteUInt16LittleEndian(b, (ushort)v); s.Write(b); }
    private static void F32(Stream s, float v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteSingleLittleEndian(b, v); s.Write(b); }

    private static byte[] Gzip(byte[] raw)
    {
        var o = new MemoryStream();
        using (var z = new GZipStream(o, CompressionLevel.Fastest, leaveOpen: true)) z.Write(raw);
        return o.ToArray();
    }

    /// <summary>
    /// A Sauerbraten map (OCTA version 33, game "fps"): its header, a light and a player start, and the octree written by
    /// <paramref name="tree"/> (each leaf a type byte, 1 empty or 2 solid, and six texture slots).
    /// </summary>
    private static byte[] Ogz(int worldSize, Action<Stream> tree, (float X, float Y, float Z, int Type, int A1, int A2)[]? more = null)
    {
        more ??= [];
        var s = new MemoryStream();
        s.Write(Encoding.Latin1.GetBytes("OCTA"));
        I32(s, 33); I32(s, 40); I32(s, worldSize); I32(s, 2 + more.Length);
        I32(s, 0); I32(s, 0); I32(s, 0); I32(s, 0); I32(s, 0); // PVS, lightmaps, blend map, variables, texture slots
        s.WriteByte(3); s.Write(Encoding.Latin1.GetBytes("fps")); s.WriteByte(0);
        U16(s, 0); U16(s, 0); // entity extra bytes, game data
        U16(s, 2); U16(s, 0); U16(s, 1); // texture MRU
        void Entity(float x, float y, float z, int type, int a1, int a2, int a3, int a4)
        {
            F32(s, x); F32(s, y); F32(s, z);
            foreach (int a in new[] { a1, a2, a3, a4, 0 }) U16(s, a);
            s.WriteByte((byte)type); s.WriteByte(0);
        }
        float c = worldSize / 4f;
        Entity(c, c, c, 1, worldSize, 255, 200, 160); // a light
        Entity(c, c, 1, 3, 90, 0, 0, 0); // a player start
        foreach (var e in more) Entity(e.X, e.Y, e.Z, e.Type, e.A1, e.A2, 0, 0);
        tree(s);
        return Gzip(s.ToArray());
    }

    /// <summary><see cref="TinyOgz"/> with a teleport (19: tag 1, the game's model) in one cube and its destination (20: yaw 90, tag 1) in the other.</summary>
    internal static byte[] TeleporterOgz() => Ogz(16, s => { for (int i = 0; i < 8; i++) Leaf(s, i >= 2); }, [(3, 4, 1, 19, 1, 0), (12, 4, 1, 20, 90, 1)]);

    private static void Leaf(Stream s, bool solid)
    {
        s.WriteByte(solid ? (byte)2 : (byte)1);
        for (int i = 0; i < 6; i++) U16(s, 1);
    }

    /// <summary>A 16-unit world: two empty 8-unit cubes side by side (one room), the rest solid.</summary>
    internal static byte[] TinyOgz() => Ogz(16, s => { for (int i = 0; i < 8; i++) Leaf(s, i >= 2); });

    /// <summary>A world of 1-unit cubes, empty and solid in turn: one air brush per empty cube.</summary>
    internal static byte[] CheckerOgz(int worldSize) => Ogz(worldSize, s =>
    {
        void Node(int x, int y, int z, int size)
        {
            if (size == 1) { Leaf(s, ((x + y + z) & 1) != 0); return; }
            s.WriteByte(0); // eight children follow
            int h = size / 2;
            for (int i = 0; i < 8; i++) Node(x + (i & 1) * h, y + ((i >> 1) & 1) * h, z + ((i >> 2) & 1) * h, h);
        }
        int half = worldSize / 2;
        for (int i = 0; i < 8; i++) Node((i & 1) * half, ((i >> 1) & 1) * half, ((i >> 2) & 1) * half, half);
    });

    /// <summary>A Cube 1 map (CUBE version 5, a 64 by 64 grid): an 8 by 8 room 16 high in the middle, the rest solid.</summary>
    internal static byte[] TinyCgz()
    {
        const int size = 64;
        var s = new MemoryStream();
        s.Write(Encoding.Latin1.GetBytes("CUBE"));
        I32(s, 5); I32(s, 980); I32(s, 6); I32(s, 0);
        s.Write(new byte[128 + 768]); // title, texture lists
        I32(s, -100000); s.Write(new byte[4]); // water level and colour
        I32(s, 0); I32(s, 0); I32(s, 0); I32(s, 0); // revision, ambient, flags, timestamp
        s.Write(new byte[40]);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                if (x is >= 28 and < 36 && y is >= 28 and < 36)
                {
                    // open space: floor, ceiling, wall / floor / ceiling textures, vdelta, upper wall texture, tag
                    s.WriteByte(4); s.WriteByte(0); s.WriteByte(16); s.WriteByte(2); s.WriteByte(3); s.WriteByte(4); s.WriteByte(0); s.WriteByte(2); s.WriteByte(0);
                }
                else { s.WriteByte(0); s.WriteByte(2); s.WriteByte(0); } // solid: wall texture, vdelta
            }
        }
        return Gzip(s.ToArray());
    }
}
