#if CAIRN_MODULE_VFX
using System.Globalization;
using Cairn.Rfa.Formats.Legacy;
using Cairn.Vfx.Animation;
using Cairn.Vfx.Formats;
using Cairn.Vfx.Interchange;
using Cairn.Vfx.Linting;
using Cairn.Vfx.Rfe;

namespace Cairn.Automation.Handlers;

/// <summary>Effects (.vfx), and Red Faction II's (.rfe), which are only read and converted.</summary>
public sealed class VfxHandler : IFormatHandler
{
    public string Id => "vfx";

    public string Title => "Effect";

    public IReadOnlyList<string> Extensions { get; } = [".vfx", RfeReader.Extension];

    public FormatCapabilities Capabilities => FormatCapabilities.Inspect | FormatCapabilities.Check | FormatCapabilities.Convert | FormatCapabilities.Fix | FormatCapabilities.Save;

    public FormatCapabilities CapabilitiesOf(string extension) => extension == ".vfx" ? Capabilities : Capabilities & ~(FormatCapabilities.Fix | FormatCapabilities.Save);

    private static readonly ConversionOptions<RfeConvertOptions> RfeOptions = new ConversionOptions<RfeConvertOptions>(RfeConvertOptions.Default)
        .Choice("textureNames", "Translate the texture names to Red Faction's, or keep them and write the textures from the .peg packs.", o => o.Textures, (o, v) => o with { Textures = v });

    public IReadOnlyList<ConversionSpec> Conversions(FileInput file) =>
        [.. VfxConversions.TargetsFor(file.Name).Select(t => new ConversionSpec(t, t == VfxConversions.RfeTarget ? RfeOptions.Specs : []))];

    public ConversionPlan Convert(FileInput file, string target, JsonObject? options, Session session)
    {
        byte[] bytes = file.ReadAll();
        try
        {
            if (target != "vfx") return Plan(VfxGltfExport.Files(VfxReader.Read(bytes, file.Name), Path.GetFileNameWithoutExtension(file.Name) + "." + target), []);
            var effect = RfeReader.Read(bytes, file.Name);
            var result = RfeToVfx.Convert(effect, file.Name, RfeOptions.Read(options) with { TexturePacks = Around(file).PacksFor(file.Name, effect) });
            var plan = Plan(result.AllFiles, [.. VfxConversions.Diagnostics(result, file.Name).Select(d => new Finding(d.Code, Severities.From(d.Severity), d.Message) { Help = d.Help })]);
            return plan with
            {
                Renamed = taken => Plan([(Rf2ClipOutputs.FreeName(result.OutputName, taken), result.Bytes), .. result.Textures.Select(t => (t.Name, t.Bytes))], []).Files,
            };
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or OverflowException)
        {
            throw AutomationException.Failed($"'{file.Name}' could not be converted: {ex.Message}", ex);
        }
    }

    private static ConversionPlan Plan(IEnumerable<(string Name, byte[] Bytes)> files, IReadOnlyList<Finding> report) => new([.. files.Select(f => new PlannedFile(f.Name, f.Bytes))], report);

    /// <summary>The files beside the effect: its folder, or the rest of its packfile.</summary>
    private static RfeSurroundings Around(FileInput file) => file.Container is not { } container ? RfeSurroundings.ForFolder(file.DiskPath!)
        : new(Path.GetFileName(container.Path), [.. container.Entries.Select(e => e.Name)], (name, count) =>
        {
            if (string.IsNullOrEmpty(name) || container.Find(name)?.ToInput() is not { } entry) return null;
            try { return count == int.MaxValue ? entry.ReadAll() : entry.Head(count); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or Cairn.Formats.AssetFormatException) { return null; }
        }, RfeTextures.InstallOf(container.Path), container.Path);

    public int Claim(FileInput file)
    {
        byte[] head = file.Head(4);
        return VfxReader.IsEffect(head) || RfeReader.IsEffect(head) ? Claims.Recognised
            : Extensions.Contains(file.Extension) ? Claims.ByName : Claims.NotMine;
    }

    public JsonObject Inspect(FileInput file, Session session, DetailLevel detail)
    {
        byte[] bytes = file.ReadAll();
        return IsRedFactionII(file, bytes) ? Describe(RfeReader.Read(bytes, file.Name), detail) : Describe(VfxReader.Read(bytes, file.Name), detail);
    }

