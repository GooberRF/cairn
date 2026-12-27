#if CAIRN_MODULE_RFA
using System.Globalization;
using Cairn.Formats;
using Cairn.Formats.Gltf;
using Cairn.Formats.XForge;
using Cairn.Rfa.Animation;
using Cairn.Rfa.Editing;
using Cairn.Rfa.Formats.Legacy;
using Cairn.Rfa.Formats.Rfa;
using Cairn.Rfa.Formats.V3d;
using Cairn.Rfa.Interchange;
using Cairn.Rfa.Linting;
using Cairn.Rfa.Retarget;

namespace Cairn.Automation.Handlers;

/// <summary>
/// The animation module's conversions of meshes, glTF and OBJ: a mesh to glTF or OBJ, a read-only mesh to the format the
/// game loads, and glTF or OBJ to meshes, clips or each other. Each option is a choice of the window's dialog.
/// </summary>
internal sealed class MeshConversions : IModelConversions
{
    /// <summary>The choices of every conversion here and in <see cref="ClipHandler"/>, each with the default of the Core option it sets.</summary>
    internal sealed record Job
    {
        public GltfExportOptions Gltf { get; init; } = new();

        /// <summary>The OBJ export's options; its level of detail counts only without <see cref="AllLods"/>.</summary>
        public ObjMeshExportOptions Obj { get; init; } = new();

        public bool AllLods { get; init; } = new ObjMeshExportOptions().Lod is null;

        public bool Textures { get; init; } = true;

        /// <summary>The import's options; those the OBJ import has too are taken from here for it.</summary>
        public GltfMeshImportOptions Import { get; init; } = new();

        public ObjMeshImportOptions ImportObj { get; init; } = new();

        public GltfAnimationImportOptions Clip { get; init; } = new();

        public ReduceOptions Reduce { get; init; } = new();

        public bool ReduceKeys { get; init; }

        public LegacyConvertOptions Legacy { get; init; } = LegacyConvertOptions.Default;

        /// <summary>A mesh by path or name: the skeleton to keep, or the one clips are for.</summary>
        public string? Mesh { get; init; }

        /// <summary>Clips by path or name, or the animations to import.</summary>
        public IReadOnlyList<string> Clips { get; init; } = [];

        public string? ReferenceClip { get; init; }
    }

    private const string WhereNamed = "a path, or the name of one in the same packfile, the search folders or the game";

    private const double MaxScale = 1_000_000, MaxDistance = 1_000_000;

    private static ConversionOptions<Job> None => new(new Job());

    // the interactive export of the window; a .glb's images are always PNG
    internal static ConversionOptions<Job> GltfOptions(ConversionOptions<Job> options, bool binary, bool clips)
    {
        options.Boolean("geometry", "Write the mesh; false writes only the skeleton with its collision spheres, prop points and animations.", j => j.Gltf.IncludeMesh, (j, v) => j with { Gltf = j.Gltf with { IncludeMesh = v } })
            .Integers("lods", "The levels of detail to write, 0 the most detailed; all of them when left out.", 0, null, j => j.Gltf.Lods?.ToList(), (j, v) => j with { Gltf = j.Gltf with { Lods = [.. v] } })
            .Boolean("collisionSpheres", "Write the collision spheres.", j => j.Gltf.IncludeCollisionSpheres, (j, v) => j with { Gltf = j.Gltf with { IncludeCollisionSpheres = v } })
            .Boolean("propPoints", "Write the prop points.", j => j.Gltf.IncludePropPoints, (j, v) => j with { Gltf = j.Gltf with { IncludePropPoints = v } })
            .Boolean("textures", "Write the textures as images.", j => j.Textures, (j, v) => j with { Textures = v });
        if (!binary)
            options.Choice("textureFormat", "How the textures are written; tga is outside the glTF standard.", j => j.Gltf.TextureFormat, (j, v) => j with { Gltf = j.Gltf with { TextureFormat = v } });
        if (clips)
        {
            options.Texts("clips", $"More clips to write as animations, each {WhereNamed}, with as many bones as the mesh.", j => j.Clips, (j, v) => j with { Clips = v })
                .Boolean("keyExtras", "Write each clip's own keys too, so that importing it back is exact.", j => j.Gltf.WriteKeyExtras, (j, v) => j with { Gltf = j.Gltf with { WriteKeyExtras = v } });
        }
        return options;
    }

