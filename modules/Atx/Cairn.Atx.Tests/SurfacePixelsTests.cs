using System.Numerics;
using Cairn.Atx.Parsing;
using Cairn.Atx.Playback;
using Cairn.Atx.Schema;

namespace Cairn.Atx.Tests;

/// <summary>The arithmetic of the preview's surface: scroll, wrapping, alpha cutoff, light and detail.</summary>
public class SurfacePixelsTests
{
    private const int NoLimit = 4096;

    /// <summary>A picture whose pixel at (x, y) has the given blue, green, red and alpha.</summary>
    private static BgraImage Image(int width, int height, Func<int, int, (int B, int G, int R, int A)> pixel)
    {
        var image = new BgraImage(width, height);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                var (b, g, r, a) = pixel(x, y);
                int at = (y * image.Stride) + (x * 4);
                (image.Pixels[at], image.Pixels[at + 1], image.Pixels[at + 2], image.Pixels[at + 3]) = ((byte)b, (byte)g, (byte)r, (byte)a);
            }
        }
        return image;
    }

    /// <summary>Blue counts the columns and green the rows, so a pixel says where it came from.</summary>
    private static BgraImage Map(int width, int height) => Image(width, height, (x, y) => (x, y, 200, 255));

    private static (int B, int G, int R, int A) At(BgraImage image, int x, int y)
    {
        int at = (y * image.Stride) + (x * 4);
        return (image.Pixels[at], image.Pixels[at + 1], image.Pixels[at + 2], image.Pixels[at + 3]);
    }

    [Theory]
    [InlineData(0, 0.25, 0)]
    [InlineData(2, 0.25, 0.5)]
    [InlineData(10, 0.25, 0.5)] // starts again after two tiles
    [InlineData(1, -0.5, -0.5)]
    [InlineData(5, -0.5, -0.5)]
    [InlineData(3, 0, 0)]
    public void ScrollStartsAgainAfterTwoTiles(double seconds, double speed, double expected) =>
        Assert.Equal(expected, SurfacePixels.ScrollOffset(seconds, speed), 9);

    [Theory]
    [InlineData(AtxWrapMode.Repeat, new[] { 0, 1, 2, 0, 1, 2, 0, 1, 2 })]
    [InlineData(AtxWrapMode.Clamp, new[] { 0, 0, 0, 0, 1, 2, 2, 2, 2 })]
    [InlineData(AtxWrapMode.Mirror, new[] { 2, 1, 0, 0, 1, 2, 2, 1, 0 })]
    public void WrapModesPickTheirPixels(AtxWrapMode mode, int[] expected) =>
        Assert.Equal(expected, Enumerable.Range(-3, 9).Select(x => SurfacePixels.WrapTexel(mode, x, 3)));

    [Theory]
    [InlineData(AtxWrapMode.Repeat)]
    [InlineData(AtxWrapMode.Clamp)]
    [InlineData(AtxWrapMode.Mirror)]
    public void EachAxisWrapsByItself(AtxWrapMode mode)
    {
        var texture = Map(4, 2);
        foreach (var settings in new[] { new SurfaceSettings(WrapU: mode), new SurfaceSettings(WrapV: mode) })
        {
            for (int v = -2; v <= 2; v++)
            {
                for (int u = -2; u <= 2; u++)
                {
                    var tile = SurfacePixels.RenderTile(texture, null, settings, u, v, NoLimit);
                    for (int y = 0; y < 2; y++)
                    {
                        for (int x = 0; x < 4; x++)
                        {
                            // a clamped edge is one pixel, for the caller to stretch
                            var drawn = At(tile, Math.Min(x, tile.Width - 1), Math.Min(y, tile.Height - 1));
                            Assert.Equal(SurfacePixels.WrapTexel(settings.WrapU, (u * 4) + x, 4), drawn.B);
                            Assert.Equal(SurfacePixels.WrapTexel(settings.WrapV, (v * 2) + y, 2), drawn.G);
                        }
                    }
                }
            }
        }
    }

    [Fact]
    public void TilesWithEqualKeysLookTheSame()
    {
        var texture = Map(8, 4);
        var detail = new SurfaceMaps(DetailImage.Create(Image(4, 4, (x, y) => (x * 60, x * 60, y * 60, 255))));
        foreach (var wrap in new[] { AtxWrapMode.Repeat, AtxWrapMode.Clamp, AtxWrapMode.Mirror })
        {
            var settings = new SurfaceSettings(wrap, wrap, DetailScale: 2.5, DetailStrength: 1);
            var seen = new Dictionary<SurfaceTileKey, byte[]>();
            for (int v = -2; v <= 3; v++)
            {
                for (int u = -2; u <= 3; u++)
                {
                    var pixels = SurfacePixels.RenderTile(texture, detail, settings, u, v, NoLimit).Pixels;
                    var key = SurfacePixels.KeyOf(settings, detail, 8, 4, u, v);
                    if (seen.TryGetValue(key, out var same)) Assert.Equal(same, pixels);
                    else seen[key] = pixels;
                }
            }
            Assert.True(seen.Count < 36, $"{wrap}: tiles are shared ({seen.Count})");
        }
    }

    [Fact]
    public void AlphaTestHidesOnlyWhatIsBelowAndKeepsTheRest()
    {
        var texture = Image(4, 1, (x, _) => (10, 20, 30, new[] { 0, 127, 128, 255 }[x]));
        var drawn = SurfacePixels.RenderTile(texture, null, new SurfaceSettings(AlphaTest: 0.5), 0, 0, NoLimit);
        Assert.Equal((0, 0, 0, 0), At(drawn, 0, 0));
        Assert.Equal((0, 0, 0, 0), At(drawn, 1, 0));
        Assert.Equal((10, 20, 30, 128), At(drawn, 2, 0));
        Assert.Equal((10, 20, 30, 255), At(drawn, 3, 0));
        // a pixel exactly at the cutoff is drawn, and 1 keeps what is opaque
        Assert.True(SurfacePixels.PassesAlphaTest(51, 0.2));
        Assert.False(SurfacePixels.PassesAlphaTest(50, 0.2));
        Assert.True(SurfacePixels.PassesAlphaTest(255, 1));
        Assert.True(SurfacePixels.PassesAlphaTest(0, 0));
    }

    [Theory]
    [InlineData(1, 0, 200)]
    [InlineData(0.5, 0, 100)]
    [InlineData(0.25, 0.5, 100)] // self-illumination is the least light, not an addition
    [InlineData(0.75, 0.5, 150)]
    [InlineData(0, 0, 0)]
    public void TheLargerOfLightAndSelfIlluminationCounts(double light, double self, int red)
    {
        var settings = new SurfaceSettings(SelfIllumination: self) { Light = light };
        Assert.Equal(red, At(SurfacePixels.RenderTile(Map(1, 1), null, settings, 0, 0, NoLimit), 0, 0).R);
        Assert.Equal(light >= 1, SurfacePixels.IsUnchanged(settings, null));
    }

    [Fact]
    public void DetailOfAverageBrightnessChangesNothing()
    {
        Assert.Equal(1, SurfacePixels.DetailFactor(0.4, 1 / 0.4, 3), 9);
        Assert.Equal(1.5, SurfacePixels.DetailFactor(0.6, 1 / 0.4, 1), 9);
        Assert.Equal(1.25, SurfacePixels.DetailFactor(0.6, 1 / 0.4, 0.5), 9);
        Assert.Equal(0, SurfacePixels.DetailFactor(0, 1 / 0.4, 8), 9); // never below black

        var flat = new SurfaceMaps(DetailImage.Create(Image(4, 4, (_, _) => (90, 90, 90, 255))));
        var texture = Map(4, 4);
        var drawn = SurfacePixels.RenderTile(texture, flat, new SurfaceSettings(DetailStrength: 2, DetailScale: 1), 0, 0, NoLimit);
        Assert.Equal(texture.Pixels, drawn.Pixels);
    }

    [Fact]
    public void DetailRepeatsAcrossTheWidthAndKeepsItsShape()
    {
        // two columns, dark and light, twice across a texture of 8 by 4: columns of two pixels
        var detail = new SurfaceMaps(DetailImage.Create(Image(2, 2, (x, _) => x == 0 ? (50, 50, 50, 255) : (150, 150, 150, 255))));
        var texture = Image(8, 4, (_, _) => (100, 100, 100, 255));
        var settings = new SurfaceSettings(DetailScale: 2, DetailStrength: 1);
        var drawn = SurfacePixels.RenderTile(texture, detail, settings, 0, 0, NoLimit);
        Assert.Equal(8, drawn.Width);
        for (int x = 0; x < 4; x++) Assert.Equal(At(drawn, x, 0), At(drawn, x + 4, 0));
        Assert.True(At(drawn, 0, 0).R < 100 && At(drawn, 2, 0).R > 100);

        // finer than the texture: the picture is enlarged to show it, within the limit
        Assert.Equal(4, SurfacePixels.Enlargement(settings with { DetailScale = 16 }, detail, 8, 4, NoLimit));
        Assert.Equal(2, SurfacePixels.Enlargement(settings with { DetailScale = 16 }, detail, 8, 4, 16));
        Assert.Equal(1, SurfacePixels.Enlargement(settings with { DetailStrength = 0 }, detail, 8, 4, NoLimit));
    }

    [Fact]
    public void DetailAlmostBlackIsNotUsed()
    {
        Assert.Null(DetailImage.Create(Image(2, 2, (_, _) => (3, 3, 3, 255))));
        Assert.NotNull(DetailImage.Create(Image(2, 2, (_, _) => (4, 4, 4, 0))));
    }

    [Fact]
    public void SettingsComeFromTheFileWithItsLimits()
    {
        var model = AtxParser.Parse("""
            [render]
            wrap_u = "mirror"
            alpha_test = 3
            self_illumination = 0.5
            [detail]
            texture = "d.tga"
            scale = 5000
            strength = 2
            [[frame]]
            file = "a.tga"
            """).Model!;
        Assert.Equal(new SurfaceSettings(AtxWrapMode.Mirror, AtxWrapMode.Repeat, 1, 0.5, 1024, 2), SurfaceSettings.FromModel(model));

        var off = AtxParser.Parse("[detail]\ntexture = \"d.tga\"\nenabled = false\n[[frame]]\nfile = \"a.tga\"\n").Model!;
        Assert.Equal(0, SurfaceSettings.FromModel(off).DetailStrength);
    }

    // ── Tint, maps and the lamp ──────────────────────────────────────────────

    private static MipImage Even(int b, int g, int r) => new(Image(4, 4, (_, _) => (b, g, r, 255)));

    private static readonly SurfaceView OneTile = new(0, 0, 1);
    private static readonly SurfaceGrid EachPixel = new(0, 1);

    [Fact]
    public void MapSettingsComeFromTheFile()
    {
        static SurfaceSettings From(string text, double seconds = 0) =>
            SurfaceSettings.FromModel(AtxParser.Parse(text + "\n[[frame]]\nfile = \"a.tga\"\n").Model!, seconds);

        var all = From("""
            [render]
            color = "FF8000"
            [normal]
            texture = "n.tga"
            strength = 2
            [glow]
            texture = "g.tga"
            strength = 2
            color = "FF0000"
            pulse_speed = 1
            [specular]
            texture = "s.tga"
            strength = 0.5
            gloss = 500
            """, 0.25);
        Assert.Equal(new AtxColor(255, 128, 0), all.Tint);
        Assert.Equal((1.0, 0.0, 0.0), all.Glow); // halfway to black
        Assert.Equal((2.0, 0.5, 128.0, true), (all.NormalStrength, all.SpecularStrength, all.Gloss, all.SpecularNeedsMap));

        var even = From("[specular]");
        Assert.Equal((1.0, 20.0, false), (even.SpecularStrength, even.Gloss, even.SpecularNeedsMap));
        Assert.Equal(new SurfaceSettings(), From(""));
        Assert.Equal(0, From("[specular]\nenabled = false").SpecularStrength);
        Assert.Equal(0, From("[normal]\ntexture = \"n.tga\"\nenabled = false").NormalStrength);
        Assert.Equal(default, From("[glow]\ntexture = \"g.tga\"\nenabled = false").Glow);
    }

    [Fact]
    public void TheTintMultipliesAndLeavesTheAlphaAlone()
    {
        var texture = Image(1, 1, (_, _) => (200, 200, 200, 90));
        var settings = new SurfaceSettings { Tint = new AtxColor(255, 128, 0) };
        Assert.False(SurfacePixels.IsUnchanged(settings, null));
        Assert.False(SurfacePixels.NeedsView(settings, null));
        Assert.Equal((0, 100, 200, 90), At(SurfacePixels.RenderTile(texture, null, settings, 0, 0, NoLimit), 0, 0));
        // self-illumination is tinted as well
        var dark = settings with { SelfIllumination = 0.5, Light = 0 };
        Assert.Equal((0, 50, 100, 90), At(SurfacePixels.RenderTile(texture, null, dark, 0, 0, NoLimit), 0, 0));
    }

    [Fact]
    public void GlowIsAddedAfterTheLightAndTheTint()
    {
        var texture = new MipImage(Image(4, 4, (_, _) => (100, 100, 100, 255)));
        var maps = new SurfaceMaps(Glow: Even(100, 100, 100));
        var settings = new SurfaceSettings { Tint = AtxColor.Black, Glow = (2, 1, 0) };
        Assert.True(SurfacePixels.NeedsView(settings, maps));
        Assert.False(SurfacePixels.NeedsLamp(settings, maps));
        Assert.Equal((0, 100, 200, 255), At(SurfacePixels.RenderView(texture, maps, settings, OneTile, EachPixel), 2, 2));
        var dim = settings with { Tint = AtxColor.White, Light = 0.5 };
        Assert.Equal((50, 150, 250, 255), At(SurfacePixels.RenderView(texture, maps, dim, OneTile, EachPixel), 2, 2));
        // no more than white, and nothing when the pulse is at black or the map is missing
        Assert.Equal(255, At(SurfacePixels.RenderView(texture, maps, settings with { Glow = (9, 9, 9) }, OneTile, EachPixel), 0, 0).R);
        Assert.False(SurfacePixels.NeedsView(settings with { Glow = default }, maps));
        Assert.False(SurfacePixels.NeedsView(settings, SurfaceMaps.None));
    }

    [Fact]
    public void ANormalMapPointsUpWithGreenAndRightWithRed()
    {
        var flat = SurfacePixels.BumpNormal(0.5f, 0.5f, 1, 1, 1);
        Assert.Equal((0f, 0f, 1f), (flat.X, flat.Y, flat.Z));
        Assert.True(SurfacePixels.BumpNormal(1, 0.5f, 1, 1, 1).X > 0.7f);
        Assert.True(SurfacePixels.BumpNormal(0.5f, 1, 1, 1, 1).Y < -0.7f);
        Assert.True(SurfacePixels.BumpNormal(1, 0.5f, 1, -1, 1).X < -0.7f);
        Assert.Equal(1, SurfacePixels.BumpNormal(0.9f, 0.2f, 0, 8, 8).Length(), 4);
        // twice the strength leans over further
        Assert.True(SurfacePixels.BumpNormal(0.7f, 0.5f, 0.9f, 2, 2).X > SurfacePixels.BumpNormal(0.7f, 0.5f, 0.9f, 1, 1).X);
    }

    [Fact]
    public void AHighlightIsBrightestBetweenLightAndEye()
    {
        var up = Vector3.UnitZ;
        var side = Vector3.Normalize(new Vector3(1, 0, 1));
        var otherSide = Vector3.Normalize(new Vector3(-1, 0, 1));
        Assert.Equal((1f, 1f), SurfacePixels.Shade(up, up, up, 20));
        var mirrored = SurfacePixels.Shade(up, side, otherSide, 20);
        Assert.Equal(1f, mirrored.Mirrored, 4);
        Assert.Equal(0.7071f, mirrored.Facing, 3);
        // sharper with more gloss, none on a point turned away from the light
        Assert.True(SurfacePixels.Shade(up, side, up, 100).Mirrored < SurfacePixels.Shade(up, side, up, 5).Mirrored);
        Assert.Equal((0f, 0f), SurfacePixels.Shade(Vector3.UnitX, otherSide, up, 20));
        // a light behind the surface reaches no bump on it
        Assert.Equal(0f, SurfacePixels.Shade(Vector3.UnitX, Vector3.Normalize(new Vector3(1, 0, -1)), up, 20).Facing);
    }

    [Fact]
    public void BumpsCatchTheLightOnTheSideThatFacesIt()
    {
        // left half leans left, right half leans right, on an even grey
        var texture = new MipImage(Image(32, 32, (_, _) => (100, 100, 100, 255)));
        var maps = new SurfaceMaps(Normal: new MipImage(Image(32, 32, (x, _) => (220, 128, x < 16 ? 50 : 205, 255))));
        var settings = new SurfaceSettings { NormalStrength = 1, LightU = 0.5, LightV = 0.5 };
        Assert.True(SurfacePixels.NeedsLamp(settings, maps));

        var fromLeft = SurfacePixels.RenderView(texture, maps, settings with { LightU = 0 }, OneTile, EachPixel);
        var fromRight = SurfacePixels.RenderView(texture, maps, settings with { LightU = 1 }, OneTile, EachPixel);
        Assert.True(At(fromLeft, 12, 16).R > At(fromLeft, 19, 16).R + 10);
        Assert.True(At(fromRight, 12, 16).R + 10 < At(fromRight, 19, 16).R);

        // no strength, no bumps; right below the lamp a flat surface shows its own colour
        Assert.False(SurfacePixels.NeedsView(settings with { NormalStrength = 0 }, maps));
        var flat = maps with { Normal = Even(255, 128, 128) };
        Assert.InRange(At(SurfacePixels.RenderView(texture, flat, settings, OneTile, EachPixel), 16, 16).R, 98, 100);

        // a mirrored tile is lit from the same side: its bumps lean the other way in the picture
        var mirror = settings with { WrapU = AtxWrapMode.Mirror, LightU = 0 };
        var second = SurfacePixels.RenderView(texture, maps, mirror, new SurfaceView(1, 0, 1), EachPixel);
        Assert.True(At(second, 12, 16).R > At(second, 19, 16).R + 10);
    }

    [Fact]
    public void HighlightsFollowTheRedOfTheirMap()
    {
        var texture = new MipImage(Image(32, 32, (_, _) => (40, 40, 40, 255)));
        var settings = new SurfaceSettings { SpecularStrength = 1, LightU = 0.5, LightV = 0.5 };
        var even = SurfacePixels.RenderView(texture, null, settings, OneTile, EachPixel);
        Assert.True(At(even, 16, 16).R > 180, $"{At(even, 16, 16)}");
        Assert.True(At(even, 0, 0).R < At(even, 16, 16).R);
        // where the lamp is, the light is
        var corner = SurfacePixels.RenderView(texture, null, settings with { LightU = 0, LightV = 0 }, OneTile, EachPixel);
        Assert.True(At(corner, 8, 8).R > At(corner, 28, 28).R);

        var blue = new SurfaceMaps(Specular: Even(255, 255, 0));
        Assert.InRange(At(SurfacePixels.RenderView(texture, blue, settings, OneTile, EachPixel), 16, 16).R, 38, 40);
        var half = new SurfaceMaps(Specular: Even(0, 0, 128));
        int halved = At(SurfacePixels.RenderView(texture, half, settings, OneTile, EachPixel), 16, 16).R;
        Assert.InRange(halved, 41, At(even, 16, 16).R - 41);

        // a map that is named but not found means no highlights, not even ones
        Assert.False(SurfacePixels.NeedsView(settings with { SpecularNeedsMap = true }, null));
        Assert.True(SurfacePixels.NeedsView(settings with { SpecularNeedsMap = true }, half));
        // darkness takes the highlights with it
        Assert.Equal(0, At(SurfacePixels.RenderView(texture, null, settings with { Light = 0 }, OneTile, EachPixel), 16, 16).R);
    }

    [Fact]
    public void AViewShowsTheSamePixelsAsTheTiles()
    {
        // the glow is black, so that the whole-view path draws what the tiles show
        var texture = Map(6, 4);
        var whole = new MipImage(texture);
        var maps = new SurfaceMaps(
            DetailImage.Create(Image(4, 4, (x, y) => (x * 60, x * 60, y * 60, 255))), Glow: Even(0, 0, 0));
        foreach (var wrap in new[] { AtxWrapMode.Repeat, AtxWrapMode.Clamp, AtxWrapMode.Mirror })
        {
            var settings = new SurfaceSettings(wrap, wrap, DetailScale: 1.5, DetailStrength: 1) { Glow = (1, 1, 1), Light = 0.8 };
            var view = new SurfaceView(-0.4, 1.3, 3);
            var picture = SurfacePixels.RenderView(whole, maps, settings, view, EachPixel);
            Assert.Equal((19, 13), (picture.Width, picture.Height));
            var (startU, startV, width, height) = SurfacePixels.ViewStart(whole, view, EachPixel, picture);
            Assert.True(startU <= view.StartU && startU + width >= view.StartU + 3);
            Assert.True(startV <= view.StartV && startV + height >= view.StartV + 3);
            int firstX = (int)Math.Round(startU * 6), firstY = (int)Math.Round(startV * 4);
            for (int y = 0; y < picture.Height; y++)
            {
                for (int x = 0; x < picture.Width; x++)
                {
                    int u = (int)Math.Floor((firstX + x) / 6.0), v = (int)Math.Floor((firstY + y) / 4.0);
                    var tile = SurfacePixels.RenderTile(texture, maps, settings, u, v, 6);
                    Assert.Equal(At(tile, firstX + x - (u * 6), firstY + y - (v * 4)), At(picture, x, y));
                }
            }
        }
    }

    [Fact]
    public void AViewIsDrawnAsFinelyAsItShows()
    {
        const long limit = 2048 * 2048;
        Assert.Equal(new SurfaceGrid(0, 2), SurfacePixels.GridFor(256, 256, 1, 600, limit));
        Assert.Equal(new SurfaceGrid(0, 1), SurfacePixels.GridFor(256, 256, 1, 256, limit));
        Assert.Equal(new SurfaceGrid(0, 1), SurfacePixels.GridFor(1024, 1024, 1, 600, limit));
        Assert.Equal(new SurfaceGrid(2, 1), SurfacePixels.GridFor(1024, 1024, 3, 200, limit));
        Assert.Equal(new SurfaceGrid(1, 1), SurfacePixels.GridFor(4096, 4096, 1, 4096, limit));
        // drawn over an earlier picture, what is cut away is cleared
        var cut = new MipImage(Image(4, 4, (x, _) => (9, 9, 9, x < 2 ? 0 : 255)));
        var maps = new SurfaceMaps(Glow: Even(1, 1, 1));
        var settings = new SurfaceSettings { Glow = (1, 1, 1) };
        var first = SurfacePixels.RenderView(cut, maps, settings, OneTile, EachPixel);
        var again = SurfacePixels.RenderView(cut, maps, settings with { AlphaTest = 0.5 }, OneTile, EachPixel, first);
        Assert.Same(first, again);
        Assert.Equal((0, 0, 0, 0), At(again, 0, 0));
        Assert.Equal((10, 10, 10, 255), At(again, 3, 0));
    }
}
