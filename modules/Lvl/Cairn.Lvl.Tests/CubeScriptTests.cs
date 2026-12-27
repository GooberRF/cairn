using System.Text;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;

namespace Cairn.Lvl.Tests;

/// <summary>The CubeScript reader, the texture slot binding and resolver, and the install lookup, on files held in memory.</summary>
public sealed class CubeScriptTests
{
    /// <summary>An install in memory: relative path to text. Images are files too (any content).</summary>
    private static CubeFiles Files(params (string Path, string Text)[] files)
    {
        var map = files.ToDictionary(f => f.Path, f => Encoding.Latin1.GetBytes(f.Text), StringComparer.Ordinal);
        return new CubeFiles(p => map.GetValueOrDefault(p), map.ContainsKey);
    }

    /// <summary>Records every command it is given.</summary>
    private sealed class Recorder : ICubeCommandSink
    {
        public List<CubeCommand> Commands { get; } = [];
        public CubeCommandResult Run(CubeScript script, CubeCommand command)
        {
            if (command.Name is "unknown" or "if") return CubeCommandResult.Skipped;
            Commands.Add(command);
            return CubeCommandResult.Run;
        }
    }

    private static (Recorder Sink, CubeScript Script) Parse(string text, CubeFiles? files = null)
    {
        var sink = new Recorder();
        var script = new CubeScript(files ?? Files(), sink);
        script.RunText(text);
        return (sink, script);
    }

    [Fact]
    public void Commands_split_on_lines_and_semicolons_with_comments_strings_and_blocks()
    {
        const string text = """
            // a comment line
            texture 0 "ik2k/a b.jpg" 1 2 3 0.5   // trailing comment
            setshader stdworld; texscale 2
            echo "a ^"quoted^" word^n" [block
              spanning "]" lines // with a ] in a comment
            ] (expr [x]) $var tail
            x = [alias body]
            if (> 1 0) [texture 0 "never.jpg"]
            unknown 1 2
            ]
            word"glued"
            """;
        var (sink, script) = Parse(text);
        var c = sink.Commands;
        Assert.Equal(["texture", "setshader", "texscale", "echo", "word"], c.Select(x => x.Name));
        Assert.Equal(["0", "ik2k/a b.jpg", "1", "2", "3", "0.5"], c[0].Arguments.Select(a => a ?? "(null)"));
        Assert.Equal(2, c[0].Line);
        Assert.Equal(["2"], c[2].Arguments.Select(a => a ?? "(null)"));
        var echo = c[3];
        Assert.Equal("a \"quoted\" word\n", echo.Arg(0));
        Assert.StartsWith("block", echo.Arg(1));
        Assert.Contains("\"]\"", echo.Arg(1));
        Assert.Null(echo.Arg(2)); // (expression)
        Assert.Null(echo.Arg(3)); // $var
        Assert.Equal("tail", echo.Arg(4));
        Assert.Equal("", echo.Arg(9)); // missing
        Assert.Equal(["glued"], c[4].Arguments.Select(a => a ?? "(null)"));
        // the alias, the condition and the unknown command are skipped and counted; the stray ] is a problem
        Assert.Equal(1, script.Skipped["alias"]);
        Assert.Equal(1, script.Skipped["unknown"]);
        Assert.Contains(script.Problems, p => p.Contains("stray"));
        Assert.Equal(5, script.Commands);
        Assert.Equal(1, script.Skipped["if"]);
    }

    [Fact]
    public void An_unclosed_block_skips_the_rest_and_a_computed_name_is_skipped()
    {
        var (sink, script) = Parse("a 1\nb [never closed\nc 3\n");
        Assert.Equal(["a"], sink.Commands.Select(x => x.Name));
        Assert.Contains(script.Problems, p => p.Contains("never closed"));
        var (_, computed) = Parse("$cmd 1; (getcmd) 2; [block] 3");
        Assert.Equal(2, computed.Skipped["(computed)"]);
        Assert.Empty(computed.FilesRun); // text run directly is not a file
    }