    private static ConversionOptions<Job> ObjOptions(ConversionOptions<Job> options) => options
        .Boolean("allLods", "Write every level of detail, each as objects of its own, instead of one.", j => j.AllLods, (j, v) => j with { AllLods = v })
        .Integer("lod", "The level of detail to write, 0 the most detailed (when allLods is false).", 0, null, j => j.Obj.Lod, (j, v) => j with { Obj = j.Obj with { Lod = v } })
        .Boolean("textures", "Write the textures as PNG files.", j => j.Textures, (j, v) => j with { Textures = v })
        .Boolean("metadata", "Write Cairn's comment lines, which keep what OBJ cannot hold for importing back.", j => j.Obj.WriteMetadata, (j, v) => j with { Obj = j.Obj with { WriteMetadata = v } });

    private static ConversionOptions<Job> ImportOptions(bool fromObj, bool character)
    {
        var options = None.Number("scale", "Multiplies every position.", 0, MaxScale, j => Plain(j.Import.Scale), (j, v) => j with { Import = j.Import with { Scale = (float)v!.Value } }, aboveMin: true);
        if (fromObj) options.Boolean("zUp", "The file has Z pointing up instead of Y.", j => j.ImportObj.ZUp, (j, v) => j with { ImportObj = j.ImportObj with { ZUp = v } });
        options.Choice("textureNames", "The extension of the texture names: tga for all, as the game's own meshes have, or as the file has it.", j => j.Import.TextureNames, (j, v) => j with { Import = j.Import with { TextureNames = v } })
            .Numbers("lodDistances", "The distances in metres the levels of detail start at, when the file has none.", 0, MaxDistance, j => [.. j.Import.DefaultLodDistances.Select(Plain)],
                (j, v) => j with { Import = j.Import with { DefaultLodDistances = [.. v.Select(d => (float)d)] } });
        if (fromObj) options.Boolean("useMetadata", "Use Cairn's comment lines, if the file has them.", j => j.ImportObj.UseMetadata, (j, v) => j with { ImportObj = j.ImportObj with { UseMetadata = v } });
        if (character)
        {
            options.Text("keepSkeletonFrom", $"A character mesh whose bones, collision spheres and prop points are used: {WhereNamed}."
                + (fromObj ? " An OBJ has no bones, so without it the character has none." : string.Empty), j => j.Mesh, (j, v) => j with { Mesh = v });
        }
        return options;
    }

    private static ConversionOptions<Job> ClipOptions() => None
        .Text("mesh", $"The character mesh the clips are for: {WhereNamed}. When left out, one named like the file, or the first with as many bones.", j => j.Mesh, (j, v) => j with { Mesh = v })
        .Texts("animations", "The names of the animations to convert; all of them when empty.", j => j.Clips, (j, v) => j with { Clips = v })
        .Text("referenceClip", $"A clip whose first pose the bones without an animation hold: {WhereNamed}. When left out, they hold the mesh's own pose.", j => j.ReferenceClip, (j, v) => j with { ReferenceClip = v })
        .Number("weight", "The bones' weight, when the file has none.", 0, 1000, j => Plain(j.Clip.DefaultWeight), (j, v) => j with { Clip = j.Clip with { DefaultWeight = (float)v!.Value } })
        .Integer("startTick", "The time of the first key, when the file has none (4800 ticks are a second).", 0, 1_000_000, j => j.Clip.StartTick, (j, v) => j with { Clip = j.Clip with { StartTick = v!.Value } })
        .Integer("sampleStepTicks", "The time between keys where the motion has to be sampled.", 1, 1_000_000, j => j.Clip.SampleStepTicks, (j, v) => j with { Clip = j.Clip with { SampleStepTicks = v!.Value } })
        .Integer("version", "The clip version, when the file has none.", 7, 8, j => j.Clip.Version, (j, v) => j with { Clip = j.Clip with { Version = v!.Value } })
        .Integer("rampIn", "The ramp in ticks, when the file has none.", 0, 1_000_000, j => j.Clip.RampIn, (j, v) => j with { Clip = j.Clip with { RampIn = v!.Value } })
        .Integer("rampOut", "The ramp out ticks, when the file has none.", 0, 1_000_000, j => j.Clip.RampOut, (j, v) => j with { Clip = j.Clip with { RampOut = v!.Value } })
        .Boolean("reduceKeys", "Leave out keys the motion does not need.", j => j.ReduceKeys, (j, v) => j with { ReduceKeys = v })
        .Number("rotationTolerance", "The most a rotation may change when keys are left out, in degrees.", 0, 180, j => Plain(j.Reduce.RotationToleranceDegrees), (j, v) => j with { Reduce = j.Reduce with { RotationToleranceDegrees = (float)v!.Value } })
        .Number("positionTolerance", "The most a position may change when keys are left out, in metres.", 0, 1000, j => Plain(j.Reduce.PositionTolerance), (j, v) => j with { Reduce = j.Reduce with { PositionTolerance = (float)v!.Value } })
        .Boolean("useKeyExtras", "Take a clip's own keys from a file Cairn exported, if they still fit.", j => j.Clip.UseKeyExtras, (j, v) => j with { Clip = j.Clip with { UseKeyExtras = v } });

