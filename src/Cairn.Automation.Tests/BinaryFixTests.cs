using System.Collections.Immutable;
using System.Numerics;
using System.Text.RegularExpressions;
using Cairn.Formats;
using Cairn.Formats.Maths;
using Cairn.Rfa.Editing;
using Cairn.Rfa.Formats.Legacy;
using Cairn.Rfa.Formats.Rfa;
using Cairn.Rfa.Formats.V3d;
using Cairn.Rfa.Linting;
using Cairn.Vfx.Editing;
using Cairn.Vfx.Formats;
using Cairn.Vfx.Linting;
using Cairn.Vfx.Rfe;
using Xunit.Abstractions;

namespace Cairn.Automation.Tests;

/// <summary><c>fix</c> on clips, meshes and effects: the repairs the window offers, on the mistakes the modules' own tests make.</summary>
public sealed class BinaryFixTests(ITestOutputHelper output) : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    private CliRun Fix(string path, params string[] more) => _bench.Run(["fix", path, "--force", "--json", "--max-chars", "10000000", .. more]);

    // ── Clips ────────────────────────────────────────────────────────────────

    private static RfaRotKey Turn(int time, float angle = 0f) => RfaRotKey.Quantize(time, Quat.Conj(Quat.FromAxisAngle(Vector3.UnitY, angle)));

    private static RfaBoneTrack Track(float height = 0.2f)
    {
        var at = new Vector3(0, height, 0);
        return new RfaBoneTrack(10f, [Turn(160), Turn(480, 0.3f), Turn(800, 0.6f)], [RfaPosKey.Constant(160, at), RfaPosKey.Constant(480, at), RfaPosKey.Constant(800, at)]);
    }

    private static RfaClip Good() => new() { Version = 8, StartTime = 160, EndTime = 800, RampIn = 160, RampOut = 160, Bones = [Track(1), Track(), Track()] };

    private static RfaClip Bone(int bone, Func<RfaBoneTrack, RfaBoneTrack> edit) => Good() with { Bones = Good().Bones.SetItem(bone, edit(Good().Bones[bone])) };

    private static RfaClip Rotation(Func<ImmutableArray<RfaRotKey>, ImmutableArray<RfaRotKey>> edit) => Bone(1, b => b with { RotationKeys = edit(b.RotationKeys) });

    private static RfaRotKey Negated(RfaRotKey k) => k with { X = (short)-k.X, Y = (short)-k.Y, Z = (short)-k.Z, W = (short)-k.W };

    private static RfaMorph Morph8(params int[] times) => new([1], times.Length, [.. times], new RfaMorphBounds(Vector3.Zero, Vector3.One), [.. new byte[3 * times.Length]], []);

    public static IEnumerable<(string Code, string Name, byte[] Data)> ClipCases()
    {
        (string, string, byte[]) Case(string code, RfaClip clip) => (code, "a.rfa", RfaWriter.Write(clip));
        yield return Case(ClipRules.NoPositionKeys, Bone(1, b => b with { PositionKeys = [] }));
        yield return Case(ClipRules.NoRotationKeys, Rotation(_ => []));
        yield return Case(ClipRules.SingleRotationKey, Rotation(k => [k[1]]));
        yield return Case(ClipRules.KeyTimesNotIncreasing, Rotation(k => [k[1], k[0], k[2]]));
        yield return Case(ClipRules.KeyTimesNotIncreasing, Good() with { Morph = Morph8(480, 160) });
        yield return Case(ClipRules.KeyOutsideRange, Good() with { EndTime = 640 });
        yield return Case(ClipRules.EndBeforeStart, Good() with { StartTime = 960, RampIn = 0, RampOut = 0 });
        yield return Case(ClipRules.ZeroLength, Good() with { EndTime = 160, RampIn = 0, RampOut = 0 });
        yield return Case(ClipRules.NonFinite, Bone(0, b => b with { Weight = float.NaN }));
        yield return Case(ClipRules.NonFinite, Good() with { Version = 7, Morph = new RfaMorph([1], 1, [], null, [], [new Vector3(float.NaN)]) });
        yield return Case(ClipRules.WeightAboveTen, Bone(0, b => b with { Weight = 20f }));
        yield return Case(ClipRules.ZeroControlPoints, Bone(1, b => b with { PositionKeys = b.PositionKeys.SetItem(1, b.PositionKeys[1] with { InControl = Vector3.Zero }) }));
        yield return Case(ClipRules.NonUnitQuaternion, Rotation(k => k.SetItem(1, k[1] with { W = (short)(k[1].W * 0.98f) })));
        yield return Case(ClipRules.RampsLongerThanClip, Good() with { RampIn = 4000, RampOut = 4000 });
        yield return Case(ClipRules.NegativeRamp, Good() with { RampIn = -1 });
        yield return Case(ClipRules.SignDiscontinuity, Rotation(k => k.SetItem(1, Negated(k[1]))));
        yield return Case(ClipRules.NonZeroPad, Rotation(k => k.SetItem(1, k[1] with { Pad = 9 })));
        yield return Case(ClipRules.SegmentSnaps, Rotation(k => [new RfaRotKey(160, 0, 0, 0, 16384), new RfaRotKey(480, 43, 0, 0, 16384), k[2]]));
        yield return Case(ClipRules.MorphUnplayable, Good() with { Version = 7, Morph = new RfaMorph([1], 0, [], null, [], []) });
    }

    // ── Meshes ───────────────────────────────────────────────────────────────

    /// <summary>The sample character with a second, simpler level of detail.</summary>
    private static V3dFile Figure()
    {
        var mesh = V3dReader.Read(Samples.Read("rfa", "sample_figure.v3c"), "sample_figure.v3c");
        return Submesh(mesh, s => s with { Lods = [s.Lods[0], s.Lods[0]], LodDistances = [0f, 10f] });
    }

    private static V3dFile Replace<T>(V3dFile mesh, Func<T, T> edit) where T : V3dSection
    {
        var section = mesh.Sections.OfType<T>().First();
        return mesh with { Sections = mesh.Sections.SetItem(mesh.Sections.IndexOf(section), edit(section)) };
    }

    private static V3dFile Submesh(V3dFile mesh, Func<V3dSubmesh, V3dSubmesh> edit) => Replace(mesh, edit);

    private static V3dFile Bones(V3dFile mesh, int bone, Func<V3dBone, V3dBone> edit) => Replace<V3dBoneSection>(mesh, s => s with { Bones = s.Bones.SetItem(bone, edit(s.Bones[bone])) });

    private static V3dFile Lod(V3dFile mesh, Func<V3dLod, V3dLod> edit) => Submesh(mesh, s => s with { Lods = s.Lods.SetItem(0, edit(s.Lods[0])) });

    private static V3dFile Prop(V3dFile mesh, Func<V3dPropPoint, V3dPropPoint> edit) => Lod(mesh, l => l with { PropPoints = l.PropPoints.SetItem(0, edit(l.PropPoints[0])) });

    private static FixedString Full(int size) => FixedString.FromBytes([.. Enumerable.Repeat((byte)'x', size)]);

    /// <summary>The figure with its body twice: the game would draw only the second.</summary>
    private static V3dFile TwoBodies()
    {
        var mesh = Figure();
        var body = mesh.Submeshes.First();
        return mesh with
        {
            Header = mesh.Header with { SubmeshCount = 2 },
            Sections = mesh.Sections.Insert(mesh.Sections.IndexOf(body) + 1, body with { Name = FixedString.FromText("second", V3dSubmesh.NameSize) }),
        };
    }

    public static IEnumerable<(string Code, string Name, byte[] Data)> MeshCases()
    {
        (string, string, byte[]) Case(string code, V3dFile mesh) => (code, "a.v3c", V3dWriter.Write(mesh));
        var mesh = Figure();
        yield return Case(MeshRules.HeaderCounts, mesh with { Header = mesh.Header with { CollisionSphereCount = 5, SubmeshCount = 3 } });
        yield return Case(MeshRules.SeveralSubmeshes, TwoBodies());
        yield return Case(MeshRules.BadParent, Bones(mesh, 3, b => b with { ParentIndex = 77 }));
        yield return Case(MeshRules.DuplicateBoneName, Bones(mesh, 3, b => b with { Name = mesh.Bones[2].Name }));
        yield return Case(MeshRules.NameTooLong, Bones(mesh, 3, b => b with { Name = Full(V3dBone.NameSize) }));
        yield return Case(MeshRules.NameTooLong, Replace<V3dCollisionSphere>(mesh, s => s with { Name = Full(V3dCollisionSphere.NameSize) }));
        yield return Case(MeshRules.NameTooLong, Submesh(mesh, s => s with { Name = Full(V3dSubmesh.NameSize) }));
        yield return Case(MeshRules.NameTooLong, Submesh(mesh, s => s with { Materials = s.Materials.SetItem(0, s.Materials[0] with { DiffuseMap = Full(V3dMaterial.NameSize) }) }));
        yield return Case(MeshRules.NameTooLong, Prop(mesh, p => p with { Name = Full(V3dPropPoint.NameSize) }));
        yield return Case(MeshRules.SphereRadius, Replace<V3dCollisionSphere>(mesh, s => s with { Radius = -2f }));
        yield return Case(MeshRules.SphereBone, Replace<V3dCollisionSphere>(mesh, s => s with { BoneIndex = 99 }));
        yield return Case(MeshRules.PropPointBone, Prop(mesh, p => p with { ParentIndex = 99 }));
        yield return Case(MeshRules.LodDistances, Submesh(mesh, s => s with { LodDistances = [10f, 0f] }));
        yield return Case(MeshRules.InvertedBounds, Submesh(mesh, s => s with { AabbMin = s.AabbMin with { X = s.AabbMax.X }, AabbMax = s.AabbMax with { X = s.AabbMin.X } }));
        yield return Case(MeshRules.FlippedPlanes, Lod(mesh, l => l with
        {
            Flags = l.Flags | V3dLod.FlagTrianglePlanes,
            Batches = [.. l.Batches.Select(b => b with { Planes = [.. b.Triangles.Select(t => Plane(b, t))] })],
        }));

        // the plane of a triangle, facing the wrong way
        static V3dPlane Plane(V3dBatch b, V3dTriangle t)
        {
            var normal = Vector3.Normalize(Vector3.Cross(b.Positions[t.B] - b.Positions[t.A], b.Positions[t.C] - b.Positions[t.A]));
            return new V3dPlane(-normal, Vector3.Dot(normal, b.Positions[t.A]));
        }
    }

    // ── Effects ──────────────────────────────────────────────────────────────

    /// <summary>A plane, particles and the image both use.</summary>
    private static VfxFile Effect()
    {
        var file = VfxEdit.AddSection(VfxBuilder.NewFile(), VfxBuilder.ImageMaterial("cairn_placeholder.tga"));
        file = VfxEdit.AddSection(file, VfxPrimitives.Plane("Plane01"));
        return VfxEdit.AddSection(file, VfxBuilder.ParticleSystem("Sparks", 0));
    }

    private static VfxFile Section<T>(VfxFile file, Func<T, T> edit) where T : VfxSection
    {
        int at = file.Sections.IndexOf(file.Sections.OfType<T>().First());
        return file with { Sections = file.Sections.SetItem(at, edit((T)file.Sections[at])) };
    }

    /// <summary>The effect with a material nothing uses before the others, so that taking it out renumbers them.</summary>
    private static VfxFile UnusedFirst()
    {
        var file = Section<VfxMesh>(Effect(), m => m with { MaterialIndices = [.. m.MaterialIndices!.Value.Select(i => i + 1)] });
        file = Section<VfxParticleSystem>(file, p => p with { MaterialIndex = p.MaterialIndex + 1 });
        return file with { Sections = file.Sections.Insert(0, VfxBuilder.ImageMaterial("cairn_placeholder.tga")) };
    }

    public static IEnumerable<(string Code, string Name, byte[] Data)> EffectCases()
    {
        (string, string, byte[]) Case(string code, VfxFile file) => (code, "a.vfx", VfxWriter.Write(file));
        yield return Case(VfxRules.SectionName, Section<VfxMesh>(Effect(), m => m with { Name = "" }));
        yield return Case(VfxRules.SectionName, Section<VfxMesh>(Effect(), m => m with { Name = "SPARKS" }));
        yield return Case(VfxRules.UnusedMaterial, Effect() with { Sections = Effect().Sections.Add(VfxBuilder.ImageMaterial("cairn_placeholder.tga")) });
        yield return Case(VfxRules.UnusedMaterial, UnusedFirst());
        yield return ("VFX", "Particle_fountain.vfx", VfxWriter.Write(VfxReader.Read(Samples.Read("vfx", "Particle_fountain.vfx"), "Particle_fountain.vfx") with { EndFrame = 1 }));
    }

    // ── What fix does with all of them ───────────────────────────────────────

    /// <summary>What the window makes of a file: the problem's own repair, and the module's writer.</summary>
    private static byte[] AsTheWindow(string name, byte[] data, string message, string title)
    {
        switch (Path.GetExtension(name))
        {
            case ".rfa":
                var clip = RfaReader.Read(data, name);
                return RfaWriter.Write(ClipLinter.Analyze(clip, new ClipLintContext { FileName = name }).First(p => p.Message == message).QuickFixes.First(f => f.Title == title).Apply(clip));
            case ".vfx":
                var effect = VfxReader.Read(data, name);
                return VfxWriter.Write(VfxLinter.Lint(effect).First(p => p.Message == message).QuickFixes.First(f => f.Label == title).Apply(effect));
            default:
                var mesh = V3dReader.Read(data, name);
                return V3dWriter.Write(MeshLinter.Analyze(mesh).First(p => p.Message == message).QuickFixes.First(f => f.Title == title).Apply(mesh));
        }
    }

    /// <summary>Does every repair of every finding by itself; returns their titles, numbers left out.</summary>
    private HashSet<string> EveryRepair(string name, byte[] data, string? code = null, bool compare = true, params string[] more)
    {
        string path = _bench.Write("work/" + name, data);
        var titles = new HashSet<string>(StringComparer.Ordinal);
        foreach (var finding in _bench.Findings(path, more).Where(f => code is null || f["code"]!.ToString().StartsWith(code, StringComparison.Ordinal)))
            foreach (var fix in finding["fixes"]?.AsArray() ?? [])
            {
                File.WriteAllBytes(path, data);
                string title = fix!["title"]!.ToString(), what = $"{name}: {fix["id"]} \"{title}\"";
                var run = Fix(path, ["--fix", fix["id"]!.ToString(), .. more]);
                Assert.True(run.ExitCode == ExitCodes.Success, $"{what}\n{run.Output}{run.Error}");
                Assert.True(run.Json["changed"]!.GetValue<bool>(), what);
                Assert.Contains(run.Json["removed"]!.AsArray(), f => f!["code"]!.ToString() == finding["code"]!.ToString());
                Assert.DoesNotContain(run.Json["added"]!.AsArray(), f => f!["severity"]!.ToString() == "error");
                Assert.Equal(data, File.ReadAllBytes(run.Json["backup"]!.ToString()));
                if (compare) Assert.Equal(AsTheWindow(name, data, finding["message"]!.ToString(), title), File.ReadAllBytes(path));
                titles.Add(Regex.Replace(title, @"-?\d+(\.\d+)?", "#"));
            }
        return titles;
    }

    private static readonly string[] ClipRepairs =
    [
        "Add the missing keys", "Clear the pad words", "Drop the keys outside the range", "Hold the rotation with a key at the start and the end", "Make the keys sign-continuous",
        "Normalise the quaternions", "Re-quantise the keys within unit length", "Set start and end to the first and last key", "Set the control points to Auto (Linear)",
        "Set the ramps to # in, # out", "Set the weight to #", "Sort the keys and drop duplicate times", "Strip the morph (vertex) animation",
    ];

    [Fact]
    public void Every_repair_of_a_clip_removes_its_finding()
    {
        var titles = ClipCases().SelectMany(c =>
        {
            var done = EveryRepair(c.Name, c.Data, c.Code);
            Assert.NotEmpty(done);
            return done;
        }).ToHashSet(StringComparer.Ordinal);
        Assert.Superset(new HashSet<string>(ClipRepairs), titles);

        // against the mesh and the clips of the search folders: bone lengths, and keys from the rest pose
        var mesh = V3dReader.Read(Samples.Read("rfa", "sample_figure.v3c"), "sample_figure.v3c");
        var idle = RfaReader.Read(Samples.Read("rfa", "sample_figure_idle.rfa"), "idle.rfa");
        var bare = RfaWriter.Write(idle with { Bones = idle.Bones.SetItem(3, idle.Bones[3] with { PositionKeys = [] }) });
        string[] search = ["--search", Samples.File("rfa")];
        Assert.Contains("Add the missing keys from the rest pose", EveryRepair("sample_figure_idle.rfa", bare, ClipRules.NoPositionKeys, compare: false, search));
        int limb = Enumerable.Range(0, mesh.Bones.Length).First(b => mesh.Bones[b].ParentIndex >= 0 && idle.Bones[b].PositionKeys[0].Position.Length() > 0.1f);
        var stretched = RfaWriter.Write(idle with { Bones = idle.Bones.SetItem(limb, idle.Bones[limb] with { PositionKeys = [.. idle.Bones[limb].PositionKeys.Select(k => RfaPosKey.Constant(k.Time, k.Position * 2f))] }) });
        Assert.Contains("Set the bone lengths from the reference clip", EveryRepair("sample_figure_long.rfa", stretched, ClipRules.ProportionsDiffer, compare: false, search));
    }

    [Fact]
    public void Every_repair_of_a_mesh_removes_its_finding()
    {
        var titles = MeshCases().SelectMany(c =>
        {
            var done = EveryRepair(c.Name, c.Data, c.Code);
            Assert.True(done.Count > 0, c.Code);
            return done;
        }).ToHashSet(StringComparer.Ordinal);
        // a name is shortened in five places, and a sphere and a prop point are attached alike
        Assert.Equal(
        [
            "Attach it to the root bone (#: pelvis)", "Make bone # a root", "Merge the submeshes into one", "Recompute the planes from the triangles", "Rename bone # to 'head_#'",
            "Reverse the triangles (and normals) to face the way their planes do", "Set the header counts to the sections'", "Set the radius to # m", "Shorten the name to # characters",
            "Sort the LOD distances (each beyond the previous)", "Swap the bounding box's corners",
        ], titles.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Every_repair_of_an_effect_removes_its_finding()
    {
        var titles = EffectCases().SelectMany(c =>
        {
            var done = EveryRepair(c.Name, c.Data, c.Code);
            Assert.True(done.Count > 0, c.Code);
            return done;
        }).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(["Make the names unique", "Remove the material", "Set the end frame to #"], titles.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Every_repair_of_a_sample_works()
    {
        int done = 0;
        foreach (string path in MeshClipVfxTestSupport.SampleFiles(".rfa", ".v3c", ".v3m", ".vfx"))
            done += EveryRepair(Path.GetFileName(path), File.ReadAllBytes(path), compare: false, more: ["--search", Path.GetDirectoryName(path)!]).Count;
        Assert.True(done >= 5, $"{done}");
    }

    [Fact]
    public void Several_repairs_are_done_in_one_call()
    {
        // all codes of the broken sample at once
        string clip = _bench.Write("sample_figure_broken.rfa", Samples.Read("rfa", "sample_figure_broken.rfa"));
        var all = _bench.Findings(clip).Where(f => f["fixes"] is JsonArray).ToList();
        var single = all.Where(f => f["fixes"]!.AsArray().Count == 1).ToList();
        var run = Fix(clip, "--codes", string.Join(',', single.Select(f => f["code"]!.ToString()).Distinct()));
        Assert.True(run.ExitCode == ExitCodes.Success, run.Output);
        Assert.Equal(single.Count, run.Json["applied"]!.AsArray().Count + run.Json["notApplied"]!.AsArray().Count(n => single.Exists(f => n!["id"]!.ToString().StartsWith(f["id"]!.ToString(), StringComparison.Ordinal))));
        Assert.Single(_bench.BackupFiles);
        Assert.DoesNotContain(_bench.Findings(clip), f => single.Exists(s => s["code"]!.ToString() == f["code"]!.ToString()));

        // a new name for a bone that two other findings quote, and bones that are told apart only by their number
        var figure = Figure();
        var broken = Bones(Bones(Bones(figure, 3, b => b with { Name = figure.Bones[2].Name, ParentIndex = 77 }), 4, b => b with { ParentIndex = 78 }), 5, b => b with { ParentIndex = 78, Name = Full(V3dBone.NameSize) });
        string mesh = _bench.Write("a.v3c", V3dWriter.Write(broken));
        run = Fix(mesh, "--codes", $"{MeshRules.BadParent},{MeshRules.DuplicateBoneName},{MeshRules.NameTooLong}");
        Assert.True(run.ExitCode == ExitCodes.Success, run.Output);
        Assert.Equal(5, run.Json["applied"]!.AsArray().Count);
        Assert.Empty(run.Json["notApplied"]!.AsArray());
        Assert.Empty(run.Json["added"]!.AsArray());
        var repaired = V3dReader.ReadFile(mesh);
        Assert.Equal([-1, -1, -1], repaired.Bones.Skip(3).Take(3).Select(b => b.ParentIndex));
        Assert.Equal(new string('x', 23), repaired.Bones[5].Name.Text);

        // every unused material, each of which renumbers those after it
        var effect = Effect();
        var image = VfxBuilder.ImageMaterial("cairn_placeholder.tga");
        string vfx = _bench.Write("a.vfx", VfxWriter.Write(UnusedFirst() with { Sections = [.. UnusedFirst().Sections, image, image] }));
        run = Fix(vfx, "--codes", VfxRules.UnusedMaterial);
        Assert.True(run.ExitCode == ExitCodes.Success, run.Output);
        Assert.Equal(3, run.Json["applied"]!.AsArray().Count);
        Assert.Equal(VfxWriter.Write(effect), File.ReadAllBytes(vfx));
    }

    [Fact]
    public void A_repair_goes_through_the_write_guard()
    {
        foreach (var (code, name, data) in (IEnumerable<(string, string, byte[])>)[ClipCases().Last(), MeshCases().First(), EffectCases().First()])
        {
            string path = _bench.Write(name, data);
            string sha = _bench.Run("check", path, "--json").Json["sha256"]!.ToString();
            var dry = _bench.Run("fix", path, "--codes", code, "--if-hash", sha, "--dry-run", "--json");
            Assert.True(dry.ExitCode == ExitCodes.Success, dry.Output + dry.Error);
            Assert.True(dry.Json["changed"]!.GetValue<bool>());
            Assert.Equal(sha, dry.Json["sha256"]!.ToString());
            Assert.Equal(ExitCodes.FileError, _bench.Run("fix", path, "--codes", code).ExitCode);
            Assert.Equal(ExitCodes.FileError, _bench.Run("fix", path, "--codes", code, "--if-hash", new string('0', 64)).ExitCode);
            Assert.Equal(data, File.ReadAllBytes(path));

            int backups = _bench.BackupFiles.Length;
            var run = _bench.Run("fix", path, "--codes", code, "--if-hash", sha, "--json");
            Assert.True(run.ExitCode == ExitCodes.Success, run.Output + run.Error);
            Assert.Equal(dry.Json["applied"]!.ToJsonString(), run.Json["applied"]!.ToJsonString());
            Assert.Equal(dry.Json["bytes"]!.GetValue<long>(), new FileInfo(path).Length);
            Assert.Equal(backups + 1, _bench.BackupFiles.Length);
            Assert.Equal(data, File.ReadAllBytes(run.Json["backup"]!.ToString()));
        }
    }

    [Fact]
    public void What_needs_a_person_or_is_only_read_is_refused()
    {
        string many = _bench.Write("many.rfa", RfaWriter.Write(Good() with { Bones = [.. Enumerable.Repeat(Track(), 51)] }));
        string id = _bench.Findings(many).With(ClipRules.TooManyBones)["id"]!.ToString();
        var person = Fix(many, "--fix", id);
        Assert.Equal(ExitCodes.Failed, person.ExitCode);
        Assert.Contains("needs a person: Conform the clip", person.Json["error"]!["message"]!.ToString());

        foreach (var (name, data) in ((string, byte[])[])
        [
            ("box.v3d", SyntheticExporterMesh.SampleStatic()), ("body.vcm", SyntheticExporterMesh.SampleCharacter()), ("crate.rfm", SyntheticRf2Mesh.SampleStatic()),
            ("arm.rfc", SyntheticRf2Mesh.SampleCharacter()), ("model.xff", SyntheticXffMesh.SampleModel()), ("swing.rfa", SyntheticRf2Clip.SampleSwing(morph: false)),
            ("blast.rfe", SyntheticRfe.Write(SyntheticRfe.Sample())),
            // under the name of a format that is written
            ("arm.v3c", SyntheticRf2Mesh.SampleCharacter()), ("blast.vfx", SyntheticRfe.Write(SyntheticRfe.Sample())),
        ])
        {
            string path = _bench.Write(name, data);
            foreach (var finding in _bench.Findings(path)) Assert.Null(finding["fixes"]);
            var run = Fix(path, "--codes", "V3C021");
            Assert.True(run.ExitCode == ExitCodes.Failed, name + run.Output);
            Assert.Contains("does not write", run.Json["error"]!["message"]!.ToString());
            Assert.Equal(data, File.ReadAllBytes(path));
        }
        Assert.Empty(_bench.BackupFiles);
    }

    [Fact]
    public void What_the_writers_leave_of_a_file_is_said()
    {
        // the samples come back byte for byte, so a repair changes only what it says
        foreach (string path in MeshClipVfxTestSupport.SampleFiles(".rfa", ".v3c", ".v3m", ".vfx"))
        {
            var file = FileInput.FromDisk(path);
            Assert.Null(HandlerRegistry.Default.For(file)!.RewriteNote(file));
        }

        // a clip with more behind it than belongs to it
        byte[] clip = RfaWriter.Write(Good() with { RampIn = -1 });
        string odd = _bench.Write("odd.rfa", [.. clip, 1, 2, 0, 3]);
        var run = Fix(odd, "--codes", ClipRules.NegativeRamp);
        Assert.True(run.ExitCode == ExitCodes.Success, run.Output);
        // before what was not checked
        Assert.Contains("Its 3 bytes that belong to no part of a clip are left out", run.Json["notes"]![0]!.ToString());
        Assert.Contains("Note: The whole file is written anew", _bench.Run("fix", _bench.Write("odd.rfa", [.. clip, 1, 2, 0, 3]), "--force", "--codes", ClipRules.NegativeRamp).Output);
        // zeros say nothing
        run = Fix(_bench.Write("even.rfa", [.. clip, 0, 0, 0, 0]), "--codes", ClipRules.NegativeRamp);
        Assert.Contains("every key and value is kept", run.Json["notes"]![0]!.ToString());

        // a mesh keeps what Cairn does not know, and what is behind its end
        var known = Figure();
        var unknown = known with
        {
            Header = known.Header with { SubmeshCount = 9, Unknown1 = 7 },
            Sections = known.Sections.Add(new V3dUnknownSection(0x12345678, [1, 2, 3, 4, 5])),
            TrailingBytes = [9, 8, 7],
        };
        string mesh = _bench.Write("a.v3c", V3dWriter.Write(unknown));
        run = Fix(mesh, "--codes", MeshRules.HeaderCounts);
        Assert.True(run.ExitCode == ExitCodes.Success, run.Output);
        Assert.Null(run.Json["notes"]);
        Assert.Equal(V3dWriter.Write(unknown with { Header = unknown.Header with { SubmeshCount = 1 } }), File.ReadAllBytes(mesh));

        // an effect whose header counts something else
        byte[] effect = EffectCases().First().Data;
        effect[0x10] ^= 0x7F;
        if (!effect.AsSpan().SequenceEqual(VfxWriter.Write(VfxReader.Read(effect, "a.vfx"))))
        {
            run = Fix(_bench.Write("a.vfx", effect), "--codes", VfxRules.SectionName);
            Assert.True(run.ExitCode == ExitCodes.Success, run.Output);
            Assert.Contains("counts in the header", Assert.Single(run.Json["notes"]!.AsArray())!.ToString());
        }
    }

    [Fact]
    public void The_games_own_files_come_back_byte_for_byte()
    {
        // reads only, and only where this machine has them
        foreach (string? folder in new[] { LocalPaths.Corpus, LocalPaths.ReduxResearch })
        {
            if (folder is null) continue;
            var counts = new SortedDictionary<string, (int Same, int Other, int Loses)>(StringComparer.Ordinal);
            foreach (string path in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            {
                string extension = Path.GetExtension(path).ToLowerInvariant();
                if (extension is not (".rfa" or ".v3m" or ".v3c" or ".vfx") || new FileInfo(path).Length > 64 << 20) continue;
                var file = FileInput.FromDisk(path);
                var handler = HandlerRegistry.Default.For(file);
                string? note;
                try { note = handler?.CanChange(file) == true ? handler.RewriteNote(file) : null; }
                catch (Exception ex) when (ex is AssetFormatException or InvalidDataException) { continue; }
                var (same, other, loses) = counts.GetValueOrDefault(extension);
                counts[extension] = note is null ? (same + 1, other, loses) : note.Contains("left out", StringComparison.Ordinal) ? (same, other, loses + 1) : (same, other + 1, loses);
            }
            foreach (var (extension, (same, other, loses)) in counts) output.WriteLine($"{(folder == LocalPaths.Corpus ? "game" : "other")} {extension}: {same} the same, {other} laid out anew, {loses} with bytes of no part");
            if (folder == LocalPaths.Corpus) Assert.All(counts.Values, c => Assert.Equal((0, 0), (c.Other, c.Loses)));
        }
    }

    [Fact]
    public void Findings_that_only_move_or_quote_a_new_name_are_the_same_ones()
    {
        static Finding At(string code, string message, JsonObject? location = null, Severity severity = Severity.Error) => new(code, severity, message) { Location = location };
        static JsonObject Place(string key, int n) => new() { [key] = n };

        // the numbers a change before them moves
        foreach (var (was, now) in ((string, string)[])
        [
            ("Bone 3's rotation key 4 at tick 480 (frame 3, 0.10 s) is not after", "Bone 3's rotation key 2 at tick 640 (frame 4.5, 0.13 s) is not after"),
            ("Bones 2 and 7 are both called 'a'.", "Bones 1 and 6 are both called 'a'."),
            ("Bone 1's rotation keys 4 and 5 are 0.3 degrees apart", "Bone 1's rotation keys 1 and 2 are 0.3 degrees apart"),
            ("Mesh 'm', slot 2 names material 9, but the file has 8.", "Mesh 'm', slot 2 names material 8, but the file has 7."),
            ("Section 5 is a camera.", "Section 4 is a camera."),
            ("Triangle 5 of the submesh 1 LOD 0 batch 2 uses vertex 900, but the batch has 10 vertices.", "Triangle 5 of the submesh 0 LOD 0 batch 6 uses vertex 900, but the batch has 10 vertices."),
            ("Collision sphere 1 ('s') has radius 0", "Collision sphere 0 ('s') has radius 0"),
        ])
        {
            var moved = FindingChanges.Between([At("X001", was, Place("n", 1))], [At("X001", now, Place("n", 2))]);
            Assert.True(moved.Added.Count == 0 && moved.Removed.Count == 0, was);
        }

        // a number that counts, not places, is another finding
        Assert.Single(FindingChanges.Between([At("X001", "The mesh has 60 bones")], [At("X001", "The mesh has 70 bones")]).Added);
        // a new name: the same at the same place, and only there, and not in a text
        Assert.Empty(FindingChanges.Between([At("X001", "Bone 3 ('a') has no parent", Place("bone", 3))], [At("X001", "Bone 3 ('a_2') has no parent", Place("bone", 3))]).Added);
        Assert.Single(FindingChanges.Between([At("X001", "Bone 3 ('a') has no parent", Place("bone", 3))], [At("X001", "Bone 4 ('b') has no parent", Place("bone", 4))]).Added);
        Assert.Single(FindingChanges.Between([At("X001", "Unknown 'a'", Place("line", 3))], [At("X001", "Unknown 'b'", Place("line", 3))]).Added);
        // as often as it is there
        Assert.Single(FindingChanges.Between([At("X001", "Bone 1's weight", Place("bone", 1))], [At("X001", "Bone 1's weight", Place("bone", 1)), At("X001", "Bone 2's weight", Place("bone", 2))]).AddedErrors);
    }

    [Fact]
    public void A_repair_that_only_words_its_finding_anew_did_not_do_it()
    {
        // no line, so the place tells
        var handlers = new HandlerRegistry([new FakeHandler
        {
            OnCheck = (file, _) => [new Finding("FAK001", Severity.Warning, $"It is called '{System.Text.Encoding.ASCII.GetString(file.ReadAll())}'") { Location = new JsonObject { ["bone"] = 1 }, Fixes = [new FindingFix("0", "Rename")] }],
            OnFix = (_, _, _) => "b"u8.ToArray(),
        }]);
        string path = _bench.Write("a.fake", "a"u8.ToArray());
        var run = _bench.Run(handlers, "fix", path, "--force", "--codes", "FAK001", "--json");
        Assert.Equal(ExitCodes.Failed, run.ExitCode);
        Assert.Contains("is still there", run.Json["error"]!["message"]!.ToString());
        Assert.Equal("a", File.ReadAllText(path));
    }

    [Fact]
    public void Output_is_the_same_in_every_culture()
    {
        foreach (var (code, name, data) in (IEnumerable<(string, string, byte[])>)[ClipCases().First(c => c.Code == ClipRules.WeightAboveTen), MeshCases().First(c => c.Code == MeshRules.LodDistances), EffectCases().Last()])
        {
            string path = _bench.Write(name, data);
            string Run(string culture)
            {
                var before = System.Globalization.CultureInfo.CurrentCulture;
                System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo(culture);
                try { return _bench.Run("fix", path, "--force", "--dry-run", "--codes", code == "VFX" ? VfxRules.EndFrameMismatch : code).Output; }
                finally { System.Globalization.CultureInfo.CurrentCulture = before; }
            }
            Assert.Contains("Would fix", Run("en-US"));
            Assert.Equal(Run("en-US"), Run("de-DE"));
        }
    }
}
