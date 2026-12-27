using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using Cairn.Formats;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;

namespace Cairn.Lvl.Tests;

/// <summary>
/// Damaged and hostile input on the Cube-engine reading side (texture slot links, the PVS tree, script work, model
/// sizes, install roots, the current culture): each is read, refused or bounded, never hangs or crashes. Inputs are
/// built in memory (no game data).
/// </summary>
public sealed class CubeReaderHostileInputTests
{
    private static CubeFiles Files(params (string Path, string Text)[] files)
    {
        var map = files.ToDictionary(f => f.Path, f => Encoding.Latin1.GetBytes(f.Text), StringComparer.Ordinal);
        return new CubeFiles(p => map.GetValueOrDefault(p), map.ContainsKey);
    }

    private sealed class NullSink : ICubeCommandSink
    {
        public CubeCommandResult Run(CubeScript script, CubeCommand command) => CubeCommandResult.Run;
    }

    /// <summary>A Sauerbraten version 33 map whose virtual slots are written by <paramref name="vslots"/>, with a trivial octree.</summary>
    private static OgzMap MapWithVSlots(Action<OgzTestWriter> vslots)
    {
        var w = new OgzTestWriter();
        vslots(w);
        w.Leaves(OgzTestWriter.Solid, 8);
        return OgzReader.Read(w.Bytes(), "vslots.ogz");
    }

    // ---------------------------------------------------------------- virtual slot links

    [Fact]
    public void CubeTextures_texturereset_ends_links_to_removed_virtual_slots()
    {
        // vslot 2 is unchanged but names vslot 0 as its previous: the game links 0 -> 2. Slot 2 later takes vslot 2 as
        // its root; resetting it removes vslot 2 from the end of the list while vslot 0 still links to it.
        var map = MapWithVSlots(w => w.DefaultVSlots(2).VSlot(0, 0));
        Assert.Equal(3, map.VSlots.Length);
        var files = Files(("data/default_map_settings.cfg", "texture 0 a.png\ntexture 0 b.png\ntexture 0 c.png\ntexturereset 2\ntexturereset 0\n"));
        var t = CubeTextures.Run(map.Game, map.VSlots, files, ["data/default_map_settings.cfg"]);
        Assert.Equal(0, t.SlotCount);
    }

    [Fact]
    public void CubeTextures_resolve_falls_back_when_texturereset_removed_slot_1s_root()
    {
        // vslot 1 names vslot 2 as its previous (link 2 -> 1). Slot 1 takes vslot 1 as its root, slot 2 takes vslot 2 and
        // its chain (so vslot 1 now belongs to slot 2); resetting slot 2 drops vslots 1 and 2 while slot 1 still roots at 1.
        var map = MapWithVSlots(w => w.DefaultVSlots(1).VSlot(0, 2).DefaultVSlots(1));
        var files = Files(("data/default_map_settings.cfg", "texture 0 a.png\ntexture 0 b.png\ntexture 0 c.png\ntexturereset 2\n"));
        var t = CubeTextures.Run(map.Game, map.VSlots, files, ["data/default_map_settings.cfg"]);
        Assert.Equal(2, t.SlotCount);
        var face = t.Resolve(7); // an index with no virtual slot falls back to slot 1
        Assert.NotEqual(CubeTextureSource.Slot, face.Source);
    }

    // ---------------------------------------------------------------- PVS view cell tree

    [Fact]
    public void OgzReader_refuses_a_pvs_view_cell_tree_of_zero_bytes_without_growing_with_the_file()
    {
        // Each zero byte of the view cell tree is a node whose first child is another node. Without a depth cap the
        // reader's stack would take one entry per byte: 16 MB of zeros (a few KB compressed) would allocate far more than
        // the map. A real tree is no deeper than the octree, so a deeper one is refused as damaged.
        var raw = new OgzTestWriter().Leaves(OgzTestWriter.Solid, 8).Raw();
        BitConverter.TryWriteBytes(raw.AsSpan(20), 1); // numpvs = 1
        var map = new byte[raw.Length + 4 + 2 + (16 << 20)];
        raw.CopyTo(map, 0); // then totallen 0, one cell length 0, and the tree: zeros to the end
        long before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Throws<AssetFormatException>(() => OgzReader.ReadInflated(map, "pvs.ogz"));
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(allocated < map.Length, $"{allocated:N0} bytes allocated reading a {map.Length:N0}-byte map");
    }

    // ---------------------------------------------------------------- script work bounds

    [Fact]
    public async Task CubeScript_nested_loops_with_empty_bodies_finish_in_bounded_time()
    {
        // 65,536 x 65,536 runs of an empty body: only 65,537 commands, far under the command cap, but 4.3 billion runs.
        // Every run counts against the parse budget, so a one-line config finishes in bounded time.
        var script = new CubeScript(Files(), new NullSink());
        var run = Task.Run(() => script.RunText("loop a 65536 [loop b 65536 []]\n"));
        var done = await Task.WhenAny(run, Task.Delay(TimeSpan.FromSeconds(10)));
        Assert.True(done == run, "the script was still running after 10 seconds");
    }