    private static ConversionOptions<Job> LegacyOptions(LegacyMesh? mesh)
    {
        if (mesh?.Xff is not null)
        {
            return None.Number("scale", "Metres a unit of the scene is.", Plain(XffSpace.MinScale), Plain(XffSpace.MaxScale), j => Plain(j.Legacy.XffScale), (j, v) => j with { Legacy = j.Legacy with { XffScale = (float)v!.Value } })
                .Boolean("textures", "Write the textures found beside the scene.", j => j.Legacy.XffWriteTextures, (j, v) => j with { Legacy = j.Legacy with { XffWriteTextures = v } });
        }
        return mesh is { IsRedFactionII: true }
            ? None.Choice("textureNames", "Translate the texture names to Red Faction's, or keep them and write the textures from the .peg packs.", j => j.Legacy.Rf2Textures, (j, v) => j with { Legacy = j.Legacy with { Rf2Textures = v } })
            : None;
    }

    // 0.1f as 0.1, not 0.10000000149
    private static double Plain(float value) => double.Parse(value.ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    // ── What a file converts to ─────────────────────────────────────────────

    public IReadOnlyList<ConversionSpec> Conversions(FileInput file)
    {
        string name = file.Name;
        if (RfaConversions.IsClip(name)) return [];
        if (LegacyMeshSupport.IsLegacyName(name) || LegacyMeshSupport.IsXffName(name))
        {
            var mesh = Legacy(file);
            // the content decides which kind it is, the name only when it cannot be read
            return [.. RfaConversions.TargetsFor(name, LegacyMeshSupport.IsXffName(name) ? file.ReadAll() : [])
                .Select(t => t.Extension is ".v3m" or ".v3c" && mesh is { Xff: null } ? RfaConversions.LegacyTarget(LegacyMeshSupport.TargetExtension(mesh)) : t)
                .Select(t => new ConversionSpec(t, OptionsFor(name, t.Extension, mesh).Specs))];
        }
        var targets = RfaConversions.IsGltf(name) ? [.. RfaConversions.GltfImports, .. RfaConversions.TargetsFor(name)] : RfaConversions.TargetsFor(name);
        return [.. targets.Select(t => new ConversionSpec(t, OptionsFor(name, t.Extension, null).Specs))];
    }

    private static ConversionOptions<Job> OptionsFor(string name, string target, LegacyMesh? legacy)
    {
        bool model = RfaConversions.IsGltf(name) || RfaConversions.IsObj(name);
        return target switch
        {
            ".rfa" => ClipOptions(),
            ".v3m" or ".v3c" => model ? ImportOptions(RfaConversions.IsObj(name), target == ".v3c") : LegacyOptions(legacy),
            ".obj" => ObjOptions(model ? ImportOptions(false, false) : None),
            _ => GltfOptions(model ? ImportOptions(true, true) : None, target == ".glb", clips: !model),
        };
    }

    private static LegacyMesh? Legacy(FileInput file) => LegacyMeshSupport.TryRead(file.ReadAll(), file.Name, out var mesh, out _) ? mesh : null;

    // ── Converting ──────────────────────────────────────────────────────────

    public ConversionPlan Convert(FileInput file, string target, JsonObject? options, Session session)
    {
        string name = file.Name, extension = "." + target;
        bool legacy = LegacyMeshSupport.IsLegacyName(name) || LegacyMeshSupport.IsXffName(name);
        var job = OptionsFor(name, extension, legacy ? Legacy(file) : null).Read(options);
        return ModelConversions.Refusals(file, () =>
        {
            if (RfaConversions.IsGltf(name)) return extension == ".rfa" ? ToClips(file, job, session) : FromGltf(file, extension, job, session);
            if (RfaConversions.IsObj(name)) return FromObj(file, extension, job, session);
            if (extension is ".v3m" or ".v3c") return FromLegacy(file, job, session);
            var mesh = session.OpenMesh(file);
            string made = RfaConversions.ExportStem(name) + extension;
            return extension == ".obj" ? ToObj(mesh, made, job) : ToGltf(mesh, made, [], job, file, session);
        });
    }

    /// <summary>A mesh as glTF, with <paramref name="clips"/> and those the options name.</summary>
    internal static ConversionPlan ToGltf(OpenedMesh mesh, string fileName, IReadOnlyList<GltfExportClip> clips, Job job, FileInput near, Session session)
    {
        int bones = mesh.Mesh.Bones.Length;
        if (job.Gltf.IncludeMesh && job.Gltf.Lods is { Count: 0 }) throw AutomationException.Usage("Choose at least one level of detail in 'lods', or set 'geometry' to false for the skeleton only.");
        if (!job.Gltf.IncludeMesh && bones == 0) throw AutomationException.Failed($"{mesh.Name} is a static mesh without a skeleton: export its geometry.");
        int lods = mesh.Mesh.Submeshes.Select(s => s.Lods.Length).DefaultIfEmpty(0).Max();
        if (job.Gltf.IncludeMesh && job.Gltf.Lods is { } chosen && chosen.Any(l => l >= lods)) throw AutomationException.Usage($"{mesh.Name} has no level of detail {chosen.First(l => l >= lods)}: it has {lods}.");
        if (job.Clips.Count > 0 && bones == 0) throw AutomationException.Failed($"{mesh.Name} is a static mesh without a skeleton, so it carries no animations.");
        var more = new List<GltfExportClip>();
        foreach (string given in job.Clips)
        {
            var (name, clip) = session.FindClip(given, near);
            if (clip.BoneCount != bones) throw AutomationException.Failed($"The clip {name} has {clip.BoneCount} bones and {mesh.Name} has {bones}: they do not belong together.");
            more.Add(new(name, clip));
        }
        bool binary = fileName.EndsWith(".glb", StringComparison.OrdinalIgnoreCase);
        var result = GltfExport.Export(mesh.Mesh, [.. clips, .. more], job.Gltf with { TextureResolver = job.Textures ? mesh.Textures : null });
        return new ConversionPlan(Planned(binary ? [(fileName, GltfWriter.ToGlb(result.Document))] : GltfWriter.GltfFiles(result.Document, fileName)),
            [.. result.Notes().Select(n => n.IsWarning ? ConversionNotes.Changed(n.Text) : ConversionNotes.Note(n.Text))]);
    }

    private static ConversionPlan ToObj(OpenedMesh mesh, string fileName, Job job)
    {
        if (!mesh.Mesh.Submeshes.Any(s => s.Lods.Any(l => l.Batches.Any(b => b.TriangleCount > 0)))) throw AutomationException.Failed($"{mesh.Name} has no triangles to export.");
        var result = ObjMeshExport.Export(mesh.Mesh, job.Obj with { Lod = job.AllLods ? null : job.Obj.Lod, TextureResolver = job.Textures ? mesh.Textures : null, SourceName = mesh.Name });
        return new ConversionPlan(Planned(ObjMeshExport.Files(fileName, result)), [.. result.Notes().Select(ConversionNotes.Changed)]);
    }

    private static ConversionPlan FromLegacy(FileInput file, Job job, Session session)
    {
        // read first: a mesh that cannot be read says why
        var source = session.OpenMesh(file).Source!;
        var siblings = Session.SiblingsOf(file);
        var read = siblings ?? MeshSiblings.ForFolder(Path.GetDirectoryName(file.DiskPath!)!);
        var options = job.Legacy with { TexturePacks = LegacyMeshResolvers.PacksFor(source, file.Name, file.DiskPath, siblings) };
        var result = LegacyMeshSupport.Convert(file.ReadAll(), file.Name, read.Read, options);
        return new ConversionPlan(Planned(result.AllFiles), Approximated(result.Report, result.OutputName));
    }

    /// <summary>
    /// The report of a read-only format's conversion: information, as in the window's problem list, but for what the rules
    /// warn of in the result, which starts with its name.
    /// </summary>
    internal static IReadOnlyList<Finding> Approximated(IEnumerable<string> report, string outputName) =>
        [.. report.Select(r => r.StartsWith(outputName + ": ", StringComparison.Ordinal) ? ConversionNotes.Changed(r) : ConversionNotes.Note(r))];

    private static ConversionPlan FromGltf(FileInput file, string extension, Job job, Session session)
    {
        var doc = GltfReader.Read(file.ReadAll(), file.Name, ModelConversions.Companions(file));
        var import = job.Import;
        if (extension is ".v3m" or ".v3c")
        {
            import = import with
            {
                Kind = extension == ".v3c" ? V3dKind.Character : V3dKind.StaticMesh,
                KeepSkeletonFrom = job.Mesh is { } keep ? session.FindCharacter(keep, file).Mesh : null,
            };
        }
        var result = GltfMeshImport.Import(doc, import, file.Name);
        return Imported(file, extension, result.Mesh, result.Issues, MeshImportFixes.ForGltf, job, session);
    }

    private static ConversionPlan FromObj(FileInput file, string extension, Job job, Session session)
    {
        var source = ObjMeshImport.Read(file.ReadAll(), file.Name, ModelConversions.Companions(file));
        bool mesh = extension is ".v3m" or ".v3c";
        var result = ObjMeshImport.Import(source, job.ImportObj with
        {
            // for glTF the file's own comment lines say which kind it is
            Kind = !mesh ? null : extension == ".v3c" ? V3dKind.Character : V3dKind.StaticMesh,
            KeepSkeletonFrom = job.Mesh is { } keep ? session.FindCharacter(keep, file).Mesh : null,
            Scale = job.Import.Scale, TextureNames = job.Import.TextureNames, DefaultLodDistances = job.Import.DefaultLodDistances,
        }, file.Name);
        // the window's text names its tick box
        return Imported(file, extension, result.Mesh, result.Issues, code => code == "MI017" ? "Name a character mesh in the option 'keepSkeletonFrom', or make a static mesh (v3m)." : MeshImportFixes.ForObj(code), job, session);
    }

    /// <summary>An imported mesh, with what the import and the mesh rules say of it, or as glTF or OBJ.</summary>
    private static ConversionPlan Imported(FileInput file, string extension, V3dFile? mesh, IEnumerable<MeshImportIssue> issues, Func<string, string> fix, Job job, Session session)
    {
        IReadOnlyList<Finding> report = [.. issues.Select(i => new Finding(i.Code,
            i.Severity switch { MeshImportSeverity.Error => Severity.Error, MeshImportSeverity.Warning => Severity.Warning, _ => Severity.Info }, i.Message)
        {
            Help = fix(i.Code) is { Length: > 0 } help ? help : null,
        })];
        if (mesh is null || report.Any(f => f.Severity == Severity.Error)) return new ConversionPlan([], report);
        var opened = new OpenedMesh(file.Name, mesh, null, session.ResolverFor(file));
        if (extension is ".v3m" or ".v3c")
        {
            string name = RfaConversions.ImportStem(file.Name) + (mesh.Kind == V3dKind.Character ? ".v3c" : ".v3m");
            var problems = MeshLinter.Analyze(mesh, new MeshLintContext { FileName = name, Resolver = opened.Textures }).ToList();
            var notes = MeshHandler.TextureNotes(problems.Select(p => p.Code), session).Select(ConversionNotes.Note);
            return new ConversionPlan(Planned([(name, V3dWriter.Write(mesh))]), [.. report, .. problems.Select(p => RfaFindings.From(p, readOnly: false) with { Output = name }), .. notes]);
        }
        string made = RfaConversions.ConvertedStem(file.Name) + extension;
        var plan = extension == ".obj" ? ToObj(opened, made, job) : ToGltf(opened, made, [], job with { Gltf = job.Gltf with { Generator = "Cairn" } }, file, session);
        return plan with { Report = [.. report, .. plan.Report] };
    }

    /// <summary>A glTF's animations as clips, one file each.</summary>
    private static ConversionPlan ToClips(FileInput file, Job job, Session session)
    {
        var doc = GltfReader.Read(file.ReadAll(), file.Name, ModelConversions.Companions(file));
        var names = GltfAnimationImport.ListAnimations(doc);
        if (names.Length == 0) throw AutomationException.Failed($"'{file.Name}' has no animations.");
        if (job.Clips.FirstOrDefault(c => !names.Contains(c, StringComparer.OrdinalIgnoreCase)) is { } unknown)
            throw AutomationException.Usage($"'{file.Name}' has no animation named '{unknown}'. It has {string.Join(", ", names.Take(20))}{(names.Length > 20 ? $" and {names.Length - 20} more" : string.Empty)}.");

        int bones = GltfAnimationImport.SourceSkeleton(doc).Nodes.Length;
        var mesh = job.Mesh is { } given ? session.FindCharacter(given, file) : session.CharacterFor(file.Name, bones)
            ?? throw AutomationException.Failed($"No character mesh for '{file.Name}' was found: a clip is laid out for a mesh's skeleton. Name the mesh in the option 'mesh'.");
        var skeleton = Skeleton.FromFile(mesh.Mesh);
        var map = GltfAnimationImport.MapBones(doc, skeleton);
        var problems = map.Validate().Where(p => p.Severity == BoneMapSeverity.Error).ToList();
        if (problems.Count > 0) return new ConversionPlan([], [.. problems.Select(p => ConversionNotes.Blocked($"The bones of '{file.Name}' do not fit those of {mesh.Name}: {p.Message}"))]);

        var options = job.Clip with
        {
            BoneMap = map, Reduce = job.ReduceKeys ? job.Reduce : null,
            ReferenceClip = job.ReferenceClip is { } reference ? Reference(session.FindClip(reference, file), mesh) : null,
        };
        var report = new List<Finding> { ConversionNotes.Note($"The clips are for the skeleton of {mesh.Name}.") };
        var files = new List<(string, byte[])>();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < names.Length; i++)
        {
            if (job.Clips.Count > 0 && !job.Clips.Contains(names[i], StringComparer.OrdinalIgnoreCase)) continue;
            foreach (var clip in GltfAnimationImport.Import(doc, skeleton, options with { AnimationIndex = i }, file.Name))
            {
                string stem = RfaConversions.SafeFileName(clip.Name), name = stem + ".rfa";
                for (int n = 2; !used.Add(name); n++) name = $"{stem} ({n}).rfa";
                files.Add((name, RfaWriter.Write(clip.Clip)));
                report.AddRange(clip.Report.Warnings.Select(w => ConversionNotes.Changed($"{name}: {w}")));
                if (clip.Report.UnusedNodes.Length > 0)
                    report.Add(ConversionNotes.LeftOut($"{name}: Animated nodes no bone follows (their motion is dropped): {string.Join(", ", clip.Report.UnusedNodes)}"));
            }
        }
        return new ConversionPlan(Planned(files), report);
    }

    private static RfaClip Reference((string Name, RfaClip Clip) clip, OpenedMesh mesh) => clip.Clip.BoneCount == mesh.Mesh.Bones.Length ? clip.Clip
        : throw AutomationException.Failed($"The reference clip {clip.Name} has {clip.Clip.BoneCount} bones and {mesh.Name} has {mesh.Mesh.Bones.Length}.");

    internal static IReadOnlyList<PlannedFile> Planned(IEnumerable<(string Name, byte[] Bytes)> files) => [.. files.Select(f => new PlannedFile(f.Name, f.Bytes))];
}
#endif
