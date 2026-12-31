using System.Text;
using Cairn.Formats;
using Cairn.Lvl.Conversion;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;
using Cairn.Lvl.Writing;
using Cairn.Rfa.Formats.V3d;
using Cairn.Rfa.Linting;
using static Cairn.Lvl.Tests.CubeModelTestWriter;

namespace Cairn.Lvl.Tests;

/// <summary>
/// Map models: the md2, md3 and OBJ readers and the model configs on tiny files built in memory, and the conversion of
/// placed models to <c>.v3m</c> meshes and Alpine static meshes for each game, in a small install written to a temporary
/// folder (never game data).
/// </summary>
public sealed class CubeMapModelTests
{
    // ---------------------------------------------------------------- readers

    [Fact]
    public void Md2_reads_one_frame_through_the_GL_commands()
    {
        var frames = new (byte, byte, byte)[][]
        {
            [(0, 0, 0), (1, 0, 0), (0, 1, 0), (1, 1, 0)],
            [(0, 0, 2), (2, 0, 2), (0, 2, 2), (2, 2, 2)],
        };
        var bytes = Md2(new Vector3(2, 2, 2), new Vector3(1, 0, -1), frames,
        [
            new GlCommand(false, [(0f, 0f, 0), (1f, 0f, 1), (0f, 1f, 2), (1f, 1f, 3)]),
            new GlCommand(true, [(0f, 0f, 0), (0f, 1f, 2), (0.5f, 0.5f, 3)]),
        ]);
        var file = Md2Reader.Read(bytes, "t.md2", 1);
        Assert.Equal((2, 1), (file.Frames, file.Frame));
        var mesh = Assert.Single(file.Meshes);
        Assert.Equal("", mesh.Name);
        // a corner is a vertex per (s, t, vertex): five, the fan's (0.5, 0.5, 3) being new
        Assert.Equal(5, mesh.Positions.Length);
        Assert.Equal(new Vector3(1, 0, 3), mesh.Positions[0]); // (0, 0, 2) * 2 + (1, 0, -1)
        Assert.Equal(new Vector3(5, 4, 3), mesh.Positions[3]);
        Assert.Equal(new Vector2(0.5f, 0.5f), mesh.Uvs[4]);
        // strip: (0 1 2), then the odd one turned (1 3 2); fan: (0 2 4)
        Assert.Equal([0, 1, 2, 1, 3, 2, 0, 2, 4], mesh.Indices.ToArray());
        // a frame the file does not have is frame 0
        Assert.Equal(new Vector3(1, 0, -1), Md2Reader.Read(bytes, "t.md2", 7).Meshes[0].Positions[0]);
    }

    [Fact]
    public void Md2_snaps_as_Cube_1_does_and_an_empty_model_has_no_mesh()
    {
        var bytes = Md2(Vector3.One, Vector3.Zero, [[(17, 33, 1), (0, 0, 0), (5, 6, 7)]], [new GlCommand(false, [(0f, 0f, 0), (1f, 0f, 1), (0f, 1f, 2)])]);
        Assert.Equal(new Vector3(16, 32, 0), Md2Reader.Read(bytes, "t.md2", 0, snap: 4).Meshes[0].Positions[0]);
        Assert.Equal(new Vector3(17, 33, 1), Md2Reader.Read(bytes, "t.md2").Meshes[0].Positions[0]);
        Assert.Empty(Md2Reader.Read(Md2(Vector3.One, Vector3.Zero, [[]], []), "nothing.md2").Meshes);
    }

    [Fact]
    public void Damaged_md2_and_md3_files_throw_format_errors()
    {
        var good = Triangle();
        Assert.Throws<AssetFormatException>(() => Md2Reader.Read([.. good.Take(40)], "cut.md2"));
        Assert.Throws<AssetFormatException>(() => Md2Reader.Read(Encoding.Latin1.GetBytes("nonsense nonsense nonsense nonsense nonsense nonsense nonsense!!"), "x.md2"));
        var badIndex = Md2(Vector3.One, Vector3.Zero, [[(0, 0, 0), (1, 0, 0), (0, 1, 0)]], [new GlCommand(false, [(0f, 0f, 0), (1f, 0f, 1), (0f, 1f, 9)])]);
        Assert.Throws<AssetFormatException>(() => Md2Reader.Read(badIndex, "index.md2"));
        var huge = (byte[])good.Clone();
        BitConverter.GetBytes(int.MaxValue).CopyTo(huge, 24); // vertex count
        Assert.Throws<AssetFormatException>(() => Md2Reader.Read(huge, "huge.md2"));

        var md3 = Md3(new Md3Surface("a", [[Vector3.Zero, Vector3.UnitX, Vector3.UnitY]], [Vector2.Zero, Vector2.UnitX, Vector2.UnitY], [0, 1, 5]));
        Assert.Throws<AssetFormatException>(() => Md3Reader.Read(md3, "index.md3"));
        var ok = Md3(new Md3Surface("a", [[Vector3.Zero, Vector3.UnitX, Vector3.UnitY]], [Vector2.Zero, Vector2.UnitX, Vector2.UnitY], [0, 1, 2]));
        Assert.Throws<AssetFormatException>(() => Md3Reader.Read([.. ok.Take(ok.Length - 10)], "cut.md3"));
        Assert.Throws<AssetFormatException>(() => CubeObjModelReader.Read(Encoding.ASCII.GetBytes("v 0 0 0\nf 1 2 3\n"), "bad.obj"));
    }

    [Fact]
    public void Md3_reads_its_surfaces_in_one_frame()
    {
        var bytes = Md3(
            new Md3Surface("body", [[Vector3.Zero, new(1, 0, 0), new(0, 1, 0)], [new(0, 0, 1), new(2, 0, 1), new(0, 2, 1)]], [new(0, 0), new(1, 0), new(0, 1)], [0, 1, 2]),
            new Md3Surface("lid", [[Vector3.Zero, new(0, 0, 1), new(0, 1, 0)], [Vector3.Zero, new(0, 0, 3), new(0, 3, 0)]], [new(0.5f, 0), new(1, 1), new(0, 0.25f)], [2, 1, 0]));
        var file = Md3Reader.Read(bytes, "t.md3", 1);
        Assert.Equal((2, 1), (file.Frames, file.Frame));
        Assert.Equal(["body", "lid"], file.Meshes.Select(m => m.Name));
        Assert.Equal(new Vector3(2, 0, 1), file.Meshes[0].Positions[1]);
        Assert.Equal(new Vector3(0, 3, 0), file.Meshes[1].Positions[2]);
        Assert.Equal(new Vector2(0, 0.25f), file.Meshes[1].Uvs[2]);
        Assert.Equal([2, 1, 0], file.Meshes[1].Indices.ToArray());
    }

    [Fact]
    public void Obj_meshes_follow_the_groups_with_the_games_fans_and_texture_coordinates()
    {
        string text = "v 0 0 0\nv 1 0 0\nv 1 1 0\nv 0 1 0\nvt 0 0\nvt 1 0\nvt 1 1\nvt 0 1\n"
            + "f 1/1 2/2 3/3 4/4\ng lid\nf 1 3 2\ng lid\nf 1/1 2/2 3/3\n";
        var file = CubeObjModelReader.Read(Encoding.ASCII.GetBytes(text), "t.obj");
        // faces before any group are one mesh with no name; each g line starts a mesh
        Assert.Equal(["", "lid", "lid"], file.Meshes.Select(m => m.Name));
        var quad = file.Meshes[0];
        // fans from the first corner, each turned: (2 1 0), (3 2 0)
        Assert.Equal([2, 1, 0, 3, 2, 0], quad.Indices.ToArray());
        Assert.Equal(new Vector2(1, 0), quad.Uvs[2]); // (1, 1) as (u, 1 - v)
        Assert.All(file.Meshes[1].Uvs, uv => Assert.Equal(Vector2.Zero, uv));
    }

    // ---------------------------------------------------------------- configs

    private static CubeFiles Files(Dictionary<string, string> files) =>
        new(p => files.TryGetValue(p, out var s) ? Encoding.Latin1.GetBytes(s) : null, files.ContainsKey);

