using System.Globalization;
using System.Text;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;

namespace Cairn.Lvl.Conversion;

/// <summary>
/// The level information text file written beside a Cube-engine conversion's group file (<c>&lt;group file&gt;_info.txt</c>):
/// what the source map says about itself (title, sunlight, ambient and sky light, fog, sky, water, every map variable,
/// its entities) and what the conversion made, for the author to read while filling in RED's level properties, which a
/// group file cannot carry. One item per line in a fixed order: the source name and value as stored and, where there is
/// one, the value in Red Faction's terms beside it (colours as RGB 0-255, distances in metres at the scale used,
/// directions in Red Faction's axes as <see cref="CubeSpace"/> maps the geometry). Well-known items the map does not set
/// are listed as "not set" with the game's default. The text starts with <see cref="Header"/>, which marks the file as
/// Cairn's own (a later conversion replaces it).
/// </summary>
public static class CubeLevelInfo
{
    /// <summary>What the file name adds to the group file's stem (<c>another_way_info.txt</c> beside <c>another_way.rfg</c>).</summary>
    public const string Suffix = "_info.txt";

    /// <summary>The line ending Cairn's text outputs use.</summary>
    private const string NewLine = "\r\n";

    /// <summary>The first line: names Cairn and the source map.</summary>
    public static string Header(string mapName) => $"Cairn level information for {mapName}";

    /// <summary>The file name beside a group file (not an asset name: no name prefix, no length limit).</summary>
    public static string FileName(string groupPath) => Path.GetFileNameWithoutExtension(groupPath) + Suffix;

    /// <summary>The text as written: UTF-8 without a byte order mark.</summary>
    public static byte[] Bytes(string text) => new UTF8Encoding(false).GetBytes(text);

    // Sauerbraten (lightmap.cpp, rendergl.cpp, water.cpp) and Tesseract (light.cpp, rendergl.cpp, water.cpp) defaults
    private const int DefaultAmbient = 0x191919, DefaultFog = 4000, DefaultFogColour = 0x8099B3;
    private const int SauerbratenWaterColour = 0x144650, TesseractWaterColour = 0x01212C;
    // Cube 1 and AssaultCube: fog and its colour reset on each map; AssaultCube's model shadow yaw, ambient 0 and water colour
    private const int GridDefaultFog = 180, AssaultCubeShadowYaw = 45, AssaultCubeAmbientGrey = 10;
    private static readonly (int R, int G, int B, int A) AssaultCubeWaterColour = (20, 25, 20, 178);

    /// <summary>The sky's cloud and spin variables, listed under the sky where present (degrees; spins in degrees per second).</summary>
    private static readonly string[] SkyVariables = ["cloudbox", "cloudlayer", "yawsky", "spinsky", "yawclouds", "spinclouds", "yawcloudlayer", "spincloudlayer"];

    // ---------------------------------------------------------------- .ogz

    /// <summary>The text for a Sauerbraten or Tesseract map.</summary>
    /// <param name="map">The map.</param>
    /// <param name="space">How the conversion placed it.</param>
    /// <param name="configSkybox">The sky the map's configs set, or null.</param>
    /// <param name="counts">The brushes made, or null (with <paramref name="objects"/>) for a map that was only read: what depends on the conversion is left out.</param>
    /// <param name="objects">The objects placed, or null.</param>
    public static string Ogz(OgzMap map, CubeSpace space, string? configSkybox, CubeBrushCounts? counts, RfObjectSet? objects) =>
        Ogz(map, space, configSkybox, counts, objects, null);

