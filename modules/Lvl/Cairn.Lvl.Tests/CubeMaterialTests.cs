using System.Text;
using Cairn.Assets;
using Cairn.Atx.Linting;
using Cairn.Atx.Parsing;
using Cairn.Formats.Imaging;
using Cairn.Lvl.Conversion;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;
using Install = Cairn.Lvl.Tests.CubeMapModelTests.Install;

namespace Cairn.Lvl.Tests;

/// <summary>
/// The material maps, scrolling and colours of Sauerbraten and Tesseract texture slots: what the shaders use, how the
/// parameters and images become an <c>.atx</c>, and the names. Every <c>.atx</c> made here is parsed and linted with the
/// images beside it.
/// </summary>
public sealed class CubeMaterialTests : IDisposable
{
    private readonly List<Install> _installs = [];

    public void Dispose()
    {
        foreach (var i in _installs) i.Dispose();
    }

    // ---------------------------------------------------------------- helpers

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

    private static byte[] Diffuse(int alpha = 255) => Image((x, y) => (100 + x, 110 + y, 120, alpha));

    /// <summary>A Sauerbraten (or Tesseract) install whose slot 0 is the sky and whose further slots are the config given.</summary>
    private Install Make(string config, CubeGame game = CubeGame.Sauerbraten)
    {
        bool tess = game == CubeGame.Tesseract;
        string folder = tess ? "media/texture/" : "packages/";
        var install = new Install()
            .Add(tess ? "config/default_map_settings.cfg" : "data/default_map_settings.cfg", "texture 0 sky.tga\n" + config)
            .Add(folder + "sky.tga", Diffuse())
            .Add(folder + "wall.tga", Diffuse())
            .Add(folder + "wall_a.tga", Image((x, y) => (100, 100, 100, 40 * x + 10)))
            .Add(folder + "wall_n.tga", Image((x, y) => (120 + x, 140 + y, 250, 60 * y + 15)))
            .Add(folder + "flat_n.tga", Image((x, y) => (128, 128 + x, 255, 255)))
            .Add(folder + "wall_s.tga", Image((x, y) => (30 * x, 30 * y, 60, 255)))
            .Add(folder + "wall_z.tga", Image((x, y) => (60 * x, 7, 9, 255)))
            .Add(folder + "wall_g.tga", Image((x, y) => (0, 50 * x, 0, 255)))
            .Add(folder + "black.tga", Image((x, y) => (0, 0, 0, 255)))
            .Add(folder + "grey.tga", Image((x, y) => (51, 51, 51, 255)));
        _installs.Add(install);
        return install;
    }

    /// <summary>One room whose +x, +y and +z walls show the given texture indices.</summary>
    private static OgzTestWriter Room(ushort x = 1, ushort y = 1, ushort z = 1, CubeGame game = CubeGame.Sauerbraten)
    {
        var w = game == CubeGame.Tesseract ? new OgzTestWriter { Magic = "TMAP", Version = 1, GameIdent = "Tesseract", WorldSize = 16 } : new OgzTestWriter { WorldSize = 16 };
        w.Leaf(OgzTestWriter.Empty);
        for (int i = 1; i < 8; i++)
        {
            ushort t = i switch { 1 => x, 2 => y, 4 => z, _ => 1 };
            w.Leaf(OgzTestWriter.Solid, null, [t, t, t, t, t, t]);
        }
        return w;
    }

    private static CubePrepared Prepare(Install install, OgzTestWriter? map = null, CubeConvertOptions? cube = null) =>
        CubeLevelConversion.PrepareOgz((map ?? Room()).Bytes(), "room.ogz", new LvlConvertOptions { Cube = cube ?? new CubeConvertOptions() }, [install.Root]);

    private static Dictionary<string, string> AtxFiles(CubePrepared p) =>
        p.SideFiles.Where(s => s.FileName.EndsWith(".atx", StringComparison.Ordinal)).ToDictionary(s => s.FileName, s => Encoding.UTF8.GetString(s.Bytes));

