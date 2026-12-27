using Cairn.Formats;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;
using static Cairn.Lvl.Tests.OgzTestWriter;

namespace Cairn.Lvl.Tests;

/// <summary>Sauerbraten and Tesseract maps (.ogz) built in memory by <see cref="OgzTestWriter"/>: every node type, both magics, entities, slots, the skipped blocks, and damaged files.</summary>
public sealed class OgzReaderTests
{
    private static readonly ushort[] Tex = [10, 11, 12, 13, 14, 15];

    /// <summary>World 16: root 0 split into a solid, a squashed, a water-filled empty and five empty cubes; the other roots solid or empty.</summary>
    private static OgzTestWriter Small(string magic = "OCTA", int version = 33, string game = "fps")
    {
        var w = new OgzTestWriter { Magic = magic, Version = version, GameIdent = game };
        bool current = magic == "TMAP" || game == "Tesseract" || version >= 33;
        w.Branch()
            .Leaf(Solid, tex: Tex)
            .Leaf(Normal, Squashed(4), Tex)
            .Leaf(Empty, material: current ? 4 : 1) // water: 1 in both old forms
            .Leaves(Empty, 5);
        w.Leaves(Solid, 3).Leaves(Empty, 4);
        return w;
    }

    private static OgzMap Read(OgzTestWriter w) => OgzReader.Read(w.Bytes(), "test.ogz");

    private static void AssertSmallTree(OgzMap map, int water = 4)
    {
        var t = map.Octree;
        Assert.Equal(16, t.NodeCount);
        Assert.Equal(15, t.LeafCount);
        Assert.Equal(1, t.BranchCount);
        Assert.Equal(4, t.Count(OgzLeafKind.Solid));
        Assert.Equal(1, t.Count(OgzLeafKind.Deformed));
        Assert.Equal(10, t.Count(OgzLeafKind.Empty));
        var solid = t[0];
        Assert.Equal((0, 0, 0, 4), (solid.X, solid.Y, solid.Z, solid.Size));
        Assert.Equal(OgzLeafKind.Solid, solid.Kind);
        Assert.Equal(Tex, Enumerable.Range(0, 6).Select(solid.Texture).ToArray());
        var squashed = t[1];
        Assert.Equal((4, 0, 0, 4), (squashed.X, squashed.Y, squashed.Z, squashed.Size));
        Assert.Equal(OgzLeafKind.Deformed, squashed.Kind);
        Assert.Equal(Squashed(4), squashed.Edges.ToArray());
        Assert.Equal((4, 8, 8), squashed.Corner(1, 1, 1));
        Assert.Equal((0, 0, 0), squashed.Corner(0, 0, 0));
        var wet = t[2];
        Assert.Equal((0, 4, 0), (wet.X, wet.Y, wet.Z));
        Assert.Equal(OgzLeafKind.Empty, wet.Kind);
        Assert.Equal(water, wet.Material);
        // the second root is at (8, 0, 0), size 8; the fifth at (0, 0, 8)
        Assert.Equal((8, 0, 0, 8, OgzLeafKind.Solid), (t[8].X, t[8].Y, t[8].Z, t[8].Size, t[8].Kind));
        Assert.Equal((0, 0, 8, 8), (t[11].X, t[11].Y, t[11].Z, t[11].Size));
        // point lookups
        Assert.True(t.Locate(5, 1, 1, 1, out int leaf, out int ox, out _, out _, out int size));
        Assert.Equal((1, 4, 4), (leaf, ox, size));
        Assert.True(t.Locate(5, 1, 1, 8, out leaf, out ox, out _, out _, out size));
        Assert.Equal((-1, 0, 8), (leaf, ox, size)); // the node with children, at the size asked for
        Assert.True(t.Locate(15, 15, 15, 1, out leaf, out _, out _, out _, out _));
        Assert.Equal(14, leaf);
        Assert.False(t.Locate(16, 0, 0, 1, out _, out _, out _, out _, out _));
        Assert.Equal(15, t.Leaves.Count());
    }