    /// <summary>The same with what the conversion carried of the textures' material maps, scrolling and colours, and of the see-through cubes (null: nothing, no section).</summary>
    internal static string Ogz(OgzMap map, CubeSpace space, string? configSkybox, CubeBrushCounts? counts, RfObjectSet? objects, CubeMaterialCounts? materials,
        CubeSeeThroughCounts? seeThrough = null, OgzBrushPlan? plan = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(space);
        var w = new StringBuilder();
        bool tess = map.Game == CubeGame.Tesseract;
        var shown = new HashSet<int>();
        OgzVariable? Var(string name)
        {
            for (int i = 0; i < map.Variables.Length; i++)
                if (map.Variables[i].Name == name)
                {
                    shown.Add(i);
                    return map.Variables[i];
                }
            return null;
        }
        void Line(string text) => w.Append(text).Append(NewLine);
        double m = space.MetresPerUnit;

        Line(Header(map.Name));
        Line("What the map says about itself, for RED's level properties (a group file cannot carry them). Values as stored, then in Red Faction's terms.");
        Source(Line, map.Name, $"{GameName(map.Game)}, {map.Magic} version {map.Version}", $"World size: {N(map.WorldSize)} units ({F(map.WorldSize * m)} m at the scale used)", space,
            "the middle of the map's geometry", $"((y - {space.Centre.Y}) * {F(m)}, (z - {space.Centre.Z}) * {F(m)}, (x - {space.Centre.X}) * {F(m)}) m", counts is not null);

        Line("");
        Line("[Title]");
        var title = Var("maptitle");
        Line(title is { Type: OgzVariableType.String } t ? "maptitle = " + Quoted(t.Text) : title is { } other ? AsStored(other) + " (not text: uncertain)" : "maptitle: not set");
        Line(NoAuthor);

        Line("");
        Line("[Sunlight]");
        var sun = Var("sunlight");
        Line(sun is null ? "sunlight: not set (the game's default 0: no sunlight)" : Colour(sun, grey: true, zeroMeans: "no sunlight"));
        var scale = Var("sunlightscale");
        Line(scale is null ? "sunlightscale: not set (the game's default 1)" : Number(scale, "multiplies the sunlight colour"));
        var yawVar = Var("sunlightyaw");
        var pitchVar = Var("sunlightpitch");
        Line(yawVar is null ? "sunlightyaw: not set (the game's default 0)" : Number(yawVar, "degrees"));
        Line(pitchVar is null ? "sunlightpitch: not set (the game's default 90: the sun straight overhead)" : Number(pitchVar, "degrees"));
        double? yaw = yawVar is null ? 0 : NumberOf(yawVar), pitch = pitchVar is null ? 90 : NumberOf(pitchVar);
        if (yaw is { } y && pitch is { } p)
        {
            var toSun = SunDirection(y, p);
            var rf = Vector3.Normalize(space.Direction(toSun.X, toSun.Y, toSun.Z));
            bool off = sun is null or { Type: OgzVariableType.Int, Int: 0 };
            Line($"Direction to the sun, map axes (x, y, z): {V(toSun)}" + (off ? " (the sunlight is off)" : ""));
            Line($"Direction to the sun, Red Faction axes (X, Y, Z): {V(rf)}");
            Line($"Sunlight travels along, Red Faction axes (X, Y, Z): {V(-rf)}");
            Line("  (the games point to the sun along (-sin yaw * cos pitch, cos yaw * cos pitch, sin pitch); Red Faction (X, Y, Z) = map (y, z, x), as the geometry)");
        }
        else Line("Direction to the sun: not converted (the yaw or pitch is not a number: uncertain)");

        Line("");
        Line("[Ambient and sky light]");
        var ambient = Var("ambient");
        Line(ambient is null ? $"ambient: not set (the game's default {Hex(DefaultAmbient)}, {Rgb(DefaultAmbient)})" : Colour(ambient, grey: true, zeroMeans: null));
        var skylight = Var("skylight");
        Line(skylight is null ? "skylight: not set (the game's default 0: no sky light)" : Colour(skylight, grey: true, zeroMeans: "no sky light"));
        if (tess)
            foreach (string name in new[] { "ambientscale", "skylightscale" })
                if (Var(name) is { } v) Line(Number(v, "multiplies the colour"));

        Line("");
        Line("[Fog]");
        var fog = Var("fog");
        Line(fog is null ? $"fog: not set (the game's default {N(DefaultFog)} units, {F(DefaultFog * m)} m at the scale used)"
            : NumberOf(fog) is { } d ? $"fog = {Raw(fog)} (units; {F(d * m)} m at the scale used)" : AsStored(fog) + " (not a number: uncertain)");
        var fogColour = Var("fogcolour");
        Line(fogColour is null ? $"fogcolour: not set (the game's default {Hex(DefaultFogColour)}, {Rgb(DefaultFogColour)})" : Colour(fogColour, grey: false, zeroMeans: null));

        Line("");
        Line("[Sky]");
        var sky = Var("skybox");
        string noSky = tess ? "Tesseract draws its procedural sky" : "Sauerbraten draws its default, skyboxes/remus/sky01";
        Line(sky is null ? $"skybox: not set ({noSky})"
            : sky is { Type: OgzVariableType.String, Text.Length: 0 } ? $"skybox = \"\" (empty: {noSky})"
            : sky.Type == OgzVariableType.String ? "skybox = " + Quoted(sky.Text) : AsStored(sky) + " (not text: uncertain)");
        if (configSkybox is { Length: > 0 } && configSkybox != sky?.Text)
            Line($"Sky set by the map's config: {Quoted(configSkybox)}");
        foreach (string name in SkyVariables)
            if (Var(name) is { } v) Line(name.StartsWith("spin", StringComparison.Ordinal) ? Number(v, "degrees per second") : name.StartsWith("yaw", StringComparison.Ordinal) ? Number(v, "degrees") : AsStored(v));

        Line("");
        Line("[Water]");
        Line("Water level: not stored in this format (water is a material of the map's cubes; the conversion report lists them)");
        int waterDefault = tess ? TesseractWaterColour : SauerbratenWaterColour;
        var water = Var("watercolour");
        Line(water is null ? $"watercolour: not set (the game's default {Hex(waterDefault)}, {Rgb(waterDefault)})"
            : water is { Type: OgzVariableType.Int, Int: 0 } ? $"watercolour = 0 (the game's default {Hex(waterDefault)}, {Rgb(waterDefault)})" : Colour(water, grey: false, zeroMeans: null));

        Line("");
        Line("[Other map variables, as stored]");
        Line("Listed as the map stores them, in file order, not converted:");
        int rest = 0;
        for (int i = 0; i < map.Variables.Length; i++)
        {
            if (shown.Contains(i)) continue;
            Line(AsStored(map.Variables[i]));
            rest++;
        }
        if (rest == 0) Line("(none)");
        Line("The map's config may set some of these as well; they are listed as the map file stores them.");

        Entities(Line, map.Entities.Select(e => (e.Kind, e.Name)), map.EntitiesDropped > 0 ? $"Left out by the game when it loads the map: {N(map.EntitiesDropped)}" : null);
        if (seeThrough is not null && plan is not null) SeeThrough(Line, seeThrough, plan);
        if (materials is { IsEmpty: false }) Materials(Line, materials);
        if (counts is not null && objects is not null) Conversion(Line, counts, objects);
        return w.ToString();
    }

