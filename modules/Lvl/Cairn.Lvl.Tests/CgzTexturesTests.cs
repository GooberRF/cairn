using System.Text;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;

namespace Cairn.Lvl.Tests;

/// <summary>Texture slots, map models and sky of <c>.cgz</c> maps, from configs held in memory.</summary>
public sealed class CgzTexturesTests
{
    private static CubeFiles Files(params (string Path, string Text)[] files)
    {
        var map = files.ToDictionary(f => f.Path, f => Encoding.Latin1.GetBytes(f.Text), StringComparer.Ordinal);
        return new CubeFiles(p => map.GetValueOrDefault(p), map.ContainsKey);
    }

    private static CgzMap Map(CgzTestWriter w) => CgzReader.Read(w.FillSolid().Build(), "m.cgz");

    private static readonly string Root = Path.Combine(Path.GetTempPath(), "cairn-cgz-not-created");

    [Fact]
    public void Cube1_slots_keep_the_defaults_a_map_does_not_redefine()
    {
        var files = Files(
            ("data/default_map_settings.cfg", """
                texturereset
                texture 0 "ik2k/sky.jpg"
                texture 0 "golgotha/water2.jpg"
                texture 0 a/wall.jpg
                texture 0 a/floor.jpg
                mapmodelreset
                mapmodel 2 3 1 4 "tree"
                loadsky "ik2k/env/iklake"
                fog 100
                """),
            ("packages/base/m.cfg", "texturereset; texture 0 b/sky.jpg; texture 1 b/anim.jpg; alias x [y]; mapmodel 1 1 0 0 bush"));
        var map = Map(new CgzTestWriter { Magic = "CUBE", Version = 5 });
        var install = new CubeInstall(CubeGame.Cube1, Root, true);
        string mapPath = Path.Combine(Root, "packages", "base", "m.cgz");
        Assert.Equal(["data/default_map_settings.cfg", "packages/base/m.cfg"], CgzTextures.Configs(map, mapPath, install, files));
        var t = CgzTextures.ForMap(map, mapPath, install, files);
        // texturereset restarts the counter only; the frame-1 line takes slot 1 without changing what is drawn
        Assert.Equal(["packages/b/sky.jpg", "packages/golgotha/water2.jpg", "packages/a/wall.jpg", "packages/a/floor.jpg"], t.Slots.Select(s => s.Image));
        Assert.Equal(4, t.SlotCount);
        Assert.Equal(new CubeFaceTexture(2, 2, "packages/a/wall.jpg", 1, 0, 0, 0, CubeTextureSource.Slot), t.Resolve(2));
        Assert.Equal(new CubeFaceTexture(4, -1, "data/crosshair.png", 1, 0, 0, 0, CubeTextureSource.NoTexture), t.Resolve(4));
        Assert.True(t.Resolve(0).IsSky);
        Assert.Equal([new CgzMapModel(0, 2, 3, 1, 4, 1, 0, "tree", "packages/models/tree"), new CgzMapModel(1, 1, 1, 0, 0, 1, 0, "bush", "packages/models/bush")], t.MapModels);
        Assert.Equal(("ik2k/env/iklake", "packages/ik2k/env/iklake_ft.jpg"), (t.Sky, t.SkyImage("ft")));
        Assert.Equal(1, t.Script.Skipped["alias"]);
        Assert.Equal(1, t.Script.Ignored["fog"]);

        // at most 256 slots
        var many = CgzTextures.Run(map, Files(("d.cfg", "loop i 300 [texture 0 x.jpg]")), ["d.cfg"]);
        Assert.Equal(256, many.SlotCount);
        Assert.Equal(CubeTextureSource.NoTexture, many.Resolve(256).Source);
    }

    [Fact]
    public void AssaultCube_1_2_slots_have_scales_and_a_no_texture_image()
    {
        var files = Files(
            ("config/default_map_settings.cfg", """
                texturereset
                texture 0 "kurt/klite1.jpg"
                texture 2 "a.jpg"
                texture 3 "b.jpg"
                texture -1 c.jpg
                mapmodelreset
                mapmodel 4 2 4 0 "trees/pine"
                loadsky "textures/skymaps/steini/steini4"
                mapsound "ambience/x" 2
                """),
            ("packages/maps/package.cfg", ""),
            ("packages/maps/official/m.cfg", "texture 0 \"d.jpg\"; texture 0 \"../models/mapmodels/box/skin.jpg\"; texture 0 \"../../../x.jpg\""));
        var map = Map(new CgzTestWriter { Version = 9 });
        var install = new CubeInstall(CubeGame.AssaultCube, Root, true);
        string mapPath = Path.Combine(Root, "packages", "maps", "official", "m.cgz");
        Assert.Equal(["config/default_map_settings.cfg", "packages/maps/package.cfg", "packages/maps/official/m.cfg"], CgzTextures.Configs(map, mapPath, install, files));
        var t = CgzTextures.ForMap(map, mapPath, install, files);
        // ".." steps out of the texture folder, but never out of the install
        Assert.Equal(["packages/textures/kurt/klite1.jpg", "packages/textures/a.jpg", "packages/textures/b.jpg", "packages/textures/c.jpg", "packages/textures/d.jpg",
                "packages/models/mapmodels/box/skin.jpg", null],
            t.Slots.Select(s => s.Image));
        Assert.Equal([1f, 2f, 1f, 1f, 1f, 1f, 1f], t.Slots.Select(s => s.Scale)); // scales outside (0, 2] are 1
        Assert.Equal(new CubeFaceTexture(7, -1, "packages/misc/notexture.jpg", 1, 0, 0, 0, CubeTextureSource.NoTexture), t.Resolve(7));
        Assert.Equal(new CgzMapModel(0, 4, 2, 4, 0, 1, 0, "trees/pine", "packages/models/mapmodels/trees/pine"), Assert.Single(t.MapModels));
        Assert.Equal("packages/textures/skymaps/steini/steini4_lf.jpg", t.SkyImage("lf"));
        Assert.Equal(1, t.Script.Ignored["mapsound"]);

        var notexture = CgzTextures.Run(map, Files(("m.cfg", "loadnotexture \"misc/nt.png\"")), ["m.cfg"]);
        Assert.Equal("packages/textures/misc/nt.png", notexture.Resolve(0).Image);
    }

