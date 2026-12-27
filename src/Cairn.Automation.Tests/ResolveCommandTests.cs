using System.Globalization;
using Cairn.Lvl.Tests;

namespace Cairn.Automation.Tests;

public sealed class ResolveCommandTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    private JsonObject Resolve(params string[] args)
    {
        var run = _bench.Run(["resolve", .. args, "--json"]);
        Assert.True(run.Output.Length > 0, run.Error);
        return run.Json;
    }

    private static string? Archive(JsonNode? place) => (string?)place!["archive"] is { } path ? Path.GetFileName(path) : null;

    private static JsonObject[] Copies(JsonObject json) => [.. json["copies"]!.AsArray().Select(c => c!.AsObject())];

    [Fact]
    public void A_file_in_one_packfile_is_found_there()
    {
        _bench.Packfile("game/maps1.vpp", ("rock02.tga", [1, 2, 3]));
        var json = Resolve("rock02.tga");
        Assert.True((bool)json["found"]!);
        Assert.Equal(("maps1.vpp", "maps1.vpp", true), (Archive(json["game"]), Archive(json["cairn"]), (bool)json["same"]!));
        Assert.Equal(3, (long)json["game"]!["size"]!);
        Assert.True((bool)Assert.Single(Copies(json))["usedByGame"]!);
    }

    [Fact]
    public void A_file_nobody_has_is_not_found()
    {
        _bench.Packfile("game/maps1.vpp", ("rock02.tga", [1]));
        var run = _bench.Run("resolve", "nothing.tga", "--json");
        Assert.Equal(1, run.ExitCode);
        Assert.False((bool)run.Json["found"]!);
        Assert.Empty(Copies(run.Json));
        Assert.Contains("No packfile", (string)run.Json["game"]!["why"]!, StringComparison.Ordinal);
    }

    [Fact]
    public void Of_two_level_packfiles_the_game_uses_the_last()
    {
        _bench.Packfile("game/user_maps/multi/a.vpp", ("x.tga", "a"u8.ToArray()));
        _bench.Packfile("game/user_maps/multi/b.vpp", ("x.tga", "bb"u8.ToArray()));
        var json = Resolve("x.tga");
        Assert.Equal(("b.vpp", "b.vpp", true), (Archive(json["game"]), Archive(json["cairn"]), (bool)json["same"]!));
        var hidden = Copies(json).Single(c => !(bool)c["usedByGame"]!);
        Assert.Equal("a.vpp", Archive(hidden));
        Assert.Contains("b.vpp is loaded later", (string)hidden["why"]!, StringComparison.Ordinal);
    }

    [Fact]
    public void A_level_packfile_does_not_replace_a_file_of_the_game()
    {
        _bench.Packfile("game/maps2.vpp", ("x.tga", [1]));
        _bench.Packfile("game/user_maps/multi/a.vpp", ("x.tga", [2, 2]));
        var json = Resolve("x.tga");
        Assert.Equal("maps2.vpp", Archive(json["game"]));
        Assert.Contains("may not replace", (string)Copies(json).Single(c => !(bool)c["usedByGame"]!)["why"]!, StringComparison.Ordinal);
    }

    [Fact]
    public void A_client_mod_replaces_a_file_of_the_game_but_not_every_table()
    {
        _bench.Packfile("game/tables.vpp", ("x.tga", [1]), ("weapons.tbl", [1]), ("hud.tbl", [1]));
        _bench.Packfile("game/client_mods/mod.vpp", ("x.tga", [2]), ("weapons.tbl", [2]), ("hud.tbl", [2]));
        Assert.Equal("mod.vpp", Archive(Resolve("x.tga")["game"]));
        Assert.Equal("tables.vpp", Archive(Resolve("weapons.tbl")["game"]));
        Assert.Equal("mod.vpp", Archive(Resolve("hud.tbl")["game"]));
    }

    [Fact]
    public void Of_a_name_repeated_in_one_packfile_the_game_uses_the_last_entry()
    {
        _bench.Packfile("game/maps1.vpp", ("rock.tga", "A"u8.ToArray()), ("other.tga", [0]), ("ROCK.TGA", "BB"u8.ToArray()));
        var json = Resolve("rock.tga");
        Assert.Equal((2L, 2L, true), ((long)json["game"]!["size"]!, (long)json["cairn"]!["size"]!, (bool)json["same"]!));
        Assert.Equal(2, Copies(json).Length);
        Assert.Contains("a later entry of the same packfile", (string)Copies(json).Single(c => !(bool)c["usedByGame"]!)["why"]!, StringComparison.Ordinal);
    }

    [Fact]
    public void A_packfile_the_game_does_not_load_does_not_hide_one_it_loads()
    {
        _bench.Packfile("game/maps1 - copy.vpp", ("x.tga", [1, 1]), ("only.tga", [1]));
        _bench.Packfile("game/maps1.vpp", ("x.tga", [1]));
        var json = Resolve("x.tga");
        Assert.Equal(("maps1.vpp", "maps1.vpp", true), (Archive(json["game"]), Archive(json["cairn"]), (bool)json["same"]!));

        // alone it is still found, and the answer says the game does not have it
        var only = Resolve("only.tga");
        Assert.Null(only["game"]!["file"]);
        Assert.Equal(("maps1 - copy.vpp", false), (Archive(only["cairn"]), (bool)only["same"]!));
    }

    [Fact]
    public void What_still_differs_from_the_game_is_reported()
    {
        _bench.Packfile("game/tables.vpp", ("x.tga", [1]), ("rock.tga", [1]));
        _bench.Packfile("game/client_mods/mod.vpp", ("x.tga", [2, 2]));
        _bench.Packfile("game/user_maps/multi/a.vpp", ("rock.dds", [2, 2]));
        var mod = Resolve("x.tga");
        Assert.Equal(("mod.vpp", "tables.vpp", false), (Archive(mod["game"]), Archive(mod["cairn"]), (bool)mod["same"]!));
        Assert.Contains(mod["notes"]!.AsArray(), n => ((string)n!).Contains("client_mods", StringComparison.Ordinal));
        var sibling = Resolve("rock.tga");
        Assert.Equal(("rock.tga", "rock.dds", false), ((string)sibling["game"]!["file"]!, (string)sibling["cairn"]!["file"]!, (bool)sibling["same"]!));
    }

    [Fact]
    public void An_install_of_another_language_loads_that_languages_packfiles_only()
    {
        _bench.Packfile("game/maps_gr.vpp", ("x.tga", [1]));
        _bench.Packfile("game/maps_en.vpp", ("x.tga", [2, 2]));
        var json = Resolve("x.tga");
        Assert.Equal(("maps_gr.vpp", "maps_gr.vpp", true), (Archive(json["game"]), Archive(json["cairn"]), (bool)json["same"]!));
    }

    [Fact]
    public void A_loose_file_is_shown_but_never_the_games()
    {
        _bench.Packfile("game/maps1.vpp", ("rock.tga", [1, 1]));
        string loose = _bench.Write("work/rock.tga", [9]);
        var json = Resolve("rock.tga", "--from", _bench.File("work"));
        Assert.Equal("maps1.vpp", Archive(json["game"]));
        Assert.Equal(Path.GetFileName(loose), Path.GetFileName((string)json["cairn"]!["path"]!));
        Assert.Contains("loose file", (string)Copies(json).Single(c => c["path"] is not null)["why"]!, StringComparison.Ordinal);
        Assert.Contains("only from packfiles", (string)json["notes"]!.AsArray()[0]!, StringComparison.Ordinal);

        // alone, it is something Cairn finds and the game does not
        _bench.Write("work/only.tga", [9]);
        var only = Resolve("only.tga", "--from", _bench.File("work"));
        Assert.Null(only["game"]!["file"]);
        Assert.True((bool)only["found"]!);
    }

    [Fact]
    public void A_level_hidden_by_a_packfile_is_reported()
    {
        byte[] level = RflReaderTests.StockLevel(0xC8);
        string path = _bench.Write("work/dm-test.rfl", level);
        // a game folder without a packfile says as little as none
        Assert.Equal("unknown", (string)Resolve(path)["level"]!["hidden"]!);
        _bench.Packfile("game/maps1.vpp", ("rock.tga", [1]));
        Assert.False((bool)Resolve(path)["level"]!["hidden"]!);

        _bench.Packfile("game/user_maps/multi/old.vpp", ("dm-test.rfl", [.. level, 0]));
        var hidden = Resolve(path);
        Assert.True((bool)hidden["level"]!["hidden"]!);
        Assert.EndsWith("old.vpp", (string)hidden["level"]!["hiddenBy"]!, StringComparison.Ordinal);

        _bench.Packfile("game/user_maps/multi/old.vpp", ("dm-test.rfl", level));
        var same = Resolve(path);
        Assert.False((bool)same["level"]!["hidden"]!);
        Assert.True((bool)Copies(same).Single(c => c["archive"] is not null)["sameContentAsLevel"]!);
    }

    /// <summary>Runs <c>resolve</c> with no game folder at all.</summary>
    private CliRun WithoutGame(params string[] args) => Workbench.Cli(["resolve", .. args, "--settings", _bench.SettingsPath]);

    [Fact]
    public void Without_a_game_folder_nothing_is_said_about_the_games_files()
    {
        var run = WithoutGame("weapons.tbl", "--json");
        Assert.Equal(ExitCodes.FileError, run.ExitCode);
        Assert.Equal(("unknown", "unknown"), ((string)run.Json["found"]!, (string)run.Json["same"]!));
        Assert.Contains("nothing can be said about the game's files", (string)run.Json["game"]!["why"]!, StringComparison.Ordinal);
        Assert.Contains("--game-dir", WithoutGame("weapons.tbl").Output);

        // what the search folders hold is still reported
        _bench.Write("work/loose.tga", [1]);
        _bench.Packfile("work/mod.vpp", ("packed.tga", [1]));
        var loose = WithoutGame("loose.tga", "--search", _bench.File("work"), "--json");
        Assert.Equal((ExitCodes.Success, true), (loose.ExitCode, (bool)loose.Json["found"]!));
        Assert.EndsWith("loose.tga", (string)loose.Json["cairn"]!["path"]!, StringComparison.Ordinal);
        var packed = WithoutGame("packed.tga", "--search", _bench.File("work"), "--json");
        Assert.Equal(ExitCodes.Success, packed.ExitCode);
        Assert.Equal("unknown", (string)Assert.Single(Copies(packed.Json))["usedByGame"]!);

        // a known game that lacks the file is another answer
        _bench.Packfile("game/maps1.vpp", ("rock.tga", [1]));
        var known = _bench.Run("resolve", "weapons.tbl", "--json");
        Assert.Equal((ExitCodes.Failed, false), (known.ExitCode, (bool)known.Json["found"]!));
    }

    [Fact]
    public void A_mod_is_loaded_last_and_only_when_it_is_named()
    {
        _bench.Packfile("game/tables.vpp", ("weapons.tbl", [1]), ("x.tga", [1]));
        _bench.Packfile("game/client_mods/c.vpp", ("x.tga", [2, 2]));
        _bench.Packfile("game/mods/mymod/m.vpp", ("weapons.tbl", [3, 3, 3]), ("x.tga", [3, 3, 3]), ("new.tga", [3]));
        Assert.Equal("tables.vpp", Archive(Resolve("weapons.tbl")["game"]));
        Assert.Equal("c.vpp", Archive(Resolve("x.tga")["game"]));

        // the search folders lead to it, and the reason names the way to include it
        string mods = _bench.File("game/mods");
        var other = Copies(Resolve("weapons.tbl", "--search", Path.Combine(mods, "mymod"))).Single(c => Archive(c) == "m.vpp");
        Assert.Contains("loaded only when the game runs with this mod (--mod mymod to include it)", (string)other["why"]!, StringComparison.Ordinal);

        foreach (string name in (string[])["weapons.tbl", "x.tga"])
        {
            var json = Resolve(name, "--mod", "mymod");
            Assert.Equal(("m.vpp", "m.vpp", true), (Archive(json["game"]), Archive(json["cairn"]), (bool)json["same"]!));
            // x.tga is replaced by the client mod's copy before that
            Assert.Contains($"{(name == "x.tga" ? "c" : "m")}.vpp is loaded later", (string)Copies(json).First(c => Archive(c) == "tables.vpp")["why"]!, StringComparison.Ordinal);
        }
        Assert.Equal(ExitCodes.Failed, _bench.Run("resolve", "new.tga").ExitCode);
        Assert.Equal(ExitCodes.Success, _bench.Run("resolve", "new.tga", "--mod", "MyMod").ExitCode);

        // check looks the names up the same way
        string atx = _bench.Write("a.atx", "[[frame]]\nfile = \"new.tga\"\n"u8.ToArray());
        string[] check = ["check", atx, "--codes", "ATX010", "--json"];
        Assert.Single(_bench.Run(check).Json["findings"]!.AsArray());
        Assert.Empty(_bench.Run([.. check, "--mod", "mymod"]).Json["findings"]!.AsArray());
    }

    [Theory]
    [InlineData("none", ExitCodes.FileError)]
    [InlineData("../mods/mymod", ExitCodes.BadCommandLine)]
    [InlineData("mymod/sub", ExitCodes.BadCommandLine)]
    [InlineData("..", ExitCodes.BadCommandLine)]
    public void A_mod_that_is_not_there_is_refused(string mod, int exitCode)
    {
        _bench.Packfile("game/mods/mymod/m.vpp", ("x.tga", [1]));
        Assert.Equal(exitCode, _bench.Run("resolve", "x.tga", "--mod", mod).ExitCode);
        Assert.Equal(exitCode, WithoutGame("x.tga", "--mod", mod).ExitCode);
    }

    [Fact]
    public void Mistakes_are_named()
    {
        Assert.Equal(4, _bench.Run("resolve", _bench.File("none/missing.rfl")).ExitCode);
        Assert.Equal(4, _bench.Run("resolve", "a.tga", "--from", _bench.File("none")).ExitCode);
        Assert.Equal(2, _bench.Run("resolve").ExitCode);
    }

    [Fact]
    public void A_damaged_packfile_does_not_stop_the_answer()
    {
        _bench.Write("game/maps1.vpp", [1, 2, 3, 4]);
        _bench.Packfile("game/maps2.vpp", ("rock.tga", [1]));
        Assert.Equal("maps2.vpp", Archive(Resolve("rock.tga")["game"]));
    }

    [Fact]
    public void Output_is_the_same_in_every_culture()
    {
        _bench.Packfile("game/maps1.vpp", ("rock.tga", new byte[12345]), ("ROCK.TGA", new byte[2345]));
        foreach (string[] args in (string[][])[["resolve", "rock.tga", "--json"], ["resolve", "rock.tga"]])
        {
            var english = InCulture("en-US", () => _bench.Run(args));
            Assert.Equal(0, english.ExitCode);
            Assert.Equal(english, InCulture("de-DE", () => _bench.Run(args)));
        }
    }

    private static T InCulture<T>(string culture, Func<T> run)
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            return run();
        }
        finally { CultureInfo.CurrentCulture = saved; }
    }
}
