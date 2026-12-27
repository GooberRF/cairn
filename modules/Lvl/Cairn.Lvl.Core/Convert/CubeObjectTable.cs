using Cairn.Lvl.Model;

namespace Cairn.Lvl.Conversion;

/// <summary>What a Cube-engine entity becomes in a Red Faction group file.</summary>
public enum CubeObjectTarget
{
    /// <summary>Not converted (the row says why).</summary>
    NotConverted,
    /// <summary>A light.</summary>
    Light,
    /// <summary>Turns the light it belongs to into a spot light.</summary>
    SpotLight,
    /// <summary>A multiplayer respawn point.</summary>
    RespawnPoint,
    /// <summary>An item (items.tbl class).</summary>
    Item,
    /// <summary>A capture-the-flag flag (the red or blue flag item, by team).</summary>
    CtfFlag,
    /// <summary>A push region with the jump pad and mass independent flags.</summary>
    JumpPad,
    /// <summary>A map model: kept with the conversion's result for the map model step; not placed here.</summary>
    MapModel,
    /// <summary>A teleport: a trigger linked to its destination's event, and its model as a spinning mesh.</summary>
    Teleport,
    /// <summary>A teleport destination: an <c>AF_Teleport_Player</c> event, when a teleport uses it.</summary>
    TeleDest,
}

/// <summary>One row of <see cref="CubeObjectTable"/>.</summary>
/// <param name="Game">The game.</param>
/// <param name="Kind">The entity kind.</param>
/// <param name="Target">What it becomes.</param>
/// <param name="ClassName">Items: the Red Faction class name; else empty.</param>
/// <param name="Count">Items: what the item gives (items.tbl's count).</param>
/// <param name="RespawnTime">Items: seconds to respawn (items.tbl's), -1 for none.</param>
/// <param name="Exact">True when the Red Faction object does what the entity does; false when it is the nearest counterpart.</param>
/// <param name="Note">For the report: how it is mapped, or why it is not.</param>
public sealed record CubeObjectRow(CubeGame Game, CubeEntityKind Kind, CubeObjectTarget Target, string ClassName, int Count, int RespawnTime, bool Exact, string Note);

/// <summary>
/// What each Cube-engine game's entities become in Red Faction: lights, player starts as multiplayer respawn points,
/// flags as capture-the-flag flags, pickups as the nearest Red Faction item, jump pads as push regions, teleporters as
/// triggers linked to Alpine teleport events. Each row says
/// whether the counterpart is exact or approximate; kinds with no row are not converted. Rows for Sauerbraten,
/// Tesseract, Cube 1 and AssaultCube.
/// </summary>
public static class CubeObjectTable
{
    private const string TeleportNote = "a trigger where the game touches it, linked to its destination's AF_Teleport_Player event; its model as a spinning mesh";
    private const string TeleDestNote = "an AF_Teleport_Player event where the player arrives, facing the destination's way";
    private const string MapModelNote = "map models are placed by the map model step, not as objects here";

    private static CubeObjectRow Item(CubeGame g, CubeEntityKind k, string cls, int count, int respawn, string note) =>
        new(g, k, CubeObjectTarget.Item, cls, count, respawn, false, note);

    private static CubeObjectRow Not(CubeGame g, CubeEntityKind k, string why) => new(g, k, CubeObjectTarget.NotConverted, "", 0, 0, false, why);

    private static IEnumerable<CubeObjectRow> Octree(CubeGame g)
    {
        yield return new(g, CubeEntityKind.Light, CubeObjectTarget.Light, "", 0, 0, false, "range from the radius at the map's scale; the falloff differs");
        yield return new(g, CubeEntityKind.SpotLight, CubeObjectTarget.SpotLight, "", 0, 0, false, "makes the nearest light within 100 units a spot light pointing at it");
        yield return new(g, CubeEntityKind.PlayerStart, CubeObjectTarget.RespawnPoint, "", 0, 0, true, "team 1 blue, team 2 red, else both teams");
        yield return new(g, CubeEntityKind.Flag, CubeObjectTarget.CtfFlag, "", 1, -1, true, "team 1 the blue flag, team 2 the red flag");
        yield return new(g, CubeEntityKind.JumpPad, CubeObjectTarget.JumpPad, "", 0, 0, false, "launch speed rescaled for Red Faction's gravity");
        yield return new(g, CubeEntityKind.MapModel, CubeObjectTarget.MapModel, "", 0, 0, false, MapModelNote);
        yield return new(g, CubeEntityKind.Teleport, CubeObjectTarget.Teleport, "", 0, 0, false, TeleportNote);
        yield return new(g, CubeEntityKind.TeleDest, CubeObjectTarget.TeleDest, "", 0, 0, false, TeleDestNote);
        yield return Not(g, CubeEntityKind.Sound, "map sounds have no counterpart, and the sound files are the game's");
        yield return Not(g, CubeEntityKind.Particles, "particle effects have no counterpart");
        yield return Not(g, CubeEntityKind.EnvMap, "environment map probes have no counterpart");
    }

