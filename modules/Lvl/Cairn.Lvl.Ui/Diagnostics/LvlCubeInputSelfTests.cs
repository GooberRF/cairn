using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Cairn.Lvl.Conversion;
using Cairn.Lvl.Model;
using Cairn.Lvl.Ui.Dialogs;
using Cairn.Ui.Diagnostics;

namespace Cairn.Lvl.Ui.Diagnostics;

/// <summary>
/// Checks of what the Cube engine import accepts and offers, run with <c>Cairn.exe --selftest-only lvl.cube-*</c>: the
/// scale field in a culture with a decimal comma and with bad values, files that are not maps, and the choices a
/// <c>.cgz</c> map gets (the object kinds its game has; no detail level).
/// </summary>
internal static class LvlCubeInputSelfTests
{
    private static LvlModule? Module(SelfTestContext ctx) => ctx.Shell.Modules.OfType<LvlModule>().FirstOrDefault();

    [SelfTest("lvl.cube-scale-field")]
    public static Task ScaleField(SelfTestContext ctx)
    {
        if (Module(ctx) is not { } module) { ctx.Skip("no levels module in this build"); return Task.CompletedTask; }
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        var window = new LvlConvertWindow(ctx.Shell.Dialogs, ["turbine.ogz"], null, Path.Combine(Path.GetTempPath(), "levels"), module.Settings, LvlConvertTarget.Rfg, rfgAvailable: true, cubeGame: CubeGame.Tesseract);
        try
        {
            var box = window.CubeScaleBox;
            if (!ctx.Check(box is not null, "the window has a scale box")) return Task.CompletedTask;
            ctx.Check(box!.Text == "0,09375", $"de-DE shows the default with a decimal comma ({box.Text})");
            foreach (var (text, expected) in new (string, float?)[] { ("0,2", 0.2f), ("0.25", 0.25f), ("10", 10f), ("0,001", 0.001f) })
            {
                box.Text = text;
                ctx.Check(window.ConvertButton.IsEnabled && window.Current() is { } c && c.Options.Cube.ScaleFor(CubeGame.Tesseract) == expected,
                    $"'{text}' is accepted as {expected} ({window.Current()?.Options.Cube.Scale})");
            }
            foreach (string bad in new[] { "", "0", "-1", "10,5", "1e30", "NaN", "abc", "0,0001" })
            {
                box.Text = bad;
                ctx.Check(!window.ConvertButton.IsEnabled, $"'{bad}' turns Convert off");
            }
            box.Text = "0,5";
            ctx.Check(window.ConvertButton.IsEnabled && window.Current()?.Options.Cube.Scale == 0.5f, "a good value after bad ones turns Convert back on");
        }
        finally
        {
            window.Close();
            CultureInfo.CurrentCulture = culture;
        }
        return Task.CompletedTask;
    }

    [SelfTest("lvl.cube-not-maps")]
    public static async Task NotMaps(SelfTestContext ctx)
    {
        if (Module(ctx) is not { } module) { ctx.Skip("no levels module in this build"); return; }
        string folder = Path.Combine(Path.GetTempPath(), $"cairn-cube-{Environment.ProcessId}-{Guid.NewGuid().ToString("N")[..6]}");
        Directory.CreateDirectory(folder);
        try
        {
            var choice = new LvlConvertChoice(new LvlConvertOptions { Target = LvlConvertTarget.Rfg }, LvlOutputPlace.Folder, Path.Combine(folder, "out"), Replace: false);
            foreach (var (name, bytes) in new (string, byte[])[]
            {
                ("text.ogz", "not a map"u8.ToArray()),
                ("empty.cgz", []),
                ("gzip.ogz", Gzip("OCTA"u8.ToArray())),
                ("swapped.cgz", LvlCubeSelfTests.TinyOgz()),
                ("swapped.ogz", LvlCubeSelfTests.TinyCgz()),
            })
            {
                string path = Path.Combine(folder, name);
                File.WriteAllBytes(path, bytes);
                string? written = null;
                Exception? thrown = null;
                try { written = await module.ConvertFileToRfgAsync(path, choice); }
                catch (Exception e) { thrown = e; }
                var outcome = module.LastOutcomes?.FirstOrDefault();
                ctx.Check(thrown is null && written is null && (!Directory.Exists(Path.Combine(folder, "out")) || !Directory.EnumerateFiles(Path.Combine(folder, "out")).Any()),
                    $"{name}: refused, nothing written ({thrown?.GetType().Name} {thrown?.Message}{outcome?.Error})");
            }
        }
        finally
        {
            try { Directory.Delete(folder, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    [SelfTest("lvl.cube-cgz-choices")]
    public static async Task CgzChoices(SelfTestContext ctx)
    {
        if (Module(ctx) is not { } module) { ctx.Skip("no levels module in this build"); return; }
        string temp = Path.Combine(Path.GetTempPath(), "levels");
        static bool Offers(DependencyObject root, string text) =>
            LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>().Any(c => c is CheckBox { Content: string s } && s == text || Offers(c, text));
        foreach (var (game, name, pads) in new (CubeGame, string, bool)[] { (CubeGame.AssaultCube, "ac_desert.cgz", false), (CubeGame.Cube1, "tut1.cgz", true), (CubeGame.Sauerbraten, "ladder.ogz", true) })
        {
            var window = new LvlConvertWindow(ctx.Shell.Dialogs, [name], null, temp, module.Settings, LvlConvertTarget.Rfg, rfgAvailable: true, cubeGame: game);
            try
            {
                ctx.Check(Offers(window, "Jump pads") == pads && Offers(window, "Lights"), $"{name}: {(pads ? "offers" : "does not offer")} jump pads ({game})");
            }
            finally { window.Close(); }
        }

        // a detail level chosen for an .ogz is neither applied to a .cgz nor named in its report
        string folder = Path.Combine(Path.GetTempPath(), $"cairn-cube-{Environment.ProcessId}-{Guid.NewGuid().ToString("N")[..6]}");
        Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "tiny.cgz");
            File.WriteAllBytes(path, LvlCubeSelfTests.TinyCgz());
            var choice = new LvlConvertChoice(new LvlConvertOptions { Target = LvlConvertTarget.Rfg, Cube = new CubeConvertOptions { DetailLevel = 8, CopyTextures = false } },
                LvlOutputPlace.Folder, Path.Combine(folder, "out"), Replace: false);
            var written = await module.ConvertFileToRfgAsync(path, choice);
            var report = module.LastOutcomes?.FirstOrDefault()?.Report;
            ctx.Check(written is not null && report is not null && !report.Issues.Any(i => i.Message.Contains("detail level", StringComparison.OrdinalIgnoreCase)),
                $"a .cgz converts without the detail level remembered for .ogz maps ({report?.Issues.FirstOrDefault(i => i.Message.Contains("detail level", StringComparison.OrdinalIgnoreCase))?.Message})");
        }
        finally
        {
            try { Directory.Delete(folder, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    private static byte[] Gzip(byte[] raw)
    {
        var o = new MemoryStream();
        using (var z = new System.IO.Compression.GZipStream(o, System.IO.Compression.CompressionLevel.Fastest, leaveOpen: true)) z.Write(raw);
        return o.ToArray();
    }
}
