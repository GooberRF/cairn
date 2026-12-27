using Cairn.Formats;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;

namespace Cairn.Lvl.Tests;

/// <summary>The <c>.cgz</c> reader on tiny maps written in memory: every record code, both magics, each version's layouts, header extras, entity conversion and damage.</summary>
public sealed class CgzReaderTests
{
    private static CgzMap Read(CgzTestWriter w) => CgzReader.Read(w.Build(), "x.cgz");

    [Fact]
    public void Every_record_code_reads_as_the_game_loads_it()
    {
        var w = new CgzTestWriter { Magic = "CUBE", Version = 5 }
            .Solid(7, 3)
            .Open(1, 0, 8, 10, 11, 12, 0, 13)
            .Open(2, -2, 6, 20, 21, 22, 4, 23, 5)
            .Open(3, 1, 9, 1, 2, 3)
            .Open(4, 5, 5, 1, 2, 3)          // floor >= ceiling: the floor goes one below
            .Open(5, 0, 4, 40, 41, 42, 0, 43)
            .Run(3)
            .Copy(77)
            .Open(253, 2, 10, 30, 31, 32, 1, 33, 6)
            .Open(4, 0, -128, 1, 1, 1)       // the fix wraps as the game's char does
            .FillSolid();
        var map = Read(w);
        var g = map.Grid;
        Assert.Equal((64, 6, 4096), (g.Size, g.SizeFactor, g.Count));
        Assert.Equal(new CgzCube(CgzCubeType.Solid, 0, 16, 7, 3, 4, 7, 3, 0), g[0]);
        Assert.Equal(new CgzCube(CgzCubeType.Corner, 0, 8, 10, 11, 12, 13, 0, 0), g[1, 0]);
        Assert.Equal(new CgzCube(CgzCubeType.FloorHeightfield, -2, 6, 20, 21, 22, 23, 4, 5), g[2]);
        Assert.Equal(CgzCubeType.CeilingHeightfield, g[3].Type);
        Assert.Equal((CgzCubeType.Space, (sbyte)4, (sbyte)5), (g[4].Type, g[4].Floor, g[4].Ceiling));
        var semi = new CgzCube(CgzCubeType.SemiSolid, 0, 4, 40, 41, 42, 43, 0, 0);
        for (int k = 5; k <= 9; k++) Assert.Equal(semi, g[k]); // the run and the copy repeat it
        Assert.Equal(new CgzCube(CgzCubeType.Solid, 2, 10, 30, 31, 32, 33, 1, 6), g[10]);
        Assert.Equal((sbyte)127, g[11].Floor);
        Assert.Equal(new CgzCube(CgzCubeType.Solid, 0, 16, 2, 3, 4, 2, 0, 0), g[63, 63]);
        Assert.Equal((4086, 1, 1, 1, 2, 5), (g.CountOf(CgzCubeType.Solid), g.CountOf(CgzCubeType.Corner), g.CountOf(CgzCubeType.FloorHeightfield),
            g.CountOf(CgzCubeType.CeilingHeightfield), g.CountOf(CgzCubeType.Space), g.CountOf(CgzCubeType.SemiSolid)));
        Assert.Equal(new CgzRecordCounts(2, 6, 1, 1, 18, 3 + 4083), map.Records);
        Assert.Equal(7, g.WallTextures[0]);
        Assert.Equal(5, g.Tags[2]);
        Assert.Equal(0, map.TrailingBytes);
        Assert.Throws<ArgumentOutOfRangeException>(() => g[64, 0]);
    }

    public static TheoryData<int, string, CubeGame, int> Versions => new()
    {
        { 1, "CUBE", CubeGame.Cube1, 916 },
        { 2, "CUBE", CubeGame.Cube1, 916 },
        { 3, "CUBE", CubeGame.Cube1, 916 },
        { 4, "CUBE", CubeGame.Cube1, 980 },
        { 5, "CUBE", CubeGame.Cube1, 980 },
        { 6, "CUBE", CubeGame.AssaultCube, 980 },
        { 6, "ACMP", CubeGame.AssaultCube, 980 },
        { 7, "ACMP", CubeGame.AssaultCube, 1108 },
        { 8, "CUBE", CubeGame.AssaultCube, 1108 },
        { 8, "ACMP", CubeGame.AssaultCube, 1108 },
        { 9, "ACMP", CubeGame.AssaultCube, 980 },
        { 10, "ACMP", CubeGame.AssaultCube, 980 },
    };