    /// <summary>What became of the cubes with the alpha material and their textures.</summary>
    private static void SeeThrough(Action<string> line, CubeSeeThroughCounts s, OgzBrushPlan plan)
    {
        line("");
        line("[See-through geometry]");
        line($"Cubes with the alpha material: {N(plan.SeeThroughCubes)}, made into detail brushes (Red Faction draws no other brush see-through; keep them detail)");
        void Kind(string name, int count, string? how)
        {
            if (count > 0) line($"{name}: {N(count)}" + (how is null ? "" : $" ({how})"));
        }
        line($"Textures on them: {N(s.Textures)}");
        Kind("See-through", s.Carried, "the texture's alpha channel is the opacity the source game gives the front of the face");
        Kind("Of those, opacity from an image", s.PerPixel, null);
        Kind("Invisible but solid", s.Invisible, $"opacity 0 in the source game; textured {CubeTextureSet.InvisibleTexture}");
        Kind("Opaque", s.Opaque, "the source game draws them so");
        Kind("Opacity of the faces' backs, not carried", s.BackFaces, "Red Faction draws no face from behind");
        Kind("Bending of what is behind (refraction), not carried", s.Refraction, null);
        Kind("Not made see-through", s.NotCarried, "no image to read");
        if (s.Missing.Count > 0) line($"Opacity images missing from the install or not readable: {N(s.Missing.Count)} ({string.Join(", ", s.Missing)})");
    }