    [Fact]
    public void Exec_reads_only_inside_the_install_and_is_bounded()
    {
        var files = Files(("a.cfg", "one; exec sub/b.cfg"), ("sub/b.cfg", "two"), ("self.cfg", "exec self.cfg"), ("big.cfg", new string('x', CubeScript.MaxFileBytes + 1)));
        var (sink, script) = Parse("exec a.cfg; exec ../x.cfg; exec /abs.cfg; exec c:/x.cfg; exec missing.cfg; exec self.cfg; exec big.cfg; exec $v", files);
        Assert.Equal(["one", "two"], sink.Commands.Select(c => c.Name));
        Assert.Equal(["a.cfg", "sub/b.cfg", .. Enumerable.Repeat("self.cfg", CubeScript.MaxDepth - 1)], script.FilesRun);
        Assert.Equal(["../x.cfg", "/abs.cfg", "c:/x.cfg", "missing.cfg"], script.Missing);
        Assert.Contains(script.Problems, p => p.Contains("nest deeper"));
        Assert.Contains(script.Problems, p => p.Contains("big.cfg") && p.Contains("larger"));
        Assert.Equal(1, script.Skipped["exec"]);
        Assert.Null(CubeFiles.Normalize("a/../../b"));
        Assert.Equal("a/b/c.cfg", CubeFiles.Normalize(@"a\./b//c.cfg"));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(@"a\b.jpg", "a/b.jpg")]
    [InlineData("<dup:1><mix:a,b>./a.jpg", "a.jpg")]
    [InlineData("x<a>y<b>z", "xyz")]
    [InlineData("<a<b>c>d", "c>d")]
    [InlineData("a>b<c>d<e", "a>bd<e")]
    public void Command_prefixes_of_a_name_are_removed(string? name, string? expected) => Assert.Equal(expected, CubeFiles.StripCommands(name));

    [Fact]
    public void Loop_runs_its_body_as_written()
    {
        var (sink, script) = Parse("loop i 3 [texture 0 pad.png; x $i]; loop i 2 $body; loop i (n) [y]");
        Assert.Equal(["texture", "x", "texture", "x", "texture", "x"], sink.Commands.Select(c => c.Name));
        Assert.Null(sink.Commands[1].Arg(0));
        Assert.Equal(2, script.Skipped["loop"]);
    }

    [Fact]
    public void Numbers_read_as_the_game_reads_them()
    {
        Assert.Equal(16, CubeScript.ParseInt("0x10"));
        Assert.Equal(8, CubeScript.ParseInt("010"));
        Assert.Equal(-3, CubeScript.ParseInt(" -3"));
        Assert.Equal(12, CubeScript.ParseInt("12abc"));
        Assert.Equal(0, CubeScript.ParseInt("abc"));
        Assert.Equal(0, CubeScript.ParseInt(null));
        Assert.Equal(0.5f, CubeScript.ParseFloat(".5"));
        Assert.Equal(100f, CubeScript.ParseFloat("1e2"));
        Assert.Equal(2f, CubeScript.ParseFloat("2x"));
        Assert.Equal(0f, CubeScript.ParseFloat("-"));
    }

    // ---------------------------------------------------------------- texture slots

    private const string Sauer = "data/default_map_settings.cfg";