    [Fact]
    public void A_model_config_sets_parts_skins_and_offsets()
    {
        var files = Files(new()
        {
            ["packages/models/crate/md3.cfg"] = "md3load crate.md3\nmd3skin * skin.png\nmd3skin lid ../shared/lid.jpg\nmdlscale 50\nmdltrans 1 2 3\nmdlyaw 90\nmdlpitch 10\n"
                + "md3anim \"idle|mapmodel\" 4 2\nmdlspec 20\nmdlcollide 0\nmd3load extra.md3\nmd3link 0 1 tag_x\nmd3skin * ../../../../outside.png\nfancy 1\n",
            ["packages/models/crate/crate.md3"] = "",
            ["packages/models/crate/extra.md3"] = "",
        });
        var c = CubeModelConfig.Load(CubeGame.Sauerbraten, "packages/models/crate", files)!;
        Assert.Equal((CubeModelFormat.Md3, true), (c.Format, c.Configured));
        Assert.Equal(["packages/models/crate/crate.md3", "packages/models/crate/extra.md3"], c.Parts.Select(p => p.File));
        Assert.Equal(4, c.Parts[0].Frame);
        Assert.Equal(0, c.Parts[1].PitchScale);
        Assert.Equal([new CubeModelSkin(0, "*", "packages/models/crate/skin.png"), new CubeModelSkin(0, "lid", "packages/models/shared/lid.jpg"), new CubeModelSkin(1, "*", null)], c.Skins);
        Assert.Equal((0.5f, new Vector3(1, 2, 3), 90f, 10f, false, 1), (c.Scale, c.Translate, c.OffsetYaw, c.OffsetPitch, c.Collide, c.Links));
        Assert.Equal(1, c.Script.Skipped["fancy"]);
        Assert.True(c.Script.Ignored.ContainsKey("mdlspec"));
    }

    [Fact]
    public void Models_are_found_in_the_games_order()
    {
        // Sauerbraten: a default tris.md2 wins over an md3.cfg, and its md2.cfg runs after it
        var both = Files(new()
        {
            ["packages/models/a/tris.md2"] = "", ["packages/models/a/md2.cfg"] = "mdlscale 200", ["packages/models/a/skin.jpg"] = "",
            ["packages/models/a/md3.cfg"] = "md3load x.md3", ["packages/models/a/x.md3"] = "",
        });
        var md2 = CubeModelConfig.Load(CubeGame.Sauerbraten, "packages/models/a", both)!;
        Assert.Equal((CubeModelFormat.Md2, false, 2f, "packages/models/a/skin.jpg"), (md2.Format, md2.Configured, md2.Scale, md2.DefaultSkin));

        // a config whose part is missing falls through to the next format; the parent's tris.obj is shared
        var fallthrough = Files(new() { ["packages/models/b/c/md3.cfg"] = "md3load gone.md3", ["packages/models/b/tris.obj"] = "", ["packages/models/b/skin.png"] = "" });
        var obj = CubeModelConfig.Load(CubeGame.Sauerbraten, "packages/models/b/c", fallthrough)!;
        Assert.Equal((CubeModelFormat.Obj, "packages/models/b/tris.obj", "packages/models/b/skin.png"), (obj.Format, obj.Parts[0].File, obj.DefaultSkin));

        // formats this conversion does not read are still found (and named in the report)
        var iqm = Files(new() { ["packages/models/fly/iqm.cfg"] = "iqmload fly.iqm", ["packages/models/fly/fly.iqm"] = "" });
        Assert.Equal(CubeModelFormat.Iqm, CubeModelConfig.Load(CubeGame.Sauerbraten, "packages/models/fly", iqm)!.Format);
        Assert.Null(CubeModelConfig.Load(CubeGame.Sauerbraten, "packages/models/none", iqm));

        // AssaultCube: md2 then md3 only; Cube 1: tris.md2 with skin.jpg
        var ac = Files(new() { ["packages/models/mapmodels/m/md3.cfg"] = "md3load tris.md3\nmdlscale 0", ["packages/models/mapmodels/m/tris.md3"] = "", ["packages/models/mapmodels/m/obj.cfg"] = "" });
        var acModel = CubeModelConfig.Load(CubeGame.AssaultCube, "packages/models/mapmodels/m", ac)!;
        Assert.Equal((CubeModelFormat.Md3, 0.3f), (acModel.Format, acModel.Scale)); // AssaultCube reads mdlscale 0 as 0.3
        var cube1 = Files(new() { ["packages/models/tree/tris.md2"] = "" });
        Assert.Equal("packages/models/tree/skin.jpg", CubeModelConfig.Load(CubeGame.Cube1, "packages/models/tree", cube1)!.DefaultSkin);
    }

    [Fact]
    public void Model_folders_stay_inside_the_install()
    {
        Assert.Equal("media/model/worldgun/railgun", CubeModelConfig.ModelFolder(CubeGame.Tesseract, "../worldgun/railgun"));
        Assert.Equal("packages/spen/qb2x2", CubeModelConfig.ModelFolder(CubeGame.Cube1, "../spen/qb2x2"));
        Assert.Equal("packages/models/mapmodels/a/b", CubeModelConfig.ModelFolder(CubeGame.AssaultCube, "./a\\b"));
        Assert.Null(CubeModelConfig.ModelFolder(CubeGame.Sauerbraten, "../../../escape"));
        Assert.Null(CubeModelConfig.ModelFolder(CubeGame.Sauerbraten, ""));
        Assert.Null(CubeModelConfig.Join("packages/models/x", "C:/windows/x.png"));
        Assert.Equal("packages/models/x/skin.png", CubeModelConfig.Join("packages/models/x", "<dds>skin.png"));
    }

    // ---------------------------------------------------------------- conversion