    /// <summary>What the conversion carried of the textures' material maps, scrolling and colours, how closely, and what it left out.</summary>
    private static void Materials(Action<string> line, CubeMaterialCounts m)
    {
        bool tess = m.Game == CubeGame.Tesseract;
        line("");
        line("[Material maps and scrolling]");
        line($"Textures of the brushes: {N(m.Textures)}; {N(m.Carried)} of them name one of {LvlReportBuilder.Count(m.Files, ".atx file")} beside the group file (Alpine Faction 1.6.0 and later)");
        void Kind(string name, int count, string? how)
        {
            if (count > 0) line($"{name}: {N(count)}" + (how is null ? "" : $" ({how})"));
        }
        Kind("Normal maps", m.Normal, "green turned round, since the source game's points down the image; else as they are");
        string shine = tess
            ? "strength is specscale (at most 2) times 0.35, 0.5 or 0.65 and gloss 20, 88 or 128 for the source game's gloss 0, 1 or 2"
            : "strength is specscale divided by 12 and gloss 32, the source game's power";
        Kind("Specular maps", m.SpecMap, "approximate: " + shine);
        Kind("Even shine without a map", m.EvenShine, "approximate: " + shine);
        Kind("Height maps", m.Height, "approximate: scale is the depth of the source game's parallaxscale, at most 0.25; its shift outwards is left out");
        Kind("Glow maps", m.Glow, "colours above full brightness become the strength");
        Kind("Pulsing glow", m.Pulse, null);
        Kind("Scrolling", m.Scroll, "repeats per second, turned with the texture's rotation");
        Kind("Colours", m.Tint, "multiply the image as in the source game");
        Kind("Environment reflections, not carried", m.Environment, "a cube map the texture reflects");
        Kind("Second images, not carried", m.SecondImage, "a decal or a pulse between two images; the first image is used");
        Kind("Maps their shader does not use, not carried", m.UnusedMaps, "the source game does not show them either");
        Kind("Normal maps and shine of see-through textures, not carried", m.SeeThroughUnlit, "Alpine Faction does not show them there");
        Kind("Colours dimmed", m.Clamped, "brighter than Alpine Faction's brightest");
        Kind("Map images with a command Cairn does not follow", m.OtherCommands, "used as they are");
        if (m.Missing.Count > 0) line($"Maps missing from the install or not readable, not carried: {N(m.Missing.Count)} ({string.Join(", ", m.Missing)})");
    }

    /// <summary>
    /// The direction from the map to the sun for the games' <c>sunlightyaw</c> and <c>sunlightpitch</c> (degrees), in
    /// the map's axes: the engines' <c>vec(yaw, pitch)</c>, (-sin yaw * cos pitch, cos yaw * cos pitch, sin pitch), with
    /// components below 1e-5 taken as 0 and normalised, as the games do.
    /// </summary>
    public static Vector3 SunDirection(double yawDegrees, double pitchDegrees)
    {
        double yaw = yawDegrees * Math.PI / 180, pitch = pitchDegrees * Math.PI / 180;
        double x = -Math.Sin(yaw) * Math.Cos(pitch), y = Math.Cos(yaw) * Math.Cos(pitch), z = Math.Sin(pitch);
        static double Zero(double v) => Math.Abs(v) < 1e-5 ? 0 : v;
        var d = new Vector3((float)Zero(x), (float)Zero(y), (float)Zero(z));
        return d.LengthSquared() > 0 ? Vector3.Normalize(d) : Vector3.UnitZ;
    }

