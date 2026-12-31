using System.Text;
using Cairn.Formats.Imaging;
using Cairn.Lvl.Conversion;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;
using Install = Cairn.Lvl.Tests.CubeMapModelTests.Install;

namespace Cairn.Lvl.Tests;

/// <summary>
/// Cubes with the alpha material (glass): their brushes, what is behind them, and the see-through copies of their
/// textures, on tiny maps and generated images.
/// </summary>
public sealed class CubeSeeThroughTests : IDisposable
{
    private const byte E = OgzTestWriter.Empty, S = OgzTestWriter.Solid, D = OgzTestWriter.Normal;
    private const int Glass = OgzLeaf.AlphaMaterial;

    private readonly List<Install> _installs = [];

    public void Dispose()
    {
        foreach (var i in _installs) i.Dispose();
    }

    private static byte[] Image(Func<int, int, (int R, int G, int B, int A)> pixel, int size = 4)
    {
        var image = new BgraImage(size, size);
        bool alpha = false;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var (r, g, b, a) = pixel(x, y);
                image.Set(x, y, (byte)b, (byte)g, (byte)r, (byte)a);
                alpha |= a != 255;
            }
        return TgaWriter.Write(image, alpha);
    }

    private Install Make(string config, CubeGame game = CubeGame.Sauerbraten)
    {
        bool tess = game == CubeGame.Tesseract;
        string folder = tess ? "media/texture/" : "packages/";
        var install = new Install()
            .Add(tess ? "config/default_map_settings.cfg" : "data/default_map_settings.cfg", "texture 0 sky.tga\n" + config)
            .Add(folder + "sky.tga", Image((_, _) => (1, 2, 3, 255)))
            .Add(folder + "wall.tga", Image((_, _) => (90, 80, 70, 255)))
            .Add(folder + "glass.tga", Image((x, y) => (100 + x, 110 + y, 120, 255)))
            .Add(folder + "own.tga", Image((x, _) => (100, 100, 100, 80 * x)))
            .Add(folder + "mask.tga", Image((_, y) => (60 * y, 60 * y, 60 * y, 255)))
            .Add(folder + "mask32.tga", Image((x, _) => (9, 9, 9, 50 * x + 20)))
            .Add(folder + "half.tga", Image((x, _) => (x == 0 ? 0 : 200, x == 0 ? 0 : 200, x == 0 ? 0 : 200, 255), 2))
            .Add(folder + "white.tga", Image((_, _) => (255, 255, 255, 255)))
            .Add(folder + "black.tga", Image((_, _) => (0, 0, 0, 255)))
            .Add(folder + "norm.tga", Image((x, _) => (128, 128, 255, 60 * x + 30)))
            .Add(folder + "flat.tga", Image((x, _) => (128, 128 + x, 255, 255)))
            .Add(folder + "spec.tga", Image((x, y) => (30 * x, 30 * y, 60, 255)))
            .Add(folder + "depth.tga", Image((x, _) => (70 * x, 7, 9, 255)))
            .Add(folder + "glow.tga", Image((x, _) => (0, 50 * x, 0, 255)));
        _installs.Add(install);
        return install;
    }

    /// <summary>
    /// A world of 16 units: an empty root cube, one of glass (texture <paramref name="glass"/>) at +x, a solid one behind
    /// it at +y, and solid (texture 1) for the rest.
    /// </summary>
    private static OgzTestWriter Room(ushort glass = 2, CubeGame game = CubeGame.Sauerbraten, int material = Glass, byte type = S, byte[]? edges = null)
    {
        var w = game == CubeGame.Tesseract ? new OgzTestWriter { Magic = "TMAP", Version = 1, GameIdent = "Tesseract", WorldSize = 16 } : new OgzTestWriter { WorldSize = 16 };
        w.Leaf(E);
        w.Leaf(type, edges, [glass, glass, glass, glass, glass, glass], material);
        for (int i = 2; i < 8; i++) w.Leaf(S);
        return w;
    }

    private CubePrepared Prepare(Install install, OgzTestWriter map, CubeConvertOptions? cube = null)
    {
        var p = CubeLevelConversion.PrepareOgz(map.Bytes(), "room.ogz", new LvlConvertOptions { Cube = cube ?? new CubeConvertOptions() }, [install.Root]);
        Assert.NotNull(p.Level);
        CubeConvertTests.CheckLevel(p.Level!, p.Space!);
        // every name is of a file beside the group file, within the limit, and no .atx shares an image's base name
        if (cube?.CopyTextures != false)
        {
            var sides = p.SideFiles.Select(s => s.FileName).ToHashSet(StringComparer.Ordinal);
            Assert.Equal(p.SideFiles.Length, p.SideFiles.Select(s => Path.GetFileNameWithoutExtension(s.FileName)).Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.All(p.Level!.Brushes.SelectMany(b => b.Geometry.Textures).Where(t => t != CubeTextureSet.InvisibleTexture), t => Assert.Contains(t, sides));
            Assert.All(sides, s => Assert.True(s.Length <= CubeTextureSet.MaxNameLength, s));
            string folder = Path.Combine(install.Root, "written-" + Guid.NewGuid().ToString("N")[..8]);
            Directory.CreateDirectory(folder);
            foreach (var s in p.SideFiles) File.WriteAllBytes(Path.Combine(folder, s.FileName), s.Bytes);
            CubeMaterialTests.CheckFolder(folder);
        }
        return p;
    }

    private static BgraImage Side(CubePrepared p, string name) => ImageDecoder.Decode(Assert.Single(p.SideFiles, s => s.FileName == name).Bytes, name);

    private static byte[] Alpha(CubePrepared p, string name)
    {
        var image = Side(p, name);
        return [.. Enumerable.Range(0, image.Width * image.Height).Select(i => image.Pixels[4 * i + 3])];
    }

    /// <summary>The name of the face the room looks at through: the glass's side towards the empty cube.</summary>
    private static string GlassTexture(CubePrepared p)
    {
        var glass = Assert.Single(p.Level!.Brushes, b => b.IsDetail);
        var shown = glass.Geometry.Faces.Select(f => glass.Geometry.TextureOf(f)!).Where(t => t != CubeTextureSet.InvisibleTexture).Distinct().ToList();
        return shown.Count == 0 ? CubeTextureSet.InvisibleTexture : Assert.Single(shown);
    }

    private static string Said(CubePrepared p) => string.Join("\n", p.Issues.Select(i => i.Message));

    private static CubeTextures Run(CubeGame game, string config, params OgzVSlot[] file) =>
        CubeTextures.Run(game, file, new CubeFiles(p => p == "map.cfg" ? Encoding.Latin1.GetBytes(config) : null, p => p == "map.cfg"), ["map.cfg"]);

    // ---------------------------------------------------------------- the reader

    [Fact]
    public void Opacity_and_refraction_are_read_from_configs_and_virtual_slots()
    {
        var t = Run(CubeGame.Sauerbraten, "texture 0 sky.tga\ntexture 0 a.tga\ntexture 0 b.tga\ntexalpha 0.25 2\ntexrefract 0.5\ntexture 0 c.tga\ntexalpha 0.75",
            OgzVSlot.Default, OgzVSlot.Default, new OgzVSlot(OgzVSlotFields.Alpha, 1, 1, 0, 0, 0) { AlphaFront = 0.125f, AlphaBack = float.NaN });
        Assert.Equal((0.5f, 0f), (t.Material(1)!.AlphaFront, t.Material(1)!.AlphaBack)); // the games' defaults
        Assert.Equal((0.125f, 0f), (t.Material(2)!.AlphaFront, t.Material(2)!.AlphaBack));
        var b = Run(CubeGame.Sauerbraten, "texture 0 sky.tga\ntexture 0 b.tga\ntexalpha 0.25 2\ntexrefract 0.5").Material(1)!;
        Assert.Equal((0.25f, 1f, 0f), (b.AlphaFront, b.AlphaBack, b.Refraction)); // held to 1; Sauerbraten has no texrefract
        Assert.Equal((0.5f, 0.5f), Run(CubeGame.Tesseract, "texture 0 sky.tga\ntexture 0 b.tga\ntexrefract 0.5").Material(1) is { } r ? (r.AlphaFront, r.Refraction) : default);

        var map = OgzReader.Read(Room(game: CubeGame.Tesseract).DefaultVSlots(1).VSlot(64 | 128 | 512, 0, color: Vector3.One, alphaFront: 0.25f, alphaBack: 0.75f, refraction: 0.1f).VSlot(2, 0, 3).Bytes(), "room.ogz");
        Assert.Equal((0.25f, 0.75f, 0.1f), (map.VSlots[1].AlphaFront, map.VSlots[1].AlphaBack, map.VSlots[1].Refraction));
        Assert.Equal((3f, 0.5f), (map.VSlots[2].Scale, map.VSlots[2].AlphaFront));
    }

    // ---------------------------------------------------------------- textures

    [Theory]
    [InlineData("texture 0 glass.tga", 128)] // the default, a half
    [InlineData("texture 0 glass.tga\ntexalpha 0.25 0", 64)]
    [InlineData("texture 0 own.tga\ntexalpha 0.25 0", 64)] // the shader does not read the image's own alpha
    [InlineData("setshader bumpspecmapworld\ntexture 0 own.tga\ntexture n flat.tga\ntexalpha 0.25 0", 64)]
    [InlineData("texture 0 glass.tga\ntexture a mask.tga\ntexalpha 0.25 0", 64)]
    [InlineData("setshader alphaworld\ntexture 0 glass.tga\ntexalpha 0.25 0", 64)] // reads it, and it has none
    public void A_shader_without_opacity_of_its_own_gives_one_everywhere(string config, int opacity)
    {
        foreach (var game in new[] { CubeGame.Sauerbraten, CubeGame.Tesseract })
            foreach (bool maps in new[] { true, false })
            {
                var p = Prepare(Make("texture 0 wall.tga\n" + config, game), Room(game: game), new CubeConvertOptions { MaterialMaps = maps });
                string image = config.Contains("own.tga", StringComparison.Ordinal) ? "own_a.tga" : "glass_a.tga";
                Assert.Equal(image, GlassTexture(p));
                Assert.All(Alpha(p, image), a => Assert.Equal(opacity, a));
                // the image itself is on no other brush, so it is not written
                Assert.Equal([image, "wall.tga"], p.SideFiles.Select(s => s.FileName).Order(StringComparer.Ordinal));
                Assert.Contains("See-through geometry: 1 of 1 texture on cubes with the alpha material is see-through (0 pixel by pixel), in 1 copy", Said(p), StringComparison.Ordinal);
            }
    }

    // each pixel's opacity at texalpha 1, along x (the row y = 2)
    public static TheoryData<CubeGame, string, int[]> PerPixel => new()
    {
        { CubeGame.Sauerbraten, "setshader alphaworld\ntexture 0 own.tga", [0, 80, 160, 240] },
        { CubeGame.Sauerbraten, "setshader glowalphaworld\ntexture 0 own.tga\ntexture g glow.tga", [0, 80, 160, 240] },
        { CubeGame.Sauerbraten, "setshader alphaworld\ntexture 0 own.tga\ntexture a mask.tga", [120, 120, 120, 120] }, // the mask replaces it
        { CubeGame.Sauerbraten, "setshader pulseglowalphaworld\ntexture 0 glass.tga\ntexture a mask32.tga\ntexture g glow.tga", [20, 70, 120, 170] }, // a mask's own alpha
        { CubeGame.Sauerbraten, "setshader alphaworld\ntexture 0 own.tga\ntexture s spec.tga\ntexture a mask.tga", [40, 50, 60, 70] }, // the specular map comes first
        { CubeGame.Sauerbraten, "setshader alphaworld\ntexture 0 own.tga\ntexture a \"<mad:0.5>mask.tga\"", [60, 60, 60, 60] },
        { CubeGame.Sauerbraten, "setshader alphaworld\ntexture 0 own.tga\ntexture a nosuch.tga", [0, 80, 160, 240] },
        { CubeGame.Sauerbraten, "setshader bumpalphaworld\ntexture 0 own.tga\ntexture n norm.tga", [0, 80, 160, 240] },
        { CubeGame.Sauerbraten, "setshader bumpspecalphaworld\ntexture 0 own.tga\ntexture n norm.tga", [0, 80, 160, 240] },
        { CubeGame.Sauerbraten, "setshader bumpspecmapalphaworld\ntexture 0 own.tga\ntexture n norm.tga", [30, 90, 150, 210] }, // the diffuse alpha is the shine
        { CubeGame.Sauerbraten, "setshader bumpspecmapalphaworld\ntexture 0 own.tga\ntexture n norm.tga\ntexture s spec.tga\ntexture a mask.tga", [120, 120, 120, 120] },
        { CubeGame.Sauerbraten, "setshader bumpspecmapalphaworld\ntexture 0 own.tga\ntexture n norm.tga\ntexture a mask.tga", [30, 90, 150, 210] }, // the diffuse image took the mask
        { CubeGame.Tesseract, "setshader alphaworld\ntexture 0 own.tga", [0, 80, 160, 240] },
        { CubeGame.Tesseract, "setshader alphaworld\ntexture 0 glass.tga\ntexture a mask.tga", [120, 120, 120, 120] },
        { CubeGame.Tesseract, "setshader bumpalphaworld\ntexture 0 own.tga\ntexture n norm.tga", [30, 90, 150, 210] },
        { CubeGame.Tesseract, "setshader bumpalphaworld\ntexture 0 own.tga\ntexture n norm.tga\ntexture a mask.tga", [120, 120, 120, 120] },
        { CubeGame.Tesseract, "setshader bumpalphaworld\ntexture 0 own.tga\ntexture n norm.tga\ntexture z depth.tga\ntexture a mask.tga", [0, 70, 140, 210] },
    };

    [Theory]
    [MemberData(nameof(PerPixel))]
    public void An_alpha_shader_takes_the_opacity_the_game_reads(CubeGame game, string config, int[] row)
    {
        var p = Prepare(Make("texture 0 wall.tga\n" + config + "\ntexalpha 1 0", game), Room(game: game), new CubeConvertOptions { MaterialMaps = false });
        string name = GlassTexture(p);
        Assert.EndsWith("_a.tga", name, StringComparison.Ordinal);
        Assert.Equal(row.Select(v => (byte)v), Alpha(p, name).AsSpan(8, 4).ToArray());
        Assert.Contains("(1 pixel by pixel)", Said(p), StringComparison.Ordinal);
        Assert.Equal(config.Contains("nosuch", StringComparison.Ordinal), Said(p).Contains("1 image that gives the opacity of a see-through texture is missing", StringComparison.Ordinal));
        // texalpha multiplies it
        p = Prepare(Make("texture 0 wall.tga\n" + config + "\ntexalpha 0.5 0", game), Room(game: game), new CubeConvertOptions { MaterialMaps = false });
        Assert.Equal(row.Select(v => (byte)Math.Round(v * 0.5, MidpointRounding.AwayFromZero)), Alpha(p, name).AsSpan(8, 4).ToArray());
    }

    [Fact]
    public void A_mask_of_another_size_is_sized_to_the_image()
    {
        var p = Prepare(Make("texture 0 wall.tga\nsetshader alphaworld\ntexture 0 glass.tga\ntexture a half.tga\ntexalpha 1 0"), Room());
        var alpha = Alpha(p, "glass_a.tga");
        Assert.Equal(16, alpha.Length);
        Assert.True(alpha[0] < alpha[1] && alpha[1] < alpha[2] && alpha[2] <= alpha[3], string.Join(' ', alpha));
        Assert.Equal(((byte)120, (byte)112, (byte)101), Side(p, "glass_a.tga").Get(1, 2) is var (b, g, r, _) ? (b, g, r) : default); // the image's own colours
    }

    [Fact]
    public void Opacity_nothing_and_everything()
    {
        // both 0: Sauerbraten draws the cube with the ordinary ones, Tesseract not at all
        const string None = "texture 0 wall.tga\ntexture 0 glass.tga\ntexalpha 0 0";
        var p = Prepare(Make(None), Room());
        Assert.Equal("glass.tga", GlassTexture(p));
        Assert.Contains("1 the game draws opaque stays so", Said(p), StringComparison.Ordinal);
        Assert.All(p.Level!.Brushes.SelectMany(b => b.Geometry.Faces), f => Assert.Equal(RfFaceFlags.None, f.Flags));
        p = Prepare(Make(None, CubeGame.Tesseract), Room(game: CubeGame.Tesseract));
        Assert.Equal(CubeTextureSet.InvisibleTexture, GlassTexture(p));
        Assert.Contains("1 the game draws at opacity 0 is textured sld_invisible01.tga, solid all the same", Said(p), StringComparison.Ordinal);
        Assert.Equal(["wall.tga"], p.SideFiles.Select(s => s.FileName));

        // only the back shows, or the image gives nothing: invisible from the front
        p = Prepare(Make("texture 0 wall.tga\ntexture 0 glass.tga\ntexalpha 0 0.5"), Room());
        Assert.Equal(CubeTextureSet.InvisibleTexture, GlassTexture(p));
        Assert.Contains("the opacity of the faces' backs on 1", Said(p), StringComparison.Ordinal);
        Assert.Equal(CubeTextureSet.InvisibleTexture, GlassTexture(Prepare(Make("texture 0 wall.tga\nsetshader alphaworld\ntexture 0 glass.tga\ntexture a black.tga"), Room())));

        // 1 and nothing from an image is opaque
        foreach (string config in new[] { "texture 0 glass.tga\ntexalpha 1 0", "setshader alphaworld\ntexture 0 glass.tga\ntexture a white.tga\ntexalpha 1 0" })
            Assert.Equal("glass.tga", GlassTexture(Prepare(Make("texture 0 wall.tga\n" + config), Room())));
    }

    [Fact]
    public void Virtual_slots_with_other_opacities_get_copies_of_their_own_and_equal_ones_share()
    {
        // 2 the slot; 3 its variant at a quarter; 4 a scaled variant of 3 (inherits); the glass cubes show 2, 3 and 4
        var w = new OgzTestWriter { WorldSize = 16 };
        w.Leaf(E);
        foreach (ushort t in new ushort[] { 2, 3 }) w.Leaf(S, null, [t, t, t, t, t, t], Glass);
        w.Leaf(S);
        w.Leaf(S, null, [4, 4, 4, 4, 4, 4], Glass);
        for (int i = 5; i < 8; i++) w.Leaf(S);
        w.DefaultVSlots(3).VSlot(64, 2, alphaFront: 0.25f, alphaBack: 0.5f).VSlot(2, 3, 2);
        var p = Prepare(Make("texture 0 wall.tga\ntexture 0 glass.tga"), w);
        Assert.Equal(["glass_a.tga", "glass_a_2.tga", "wall.tga"], p.SideFiles.Select(s => s.FileName).Order(StringComparer.Ordinal));
        Assert.Equal((128, 64), (Alpha(p, "glass_a.tga")[0], Alpha(p, "glass_a_2.tga")[0]));
        Assert.Contains("3 of 3 textures", Said(p), StringComparison.Ordinal);
        Assert.Contains("in 2 copies of their images", Said(p), StringComparison.Ordinal);
        Assert.Contains("the opacity of the faces' backs on 1 ", Said(p), StringComparison.Ordinal);
    }

    [Fact]
    public void An_image_on_a_wall_and_on_glass_has_an_opaque_and_a_see_through_copy()
    {
        var p = Prepare(Make("texture 0 own.tga\nsetshader alphaworld\ntexture 0 own.tga"), Room());
        Assert.Equal(["own.tga", "own_a.tga"], p.SideFiles.Select(s => s.FileName).Order(StringComparer.Ordinal));
        Assert.All(Alpha(p, "own.tga"), a => Assert.Equal(255, a));
        Assert.Equal((byte)80, Alpha(p, "own_a.tga")[2]); // 160 at a half
        // the same slot on both kinds of cube
        p = Prepare(Make("setshader alphaworld\ntexture 0 own.tga"), Room(1));
        Assert.Equal("own_a.tga", GlassTexture(p));
        Assert.Contains("own.tga", p.Level!.Brushes.Where(b => b.IsAir).SelectMany(b => b.Geometry.Textures));
    }

    [Fact]
    public void An_atx_shows_the_see_through_copy_and_leaves_out_what_no_see_through_face_shows()
    {
        const string Config = "texture 0 wall.tga\nsetshader pulseglowalphaworld\ntexture 0 glass.tga\ntexture a mask.tga\ntexture g glow.tga\ntexscroll 0.5 0";
        var p = Prepare(Make(Config), Room());
        Assert.Equal("glass_fx.atx", GlassTexture(p));
        string text = Encoding.UTF8.GetString(Assert.Single(p.SideFiles, s => s.FileName == "glass_fx.atx").Bytes);
        Assert.Contains("file = \"glass_a.tga\"\r\n", text, StringComparison.Ordinal);
        Assert.Contains("[glow]", text, StringComparison.Ordinal);
        Assert.Contains("scroll_u = 0.5", text, StringComparison.Ordinal);
        Assert.Equal((byte)60, Alpha(p, "glass_a.tga")[8]);
        var glass = Assert.Single(p.Level!.Brushes, b => b.IsDetail);
        Assert.All(glass.Geometry.Faces.Where(f => glass.Geometry.TextureOf(f) == "glass_fx.atx"), f => Assert.Equal(RfFaceFlags.HasAlpha, f.Flags));

        // an image named as the copy would be
        var install = Make("texture 0 glass_a.tga\n" + Config["texture 0 wall.tga\n".Length..]).Add("packages/glass_a.tga", Image((_, _) => (1, 1, 1, 255)));
        p = Prepare(install, Room());
        Assert.Equal((byte)60, Alpha(p, "glass_a_2.tga")[8]);

        // a normal map and shine do nothing on a see-through face; the same slot on a wall keeps them, counted once
        p = Prepare(Make("setshader bumpspecmapglowworld\ntexture 0 glass.tga\ntexture n norm.tga\ntexture s spec.tga\ntexture g glow.tga"), Room(1));
        var files = p.SideFiles.Where(s => s.FileName.EndsWith(".atx", StringComparison.Ordinal)).ToDictionary(s => s.FileName, s => Encoding.UTF8.GetString(s.Bytes));
        Assert.Equal(2, files.Count);
        Assert.Contains("[normal]", files["glass_fx.atx"], StringComparison.Ordinal);
        Assert.DoesNotContain("[normal]", files["glass_fx_2.atx"], StringComparison.Ordinal);
        Assert.DoesNotContain("[specular]", files["glass_fx_2.atx"], StringComparison.Ordinal);
        Assert.Contains("file = \"glass_a.tga\"", files["glass_fx_2.atx"], StringComparison.Ordinal);
        Assert.Contains("Material maps and scrolling: 1 of 1 texture name one of 2 .atx files", Said(p), StringComparison.Ordinal);
    }

    [Fact]
    public void Names_fit_with_the_suffix_whole()
    {
        const string Long = "a_very_long_texture_name_from_another_game";
        var install = Make($"texture 0 wall.tga\ntexture 0 {Long}.tga\ntexscroll 1 0").Add($"packages/{Long}.tga", Image((_, _) => (5, 6, 7, 255)));
        foreach (string prefix in new[] { "", "eightchr" })
            foreach (bool maps in new[] { true, false })
            {
                var p = Prepare(install, Room(), new CubeConvertOptions { NamePrefix = prefix, MaterialMaps = maps });
                string copy = Assert.Single(p.SideFiles, s => s.FileName.EndsWith("_a.tga", StringComparison.Ordinal)).FileName;
                Assert.Equal(CubeTextureSet.MaxNameLength, copy.Length);
                Assert.StartsWith(prefix, copy, StringComparison.Ordinal);
                Assert.Contains("(see-through) → " + copy, Said(p), StringComparison.Ordinal);
            }
    }

    [Fact]
    public void Without_copies_or_an_install_the_brushes_are_made_all_the_same()
    {
        var p = Prepare(Make("texture 0 wall.tga\ntexture 0 glass.tga"), Room(), new CubeConvertOptions { CopyTextures = false });
        Assert.Empty(p.SideFiles);
        Assert.Equal("glass_a.tga", GlassTexture(p));
        p = CubeLevelConversion.PrepareOgz(Room().Bytes(), "room.ogz", new LvlConvertOptions(), []);
        Assert.Equal("cube_2.tga", GlassTexture(p));
        Assert.Contains(p.Issues, i => i.Severity == LvlIssueSeverity.Warning && i.Message.StartsWith("1 texture on cubes with the alpha material could not be made see-through", StringComparison.Ordinal));
    }

    // ---------------------------------------------------------------- geometry

    private static (OgzBrushBuilder Builder, OgzBrushPlan Plan) Plan(OgzTestWriter w, int level = 1)
    {
        var made = OgzBrushBuilder.Plan(OgzReader.Read(w.Bytes(), "room.ogz").Octree, level, CancellationToken.None);
        CubeConvertTests.CheckAir(made.Plan);
        Assert.Equal(0, CubeConvertTests.HiddenFacesUncovered(made.Builder, made.Plan).Uncovered);
        return made;
    }

    [Fact]
    public void Glass_is_a_detail_brush_of_its_own_and_the_walls_behind_it_exist()
    {
        // the room at x 0-8, the glass at x 8-16, solid all round; the wall behind the glass is at y = 8 and z = 8
        var p = Prepare(Make("texture 0 wall.tga\ntexture 0 glass.tga"), Room());
        Assert.Equal(new CubeBrushCounts(1, 0, 1), p.Counts); // the glass's cell joins the room's air
        var (_, plan) = Plan(Room());
        Assert.Equal([16, 8, 8], Assert.Single(plan.Boxes).Hi);
        Assert.Equal([OgzBrushBuilder.Sky, OgzBrushBuilder.Sky, OgzBrushBuilder.Sky, 1, OgzBrushBuilder.Sky, 1], plan.Boxes[0].Side); // drawn walls all along
        var glass = Assert.Single(p.Level!.Brushes, b => b.IsDetail);
        var (closed, volume) = RfgBrushBuilder.Closure(glass.Geometry);
        Assert.True(closed && volume > 0);
        Assert.Equal(6, glass.Geometry.Faces.Length);
        // only the side to the room shows; it is flagged see-through
        var shown = Assert.Single(glass.Geometry.Faces, f => glass.Geometry.TextureOf(f) == "glass_a.tga");
        Assert.Equal(RfFaceFlags.HasAlpha, shown.Flags);
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeMaterials && i.Message.StartsWith("1 cube has the alpha material", StringComparison.Ordinal));

        // the same cube without the material stays in the solid world
        var solid = Prepare(Make("texture 0 wall.tga\ntexture 0 glass.tga"), Room(material: 0));
        Assert.Equal(new CubeBrushCounts(1, 0, 0), solid.Counts);
        Assert.DoesNotContain("alpha material", Said(solid), StringComparison.Ordinal);
        Assert.DoesNotContain("[See-through geometry]", solid.Info, StringComparison.Ordinal);
    }

    [Fact]
    public void Glass_cubes_join_and_the_faces_between_them_do_not_show()
    {
        // two glass cubes side by side over two empty ones: one box; with different textures two, the faces between invisible
        OgzTestWriter Two(ushort a, ushort b)
        {
            var w = new OgzTestWriter { WorldSize = 16 };
            w.Leaf(S, null, [a, a, a, a, a, a], Glass).Leaf(S, null, [b, b, b, b, b, b], Glass).Leaf(S).Leaf(S);
            return w.Leaf(E).Leaf(E).Leaf(S).Leaf(S);
        }
        var (_, plan) = Plan(Two(2, 2));
        var box = Assert.Single(plan.SeeThroughBoxes);
        Assert.Equal([0, 0, 0, 16, 8, 8], [.. box.Lo, .. box.Hi]);
        Assert.Equal(2, box.Side[5]);
        (_, plan) = Plan(Two(2, 3));
        Assert.Equal(2, plan.SeeThroughBoxes.Count);
        Assert.Equal([2, 3], plan.SeeThroughBoxes.Select(b => b.Side[5]).Order());
        Assert.Equal(OgzBrushBuilder.Covered, plan.SeeThroughBoxes.Single(b => b.Lo[0] == 0).Side[1]);

        // a side in the open with the sky's texture is invisible, but not one of the covered ones
        var (builder, sky) = Plan(Two(0, 0));
        Assert.Equal(OgzBrushBuilder.Sky, Assert.Single(sky.SeeThroughBoxes).Side[5]);
        Assert.Equal(5, sky.HiddenFaces);
        Assert.Equal((0, 5), CubeConvertTests.HiddenFacesUncovered(builder, sky));
    }

    [Fact]
    public void A_deformed_glass_cube_is_never_joined_with_an_ordinary_one()
    {
        // two equal squashed cubes in a row along y join, unless only one is glass
        OgzTestWriter Row(int first, int second)
        {
            var w = new OgzTestWriter { WorldSize = 16 };
            w.Leaf(D, OgzTestWriter.Squashed(4), null, first).Leaf(E).Leaf(D, OgzTestWriter.Squashed(4), null, second).Leaf(E);
            return w.Leaves(S, 4);
        }
        Assert.Single(Plan(Row(Glass, Glass)).Plan.Pieces);
        Assert.Single(Plan(Row(0, 0)).Plan.Pieces);
        Assert.Equal(2, Plan(Row(Glass, 0)).Plan.Pieces.Count);

        // concave ones of a cell are grouped apart
        var dents = new OgzTestWriter { WorldSize = 16 };
        dents.Leaf(D, CubeConvertTests.Dented(), null, Glass).Leaf(E).Leaf(D, CubeConvertTests.Dented()).Leaf(E).Leaves(S, 4);
        Assert.Equal(2, Plan(dents).Plan.DetailGroups.Count);

        var p = Prepare(Make("texture 0 wall.tga"), Row(Glass, 0));
        Assert.Contains(p.Level!.Brushes, b => b.IsDetail && b.Geometry.Textures.Contains("wall_a.tga") && !b.Geometry.Textures.Contains("wall.tga"));
        Assert.Contains(p.Level!.Brushes, b => b.IsDetail && b.Geometry.Textures.Contains("wall.tga") && !b.Geometry.Textures.Contains("wall_a.tga"));
    }

    [Fact]
    public void A_coarser_detail_level_keeps_glass_where_most_of_a_cube_is_glass()
    {
        // one root of eight small cubes (2 units each in a world of 8 ... roots of 4), the rest empty
        OgzTestWriter Mixed(int glass)
        {
            var w = new OgzTestWriter { WorldSize = 8 };
            w.Branch();
            for (int i = 0; i < 8; i++)
            {
                ushort t = i < glass ? (ushort)2 : (ushort)1;
                w.Leaf(S, null, [t, t, t, t, t, t], i < glass ? Glass : -1);
            }
            return w.Leaves(E, 7);
        }
        var (_, most) = Plan(Mixed(6), 4);
        Assert.All(Assert.Single(most.SeeThroughBoxes).Side.Where(t => t > 0), t => Assert.Equal(2, t));
        Assert.Empty(Plan(Mixed(2), 4).Plan.SeeThroughBoxes);
        Assert.Equal(1, Plan(Mixed(4), 4).Plan.Solid);
        Assert.Empty(Plan(Mixed(4), 4).Plan.SeeThroughBoxes); // half and half: ordinary
    }

    [Fact]
    public void The_level_information_counts_what_was_carried_and_dropped()
    {
        var p = Prepare(Make("texture 0 wall.tga\ntexture 0 glass.tga\ntexalpha 0.3 0.6\ntexrefract 0.2", CubeGame.Tesseract), Room(game: CubeGame.Tesseract));
        var items = Assert.Single(CubeLevelInfo.Sections(p.Info!), s => s.Name == "See-through geometry").Items.ToDictionary(i => i.Name!, i => i.Value);
        Assert.StartsWith("1, made into detail brushes", items["Cubes with the alpha material"], StringComparison.Ordinal);
        Assert.StartsWith("1 (", items["See-through"], StringComparison.Ordinal);
        Assert.StartsWith("1 (", items["Opacity of the faces' backs, not carried"], StringComparison.Ordinal);
        Assert.Equal("1", items["Bending of what is behind (refraction), not carried"]);
        Assert.Contains("the bending of what is behind on 1.", Said(p), StringComparison.Ordinal);
    }

    [Fact]
    public void A_grid_map_never_has_a_see_through_texture()
    {
        // the .cgz importer gives the texture set no materials
        byte[] image = Image((x, _) => (1, 2, 3, 60 * x));
        var set = new CubeTextureSet(i => new CubeFaceTexture(i, i, "packages/own.tga", 1, 0, 0, 0, CubeTextureSource.Slot), new CubeFiles(_ => image, _ => true), true);
        set.Use(3);
        set.Prepare(default);
        Assert.False(EngineFormats.HasAlpha(ImageProbe.Probe(Assert.Single(set.SideFiles).Bytes, "own.tga").Format));
        set.PrepareImages(new Dictionary<string, string> { ["packages/own.tga"] = "own" }, default); // a skin
        Assert.True(EngineFormats.HasAlpha(ImageProbe.Probe(set.SideFiles[1].Bytes, "own.tga").Format));
    }
}