    [Fact]
    public void Sauerbraten_33_reads_every_node_type()
    {
        var map = Read(Small().StringVar("skybox", "skyboxes/test").IntVar("fog", 4000).FloatVar("lerp", 0.5f).StringVar("maptitle", "Test"));
        Assert.Equal(CubeGame.Sauerbraten, map.Game);
        Assert.Equal(("OCTA", 33, 40, 16, "fps"), (map.Magic, map.Version, map.HeaderSize, map.WorldSize, map.GameIdent));
        Assert.Equal("skyboxes/test", map.Skybox);
        Assert.Equal("Test", map.Title);
        Assert.Equal(4000, map.Variable("fog")!.Int);
        Assert.Equal(0.5f, map.Variable("lerp")!.Float);
        Assert.Equal(0, map.TrailingBytes);
        Assert.Empty(map.Notes);
        AssertSmallTree(map);
    }

    [Fact]
    public void Tesseract_TMAP_and_its_OCTA_form_read_the_same_tree()
    {
        var tmap = Read(Small("TMAP", 1, "Tesseract"));
        Assert.Equal((CubeGame.Tesseract, "TMAP", 1), (tmap.Game, tmap.Magic, tmap.Version));
        AssertSmallTree(tmap);
        var octa = Read(Small("OCTA", 33, "Tesseract"));
        Assert.Equal((CubeGame.Tesseract, "OCTA"), (octa.Game, octa.Magic));
        AssertSmallTree(octa);
        // Tesseract reads its OCTA form only at version 33
        var e = Assert.Throws<AssetFormatException>(() => Read(Small("OCTA", 32, "Tesseract")));
        Assert.Contains("only at version 33", e.Message);
    }

    [Fact]
    public void Old_Sauerbraten_versions_read_the_same_tree()
    {
        foreach (int v in new[] { 6, 13, 16, 21, 26, 28, 29, 30, 31, 32 })
        {
            var map = Read(Small(version: v));
            AssertSmallTree(map, v < 7 ? 0 : 4); // version 6 stores no material
            Assert.Equal(v, map.Version);
        }
        // version 32 stores the material in a byte, in the old layout (water is 1)
        Assert.Equal(4, Read(new OgzTestWriter { Version = 32 }.Leaf(Empty, material: 1).Leaves(Empty, 7)).Octree[0].Material);
        // versions 7 to 26 use the old 8-entry table (5 is lava + death), 27 to 31 the old bit layout
        Assert.Equal(8 | 256, Read(new OgzTestWriter { Version = 26 }.Leaf(Empty, material: 5).Leaves(Empty, 7)).Octree[0].Material);
        Assert.Equal(64 | 256, Read(new OgzTestWriter { Version = 27 }.Leaf(Empty, material: 2 << 3 | 1 << 5).Leaves(Empty, 7)).Octree[0].Material);
        // the compatibility header's title
        Assert.Equal("Old", Read(new OgzTestWriter { Version = 24, Title = "Old" }.Leaves(Empty, 8)).Title);
    }

    [Fact]
    public void Versions_7_to_11_swap_the_x_and_z_edges_and_faces()
    {
        var edges = Enumerable.Repeat((byte)0x80, 12).ToArray();
        edges[8] = edges[9] = edges[10] = edges[11] = 0x40; // stored as Z, read as X
        foreach (int v in new[] { 7, 11 })
        {
            var map = Read(new OgzTestWriter { Version = v }.Leaf(Normal, edges, Tex).Leaves(Empty, 7));
            var leaf = map.Octree[0];
            Assert.Equal(new byte[] { 0x40, 0x40, 0x40, 0x40, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80 }, leaf.Edges.ToArray());
            Assert.Equal(new ushort[] { 14, 15, 12, 13, 10, 11 }, Enumerable.Range(0, 6).Select(leaf.Texture).ToArray());
            Assert.Equal(v <= 8, map.Notes.Any(n => n.Contains("old edge form")));
        }
        // version 6 is read as stored (the game converts nothing before version 7)
        var v6 = Read(new OgzTestWriter { Version = 6 }.Leaf(Normal, edges, Tex).Leaves(Empty, 7)).Octree[0];
        Assert.Equal(edges, v6.Edges.ToArray());
        Assert.Equal(10, v6.Texture(0));
    }