    public IReadOnlyList<Finding> Check(FileInput file, Session session)
    {
        byte[] bytes = file.ReadAll();
        if (IsRedFactionII(file, bytes))
        {
            // Cairn has no rules for these: a file that reads has no problems, a damaged one is reported by the command
            RfeReader.Read(bytes, file.Name);
            return [];
        }
        return [.. Problems(VfxReader.Read(bytes, file.Name), file, session).Select(p => new Finding(p.Code, Severities.From(p.Severity), p.Message)
        {
            Help = p.Help,
            Location = new JsonObject { ["section"] = p.Location.Section, ["material"] = p.Location.Material, ["face"] = p.Location.Face, ["key"] = p.Location.Key },
            Fixes = [.. p.QuickFixes.Select((f, i) => new FindingFix(i.ToString(CultureInfo.InvariantCulture), f.Label))],
        })];
    }

    private static IReadOnlyList<VfxDiagnostic> Problems(VfxFile effect, FileInput file, Session session) =>
        VfxLinter.Lint(effect, new VfxLintContext(file.Name, session.ResolverFor(file)));

    public bool CanChange(FileInput file) => file.Extension == ".vfx" && VfxReader.IsEffect(file.Head(4));

    public byte[] Fix(FileInput file, int finding, int fix, Session session) => BinaryRepair.Apply(file, () =>
    {
        var effect = VfxReader.Read(file.ReadAll(), file.Name);
        return VfxWriter.Write(Problems(effect, file, session)[finding].QuickFixes[fix].Apply(effect));
    });

    public string? RewriteNote(FileInput file) => BinaryRepair.Note(file, bytes => VfxWriter.Write(VfxReader.Read(bytes, file.Name)),
        _ => "The counts in the header are worked out again from what the file holds; every section and value is kept, those Cairn does not know too.");

    public IReadOnlyList<string> CheckNotes(FileInput file, IReadOnlyList<Finding> findings, Session session)
    {
        if (IsRedFactionII(file, file.ReadAll())) return ["Red Faction II effects: there are no rules for them, so only whether the file can be read was checked."];
        // every rule runs, but without a game or search folder a texture the game has is reported as missing
        return !session.HasAssetSources && findings.Any(f => f.Code == VfxRules.TextureNotFound)
            ? [$"Effects: there is no game folder and no search folder, so {VfxRules.TextureNotFound} looked for textures only beside the effect or in its packfile. Give --game-dir or --search."]
            : [];
    }

    public IReadOnlyList<RuleInfo> Rules { get; } =
    [
        .. VfxRules.All.Select(r => new RuleInfo(r.Code, r.Title, Severities.From(r.Severity), r.Help)),
        // what the conversion of a Red Faction II effect reports; the module gives these codes no text
        new("RFE001", "A part of a Red Faction II effect was converted exactly", Severity.Info, "Nothing is lost: the message says how it is stored."),
        new("RFE002", "A part of a Red Faction II effect was approximated", Severity.Info, "Red Faction has no exact counterpart. Compare the converted effect with what the message says."),
        new("RFE003", "A part of a Red Faction II effect was left out", Severity.Info, "Red Faction has nothing for it. The message says what is not in the result."),
    ];

    private static bool IsRedFactionII(FileInput file, byte[] bytes) => RfeReader.IsEffect(bytes) || (RfeReader.HasExtension(file.Name) && !VfxReader.IsEffect(bytes));

    private static JsonObject Describe(VfxFile effect, DetailLevel detail)
    {
        var json = new JsonObject
        {
            ["kind"] = "Red Faction effect",
            ["readOnly"] = false,
            ["version"] = "0x" + effect.Version.ToString("X", CultureInfo.InvariantCulture),
            ["endFrame"] = effect.EndFrame,
            ["seconds"] = Math.Round(effect.EndFrame / (double)VfxTime.FramesPerSecond, 3),
            ["sections"] = effect.Sections.Length,
        };
        foreach (var kind in effect.Sections.GroupBy(KindOf)) json[kind.Key + "Count"] = kind.Count();
        if (detail == DetailLevel.Brief) return json;

        // a "$" name is filled in by the game: it is no file
        var textures = effect.Sections.SelectMany(Textures).OfType<string>().Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        json["references"] = JsonOutput.Array(textures.Where(n => !n.StartsWith('$')));
        if (textures.Exists(n => n.StartsWith('$'))) json["filledInByTheGame"] = JsonOutput.Array(textures.Where(n => n.StartsWith('$')));
        json["sectionList"] = new JsonArray([.. effect.Sections.Select((s, i) => Section(s, i, detail))]);
        if (!effect.Notes.IsDefaultOrEmpty) json["notes"] = JsonOutput.Array(effect.Notes);
        return json;
    }