    // ---------------------------------------------------------------- .cgz

    /// <summary>The text for a Cube 1 or AssaultCube map.</summary>
    /// <param name="map">The map.</param>
    /// <param name="space">How the conversion placed it.</param>
    /// <param name="slots">What the configs set (sky, fog, model shadow yaw, water colour).</param>
    /// <param name="counts">The brushes made, or null (with <paramref name="objects"/>) for a map that was only read: what depends on the conversion is left out.</param>
    /// <param name="objects">The objects placed, or null.</param>
    public static string Cgz(CgzMap map, CubeSpace space, CgzTextures slots, CubeBrushCounts? counts, RfObjectSet? objects)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(space);
        ArgumentNullException.ThrowIfNull(slots);
        var w = new StringBuilder();
        bool ac = map.Game == CubeGame.AssaultCube;
        void Line(string text) => w.Append(text).Append(NewLine);
        double m = space.MetresPerUnit;
        int size = map.Grid.Size;

        Line(Header(map.Name));
        Line("What the map says about itself, for RED's level properties (a group file cannot carry them). Values as stored, then in Red Faction's terms.");
        Source(Line, map.Name, $"{GameName(map.Game)}, {map.Magic} version {map.Version}", $"Grid: {N(size)} x {N(size)} cubes ({F(size * m)} m across at the scale used)", space,
            "the middle of the grid at height 0", $"(-(x - {space.Centre.X}) * {F(m)}, z * {F(m)}, (y - {space.Centre.Y}) * {F(m)}) m", counts is not null);

        Line("");
        Line("[Title]");
        Line(map.Title.Length > 0 ? "title = " + Quoted(map.Title) : "title: not set");
        Line(NoAuthor);
        if (map.Version >= 10)
        {
            Line(map.License is { } license ? "licence (map info) = " + Quoted(license) : "licence (map info): not set");
            Line(map.Comment is { } comment ? "comment (map info) = " + Quoted(comment) : "comment (map info): not set");
            if (map.Extras.Any(x => x.Type == CgzHeaderExtra.Artist))
                Line("artist (header extra): stored, a 32-byte public key, not a name");
        }

        Line("");
        Line("[Sunlight]");
        Line("Sunlight: not stored in this format (the game lights the grid from its light entities)");
        if (ac)
            Line(Setting(slots, "shadowyaw") is { } shadow
                ? $"shadowyaw = {shadow} (config: the direction models' drop shadows fall, degrees; not a light, not converted)"
                : $"shadowyaw: not set by the configs (the game's default {AssaultCubeShadowYaw}: the direction models' drop shadows fall, degrees; not a light)");

        Line("");
        Line("[Ambient and sky light]");
        if (ac)
        {
            int a = map.Ambient;
            int r = (a >> 16) & 0xFF, g = (a >> 8) & 0xFF, b = a & 0xFF;
            Line(r == 0 && g == 0
                ? b == 0 ? $"ambient = 0 (header; the game's default: RGB {AssaultCubeAmbientGrey}, {AssaultCubeAmbientGrey}, {AssaultCubeAmbientGrey})" : $"ambient = {Hex(a)} (header; a grey level: RGB {b}, {b}, {b})"
                : $"ambient = {Hex(a)} (header; RGB {r}, {g}, {b})");
        }
        else Line("ambient: not stored in this format");
        Line("skylight: not stored in this format");