    [Fact]
    public void Invalid_edges_make_a_cube_empty_and_a_split_cube_of_size_1_is_solid()
    {
        var bad = Squashed(4);
        bad[0] = 0x35; // starts at 5, ends at 3
        var map = Read(new OgzTestWriter().Leaf(Normal, bad).Leaves(Empty, 7));
        Assert.Equal(OgzLeafKind.Empty, map.Octree[0].Kind);
        Assert.Equal(new byte[12], map.Octree[0].Edges.ToArray());
        Assert.Contains(map.Notes, n => n.Contains("impossible edges"));

        // world 2: the roots are size 1; a root with children becomes solid and its children are read and dropped
        var tiny = Read(new OgzTestWriter { WorldSize = 2 }.Branch().Leaves(Empty, 8).Leaves(Empty, 7));
        Assert.Equal((8, 8), (tiny.Octree.NodeCount, tiny.Octree.LeafCount));
        Assert.Equal(OgzLeafKind.Solid, tiny.Octree[0].Kind);
        Assert.Equal(1, tiny.Octree[0].Texture(3));
        Assert.Contains(tiny.Notes, n => n.Contains("size 1 with children"));
    }

    [Fact]
    public void A_lod_cube_keeps_its_children()
    {
        var w = new OgzTestWriter();
        w.Leaf(LodCube, tex: Tex).Leaves(Solid, 8).Leaves(Empty, 7);
        var map = Read(w);
        Assert.Equal((16, 15), (map.Octree.NodeCount, map.Octree.LeafCount));
        Assert.Equal(8, map.Octree.Count(OgzLeafKind.Solid));
        // Tesseract has no such node
        var t = new OgzTestWriter { Magic = "TMAP", Version = 1, GameIdent = "Tesseract" };
        t.Leaf(LodCube).Leaves(Solid, 8).Leaves(Empty, 7);
        Assert.Contains("node type 4", Assert.Throws<AssetFormatException>(() => Read(t)).Message);
    }

    [Fact]
    public void Surface_blocks_are_skipped_exactly()
    {
        // new encoding, OCTA (4-byte records with lightmap ids): a merged quad stored as two corners with UVs and a second
        // layer, a triangle with per-vertex positions, UVs and normals, and a face with no vertices
        byte[] octa =
        [
            0b100101, 0, // faces 0, 2, 5
            1, 2, 0x04 | 0x01 | 0x40 | 0x02, 4 | 0x80, .. new byte[8], .. new byte[16], // corners; UVs of both layers
            0, 0, 0x04 | 0x40 | 0x80, 3, .. new byte[3 * (4 + 4 + 2)], // per vertex xyz, uv, normal
            0, 0, 0x04, 0, // no vertices
        ];
        // a shared normal and a second UV layer per vertex
        byte[] octa2 = [0b1, 0, 0, 0, 0x04 | 0x40 | 0x80 | 0x08, 2 | 0x80, 0, 0, .. new byte[2 * (4 + 4)], .. new byte[2 * 4]];
        var w = new OgzTestWriter();
        w.Leaf(Solid, surfaces: octa, merged: 0x21).Leaf(Solid, surfaces: octa2).Leaves(Empty, 6);
        var map = Read(w);
        Assert.Equal(0, map.TrailingBytes);
        Assert.Equal(8, map.Octree.LeafCount);

        // TMAP: 2-byte records and no UVs (bit 0x40 means nothing)
        byte[] tmap = [0b11, 0, 0x04 | 0x01 | 0x40, 4, .. new byte[8], 0x80, 2, .. new byte[2 * 2]];
        var t = new OgzTestWriter { Magic = "TMAP", Version = 1, GameIdent = "Tesseract" };
        t.Leaf(Solid, surfaces: tmap).Leaves(Empty, 7);
        Assert.Equal(0, Read(t).TrailingBytes);
    }