    private static JsonObject Describe(RfeFile effect, DetailLevel detail)
    {
        var json = new JsonObject
        {
            ["kind"] = "Red Faction II effect",
            ["readOnly"] = true,
            ["version"] = RfeReader.Version,
            ["seconds"] = Math.Round(effect.Duration, 3),
            ["meshCount"] = effect.Meshes.Length,
            ["particlesCount"] = effect.Emitters.Length,
            ["materialCount"] = effect.Materials.Length,
            ["convertsTo"] = ".vfx",
        };
        if (detail == DetailLevel.Brief) return json;

        json["references"] = JsonOutput.Array(effect.Textures.Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase));
        var facts = RfeFacts.Describe(effect).Where(f => detail == DetailLevel.Full || f.Section == "Effect").GroupBy(f => f.Section);
        json["facts"] = new JsonObject(facts.Select(g => new KeyValuePair<string, JsonNode?>(g.Key, FileFacts.Rows(g.Select(f => (f.Label, f.Value))))));
        return json;
    }

    private static string KindOf(VfxSection section) => section switch
    {
        VfxMesh => "mesh",
        VfxMaterial => "material",
        VfxParticleSystem => "particles",
        VfxDummy => "dummy",
        VfxLight => "light",
        VfxSpacewarp => "spacewarp",
        _ => "other",
    };

    // before version 0x40000 the materials are inside the meshes and particle systems
    private static IEnumerable<string?> Textures(VfxSection section) => section switch
    {
        VfxMaterial m => [m.Texture0?.Name, m.Texture1?.Name, m.ReflectionTexture],
        VfxMesh { InlineMaterials: { } inline } => inline.SelectMany(m => new[] { m.Texture0?.Name, m.Texture1?.Name, m.ReflectionTexture }),
        VfxParticleSystem { InlineMaterial: { } m } => [m.Texture0, m.Texture1],
        _ => [],
    };

    private static JsonObject Section(VfxSection section, int index, DetailLevel detail)
    {
        // the index is what a finding's location names
        var json = new JsonObject { ["section"] = index, ["kind"] = KindOf(section) };
        bool full = detail == DetailLevel.Full;
        void Named(string name, string parent)
        {
            json["name"] = name;
            if (full) json["parent"] = parent;
        }
        switch (section)
        {
            case VfxMesh m:
                Named(m.Name, m.Parent);
                json["vertices"] = m.NumVertices;
                json["faces"] = m.Faces.Length;
                json["frames"] = m.Frames.Length;
                if (!full) break;
                json["flags"] = "0x" + m.Flags.ToString("X", CultureInfo.InvariantCulture);
                if (m.MaterialIndices is { } slots) json["materials"] = new JsonArray([.. slots.Select(s => JsonValue.Create(s))]);
                if (m.StartTime is { } start && float.IsFinite(start)) json["startTime"] = start;
                if (m.EndTime is { } end && float.IsFinite(end)) json["endTime"] = end;
                break;
            case VfxMaterial m:
                json["type"] = m.Type switch { 0 => "image", 1 => "two images mixed", 2 => "colour", _ => m.Type.ToString(CultureInfo.InvariantCulture) };
                json["textures"] = JsonOutput.Array(Textures(m).OfType<string>().Where(n => n.Length > 0));
                if (full) json["additive"] = m.Additive is not (null or 0);
                break;
            case VfxParticleSystem p:
                Named(p.Name, p.Parent);
                json["particles"] = p.ParticleCount;
                json["frames"] = p.Frames.Length;
                if (p.MaterialIndex is { } material) json["material"] = material;
                if (!full) break;
                json["emitterType"] = p.EmitterType;
                json["lifetimeTicks"] = p.Lifetime;
                if (p.Warps.Length > 0) json["spacewarps"] = JsonOutput.Array(p.Warps);
                break;
            case VfxDummy d:
                Named(d.Name, d.Parent);
                json["frames"] = d.Frames.Length;
                break;
            case VfxLight l:
                Named(l.Name, l.Parent);
                json["frames"] = l.Frames.Length;
                break;
            case VfxSpacewarp w:
                Named(w.Name, w.Parent);
                json["frames"] = w.Frames.Length;
                break;
            default:
                json["tag"] = "0x" + section.Tag.ToString("X8", CultureInfo.InvariantCulture);
                break;
        }
        return json;
    }
}
#endif