    [Theory]
    [MemberData(nameof(Versions))]
    public void Each_version_reads_its_header_records_and_entities(int version, string magic, CubeGame game, int entityOffset)
    {
        var w = new CgzTestWriter { Magic = magic, Version = version, Title = "Title v" + version }
            .Entity(3, 4, 5, 2, version >= 10 ? 900 : 90, 1)
            .Solid(5, 1)
            .Open(4, 0, 10, 1, 2, 3, 0, 9, 7)
            .FillSolid();
        var map = Read(w);
        Assert.Equal((game, magic, version, entityOffset), (map.Game, map.Magic, map.Version, map.EntityOffset));
        Assert.Equal("Title v" + version, map.Title);
        Assert.Equal(version >= 2 ? 9 : 1, map.Grid[1].UpperTexture);
        Assert.Equal(version >= 5 ? 7 : 0, map.Grid[1].Tag);
        Assert.Equal(0, map.TrailingBytes);
        var e = Assert.Single(map.Entities);
        Assert.Equal((CubeEntityKind.PlayerStart, (short)3, (short)4, (short)5, 90f, 1f), (e.Kind, e.X, e.Y, e.Z, e.Real(1), e.Real(2)));
        Assert.Equal(game == CubeGame.AssaultCube ? 900 : 90, e.Attr1); // AssaultCube stores yaws in tenths (older maps are converted)
        Assert.Equal(version is 1 or 2 or 7, map.Notes.Any(n => n.Contains("No sample map")));
    }

    [Fact]
    public void Magic_and_version_decide_the_game()
    {
        var acmp3 = Read(new CgzTestWriter { Magic = "ACMP", Version = 3 }.FillSolid());
        Assert.Equal(CubeGame.Cube1, acmp3.Game);
        Assert.Contains(acmp3.Notes, n => n.Contains("ACMP signature"));
        Assert.Equal(CubeGame.AssaultCube, Read(new CgzTestWriter { Magic = "CUBE", Version = 6 }.FillSolid()).Game);
        Assert.Empty(Read(new CgzTestWriter { Magic = "CUBE", Version = 8 }.FillSolid()).Notes);
    }

    [Fact]
    public void Header_fields_follow_the_version_and_stale_sizes_are_ignored()
    {
        var v3 = Read(new CgzTestWriter { Magic = "CUBE", Version = 3, HeaderSizeOverride = 4000 }.FillSolid());
        Assert.Equal((-100000, 916, 4000), (v3.WaterLevelStored, v3.EntityOffset, v3.HeaderSize));

        // Cube 1 keeps only the water level from the 64 extra bytes
        var cube = Read(new CgzTestWriter { Magic = "CUBE", Version = 4, WaterLevel = -7, WaterColor = [1, 2, 3, 4], Revision = 5, HeaderSizeOverride = 916 }.FillSolid());
        Assert.Equal((-7f, default((byte, byte, byte, byte)), 0, 980), (cube.WaterLevel, cube.WaterColor, cube.MapRevision, cube.EntityOffset));

        var v8 = Read(new CgzTestWriter { Version = 8, WaterLevel = -12, WaterColor = [20, 25, 20, 178], Revision = 12, Ambient = 0x112233, MediaRequest = "pack", HeaderSizeOverride = 980 }
            .Entity(1, 1, 1, 6).FillSolid());
        Assert.Equal(((byte)20, (byte)25, (byte)20, (byte)178), v8.WaterColor);
        Assert.Equal((12, 0x112233, "pack", 1108, -12f), (v8.MapRevision, v8.Ambient, v8.MediaRequest, v8.EntityOffset, v8.WaterLevel));
        Assert.Equal(CubeEntityKind.Health, v8.Entities[0].Kind);

        var v9 = Read(new CgzTestWriter { Version = 9, HeaderSizeOverride = 1108, Flags = 1 }.Entity(1, 1, 1, 6).FillSolid());
        Assert.Equal((980, 0, false), (v9.EntityOffset, v9.Flags, v9.AutoMapConfig));
        Assert.Equal(CubeEntityKind.Health, v9.Entities[0].Kind);

        var v10 = Read(new CgzTestWriter { Version = 10, WaterLevel = -125, Flags = 0x201, Timestamp = 1630000000, HeaderSizeOverride = 900 }.FillSolid());
        Assert.Equal((-12.5f, 0x201, 1630000000, true, 980), (v10.WaterLevel, v10.Flags, v10.Timestamp, v10.AutoMapConfig, v10.EntityOffset));
    }