    [Fact]
    public void Old_surfaces_normals_blend_layers_and_merges_are_skipped_exactly()
    {
        // mask: faces 0 and 1, normals, material; face 1's layer asks for one more surface after the six
        byte[] surf(byte layer) => [.. new byte[15], layer];
        byte[] old = [0x80 | 0x40 | 0x03, 2 << 3, .. surf(0), .. new byte[12], .. surf(2), .. new byte[12], .. surf(0)];
        var w = new OgzTestWriter { Version = 31 };
        w.Leaf(Solid, surfaces: old, merged: 0x81).Leaves(Empty, 7);
        var map = Read(w);
        Assert.Equal(0, map.TrailingBytes);
        Assert.Equal(64, map.Octree[0].Material); // old bit layout: 2 in bits 3-4 is clip
        Assert.Equal(8, map.Octree.LeafCount);
    }

    [Fact]
    public void Lightmaps_pvs_and_blend_map_are_skipped_exactly()
    {
        var map = Read(Small().Lightmap().Lightmap(alpha: true, unlit: true).Pvs(3).BlendMap());
        Assert.Equal((2, 3, true), (map.Lightmaps, map.PvsCells, map.HasBlendMap));
        Assert.Equal(0, map.TrailingBytes);
        AssertSmallTree(map);
        // before version 17 a page has no type byte
        Assert.Equal(0, Read(Small(version: 16).Lightmap()).TrailingBytes);
        // TMAP has no lightmaps but the PVS and blend map
        Assert.Equal(0, Read(Small("TMAP", 1, "Tesseract").Pvs(2).BlendMap()).TrailingBytes);
        // what is left over is counted
        var extra = Read(Small().Trailing(5));
        Assert.Equal(5, extra.TrailingBytes);
        Assert.Contains(extra.Notes, n => n.Contains("5 bytes"));
        var e = Assert.Throws<AssetFormatException>(() => Read(Small().BlendMap(badType: 9)));
        Assert.Contains("blend map", e.Message);
    }

    [Fact]
    public void Sauerbraten_entities_are_renumbered_and_turned_as_the_game_does()
    {
        var map = Read(Small().Entity(1, 2, 3, 1, 128, 255).Entity(4, 5, 6, 30, 90, 2).Entity(0, 0, 0, 23, 10, 20, 30));
        Assert.Equal(3, map.Entities.Length);
        Assert.Equal((CubeEntityKind.Light, new Vector3(1, 2, 3), (short)128), (map.Entities[0].Kind, map.Entities[0].Position, map.Entities[0].Attr1));
        Assert.Equal(CubeEntityKind.Flag, map.Entities[1].Kind);
        Assert.Equal("jumppad", map.Entities[2].Name);

        // version 30: playerstart and flag yaw + 180; version 31 and earlier: mapmodel yaw snapped to 15 degrees
        var v30 = Read(Small(version: 30).Entity(0, 0, 0, 3, 90).Entity(0, 0, 0, 30, 300).Entity(0, 0, 0, 2, 22));
        Assert.Equal(new short[] { 270, 120, 195 }, v30.Entities.Select(e => e.Attr1).ToArray());
        // version 14: types 2..15 move up one and 16 becomes the mapmodel, whose z takes attr3
        var v14 = Read(Small(version: 14).Entity(0, 0, 10, 16, 0, 0, 5, 7).Entity(0, 0, 0, 2));
        Assert.Equal(CubeEntityKind.MapModel, v14.Entities[0].Kind);
        Assert.Equal((15f, (short)0, (short)0), (v14.Entities[0].Position.Z, v14.Entities[0].Attr3, v14.Entities[0].Attr4));
        Assert.Equal(CubeEntityKind.PlayerStart, v14.Entities[1].Kind); // 2 -> 3 (version 14 and earlier)
        Assert.Equal(3, v14.Entities[1].Type);
    }

