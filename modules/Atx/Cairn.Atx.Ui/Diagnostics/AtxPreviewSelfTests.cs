using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using Cairn.Atx.Ui.Preview;
using Cairn.Ui.Diagnostics;
using Cairn.Ui.Modules;

namespace Cairn.Atx.Ui.Diagnostics;

/// <summary>Self-tests of the read-only animated texture preview other modules embed (<c>IAssetPreviewProvider</c>).</summary>
public static class AtxPreviewSelfTests
{
    private static List<string> SampleFiles()
    {
        var list = new List<string>();
        if (LocalPaths.RepositoryRoot is { } root && Directory.Exists(Path.Combine(root, "samples", "atx")))
            list.AddRange(Directory.GetFiles(Path.Combine(root, "samples", "atx"), "*.atx").OrderBy(f => f, StringComparer.OrdinalIgnoreCase));
        if (LocalPaths.Research is { } research && Directory.Exists(Path.Combine(research, "atx_workbench")))
            list.AddRange(Directory.GetFiles(Path.Combine(research, "atx_workbench"), "*.atx", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).Take(3));
        return list;
    }

    private static AtxModule Module(SelfTestContext ctx) => ctx.Shell.Modules.OfType<AtxModule>().FirstOrDefault() ?? new AtxModule();

    /// <summary>
    /// A preview for a loose file: frames resolve next to it first, as they would beside the file in a
    /// packfile (the module's own provider has only the name and resolves through the game data).
    /// </summary>
    private static FrameworkElement Create(SelfTestContext ctx, string path) =>
        new AtxPreview(File.ReadAllBytes(path), Path.GetFileName(path), () => ctx.Shell.Assets.ResolverFor(Path.GetDirectoryName(path)));

