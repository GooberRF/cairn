using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Cairn.Atx.Playback;

namespace Cairn.Atx.Ui.Controls;

/// <summary>
/// Draws a texture the way a face shows it: either the texture once, or a face three tiles across and
/// down (texture coordinates -1 to 2) with the wrapping of the file, moved by its scroll. The pixel work
/// (<see cref="SurfacePixels"/>) is done once per different-looking tile and kept, so moving the texture
/// only draws a few bitmaps again. With bumps, highlights or a glow no two places look the same, so then
/// the surface is drawn as one picture each time something changes.
/// </summary>
public sealed class TextureSurface : FrameworkElement
{
    /// <summary>Tiles across and down when the surface is tiled.</summary>
    public const int TiledSpan = 3;

    /// <summary>How much tile data one surface keeps; past it, everything is let go and built again as needed.</summary>
    private const long CacheBudget = 96L * 1024 * 1024;

    /// <summary>The most pixels of a surface that is drawn as one picture; larger ones are drawn coarser.</summary>
    private const long MaxViewPixels = 1536L * 1536;

    private static readonly Pen LampOutline = OutlinePen(Color.FromArgb(0xC0, 0, 0, 0), dashed: false);

    private static readonly Pen OutlineBack = OutlinePen(Color.FromArgb(0x70, 0, 0, 0), dashed: false);
    private static readonly Pen OutlineFront = OutlinePen(Color.FromArgb(0xB0, 255, 255, 255), dashed: true);

    private readonly Dictionary<(BitmapSource Frame, SurfaceTileKey Key), BitmapSource> _tiles = [];
    private long _bytes;
    private BitmapSource? _pixelsOf;
    private BgraImage? _pixels;

    private BitmapSource? _frame;
    private SurfaceSettings _settings = new();
    private SurfaceMaps _maps = SurfaceMaps.None;
    private bool _tiled;
    private double _offsetU;
    private double _offsetV;
    private bool _showLamp;

    private MipImage? _mips;
    private BgraImage? _view;
    private WriteableBitmap? _viewBitmap;

    public TextureSurface()
    {
        ClipToBounds = true;
        // Tiles meet at fractions of a pixel while the texture scrolls; smoothed edges would show as seams.
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
    }

    /// <summary>Fits the picture into the space there is, in the middle, instead of filling it.</summary>
    public bool KeepAspect { get; init; }

    /// <summary>The frame on the surface, or null.</summary>
    public BitmapSource? Frame => _frame;