    [Fact]
    public void Tesseract_entity_ids_shift_in_its_OCTA_form()
    {
        var tmap = Read(Small("TMAP", 1, "Tesseract").Entity(0, 0, 0, 8).Entity(0, 0, 0, 9).Entity(0, 0, 0, 12));
        Assert.Equal(new[] { CubeEntityKind.Decal, CubeEntityKind.Teleport, CubeEntityKind.Flag }, tmap.Entities.Select(e => e.Kind));
        var octa = Read(Small("OCTA", 33, "Tesseract").Entity(0, 0, 0, 7).Entity(0, 0, 0, 8).Entity(0, 0, 0, 11));
        Assert.Equal(new[] { CubeEntityKind.SpotLight, CubeEntityKind.Teleport, CubeEntityKind.Flag }, octa.Entities.Select(e => e.Kind));
        Assert.Equal(new[] { 7, 9, 12 }, octa.Entities.Select(e => e.Type));
    }

    [Fact]
    public void Another_games_entities_keep_only_the_engines_own_and_skip_their_extra_bytes()
    {
        var map = Read(new OgzTestWriter { GameIdent = "rpg", Eif = 3 }.Leaves(Empty, 8).Entity(1, 1, 1, 1).Entity(2, 2, 2, 20).Entity(3, 3, 3, 3));
        Assert.Equal(CubeGame.Sauerbraten, map.Game);
        Assert.Equal(new[] { CubeEntityKind.Light, CubeEntityKind.PlayerStart }, map.Entities.Select(e => e.Kind));
        Assert.Equal(1, map.EntitiesDropped);
        Assert.Contains(map.Notes, n => n.Contains("\"rpg\""));
    }

    [Fact]
    public void Virtual_slots_keep_their_chain_and_the_fields_that_place_textures()
    {
        var w = Small().DefaultVSlots(2).VSlot(2 | 4 | 8, 1, 0.5f, 9, 16, 32).VSlot(1 | 16 | 32 | 64 | 128, 2).DefaultVSlots(1);
        var map = Read(w);
        Assert.Equal(5, map.VSlots.Length);
        Assert.Equal(OgzVSlot.Default, map.VSlots[0]);
        Assert.Equal(new OgzVSlot(OgzVSlotFields.Scale | OgzVSlotFields.Rotation | OgzVSlotFields.Offset, 1, 0.5f, 7, 16, 32), map.VSlots[2]); // rotation clamped to 7
        Assert.Equal(OgzVSlotFields.ShaderParams | OgzVSlotFields.Scroll | OgzVSlotFields.Layer | OgzVSlotFields.Alpha | OgzVSlotFields.Color, map.VSlots[3].Changed);
        Assert.Equal(2, map.VSlots[3].Previous);
        AssertSmallTree(map);
        // Tesseract's refraction and detail fields
        var t = Read(Small("TMAP", 1, "Tesseract").VSlot(512 | 1024 | 2, 0, 2));
        Assert.Equal(2f, t.VSlots[0].Scale);
        Assert.Equal(0, t.TrailingBytes);
        // before version 30 the file has none
        Assert.False(Read(Small(version: 29)).HasFileVSlots);
    }

    [Fact]
    public void Gzip_header_fields_are_skipped_and_a_wrong_crc_is_accepted()
    {
        var raw = Small().Raw();
        var z = OgzTestWriter.Gzip(raw);
        // set FEXTRA, FNAME, FCOMMENT and FHCRC and insert their fields after the 10-byte header
        byte[] fields = [3, 0, 1, 2, 3, (byte)'m', 0, (byte)'c', 0, 0xAB, 0xCD];
        var withFields = z[..10].Concat(fields).Concat(z[10..]).ToArray();
        withFields[3] = 0x04 | 0x08 | 0x10 | 0x02;
        withFields[^8] ^= 0xFF; // break the CRC
        AssertSmallTree(OgzReader.Read(withFields, "x.ogz"));
        Assert.Equal(raw, CubeGzip.Inflate(withFields, "x.ogz", 1 << 20));

        Assert.Contains("not a gzip", Assert.Throws<AssetFormatException>(() => OgzReader.Read(raw, "x.ogz")).Message);
        Assert.Contains("more than", Assert.Throws<AssetFormatException>(() => CubeGzip.Inflate(z, "x.ogz", 100)).Message);
        Assert.Contains("ends early", Assert.Throws<AssetFormatException>(() => CubeGzip.Inflate([0x1F, 0x8B, 8, 0x08, 0, 0, 0, 0, 0, 0, 1, 2], "x.ogz", 100)).Message);
    }