    [Fact]
    public void AssaultCube_1_3_runs_only_the_embedded_config_when_the_map_says_so()
    {
        const string embedded = """
            loadnotexture ""
            loadsky "makke/mountain"
            mapmodelreset
            mapmodel 0 0 0 0 "./misc/box"
            mapmodel 2 4 1 2.5 "x/y" 1
            mapmodel 1 1 1 9 "z"
            mapmodel 1 1 1 "" ""
            texturereset
            texture 0 "sky/a.jpg"
            texture 3 "b/<decal>c.png"
            texture 5 d.jpg
            """;
        var files = Files(("config/default_map_settings.cfg", "texturereset; texture 0 a.jpg; texture 0 b.jpg"), ("packages/maps/m.cfg", "texture 0 c.jpg"),
            ("packages/maps/package.cfg", "texture 0 p.jpg"));
        var install = new CubeInstall(CubeGame.AssaultCube, Root, true);
        string mapPath = Path.Combine(Root, "packages", "maps", "m.cgz");

        var auto = Map(new CgzTestWriter { Version = 10, Flags = CgzMap.AutoMapConfigFlag }.Config(embedded));
        Assert.Empty(CgzTextures.Configs(auto, mapPath, install, files));
        var t = CgzTextures.ForMap(auto, mapPath, install, files);
        Assert.Equal(["packages/textures/sky/a.jpg", "packages/textures/b/c.png", "packages/textures/d.jpg"], t.Slots.Select(s => s.Image));
        Assert.Equal([1f, 3f, 1f], t.Slots.Select(s => s.Scale)); // 1.3 allows up to 4
        Assert.Equal(
            [
                new CgzMapModel(0, 0, 0, 0, 0, 1, 0, "./misc/box", "packages/models/mapmodels/misc/box"),
                new CgzMapModel(1, 2, 4, 1, 0, 2.5f, 1, "x/y", "packages/models/mapmodels/x/y"),
                new CgzMapModel(2, 1, 1, 1, 0, 1, 0, "z", "packages/models/mapmodels/z"),
            ], t.MapModels);
        Assert.Equal(1, t.Script.Ignored["mapmodel"]); // no scale and no name: the game ignores it
        Assert.Equal("packages/textures/skymaps/makke/mountain", t.SkyBase);
        Assert.Equal("packages/misc/notexture.jpg", t.NoTextureImage);
        Assert.Equal(t.Slots.Select(s => s.Image), CgzTextures.Empty(auto).Slots.Select(s => s.Image));

        // without the flag: the default settings and the map's config (no package.cfg), then the embedded config
        var plain = Map(new CgzTestWriter { Version = 10 }.Config("texture 0 e.jpg"));
        Assert.Equal(["config/default_map_settings.cfg", "packages/maps/m.cfg"], CgzTextures.Configs(plain, mapPath, install, files));
        Assert.Equal(["packages/textures/a.jpg", "packages/textures/b.jpg", "packages/textures/c.jpg", "packages/textures/e.jpg"],
            CgzTextures.ForMap(plain, mapPath, install, files).Slots.Select(s => s.Image));
    }

    [Fact]
    public void The_install_is_found_for_both_games()
    {
        string root = Path.Combine(Path.GetTempPath(), "cairn-cgz-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "ac", "config"));
            Directory.CreateDirectory(Path.Combine(root, "ac", "packages", "maps", "official"));
            File.WriteAllText(Path.Combine(root, "ac", "config", "default_map_settings.cfg"), "texturereset; texture 0 \"a.jpg\"");
            File.WriteAllText(Path.Combine(root, "ac", "packages", "maps", "official", "m.cfg"), "texture 0 \"b.jpg\"");
            string acMap = Path.Combine(root, "ac", "packages", "maps", "official", "m.cgz");
            var ac = CubeInstall.Find(acMap, CubeGame.AssaultCube);
            Assert.Equal((Path.Combine(root, "ac"), true), (ac.Root, ac.HasDefaultSettings));
            var map = Map(new CgzTestWriter { Version = 8 });
            Assert.Equal(2, CgzTextures.ForMap(map, acMap, ac, CubeFiles.FromFolders([ac.Root])).SlotCount);

            Directory.CreateDirectory(Path.Combine(root, "cube", "data"));
            Directory.CreateDirectory(Path.Combine(root, "cube", "packages", "base"));
            File.WriteAllText(Path.Combine(root, "cube", "data", "default_map_settings.cfg"), "texturereset; texture 0 \"a.jpg\"");
            var cube = CubeInstall.Find(Path.Combine(root, "cube", "packages", "base", "m.cgz"), CubeGame.Cube1);
            Assert.Equal((Path.Combine(root, "cube"), true), (cube.Root, cube.HasDefaultSettings));
            // the other game's settings folder is not taken
            Assert.False(CubeInstall.Find(acMap, CubeGame.Cube1).HasDefaultSettings);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
