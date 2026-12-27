using System.Globalization;
using Cairn.Formats.Rfl;
using Cairn.Lvl.Conversion;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;

namespace Cairn.Lvl.Facts;

/// <summary>
/// The facts of a level or group file, as rows. Levels: the same rows the packfile module shows for a level
/// (identity, properties, statistics, object classes, Alpine settings, references with where each one is found,
/// preloads, sections), plus what the full reader found (brushes, movers, groups, problems). Groups: the groups with
/// their brushes, objects and movement, the textures they use, and the Alpine data.
/// </summary>
/// <param name="Rows">The rows in order; numbers are written in the current culture.</param>
/// <param name="Warnings">What the reader and the lookups found wrong.</param>
public sealed record LvlFactRows(IReadOnlyList<RflFactRow> Rows, IReadOnlyList<string> Warnings)
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>The facts of <paramref name="source"/> (any thread; cancellable between groups of rows).</summary>
    /// <param name="source">The level or group file.</param>
    /// <param name="presence">Where a referenced name is found, or null when nothing can be checked.</param>
    /// <param name="fileSize">The file's size in words for the kinds that show it here, or null to leave it out.</param>
    /// <param name="zone">The time zone times are shown in; the local zone when null.</param>
    /// <param name="ct">Stops the work.</param>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static LvlFactRows Build(LvlSource source, Func<string, AssetPresence>? presence, string? fileSize, TimeZoneInfo? zone, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(source);
        var rows = new List<RflFactRow>();
        var warnings = new List<string>();
        if (source.Level is { Xff: { } xff } ngage) XffRows(fileSize, ngage, xff, presence, rows, warnings, ct);
        else if (source.Level is { } level) LevelRows(source, level, presence, zone, rows, warnings, ct);
        else if (source.GroupFile is { } file) GroupRows(source, fileSize, file, presence, rows, warnings, ct);
        return new LvlFactRows(rows, warnings);
    }

    /// <summary>The textures a group file's brushes use, each once, by name.</summary>
    public static IReadOnlyList<string> TexturesOf(RfGroupFile file) =>
        [.. file.AllBrushes.SelectMany(b => b.Geometry.Textures).Where(t => t.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)];

    private static void LevelRows(LvlSource source, RfLevel level, Func<string, AssetPresence>? presence, TimeZoneInfo? zone, List<RflFactRow> rows, List<string> warnings, CancellationToken ct)
    {
        var missing = new List<string>();
        if (source.Bytes.Length > 0)
        {
            RflSummary? summary = null;
            try { summary = RflReader.ReadSummary(source.Bytes, source.Name); }
            catch (Cairn.Formats.AssetFormatException ex) { warnings.Add("The level's summary could not be read: " + ex.Message); }
            if (summary is not null)
            {
                // a Red Faction II level's rows come from the summary reader's RF2 layouts the same way
                foreach (var row in RflFacts.Rows(summary, presence, zone))
                {
                    rows.Add(row);
                    if (row.Flagged && row.Section is "References" or "Preloads" && row.Label != "Missing") missing.Add(row.Label);
                    if (row.Flagged && row.Section == "Notes") warnings.Add(row.Value);
                }
            }
            ct.ThrowIfCancellationRequested();
        }
        else
        {
            rows.Add(new RflFactRow("Level", "Name", level.Info?.Name ?? level.Header.LevelName));
            rows.Add(new RflFactRow("Level", "Format version", level.Version.ToString(Inv)));
        }

        const string geo = "Geometry";
        var g = level.StaticGeometry;
        rows.Add(new RflFactRow(geo, "Compiled triangles", N(source.TriangleCount(compiled: true))));
        rows.Add(new RflFactRow(geo, "Brushes", BrushSummary(level.Brushes)));
        rows.Add(new RflFactRow(geo, "Brush triangles", N(source.TriangleCount(compiled: false))));
        if (level.Movers.Length > 0) rows.Add(new RflFactRow(geo, "Movers", N(level.Movers.Length)));
        var classCounts = new Dictionary<RfFaceClass, int>();
        foreach (var face in g.Faces)
        {
            var c = RfFaceClasses.OfCompiled(face);
            foreach (var k in RfFaceClasses.All) if ((c & k) != 0) classCounts[k] = classCounts.GetValueOrDefault(k) + 1;
        }
        foreach (var k in RfFaceClasses.All)
            if (classCounts.TryGetValue(k, out int n)) rows.Add(new RflFactRow(geo, RfFaceClasses.DisplayName(k) + " faces", N(n)));

        const string groups = "Groups";
        var groupList = level.Groups.Length > 0 ? level.Groups : level.MovingGroups;
        if (groupList.Length > 0)
        {
            rows.Add(new RflFactRow(groups, "Groups", $"{N(groupList.Length)} ({N(groupList.Count(x => x.IsMoving))} moving)"));
            foreach (var group in groupList.Take(200))
            {
                string value = $"{N(group.BrushUids.Length)} brushes, {N(group.ObjectUids.Length)} objects";
                if (group.Moving is { } moving) value += $"; moves ({N(moving.Keyframes.Length)} keyframes, {MovementText(moving.MovementType)})";
                rows.Add(new RflFactRow(groups, group.Name.Length > 0 ? group.Name : "(no name)", value));
            }
        }
        ct.ThrowIfCancellationRequested();

        if (level.Lightmaps.Length > 0) rows.Add(new RflFactRow(geo, "Lightmaps", N(level.Lightmaps.Length) + " (not drawn in the preview)"));
        if (level.OpaqueSections.Length > 0)
            rows.Add(new RflFactRow("Reading", "Kept as stored", string.Join(", ", level.OpaqueSections.Select(s => s.Name).Distinct().Take(12))));
        foreach (var problem in level.Problems)
        {
            rows.Add(new RflFactRow("Reading", "Problem", problem, Flagged: true));
            warnings.Add(problem);
        }
        if (level.IsTruncated) warnings.Add("The file ends early; everything before the end is shown.");
        if (missing.Count > 0)
            warnings.Add((missing.Count == 1 ? "1 file the level refers to is" : $"{missing.Count:N0} files the level refers to are")
                + " not beside it or in the game data: " + string.Join(", ", missing.Take(10)) + (missing.Count > 10 ? ", ..." : "."));
    }

    /// <summary>A Red Faction for N-Gage level: the scene, its rooms, what it places and what was not converted.</summary>
    private static void XffRows(string? fileSize, RfLevel level, XffLevelData xff, Func<string, AssetPresence>? presence, List<RflFactRow> rows, List<string> warnings, CancellationToken ct)
    {
        const string s = "Level";
        rows.Add(new RflFactRow(s, "Format", "Red Faction for N-Gage level (X-Forge scene), read only"));
        if (fileSize is not null) rows.Add(new RflFactRow(s, "File size", fileSize));
        rows.Add(new RflFactRow(s, "Game", level.Objects.RespawnPoints.Length > 0 ? "Multiplayer (deathmatch)" : "Single player"));
        rows.Add(new RflFactRow(s, "Scale", xff.Scale.ToString("0.###", CultureInfo.CurrentCulture) + " Red Faction metres per N-Gage unit (the Convert window's choice)"));

        const string geo = "Geometry";
        rows.Add(new RflFactRow(geo, "Triangles", N(xff.Triangles)));
        rows.Add(new RflFactRow(geo, "Rooms", $"{N(xff.Areas.Length)} areas, {N(xff.RoomBoxes)} room volumes, {N(xff.Portals)} portals"));
        rows.Add(new RflFactRow(geo, "Brushes (air rooms, detail the rest)", BrushSummary(level.Brushes)));
        var classCounts = new Dictionary<RfFaceClass, int>();
        foreach (var face in level.StaticGeometry.Faces)
        {
            var c = RfFaceClasses.OfCompiled(face);
            foreach (var k in RfFaceClasses.All) if ((c & k) != 0) classCounts[k] = classCounts.GetValueOrDefault(k) + 1;
        }
        foreach (var k in RfFaceClasses.All)
            if (classCounts.TryGetValue(k, out int n)) rows.Add(new RflFactRow(geo, RfFaceClasses.DisplayName(k) + " faces", N(n)));
        foreach (string placed in xff.PlacedGeometry) rows.Add(new RflFactRow("Placed as geometry", placed, "static (no animation in its file)"));
        ct.ThrowIfCancellationRequested();

        const string objects = "Objects";
        if (level.PlayerStart is not null) rows.Add(new RflFactRow(objects, "Player start", "1"));
        if (level.Objects.RespawnPoints.Length > 0) rows.Add(new RflFactRow(objects, "Multiplayer respawn points", N(level.Objects.RespawnPoints.Length)));
        foreach (var g in level.Objects.Entities.GroupBy(e => e.ClassName, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            int placedCount = g.Count(e => !e.StartHidden), spawned = g.Count(e => e.StartHidden);
            rows.Add(new RflFactRow(objects, "Entity " + g.Key, spawned == 0 ? N(placedCount) : $"{N(placedCount)} placed, {N(spawned)} spawned by volumes"));
        }
        foreach (var g in level.Objects.Items.Cast<RfPlacedObject>().Concat(level.Objects.Clutter).GroupBy(o => (o is RfItem ? "Item " : "Clutter ") + o.ClassName, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal))
            rows.Add(new RflFactRow(objects, g.Key, N(g.Count())));
        if (level.Objects.Triggers.Length > 0) rows.Add(new RflFactRow(objects, "Triggers", N(level.Objects.Triggers.Length)));
        if (level.Objects.Events.Length > 0) rows.Add(new RflFactRow(objects, "UnHide events", N(level.Objects.Events.Length)));
        foreach (var u in xff.Unmapped)
            rows.Add(new RflFactRow("Not converted", $"{u.What} x{N(u.Count)}", u.Reason + (u.Names.IsEmpty ? "" : " (" + string.Join(", ", u.Names) + ")"), Flagged: true));
        foreach (var script in xff.Scripts)
            rows.Add(new RflFactRow("Script triggers", script.TriggerName, script.ScriptFile.Length == 0 ? "no script name" : script.ScriptFile + script.Found switch
            {
                true => " (beside the level)",
                false => " (missing)",
                _ => "",
            }, script.Found == false));
        ct.ThrowIfCancellationRequested();

        const string refs = "Textures";
        var missing = new List<string>();
        foreach (var t in xff.Textures.Order(StringComparer.OrdinalIgnoreCase))
        {
            var where = presence?.Invoke(t) ?? AssetPresence.Unknown;
            if (where == AssetPresence.Missing) missing.Add(t);
            rows.Add(new RflFactRow(refs, t, where switch
            {
                AssetPresence.SamePackfile => "beside the level",
                AssetPresence.GameData => "in the game data",
                AssetPresence.Missing => "missing",
                _ => "not checked",
            }, where == AssetPresence.Missing));
        }
        foreach (string file in xff.MissingFiles) rows.Add(new RflFactRow("Missing files", file, "placed by the level, not beside it: its geometry is missing", Flagged: true));
        if (xff.MissingFiles.Length > 0)
            warnings.Add($"{N(xff.MissingFiles.Length)} files the level places are not beside it (open it from its .cfl): " + string.Join(", ", xff.MissingFiles.Take(10)));
        if (missing.Count > 0)
            warnings.Add((missing.Count == 1 ? "1 texture is" : $"{missing.Count:N0} textures are") + " not beside the level: " + string.Join(", ", missing.Take(10)) + (missing.Count > 10 ? ", ..." : "."));
        foreach (var problem in level.Problems)
        {
            rows.Add(new RflFactRow("Reading", "Problem", problem, Flagged: true));
            warnings.Add(problem);
        }
    }

    private static void GroupRows(LvlSource source, string? fileSize, RfGroupFile file, Func<string, AssetPresence>? presence, List<RflFactRow> rows, List<string> warnings, CancellationToken ct)
    {
        const string s = "Group file";
        rows.Add(new RflFactRow(s, "Format version", file.Version.ToString(Inv) + (file.Version >= 300 ? " (Alpine Faction)" : "")));
        rows.Add(new RflFactRow(s, "Loads in", file.Version >= 300 ? "Alpine Faction's level editor" : "Red Faction's level editor and Alpine Faction's"));
        if (fileSize is not null) rows.Add(new RflFactRow(s, "File size", fileSize));
        rows.Add(new RflFactRow(s, "Groups", N(file.Groups.Length)));
        var brushes = file.AllBrushes.ToList();
        rows.Add(new RflFactRow(s, "Brushes", BrushSummary([.. brushes])));
        rows.Add(new RflFactRow(s, "Faces", N(brushes.Sum(b => b.Geometry.Faces.Length))));
        rows.Add(new RflFactRow(s, "Triangles", N(source.TriangleCount(compiled: false))));
        int objects = file.Groups.Sum(g => g.Objects.Count);
        rows.Add(new RflFactRow(s, "Objects", N(objects)));
        if (file.BrushMetadata is not null) rows.Add(new RflFactRow(s, "Alpine brush data", "yes"));
        if (file.OpaqueChunks.Length > 0) rows.Add(new RflFactRow(s, "Alpine data kept as stored", string.Join(", ", file.OpaqueChunks.Select(c => c.Name).Distinct().Take(12))));

        const string groups = "Groups";
        foreach (var group in file.Groups.Take(400))
        {
            string value = $"{N(group.Brushes.Length)} brushes, {N(group.Objects.Count)} objects";
            if (group.Moving is { } moving) value += $"; moves ({N(moving.Keyframes.Length)} keyframes, {MovementText(moving.MovementType)})";
            rows.Add(new RflFactRow(groups, group.Name.Length > 0 ? group.Name : "(no name)", value));
        }

        const string kinds = "Objects";
        foreach (var kind in file.Groups.SelectMany(g => g.Objects.All()).GroupBy(LvlExtras.TypeTitle).OrderByDescending(k => k.Count()))
            rows.Add(new RflFactRow(kinds, kind.Key, N(kind.Count())));
        ct.ThrowIfCancellationRequested();

        const string refs = "Textures";
        var missing = new List<string>();
        foreach (var t in TexturesOf(file))
        {
            var where = presence?.Invoke(t) ?? AssetPresence.Unknown;
            if (where == AssetPresence.Missing) missing.Add(t);
            rows.Add(new RflFactRow(refs, t, where switch
            {
                AssetPresence.SamePackfile => "beside the file",
                AssetPresence.GameData => "in the game data",
                AssetPresence.Missing => "missing",
                _ => "not checked",
            }, where == AssetPresence.Missing));
        }
        foreach (var problem in file.Problems)
        {
            rows.Add(new RflFactRow("Reading", "Problem", problem, Flagged: true));
            warnings.Add(problem);
        }
        if (missing.Count > 0)
            warnings.Add((missing.Count == 1 ? "1 texture is" : $"{missing.Count:N0} textures are") + " not beside the file or in the game data: "
                + string.Join(", ", missing.Take(10)) + (missing.Count > 10 ? ", ..." : "."));
    }

    private static string BrushSummary(IReadOnlyList<RfBrush> brushes)
    {
        if (brushes.Count == 0) return "0";
        int air = brushes.Count(b => b.IsAir), detail = brushes.Count(b => b.IsDetail), portal = brushes.Count(b => b.IsPortal);
        var parts = new List<string>();
        if (air > 0) parts.Add($"{N(air)} air");
        if (detail > 0) parts.Add($"{N(detail)} detail");
        if (portal > 0) parts.Add($"{N(portal)} portal");
        return N(brushes.Count) + (parts.Count > 0 ? " (" + string.Join(", ", parts) + ")" : "");
    }

    private static string MovementText(int type) => type switch
    {
        1 => "one way",
        2 => "ping-pong once",
        3 => "ping-pong forever",
        4 => "loop once",
        5 => "loop forever",
        6 => "lift",
        _ => "movement " + type.ToString(Inv),
    };

    private static string N(long n) => n.ToString("N0", CultureInfo.CurrentCulture);
}