    /// <summary>Checks the names and every <c>.atx</c> of a conversion, and gives the texts by name.</summary>
    private Dictionary<string, string> Check(CubePrepared p)
    {
        Assert.NotNull(p.Level);
        var folder = Path.Combine(_installs[0].Root, "written-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(folder);
        foreach (var s in p.SideFiles) File.WriteAllBytes(Path.Combine(folder, s.FileName), s.Bytes);
        CheckFolder(folder);
        // no two files share a base name, and faces name files that are there
        var bases = p.SideFiles.Where(s => !s.FileName.EndsWith(".v3m", StringComparison.Ordinal)).Select(s => Path.GetFileNameWithoutExtension(s.FileName)).ToList();
        Assert.Equal(bases.Count, bases.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        var sides = p.SideFiles.Select(s => s.FileName).ToHashSet(StringComparer.Ordinal);
        Assert.All(p.Level!.Brushes.SelectMany(b => b.Geometry.Textures).Where(t => t != CubeTextureSet.InvisibleTexture), t => Assert.Contains(t, sides));
        return AtxFiles(p);
    }

    /// <summary>Every <c>.atx</c> of a folder parses, has no error or warning (images included) and follows Cairn's way of writing one.</summary>
    internal static int CheckFolder(string folder)
    {
        var resolver = new AssetResolver(new AssetResolverOptions { DocumentFolder = folder });
        int count = 0;
        foreach (string file in Directory.GetFiles(folder, "*.atx"))
        {
            count++;
            byte[] bytes = File.ReadAllBytes(file);
            string text = Encoding.UTF8.GetString(bytes);
            Assert.False(bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble), file);
            Assert.DoesNotContain("\n", text.Replace("\r\n", "", StringComparison.Ordinal), StringComparison.Ordinal);
            Assert.DoesNotContain("= \"\"", text, StringComparison.Ordinal);
            Assert.True(Encoding.UTF8.GetByteCount(Path.GetFileName(file)) <= CubeTextureSet.MaxNameLength, file);
            var parse = AtxParser.Parse(text);
            Assert.NotNull(parse.Model);
            var found = AtxLinter.Analyze(parse, new LintOptions { DocumentPath = file }).Concat(AtxAssetLinter.Analyze(parse, resolver, new LintOptions { DocumentPath = file }).Diagnostics);
            Assert.True(!found.Any(d => d.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning), $"{Path.GetFileName(file)}: {string.Join("; ", found)}\n{text}");
        }
        return count;
    }

    private static string Lines(params string[] lines) => string.Join("\r\n", lines) + "\r\n";

    private static BgraImage Side(CubePrepared p, string name) => ImageDecoder.Decode(Assert.Single(p.SideFiles, s => s.FileName == name).Bytes, name);

    private string One(string config, CubeGame game = CubeGame.Sauerbraten)
    {
        var files = Check(Prepare(Make(config, game), Room(game: game)));
        return Assert.Single(files).Value;
    }

    // ---------------------------------------------------------------- the reader

    [Theory]
    [InlineData("stdworld", CubeShaderUses.None, CubeShaderUses.None)]
    [InlineData("glowworld", CubeShaderUses.Glow, CubeShaderUses.Glow)]
    [InlineData("alphaworld", CubeShaderUses.Alpha, CubeShaderUses.Alpha)]
    [InlineData("glowalphaworld", CubeShaderUses.Glow | CubeShaderUses.Alpha, CubeShaderUses.Glow | CubeShaderUses.Alpha)]
    [InlineData("pulseglowalphaworld", CubeShaderUses.Glow | CubeShaderUses.PulseGlow | CubeShaderUses.Alpha, CubeShaderUses.Glow | CubeShaderUses.PulseGlow | CubeShaderUses.Alpha)]
    [InlineData("bumpalphaworld", CubeShaderUses.Normal | CubeShaderUses.Alpha, CubeShaderUses.Normal | CubeShaderUses.Alpha)]
    [InlineData("bumpspecmapalphaworld", CubeShaderUses.Normal | CubeShaderUses.Spec | CubeShaderUses.SpecMap | CubeShaderUses.Alpha, CubeShaderUses.Normal | CubeShaderUses.Spec | CubeShaderUses.SpecMap | CubeShaderUses.Alpha)]
    [InlineData("envworldfast", CubeShaderUses.Env, null)]
    [InlineData("pulseworld", CubeShaderUses.SecondImage, null)]
    [InlineData("specmapworld", null, CubeShaderUses.Spec | CubeShaderUses.SpecMap)]
    [InlineData("bumpworld", CubeShaderUses.Normal, CubeShaderUses.Normal)]
    [InlineData("bumpspecworld", CubeShaderUses.Normal | CubeShaderUses.Spec, CubeShaderUses.Normal | CubeShaderUses.Spec)]
    [InlineData("bumpspecmapparallaxpulseglowworld",
        CubeShaderUses.Normal | CubeShaderUses.Spec | CubeShaderUses.SpecMap | CubeShaderUses.Parallax | CubeShaderUses.Glow | CubeShaderUses.PulseGlow,
        CubeShaderUses.Normal | CubeShaderUses.Spec | CubeShaderUses.SpecMap | CubeShaderUses.Parallax | CubeShaderUses.Glow | CubeShaderUses.PulseGlow)]
    [InlineData("bumpenvspecmapworld", CubeShaderUses.Normal | CubeShaderUses.Env | CubeShaderUses.Spec | CubeShaderUses.SpecMap, CubeShaderUses.Normal | CubeShaderUses.Env | CubeShaderUses.Spec | CubeShaderUses.SpecMap)]
    [InlineData("bumpenvparallaxworldalt", CubeShaderUses.Normal | CubeShaderUses.Env | CubeShaderUses.Parallax, null)]
    [InlineData("triplanardetailbumpspecworld", null, CubeShaderUses.Triplanar | CubeShaderUses.Normal | CubeShaderUses.Spec)]
    [InlineData("steepparallaxworld", null, null)]
    [InlineData("bumpparallaxalphaworld", null, null)]
    [InlineData("Bumpworld", null, null)]
    [InlineData("bumpworld\n", null, null)]
    public void Shader_names_say_what_they_use(string name, CubeShaderUses? sauerbraten, CubeShaderUses? tesseract)
    {
        Assert.Equal(sauerbraten, CubeWorldShaders.Find(CubeGame.Sauerbraten, name));
        Assert.Equal(tesseract, CubeWorldShaders.Find(CubeGame.Tesseract, name));
    }

    private static CubeTextures Run(CubeGame game, string config, params OgzVSlot[] file) =>
        CubeTextures.Run(game, file, new CubeFiles(p => p == "map.cfg" ? Encoding.Latin1.GetBytes(config) : null, p => p == "map.cfg"), ["map.cfg"]);

    [Fact]
    public void A_slot_takes_the_shader_and_parameters_set_before_it()
    {
        var t = Run(CubeGame.Sauerbraten, """
            texture n early.tga
            texture 0 sky.tga
            setshader bumpspecmapworld
            setshaderparam specscale 2 3 4
            setuniformparam specscale 5
            texture 0 a.tga
            texture n "<mix:0>a_n.tga"
            texture 5 a_s.tga
            texture n second_n.tga
            setshader nosuchshader
            texture 0 b.tga
            texscroll 0.5 -1
            texcolor 0.5 2 -1
            texture water w.tga
            texture n w_n.tga
            """);
        Assert.Equal("stdworld", t.Material(0)!.Shader);
        Assert.Empty(t.Material(0)!.Maps);
        var a = t.Material(1)!;
        Assert.Equal("bumpspecmapworld", a.Shader);
        Assert.Equal(new CubeShaderParam("specscale", new Vector4(5, 0, 0, 0)), Assert.Single(a.Params)); // the last one set; missing numbers are 0
        Assert.Equal("<mix:0>a_n.tga", a.Maps[CubeMapKind.Normal]); // the first of a kind
        Assert.Equal("a_s.tga", a.Maps[CubeMapKind.Spec]);
        // an unknown shader clears the parameters and leaves the one before; a material's images are not the slot's
        var b = t.Material(2)!;
        Assert.Equal("bumpspecmapworld", b.Shader);
        Assert.Empty(b.Params);
        Assert.Empty(b.Maps);
        Assert.Equal(new Vector2(0.5f, -1), b.Scroll);
        Assert.Equal(new Vector3(0.5f, 1, 0), b.Color);

        // Tesseract: a missing number repeats the one before, colours go to 2, a decal's images are not the slot's
        var tess = Run(CubeGame.Tesseract, """
            texsky
            setshader specworld
            setshaderparam specscale 0.5
            texture 0 a.tga
            texcolor 3 1 1
            texture g a_g.tga
            texture decal d.tga
            texture n d_n.tga
            texnorender
            """);
        Assert.Equal(new Vector4(0.5f, 0.5f, 0.5f, 0), Assert.Single(tess.Material(1)!.Params).Value);
        Assert.Equal(new Vector3(2, 1, 1), tess.Material(1)!.Color);
        Assert.Equal([CubeMapKind.Glow], tess.Material(1)!.Maps.Keys);
        Assert.Equal(("stdworld", 0), (tess.Material(2)!.Shader, tess.Material(2)!.Params.Length));
    }

    [Fact]
    public void A_virtual_slot_overrides_what_it_changed()
    {
        OgzVSlot[] file =
        [
            OgzVSlot.Default, OgzVSlot.Default,
            new(OgzVSlotFields.Scroll | OgzVSlotFields.ShaderParams, 1, 1, 0, 0, 0) { Scroll = new(1, 2), Params = [new("specscale", new(9, 9, 9, 0))] },
            new(OgzVSlotFields.Color | OgzVSlotFields.Rotation, 2, 1, 3, 0, 0) { Color = new(0.5f, 0.5f, 0.5f) },
        ];
        var t = Run(CubeGame.Sauerbraten, "texture 0 sky.tga\nsetshader bumpspecworld\nsetshaderparam specscale 2 2 2\nsetshaderparam other 1\ntexture 0 a.tga\ntexscroll 0.25 0", file);
        Assert.Equal((new Vector2(0.25f, 0), Vector3.One), (t.Material(1)!.Scroll, t.Material(1)!.Color));
        Assert.Equal((new Vector2(1, 2), Vector3.One), (t.Material(2)!.Scroll, t.Material(2)!.Color));
        Assert.Equal(new Vector4(9, 9, 9, 0), t.Material(2)!.Param("specscale", default));
        Assert.Equal(new Vector4(1, 0, 0, 0), t.Material(2)!.Param("other", default));
        Assert.Equal((new Vector2(0.25f, 0), new Vector3(0.5f), 3), (t.Material(3)!.Scroll, t.Material(3)!.Color, t.Material(3)!.Rotation));
        Assert.Equal(new Vector4(2, 2, 2, 0), t.Material(3)!.Param("specscale", default));
        Assert.Null(Run(CubeGame.Sauerbraten, "").Material(4));
    }

    [Fact]
    public void Virtual_slots_are_read_with_their_parameters_scroll_and_colour()
    {
        var map = OgzReader.Read(Room().DefaultVSlots(1)
            .VSlot(1 | 16 | 128, 0, scroll: new Vector2(0.0005f, -0.001f), color: new Vector3(1, 0.5f, 0), parameters: [("specscale", new Vector4(1, 2, 3, 4)), ("glowcolor", new Vector4(5))]).Bytes(), "room.ogz");
        var v = map.VSlots[1];
        Assert.Equal(new Vector2(0.5f, -1), v.Scroll); // stored per millisecond
        Assert.Equal(new Vector3(1, 0.5f, 0), v.Color);
        Assert.Equal([new CubeShaderParam("specscale", new Vector4(1, 2, 3, 4)), new CubeShaderParam("glowcolor", new Vector4(5))], v.Params.ToArray());
    }

    // ---------------------------------------------------------------- the conversion

    [Fact]
    public void Every_map_of_a_slot_becomes_a_section()
    {
        var p = Prepare(Make("""
            setshader bumpspecmapparallaxpulseglowworld
            setshaderparam specscale 2 3 4
            setshaderparam parallaxscale 0.1 -0.05
            setshaderparam glowcolor 1 0.5 0
            setshaderparam pulseglowcolor 0 0 1
            setshaderparam pulseglowspeed 2
            texture 0 wall.tga
            texture n wall_n.tga
            texture s wall_s.tga
            texture z wall_z.tga
            texture g wall_g.tga
            texscroll 0.5 -0.25
            texcolor 1 0.5 0
            """));
        var (name, text) = Assert.Single(Check(p));
        Assert.Equal("wall_fx.atx", name);
        Assert.Equal(Lines(
            "[render]", "scroll_u = 0.5", "scroll_v = -0.25", "color = \"FF8000\"", "",
            "[normal]", "texture = \"wall_n.tga\"", "",
            "[glow]", "texture = \"wall_g.tga\"", "color = \"FF8000\"", "pulse_speed = 2", "pulse_color = \"0000FF\"", "",
            "[specular]", "texture = \"wall_s.tga\"", "strength = 0.25", "gloss = 32", "",
            "[height]", "texture = \"wall_z.tga\"", "scale = 0.1", "",
            "[[frame]]", "file = \"wall.tga\""), text);

        // green turned round, red and blue kept; the shine is the mean of the colours, the height the red channel
        Assert.Equal(((byte)250, (byte)(255 - 142), (byte)121, (byte)255), Side(p, "wall_n.tga").Get(1, 2));
        Assert.Equal((byte)((30 + 60 + 60) / 3), Side(p, "wall_s.tga").Get(1, 2).R);
        Assert.Equal((byte)120, Side(p, "wall_z.tga").Get(2, 1).R);
        Assert.True(EngineFormats.IsEightBitMask(ImageProbe.Probe(p.SideFiles.Single(s => s.FileName == "wall_z.tga").Bytes, "wall_z.tga").Format));
        Assert.Equal((byte)100, Side(p, "wall_g.tga").Get(2, 0).G);
    }

    [Theory]
    // a shader that does not use an image does not get it
    [InlineData("setshader bumpworld", "normal")]
    [InlineData("setshader glowworld", "glow")]
    [InlineData("setshader bumpspecworld", "normal specular")]
    [InlineData("setshader bumpspecmapworld", "normal specular+")]
    [InlineData("setshader bumpparallaxworld", "normal height")]
    [InlineData("setshader bumpspecmapparallaxglowworld", "normal glow specular+ height")]
    [InlineData("setshader bumpenvspecmapworld", "normal specular+")]
    [InlineData("setshader bumpworld\nsetshaderparam specscale 4 4 4", "normal")]
    // nothing left of a section
    [InlineData("setshader bumpspecmapworld\nsetshaderparam specscale 0 0 0", "normal")]
    [InlineData("setshader bumpparallaxworld\nsetshaderparam parallaxscale 0 0", "normal")]
    [InlineData("setshader glowworld\nsetshaderparam glowcolor 0 0 0", "")]
    [InlineData("setshader stdworld", "")]
    [InlineData("setshader envworld", "")]
    [InlineData("setshader decalworld", "")]
    public void A_section_needs_a_shader_that_uses_it(string shader, string sections)
    {
        var p = Prepare(Make(shader + "\ntexture 0 wall.tga\ntexture n wall_n.tga\ntexture s wall_s.tga\ntexture z wall_z.tga\ntexture g wall_g.tga"));
        var files = Check(p);
        if (sections.Length == 0)
        {
            Assert.Empty(files);
            Assert.DoesNotContain(p.SideFiles, s => s.FileName != "wall.tga");
            return;
        }
        var model = AtxParser.Parse(Assert.Single(files).Value).Model!;
        string text = Assert.Single(files).Value;
        var found = text.Split("\r\n").Where(l => l.StartsWith('[') && l != "[[frame]]").Select(l => l[1..^1]).Select(l => l == "specular" && text.Contains("wall_s.tga", StringComparison.Ordinal) ? "specular+" : l);
        Assert.Equal(sections, string.Join(' ', found));
        Assert.Equal("wall.tga", Assert.Single(model.Frames).EffectiveFile);
    }

    [Fact]
    public void Shine_and_height_come_from_alpha_where_the_game_reads_them_there()
    {
        // no specular or height image: the diffuse image's and the normal map's alpha
        var p = Prepare(Make("setshader bumpspecmapparallaxworld\ntexture 0 wall_a.tga\ntexture n wall_n.tga"));
        string text = Assert.Single(Check(p)).Value;
        Assert.Contains("[specular]\r\ntexture = \"wall_a_2.tga\"\r\nstrength = 0.5\r\ngloss = 32\r\n", text, StringComparison.Ordinal);
        Assert.Contains("[height]\r\ntexture = \"wall_n_2.tga\"\r\nscale = 0.06\r\n", text, StringComparison.Ordinal);
        Assert.Equal((byte)90, Side(p, "wall_a_2.tga").Get(2, 0).R);
        Assert.Equal((byte)135, Side(p, "wall_n_2.tga").Get(0, 2).R);

        // no alpha at all: full even shine, and no relief
        text = One("setshader bumpspecmapparallaxworld\ntexture 0 wall.tga\ntexture n flat_n.tga");
        Assert.Contains("[specular]\r\nstrength = 0.5\r\ngloss = 32\r\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("[height]", text, StringComparison.Ordinal);
        // a map of one value is a strength
        text = One("setshader bumpspecmapworld\ntexture 0 wall.tga\ntexture n wall_n.tga\ntexture s grey.tga");
        Assert.Contains("[specular]\r\nstrength = 0.1\r\ngloss = 32\r\n", text, StringComparison.Ordinal);
        // and a black one is nothing
        Assert.DoesNotContain("[specular]", One("setshader bumpspecmapworld\ntexture 0 wall.tga\ntexture n wall_n.tga\ntexture s black.tga"), StringComparison.Ordinal);
        // even shine by the shader's own default
        Assert.Contains("[specular]\r\nstrength = 0.0833\r\ngloss = 32\r\n", One("setshader bumpspecworld\ntexture 0 wall.tga\ntexture n wall_n.tga"), StringComparison.Ordinal);
    }

    private static bool HasAlpha(CubePrepared p, string name) =>
        EngineFormats.HasAlpha(ImageProbe.Probe(Assert.Single(p.SideFiles, s => s.FileName == name).Bytes, name).Format);

    [Theory]
    // the games ignore a diffuse image's alpha on an ordinary cube, or shine by it, and never see through the face
    [InlineData("stdworld", CubeGame.Sauerbraten)]
    [InlineData("bumpworld", CubeGame.Sauerbraten)]
    [InlineData("bumpspecworld", CubeGame.Sauerbraten)]
    [InlineData("bumpspecmapworld", CubeGame.Sauerbraten)]
    [InlineData("glowworld", CubeGame.Sauerbraten)]
    [InlineData("alphaworld", CubeGame.Sauerbraten)]
    [InlineData("pulseglowalphaworld", CubeGame.Sauerbraten)]
    [InlineData("bumpspecalphaworld", CubeGame.Sauerbraten)]
    [InlineData("stdworld", CubeGame.Tesseract)]
    [InlineData("specmapworld", CubeGame.Tesseract)]
    [InlineData("alphaworld", CubeGame.Tesseract)]
    [InlineData("bumpspecmapworld", CubeGame.Tesseract)]
    public void An_ordinary_wall_is_opaque_whatever_its_image_holds(string shader, CubeGame game)
    {
        string config = $"setshader {shader}\ntexture 0 wall_a.tga\ntexture n wall_n.tga\ntexture g wall_g.tga\n";
        foreach (bool maps in new[] { true, false })
        {
            var p = Prepare(Make(config, game), Room(game: game), new CubeConvertOptions { MaterialMaps = maps });
            Check(p);
            Assert.False(HasAlpha(p, "wall_a.tga"));
            Assert.Equal(((byte)100, (byte)100, (byte)100, (byte)255), Side(p, "wall_a.tga").Get(0, 0)); // its colours stay
            Assert.All(p.Level!.Brushes.SelectMany(b => b.Geometry.Faces), f => Assert.Equal(RfFaceFlags.None, f.Flags));
        }

        // slots that differ share one copy
        var both = Prepare(Make("texture 0 wall_a.tga\n" + config + config + "texscroll 1 0", game), Room(1, 2, 3, game));
        Assert.All(Check(both).Values, t => Assert.Contains("file = \"wall_a.tga\"\r\n", t, StringComparison.Ordinal));
        Assert.False(HasAlpha(both, "wall_a.tga"));
        Assert.DoesNotContain(both.SideFiles, s => s.FileName.EndsWith(".tga", StringComparison.Ordinal) && HasAlpha(both, s.FileName));
    }

    [Fact]
    public void A_skin_keeps_the_alpha_its_image_loses_on_a_brush()
    {
        var install = Make("setshader bumpspecmapworld\ntexture 0 wall_a.tga\ntexture n wall_n.tga");
        var slots = CubeTextures.Run(CubeGame.Sauerbraten, [], new CubeFiles(p => p == "map.cfg" ? "texture 0 sky.tga\nsetshader bumpspecmapworld\ntexture 0 wall_a.tga\ntexture n wall_n.tga"u8.ToArray() : null, p => p == "map.cfg"), ["map.cfg"]);
        byte[]? Read(string path) => File.Exists(Path.Combine(install.Root, path)) ? File.ReadAllBytes(Path.Combine(install.Root, path)) : null;
        var set = new CubeTextureSet(slots.Resolve, new CubeFiles(Read, p => Read(p) is not null), true, "", slots.Material);
        set.Use(1);
        set.Prepare(default);
        set.PrepareImages(new Dictionary<string, string> { ["packages/wall_a.tga"] = "wall_a" }, default);
        string skin = set.ImageInfo("packages/wall_a.tga").Name;
        bool HasAlpha(string name) => EngineFormats.HasAlpha(ImageProbe.Probe(Assert.Single(set.SideFiles, s => s.FileName == name).Bytes, name).Format);
        Assert.NotEqual("wall_a.tga", skin);
        Assert.True(HasAlpha(skin));
        Assert.False(HasAlpha("wall_a.tga"));
    }

    [Theory]
    // parallaxscale: the depth, at most a quarter of a repeat
    [InlineData("setshader bumpparallaxworld\nsetshaderparam parallaxscale 0.9 0", "[height]|texture = \"wall_z.tga\"|scale = 0.25|")]
    [InlineData("setshader bumpparallaxworld\nsetshaderparam parallaxscale 0.04 0", "[height]|texture = \"wall_z.tga\"||")]
    // glow colours above white become the strength, and a pulse that stands still shows its second colour
    [InlineData("setshader glowworld\nsetshaderparam glowcolor 2 1 0", "[glow]|texture = \"wall_g.tga\"|strength = 2|color = \"FF8000\"|")]
    [InlineData("setshader glowworld\nsetshaderparam glowcolor 100 0 0", "[glow]|texture = \"wall_g.tga\"|strength = 8|color = \"FF0000\"|")]
    [InlineData("setshader pulseglowworld", "[glow]|texture = \"wall_g.tga\"|pulse_speed = 1|")]
    [InlineData("setshader pulseglowworld\nsetshaderparam pulseglowspeed 0\nsetshaderparam pulseglowcolor 0 1 0", "[glow]|texture = \"wall_g.tga\"|color = \"00FF00\"||")]
    [InlineData("setshader pulseglowworld\nsetshaderparam pulseglowspeed 50\nsetshaderparam pulseglowcolor 4 0 0", "[glow]|texture = \"wall_g.tga\"|strength = 4|color = \"404040\"|pulse_speed = 20|pulse_color = \"FF0000\"|")]
    // strength within the range
    [InlineData("setshader bumpspecworld\nsetshaderparam specscale 120 120 120", "[specular]|strength = 8|gloss = 32|")]
    public void Parameters_become_values_in_range(string shader, string expected) =>
        Assert.Contains(expected.Replace("|", "\r\n", StringComparison.Ordinal), One(shader + "\ntexture 0 wall.tga\ntexture n wall_n.tga\ntexture z wall_z.tga\ntexture g wall_g.tga"), StringComparison.Ordinal);

    [Fact]
    public void A_negative_parallax_turns_the_heights_round()
    {
        var p = Prepare(Make("setshader bumpparallaxworld\nsetshaderparam parallaxscale -0.05 0\ntexture 0 wall.tga\ntexture n wall_n.tga\ntexture z wall_z.tga"));
        Assert.Contains("scale = 0.05\r\n", Assert.Single(Check(p)).Value, StringComparison.Ordinal);
        Assert.Equal((byte)(255 - 120), Side(p, "wall_z.tga").Get(2, 1).R);
    }

    [Theory]
    [InlineData("setshader specworld", "[specular]|strength = 0.5|gloss = 88|")]
    [InlineData("setshader specworld\nsetshaderparam gloss 0", "[specular]|strength = 0.35||")]
    [InlineData("setshader specworld\nsetshaderparam gloss 2\nsetshaderparam specscale 5", "[specular]|strength = 1.3|gloss = 128|")]
    [InlineData("setshader specmapworld", "[specular]|texture = \"wall_s.tga\"|gloss = 88|")]
    [InlineData("setshader envglowworld", "[glow]|texture = \"wall_g.tga\"||")]
    [InlineData("setshader stdworld\ntexcolor 1 1 1", "")]
    public void Tesseracts_shine_has_its_own_strength_and_gloss(string shader, string expected)
    {
        var files = Check(Prepare(Make(shader + "\ntexture 0 wall.tga\ntexture s wall_s.tga\ntexture g wall_g.tga", CubeGame.Tesseract), Room(game: CubeGame.Tesseract)));
        if (expected.Length == 0) Assert.Empty(files);
        else Assert.Contains(expected.Replace("|", "\r\n", StringComparison.Ordinal), Assert.Single(files).Value, StringComparison.Ordinal);
    }

    [Fact]
    public void Scroll_turns_with_the_rotation_as_the_uvs_do()
    {
        // an offset of a slot moves the UVs back by it, turned as the UVs are; the scroll moves them on the same way
        for (int rotation = 0; rotation < 8; rotation++)
        {
            foreach (var game in new[] { CubeGame.Sauerbraten, CubeGame.Tesseract })
                for (int orient = 0; orient < 6; orient++)
                {
                    Vector2 At(int x, int y) => CubeUv.Ogz(game, orient, 3, 5, 7, new CubeFaceTexture(1, 1, null, 2, rotation, x, y, CubeTextureSource.Slot), 100, 100);
                    var moved = At(0, 0) - At(30, 70);
                    Assert.True(Vector2.Distance(moved, CubeUv.Scroll(new Vector2(0.3f, 0.7f), rotation)) < 1e-4f, $"rotation {rotation}: {moved}");
                }
        }
        Assert.Equal(new Vector2(-0.7f, 0.3f), CubeUv.Scroll(new Vector2(0.3f, 0.7f), 3));

        string text = One("texture 0 wall.tga 1\ntexscale 4\ntexscroll 0.3 0.7");
        Assert.Equal(Lines("[render]", "scroll_u = 0.7", "scroll_v = -0.3", "", "[[frame]]", "file = \"wall.tga\""), text);
    }

    [Fact]
    public void Variants_of_a_slot_get_files_of_their_own_and_share_the_images()
    {
        var install = Make("setshader bumpspecmapworld\ntexture 0 wall.tga\ntexture n wall_n.tga\ntexture s wall_s.tga\nsetshader stdworld\ntexture 0 grey.tga");
        // 1 the slot; 2 scrolls; 3 is coloured and has its own shine; 4 only scaled, so it is 1's file; 5 the plain slot
        var map = Room(2, 3, 4).DefaultVSlots(2)
            .VSlot(16, 1, scroll: new Vector2(0.001f, 0))
            .VSlot(1 | 128, 2, color: new Vector3(0, 1, 1), parameters: [("specscale", new Vector4(12, 12, 12, 0))])
            .VSlot(2, 3, 2).DefaultVSlots(1);
        var p = Prepare(install, map);
        var files = Check(p);
        Assert.Equal(["wall_fx.atx", "wall_fx_2.atx", "wall_fx_3.atx"], files.Keys.Order(StringComparer.Ordinal)); // in the order of the indices
        Assert.Equal(["wall.tga", "wall_n.tga", "wall_s.tga"], p.SideFiles.Select(s => s.FileName).Where(n => n.EndsWith(".tga", StringComparison.Ordinal)));
        Assert.All(files.Values, t => Assert.Contains("texture = \"wall_n.tga\"", t, StringComparison.Ordinal));
        Assert.Contains("scroll_u = 1\r\n", files["wall_fx.atx"], StringComparison.Ordinal);
        Assert.Contains("color = \"00FFFF\"\r\n", files["wall_fx_2.atx"], StringComparison.Ordinal);
        Assert.DoesNotContain("strength", files["wall_fx_2.atx"], StringComparison.Ordinal); // 1, the default
        Assert.DoesNotContain("[render]", files["wall_fx_3.atx"], StringComparison.Ordinal);
        var named = p.Level!.Brushes.SelectMany(b => b.Geometry.Textures).ToHashSet();
        Assert.Superset(new HashSet<string> { "wall_fx.atx", "wall_fx_2.atx", "wall_fx_3.atx" }, named);
        Assert.DoesNotContain("wall.tga", named);
    }

    [Fact]
    public void Plain_slots_keep_naming_their_image()
    {
        var p = Prepare(Make("texture 0 wall.tga\nsetshader bumpworld\ntexture 0 grey.tga\ntexture n wall_n.tga"), Room(2));
        Check(p);
        var named = p.Level!.Brushes.SelectMany(b => b.Geometry.Textures).ToHashSet();
        Assert.Contains("wall.tga", named);
        Assert.Contains("grey_fx.atx", named);
    }

    // ---------------------------------------------------------------- image commands

    [Fact]
    public void Commands_on_map_names_are_run()
    {
        CubeMapImage Of(string name, bool normals = false)
        {
            var image = new CubeMapImage(ImageDecoder.Decode(Image((x, y) => (10 * x, 20 * y, 30, 40 + x), 3), "a.tga"), hasAlpha: true);
            Assert.True(image.Run(name, normals));
            return image;
        }
        static (byte, byte, byte, byte) At(CubeMapImage i, int x, int y) { var (b, g, r, a) = i.Image.Get(x, y); return (r, g, b, a); }
        Assert.Equal((41, 41, 41, 255), At(Of("<mix:3,3,3>a.tga"), 1, 2));
        Assert.Equal((40, 40, 40, 10), At(Of("<mix:1,0>a.tga"), 1, 2));
        Assert.Equal((10, 40, 10, 41), At(Of("<dup:0,2>a.tga"), 1, 2));
        Assert.Equal((20, 0, 61, 41), At(Of("<mad:2/0/1,0/0/0.125>a.tga"), 1, 2)); // 30 + 31.875, cut
        Assert.Equal((5, 20, 15, 41), At(Of("<mad:0.5>a.tga"), 1, 2));
        Assert.Equal((20, 40, 30, 42), At(Of("<offset:2,0>a.tga"), 1, 2));
        Assert.Equal((10, 10, 10, 41), At(Of("<grey>a.tga"), 1, 2));
        Assert.Equal((0, 60, 0, 41), At(Of("<colorify:0/1.5/0,0/1/0>a.tga"), 1, 2));
        // two in a row, the first first
        Assert.Equal((20, 20, 20, 255), At(Of("<mix:0><mad:2>a.tga"), 1, 0));

        // a turned image and, for a normal map, turned directions: rotation 1 swaps the axes and mirrors one
        var turned = Of("<rotate:1>a.tga");
        Assert.Equal((10, 40, 30, 41), At(turned, 0, 1));
        Assert.Equal((255 - 40, 10, 30, 41), At(Of("<rotate:1>a.tga", normals: true), 0, 1));

        // heights to a normal map: rising to the right leans left; an unknown command says so
        var made = new CubeMapImage(ImageDecoder.Decode(Image((x, y) => (x * 40, 0, 0, 255)), "h.tga"), false);
        Assert.True(made.Run("<normal:1>h.tga", true));
        var (nx, ny, nz, _) = At(made, 1, 1);
        Assert.True(nx < 127 && ny == 127 && nz > 200, $"{nx} {ny} {nz}");
        Assert.False(made.Run("<blur:1>h.tga", false));
        Assert.True(made.Run("<unfinished", false));
    }

    // ---------------------------------------------------------------- names

    [Fact]
    public void Names_fit_and_never_share_a_base_name()
    {
        const string Long = "a_very_long_texture_name_from_another_game";
        var install = Make($"""
            setshader bumpworld
            texture 0 {Long}.tga
            texture n {Long}_n.tga
            texture 0 wall.tga
            texture n wall_n.tga
            texture 0 wall_fx.tga
            texture n sub/wall.tga
            """)
            .Add($"packages/{Long}.tga", Diffuse()).Add($"packages/{Long}_n.tga", Image((x, y) => (128, 128 + x, 255, 255)))
            .Add("packages/wall_fx.tga", Diffuse()).Add("packages/sub/wall.tga", Image((x, y) => (128 + x, 128, 255, 255)));
        foreach (string prefix in new[] { "", "room_", "eightchr" })
        {
            var p = Prepare(install, Room(2, 3), new CubeConvertOptions { NamePrefix = prefix });
            var files = Check(p);
            Assert.Equal(3, files.Count);
            Assert.All(p.SideFiles, s => Assert.StartsWith(prefix, s.FileName, StringComparison.Ordinal));
            Assert.All(p.SideFiles, s => Assert.True(s.FileName.Length <= CubeTextureSet.MaxNameLength, s.FileName));
            Assert.Contains($"file = \"{prefix}wall.tga\"", files[prefix + "wall_fx_2.atx"], StringComparison.Ordinal); // wall_fx is an image's name
            Assert.Contains($"file = \"{prefix}wall_fx.tga\"", files[prefix + "wall_fx_fx.atx"], StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Names_are_counted_in_bytes()
    {
        const string Accents = "\u00E9\u00E9\u00E9\u00E9\u00E9\u00E9\u00E9\u00E9\u00E9\u00E9\u00E9\u00E9\u00E9\u00E9\u00E9\u00E9\u00E9\u00E9";
        var install = Make($"setshader bumpworld\ntexture 0 {Accents}.tga\ntexture n wall_n.tga").Add($"packages/{Accents}.tga", Diffuse());
        var p = Prepare(install);
        Check(p);
        Assert.All(p.SideFiles, s => Assert.True(Encoding.UTF8.GetByteCount(s.FileName) <= CubeTextureSet.MaxNameLength, s.FileName));
    }

    [Fact]
    public void A_folder_that_holds_other_files_gets_new_names_and_the_atx_follow_them()
    {
        var install = Make("setshader bumpspecmapworld\ntexture 0 wall.tga\ntexture n wall_n.tga\ntexture s wall_s.tga");
        string folder = Path.Combine(install.Root, "out");
        Directory.CreateDirectory(folder);
        // another conversion's normal map, an .atx that would hide the image, and an image the .atx would hide
        File.WriteAllText(Path.Combine(folder, "wall_n.tga"), "other");
        File.WriteAllText(Path.Combine(folder, "wall.atx"), "other");
        File.WriteAllText(Path.Combine(folder, "wall_fx.dds"), "other");
        LvlConversion Convert() => CubeLevelConversion.ConvertOgz(Room().Bytes(), "room.ogz", null, [install.Root]);
        var written = Convert().WriteTo(Path.Combine(folder, "room.rfg")).Select(f => Path.GetFileName(f)!).ToList();
        Assert.Contains("wall_2.tga", written);
        Assert.Contains("wall_n_2.tga", written);
        Assert.Contains("wall_s.tga", written);
        Assert.Contains("wall_fx_2.atx", written);
        string text = File.ReadAllText(Path.Combine(folder, "wall_fx_2.atx"));
        Assert.Contains("file = \"wall_2.tga\"", text, StringComparison.Ordinal);
        Assert.Contains("texture = \"wall_n_2.tga\"", text, StringComparison.Ordinal);
        var group = RfgReader.Read(File.ReadAllBytes(Path.Combine(folder, "room.rfg")), "room.rfg");
        Assert.Contains("wall_fx_2.atx", group.AllBrushes.SelectMany(b => b.Geometry.Textures));

        // the same map again reuses all of them
        var before = Directory.GetFiles(folder).ToDictionary(f => f, File.ReadAllBytes);
        Convert().WriteTo(Path.Combine(folder, "again.rfg"));
        Assert.Equal(before.Count + 2, Directory.GetFiles(folder).Length); // again.rfg and again_info.txt
        foreach (var (file, bytes) in before) Assert.Equal(bytes, File.ReadAllBytes(file));
        Assert.Contains("wall_fx_2.atx", RfgReader.Read(File.ReadAllBytes(Path.Combine(folder, "again.rfg")), "again.rfg").AllBrushes.SelectMany(b => b.Geometry.Textures));
    }

    // ---------------------------------------------------------------- the option, and what is said

    private static string Said(CubePrepared p) => string.Join("\n", p.Issues);

    private static byte[] Group(CubePrepared p) => Writing.RfgWriter.Write((RfGroupFile)CubeLevelConversion.ToRfg(p, "room.ogz", new LvlConvertOptions()).Output!, new Writing.RfgWriteOptions { Version = RfgReader.AlpineVersion }).Bytes;

    [Fact]
    public void Without_the_option_the_output_is_that_of_a_map_with_images_only()
    {
        const string Materials = "setshader bumpspecmapparallaxglowworld\nsetshaderparam glowcolor 1 1 0\ntexture 0 wall.tga 1 3 4 2\ntexture n wall_n.tga\ntexture s wall_s.tga\ntexture z wall_z.tga\ntexture g wall_g.tga\ntexscroll 1 1\ntexcolor 1 0 0\ntexture 0 grey.tga";
        const string Plain = "texture 0 wall.tga 1 3 4 2\ntexture 0 grey.tga";
        var off = new CubeConvertOptions { MaterialMaps = false, NamePrefix = "x_" };
        var map = Room(2, 1, 3).DefaultVSlots(3).VSlot(1 | 16 | 128, 1);
        var with = Prepare(Make(Materials), map, off);
        var plain = Prepare(Make(Plain), map, off);
        Assert.Equal(["x_grey.tga", "x_wall.tga"], with.SideFiles.Select(s => s.FileName).Order(StringComparer.Ordinal));
        Assert.Equal(plain.SideFiles.Select(s => (s.FileName, Convert.ToHexString(s.Bytes))), with.SideFiles.Select(s => (s.FileName, Convert.ToHexString(s.Bytes))));
        Assert.Equal(Group(plain), Group(with));
        Assert.Equal(plain.Info, with.Info);
        Assert.Equal(Said(plain), Said(with));
        // a map with images only is the same with the option on
        var on = Prepare(Make(Plain), Room(2), off with { MaterialMaps = true });
        var same = Prepare(Make(Plain), Room(2), off);
        Assert.Equal(same.Info, on.Info);
        Assert.Equal(Said(same), Said(on));
        Assert.Equal(Group(same), Group(on));
        // and textures that are not copied have no .atx
        Assert.Empty(Prepare(Make(Materials), map, new CubeConvertOptions { CopyTextures = false }).SideFiles);
    }

    [Fact]
    public void The_report_and_the_information_say_what_was_carried_and_left_out()
    {
        var p = Prepare(Make("""
            setshader bumpenvspecmapworld
            texture 0 wall.tga
            texture n wall_n.tga
            texture s nosuch_s.tga
            texture z wall_z.tga
            setshader pulseworld
            texture 0 grey.tga
            texture d wall.tga
            """), Room(2));
        Check(p);
        var section = Assert.Single(CubeLevelInfo.Sections(p.Info!), s => s.Name == "Material maps and scrolling");
        var items = section.Items.ToDictionary(i => i.Name!, i => i.Value);
        Assert.StartsWith("2; 1 of them name one of 1 .atx file", items["Textures of the brushes"], StringComparison.Ordinal);
        Assert.StartsWith("1 (green turned round", items["Normal maps"], StringComparison.Ordinal);
        Assert.StartsWith("1 (", items["Environment reflections, not carried"], StringComparison.Ordinal);
        Assert.StartsWith("1 (", items["Second images, not carried"], StringComparison.Ordinal);
        Assert.StartsWith("1 (", items["Maps their shader does not use, not carried"], StringComparison.Ordinal);
        Assert.Equal("1 (packages/nosuch_s.tga)", items["Maps missing from the install or not readable, not carried"]);
        Assert.DoesNotContain("Specular maps", items.Keys);
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeTextures && i.Severity == LvlIssueSeverity.Warning && i.Message.Contains("packages/nosuch_s.tga", StringComparison.Ordinal));
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeTextures && i.Kind == LvlIssueKind.Approximated && i.Message.StartsWith("Material maps and scrolling: 1 of 2 textures", StringComparison.Ordinal));
    }

    [Fact]
    public void Odd_values_never_reach_a_file()
    {
        var install = Make("setshader bumpspecmapparallaxpulseglowworld\ntexture 0 wall.tga\ntexture n \"../../outside.tga\"\ntexture s wall_s.tga\ntexture z wall_z.tga\ntexture g wall_g.tga");
        foreach (float v in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, float.MaxValue, float.Epsilon })
        {
            var map = Room(2).DefaultVSlots(2).VSlot(1 | 16 | 128, 1, scroll: new Vector2(v, v), color: new Vector3(v, v, -v),
                parameters: [("specscale", new Vector4(v)), ("parallaxscale", new Vector4(v)), ("glowcolor", new Vector4(v)), ("pulseglowcolor", new Vector4(-v)), ("pulseglowspeed", new Vector4(v))]);
            Check(Prepare(install, map));
        }
    }
}