    [Fact]
    public void Sauerbraten_slots_without_file_slots_are_their_index()
    {
        var files = Files((Sauer, """
            exec "data/models.cfg"
            materialreset
            texture water "golgotha/water2.jpg"
            texture 1 "textures/waterfall.jpg"
            texturereset
            setshader stdworld
            texture 0 "textures/sky.png"
            texture 0 "textures/default.png"
            texture 0 "<agrad:0,0.2>aard/grass.jpg" 3 4 5 2
            texture n "aard/grass_n.jpg"
            texture 0 [ik2k/brick.jpg]
            texscale 0.5; texrotate 9; texoffset 7 -2
            texture foo "word/is/diffuse.jpg"
            texture lava "dg/lava.jpg"
            texture 1 "dg/lava_fall.jpg"
            skybox "skyboxes/remus/sky01"
            """), ("data/models.cfg", "mapmodelreset; mmodel tree1; mapmodel 0 0 0 dcp/tree2; mmodel $x"),
            ("packages/textures/default.png", ""), ("packages/aard/grass.jpg", ""));
        var t = CubeTextures.Run(CubeGame.Sauerbraten, [], files, [Sauer, "packages/base/missing.cfg"]);
        Assert.Equal(5, t.SlotCount);
        Assert.Equal(["packages/textures/sky.png", "packages/textures/default.png", "packages/aard/grass.jpg", "packages/ik2k/brick.jpg", "packages/word/is/diffuse.jpg"],
            t.Slots.Select(s => s.Image));
        Assert.Equal("<agrad:0,0.2>aard/grass.jpg", t.Slots[2].Name);
        Assert.Equal(new CubeFaceTexture(2, 2, "packages/aard/grass.jpg", 2, 3, 4, 5, CubeTextureSource.Slot), t.Resolve(2));
        Assert.Equal(new CubeFaceTexture(3, 3, "packages/ik2k/brick.jpg", 0.5f, 7, 7, 0, CubeTextureSource.Slot), t.Resolve(3));
        Assert.True(t.Resolve(0).IsSky);
        // an index with no slot draws slot 1
        Assert.Equal(new CubeFaceTexture(99, 1, "packages/textures/default.png", 1, 0, 0, 0, CubeTextureSource.DefaultGeometry), t.Resolve(99));
        Assert.Equal(["tree1", "dcp/tree2", null], t.MapModels);
        Assert.Equal("skyboxes/remus/sky01", t.Skybox);
        Assert.Equal(["packages/base/missing.cfg"], t.Script.Missing);
        Assert.Equal(1, t.Script.Ignored["setshader"]);
        // no slot 1 at all: the game's "no texture" image
        var none = CubeTextures.Empty(CubeGame.Sauerbraten).Resolve(5);
        Assert.Equal((CubeTextureSource.NoTexture, "packages/textures/notexture.png"), (none.Source, none.Image));
    }

    [Fact]
    public void Slots_bind_to_unchanged_file_slots_and_variants_follow_their_root()
    {
        // 0 and 1 unchanged; 2 a variant of 1 (scale 2); 3 unchanged; 4 a variant of 3 (rotation 1, offset); 5 changed with no chain
        OgzVSlot[] file =
        [
            OgzVSlot.Default, OgzVSlot.Default,
            new(OgzVSlotFields.Scale, 1, 2, 0, 0, 0),
            OgzVSlot.Default,
            new(OgzVSlotFields.Rotation | OgzVSlotFields.Offset, 3, 1, 1, 8, 9),
            new(OgzVSlotFields.Scale, -1, 3, 0, 0, 0),
        ];
        var files = Files(("m.cfg", "texturereset; texture 0 sky.png; texture 0 a.png 2; texture 0 b.png 0 1 1 4; texture 0 c.png; texscale 3"));
        var t = CubeTextures.Run(CubeGame.Sauerbraten, file, files, ["m.cfg"]);
        Assert.Equal(4, t.SlotCount);
        Assert.Equal((1, "packages/a.png", 2f, 2), (t.Resolve(2).Slot, t.Resolve(2).Image, t.Resolve(2).Scale, t.Resolve(2).Rotation)); // own scale, root's rotation
        // the variant of 3 keeps its rotation and offset and takes its root's scale
        Assert.Equal((2, 4f, 1, 8, 9, 4f), (t.Resolve(4).Slot, t.Resolve(4).Scale, t.Resolve(4).Rotation, t.Resolve(4).OffsetX, t.Resolve(4).OffsetY, t.Resolve(3).Scale));
        Assert.Equal(2, t.Resolve(3).Slot);
        // slot 3 skips the changed 4 and 5 and takes a new virtual slot after them
        Assert.Equal(3, t.Resolve(6).Slot);
        Assert.Equal(3f, t.Resolve(6).Scale);
        Assert.Equal(CubeTextureSource.DefaultGeometry, t.Resolve(5).Source); // changed with no chain: never bound
    }

    [Fact]
    public void Texturereset_detaches_slots_and_their_virtual_slots_draw_no_texture()
    {
        OgzVSlot[] file = [OgzVSlot.Default, OgzVSlot.Default, OgzVSlot.Default, new(OgzVSlotFields.Scale, -1, 2, 0, 0, 0)];
        var files = Files(("d.cfg", "texture 0 sky.png; texture 0 one.png; texture 0 two.png"), ("m.cfg", "texturereset 1; texture 0 new.png"));
        var t = CubeTextures.Run(CubeGame.Sauerbraten, file, files, ["d.cfg", "m.cfg"]);
        Assert.Equal(["packages/sky.png", "packages/new.png"], t.Slots.Select(s => s.Image));
        Assert.Equal("packages/new.png", t.Resolve(1).Image);
        // vslot 2 lost its slot but stays (a changed slot follows it): the game draws "no texture"
        Assert.Equal(CubeTextureSource.NoTexture, t.Resolve(2).Source);
    }

