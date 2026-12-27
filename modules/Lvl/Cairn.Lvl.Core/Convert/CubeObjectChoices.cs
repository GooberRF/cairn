using Cairn.Lvl.Model;

namespace Cairn.Lvl.Conversion;

/// <summary>The kinds of objects a Cube engine map's conversion can carry, as they are offered to the user.</summary>
[Flags]
public enum CubeObjectKinds
{
    None = 0,
    /// <summary>Lights and spot lights.</summary>
    Lights = 0x1,
    /// <summary>Pickups and capture-the-flag flags.</summary>
    ItemsAndFlags = 0x2,
    /// <summary>Player starts.</summary>
    SpawnPoints = 0x4,
    /// <summary>Jump pads.</summary>
    JumpPads = 0x8,
    /// <summary>Teleports and their destinations.</summary>
    Teleporters = 0x10,
    /// <summary>Map models.</summary>
    MapModels = 0x20,
}

/// <summary>One kind of object offered.</summary>
/// <param name="Kind">The kind.</param>
/// <param name="Objects">The flags of <see cref="CubeConvertOptions.Objects"/> that carry it.</param>
/// <param name="Title">What it is called.</param>
/// <param name="Description">What becomes of it.</param>
/// <param name="Targets">What the rows of <see cref="CubeObjectTable"/> for it make.</param>
public sealed record CubeObjectChoice(CubeObjectKinds Kind, LvlObjectKinds Objects, string Title, string Description, ImmutableArray<CubeObjectTarget> Targets);

/// <summary>The kinds of objects offered for each Cube engine game, and what they are in <see cref="CubeConvertOptions.Objects"/>.</summary>
public static class CubeObjectChoices
{
    /// <summary>Every kind, in the order shown.</summary>
    public static ImmutableArray<CubeObjectChoice> All { get; } =
    [
        new(CubeObjectKinds.Lights, LvlObjectKinds.Lights, "Lights", "The map's lights (and spot lights) as Red Faction lights", [CubeObjectTarget.Light, CubeObjectTarget.SpotLight]),
        new(CubeObjectKinds.ItemsAndFlags, LvlObjectKinds.Items, "Items and flags", "Pickups as the nearest Red Faction items, and capture-the-flag flags", [CubeObjectTarget.Item, CubeObjectTarget.CtfFlag]),
        new(CubeObjectKinds.SpawnPoints, LvlObjectKinds.Spawns, "Spawn points", "Player starts as multiplayer respawn points, by team", [CubeObjectTarget.RespawnPoint]),
        new(CubeObjectKinds.JumpPads, LvlObjectKinds.Regions, "Jump pads", "Jump pads as push regions", [CubeObjectTarget.JumpPad]),
        new(CubeObjectKinds.Teleporters, CubeConvertOptions.TeleporterKinds, "Teleporters", "Each teleport as a trigger linked to an Alpine AF_Teleport_Player event at its destination; with Map models also its model, as a spinning .vfx on an Alpine mesh object", [CubeObjectTarget.Teleport]),
        new(CubeObjectKinds.MapModels, LvlObjectKinds.AlpineMeshes, "Map models", "Map models as Alpine static meshes, each model written beside the group file as a .v3m with its skins (and the teleporters' models, when teleporters are carried)", [CubeObjectTarget.MapModel]),
    ];

    /// <summary>Only the kinds a game's maps have (AssaultCube has no jump pads or teleporters).</summary>
    public static IEnumerable<CubeObjectChoice> For(CubeGame game) => All.Where(c => CubeObjectTable.Rows.Any(r => r.Game == game && c.Targets.Contains(r.Target)));

    /// <summary>The kinds of <paramref name="game"/> that <paramref name="objects"/> carries.</summary>
    public static CubeObjectKinds Of(LvlObjectKinds objects, CubeGame game) =>
        For(game).Where(c => (objects & c.Objects) == c.Objects).Aggregate(CubeObjectKinds.None, (all, c) => all | c.Kind);

    /// <summary><paramref name="objects"/> carrying exactly <paramref name="kinds"/> of what <paramref name="game"/> has, as ticking the window's boxes makes it.</summary>
    public static LvlObjectKinds With(LvlObjectKinds objects, CubeObjectKinds kinds, CubeGame game) =>
        For(game).Aggregate(objects, (all, c) => (kinds & c.Kind) != 0 ? all | c.Objects : all & ~c.Objects);
}
