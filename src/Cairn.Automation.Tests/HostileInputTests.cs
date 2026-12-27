using System.Text;
using Cairn.Lvl.Tests;
using Cairn.Rfa.Formats.V3d;
using Cairn.Vfx.Formats;

namespace Cairn.Automation.Tests;

/// <summary>Small files made to keep the program busy for ever or fill the memory: each run ends soon, done or plainly refused.</summary>
public sealed class HostileInputTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    /// <summary>Runs the program and fails when it has not ended in time; the thread left behind does not keep the test process alive.</summary>
    private CliRun Within(int seconds, params string[] args)
    {
        CliRun? run = null;
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { run = _bench.Run(args); }
            catch (Exception ex) { failure = ex; }
        }) { IsBackground = true };
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(seconds)), $"'{args[0]}' was still running after {seconds} seconds.");
        Assert.Null(failure);
        return run!;
    }

    // Expected: a map with configs under CubeScript's own caps (4 MB a file) converts in seconds, since those caps are
    // there so that hostile configs "stay bounded". That includes a name with very many <...> parts to remove.
    [Theory]
    [InlineData("texture 0 a.jpg\ntexture 0 a.jpg\ntexture 0 ")]
    [InlineData("mapmodel 0 0 0 0 ")]
    public void A_long_name_of_commands_in_a_map_config_ends(string command)
    {
        var name = new StringBuilder(command);
        for (int i = 0; i < 1_000_000; i++) name.Append("<a>");
        _bench.Write("cube/config/default_map_settings.cfg", Encoding.ASCII.GetBytes(name.Append("b.jpg\n").ToString()));
        string map = _bench.Write("in/yard.cgz", new CgzTestWriter().FillSolid().Build());
        var run = Within(30, "inspect", map, "--install", _bench.File("cube"), "--json");
        Assert.Equal(ExitCodes.Success, run.ExitCode);
    }

    // Expected: text of a megabyte, far under what is read (32 MB of a table, 16 MB of an .atx), is checked and changed in seconds.
    [Theory]
    [InlineData("weapons.tbl", "$Name: \"a\"\r\n")]
    [InlineData("weapons.tbl", "(")]
    [InlineData("weapons.tbl", "\"")]
    [InlineData("weapons.tbl", "/*")]
    [InlineData("weapons.tbl", "$x\r\n")]
    [InlineData("strings.tbl", "XSTR(0, \"a\")\r\n")]
    [InlineData("a.atx", "[[frame]]\nfile = \"a.tga\"\n")] // each frame looks its missing image up again, 3 ms each
    [InlineData("a.atx", "a.")]
    public void Repeated_text_of_a_megabyte_is_checked_soon(string name, string part)
    {
        string path = _bench.Write(name, Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat(part, (1 << 20) / part.Length))));
        AssertPlainlyRefusedOrDone(Within(40, "check", path));
    }

    // Expected: the time to report the changes grows with the text, not with its square.
    [Fact]
    public void A_long_new_text_is_written_soon()
    {
        string path = _bench.Write("strings.tbl", "\r\n"u8.ToArray());
        string text = _bench.Write("new.txt", Encoding.ASCII.GetBytes(string.Concat(Enumerable.Range(0, 200_000).Select(i => $"// {i}\r\n"))));
        AssertPlainlyRefusedOrDone(Within(60, "write", path, "--text-file", text, "--force", "--allow-errors", "--dry-run"));
    }

    // Expected: a polygon is triangulated or refused in seconds. A thousand times smaller than what the reader takes.
    [Theory]
    [InlineData("v3m")]
    [InlineData("rfg")]
    [InlineData("gltf")]
    public void A_polygon_with_very_many_corners_ends(string target)
    {
        const int Corners = 20_000;
        var obj = new StringBuilder("o ring\nvt 0 0\n");
        // a comb, which has no convex shortcut
        for (int i = 0; i < Corners; i++) obj.Append(System.Globalization.CultureInfo.InvariantCulture, $"v {i / 100.0:0.###} {(i == 0 || i == Corners - 1 ? -50 : i % 2 == 0 ? 0 : 10)} 0\n");
        obj.Append('f');
        for (int i = 1; i <= Corners; i++) obj.Append(' ').Append(i).Append("/1");
        string path = _bench.Write("a.obj", Encoding.ASCII.GetBytes(obj.Append('\n').ToString()));
        AssertPlainlyRefusedOrDone(Within(30, "convert", path, "--to", target, "--out", _bench.File("out") + "/"));
    }

    // Expected: memory in proportion to the file, or a refusal. Accessors without a buffer view hold zeros and no data, so
    // each costs a few bytes in the file; they are limited together, not only one by one.
    [Theory]
    [InlineData("v3m")]
    [InlineData("rfg")]
    public void Many_accessors_without_data_do_not_fill_the_memory(string target)
    {
        const int Primitives = 8, Vertices = 2_000_000;
        string accessors = string.Join(',', Enumerable.Repeat($$"""{"componentType":5126,"count":{{Vertices}},"type":"VEC3"}""", Primitives));
        string primitives = string.Join(',', Enumerable.Range(0, Primitives).Select(i => $$$"""{"attributes":{"POSITION":{{{i + 1}}}},"indices":0}"""));
        string gltf = $$"""
            {"asset":{"version":"2.0"},"scene":0,"scenes":[{"nodes":[0]}],"nodes":[{"mesh":0}],"meshes":[{"primitives":[{{primitives}}]}],
            "buffers":[{"byteLength":6,"uri":"data:application/octet-stream;base64,AAABAAIA"}],"bufferViews":[{"buffer":0,"byteLength":6}],
            "accessors":[{"bufferView":0,"componentType":5123,"count":3,"type":"SCALAR"},{{accessors}}]}
            """;
        string path = _bench.Write("a.gltf", Encoding.UTF8.GetBytes(gltf));
        long before = GC.GetTotalAllocatedBytes();
        AssertPlainlyRefusedOrDone(Within(60, "convert", path, "--to", target, "--out", _bench.File("out") + "/"));
        long allocated = GC.GetTotalAllocatedBytes() - before;
        Assert.True(allocated < 256L << 20, $"{allocated >> 20:N0} MB were allocated for a file of {gltf.Length:N0} bytes.");
    }

    /// <summary>The sample box with its first face changed.</summary>
    private static byte[] Effect(Func<VfxFace, VfxFace> change, string sample = "Primitive_Box.vfx")
    {
        var effect = VfxReader.Read(Samples.Read("vfx", sample), sample);
        return VfxWriter.Write(effect with { Sections = [.. effect.Sections.Select(s => s is VfxMesh { Faces.Length: > 0 } m ? m with { Faces = m.Faces.SetItem(0, change(m.Faces[0])) } : s)] });
    }

    private static void AssertPlainlyRefusedOrDone(CliRun run)
    {
        Assert.DoesNotContain("unexpectedly", run.Error + run.Output, StringComparison.Ordinal);
        Assert.True(run.ExitCode is ExitCodes.Success or ExitCodes.Failed, run.Error);
    }

    // Expected: done in seconds, or refused. VFX's own check calls this face wrong; the export must not go through every
    // material slot up to the face's number.
    [Fact]
    public void A_face_with_a_huge_material_slot_does_not_keep_the_export_busy()
    {
        string path = _bench.Write("a.vfx", Effect(f => f with { MaterialIndex = int.MaxValue - 1 }));
        AssertPlainlyRefusedOrDone(Within(20, "convert", path, "--to", "glb", "--out", _bench.File("out/a.glb")));
    }

    // Expected: a plain refusal that names the file (exit 1), as MeshConversions.Refusals and VfxHandler give for the
    // other mistakes in a file, or an export without the face; not "Cairn failed unexpectedly".
    [Theory]
    [InlineData(-1)]
    [InlineData(1_000_000)]
    public void A_face_with_a_vertex_that_is_not_there_is_no_defect_of_the_program(int vertex)
    {
        foreach (string sample in Directory.GetFiles(Samples.File("vfx"), "*.vfx").Select(f => Path.GetFileName(f)!))
        {
            string path = _bench.Write("in/" + sample, Effect(f => f with { V1 = vertex }, sample));
            AssertPlainlyRefusedOrDone(Within(20, "convert", path, "--to", "gltf", "--out", _bench.File("out") + "/", "--overwrite"));
        }
    }

    // Expected: exit 1 with the converter's reason and the file's name, as the same mesh gets for --to gltf.
    [Theory]
    [InlineData("gltf")]
    [InlineData("rfg")]
    public void A_mesh_with_a_texture_that_is_not_there_is_refused_plainly(string target)
    {
        byte[] bytes = Samples.Read("rfa", "sample_figure.v3c");
        // each place that holds the batch's texture number is tried until the reader sees another one
        for (int i = 0; i < bytes.Length - 4; i++)
        {
            byte[] changed = [.. bytes];
            BitConverter.GetBytes(0x7000).CopyTo(changed, i);
            try
            {
                if (V3dReader.Read(changed, "a.v3c").Submeshes.First().Lods[0].Batches[0].TextureIndex != 0x7000) continue;
            }
            catch (Exception ex) when (ex is Cairn.Formats.AssetFormatException or IOException or ArgumentException or InvalidOperationException or IndexOutOfRangeException) { continue; }
            string path = _bench.Write("a.v3c", changed);
            var run = _bench.Run("convert", path, "--to", target, "--out", _bench.File("out") + "/");
            AssertPlainlyRefusedOrDone(run);
            return;
        }
        Assert.Fail("The batch's texture number was not found.");
    }

    // Expected: the other files of a folder are converted when one of them cannot be (as for a damaged file).
    [Fact]
    public void One_effect_that_cannot_be_exported_does_not_end_the_batch()
    {
        foreach (string sample in Directory.GetFiles(Samples.File("vfx"), "*.vfx").Select(f => Path.GetFileName(f)!))
            _bench.Write("in/" + sample, Effect(f => f with { V1 = -1 }, sample));
        _bench.Write("in/zz_good.vfx", Samples.Read("vfx", "Primitive_Box.vfx"));
        var run = Within(60, "convert", _bench.File("in"), "--filter", "*", "--keep-going", "--to", "glb", "--out", _bench.File("out") + "/");
        Assert.True(File.Exists(_bench.File("out/zz_good.glb")), run.Error + run.Output);
        Assert.Equal(ExitCodes.Failed, run.ExitCode);
    }
}