    [Fact]
    public void Header_extras_are_read_and_unknown_ones_kept()
    {
        string config = "loadsky \"makke/mountain\"\n" + string.Concat(Enumerable.Repeat("texture 0 \"a/b.jpg\"\n", 12));
        var w = new CgzTestWriter { Version = 10, Flags = 1 }
            .Vantage(160, 328, 48, 279, -10)
            .Config(config)
            .MapInfo("cc-é", "a comment")
            .Extra(0x07, [1, 2, 3])
            .Extra(0x04, [9])
            .Entity(2, 2, 2, 1, 4, 100)
            .FillSolid();
        Assert.True(config.Length > 200); // a two-byte length
        var map = Read(w);
        Assert.Equal(w.NaturalHeaderSize, map.EntityOffset);
        Assert.Equal([6, 5, 1, 7, 4], map.Extras.Select(x => x.Type));
        Assert.Equal([0x40, 0x40, 0x40, 0, 0], map.Extras.Select(x => x.Flags));
        Assert.Equal(new byte[] { 1, 2, 3 }, map.Extras[3].Data.ToArray());
        Assert.Equal(("cc-é", "a comment"), (map.License, map.Comment));
        Assert.Equal(new CgzVantagePoint(new Vector3(10, 20.5f, 3), 279, -10), map.VantagePoint);
        Assert.Equal(config, Assert.Single(map.EmbeddedConfigs));
        Assert.Equal(CubeEntityKind.Light, Assert.Single(map.Entities).Kind);
        Assert.Empty(map.Notes);

        // a config without its zero byte is not run; a record longer than the extras stops the list (earlier ones kept)
        var bad = Read(new CgzTestWriter { Version = 10 }.MapInfo("x", "y").Extra(0x45, [(byte)'a']).ExtraBytes(0x05, 0x45, 1).Entity(1, 1, 1, 2).FillSolid());
        Assert.Equal(2, bad.Extras.Length);
        Assert.Empty(bad.EmbeddedConfigs);
        Assert.Contains(bad.Notes, n => n.Contains("zero byte"));
        Assert.Contains(bad.Notes, n => n.Contains("stop at a record"));
        Assert.Equal(CubeEntityKind.PlayerStart, Assert.Single(bad.Entities).Kind);

        // extras are only read from version 10 on (version 9 states 1108 in some maps; the bytes are entities)
        Assert.Empty(Read(new CgzTestWriter { Version = 9, HeaderSizeOverride = 1108 }.FillSolid()).Extras);
    }

    [Fact]
    public void Cube1_entities_keep_their_own_types()
    {
        var map = Read(new CgzTestWriter { Magic = "CUBE", Version = 5 }
            .Entity(1, 2, 3, 1, 40, 0)          // light: radius capped at 32, intensity 0 -> 255
            .Entity(1, 2, 3, 1, -5, 0)          // Cube 1 fixes the intensity even with a negative radius
            .Entity(1, 2, 3, 12, 4)             // teleport
            .Entity(1, 2, 3, 15, 90, 3)         // monster
            .Entity(1, 2, 3, 17, 50, 200, 20)   // jump pad
            .Entity(1, 2, 3, 14, 95, 2, 1)      // map model
            .Entity(1, 2, 3, 20)
            .FillSolid());
        var e = map.Entities;
        Assert.Equal([CubeEntityKind.Light, CubeEntityKind.Light, CubeEntityKind.Teleport, CubeEntityKind.Monster, CubeEntityKind.JumpPad, CubeEntityKind.MapModel, CubeEntityKind.Unknown],
            e.Select(x => x.Kind));
        Assert.Equal(((short)32, (byte)255), (e[0].Attr1, e[0].Attr2));
        Assert.Equal(((short)-5, (byte)255), (e[1].Attr1, e[1].Attr2));
        Assert.Equal((50f, 200f, 95f), (e[4].Real(1), e[4].Real(2), e[5].Real(1))); // unscaled: Cube 1's own values
        Assert.Equal("type 20", e[6].Name);
        Assert.Equal("jumppad", e[4].Name);
        Assert.Equal(0, map.EntitiesNotConverted);
    }

