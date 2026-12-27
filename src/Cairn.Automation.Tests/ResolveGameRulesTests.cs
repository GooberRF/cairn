namespace Cairn.Automation.Tests;

/// <summary>What <c>resolve</c> says the game does, against what Alpine Faction does.</summary>
public sealed class ResolveGameRulesTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    // Expected: a packfile whose full path is longer than 127 characters is not one the game loads, since Alpine Faction's
    // vpackfile.cpp refuses it.
    [Fact]
    public void A_packfile_with_too_long_a_path_is_not_one_the_game_loads()
    {
        string game = "long";
        while (_bench.File(game).Length + @"\user_maps\multi\map.vpp".Length <= 130) game = Path.Combine(game, "aaaaaaaaaaaaaaa");
        byte[] image = Samples.Read("atx", "hazard_strip_00.tga");
        string near = _bench.Packfile("game/user_maps/multi/map.vpp", ("a.tga", image)), far = _bench.Packfile(Path.Combine(game, "user_maps", "multi", "map.vpp"), ("a.tga", image));
        Assert.True(near.Length <= 127 && far.Length > 127, $"{near.Length} and {far.Length}");

        JsonObject Resolve(string folder) => Workbench.Cli(["resolve", "a.tga", "--json", "--settings", _bench.SettingsPath, "--game-dir", _bench.File(folder)]).Json;
        Assert.Equal("a.tga", Resolve("game")["game"]!["file"]?.ToString());
        Assert.Null(Resolve(game)["game"]!["file"]);
    }

    // Expected: the answer says what it did not look at, as it does for mods\<name> ("not looked at here"). Alpine Faction's
    // own packfile is listed as loaded, but its content is known only when its folder is a search folder.
    [Fact]
    public void An_alpine_packfile_that_was_not_found_is_said_to_be_missing_from_the_answer()
    {
        _bench.Packfile("game/tables.vpp", ("weapons.tbl", Samples.Read("tbl", "weapons.tbl")));
        var json = _bench.Run("resolve", "af_client.tbl", "--json").Json;
        Assert.Contains(json["gameLoadOrder"]!.AsArray(), l => l!.ToString().Contains("alpinefaction.vpp", StringComparison.Ordinal));
        string[] said = [json["game"]!["why"]!.ToString(), .. json["notes"]!.AsArray().Select(n => n!.ToString())];
        Assert.Contains(said, s => s.Contains("alpinefaction.vpp", StringComparison.OrdinalIgnoreCase));
    }
}