    [Fact]
    public void Tesseract_uses_its_helper_aliases_and_only_changes_its_current_slot()
    {
        var files = Files(
            ("config/default_map_settings.cfg", "texturereset; texsky; texload base/a; texload gone; texture decal \"d.png\"; texscale 4; texture water w.png; texrotate 3; texture 1 x.png"),
            ("media/texture/base/a.tex", "setshader bumpworld; texture 0 \"base/a.png\"; texture n \"base/a_n.png\"; texscale 2"),
            ("m.cfg", "texture 0 b.png; texture n b_n.png; texoffset 3 4; texture foo c.png; mapmodel tree; mmodel x"));
        var t = CubeTextures.Run(CubeGame.Tesseract, [], files, ["config/default_map_settings.cfg", "m.cfg"]);
        Assert.Equal(["media/texture/game/sky.png", "media/texture/base/a.png", "media/texture/game/notexture.png", "media/texture/b.png"], t.Slots.Select(s => s.Image));
        Assert.Equal(2f, t.Resolve(1).Scale); // the decal's and the water's texscale and texrotate did not touch it
        Assert.Equal(0, t.Resolve(1).Rotation);
        Assert.Equal((3, 4), (t.Resolve(3).OffsetX, t.Resolve(3).OffsetY));
        Assert.Equal(["media/texture/gone.tex"], t.Script.Missing);
        Assert.Equal(["tree"], t.MapModels);
        Assert.Equal(1, t.Script.Skipped["mmodel"]);
        Assert.Equal("media/texture/game/notexture.png", CubeTextures.Empty(CubeGame.Tesseract).Resolve(1).Image);
    }

    // ---------------------------------------------------------------- install lookup

    [Fact]
    public void The_install_is_found_by_walking_up_from_the_map()
    {
        string root = Path.Combine(Path.GetTempPath(), "cairn-cube-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "sauer", "data"));
            Directory.CreateDirectory(Path.Combine(root, "sauer", "packages", "base"));
            File.WriteAllText(Path.Combine(root, "sauer", "data", "default_map_settings.cfg"), "texture 0 \"sky.png\"");
            File.WriteAllText(Path.Combine(root, "sauer", "packages", "base", "m.cfg"), "texture 0 \"x.png\"");
            string sauerMap = Path.Combine(root, "sauer", "packages", "base", "m.ogz");
            var sauer = CubeInstall.Find(sauerMap, CubeGame.Sauerbraten);
            Assert.Equal((Path.Combine(root, "sauer"), true), (sauer.Root, sauer.HasDefaultSettings));
            Assert.Equal(["data/default_map_settings.cfg", "packages/base/m.cfg"], sauer.Configs(sauerMap));
            var files = CubeFiles.FromFolders([sauer.Root]);
            Assert.Equal(2, CubeTextures.Run(CubeGame.Sauerbraten, [], files, sauer.Configs(sauerMap)).SlotCount);
            Assert.Null(files.Read("../escape.cfg"));

            // no default settings: the folder above "media" (Tesseract), else the map's own folder
            Directory.CreateDirectory(Path.Combine(root, "tess", "media", "map"));
            var tess = CubeInstall.Find(Path.Combine(root, "tess", "media", "map", "t.ogz"), CubeGame.Tesseract);
            Assert.Equal((Path.Combine(root, "tess"), false), (tess.Root, tess.HasDefaultSettings));
            Assert.Equal(["media/map/t.cfg"], tess.Configs(Path.Combine(root, "tess", "media", "map", "t.ogz")));
            var loose = CubeInstall.Find(Path.Combine(root, "loose.ogz"), CubeGame.Tesseract);
            Assert.Equal(root, loose.Root);

            // folders searched in order as one install
            Directory.CreateDirectory(Path.Combine(root, "second", "packages"));
            File.WriteAllText(Path.Combine(root, "second", "packages", "only.png"), "");
            var layered = CubeFiles.FromFolders([Path.Combine(root, "sauer"), Path.Combine(root, "second")]);
            Assert.True(layered.Exists("packages/only.png"));
            Assert.NotNull(layered.Read("data/default_map_settings.cfg"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