    [Fact]
    public void Older_AssaultCube_entities_are_converted_as_1_3_converts_them()
    {
        var map = Read(new CgzTestWriter { Version = 6 }
            .Entity(1, 1, 1, 7)                 // armour in version 6 (the helmet came at 7 in version 8)
            .Entity(1, 1, 1, 9, 100, 3, 55)     // map model: yaw 100 -> 105; elevation 55 x 5 does not fit a byte
            .Entity(1, 1, 1, 12, -30, 1)        // flag: -30 -> -15 -> wrapped to 345
            .Entity(1, 1, 1, 2, 370, 1)         // player start: 370 -> 10
            .Entity(1, 1, 1, 3, 4)              // pistol clips, elevation 4
            .Entity(1, 1, 1, 13, 300, 5)        // sound: slot 300 -> 44
            .Entity(1, 1, 1, 1, -3, 0)          // light: a negative radius is 0, and the intensity is left
            .Entity(1, 1, 1, 1, 40, 0)
            .FillSolid());
        var e = map.Entities;
        Assert.Equal([CubeEntityKind.Armour, CubeEntityKind.MapModel, CubeEntityKind.Flag, CubeEntityKind.PlayerStart, CubeEntityKind.Clips, CubeEntityKind.Sound, CubeEntityKind.Light, CubeEntityKind.Light],
            e.Select(x => x.Kind));
        Assert.Equal([8, 10, 13, 2, 3, 14, 1, 1], e.Select(x => x.Type));
        Assert.Equal(((short)1050, 105f, (byte)55, 55f, (byte)4, 3f), (e[1].Attr1, e[1].Real(1), e[1].Attr3, e[1].Real(3), e[1].Unscaled, e[1].Real(2)));
        Assert.Equal(((short)3450, 345f), (e[2].Attr1, e[2].Real(1)));
        Assert.Equal(((short)100, 10f, 1f), (e[3].Attr1, e[3].Real(1), e[3].Real(2)));
        Assert.Equal(((short)40, 4f), (e[4].Attr1, e[4].Real(1)));
        Assert.Equal(44f, e[5].Real(1));
        Assert.Equal(((short)0, (byte)0), (e[6].Attr1, e[6].Attr2));
        Assert.Equal(((short)32, (byte)255), (e[7].Attr1, e[7].Attr2)); // light attributes have scale 1
        Assert.Equal(1, map.EntitiesNotConverted);
        Assert.Contains(map.Notes, n => n.Contains("too large to convert"));

        var v8 = Read(new CgzTestWriter { Version = 8 }.Entity(1, 1, 1, 15, -2, 3, 4, 60).Entity(1, 1, 1, 7).FillSolid()).Entities;
        Assert.Equal((CubeEntityKind.Clip, (short)-20, -2f, 3f, 4f, (byte)60, 60f), (v8[0].Kind, v8[0].Attr1, v8[0].Real(1), v8[0].Real(2), v8[0].Real(3), v8[0].Attr4, v8[0].Real(4)));
        Assert.Equal(CubeEntityKind.Helmet, v8[1].Kind);
    }

    [Fact]
    public void Version_10_entities_carry_seven_scaled_attributes()
    {
        var e = Read(new CgzTestWriter { Version = 10 }
            .Entity(5, 6, 7, 10, 1050, 2, 20, 0, -400, -15)
            .Entity(5, 6, 7, 15, 5, 10, 15, 20, 0, 40, 3)
            .Entity(5, 6, 7, 1, -5, 0)
            .Entity(5, 6, 7, 1, 40, 0)
            .Entity(5, 6, 7, 17)
            .FillSolid()).Entities;
        Assert.Equal((105f, 2f, 4f, -40f, (sbyte)-15, -15f), (e[0].Real(1), e[0].Real(2), e[0].Real(3), e[0].Real(5), e[0].Attr6, e[0].Real(6)));
        Assert.Equal((0.5f, 2f, 3f, 4f, 4f, 3), (e[1].Real(1), e[1].Real(2), e[1].Real(3), e[1].Real(4), e[1].Real(6), e[1].Attr(7)));
        Assert.Equal(((short)-5, (byte)0), (e[2].Attr1, e[2].Attr2)); // negative radius: no fix-ups
        Assert.Equal(((short)32, (byte)255), (e[3].Attr1, e[3].Attr2));
        Assert.Equal(CubeEntityKind.Dummy, e[4].Kind);
    }

