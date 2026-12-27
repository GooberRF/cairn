#if CAIRN_MODULE_VPP
using Cairn.Formats;
using Cairn.Formats.Imaging;
using Cairn.Vpp.Model;
using Cairn.Vpp.Ps2;

namespace Cairn.Automation.Handlers;

// A texture pack as an archive of its textures, and several packs converted together.
public sealed partial class ImageHandler : IContainerHandler
{
    public bool IsContainer(FileInput file) => IsPack(file);

    /// <summary>No: in a folder a pack is one file, which converts to all its textures.</summary>
    public bool IsSearchedInFolder(FileInput file, IReadOnlySet<string> folderFiles) => false;

    /// <summary>The pack's textures as the files its conversion with the default options makes; one that cannot be decoded is listed with no data.</summary>
    public IContainer OpenContainer(FileInput file)
    {
        if (file.DiskPath is not { } path)
            throw new AssetFormatException($"'{file.Name}' is stored inside {Path.GetFileName(file.ArchivePath)}. Convert it there to tga, or extract it first: the textures of a pack are read from the disk.");
        var options = new PegConvertOptions();
        var result = PegConverter.Convert(file.ReadAll(), file.Name, decodeMpeg2: options.DecodeMpeg2, blackKey: options.BlackKey);
        return result.Error is { } error ? throw new AssetFormatException(error) : new PackContainer(path, result);
    }

    private sealed class PackContainer : IContainer
    {
        public PackContainer(string path, PegConversionResult result)
        {
            Path = path;
            Entries =
            [
                .. result.Files.Select(f => new ContainerEntry(this, f.Name, f.Bytes.Length, () => new MemoryStream(f.Bytes, writable: false))),
                .. result.Skipped.Select(s => new ContainerEntry(this, s.Name, 0, () => throw new AssetFormatException($"The texture '{s.Name}' is not converted: {s.Reason.TrimEnd('.')}."))),
            ];
        }

        public string Path { get; }

        public IReadOnlyList<ContainerEntry> Entries { get; }

        public ContainerEntry? Find(string name) => Entries.FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Packs share textures, and the game finds one by its name alone: the module decides which copy is kept.</summary>
    public IReadOnlyList<(ConversionPlan? Plan, string? Error)>? ConvertTogether(IReadOnlyList<FileInput> files, string target, JsonObject? options, Session session)
    {
        ArgumentNullException.ThrowIfNull(files);
        // the module takes packs by their names
        if (!files.All(f => IsPack(f) && Ps2Packfiles.IsPeg(f.Name))) return null;
        var chosen = PegOptions.Read(options);
        var results = new (ConversionPlan? Plan, string? Error)[files.Count];
        var items = new List<(int File, VppItem Item, HashSet<int>? Textures)>();
        var unknown = chosen.Textures?.ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];
        for (int i = 0; i < files.Count; i++)
        {
            try
            {
                byte[] bytes = files[i].ReadAll();
                HashSet<int>? textures = null;
                if (chosen.Textures is { } names)
                {
                    var all = PegCodec.Read(bytes, files[i].Name).Textures;
                    unknown.ExceptWith(all.Select(t => t.Name));
                    textures = [.. all.Where(t => names.Contains(t.Name, StringComparer.OrdinalIgnoreCase)).Select(t => t.Index)];
                }
                items.Add((i, new VppItem(files[i].Name, new MemorySource(bytes), VppItemState.Added), textures));
            }
            catch (Exception ex) when (ex is AssetFormatException or InvalidDataException or IOException or UnauthorizedAccessException)
            {
                results[i] = (null, ex.Message);
            }
        }
        if (unknown.Count > 0) throw AutomationException.Usage($"None of the texture packs has a texture named '{unknown.First()}'. Use inspect to see a pack's textures.");

        var resolvers = files.GroupBy(f => f.ArchivePath ?? Path.GetDirectoryName(f.DiskPath), StringComparer.OrdinalIgnoreCase).Select(g => session.ResolverFor(g.First())).ToList();
        var converted = Ps2Packfiles.ConvertEntries(new VppPackage(null, [.. items.Select(p => p.Item)]),
            fpsFor: name => resolvers.Select(r => PegConvertOptions.FpsFor(r, name)).FirstOrDefault(fps => fps is not null),
            decodeMpeg2: chosen.Convert.DecodeMpeg2, blackKey: chosen.Convert.BlackKey, entries: [.. items.Select((p, index) => new PegEntryChoice(index, p.Textures))]);
        foreach (var pack in converted)
        {
            var plan = pack.Result.Error is null ? PackPlan(pack.Result) : null;
            // no files is only right when another pack gives them, or none of its textures was asked for
            bool nothing = plan is { Files.Count: 0 } && !pack.Result.Skipped.Any(s => s.Copy != PegCopy.None || s.Reason == PegConverter.NotChosenReason);
            results[items[pack.Index].File] = plan is null || nothing
                ? (null, pack.Result.Error ?? string.Join(" ", ["None of its textures could be converted.", .. plan!.Report.Select(f => f.Message)])) : (plan, null);
        }
        return results;
    }
}
#endif