    [SelfTest("atx.previews-render")]
    public static async Task PreviewsRenderAndCollect(SelfTestContext ctx)
    {
        var files = SampleFiles();
        if (files.Count == 0) { ctx.Skip("no sample .atx files found"); return; }
        var module = Module(ctx);
        ctx.Check(module.CanPreview("a.ATX") && !module.CanPreview("a.vfx"), "CanPreview takes .atx only");
        var timer = System.Diagnostics.Stopwatch.StartNew();
        var viaModule = module.CreatePreview(File.ReadAllBytes(files[0]), Path.GetFileName(files[0]));
        ctx.Check(viaModule is AtxPreview && timer.ElapsedMilliseconds < 200, $"the module creates an AtxPreview ({timer.ElapsedMilliseconds} ms)");
        (viaModule as IDisposable)?.Dispose();
        string shots = PreviewTestKit.ShotsFolder(ctx);
        var window = PreviewTestKit.Host();
        try
        {
            foreach (var path in files)
            {
                var weak = await RenderOneAsync(ctx, window, path, shots);
                ctx.Check(await PreviewTestKit.CollectedAsync(weak), $"{Path.GetFileName(path)}: preview collectable after Dispose");
            }
        }
        finally { window.Close(); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task<WeakReference> RenderOneAsync(SelfTestContext ctx, Window window, string path, string shots)
    {
        string name = Path.GetFileName(path);
        AtxPreview? preview = (AtxPreview)Create(ctx, path);
        var weak = new WeakReference(preview);
        window.Content = preview;
        await preview.Loading;
        await PreviewTestKit.SettleAsync();
        bool broken = name.StartsWith("broken", StringComparison.OrdinalIgnoreCase);
        ctx.Log($"{name}: {preview.FramesShown} frames shown, frame {preview.CurrentFrame}; message: {preview.Message ?? "none"}");
        if (!broken) ctx.Check(preview.FramesShown > 0 || preview.Message?.Contains("not found", StringComparison.Ordinal) == true,
            $"{name}: frames composited, or the missing frame file named ({preview.FramesShown} frames)");
        int first = preview.CurrentFrame;
        await Task.Delay(600);
        if (!broken && preview.FramesShown > 1) ctx.Log($"{name}: frame {first} -> {preview.CurrentFrame} after 0.6 s");
        int colours = PreviewTestKit.SavePng(preview, Path.Combine(shots, "atx_" + Path.GetFileNameWithoutExtension(name) + ".png"));
        ctx.Log($"{name}: {colours} colours in the capture");
        ctx.Check(colours > 2, $"{name}: capture is not blank ({colours} colours)");
        window.Content = null;
        preview.Dispose();
        preview = null;
        return weak;
    }

    [SelfTest("atx.previews-rapid")]
    public static async Task RapidCreateDispose(SelfTestContext ctx)
    {
        var files = SampleFiles();
        if (files.Count == 0) { ctx.Skip("no sample .atx files found"); return; }
        var window = PreviewTestKit.Host();
        try
        {
            await PreviewTestKit.IdleAsync();
            double before = PreviewTestKit.ManagedMegabytes();
            var weaks = await CycleAsync(ctx, window, files, 50);
            await PreviewTestKit.SettleAsync();
            int alive = 0;
            foreach (var w in weaks) if (!await PreviewTestKit.CollectedAsync(w)) alive++;
            double after = PreviewTestKit.ManagedMegabytes();
            ctx.Log($"managed memory {before:0.0} MB -> {after:0.0} MB after 50 previews; {alive} still alive");
            ctx.Check(alive == 0, $"every preview collectable ({alive} of {weaks.Count} alive)");
            ctx.Check(after - before < 30, $"memory growth below 30 MB ({after - before:0.0} MB)");
        }
        finally { window.Close(); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task<List<WeakReference>> CycleAsync(SelfTestContext ctx, Window window, List<string> files, int count)
    {
        var weaks = new List<WeakReference>();
        IDisposable? previous = null;
        for (int i = 0; i < count; i++)
        {
            var preview = Create(ctx, files[i % files.Count]);
            weaks.Add(new WeakReference(preview));
            window.Content = preview;
            previous?.Dispose();
            previous = preview as IDisposable;
            // arrowing through a list: some previews get to load, most are replaced first
            await System.Windows.Threading.Dispatcher.Yield(i % 5 == 0 ? System.Windows.Threading.DispatcherPriority.ApplicationIdle : System.Windows.Threading.DispatcherPriority.Background);
        }
        window.Content = null;
        previous?.Dispose();
        return weaks;
    }

    [SelfTest("atx.previews-siblings")]
    public static async Task PreviewUsesSiblings(SelfTestContext ctx)
    {
        string? path = SampleFiles().FirstOrDefault(p => Path.GetFileName(p).Equals("hazard_strip.atx", StringComparison.OrdinalIgnoreCase));
        if (path is null) { ctx.Skip("samples/atx/hazard_strip.atx not found"); return; }
        // The sample with its frames and mask renamed to names no game data has, offered only as siblings
        // (the provider itself resolves through the game data; nothing next to the file is searched).
        string folder = Path.GetDirectoryName(path)!;
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(File.ReadAllText(path).Replace("hazard_strip_", "cairnsib_hs_", StringComparison.OrdinalIgnoreCase));
        var files = Directory.GetFiles(folder, "hazard_strip_*.tga")
            .Select(f => new KeyValuePair<string, byte[]>(Path.GetFileName(f).Replace("hazard_strip_", "cairnsib_hs_", StringComparison.OrdinalIgnoreCase), File.ReadAllBytes(f)))
            .ToList();
        var resolver = ctx.Shell.Assets.Resolver;
        foreach (var (name, _) in files) ctx.Check(resolver.Resolve(name) is null, $"{name}: not in the game data");
        var siblings = AssetSiblings.FromMemory("siblings.vpp", files);
        var module = Module(ctx);
        string shots = PreviewTestKit.ShotsFolder(ctx);
        var window = PreviewTestKit.Host();
        try
        {
            var preview = (AtxPreview)module.CreatePreview(bytes, "cairnsib_hs.atx", siblings)!;
            window.Content = preview;
            await preview.Loading;
            await PreviewTestKit.SettleAsync();
            ctx.Log($"with siblings: {preview.FramesShown} frames; message {preview.Message ?? "none"}; reads {string.Join(", ", files.Select(f => $"{f.Key}={siblings.ReadCount(f.Key)}"))}");
            ctx.Check(preview.FramesShown == 8 && preview.Message is null, $"all 8 frames composited from the siblings ({preview.FramesShown})");
            ctx.Check(files.All(f => siblings.ReadCount(f.Key) > 0), "every frame and the mask were read from the siblings");
            int colours = PreviewTestKit.SavePng(preview, Path.Combine(shots, "atx_siblings.png"));
            ctx.Check(colours > 2, $"capture is not blank ({colours} colours)");
            window.Content = null;
            preview.Dispose();

            var without = (AtxPreview)module.CreatePreview(bytes, "cairnsib_hs.atx")!;
            await without.Loading;
            ctx.Check(without.FramesShown == 0 && without.Message?.Contains("not found", StringComparison.Ordinal) == true, $"without siblings the frames are missing ({without.Message ?? "no message"})");
            without.Dispose();
        }
        finally { window.Close(); }
    }

    /// <summary>
    /// The preview's surface, checked in the rendered picture: a texture of four coloured quarters (red,
    /// green / blue, white with less alpha) through a document and the real view.
    /// </summary>
    [SelfTest("atx.preview-surface")]
    public static async Task Surface(SelfTestContext ctx)
    {
        string dir = Path.Combine(Path.GetTempPath(), "cairn-atx-flow", "surface");
        Directory.CreateDirectory(dir);
        const int Size = 16;
        var picture = new Cairn.Formats.Imaging.BgraImage(Size, Size);
        var grey = new Cairn.Formats.Imaging.BgraImage(2, 2);
        for (int i = 0; i < Size * Size; i++)
        {
            bool right = i % Size >= Size / 2, low = i / Size >= Size / 2;
            byte[] colour = (right, low) switch { (false, false) => [0, 0, 200, 255], (true, false) => [0, 200, 0, 255], (false, true) => [200, 0, 0, 255], _ => [200, 200, 200, 100] };
            colour.CopyTo(picture.Pixels, i * 4);
        }
        for (int i = 0; i < 4; i++) new byte[] { (byte)(i % 2 == 0 ? 60 : 180), (byte)(i % 2 == 0 ? 60 : 180), (byte)(i % 2 == 0 ? 60 : 180), 255 }.CopyTo(grey.Pixels, i * 4);
        SavePicture(picture, Path.Combine(dir, "cairn_quarters.png"));
        SavePicture(grey, Path.Combine(dir, "cairn_grain.png"));
        string path = Path.Combine(dir, "surface.atx");
        const string Frame = "\n[[frame]]\nfile = \"cairn_quarters.png\"\n";
        string shots = PreviewTestKit.ShotsFolder(ctx);
        var window = PreviewTestKit.Host(460, 640);
        try
        {
            // Points are texture coordinates: 0 to 1 is the texture itself, u to the right and v down.
            async Task Check(string what, string sections, double seconds, double light, params (double U, double V, string Colour)[] points)
            {
                File.WriteAllText(path, sections + Frame);
                using var doc = (ViewModels.DocumentViewModel)AtxModule.DocumentKind.Open(path);
                var view = new Views.PreviewView { DataContext = doc };
                window.Content = view;
                doc.Preview.Light = light;
                await PreviewTestKit.SettleAsync();
                if (seconds > 0)
                {
                    doc.Preview.Play();
                    for (double t = 0; t < seconds - 1e-9; t += 0.25) doc.Preview.Tick(0.25);
                    doc.Preview.Pause();
                    await PreviewTestKit.IdleAsync();
                }
                PreviewTestKit.SavePng(view, Path.Combine(shots, $"atx_surface_{what.Replace(' ', '_')}.png"));
                var surface = view.FrameImage;
                double span = doc.Preview.Tile ? 3 : 1, from = doc.Preview.Tile ? -1 : 0;
                var wrong = points.Select(p => (p, Got: Name(surface, (p.U - from) / span, (p.V - from) / span))).Where(r => r.Got != r.p.Colour).ToList();
                ctx.Check(wrong.Count == 0, wrong.Count == 0 ? $"{what}: {points.Length} points as expected"
                    : $"{what}: {string.Join("; ", wrong.Select(r => $"({r.p.U}, {r.p.V}) is {r.Got}, not {r.p.Colour}"))}");
                window.Content = null;
            }

            await Check("no settings", "", 0, 100, (0.25, 0.25, "red"), (0.75, 0.25, "green"), (0.25, 0.75, "blue"));
            await Check("repeat", "[render]\nwrap_u = \"repeat\"\n", 0, 100,
                (0.25, 0.25, "red"), (-0.75, 0.25, "red"), (-0.25, 0.25, "green"), (1.25, 0.25, "red"), (0.25, -0.75, "red"), (0.25, -0.25, "blue"), (0.25, 1.25, "red"));
            await Check("clamp across", "[render]\nwrap_u = \"clamp\"\n", 0, 100,
                (-0.75, 0.25, "red"), (-0.25, 0.25, "red"), (1.25, 0.25, "green"), (1.75, 0.25, "green"), (0.25, -0.75, "red"), (0.25, -0.25, "blue"));
            await Check("mirror down", "[render]\nwrap_v = \"mirror\"\n", 0, 100,
                (0.25, -0.75, "blue"), (0.25, -0.25, "red"), (0.25, 1.25, "blue"), (0.25, 1.75, "red"), (-0.75, 0.25, "red"), (-0.25, 0.25, "green"));
            // After 1 s at a quarter of a tile the picture is that much further left and up.
            await Check("scroll", "[render]\nscroll_u = 0.25\nscroll_v = 0.25\n", 1, 100,
                (0.125, 0.125, "red"), (0.375, 0.125, "green"), (0.625, 0.125, "green"), (0.875, 0.125, "red"), (0.125, 0.375, "blue"));
            await Check("scroll clamped", "[render]\nwrap_u = \"clamp\"\nscroll_u = -0.5\n", 1, 100,
                (0.25, 0.25, "red"), (0.875, 0.25, "red"), (1.25, 0.25, "green"), (-0.75, 0.25, "red"));
            await Check("alpha test", "[render]\nalpha_test = 0.5\n", 0, 100, (0.25, 0.25, "red"), (0.75, 0.75, "nothing"));
            await Check("no alpha test", "[render]\nalpha_test = 0.25\n", 0, 100, (0.75, 0.75, "white, see-through"));
            await Check("dark", "", 0, 50, (0.25, 0.25, "dark red"));
            await Check("self illumination", "[render]\nself_illumination = 0.5\n", 0, 0, (0.25, 0.25, "dark red"), (0.75, 0.25, "dark green"));
            // The grain's two pixels are half and one and a half times its average, blended a little into each other.
            await Check("detail", "[detail]\ntexture = \"cairn_grain.png\"\nscale = 2\n", 0, 50, (0.15, 0.25, "darker red"), (0.4, 0.25, "lighter red"));

            // Nearest shows whole texture pixels: right beside the border of two quarters nothing is mixed.
            await Check("nearest", "[render]\nfilter = \"nearest\"\n", 0, 100, (0.485, 0.25, "red"), (0.515, 0.25, "green"));

            // The glow map is black on the left and green on the right.
            const string Glow = "[glow]\ntexture = \"cairn_glow.png\"\n";
            SavePicture(Halves((0, 0, 0), (0, 200, 0)), Path.Combine(dir, "cairn_glow.png"));
            await Check("tint", "[render]\ncolor = \"808080\"\n", 0, 100, (0.25, 0.25, "dark red"), (0.75, 0.25, "dark green"));
            await Check("glow in the dark", Glow, 0, 0, (0.25, 0.25, "black"), (0.75, 0.25, "green"));
            await Check("glow colour and strength", Glow + "color = \"FF8000\"\nstrength = 0.996\n", 0, 0, (0.75, 0.25, "dark green"));
            await Check("glow turned off", Glow + "enabled = false\n", 0, 0, (0.75, 0.25, "black"));
            await Check("pulse at its start", Glow + "pulse_speed = 0.5\n", 0, 0, (0.75, 0.25, "green"));
            await Check("pulse at its other end", Glow + "pulse_speed = 0.5\n", 1, 0, (0.75, 0.25, "black"));

            // The normal map faces right on its left half and left on its right half.
            var plain = new Cairn.Formats.Imaging.BgraImage(Size, Size);
            for (int i = 0; i < Size * Size; i++) new byte[] { 100, 100, 100, 255 }.CopyTo(plain.Pixels, i * 4);
            SavePicture(plain, Path.Combine(dir, "cairn_grey.png"));
            SavePicture(Halves((218, 128, 218), (38, 128, 218)), Path.Combine(dir, "cairn_bumps.png"));
            const string Grey = "\n[[frame]]\nfile = \"cairn_grey.png\"\n";
            async Task Lamp(string what, string sections, Action<ViewModels.PreviewViewModel, Func<double, double, int>> check)
            {
                File.WriteAllText(path, sections + Grey);
                using var doc = (ViewModels.DocumentViewModel)AtxModule.DocumentKind.Open(path);
                var view = new Views.PreviewView { DataContext = doc };
                window.Content = view;
                await PreviewTestKit.SettleAsync();
                check(doc.Preview, (u, v) => { view.UpdateLayout(); return Pixel(view.FrameImage, u, v)[1]; });
                PreviewTestKit.SavePng(view, Path.Combine(shots, $"atx_surface_{what}.png"));
                window.Content = null;
            }
            await Lamp("flat", "", (p, at) => ctx.Check(!p.HasLamp && at(0.3, 0.25) == at(0.9, 0.9), $"without maps there is no lamp ({at(0.3, 0.25)}, {at(0.9, 0.9)})"));
            await Lamp("bumps", "[normal]\ntexture = \"cairn_bumps.png\"\n", (p, at) =>
            {
                p.MoveLight(0, 0.5);
                var (left, right) = (at(0.4, 0.5), at(0.6, 0.5));
                p.MoveLight(1, 0.5);
                var (left2, right2) = (at(0.4, 0.5), at(0.6, 0.5));
                ctx.Check(left2 > left + 10 && right > right2 + 10, $"bumps are brighter on the side of the lamp (lamp left: {left} and {right}, lamp right: {left2} and {right2})");
                ctx.Check(p.LightMoved && p.ResetLightCommand.CanExecute(null), "a moved lamp can be put back");
                p.ResetLightCommand.Execute(null);
                ctx.Check(!p.LightMoved && at(0.4, 0.5) is int back && back != left && back != left2, "and is back where it was");
            });
            await Lamp("highlight", "[specular]\nstrength = 0.5\n", (p, at) =>
                ctx.Check(p.HasLamp && at(0.3, 0.25) > 130 && at(0.95, 0.95) < 100, $"the highlight sits under the lamp ({at(0.3, 0.25)}, far corner {at(0.95, 0.95)})"));

            // The pane of a packfile draws the same way.
            File.WriteAllText(path, Glow + "\n[render]\ncolor = \"000000\"\n" + Frame);
            using (var pane = (AtxPreview)Create(ctx, path))
            {
                window.Content = pane;
                await pane.Loading;
                await PreviewTestKit.SettleAsync();
                string left = Name(pane.Surface, 0.25, 0.45), right = Name(pane.Surface, 0.75, 0.45);
                ctx.Check((left, right) == ("black", "green"), $"the packfile preview shows the tint and the glow ({left}, {right})");
                window.Content = null;
            }
        }
        finally { window.Close(); }

        // What a picture costs: a tile is drawn once and kept, a scroll step only places kept tiles again.
        foreach (int side in new[] { 256, 1024 })
        {
            var texture = new Cairn.Formats.Imaging.BgraImage(side, side);
            new Random(1).NextBytes(texture.Pixels);
            var map = Cairn.Atx.Playback.MipImage.WithoutAlpha(texture);
            var detail = new Cairn.Atx.Playback.SurfaceMaps(Cairn.Atx.Playback.DetailImage.Create(texture));
            var plain = new Cairn.Atx.Playback.SurfaceSettings(AlphaTest: 0.5) { Light = 0.7 };
            Time("light and alpha test", () => Cairn.Atx.Playback.SurfacePixels.RenderTile(texture, null, plain, 0, 0, 512));
            Time("with detail", () => Cairn.Atx.Playback.SurfacePixels.RenderTile(texture, detail, plain with { DetailStrength = 1 }, 0, 0, 512));
            var whole = new Cairn.Atx.Playback.MipImage(texture);
            var view = new Cairn.Atx.Playback.SurfaceView(0, 0, 1);
            var grid = new Cairn.Atx.Playback.SurfaceGrid(0, 1);
            var glow = plain with { Glow = (1, 1, 1) };
            var all = glow with { NormalStrength = 1, SpecularStrength = 0.5, SpecularNeedsMap = true };
            Time("with glow", () => Cairn.Atx.Playback.SurfacePixels.RenderView(whole, new(Glow: map), glow, view, grid));
            Time("with a normal map", () => Cairn.Atx.Playback.SurfacePixels.RenderView(whole, new(Normal: map), all, view, grid));
            Time("with normal, glow and specular maps", () => Cairn.Atx.Playback.SurfacePixels.RenderView(whole, new(null, map, map, map), all, view, grid));
            Time("with all of them and detail", () => Cairn.Atx.Playback.SurfacePixels.RenderView(whole, new(detail.Detail, map, map, map), all with { DetailStrength = 1 }, view, grid));

            void Time(string what, Action draw)
            {
                for (int i = 0; i < 3; i++) draw();
                var clock = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 10; i++) draw();
                ctx.Log($"{side}x{side} {what}: {clock.Elapsed.TotalMilliseconds / 10:0.0} ms a tile");
            }
        }
    }

    /// <summary>A picture of two colours side by side, each as red, green and blue.</summary>
    private static Cairn.Formats.Imaging.BgraImage Halves((byte R, byte G, byte B) left, (byte R, byte G, byte B) right)
    {
        var picture = new Cairn.Formats.Imaging.BgraImage(16, 16);
        for (int i = 0; i < 256; i++)
        {
            var (r, g, b) = i % 16 < 8 ? left : right;
            new byte[] { b, g, r, 255 }.CopyTo(picture.Pixels, i * 4);
        }
        return picture;
    }

    private static void SavePicture(Cairn.Formats.Imaging.BgraImage image, string path)
    {
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(Services.FrameCompositor.ToBitmap(image)));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    /// <summary>What an element shows at a fraction of its width and height: blue, green, red, alpha.</summary>
    private static byte[] Pixel(FrameworkElement element, double x, double y)
    {
        int width = (int)element.ActualWidth, height = (int)element.ActualHeight;
        var drawing = new System.Windows.Media.DrawingVisual();
        using (var context = drawing.RenderOpen())
            context.DrawRectangle(new System.Windows.Media.VisualBrush(element) { Stretch = System.Windows.Media.Stretch.None }, null, new Rect(0, 0, width, height));
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(width, height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(drawing);
        var pixel = new byte[4];
        bitmap.CopyPixels(new Int32Rect((int)(x * width), (int)(y * height), 1, 1), pixel, 4, 0);
        return pixel;
    }

    /// <summary>The same in words.</summary>
    private static string Name(FrameworkElement element, double x, double y)
    {
        var pixel = Pixel(element, x, y);
        bool Near(int b, int g, int r, int a) => Math.Abs(pixel[0] - b) < 12 && Math.Abs(pixel[1] - g) < 12 && Math.Abs(pixel[2] - r) < 12 && Math.Abs(pixel[3] - a) < 12;
        return Near(0, 0, 0, 0) ? "nothing" : Near(0, 0, 0, 255) ? "black" : Near(0, 0, 200, 255) ? "red" : Near(0, 200, 0, 255) ? "green" : Near(200, 0, 0, 255) ? "blue"
            : Near(78, 78, 78, 100) ? "white, see-through" : Near(0, 0, 100, 255) ? "dark red" : Near(0, 100, 0, 255) ? "dark green"
            : Near(0, 0, 62, 255) ? "darker red" : Near(0, 0, 138, 255) ? "lighter red"
            : $"B{pixel[0]} G{pixel[1]} R{pixel[2]} A{pixel[3]}";
    }

    [SelfTest("atx.previews-corrupt")]
    public static async Task CorruptShowsMessage(SelfTestContext ctx)
    {
        var module = Module(ctx);
        var files = SampleFiles();
        byte[] good = files.Count > 0 ? File.ReadAllBytes(files[0]) : new byte[64];
        foreach (var (what, bytes) in PreviewTestKit.Corrupt(good))
        {
            var preview = (AtxPreview)module.CreatePreview(bytes, "broken.atx")!;
            await preview.Loading;
            ctx.Check(preview.Message is { Length: > 0 } && preview.FramesShown == 0 || preview.Message is null && preview.FramesShown > 0,
                $"{what}: a message or frames, no exception ({preview.Message ?? $"{preview.FramesShown} frames"})");
            if (what == "random bytes") ctx.Check(preview.Message?.StartsWith("Cannot preview broken.atx", StringComparison.Ordinal) == true, "random bytes: the parse failure is the message");
            preview.Dispose();
        }
        ctx.Check(module.CreatePreview([1, 2, 3], "x.vfx") is null, "another type gives null");
    }
}