    [Fact]
    public void Bad_headers_and_counts_are_refused_with_a_message()
    {
        void Refused(byte[] raw, string text) => Assert.Contains(text, Assert.Throws<AssetFormatException>(() => CgzReader.ReadInflated(raw, "x.cgz")).Message);

        Refused("NOPE"u8.ToArray().Concat(new byte[1000]).ToArray(), "not a Cube 1 or AssaultCube map");
        Refused(new byte[10], "too short");
        Refused(new CgzTestWriter { Version = 11 }.FillSolid().Inflated(), "newer than any Cairn reads");
        Refused(new CgzTestWriter { Version = 0 }.FillSolid().Inflated(), "map version is 0");
        Refused(new CgzTestWriter { SizeFactor = 5 }.FillSolid().Inflated(), "grid size factor is 5");
        Refused(new CgzTestWriter { SizeFactor = 12 }.Inflated(), "grid size factor is 12");
        Refused(new CgzTestWriter { EntityCountOverride = 70000 }.FillSolid().Inflated(), "70000 entities");
        Refused(new CgzTestWriter { EntityCountOverride = -1 }.FillSolid().Inflated(), "-1 entities");
        Refused(new CgzTestWriter { EntityCountOverride = 9000 }.FillSolid().Inflated(), "do not fit");
        Refused(new CgzTestWriter { Version = 10, HeaderSizeOverride = 100000 }.FillSolid().Inflated(), "beyond the end");
        Refused(new CgzTestWriter().RawCubes(255, 3).Inflated(), "starts with a run");
        Refused(new CgzTestWriter().RawCubes(254, 0, 0).Inflated(), "starts with a copy");
        var full = new CgzTestWriter().Solid(1);
        while (full.Cubes < 4095) full.Run(Math.Min(255, 4095 - full.Cubes));
        Refused(full.Run(5).Inflated(), "passes the end of the grid");
        Refused(new CgzTestWriter().Solid(1).RawCubes(6).Inflated(), "record code 6");
        Refused(new CgzTestWriter().Solid(1).Inflated(), "the grid ends early");
        Refused(new CgzTestWriter { Version = 4 }.Inflated()[..950], "header ends early");
        Assert.Contains("not a gzip", Assert.Throws<AssetFormatException>(() => CgzReader.Read(new CgzTestWriter().FillSolid().Inflated(), "x.cgz")).Message);
    }

    [Fact]
    public void Every_truncation_is_refused_as_damaged()
    {
        var raw = new CgzTestWriter { Version = 10 }.Vantage(1, 2, 3, 4, 5).Config("texture 0 a.jpg").MapInfo("l", "c")
            .Entity(1, 2, 3, 2).Solid(3).Open(4, 0, 9, 1, 2, 3).Run(4).FillSolid().Inflated();
        Assert.Equal(0, CgzReader.ReadInflated(raw, "x.cgz").TrailingBytes);
        for (int n = 0; n < raw.Length; n++)
        {
            var e = Assert.Throws<AssetFormatException>(() => CgzReader.ReadInflated(raw[..n], "x.cgz"));
            Assert.Contains("x.cgz", e.Message);
        }
        Assert.Equal(3, CgzReader.ReadInflated([.. raw, 1, 2, 3], "x.cgz").TrailingBytes);
    }

    [Fact]
    public void Random_damage_only_ever_throws_a_format_error()
    {
        var raw = new CgzTestWriter { Version = 10 }.Vantage(1, 2, 3, 4, 5).Config("texture 0 a.jpg").MapInfo("l", "c")
            .Entity(1, 2, 3, 2).Entity(1, 2, 3, 10, 5, 1, 1, 1, 1, 1, 1).Solid(3).Open(4, 0, 9, 1, 2, 3).Run(4).Open(2, 0, 9, 1, 2, 3, 8).FillSolid().Inflated();
        var random = new Random(4321);
        for (int i = 0; i < 3000; i++)
        {
            var copy = (byte[])raw.Clone();
            for (int k = random.Next(1, 4); k > 0; k--) copy[random.Next(copy.Length)] = (byte)random.Next(256);
            try
            {
                CgzReader.ReadInflated(copy, "x.cgz");
            }
            catch (AssetFormatException)
            {
            }
        }
    }
}