    private static readonly CubeObjectRow[] AllRows =
    [
        .. Octree(CubeGame.Sauerbraten),
        Item(CubeGame.Sauerbraten, CubeEntityKind.Shells, "10gauge_ammo", 8, 20, "shotgun shells"),
        Item(CubeGame.Sauerbraten, CubeEntityKind.Bullets, "5.56mm_ammo", 42, 20, "chaingun bullets as assault rifle rounds"),
        Item(CubeGame.Sauerbraten, CubeEntityKind.Rockets, "rocket_launcher_ammo", 6, 20, "rockets"),
        Item(CubeGame.Sauerbraten, CubeEntityKind.RifleRounds, ".50cal_ammo", 6, 20, "rifle rounds as sniper rifle rounds"),
        Item(CubeGame.Sauerbraten, CubeEntityKind.Grenades, "grenades", 3, 20, "grenade launcher grenades as hand grenades"),
        Item(CubeGame.Sauerbraten, CubeEntityKind.Cartridges, "12mm_ammo", 32, 20, "pistol cartridges"),
        Item(CubeGame.Sauerbraten, CubeEntityKind.Health, "Medical Kit", 25, 20, "health"),
        Item(CubeGame.Sauerbraten, CubeEntityKind.HealthBoost, "Multi Super Health", 10, 60, "health boost"),
        Item(CubeGame.Sauerbraten, CubeEntityKind.GreenArmour, "Suit Repair", 25, 20, "green armour"),
        Item(CubeGame.Sauerbraten, CubeEntityKind.YellowArmour, "Multi Super Armor", 10, 60, "yellow armour"),
        Item(CubeGame.Sauerbraten, CubeEntityKind.QuadDamage, "Multi Damage Amplifier", 30, 90, "quad damage"),
        Not(CubeGame.Sauerbraten, CubeEntityKind.Monster, "monsters have no counterpart"),
        Not(CubeGame.Sauerbraten, CubeEntityKind.Carrot, "single-player triggers have no counterpart"),
        Not(CubeGame.Sauerbraten, CubeEntityKind.Base, "capture bases have no counterpart"),
        Not(CubeGame.Sauerbraten, CubeEntityKind.RespawnPoint, "single-player checkpoints have no counterpart"),
        Not(CubeGame.Sauerbraten, CubeEntityKind.Box, "physics boxes have no counterpart"),
        Not(CubeGame.Sauerbraten, CubeEntityKind.Barrel, "barrels have no counterpart"),
        Not(CubeGame.Sauerbraten, CubeEntityKind.Platform, "moving platforms have no counterpart"),
        Not(CubeGame.Sauerbraten, CubeEntityKind.Elevator, "elevators have no counterpart"),
        .. Octree(CubeGame.Tesseract),
        Not(CubeGame.Tesseract, CubeEntityKind.Decal, "decals are not converted"),
        .. Grid(CubeGame.Cube1),
        new(CubeGame.Cube1, CubeEntityKind.JumpPad, CubeObjectTarget.JumpPad, "", 0, 0, false, "launch speed rescaled for Red Faction's gravity"),
        Item(CubeGame.Cube1, CubeEntityKind.Shells, "10gauge_ammo", 8, 20, "shotgun shells"),
        Item(CubeGame.Cube1, CubeEntityKind.Bullets, "5.56mm_ammo", 42, 20, "chaingun bullets as assault rifle rounds"),
        Item(CubeGame.Cube1, CubeEntityKind.Rockets, "rocket_launcher_ammo", 6, 20, "rockets"),
        Item(CubeGame.Cube1, CubeEntityKind.RifleRounds, ".50cal_ammo", 6, 20, "rifle rounds as sniper rifle rounds"),
        Item(CubeGame.Cube1, CubeEntityKind.Health, "Medical Kit", 25, 20, "health"),
        Item(CubeGame.Cube1, CubeEntityKind.HealthBoost, "Multi Super Health", 10, 60, "health boost"),
        Item(CubeGame.Cube1, CubeEntityKind.GreenArmour, "Suit Repair", 25, 20, "green armour"),
        Item(CubeGame.Cube1, CubeEntityKind.YellowArmour, "Multi Super Armor", 10, 60, "yellow armour"),
        Item(CubeGame.Cube1, CubeEntityKind.QuadDamage, "Multi Damage Amplifier", 30, 90, "quad damage"),
        new(CubeGame.Cube1, CubeEntityKind.Teleport, CubeObjectTarget.Teleport, "", 0, 0, false, TeleportNote),
        new(CubeGame.Cube1, CubeEntityKind.TeleDest, CubeObjectTarget.TeleDest, "", 0, 0, false, TeleDestNote),
        Not(CubeGame.Cube1, CubeEntityKind.Monster, "monsters have no counterpart"),
        Not(CubeGame.Cube1, CubeEntityKind.Carrot, "triggers have no counterpart (their doors are built closed)"),
        .. Grid(CubeGame.AssaultCube),
        new(CubeGame.AssaultCube, CubeEntityKind.Flag, CubeObjectTarget.CtfFlag, "", 1, -1, true, "team 0 (CLA) the red flag, team 1 (RVSF) the blue flag"),
        Item(CubeGame.AssaultCube, CubeEntityKind.Clips, "12mm_ammo", 32, 20, "pistol clips"),
        Item(CubeGame.AssaultCube, CubeEntityKind.Ammo, "5.56mm_ammo", 42, 20, "ammunition boxes as assault rifle rounds"),
        Item(CubeGame.AssaultCube, CubeEntityKind.Grenades, "grenades", 3, 20, "grenades"),
        Item(CubeGame.AssaultCube, CubeEntityKind.Health, "Medical Kit", 25, 20, "health"),
        Item(CubeGame.AssaultCube, CubeEntityKind.Helmet, "Suit Repair", 25, 20, "helmets as armour"),
        Item(CubeGame.AssaultCube, CubeEntityKind.Armour, "Suit Repair", 25, 20, "armour"),
        Item(CubeGame.AssaultCube, CubeEntityKind.Akimbo, "12mm_ammo", 32, 20, "akimbo pistols as pistol ammunition"),
        Not(CubeGame.AssaultCube, CubeEntityKind.Ladder, "ladders are not converted"),
        Not(CubeGame.AssaultCube, CubeEntityKind.Clip, "clip boxes are not converted"),
        Not(CubeGame.AssaultCube, CubeEntityKind.PlayerClip, "player clip boxes are not converted"),
        Not(CubeGame.AssaultCube, CubeEntityKind.Sound, "map sounds have no counterpart, and the sound files are the game's"),
        Not(CubeGame.AssaultCube, CubeEntityKind.Carrot, "triggers have no use in AssaultCube"),
    ];

    /// <summary>The rows Cube 1 and AssaultCube share (their lights carry a radius and a brightness or colour; their player starts a yaw).</summary>
    private static IEnumerable<CubeObjectRow> Grid(CubeGame g)
    {
        yield return new(g, CubeEntityKind.Light, CubeObjectTarget.Light, "", 0, 0, false, "range from the radius at the map's scale; the falloff differs");
        yield return new(g, CubeEntityKind.PlayerStart, CubeObjectTarget.RespawnPoint, "", 0, 0, true,
            g == CubeGame.AssaultCube ? "team 0 (CLA) red, team 1 (RVSF) blue, else both teams" : "both teams");
        yield return new(g, CubeEntityKind.MapModel, CubeObjectTarget.MapModel, "", 0, 0, false, MapModelNote);
    }

    /// <summary>Every row, in table order.</summary>
    public static IReadOnlyList<CubeObjectRow> Rows => AllRows;

    /// <summary>The row of a game's entity kind, or null when the kind has none (not converted).</summary>
    public static CubeObjectRow? Find(CubeGame game, CubeEntityKind kind)
    {
        foreach (var row in AllRows)
            if (row.Game == game && row.Kind == kind) return row;
        return null;
    }
}