        Line("");
        Line("[Fog]");
        if (Setting(slots, "fog") is { } fog)
            Line(CubeScript.ParseFloat(fog) is var d && float.IsFinite(d) && fog.Length > 0 ? $"fog = {fog} (config; cubes: {F(d * m)} m at the scale used)" : $"fog = {fog} (config; not a number: uncertain)");
        else Line($"fog: not set by the configs (the game's default each map: {GridDefaultFog} cubes, {F(GridDefaultFog * m)} m at the scale used)");
        if (Setting(slots, "fogcolour") is { } fogColour)
            Line(fogColour.Length > 0 ? $"fogcolour = {fogColour} (config; {Rgb(CubeScript.ParseInt(fogColour) & 0xFFFFFF)})" : "fogcolour = (empty) (config)");
        else Line($"fogcolour: not set by the configs (the game's default each map: {Hex(DefaultFogColour)}, {Rgb(DefaultFogColour)})");

        Line("");
        Line("[Sky]");
        Line(slots.Sky is { } sky ? $"loadsky = {Quoted(sky)} (config)" : "loadsky: not set by the configs");

        Line("");
        Line("[Water]");
        if (map.Version < 4) Line("Water level: not stored in this format (map versions before 4)");
        else
        {
            float level = map.WaterLevel;
            string raw = map.Version >= 10 ? $"{map.WaterLevelStored} (header, tenths of a cube): {F(level)} cubes" : $"{map.WaterLevelStored} (header, cubes)";
            Line(level <= sbyte.MinValue
                ? $"Water level = {raw} (below every floor the grid can hold: no water)"
                : $"Water level = {raw}; {F(space.Point(space.Centre.X, space.Centre.Y, level).Y)} m in Red Faction height (Y) at the scale used; the game draws the surface 0.3 cubes lower");
        }
        if (ac)
        {
            var (wr, wg, wb, wa) = map.WaterColor;
            var (dr, dg, db, da) = AssaultCubeWaterColour;
            Line(wa == 0 ? $"Water colour = {wr}, {wg}, {wb}, {wa} (header, RGBA; alpha 0: the game's default RGB {dr}, {dg}, {db}, alpha {da})" : $"Water colour = {wr}, {wg}, {wb}, {wa} (header, RGBA 0-255)");
        }
        else Line("Water colour: not stored in this format");
        if (slots.Settings.TryGetValue("watercolour", out var waterArgs))
            Line($"watercolour = {string.Join(" ", waterArgs.Select(x => x ?? "(not a plain value)"))} (config, as written)");

        Line("");
        Line("[Other header values, as stored]");
        int rest = 0;
        void Rest(string text)
        {
            Line(text);
            rest++;
        }
        if (ac) Rest($"map revision = {map.MapRevision}");
        if (map.Version >= 10)
        {
            Rest($"flags = {Hex(map.Flags)}" + (map.AutoMapConfig ? " (only the embedded config runs)" : ""));
            Rest($"timestamp = {map.Timestamp} ({DateTimeOffset.FromUnixTimeSeconds((uint)map.Timestamp).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} UTC)");
        }
        if (map.MediaRequest.Length > 0) Rest("media request = " + Quoted(map.MediaRequest));
        if (map.VantagePoint is { } vp) Rest($"vantage point = ({F(vp.Position.X)}, {F(vp.Position.Y)}, {F(vp.Position.Z)}) cubes, yaw {vp.Yaw}, pitch {vp.Pitch}");
        if (map.EmbeddedConfigs.Length > 0) Rest($"embedded configs = {map.EmbeddedConfigs.Length}");
        foreach (var x in map.Extras.Where(x => x.Type is not (CgzHeaderExtra.MapInfo or CgzHeaderExtra.Artist or CgzHeaderExtra.Config or CgzHeaderExtra.VantagePoint)))
            Rest($"header extra of type {x.Type}: {N(x.Data.Length)} bytes (not read)");
        if (rest == 0) Line("(none)");