    /// <summary>Sets what is drawn. Tiles already built stay in use while nothing about them has changed.</summary>
    public void Show(BitmapSource? frame, SurfaceSettings settings, SurfaceMaps maps, bool tiled)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(maps);
        if (ReferenceEquals(frame, _frame) && settings == _settings && maps == _maps && tiled == _tiled) return;
        if (settings != _settings || maps != _maps || tiled != _tiled) ForgetTiles();
        (_frame, _settings, _maps, _tiled) = (frame, settings, maps, tiled);
        if (!DrawsView) (_view, _viewBitmap) = (null, null);
        UpdateScaling();
        InvalidateVisual();
    }

    /// <summary>Marks the place the lamp hangs over, while it is being moved.</summary>
    public bool ShowLamp
    {
        get => _showLamp;
        set
        {
            if (value == _showLamp) return;
            _showLamp = value;
            InvalidateVisual();
        }
    }

    /// <summary>Moves the texture: what is added to the texture coordinates, in tiles.</summary>
    public void Scroll(double offsetU, double offsetV)
    {
        if (offsetU == _offsetU && offsetV == _offsetV) return;
        (_offsetU, _offsetV) = (offsetU, offsetV);
        InvalidateVisual();
    }

    /// <summary>Lets go of the frame and every tile.</summary>
    public void Clear()
    {
        ForgetTiles();
        _frame = null;
        _maps = SurfaceMaps.None;
        (_pixelsOf, _pixels, _mips, _view, _viewBitmap) = (null, null, null, null, null);
        InvalidateVisual();
    }

    private void ForgetTiles()
    {
        _tiles.Clear();
        _bytes = 0;
    }

    private int Span => _tiled ? TiledSpan : 1;

    private bool DrawsView => SurfacePixels.NeedsView(_settings, _maps);

    /// <summary>How finely the one picture of the surface is drawn in an area: with about the screen's own pixels.</summary>
    private SurfaceGrid GridFor(Rect area) => SurfacePixels.GridFor(
        _frame!.PixelWidth, _frame.PixelHeight, Span, area.Width / Span * VisualTreeHelper.GetDpi(this).DpiScaleX, MaxViewPixels);

    /// <summary>The longest side a tile may be enlarged to for its detail; a tiled surface shows each one smaller.</summary>
    private int MaxSide => _tiled ? 512 : 1024;

    private Rect Area()
    {
        if (!KeepAspect || _frame is null) return new Rect(RenderSize);
        double scale = Math.Min(ActualWidth / _frame.PixelWidth, ActualHeight / _frame.PixelHeight);
        double width = _frame.PixelWidth * scale, height = _frame.PixelHeight * scale;
        return new Rect((ActualWidth - width) / 2, (ActualHeight - height) / 2, width, height);
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        UpdateScaling();
    }

    /// <summary>
    /// Nearest-neighbour when magnifying, so texels stay square, and the high-quality filter when
    /// shrinking, so a 512 px texture in a 200 px pane is still legible.
    /// </summary>
    private void UpdateScaling()
    {
        if (_frame is null || ActualWidth <= 0) return;
        var area = Area();
        double drawn = _frame.PixelWidth;
        if (DrawsView)
        {
            var grid = GridFor(area);
            drawn = Math.Max(1, _frame.PixelWidth >> grid.Level) * grid.Enlarge;
        }
        else drawn *= SurfacePixels.Enlargement(_settings, _maps, _frame.PixelWidth, _frame.PixelHeight, MaxSide);
        double scale = area.Width / (Span * drawn);
        RenderOptions.SetBitmapScalingMode(this, scale > 1.001 ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (_frame is null || ActualWidth <= 0 || ActualHeight <= 0) return;
        var area = Area();
        double tileWidth = area.Width / Span, tileHeight = area.Height / Span;
        // A single texture is shown as it is, without its scroll; a tiled face starts one tile before it.
        double startU = _tiled ? _offsetU - 1 : 0, startV = _tiled ? _offsetV - 1 : 0;
        int lastU = (int)Math.Ceiling(startU + Span) - 1, lastV = (int)Math.Ceiling(startV + Span) - 1;

        drawingContext.PushClip(new RectangleGeometry(area));
        if (DrawsView)
        {
            var (picture, u, v, width, height) = View(new SurfaceView(startU, startV, Span), GridFor(area));
            drawingContext.DrawImage(picture, new Rect(
                area.X + ((u - startU) * tileWidth), area.Y + ((v - startV) * tileHeight), width * tileWidth, height * tileHeight));
        }
        else
        {
            for (int v = (int)Math.Floor(startV); v <= lastV; v++)
            {
                for (int u = (int)Math.Floor(startU); u <= lastU; u++)
                {
                    drawingContext.DrawImage(Tile(u, v), new Rect(
                        area.X + ((u - startU) * tileWidth), area.Y + ((v - startV) * tileHeight), tileWidth, tileHeight));
                }
            }
        }
        if (_tiled)
        {
            var middle = new Rect(area.X + tileWidth, area.Y + tileHeight, tileWidth, tileHeight);
            drawingContext.DrawRectangle(null, OutlineBack, middle);
            drawingContext.DrawRectangle(null, OutlineFront, middle);
        }
        if (_showLamp)
        {
            var lamp = new Point(area.X + (_settings.LightU * area.Width), area.Y + (_settings.LightV * area.Height));
            drawingContext.DrawEllipse(Brushes.LightYellow, LampOutline, lamp, 5, 5);
        }
        drawingContext.Pop();
    }

    /// <summary>The surface as one picture, and where it lies: the texture coordinates of its corner and its size in tiles.</summary>
    private (BitmapSource Picture, double U, double V, double Width, double Height) View(SurfaceView view, SurfaceGrid grid)
    {
        var pixels = PixelsOf(_frame!);
        _mips ??= new MipImage(pixels);
        _view = SurfacePixels.RenderView(_mips, _maps, _settings, view, grid, _view);
        if (_viewBitmap?.PixelWidth != _view.Width || _viewBitmap.PixelHeight != _view.Height)
            _viewBitmap = new WriteableBitmap(_view.Width, _view.Height, 96, 96, PixelFormats.Bgra32, null);
        _viewBitmap.WritePixels(new Int32Rect(0, 0, _view.Width, _view.Height), _view.Pixels, _view.Stride, 0);
        var (u, v, width, height) = SurfacePixels.ViewStart(_mips, view, grid, _view);
        return (_viewBitmap, u, v, width, height);
    }

    private BitmapSource Tile(int u, int v)
    {
        var frame = _frame!;
        var key = SurfacePixels.KeyOf(_settings, _maps, frame.PixelWidth, frame.PixelHeight, u, v);
        if (key is { ImageU: 0, ImageV: 0 } && SurfacePixels.IsUnchanged(_settings, _maps)) return frame;
        if (_tiles.TryGetValue((frame, key), out var known)) return known;

        var image = SurfacePixels.RenderTile(PixelsOf(frame), _maps, _settings, u, v, MaxSide);
        if (_bytes + image.Pixels.Length > CacheBudget)
        {
            _tiles.Clear();
            _bytes = 0;
        }
        var tile = Services.FrameCompositor.ToBitmap(image);
        _tiles[(frame, key)] = tile;
        _bytes += image.Pixels.Length;
        return tile;
    }

    private BgraImage PixelsOf(BitmapSource frame)
    {
        if (!ReferenceEquals(frame, _pixelsOf)) (_pixelsOf, _pixels, _mips) = (frame, Services.FrameCompositor.ToImage(frame), null);
        return _pixels!;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

    private static Pen OutlinePen(Color colour, bool dashed)
    {
        var pen = new Pen(new SolidColorBrush(colour), 1);
        if (dashed) pen.DashStyle = new DashStyle([4, 4], 0);
        pen.Freeze();
        return pen;
    }
}