    [Fact]
    public void CubeScript_a_config_that_execs_itself_twice_stops_at_the_parse_budget()
    {
        // Each run of a.cfg execs it twice: a binary tree that the depth (16) and file (4,096) caps alone would let parse
        // a 256 KB config 4,096 times (1 GB of text). Comments count as no command, so the command cap never stops it;
        // the parse budget does.
        string text = "exec a.cfg\nexec a.cfg\n//" + new string('x', 1 << 18) + "\n";
        var script = new CubeScript(Files(("a.cfg", text)), new NullSink());
        script.Exec("a.cfg");
        long parsed = (long)script.FilesRun.Count * text.Length;
        Assert.True(parsed <= 256L << 20, $"{script.FilesRun.Count:N0} runs of a {text.Length:N0}-character config: {parsed:N0} characters parsed");
    }

    // ---------------------------------------------------------------- model readers

    /// <summary>An md3 whose <paramref name="surfaces"/> surfaces all point at one shared block of triangles and vertices.</summary>
    private static byte[] SharedSurfaceMd3(int surfaces, int triangles, int vertices)
    {
        const int Header = 108, SurfaceHeader = 108;
        int data = Header + surfaces * SurfaceHeader;
        int size = data + triangles * 12 + vertices * 8 + vertices * 8;
        var b = new byte[size];
        var s = b.AsSpan();
        Encoding.ASCII.GetBytes("IDP3").CopyTo(s);
        BinaryPrimitives.WriteInt32LittleEndian(s[4..], 15);
        BinaryPrimitives.WriteInt32LittleEndian(s[76..], 1); // frames
        BinaryPrimitives.WriteInt32LittleEndian(s[84..], surfaces);
        BinaryPrimitives.WriteInt32LittleEndian(s[100..], Header);
        BinaryPrimitives.WriteInt32LittleEndian(s[104..], size);
        for (int i = 0; i < surfaces; i++)
        {
            int at = Header + i * SurfaceHeader;
            var h = s[at..];
            Encoding.ASCII.GetBytes("IDP3").CopyTo(h);
            Encoding.ASCII.GetBytes("m" + i.ToString(CultureInfo.InvariantCulture)).CopyTo(h[4..]);
            BinaryPrimitives.WriteInt32LittleEndian(h[72..], 1);
            BinaryPrimitives.WriteInt32LittleEndian(h[80..], vertices);
            BinaryPrimitives.WriteInt32LittleEndian(h[84..], triangles);
            BinaryPrimitives.WriteInt32LittleEndian(h[88..], data - at);
            BinaryPrimitives.WriteInt32LittleEndian(h[96..], data + triangles * 12 - at);
            BinaryPrimitives.WriteInt32LittleEndian(h[100..], data + triangles * 12 + vertices * 8 - at);
            BinaryPrimitives.WriteInt32LittleEndian(h[104..], SurfaceHeader);
        }
        return b;
    }

    [Fact]
    public void Md3Reader_surfaces_sharing_one_data_block_are_held_to_the_total_cap()
    {
        // 64 surfaces share 50,000 stored triangles (a 0.6 MB file) and would read as 3.2 million; the reader's cap is on
        // the total over all surfaces, so such a file is refused or reads within it.
        byte[] file = SharedSurfaceMd3(64, 50_000, 3);
        Assert.True(file.Length < 1 << 20);
        long total;
        try
        {
            total = Md3Reader.Read(file, "shared.md3").Meshes.Sum(m => (long)m.TriangleCount);
        }
        catch (AssetFormatException)
        {
            return; // refused as damaged
        }
        Assert.True(total <= Md3Reader.MaxTriangles, $"{total:N0} triangles read from a {file.Length:N0}-byte file");
    }

    // ---------------------------------------------------------------- install roots

    [Fact]
    public void CubeFiles_FromFolders_finds_files_in_an_install_at_a_drive_root()
    {
        // CubeInstall.Find returns a drive root for a map in X:\packages\... or X:\; the confinement check must then
        // compare against "X:\", not "X:\\", or it refuses every file.
        string assembly = typeof(CubeReaderHostileInputTests).Assembly.Location;
        string root = Path.GetPathRoot(assembly)!;
        string relative = Path.GetRelativePath(root, assembly).Replace('\\', '/');
        Assert.True(File.Exists(assembly));
        var files = CubeFiles.FromFolders([root]);
        Assert.True(files.Exists(relative), $"{relative} is not found under {root}");
    }

    // ---------------------------------------------------------------- culture

    [Fact]
    public void CubeTextures_texture_type_number_reads_the_same_in_every_culture()
    {
        // Sauerbraten's atoi("-1") is -1 (a sub-texture of the last slot), in every locale.
        const string Config = "texture 0 a.png\ntexture -1 b.png\n";
        int Slots()
        {
            var files = Files(("data/default_map_settings.cfg", Config));
            return CubeTextures.Run(CubeGame.Sauerbraten, [], files, ["data/default_map_settings.cfg"]).SlotCount;
        }
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            int invariant = Slots();
            Assert.Equal(1, invariant);
            // the Arabic locales' negative sign is a direction mark and '-' ("؜-", "‎-"), so "-1" does not parse
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ar-AE");
            Assert.Equal(invariant, Slots());
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }
}