        Entities(Line, map.Entities.Select(e => (e.Kind, e.Name)), null);
        if (counts is not null && objects is not null) Conversion(Line, counts, objects);
        return w.ToString();
    }

    /// <summary>One line of a section: a name and its value, or (no name) a remark.</summary>
    public sealed record InfoItem(string? Name, string Value);

    /// <summary>A section of the text: its heading without the brackets, and its lines.</summary>
    public sealed record InfoSection(string Name, IReadOnlyList<InfoItem> Items);

    /// <summary>The sections of a text this class made; the lines before the first heading are left out.</summary>
    public static IReadOnlyList<InfoSection> Sections(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var sections = new List<InfoSection>();
        List<InfoItem>? items = null;
        foreach (string line in text.Split(NewLine, StringSplitOptions.RemoveEmptyEntries))
        {
            if (line is ['[', .., ']'])
            {
                sections.Add(new InfoSection(line[1..^1], items = []));
                continue;
            }
            // remarks start with a bracket or are indented; a value may hold either separator, so the first one counts
            int equals = line.IndexOf(" = ", StringComparison.Ordinal), colon = line.IndexOf(": ", StringComparison.Ordinal);
            bool isEquals = equals >= 0 && (colon < 0 || equals < colon);
            int at = isEquals ? equals : colon;
            items?.Add(at <= 0 || line[0] is '(' or ' ' ? new InfoItem(null, line.Trim()) : new InfoItem(line[..at], line[(at + (isEquals ? 3 : 2))..]));
        }
        return sections;
    }

    /// <summary>The configs' last arguments to a command, joined as written ("" when it had none), or null when never run.</summary>
    private static string? Setting(CgzTextures slots, string command) =>
        slots.Settings.TryGetValue(command, out var args) ? string.Join(" ", args.Select(a => a ?? "(not a plain value)")) : null;

    // ---------------------------------------------------------------- shared

    private const string NoAuthor = "Author: the Cube engines store no separate author field; the title usually names one (\"by ...\").";

    private static void Source(Action<string> line, string name, string game, string size, CubeSpace space, string centre, string mapping, bool converted)
    {
        bool own = Math.Abs(space.MetresPerUnit - CubeConvertOptions.DefaultScale(space.Game)) < 1e-9;
        bool grid = space.Game is CubeGame.Cube1 or CubeGame.AssaultCube;
        line("");
        line("[Source]");
        line("File: " + name);
        line("Game: " + game);
        line(size);
        line($"Scale: {F(space.MetresPerUnit)} m per {(grid ? "cube" : "unit")}" + (own ? " (the game's own scale)" : $" (the game's own is {F(CubeConvertOptions.DefaultScale(space.Game))})"));
        if (!converted) return;
        line($"Map point at the group file's origin: ({space.Centre.X}, {space.Centre.Y}, {space.Centre.Z}) ({(grid ? "cubes: x, y, height" : "units: x, y, z, z up")}; {centre})");
        line($"A map point (x, y, z) is at Red Faction (X, Y, Z) = {mapping}");
    }

    private static void Entities(Action<string> line, IEnumerable<(CubeEntityKind Kind, string Name)> entities, string? dropped)
    {
        line("");
        line("[Entities in the map]");
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        int empty = 0;
        foreach (var (kind, name) in entities)
        {
            if (kind == CubeEntityKind.None) empty++;
            else counts[name] = counts.GetValueOrDefault(name) + 1;
        }
        foreach (var (name, count) in counts) line($"{name}: {N(count)}");
        if (counts.Count == 0) line("(none)");
        if (empty > 0) line($"Empty entity slots (type none): {N(empty)}");
        if (dropped is not null) line(dropped);
    }

    private static void Conversion(Action<string> line, CubeBrushCounts counts, RfObjectSet o)
    {
        line("");
        line("[Conversion]");
        line($"Brushes: {N(counts.Air)} air, {N(counts.Solid)} solid, {N(counts.Detail)} detail ({N(counts.Total)} in all)");
        int total = o.Lights.Length + o.Items.Length + o.RespawnPoints.Length + o.PushRegions.Length + o.Triggers.Length + o.Events.Length + o.AlpineMeshes.Length;
        line($"Objects placed: {LvlReportBuilder.Count(o.Lights.Length, "light")}, {LvlReportBuilder.Count(o.Items.Length, "item")}, {LvlReportBuilder.Count(o.RespawnPoints.Length, "respawn point")}, "
            + $"{LvlReportBuilder.Count(o.PushRegions.Length, "push region")} (jump pads), {LvlReportBuilder.Count(o.Triggers.Length, "trigger")} and {LvlReportBuilder.Count(o.Events.Length, "event")} (teleporters), "
            + $"{LvlReportBuilder.Count(o.AlpineMeshes.Length, "mesh object")} ({N(total)} in all)");
    }

    private static string GameName(CubeGame game) => CubeLevelConversion.GameName(game);

    /// <summary>A variable as the map stores it: <c>name = value</c>, text quoted.</summary>
    private static string AsStored(OgzVariable v) => $"{v.Name} = {Raw(v)}";

    private static string Raw(OgzVariable v) => v.Type switch
    {
        OgzVariableType.Int => v.Int.ToString(CultureInfo.InvariantCulture),
        OgzVariableType.Float => v.Float.ToString("R", CultureInfo.InvariantCulture),
        _ => Quoted(v.Text),
    };

    private static double? NumberOf(OgzVariable v) => v.Type switch
    {
        OgzVariableType.Int => v.Int,
        OgzVariableType.Float when float.IsFinite(v.Float) => v.Float,
        _ => null,
    };

    /// <summary>A number variable with what it means, or as stored and labelled uncertain when it is text.</summary>
    private static string Number(OgzVariable v, string meaning) =>
        NumberOf(v) is null ? AsStored(v) + " (not a number: uncertain)" : $"{v.Name} = {Raw(v)} ({meaning})";

    /// <summary>
    /// A colour variable (0xRRGGBB) as stored and as RGB; with <paramref name="grey"/> a value up to 255 is a grey level,
    /// as the games read <c>ambient</c>, <c>skylight</c> and <c>sunlight</c>.
    /// </summary>
    private static string Colour(OgzVariable v, bool grey, string? zeroMeans)
    {
        if (v.Type != OgzVariableType.Int) return AsStored(v) + " (not stored as a whole number: uncertain)";
        int c = v.Int;
        if (c == 0 && zeroMeans is not null) return $"{v.Name} = 0 ({zeroMeans})";
        if (grey && c >= 0 && c <= 255) return $"{v.Name} = {c} (a grey level: RGB {c}, {c}, {c})";
        return $"{v.Name} = {Hex(c)} ({Rgb(c & 0xFFFFFF)})";
    }

    private static string Hex(int v) => "0x" + v.ToString("X6", CultureInfo.InvariantCulture);

    private static string Rgb(int c) => $"RGB {(c >> 16) & 0xFF}, {(c >> 8) & 0xFF}, {c & 0xFF}";

    /// <summary>Text without the games' colour codes (a form feed and one character) and other control characters.</summary>
    public static string PlainText(string text) => System.Text.RegularExpressions.Regex.Replace(text, "\f.?|\\p{Cc}", "");

    private static string Quoted(string text) => "\"" + PlainText(text) + "\"";

    private static string V(Vector3 v) => $"({D(v.X)}, {D(v.Y)}, {D(v.Z)})";

    private static string D(float v)
    {
        string s = v.ToString("0.####", CultureInfo.InvariantCulture);
        return s == "-0" ? "0" : s;
    }

    private static string N(int n) => n.ToString("N0", CultureInfo.InvariantCulture);

    private static string F(double v) => v.ToString("0.#####", CultureInfo.InvariantCulture);
}
