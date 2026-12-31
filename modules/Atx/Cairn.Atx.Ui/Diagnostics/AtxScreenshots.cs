using System.IO;
using System.Windows;
using Cairn.Atx.Ui.ViewModels;
using Cairn.Atx.Ui.Views.Dialogs;
using Cairn.Ui.Diagnostics;

namespace Cairn.Atx.Ui.Diagnostics;

/// <summary>ATX dialogs for <c>--dialog name</c> screenshot runs, over the active .atx (or the hazard_strip sample).</summary>
internal static class AtxScreenshots
{
    private static DocumentViewModel Document(ScreenshotContext ctx)
    {
        if (ctx.Shell.ActiveDocument is DocumentViewModel active) return active;
        string? samples = AtxSelfTestSupport.SamplesFolder();
        var doc = samples is null
            ? (DocumentViewModel)AtxModule.DocumentKind.CreateNew()!
            : (DocumentViewModel)AtxModule.DocumentKind.Open(Path.Combine(samples, "hazard_strip.atx"));
        ctx.Shell.AddDocument(doc);
        AtxSelfTestSupport.Pump(300);
        return doc;
    }

    private static Window Shown(Window window)
    {
        window.Show();
        AtxSelfTestSupport.Pump(300);
        return window;
    }

    [ScreenshotDialog("atx-vpp-browser")]
    public static Window VppBrowser(ScreenshotContext ctx) => Shown(VppBrowserDialog.CreateForCapture(ctx.MainWindow, Document(ctx)));

    [ScreenshotDialog("atx-add-sequence")]
    public static Window AddSequence(ScreenshotContext ctx) => Shown(AddSequenceDialog.CreateForCapture(ctx.MainWindow, Document(ctx)));

    [ScreenshotDialog("atx-bulk-timing")]
    public static Window BulkTiming(ScreenshotContext ctx) => Shown(BulkTimingDialog.CreateForCapture(ctx.MainWindow, Document(ctx)));

    /// <summary>The whole Texture settings form at the width of its pane, with the shut groups opened.</summary>
    [ScreenshotDialog("atx-settings-form")]
    public static Window SettingsForm(ScreenshotContext ctx)
    {
        var header = Document(ctx).Header;
        header.Rendering.IsExpanded = true;
        return Form(ctx, header);
    }

    /// <summary>The same form with the maps opened and scrolled to them.</summary>
    [ScreenshotDialog("atx-settings-maps")]
    public static Window SettingsMaps(ScreenshotContext ctx)
    {
        var header = Document(ctx).Header;
        foreach (var group in header.MapGroups) group.IsExpanded = true;
        var window = Form(ctx, header);
        ((System.Windows.Controls.ScrollViewer?)Find(window, v => v is System.Windows.Controls.ScrollViewer))?.ScrollToEnd();
        AtxSelfTestSupport.Pump(300);
        return window;
    }

    private static DependencyObject? Find(DependencyObject root, Func<DependencyObject, bool> wanted)
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (wanted(child)) return child;
            if (Find(child, wanted) is { } found) return found;
        }
        return null;
    }

    private static Window Form(ScreenshotContext ctx, HeaderViewModel header)
    {
        var window = new Window { Width = 360, Height = 1080, Title = "Texture settings", Owner = ctx.MainWindow, Content = new Views.HeaderView { DataContext = header } };
        window.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, "App.PaneBackground");
        return Shown(window);
    }

    /// <summary>The preview at a size that shows the surface well, a little scrolled and in half light.</summary>
    [ScreenshotDialog("atx-surface")]
    public static Window Surface(ScreenshotContext ctx)
    {
        var doc = Document(ctx);
        var window = new Window { Width = 640, Height = 760, Title = "Preview", Owner = ctx.MainWindow, Content = new Views.PreviewView { DataContext = doc } };
        window.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, "App.PaneBackground");
        Shown(window);
        doc.Preview.Light = 70;
        doc.Preview.Play();
        for (int i = 0; i < 8; i++) doc.Preview.Tick(0.2);
        doc.Preview.Pause();
        AtxSelfTestSupport.Pump(300);
        return window;
    }

    [ScreenshotDialog("atx-vbm-import")]
    public static Window? VbmImport(ScreenshotContext ctx)
    {
        string path = Path.Combine(Path.GetTempPath(), "cairn-atx-shot", "glow_anim.vbm");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, AtxFlowTests.Vbm(6));
        var source = VbmImportSource.FromFile(path);
        var load = VbmImportLoader.Load(source);
        if (load.Bytes is null || load.Info is null) return null;
        return Shown(VbmImportDialog.CreateForCapture(ctx.MainWindow, AtxModule.Workspace!, source, load.Bytes, load.Info));
    }
}