    /// <summary>A game install in a temporary folder, deleted after the test.</summary>
    internal sealed class Install : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "cairn-c6-" + Guid.NewGuid().ToString("N")[..8]);

        public Install Add(string path, byte[] bytes)
        {
            string full = Path.Combine(Root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllBytes(full, bytes);
            return this;
        }

        public Install Add(string path, string text) => Add(path, Encoding.Latin1.GetBytes(text));

        public void Dispose()
        {
            if (Directory.Exists(Root)) Directory.Delete(Root, true);
        }
    }

    /// <summary>Every vertex of each placed mesh in RF space (the mesh read back from its <c>.v3m</c>, turned and moved by the object).</summary>
    private static List<Vector3> World(CubePrepared p, RfAlpineMesh mesh)
    {
        var side = Assert.Single(p.SideFiles, s => s.FileName == mesh.MeshFile);
        var file = V3dReader.Read(side.Bytes, side.FileName);
        Assert.DoesNotContain(MeshLinter.Analyze(file, new MeshLintContext { FileName = side.FileName }), d => d.Severity == DiagnosticSeverity.Error);
        var description = V3dBuilder.Decompose(file);
        return [.. description.Submeshes.SelectMany(s => s.Lods[0].Groups.SelectMany(g => g.Vertices.Select(v => mesh.Orientation.Transform(s.Offset + v.Position, mesh.Position))))];
    }

    private static void SamePoints(IEnumerable<Vector3> expected, IEnumerable<Vector3> actual)
    {
        var a = actual.Distinct().ToList();
        var e = expected.ToList();
        Assert.Equal(e.Count, a.Count);
        foreach (var x in e) Assert.True(a.Any(y => Vector3.Distance(x, y) < 1e-4f), $"{x} is not a vertex of the placed mesh ({string.Join(" ", a)})");
    }

    /// <summary>The placed mesh's origin is the middle of its box (the mesh's bounds are centred on 0); where its vertices land is checked by <see cref="SamePoints"/>.</summary>
    private static void AtMiddle(CubePrepared p, RfAlpineMesh mesh)
    {
        var file = V3dReader.Read(Assert.Single(p.SideFiles, s => s.FileName == mesh.MeshFile).Bytes, mesh.MeshFile);
        var min = file.Submeshes.Select(s => s.Offset + s.AabbMin).Aggregate(Vector3.Min);
        var max = file.Submeshes.Select(s => s.Offset + s.AabbMax).Aggregate(Vector3.Max);
        Assert.True(((min + max) / 2).Length() < 1e-5f, $"{mesh.MeshFile}: bounds {min} to {max}");
    }

    [Fact]
    public void A_model_above_its_origin_is_moved_to_its_middle_and_shows_where_the_game_shows_it()
    {
        // game points (0,0,2), (8,0,2), (0,8,10) (obj (x, y, z) is the game's (z, -x, y)): all above the model's origin
        using var install = new Install()
            .Add("config/default_map_settings.cfg", "mapmodel \"box\"")
            .Add("media/model/mapmodel/box/obj.cfg", "objload box.obj\nobjskin * skin.tga")
            .Add("media/model/mapmodel/box/skin.tga", Image())
            .Add("media/model/mapmodel/box/box.obj", "v 0 2 0\nv 0 2 8\nv -8 10 0\nf 1 2 3\n");
        // slot 0: yaw 30 at (2, 2, 1), yaw 0 at (1, 1, 1), and yaw 0 at (4, 4, 9), whose middle, (4, 4, 6) further, is in a solid cube
        var w = OneRoom("TMAP", 1, "Tesseract").Entity(2, 2, 1, 2, 0, 30).Entity(1, 1, 1, 2, 0, 0).Entity(4, 4, 9, 2, 0, 0);
        var p = CubeLevelConversion.PrepareOgz(w.Bytes(), "test.ogz", new LvlConvertOptions(), [install.Root]);
        var meshes = p.Level!.Objects.AlpineMeshes;
        Assert.Equal(3, meshes.Length);
        // one mesh for every placement, its origin the middle of its box
        var side = Assert.Single(p.SideFiles, s => s.FileName.EndsWith(".v3m", StringComparison.Ordinal));
        Assert.All(meshes, m => Assert.Equal(side.FileName, m.MeshFile));
        foreach (var m in meshes) AtMiddle(p, m);
        var space = p.Space!;
        Assert.True(Vector3.Distance(space.Point(5, 5, 7), meshes[1].Position) < 1e-5f, $"{meshes[1].Position}");

        // the turned placement's vertices are where the game draws them
        var (s, c) = (Math.Sin(Math.PI / 6), Math.Cos(Math.PI / 6));
        Vector3 Game(double x, double y, double z) => space.Point(2 + c * x - s * y, 2 + s * x + c * y, 1 + z);
        SamePoints([Game(0, 0, 2), Game(8, 0, 2), Game(0, 8, 10)], World(p, meshes[0]));
        SamePoints([space.Point(1, 1, 3), space.Point(9, 1, 3), space.Point(1, 9, 11)], World(p, meshes[1]));

        // the third's origin is in solid: reported
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeObjects && i.Severity == LvlIssueSeverity.Warning
            && i.Message.StartsWith("1 map model placement has its origin (the middle of the mesh) inside solid geometry", StringComparison.Ordinal) && i.Message.Contains("box (1)", StringComparison.Ordinal));
    }

    private static OgzTestWriter OneRoom(string magic = "OCTA", int version = 33, string game = "fps")
    {
        var w = new OgzTestWriter { Magic = magic, Version = version, GameIdent = game, WorldSize = 16 };
        w.Leaf(OgzTestWriter.Empty);
        for (int i = 1; i < 8; i++) w.Leaf(OgzTestWriter.Solid);
        return w;
    }

    [Fact]
    public void A_Sauerbraten_model_is_written_once_and_placed_at_its_yaw()
    {
        using var install = new Install()
            .Add("data/default_map_settings.cfg", "mmodel \"box\"\nmmodel \"\"\nmmodel \"broken\"\nmmodel \"fly\"")
            .Add("packages/models/box/tris.md2", Triangle())
            .Add("packages/models/box/md2.cfg", "mdlscale 200\nmd2skin * skin.tga")
            .Add("packages/models/box/skin.tga", Image())
            .Add("packages/models/broken/tris.md2", "nonsense")
            .Add("packages/models/fly/iqm.cfg", "iqmload fly.iqm")
            .Add("packages/models/fly/fly.iqm", "");
        // map model: type 2, yaw (attr1), slot (attr2)
        var w = OneRoom().Entity(4, 4, 4, 2, 90, 0).Entity(5, 4, 4, 2, 0, 0).Entity(6, 6, 6, 2, 0, 1).Entity(6, 6, 6, 2, 0, 2).Entity(6, 6, 6, 2, 0, 3);
        var options = new LvlConvertOptions { Cube = new CubeConvertOptions() };
        var p = CubeLevelConversion.PrepareOgz(w.Bytes(), "test.ogz", options, [install.Root]);
        var meshes = p.Level!.Objects.AlpineMeshes;
        Assert.Equal(2, meshes.Length);
        Assert.All(meshes, m => Assert.Equal("box.v3m", m.MeshFile));
        // named as the editor names a new static mesh
        Assert.All(meshes, m => Assert.Equal(CubeLevelConversion.MeshScriptName, m.ScriptName));
        Assert.Single(p.SideFiles, s => s.FileName.EndsWith(".v3m", StringComparison.Ordinal));
        Assert.Contains(p.SideFiles, s => s.FileName == "box_skin.tga");
        Assert.Equal(2, meshes[0].Collision);

        // the md2's (0,0,0), (16,0,0), (0,32,0) as the game draws them: y flipped, a quarter of mdlscale 200, turned 90
        // degrees about z, at (4, 4, 4); the same mapping as the brushes' lattice
        var space = p.Space!;
        SamePoints([space.Vertex(32, 32, 32), space.Vertex(32, 96, 32), space.Vertex(160, 32, 32)], World(p, meshes[0]));
        AtMiddle(p, meshes[0]);
        SamePoints([space.Point(5, 4, 4), space.Point(13, 4, 4), space.Point(5, -12, 4)], World(p, meshes[1]));

        // what is not converted is listed by name and reason, and the conversion goes on
        var notes = p.Issues.Where(i => i.Code == LvlConvertCodes.CubeObjects).Select(i => i.Message).ToList();
        Assert.Contains(notes, m => m.Contains("slot names no model", StringComparison.Ordinal) && m.Contains("slot 1", StringComparison.Ordinal));
        Assert.Contains(notes, m => m.Contains("damaged", StringComparison.Ordinal) && m.Contains("broken (1)", StringComparison.Ordinal));
        Assert.Contains(notes, m => m.Contains(".iqm model", StringComparison.Ordinal) && m.Contains("fly (1)", StringComparison.Ordinal));
        Assert.Contains(notes, m => m.StartsWith("Map models: 2 placements became Alpine static meshes of 1 model", StringComparison.Ordinal));

        // the filter leaves them out
        var none = CubeLevelConversion.PrepareOgz(w.Bytes(), "test.ogz", new LvlConvertOptions { Cube = new CubeConvertOptions { Objects = LvlObjectKinds.Lights } }, [install.Root]);
        Assert.Empty(none.Level!.Objects.AlpineMeshes);
        Assert.DoesNotContain(none.SideFiles, s => s.FileName.EndsWith(".v3m", StringComparison.Ordinal));
    }

    [Fact]
    public void The_group_file_carries_the_mesh_objects_and_the_meshes_are_planned()
    {
        using var install = new Install()
            .Add("data/default_map_settings.cfg", "mmodel \"box\"")
            .Add("packages/models/box/tris.md2", Triangle());
        var w = OneRoom().Entity(4, 4, 4, 2, 45, 0);
        var c = CubeLevelConversion.ConvertOgz(w.Bytes(), "room.ogz", null, [install.Root]);
        Assert.True(c.HasOutput, c.Report.ToText());
        Assert.Contains("box.v3m", c.PlannedFiles(Path.Combine(install.Root, "out", "room.rfg")).Select(Path.GetFileName));
        var bytes = RfgWriter.Write((RfGroupFile)c.Output!, new RfgWriteOptions { Version = RfgReader.AlpineVersion }).Bytes;
        var read = RfgReader.Read(bytes, "room.rfg");
        Assert.Empty(read.Problems);
        var mesh = Assert.Single(read.Groups.SelectMany(g => g.Objects.AlpineMeshes));
        Assert.Equal("box.v3m", mesh.MeshFile);
        var prepared = CubeLevelConversion.PrepareOgz(w.Bytes(), "room.ogz", new LvlConvertOptions(), [install.Root]);
        Assert.Equal(prepared.Level!.Objects.AlpineMeshes[0].Position, mesh.Position);
        AtMiddle(prepared, prepared.Level!.Objects.AlpineMeshes[0]);
        // yaw 45 about z: the model's +x (RF +Z) turns towards +y (RF +X)
        Assert.Equal(MathF.Sqrt(0.5f), mesh.Orientation.Forward.X, 5);
        Assert.Equal(MathF.Sqrt(0.5f), mesh.Orientation.Forward.Z, 5);
        // and it is written beside the group file
        string target = Path.Combine(install.Root, "out", "room.rfg");
        var written = c.WriteTo(target);
        Assert.Contains(written, f => Path.GetFileName(f) == "box.v3m");
        Assert.True(File.Exists(Path.Combine(install.Root, "out", "box.v3m")));
    }

    [Fact]
    public void Beside_another_group_file_a_skin_of_the_same_name_is_renamed_and_the_mesh_names_it()
    {
        static byte[] Grey(byte value)
        {
            var image = new Formats.Imaging.BgraImage(2, 2);
            for (int i = 0; i < image.Pixels.Length; i++) image.Pixels[i] = i % 4 == 3 ? (byte)255 : value;
            return Formats.Imaging.TgaWriter.Write(image, false);
        }
        static Install Tesseract(byte grey) => new Install()
            .Add("config/default_map_settings.cfg", "mapmodel \"box\"")
            .Add("media/model/mapmodel/box/obj.cfg", "objload box.obj\nobjskin * skin.tga")
            .Add("media/model/mapmodel/box/skin.tga", Grey(grey))
            .Add("media/model/mapmodel/box/box.obj", "v 0 0 0\nv 0 0 8\nv -8 0 0\nf 1 2 3\n");
        using var a = Tesseract(60);
        using var b = Tesseract(200);
        var w = OneRoom("TMAP", 1, "Tesseract").Entity(4, 4, 4, 2, 0, 0);
        LvlConversion From(Install install) => CubeLevelConversion.ConvertOgz(w.Bytes(), "room.ogz", null, [install.Root]);

        // the same map from two installs whose skins differ, into one folder
        string folder = Path.Combine(a.Root, "out");
        var first = From(a).WriteTo(Path.Combine(folder, "room.rfg"));
        var before = first.ToDictionary(f => f, File.ReadAllBytes);
        var second = From(b).WriteTo(Path.Combine(folder, "room (2).rfg"));
        foreach (var (file, bytes) in before) Assert.Equal(bytes, File.ReadAllBytes(file));

        // the second group file places a renamed mesh, which names the renamed skin, which holds the second install's image
        string mesh = Assert.Single(RfgReader.Read(File.ReadAllBytes(second[0]), "room (2).rfg").Groups.SelectMany(g => g.Objects.AlpineMeshes)).MeshFile;
        Assert.Equal("box_2.v3m", mesh);
        string skin = Assert.Single(V3dReader.Read(File.ReadAllBytes(Path.Combine(folder, mesh)), mesh).Submeshes.SelectMany(s => s.Materials)).DiffuseMap.Text;
        Assert.Equal("box_skin_2.tga", skin);
        Assert.Equal(new[] { "box_2.v3m", "box_skin_2.tga", "room (2).rfg", "room (2)_info.txt" }, second.Select(Path.GetFileName).Order(StringComparer.Ordinal));
        string alone = Path.Combine(b.Root, "alone");
        From(b).WriteTo(Path.Combine(alone, "room.rfg"));
        Assert.Equal(File.ReadAllBytes(Path.Combine(alone, "box_skin.tga")), File.ReadAllBytes(Path.Combine(folder, skin)));

        // the same conversion again reuses what is there: nothing new is written
        var again = From(b).WriteTo(Path.Combine(folder, "room (3).rfg"));
        Assert.Equal(new[] { "box_2.v3m", "box_skin_2.tga", "room (3).rfg", "room (3)_info.txt" }, again.Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal(10, Directory.GetFiles(folder).Length); // three group files with their level information, two meshes, two skins
    }

    /// <summary>The texture names an effect's materials name.</summary>
    private static List<string> EffectTextures(string path) =>
        [.. Vfx.Formats.VfxReader.Read(File.ReadAllBytes(path), Path.GetFileName(path)).Sections.OfType<Vfx.Formats.VfxMaterial>()
            .SelectMany(m => new[] { m.Texture0?.Name, m.Texture1?.Name, m.ReflectionTexture }).Where(n => !string.IsNullOrEmpty(n)).Select(n => n!)];

    [Fact]
    public void A_teleporter_effect_names_its_renamed_skin_and_the_group_file_names_the_effect_written()
    {
        using var install = TeleporterInstall().Add("packages/models/teleporter/md2.cfg", "md2skin * skin.tga");
        string folder = Path.Combine(install.Root, "out");
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "teleporter_skin.tga"), [1, 2, 3]);
        var c = CubeLevelConversion.ConvertOgz(TeleporterRoom().Bytes(), "tele.ogz", null, [install.Root]);
        string target = Path.Combine(folder, "tele.rfg");
        var planned = c.PlannedFiles(target);
        var written = c.WriteTo(target);
        Assert.Equal(planned.Order(StringComparer.Ordinal), written.Order(StringComparer.Ordinal));
        Assert.Contains("teleporter_skin_2.tga", written.Select(Path.GetFileName));
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(Path.Combine(folder, "teleporter_skin.tga")));
        Assert.Equal("teleporter.vfx", EffectOf(written[0]));
        Assert.Equal(["teleporter_skin_2.tga"], EffectTextures(Path.Combine(folder, "teleporter.vfx")));

        // the same conversion again reuses the skin and the effect that names it
        var again = c.WriteTo(Path.Combine(folder, "tele (2).rfg"));
        Assert.Equal(["tele (2).rfg", "tele (2)_info.txt", "teleporter.vfx", "teleporter_skin_2.tga"], again.Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_teleporter_effect_beside_another_file_of_its_name_takes_a_free_name_and_the_mesh_object_follows()
    {
        using var install = TeleporterInstall().Add("packages/models/teleporter/md2.cfg", "md2skin * skin.tga");
        string folder = Path.Combine(install.Root, "out");
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "teleporter.vfx"), [1, 2, 3]);
        var c = CubeLevelConversion.ConvertOgz(TeleporterRoom().Bytes(), "tele.ogz", null, [install.Root]);
        var written = c.WriteTo(Path.Combine(folder, "tele.rfg"));
        Assert.Contains("teleporter_2.vfx", written.Select(Path.GetFileName));
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(Path.Combine(folder, "teleporter.vfx")));
        Assert.Equal("teleporter_2.vfx", EffectOf(written[0]));
        Assert.Equal(["teleporter_skin.tga"], EffectTextures(Path.Combine(folder, "teleporter_2.vfx")));
    }

    /// <summary>The mesh file the one mesh object of a written group file names.</summary>
    private static string EffectOf(string path) =>
        Assert.Single(RfgReader.Read(File.ReadAllBytes(path), Path.GetFileName(path)).Groups.SelectMany(g => g.Objects.AlpineMeshes)).MeshFile;

    [Fact]
    public void A_Tesseract_model_is_pitched_sized_and_loses_its_hidden_mesh()
    {
        using var install = new Install()
            .Add("config/default_map_settings.cfg", "mapmodel \"box\"")
            .Add("media/model/mapmodel/box/obj.cfg", "objload box.obj\nobjskin * skin.tga\nobjtricollide hidden\nmdlscale 50")
            .Add("media/model/mapmodel/box/skin.tga", Image())
            // obj (0,0,0), (0,0,8), (-8,0,0) are the game's (0,0,0), (8,0,0), (0,8,0); the hidden mesh is left out
            .Add("media/model/mapmodel/box/box.obj", "v 0 0 0\nv 0 0 8\nv -8 0 0\nv 9 9 9\ng visible\nf 1 2 3\ng hidden\nf 1 2 4\n");
        // map model: type 2, slot, yaw, pitch, roll, size in percent
        var w = OneRoom("TMAP", 1, "Tesseract").Entity(4, 4, 4, 2, 0, 0, 90, 0, 200);
        var p = CubeLevelConversion.PrepareOgz(w.Bytes(), "test.ogz", new LvlConvertOptions(), [install.Root]);
        var mesh = Assert.Single(p.Level!.Objects.AlpineMeshes);
        Assert.Equal("box_s200.v3m", mesh.MeshFile);
        Assert.Equal("Mesh", mesh.ScriptName);
        // half size (mdlscale 50) at 200%: the game's points unchanged; pitch 90 turns +y up to +z
        var space = p.Space!;
        SamePoints([space.Point(4, 4, 4), space.Point(12, 4, 4), space.Point(4, 4, 12)], World(p, mesh));
        Assert.Contains(p.Issues, i => i.Message.Contains("the game does not draw", StringComparison.Ordinal));
    }

    [Fact]
    public void An_AssaultCube_model_stands_on_its_floor_turned_as_the_game_turns_it()
    {
        using var install = new Install()
            .Add("config/default_map_settings.cfg", "mapmodelreset\nmapmodel 2 4 1 0 \"box\"")
            .Add("packages/models/mapmodels/box/md3.cfg", "md3load tris.md3\nmd3skin box skin.tga\nmdlscale 200")
            .Add("packages/models/mapmodels/box/skin.tga", Image())
            .Add("packages/models/mapmodels/box/tris.md3", Md3(new Md3Surface("box", [[Vector3.Zero, new(16, 0, 0), new(0, 32, 0)]], [Vector2.Zero, Vector2.UnitX, Vector2.UnitY], [0, 1, 2])));
        var w = CgzConvertTests.Grid((x, y) => x >= 10 && x < 20 && y >= 10 && y < 15 ? CgzConvertTests.Sq.Space(2, 10) : CgzConvertTests.Sq.Solid(9));
        w.Entity(17, 12, 4, 10, 90, 0); // map model, yaw 90, slot 0
        var p = CubeLevelConversion.PrepareCgz(w.Build(), "test.cgz", new LvlConvertOptions(), [install.Root]);
        var mesh = Assert.Single(p.Level!.Objects.AlpineMeshes);
        Assert.Equal(2, mesh.Collision); // the slot's box is 4 high
        Assert.Equal("Mesh", mesh.ScriptName);
        // md3 (x, y, z) is the game's (y, x, z), times mdlscale 2 / 16; turned yaw + 180 = 270 degrees; on the floor (2) + zoff 1
        var space = new CubeSpace(CubeGame.AssaultCube, 64, 0.375f, 4);
        SamePoints([space.Point(17, 12, 3), space.Point(19, 12, 3), space.Point(17, 8, 3)], World(p, mesh));
        AtMiddle(p, mesh);
        Assert.DoesNotContain(p.Issues, i => i.Message.Contains("inside solid geometry", StringComparison.Ordinal));
    }

    [Fact]
    public void A_Cube_1_model_is_snapped_and_turned_half_round()
    {
        using var install = new Install()
            .Add("data/default_map_settings.cfg", "mapmodel 2 0 1 4 \"box\"")
            .Add("packages/models/box/tris.md2", Md2(Vector3.One, Vector3.Zero, [[(0, 0, 0), (17, 0, 0), (0, 33, 0)]], [new GlCommand(false, [(0f, 0f, 0), (1f, 0f, 1), (0f, 1f, 2)])]));
        var w = CgzConvertTests.Grid((x, y) => x >= 10 && x < 20 && y >= 10 && y < 15 ? CgzConvertTests.Sq.Space(2, 10) : CgzConvertTests.Sq.Solid(9), version: 5, magic: "CUBE");
        w.Entity(12, 12, 4, 14, 3, 0); // map model (Cube 1 id 14), yaw 3 (drawn at 0), slot 0
        var p = CubeLevelConversion.PrepareCgz(w.Build(), "test.cgz", new LvlConvertOptions(), [install.Root]);
        var mesh = Assert.Single(p.Level!.Objects.AlpineMeshes);
        Assert.Equal(0, mesh.Collision); // a slot of height 0 has no collision box
        Assert.Equal("Mesh", mesh.ScriptName);
        // snapped to 4 model units: (16, 0, 0) and (0, 32, 0); y flipped, 16 units to a cube, turned 180 degrees
        var space = new CubeSpace(CubeGame.Cube1, 64, 0.4375f, 4);
        SamePoints([space.Point(12, 12, 3), space.Point(11, 12, 3), space.Point(12, 14, 3)], World(p, mesh));
        // the skin is missing from the install: reported, the mesh still names it
        Assert.Contains(p.Issues, i => i.Message.Contains("skin image is missing", StringComparison.Ordinal));
    }

    [Fact]
    public void Faces_the_game_draws_from_outside_face_outward_in_the_mesh()
    {
        // a tetrahedron wound as the games' models are: outward once the game's mirror (md3 y flipped) is applied
        // (checked on every sample model: the game's faces enclose a positive volume in world axes)
        var corners = new Vector3[] { Vector3.Zero, new(8, 0, 0), new(0, 8, 0), new(0, 0, 8) };
        using var install = new Install()
            .Add("data/default_map_settings.cfg", "mmodel \"tetra\"")
            .Add("packages/models/tetra/tris.md3", Md3(new Md3Surface("t", [corners], [Vector2.Zero, Vector2.UnitX, Vector2.UnitY, Vector2.One], [0, 1, 2, 0, 3, 1, 0, 2, 3, 1, 3, 2])));
        var p = CubeLevelConversion.PrepareOgz(OneRoom().Entity(4, 4, 4, 2, 30, 0).Bytes(), "test.ogz", new LvlConvertOptions(), [install.Root]);
        var mesh = Assert.Single(p.Level!.Objects.AlpineMeshes);
        var file = V3dBuilder.Decompose(V3dReader.Read(Assert.Single(p.SideFiles, s => s.FileName == mesh.MeshFile).Bytes, mesh.MeshFile));
        double volume = 0;
        foreach (var g in file.Submeshes.SelectMany(s => s.Lods[0].Groups))
            foreach (var t in g.Triangles)
            {
                Vector3 W(int i) => mesh.Orientation.Transform(g.Vertices[i].Position, mesh.Position);
                volume += Vector3.Dot(W(t.A), Vector3.Cross(W(t.B), W(t.C))) / 6;
            }
        // RF triangles face where their corners turn anticlockwise in RF's numbers, as the brushes' faces do
        Assert.True(volume > 0, $"volume {volume}");
        Assert.Equal(Math.Pow(8 * 0.125 / 4, 3) / 6, volume, 6);
    }

    [Fact]
    public void Placements_without_an_install_are_reported()
    {
        var w = OneRoom().Entity(4, 4, 4, 2, 0, 0);
        var p = CubeLevelConversion.PrepareOgz(w.Bytes(), "test.ogz", new LvlConvertOptions(), []);
        Assert.NotNull(p.Level);
        Assert.Empty(p.Level!.Objects.AlpineMeshes);
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeObjects && i.Message.Contains("not converted because no game install was found", StringComparison.Ordinal));
    }

    // ---------------------------------------------------------------- name prefix

    private const string LongStem = "a_very_long_texture_name_from_another_game01";

    /// <summary>A Sauerbraten install with three wall textures (slots 1 to 3, one with a long name) and a skinned map model.</summary>
    private static Install PrefixInstall() => new Install()
        .Add("data/default_map_settings.cfg", $"texture 0 sky.tga\ntexture 0 a/stone01b.tga\ntexture 0 a/{LongStem}.tga\ntexture 0 a/Wall.tga\ntexture 0 b/wall.tga\nmmodel \"box\"")
        .Add("packages/a/stone01b.tga", Image())
        .Add($"packages/a/{LongStem}.tga", Image())
        .Add("packages/a/Wall.tga", Image())
        .Add("packages/b/wall.tga", Image())
        .Add("packages/models/box/tris.md2", Triangle())
        .Add("packages/models/box/md2.cfg", "md2skin * skin.tga")
        .Add("packages/models/box/skin.tga", Image());

    /// <summary>One room whose +x, +y and +z walls show the given slots, with map model 0 in it.</summary>
    private static OgzTestWriter PrefixMap(ushort x = 1, ushort y = 2, ushort z = 3)
    {
        var w = new OgzTestWriter { WorldSize = 16 };
        w.Leaf(OgzTestWriter.Empty);
        for (int i = 1; i < 8; i++)
        {
            ushort t = i switch { 1 => x, 2 => y, 4 => z, _ => 1 };
            w.Leaf(OgzTestWriter.Solid, null, [t, t, t, t, t, t]);
        }
        return w.Entity(4, 4, 4, 2, 0, 0);
    }

    private static CubePrepared PreparePrefixed(Install install, string prefix, OgzTestWriter? map = null) =>
        CubeLevelConversion.PrepareOgz((map ?? PrefixMap()).Bytes(), "room.ogz", new LvlConvertOptions { Cube = new CubeConvertOptions { NamePrefix = prefix } }, [install.Root]);

    /// <summary>The texture names a mesh names (its materials and its LODs' texture lists).</summary>
    private static IEnumerable<string> MeshTextures(byte[] bytes, string name)
    {
        var file = V3dReader.Read(bytes, name);
        return file.Submeshes.SelectMany(s => s.Materials.Select(m => m.DiffuseMap.Text).Concat(s.Lods.SelectMany(l => l.Textures.Select(t => t.FileName))));
    }

    /// <summary>
    /// Checks every name a prepared conversion makes: each side file and each texture or mesh a brush, object or mesh
    /// names fits the limit and starts with <paramref name="prefix"/>, except the stock invisible texture; a referenced
    /// mesh is always among the side files, and a referenced texture is too when <paramref name="copied"/>.
    /// </summary>
    internal static void CheckNames(CubePrepared p, string prefix, bool copied)
    {
        Assert.NotNull(p.Level);
        var sides = p.SideFiles.Select(s => s.FileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Equal(p.SideFiles.Length, sides.Count);
        Assert.All(sides, n => Assert.True(n.Length <= CubeTextureSet.MaxNameLength && n.StartsWith(prefix, StringComparison.Ordinal), n));
        var textures = p.Level!.Brushes.SelectMany(b => b.Geometry.Textures)
            .Concat(p.SideFiles.Where(s => s.FileName.EndsWith(".v3m", StringComparison.OrdinalIgnoreCase)).SelectMany(s => MeshTextures(s.Bytes, s.FileName)))
            .Distinct(StringComparer.OrdinalIgnoreCase).Where(n => n != CubeTextureSet.InvisibleTexture).ToList();
        Assert.All(textures, n => Assert.True(n.Length <= CubeTextureSet.MaxNameLength && n.StartsWith(prefix, StringComparison.Ordinal), n));
        if (copied) Assert.All(textures, n => Assert.Contains(n, sides));
        Assert.All(p.Level.Objects.AlpineMeshes, m => Assert.Contains(m.MeshFile, sides));
    }

    [Fact]
    public void A_name_prefix_goes_before_every_texture_skin_and_mesh_and_every_reference_to_them()
    {
        using var install = PrefixInstall();
        var p = PreparePrefixed(install, "anot_");
        CheckNames(p, "anot_", copied: true);
        string cut = "anot_" + LongStem[..22] + ".tga";
        Assert.Equal(CubeTextureSet.MaxNameLength, cut.Length);
        Assert.Equal(new[] { cut, "anot_box.v3m", "anot_box_skin.tga", "anot_stone01b.tga", "anot_Wall.tga" }.Order(StringComparer.Ordinal), p.SideFiles.Select(s => s.FileName).Order(StringComparer.Ordinal));
        // the stock invisible texture (the world's edge) keeps its name
        Assert.Contains(p.Level!.Brushes.SelectMany(b => b.Geometry.Textures), n => n == CubeTextureSet.InvisibleTexture);
        var mesh = Assert.Single(p.Level.Objects.AlpineMeshes);
        Assert.Equal("anot_box.v3m", mesh.MeshFile);
        Assert.Equal(new[] { "anot_box_skin.tga" }, MeshTextures(p.SideFiles.Single(s => s.FileName == mesh.MeshFile).Bytes, mesh.MeshFile).Distinct());
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeTextures && i.Severity == LvlIssueSeverity.Info && i.Message.StartsWith("Name prefix anot_: 5 files written", StringComparison.Ordinal));
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeTextures && i.Message.Contains($"{LongStem}.tga → {cut}", StringComparison.Ordinal));

        // written into a folder, the group file names only files written beside it (and the stock texture)
        string folder = Path.Combine(install.Root, "out");
        var written = CubeLevelConversion.ToRfg(p, "room.ogz", new LvlConvertOptions()).WriteTo(Path.Combine(folder, "room.rfg"));
        var group = RfgReader.Read(File.ReadAllBytes(written[0]), "room.rfg");
        foreach (string name in group.AllBrushes.SelectMany(b => b.Geometry.Textures).Where(n => n != CubeTextureSet.InvisibleTexture)
            .Concat(group.Groups.SelectMany(g => g.Objects.AlpineMeshes).Select(m => m.MeshFile)))
            Assert.True(File.Exists(Path.Combine(folder, name)), name);
    }

    [Fact]
    public void Without_a_prefix_names_are_as_before_and_a_long_one_is_cut_to_31_characters()
    {
        using var install = PrefixInstall();
        var p = PreparePrefixed(install, "");
        CheckNames(p, "", copied: true);
        Assert.Equal(new[] { LongStem[..27] + ".tga", "Wall.tga", "box.v3m", "box_skin.tga", "stone01b.tga" }.Order(StringComparer.Ordinal), p.SideFiles.Select(s => s.FileName).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(p.Issues, i => i.Message.StartsWith("Name prefix", StringComparison.Ordinal));
        Assert.Contains(p.Issues, i => i.Code == LvlConvertCodes.CubeTextures && i.Message.Contains($"{LongStem}.tga → {LongStem[..27]}.tga", StringComparison.Ordinal));
    }

    [Fact]
    public void Names_that_meet_after_cutting_or_differ_only_in_case_stay_distinct_and_the_same_run_to_run()
    {
        static List<string> Names()
        {
            var set = new CubeTextureSet(_ => throw new InvalidOperationException(), null, false, "anot_");
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { CubeTextureSet.InvisibleTexture };
            string x = new('x', 30);
            return [set.SideName(x + "one", ".tga", taken, "one"), set.SideName(x + "two", ".tga", taken, "two"), set.SideName("Wall", ".tga", taken, "Wall"), set.SideName("wall", ".tga", taken, "wall")];
        }
        var names = Names();
        Assert.Equal(new[] { "anot_" + new string('x', 22) + ".tga", "anot_" + new string('x', 20) + "_2.tga", "anot_Wall.tga", "anot_wall_2.tga" }, names);
        Assert.All(names.Take(2), n => Assert.Equal(CubeTextureSet.MaxNameLength, n.Length));
        Assert.Equal(names, Names());

        // in a conversion: a/Wall.tga and b/wall.tga on two walls
        using var install = PrefixInstall();
        var first = PreparePrefixed(install, "anot_", PrefixMap(1, 3, 4));
        CheckNames(first, "anot_", copied: true);
        var walls = first.SideFiles.Select(s => s.FileName).Where(n => n.Contains("wall", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(new[] { "anot_Wall.tga", "anot_wall_2.tga" }, walls);
        Assert.Equal(first.SideFiles.Select(s => s.FileName), PreparePrefixed(install, "anot_", PrefixMap(1, 3, 4)).SideFiles.Select(s => s.FileName));
    }

    [Fact]
    public void A_prefixed_side_file_beside_another_file_of_its_name_takes_a_free_name_within_31_characters()
    {
        using var install = PrefixInstall();
        string folder = Path.Combine(install.Root, "out");
        Directory.CreateDirectory(folder);
        string cut = "anot_" + LongStem[..22] + ".tga";
        File.WriteAllBytes(Path.Combine(folder, cut), [1, 2, 3]);
        var conversion = CubeLevelConversion.ConvertOgz(PrefixMap().Bytes(), "room.ogz", new LvlConvertOptions { Cube = new CubeConvertOptions { NamePrefix = "anot_" } }, [install.Root]);
        var written = conversion.WriteTo(Path.Combine(folder, "room.rfg"));
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(Path.Combine(folder, cut)));
        // every asset beside the group file (the level information is no asset: it keeps the group file's name)
        Assert.Equal("room_info.txt", Path.GetFileName(written[^1]));
        Assert.All(written.Skip(1).SkipLast(1).Select(Path.GetFileName), n => Assert.True(n!.Length <= CubeTextureSet.MaxNameLength && n.StartsWith("anot_", StringComparison.Ordinal), n));
        var group = RfgReader.Read(File.ReadAllBytes(written[0]), "room.rfg");
        var textures = group.AllBrushes.SelectMany(b => b.Geometry.Textures).Where(n => n != CubeTextureSet.InvisibleTexture).Distinct().ToList();
        Assert.DoesNotContain(cut, textures);
        Assert.All(textures, n => Assert.True(File.Exists(Path.Combine(folder, n)) && n.Length <= CubeTextureSet.MaxNameLength, n));
    }

    [Fact]
    public void An_invalid_name_prefix_is_refused()
    {
        Assert.True(CubeConvertOptions.IsValidNamePrefix(""));
        Assert.True(CubeConvertOptions.IsValidNamePrefix("ab-C_9"));
        Assert.True(CubeConvertOptions.IsValidNamePrefix("abcdefg_"));
        Assert.False(CubeConvertOptions.IsValidNamePrefix("abcdefgh_"));
        Assert.False(CubeConvertOptions.IsValidNamePrefix("a b"));
        Assert.False(CubeConvertOptions.IsValidNamePrefix("a.b"));
        Assert.False(CubeConvertOptions.IsValidNamePrefix("é_"));
        Assert.False(CubeConvertOptions.IsValidNamePrefix(null));
        Assert.Equal("anot_", CubeConvertOptions.DefaultNamePrefix("another_way.ogz"));
        Assert.Equal("acdo_", CubeConvertOptions.DefaultNamePrefix("ac_douze.cgz"));
        Assert.Equal("dm1_", CubeConvertOptions.DefaultNamePrefix("DM1.ogz"));
        Assert.Equal("", CubeConvertOptions.DefaultNamePrefix("__.ogz"));

        var bad = new LvlConvertOptions { Cube = new CubeConvertOptions { NamePrefix = "a/b" } };
        var ogz = CubeLevelConversion.PrepareOgz(OneRoom().Bytes(), "room.ogz", bad, []);
        Assert.Null(ogz.Level);
        Assert.Contains(ogz.Issues, i => i.Severity == LvlIssueSeverity.Error && i.Message.Contains(CubeConvertOptions.NamePrefixRule, StringComparison.Ordinal));
        var cgz = CubeLevelConversion.PrepareCgz(CgzConvertTests.Grid((x, y) => x >= 10 && x < 20 && y >= 10 && y < 15 ? CgzConvertTests.Sq.Space(2, 10) : CgzConvertTests.Sq.Solid(9)).Build(), "room.cgz", bad, []);
        Assert.Null(cgz.Level);
        Assert.Contains(cgz.Issues, i => i.Severity == LvlIssueSeverity.Error && i.Message.Contains("name prefix", StringComparison.Ordinal));
        Assert.False(CubeLevelConversion.ConvertOgz(OneRoom().Bytes(), "room.ogz", bad, []).HasOutput);
    }

    // ---------------------------------------------------------------- teleporters

    /// <summary>
    /// A Sauerbraten room with teleports (type 19: tag, model) and destinations (type 20: yaw, tag, keep speed): two
    /// teleports of tag 5 (one with the game's model, one with none), a teleport of tag 9 with no destination, tag 5's
    /// destination and a second one after it, and a destination of tag 7 that no teleport uses.
    /// </summary>
    private static OgzTestWriter TeleporterRoom() => OneRoom()
        .Entity(2, 2, 1, 19, 5, 0)
        .Entity(6, 2, 1, 19, 5, -1)
        .Entity(2, 6, 1, 19, 9, 0)
        .Entity(4, 6, 1, 20, 90, 5)
        .Entity(5, 5, 1, 20, 0, 5)
        .Entity(6, 6, 1, 20, 0, 7);

    private static Install TeleporterInstall() => new Install()
        .Add("data/default_map_settings.cfg", "mmodel \"box\"")
        .Add("packages/models/teleporter/tris.md2", Triangle())
        .Add("packages/models/teleporter/skin.tga", Image());

    [Fact]
    public void Sauerbraten_teleports_become_triggers_linked_to_their_destinations_event()
    {
        using var install = TeleporterInstall();
        var p = CubeLevelConversion.PrepareOgz(TeleporterRoom().Bytes(), "tele.ogz", new LvlConvertOptions(), [install.Root]);
        var o = p.Level!.Objects;
        var space = p.Space!;
        var up = new Vector3(0, CubeLevelConversion.PlayerOriginAboveFeet, 0);

        // one event, at the first destination of tag 5, 1 m above the player's feet, facing yaw 90 (the game's -x, RF -Z)
        var ev = Assert.Single(o.Events);
        Assert.Equal(CubeLevelConversion.TeleportEventClass, ev.ClassName);
        Assert.Equal("AF_Teleport_Player 5", ev.ScriptName);
        Assert.True(Vector3.Distance(space.Point(4, 6, 1) + up, ev.Position) < 1e-5f, $"{ev.Position}");
        Assert.True(ev.Orientation is { } m && Vector3.Distance(m.Forward, -Vector3.UnitZ) < 1e-5f && Vector3.Distance(m.Up, Vector3.UnitY) < 1e-5f, $"{ev.Orientation}");
        Assert.True(ev.Bool1); // the player stops, as the game stops it
        Assert.Empty(ev.Links);

        // both teleports of tag 5 share it: spheres of the game's 16 units, 1 m above the teleport, any player, repeatable
        Assert.Equal(2, o.Triggers.Length);
        Assert.All(o.Triggers, t =>
        {
            Assert.Equal("Teleporter 5", t.ScriptName);
            Assert.Equal(0, t.Shape);
            Assert.Equal(2f, t.Radius, 5);
            Assert.Equal(CubeLevelConversion.TeleportTriggerReset, t.ResetsAfter);
            Assert.Equal(-1, t.ResetsTimes);
            Assert.Equal(0, t.ActivatedBy);
            Assert.False(t.IsAuto);
            Assert.Equal([ev.Uid], t.Links.ToArray());
        });
        Assert.True(Vector3.Distance(space.Point(2, 2, 1) + up, o.Triggers[0].Position) < 1e-5f, $"{o.Triggers[0].Position}");
        Assert.True(Vector3.Distance(space.Point(6, 2, 1) + up, o.Triggers[1].Position) < 1e-5f, $"{o.Triggers[1].Position}");
        Assert.Equal(o.All().Count(), o.All().Select(x => x.Uid).Distinct().Count());

        // the unpaired ones are reported, not placed
        var notes = p.Issues.Where(i => i.Code == LvlConvertCodes.CubeObjects).Select(i => i.Message).ToList();
        Assert.Contains(notes, n => n.StartsWith("1 teleport has no destination of its tag (tag 9)", StringComparison.Ordinal));
        Assert.Contains(notes, n => n.StartsWith("1 teleport destination has a tag no teleport uses (tag 7)", StringComparison.Ordinal));
        Assert.Contains(notes, n => n.StartsWith("1 tag has more than one destination (tag 5: 2)", StringComparison.Ordinal));
        Assert.Contains(notes, n => n.StartsWith("Not converted: ", StringComparison.Ordinal) && n.Contains("2 teledest", StringComparison.Ordinal) && n.Contains("1 teleport (no teleport destination has its tag)", StringComparison.Ordinal));
        Assert.Contains(notes, n => n.Contains("AF_Teleport_Player needs Alpine Faction 1.0.0", StringComparison.Ordinal));
        Assert.Contains(notes, n => n.StartsWith("1 teleport has no model in the game", StringComparison.Ordinal));
        Assert.Contains("Not carried: the sound a teleport plays, and a map script that decides whether a teleport works (can_teleport).", notes);
        Assert.Contains("2 triggers and 1 event (teleporters)", p.Info, StringComparison.Ordinal);

        // a destination that keeps the speed (attribute 3 above 0) leaves the velocity on
        var keep = CubeLevelConversion.PrepareOgz(OneRoom().Entity(2, 2, 1, 19, 1, -1).Entity(4, 6, 1, 20, 0, 1, 1).Bytes(), "keep.ogz", new LvlConvertOptions(), []);
        Assert.False(Assert.Single(keep.Level!.Objects.Events).Bool1);
    }

    [Fact]
    public void A_teleporter_model_spins_as_a_looping_effect_on_the_axis_through_the_teleport()
    {
        using var install = TeleporterInstall();
        var p = CubeLevelConversion.PrepareOgz(TeleporterRoom().Bytes(), "tele.ogz", new LvlConvertOptions(), [install.Root]);
        var space = p.Space!;
        // only the teleport with the game's model (attribute 0) shows one; the paired teleport with -1 and the unpaired one do not
        var mesh = Assert.Single(p.Level!.Objects.AlpineMeshes);
        Assert.Equal("teleporter.vfx", mesh.MeshFile);
        Assert.Equal(RfMatrix.Identity, mesh.Orientation);
        Assert.Equal(0, mesh.Collision);
        Assert.Equal("Mesh", mesh.ScriptName);
        Assert.True(Assert.Single(p.MapModels).Spins);
        Assert.Contains(p.Issues, i => i.Message.StartsWith("Teleporter models: 1 teleport shows its model", StringComparison.Ordinal));

        // the effect reads back lint-clean: one turn in 54 frames, a key every quarter turn, the last a whole turn on
        var side = Assert.Single(p.SideFiles, s => s.FileName == "teleporter.vfx");
        var vfx = Vfx.Formats.VfxReader.Read(side.Bytes, side.FileName);
        Assert.DoesNotContain(Vfx.Linting.VfxLinter.Lint(vfx), d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(54, vfx.EndFrame);
        var effect = Assert.Single(vfx.Sections.OfType<Vfx.Formats.VfxMesh>());
        Assert.Equal(55, effect.Frames.Length);
        Assert.Equal(3.6f, effect.EndTime!.Value, 5);
        var keys = effect.Keys!.Rotation;
        Assert.Equal([0, 4320, 8640, 12960, 17280], keys.Select(k => k.Time).ToArray());
        Assert.All(keys, k => Assert.Equal((0f, 0f), (k.EaseIn, k.EaseOut)));
        Assert.Equal(Quaternion.Identity, keys[0].Value);
        // the same pose as the first (no duplicated frame: the effect wraps at its end frame), a whole turn on
        Assert.True(MathF.Abs(Quaternion.Dot(keys[0].Value, keys[^1].Value)) > 0.99999f);
        double turned = 0;
        for (int k = 1; k < keys.Length; k++) turned += 2 * Math.Acos(Math.Min(1, Math.Abs(Quaternion.Dot(keys[k - 1].Value, keys[k].Value)))) * 180 / Math.PI;
        Assert.Equal(360, turned, 3);
        Assert.All(keys, k => Assert.True(MathF.Abs(k.Value.X) < 1e-6f && MathF.Abs(k.Value.Z) < 1e-6f, $"{k.Value}")); // about RF's up axis

        // a quarter turn in (0.9 s) the mesh has turned as the game turns the model: its yaw 90 about the game's up axis
        var quarter = Vfx.Editing.VfxEdit.SampleKeys(effect.Keys!, 4320);
        var game = space.Orientation(CubeRotation.Rz(90).Apply);
        Assert.True(Vector3.Distance(game.Right, Vector3.Transform(Vector3.UnitX, quarter.Rotation)) < 1e-4f, $"{game.Right} {quarter.Rotation}");
        Assert.True(Vector3.Distance(game.Forward, Vector3.Transform(Vector3.UnitZ, quarter.Rotation)) < 1e-4f);

        // at rest the vertices are where the game draws the model at yaw 0: the md2's (0,0,0), (16,0,0), (0,32,0), y
        // flipped, a quarter of mdlscale 100, 1 unit above the teleport at (2, 2, 1); the origin on the axis through it
        var positions = effect.DecodePositions(0)!;
        SamePoints([space.Point(2, 2, 2), space.Point(6, 2, 2), space.Point(2, -6, 2)], positions.Select(v => mesh.Position + v));
        var axis = space.Point(2, 2, 1);
        Assert.Equal((axis.X, axis.Z), (mesh.Position.X, mesh.Position.Z));

        // the model filter leaves the model out, the teleporters stay
        var noModels = CubeLevelConversion.PrepareOgz(TeleporterRoom().Bytes(), "tele.ogz",
            new LvlConvertOptions { Cube = new CubeConvertOptions { Objects = LvlObjectKinds.All & ~LvlObjectKinds.AlpineMeshes } }, [install.Root]);
        Assert.Empty(noModels.Level!.Objects.AlpineMeshes);
        Assert.Equal(2, noModels.Level.Objects.Triggers.Length);
        Assert.DoesNotContain(noModels.SideFiles, s => s.FileName.EndsWith(".vfx", StringComparison.Ordinal));
        // the teleporter filter leaves everything of theirs out
        var none = CubeLevelConversion.PrepareOgz(TeleporterRoom().Bytes(), "tele.ogz",
            new LvlConvertOptions { Cube = new CubeConvertOptions { Objects = LvlObjectKinds.All & ~LvlObjectKinds.Triggers } }, [install.Root]);
        Assert.Empty(none.Level!.Objects.Triggers);
        Assert.Empty(none.Level.Objects.Events);
        Assert.Empty(none.Level.Objects.AlpineMeshes);
        Assert.Contains(none.Issues, i => i.Message.StartsWith("6 entities left out by the object filter", StringComparison.Ordinal));
    }

    [Fact]
    public void A_teleporter_whose_model_is_missing_keeps_its_trigger_and_event_and_the_group_file_carries_them()
    {
        // no install: the model is reported, the trigger and event placed
        var p = CubeLevelConversion.PrepareOgz(TeleporterRoom().Bytes(), "tele.ogz", new LvlConvertOptions(), []);
        Assert.Empty(p.Level!.Objects.AlpineMeshes);
        Assert.Equal(2, p.Level.Objects.Triggers.Length);
        Assert.Contains(p.Issues, i => i.Severity == LvlIssueSeverity.Warning
            && i.Message.StartsWith("1 teleporter model is not placed (the teleport's trigger and event are) because no game install was found", StringComparison.Ordinal));

        // the written group file reads back with the link and the event's orientation
        using var install = TeleporterInstall();
        var c = CubeLevelConversion.ConvertOgz(TeleporterRoom().Bytes(), "tele.ogz", null, [install.Root]);
        Assert.True(c.HasOutput, c.Report.ToText());
        var read = RfgReader.Read(RfgWriter.Write((RfGroupFile)c.Output!, new RfgWriteOptions { Version = RfgReader.AlpineVersion }).Bytes, "tele.rfg");
        Assert.Empty(read.Problems);
        var objects = read.Groups.Select(g => g.Objects).ToList();
        var ev = Assert.Single(objects.SelectMany(o => o.Events));
        var triggers = objects.SelectMany(o => o.Triggers).ToList();
        Assert.Equal(2, triggers.Count);
        Assert.All(triggers, t => Assert.Equal([ev.Uid], t.Links.ToArray()));
        Assert.Equal("AF_Teleport_Player", ev.ClassName);
        Assert.True(ev.Orientation is { } m && Vector3.Distance(m.Forward, -Vector3.UnitZ) < 1e-5f, $"{ev.Orientation}");
        Assert.Equal("teleporter.vfx", Assert.Single(objects.SelectMany(o => o.AlpineMeshes)).MeshFile);
        Assert.Contains("teleporter.vfx", c.PlannedFiles(Path.Combine(install.Root, "out", "tele.rfg")).Select(Path.GetFileName));
    }

    [Fact]
    public void A_Tesseract_teleport_shows_its_own_model_or_a_map_model_spinning()
    {
        using var install = new Install()
            .Add("config/default_map_settings.cfg", "mapmodel \"box\"\nmapmodel \"ring\"")
            .Add("media/model/game/teleport/obj.cfg", "objload model.obj\nobjskin * diffuse.tga")
            .Add("media/model/game/teleport/diffuse.tga", Image())
            .Add("media/model/game/teleport/model.obj", "v 0 0 0\nv 0 0 8\nv -8 0 0\nf 1 2 3\n")
            .Add("media/model/mapmodel/ring/obj.cfg", "objload ring.obj")
            .Add("media/model/mapmodel/ring/ring.obj", "v 0 0 0\nv 0 4 8\nv -8 0 0\nf 1 2 3\n");
        // Tesseract: teleport type 9 (tag, model), destination 10 (yaw, tag); model 0 the game's own, 1 the map model "ring"
        var w = OneRoom("TMAP", 1, "Tesseract").Entity(2, 2, 1, 9, 3, 0).Entity(6, 2, 1, 9, 3, 1).Entity(4, 6, 1, 10, 180, 3);
        var p = CubeLevelConversion.PrepareOgz(w.Bytes(), "tele.ogz", new LvlConvertOptions(), [install.Root]);
        var o = p.Level!.Objects;
        Assert.Equal(2, o.Triggers.Length);
        Assert.Equal(1.5f, o.Triggers[0].Radius, 5); // 16 units at 0.09375 m
        Assert.Equal(["game_teleport.vfx", "ring.vfx"], o.AlpineMeshes.Select(m => m.MeshFile).Order(StringComparer.Ordinal).ToArray());
        Assert.All(o.AlpineMeshes, m => Assert.Equal(RfMatrix.Identity, m.Orientation));
        // yaw 180 faces the game's -y: RF -X
        Assert.True(Assert.Single(o.Events).Orientation is { } m && Vector3.Distance(m.Forward, -Vector3.UnitX) < 1e-5f);
    }

    [Fact]
    public void Cube_1_teleports_stand_on_their_floor_and_send_the_player_to_the_floor_of_the_destination()
    {
        // Cube 1 ids: 12 teleport (tag), 13 destination (yaw, tag); a room with its floor at 2
        var w = CgzConvertTests.Grid((x, y) => x >= 10 && x < 20 && y >= 10 && y < 15 ? CgzConvertTests.Sq.Space(2, 10) : CgzConvertTests.Sq.Solid(9), version: 5, magic: "CUBE");
        w.Entity(12, 12, 6, 12, 3).Entity(18, 12, 9, 13, 90, 3);
        using var install = new Install().Add("packages/models/teleporter/tris.md2", Triangle());
        var p = CubeLevelConversion.PrepareCgz(w.Build(), "tele.cgz", new LvlConvertOptions(), [install.Root]);
        var o = p.Level!.Objects;
        var space = p.Space!;
        var up = new Vector3(0, CubeLevelConversion.PlayerOriginAboveFeet, 0);
        var trigger = Assert.Single(o.Triggers);
        var ev = Assert.Single(o.Events);
        // the game touches from the feet within 4 cubes of the floor point; the player arrives standing on the floor
        Assert.True(Vector3.Distance(space.Point(12, 12, 2) + up, trigger.Position) < 1e-5f, $"{trigger.Position}");
        Assert.Equal(1.75f, trigger.Radius, 5);
        Assert.True(Vector3.Distance(space.Point(18, 12, 2) + up, ev.Position) < 1e-5f, $"{ev.Position}");
        // Cube 1 yaw 90 faces (sin, -cos) = the game's +x: RF -X
        Assert.True(ev.Orientation is { } m && Vector3.Distance(m.Forward, -Vector3.UnitX) < 1e-5f, $"{ev.Orientation}");
        Assert.True(ev.Bool1);
        Assert.Equal([ev.Uid], trigger.Links.ToArray());
        Assert.Contains(p.Issues, i => i.Message == "Not carried: the sound a teleport plays.");
        // the model at floor + 1, spinning; the md2's (0,0,0), (16,0,0), (0,32,0) turned 180 degrees, 16 units to a cube
        var mesh = Assert.Single(o.AlpineMeshes);
        Assert.Equal("teleporter.vfx", mesh.MeshFile);
        var vfx = Vfx.Formats.VfxReader.Read(Assert.Single(p.SideFiles, s => s.FileName == mesh.MeshFile).Bytes, mesh.MeshFile);
        var positions = Assert.Single(vfx.Sections.OfType<Vfx.Formats.VfxMesh>()).DecodePositions(0)!;
        SamePoints([space.Point(12, 12, 3), space.Point(11, 12, 3), space.Point(12, 14, 3)], positions.Select(v => mesh.Position + v));
    }
}
