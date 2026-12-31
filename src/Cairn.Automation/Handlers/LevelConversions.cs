#if CAIRN_MODULE_LVL
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using Cairn.Formats.XForge;
using Cairn.Lvl.Conversion;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;

namespace Cairn.Automation.Handlers;

/// <summary>
/// The conversions of levels, group files and Cube engine maps: the module's own job (<see cref="LvlConvertJobs"/>), with
/// the choices its Convert window shows for each kind of file and target as options.
/// </summary>
internal static class LevelConversions
{
    // the game of a map is only known when all of it is read: once, for its options and its conversion
    private static readonly ConditionalWeakTable<FileInput, StrongBox<CubeGame>> s_games = new();

    /// <summary>The codes of the conversion reports, explained by the documentation.</summary>
    public static IEnumerable<RuleInfo> Rules => MediaRules.Documented([.. new[] { typeof(LvlConvertCodes), typeof(LvlRfgCodes) }
        .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static)).Where(f => f.IsLiteral && f.FieldType == typeof(string))
        .Select(f => (string)f.GetRawConstantValue()!).Order(StringComparer.Ordinal)]);

    public static IReadOnlyList<ConversionSpec> For(FileInput file) =>
        [.. LvlConvertJobs.Targets(file.Name).Select(t => new ConversionSpec(t, OptionsFor(file, LvlConvertOptions.TargetOf(t.Extension)!.Value).Specs))];

    /// <param name="file">The file.</param>
    /// <param name="read">Reads all of it.</param>
    /// <param name="target">The target, without the dot.</param>
    /// <param name="options">The options given.</param>
    /// <param name="session">Where textures are looked up.</param>
    /// <param name="cubeInstall">A Cube engine map's install (<see cref="LvlConvertSource.CubeInstall"/>).</param>
    public static ConversionPlan Convert(FileInput file, Func<byte[]> read, string target, JsonObject? options, Session session, IReadOnlyList<string>? cubeInstall)
    {
        var to = LvlConvertOptions.TargetOf("." + target)!.Value;
        var chosen = OptionsFor(file, to).Read(options);
        Require(chosen, LvlConvertJobs.IsCubeMap(file.Name));
        var conversion = LvlConvertJobs.Convert(Source(file, read, session) with { CubeInstall = cubeInstall }, chosen);
        return Plan(conversion, LvlConvertJobs.MainName(file.Name, to), looksIntoFolder: LvlConvertJobs.IsCubeMap(file.Name));
    }

    /// <summary>A file with the places the window looks for what belongs to it.</summary>
    public static LvlConvertSource Source(FileInput file, Func<byte[]> read, Session session)
    {
        string? place = file.DiskPath ?? file.ArchivePath;
        return new LvlConvertSource(file.Name, read)
        {
            FilePath = file.DiskPath,
            Siblings = Session.SiblingsOf(file),
            Under = session.Resolver.WithDocumentFolder(Path.GetDirectoryName(place)),
            Rf2Install = LvlTextureSources.Rf2InstallOf(place),
        };
    }

    /// <summary>The plan of a finished conversion: its files and its report.</summary>
    /// <param name="conversion">The conversion.</param>
    /// <param name="mainName">The main file's name.</param>
    /// <param name="looksIntoFolder">Whether the names of its side files depend on what the output folder holds.</param>
    public static ConversionPlan Plan(LvlConversion conversion, string mainName, bool looksIntoFolder = false)
    {
        IReadOnlyList<Finding> report = [.. conversion.Report.Issues.Select(i => new Finding(i.Code, Severities.From(i.Severity), i.Message))];
        if (!conversion.HasOutput) return new ConversionPlan([], report);
        return new ConversionPlan(Files(conversion.Files(mainName)), report)
        {
            ForFolder = looksIntoFolder ? folder => Files(conversion.Files(mainName, folder)) : null,
            // the window imports one map at a time, so it has no name for a second of the same name
            Renamed = looksIntoFolder ? null : taken => Files(conversion.Files(LvlConvertJobs.FreeName(mainName, taken))),
        };
    }

    private static IReadOnlyList<PlannedFile> Files(IReadOnlyList<LvlOutputFile> files) => [.. files.Select(f => new PlannedFile(f.Name, f.Bytes)
    {
        Place = f.State switch
        {
            LvlOutputState.Free => PlannedPlace.Free,
            LvlOutputState.Held => PlannedPlace.Held,
            LvlOutputState.Own => PlannedPlace.Own,
            _ => PlannedPlace.Ordinary,
        },
    })];

    /// <summary>Refuses what the window marks red, where a range alone does not say it.</summary>
    private static void Require(LvlConvertOptions o, bool cube)
    {
        if (cube)
        {
            if (!CubeConvertOptions.IsValidNamePrefix(o.Cube.NamePrefix)) throw AutomationException.Usage($"The option 'namePrefix' cannot be used: {CubeConvertOptions.NamePrefixRule}.");
            if (!CubeConvertOptions.IsValidDetailLevel(o.Cube.DetailLevel)) throw AutomationException.Usage($"The option 'detailLevel' must be one of {string.Join(", ", CubeConvertOptions.DetailLevels)}.");
            return;
        }
        foreach (var (name, value) in new (string, float?)[]
        {
            ("lightScale", o.Rf2.LightScale), ("lightRangeScale", o.Rf2.LightRangeScale), ("jumpPadScale", o.Rf2.JumpPadScale), ("coronaRange", o.Rf2.CoronaRange), ("coronaScale", o.Rf2.CoronaScale),
        })
        {
            if (value is { } number && !LvlRf2Options.IsValidNumber(number)) throw AutomationException.Usage($"The option '{name}' must be above 0 and below {LvlRf2Options.NumberLimit.ToString("0", CultureInfo.InvariantCulture)}.");
        }
    }

    // ── options ─────────────────────────────────────────────────────────────

    private static ConversionOptions<LvlConvertOptions> OptionsFor(FileInput file, LvlConvertTarget target)
    {
        if (LvlConvertJobs.IsCubeMap(file.Name)) return CubeOptions(file);
        var options = new ConversionOptions<LvlConvertOptions>(new LvlConvertOptions { Target = target });
        bool gltf = target is LvlConvertTarget.Gltf or LvlConvertTarget.Glb;
        // a group file has brushes only
        if (!LvlSource.IsGroupName(file.Name))
        {
            options.Choice("geometry", "The compiled geometry the game draws, or the editor's brushes.", o => o.ResolvedGeometry, (o, v) => o.WithGeometry(v), except: LvlGeometryChoice.Default)
                .Boolean("movers", "Include the movers. They are compiled apart from the rooms; brushes include them always.", o => o.IncludeMovers, (o, v) => o with { IncludeMovers = v });
        }
        options.Choices("leaveOutFaces", "The classes of faces to leave out.", o => o.ExcludedFaceClasses, (o, v) => o with { ExcludedFaceClasses = v })
            .Boolean("ordinaryFaces", "Include the faces in none of those classes.", o => o.IncludeNormalFaces, (o, v) => o with { IncludeNormalFaces = v });
        if (gltf || target == LvlConvertTarget.Rfg)
            options.Choices("objects", "The kinds of objects to carry.", o => o.Objects, (o, v) => o with { Objects = v });
        if (gltf || target == LvlConvertTarget.Obj)
            options.Boolean("textures", target == LvlConvertTarget.Glb ? "Put the textures inside the .glb, as PNG. Without them only their names are written." : "Write the textures as PNG files beside the output. Without them only their names are written.",
                o => o.ExportTextures, (o, v) => o with { ExportTextures = v });
        if (gltf)
        {
            options.Choice("brushTransforms", "Keep each brush's position and rotation on its node, or apply them to the vertices.", o => o.BrushTransforms, (o, v) => o with { BrushTransforms = v })
                .Boolean("lightmapUvs", "Write the lightmap coordinates, as TEXCOORD_1.", o => o.IncludeLightmapUvs, (o, v) => o with { IncludeLightmapUvs = v });
        }
        if (target == LvlConvertTarget.Obj)
        {
            options.Boolean("triangulate", "Write triangles instead of the faces' polygons.", o => o.ObjTriangulate, (o, v) => o with { ObjTriangulate = v })
                .Boolean("metadata", "Write comment lines with the face and brush flags, which Cairn reads back.", o => o.ObjMetadata, (o, v) => o with { ObjMetadata = v });
        }
        if (target == LvlConvertTarget.V3m)
            options.Choice("submeshes", "One submesh per brush, room or mover, or one for the whole level.", o => o.V3mGrouping, (o, v) => o with { V3mGrouping = v });
        if (LvlSource.IsXffName(file.Name)) AddNgage(options, target);
        else if (LvlSource.IsLevelName(file.Name) && LvlSource.LooksRf2(file.Head(8))) AddRf2(options);
        return options;
    }

    private static void AddNgage(ConversionOptions<LvlConvertOptions> options, LvlConvertTarget target)
    {
        options.Number("scale", "Red Faction metres per N-Gage unit. The default matches the two games' player sizes.", Exact(XffSpace.MinScale), Exact(XffSpace.MaxScale),
            o => Exact(o.Xff.Scale), (o, v) => o with { Xff = o.Xff with { Scale = (float)v!.Value } });
        if (target is LvlConvertTarget.V3m or LvlConvertTarget.Rfg)
            options.Boolean("copyTextures", "Write the textures the level uses beside the output, each .pcx as the .tga the output names.", o => o.Xff.CopyTextures, (o, v) => o with { Xff = o.Xff with { CopyTextures = v } });
    }

    private static void AddRf2(ConversionOptions<LvlConvertOptions> options)
    {
        double most = LvlRf2Options.NumberLimit;
        ConversionOptions<LvlConvertOptions> Number(string name, string summary, Func<LvlRf2Options, float?> get, Func<LvlRf2Options, float?, LvlRf2Options> set) =>
            options.Number(name, summary, 0, most, o => get(o.Rf2) is { } v ? Exact(v) : null, (o, v) => o with { Rf2 = set(o.Rf2, (float?)v) });
        ConversionOptions<LvlConvertOptions> Boolean(string name, string summary, Func<LvlRf2Options, bool> get, Func<LvlRf2Options, bool, LvlRf2Options> set) =>
            options.Boolean(name, summary, o => get(o.Rf2), (o, v) => o with { Rf2 = set(o.Rf2, v) });

        options.Choice("textureNames", "Give each texture the Red Faction name REDUX's tables match it with, or keep the Red Faction II names (a static mesh or group file then gets the textures beside it).",
            o => o.Rf2.Textures, (o, v) => o with { Rf2 = o.Rf2 with { Textures = v } });
        Number("lightScale", "Multiplies every light's intensity. Above 0.", r => r.LightScale, (r, v) => r with { LightScale = v!.Value });
        Number("lightRangeScale", "Multiplies every light's range: Red Faction II's is where light falls to half, Red Faction's where it ends. Above 0.", r => r.LightRangeScale, (r, v) => r with { LightRangeScale = v!.Value });
        Boolean("lightmapMultiplier", "Multiply every light's intensity by the level's lightmap multiplier.", r => r.ApplyLightmapMultiplier, (r, v) => r with { ApplyLightmapMultiplier = v });
        Boolean("fillLights", "Add up to eight lights where only the baked colours show light.", r => r.FillLights, (r, v) => r with { FillLights = v });
        Number("jumpPadScale", "Multiplies the push of jump pads. Above 0.", r => r.JumpPadScale, (r, v) => r with { JumpPadScale = v!.Value });
        Boolean("coronasToLights", "Add a light for each coloured corona.", r => r.CoronasToLights, (r, v) => r with { CoronasToLights = v });
        Number("coronaRange", "The range of the lights made from coronas. Above 0; left out, it is fitted to the level's baked colours.", r => r.CoronaRange, (r, v) => r with { CoronaRange = v });
        Number("coronaScale", "The intensity scale of the lights made from coronas. Above 0; left out, it is fitted to the level's baked colours.", r => r.CoronaScale, (r, v) => r with { CoronaScale = v });
        Boolean("keepCoronas", "Keep the coronas, as Alpine Faction coronas.", r => r.KeepCoronas, (r, v) => r with { KeepCoronas = v });
        Boolean("clutterAsMeshes", "Place each clutter object as an Alpine Faction static mesh.", r => r.ClutterAsMeshes, (r, v) => r with { ClutterAsMeshes = v });
        Boolean("geoableWithoutDetail", "Clear the detail flag of geoable detail brushes, so that Red Faction can geomod them.", r => r.GeoableWithoutDetail, (r, v) => r with { GeoableWithoutDetail = v });
        Boolean("dropInvisibleTriggerBrushes", "Leave out the breakable invisible brushes that only trigger events.", r => r.DropInvisibleTriggerBrushes, (r, v) => r with { DropInvisibleTriggerBrushes = v });
    }

    private static ConversionOptions<LvlConvertOptions> CubeOptions(FileInput file)
    {
        var game = s_games.GetValue(file, f => new(LvlConvertJobs.CubeGameOf(f.ReadAll(), f.Name))).Value;
        bool grid = CgzReader.HasExtension(file.Name);
        var defaults = new CubeConvertOptions { NamePrefix = CubeConvertOptions.DefaultNamePrefix(file.Name) };
        var kinds = CubeObjectChoices.For(game).Select(c => c.Kind).ToList();
        ConversionOptions<LvlConvertOptions> options = new(new LvlConvertOptions { Target = LvlConvertTarget.Rfg, Cube = defaults });
        options.Number("scale", $"Red Faction metres per {(grid ? "cube" : "map unit")}. The default is that of {CubeLevelConversion.GameName(game)}, the map's game.", Exact(CubeConvertOptions.MinScale), Exact(CubeConvertOptions.MaxScale),
            o => Exact(o.Cube.ScaleFor(game)), (o, v) => o with { Cube = o.Cube with { Scale = (float)v!.Value } });
        // a .cgz has one size of cube
        if (!grid)
            options.Integer("detailLevel", $"The smallest cube kept, in map units: {string.Join(", ", CubeConvertOptions.DetailLevels)}. Higher values give fewer brushes and blockier shapes.", CubeConvertOptions.DetailLevels[0], CubeConvertOptions.DetailLevels[^1],
                o => o.Cube.DetailLevel, (o, v) => o with { Cube = o.Cube with { DetailLevel = v!.Value } });
        options.Boolean("copyTextures", "Write each texture the map uses beside the group file, as the .tga its faces name.", o => o.Cube.CopyTextures, (o, v) => o with { Cube = o.Cube with { CopyTextures = v } });
        // the older games' textures are images only
        if (!grid)
            options.Boolean("materialMaps", "Write an .atx for each texture that has more than an image (normal, specular, height and glow maps, scrolling, a colour), shown by Alpine Faction 1.6.0 and later. Needs copyTextures.", o => o.Cube.MaterialMaps, (o, v) => o with { Cube = o.Cube with { MaterialMaps = v } });
        return options
            .Text("namePrefix", $"Put before the name of each texture, skin and mesh written: up to {CubeConvertOptions.MaxNamePrefixLength} letters, digits, _ or -; empty for none.", o => o.Cube.NamePrefix, (o, v) => o with { Cube = o.Cube with { NamePrefix = v! } })
            .Choices("objects", "The kinds of objects to carry.", o => CubeObjectChoices.Of(o.Cube.Objects, game), (o, v) => o with { Cube = o.Cube with { Objects = CubeObjectChoices.With(o.Cube.Objects, v, game) } },
                except: [.. Enum.GetValues<CubeObjectKinds>().Where(k => !kinds.Contains(k))]);
    }

    /// <summary>A number as it is written in the code: 2.35, not the 2.3499999 it is stored as.</summary>
    private static double Exact(float value) => double.Parse(value.ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
}
#endif