    [Fact]
    public void Bad_headers_and_counts_are_refused_with_a_message()
    {
        void Refused(byte[] raw, string text) => Assert.Contains(text, Assert.Throws<AssetFormatException>(() => OgzReader.ReadInflated(raw, "x.ogz")).Message);

        Refused("NOPE"u8.ToArray().Concat(new byte[40]).ToArray(), "not a Sauerbraten or Tesseract map");
        Refused(Small(version: 34).Raw(), "newer than any Cairn reads");
        Refused(Small("TMAP", 2, "Tesseract").Raw(), "newer than any Cairn reads");
        Refused(new OgzTestWriter { WorldSize = 1000 }.Leaves(Empty, 8).Raw(), "not a power of two");
        Refused(new OgzTestWriter { EntityCountOverride = -1 }.Leaves(Empty, 8).Raw(), "-1 entities");
        Refused(new OgzTestWriter { EntityCountOverride = 9000 }.Leaves(Empty, 8).Raw(), "entities do not fit");
        Refused(new OgzTestWriter { VariableCountOverride = 1 << 20 }.Leaves(Empty, 8).Raw(), "map variables");
        Refused(new OgzTestWriter { VariableCountOverride = 50000 }.Leaves(Empty, 8).Raw(), "variables do not fit");
        Refused(new OgzTestWriter { VSlotCountOverride = 1 << 21 }.Leaves(Empty, 8).Raw(), "texture slots");
        Refused(new OgzTestWriter().Raw(5).Leaves(Empty, 7).Raw(), "octree node type 5");
        Refused(new OgzTestWriter { VSlotCountOverride = 5 }.DefaultVSlots(int.MaxValue).Leaves(Empty, 8).Raw(), "slots is more than any map holds");
        // a chain of nested nodes deeper than any world
        var deep = new OgzTestWriter { WorldSize = 1 << 20 };
        for (int i = 0; i < 60; i++) deep.Branch();
        Refused(deep.Raw(), "nested deeper");
        Assert.True(Small().Raw().Length > 0);
    }

    [Fact]
    public void Every_truncation_is_refused_as_damaged()
    {
        var raw = Small().StringVar("skybox", "x").Entity(1, 2, 3, 1).DefaultVSlots(2).VSlot(2, 0, 2).Lightmap().Pvs(1).BlendMap().Raw();
        Assert.Equal(0, OgzReader.ReadInflated(raw, "x.ogz").TrailingBytes);
        // every cut inside the small blocks; the lightmap page is cut every few thousand bytes
        for (int n = 0; n < raw.Length; n += n < 2000 || n > raw.Length - 5000 ? 1 : 4099)
        {
            var e = Assert.Throws<AssetFormatException>(() => OgzReader.ReadInflated(raw[..n], "x.ogz"));
            Assert.Contains("x.ogz", e.Message);
        }
    }

    [Fact]
    public void Random_damage_only_ever_throws_a_format_error()
    {
        var raw = Small().StringVar("skybox", "x").Entity(1, 2, 3, 1).Pvs(1).BlendMap().Raw();
        var random = new Random(1234);
        for (int i = 0; i < 3000; i++)
        {
            var copy = (byte[])raw.Clone();
            for (int k = random.Next(1, 4); k > 0; k--) copy[random.Next(copy.Length)] = (byte)random.Next(256);
            try
            {
                OgzReader.ReadInflated(copy, "x.ogz");
            }
            catch (AssetFormatException)
            {
            }
        }
    }
}
