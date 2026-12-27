using System.Windows.Controls;
using Cairn.Formats;
using Cairn.Lvl.Conversion;
using Cairn.Lvl.Ui.Dialogs;
using Cairn.Rfa.Formats.Legacy;
using Cairn.Ui.Modules;
using Cairn.Workspace;

namespace Cairn.Lvl.Ui;

/// <summary>
/// Meshes (.v3m, .v3c), glTF (.gltf, .glb) and OBJ files to editor group files (.rfg): Convert to… on a mesh tab or a
/// packfile entry, and File › Import › Group file from glTF, OBJ or mesh… for a file on disk (the group file opens in a
/// tab when it is written to a folder). Cube engine maps take the same path from their own Import command
/// (<c>LvlModule.Cube.cs</c>).
/// </summary>
public sealed partial class LvlModule
{
    /// <inheritdoc cref="LvlConvertJobs.IsMeshSource"/>
    internal static bool IsMeshSource(string name) => LvlConvertJobs.IsMeshSource(name);

    /// <inheritdoc cref="LvlConvertJobs.IsGltfName"/>
    internal static bool IsGltfName(string name) => LvlConvertJobs.IsGltfName(name);

    private MenuItem ImportMenuItem()
    {
        var item = new MenuItem
        {
            Header = "_Group file from glTF, OBJ or mesh…",
            ToolTip = "Convert a glTF, OBJ, static mesh (.v3m) or character mesh (.v3c) into an editor group file (.rfg) for Alpine Faction's level editor, then open it",
            Command = new Cairn.Ui.Mvvm.RelayCommand(ImportAsGroupFile),
        };
        System.Windows.Automation.AutomationProperties.SetName(item, "Group file from glTF, OBJ or mesh");
        return item;
    }

    private void ImportAsGroupFile()
    {
        string? start = Settings.Folder is { Length: > 0 } f && Directory.Exists(f) ? f : null;
        var picked = base.Shell.Dialogs.OpenFiles(start, "Convert to a group file",
            "glTF, OBJ and meshes (*.gltf;*.glb;*.obj;*.v3m;*.v3c)|*.gltf;*.glb;*.obj;*.v3m;*.v3c|All files (*.*)|*.*", multiselect: false);
        if (picked.Length == 1) _ = ConvertFileToRfgAsync(picked[0]);
    }

    /// <summary>
    /// Converts a mesh, glTF, OBJ file or Cube engine map on disk to a group file: with the Convert window (and the group
    /// file opened in a tab afterwards), or with <paramref name="choice"/> and no dialog. A Cube engine map's textures and
    /// configs come from the game install it sits in, or from <paramref name="cubeInstall"/> (its folders searched in
    /// order as one install). Returns the group file written, or null.
    /// </summary>
    public async Task<string?> ConvertFileToRfgAsync(string path, LvlConvertChoice? choice = null, IReadOnlyList<string>? cubeInstall = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        string name = Path.GetFileName(path);
        if (!(IsMeshSource(name) || IsCubeMap(name)) || !RfgAvailable)
        {
            base.Shell.Dialogs.ShowError($"Could not convert {name}", "Only glTF (.gltf, .glb), OBJ and mesh (.v3m, .v3c) files and Cube engine maps (.ogz, .cgz) convert to group files.");
            return null;
        }
        if (IsCubeMap(name)) return await ConvertCubeMapAsync(Path.GetFullPath(path), choice, cubeInstall);
        byte[] bytes;
        try { bytes = await Task.Run(() => AtomicFile.ReadAllBytes(path, LvlConvertJobs.MaxMeshSourceBytes)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or AssetFormatException or ArgumentException or NotSupportedException)
        {
            base.Shell.Dialogs.ShowError($"Could not read {name}", ex.Message);
            return null;
        }
        var request = new AssetConversionRequest(name, bytes, ".rfg") { FilePath = Path.GetFullPath(path), Interactive = choice is null };
        return await ConvertMeshAsync(request, choice);
    }

    /// <summary>
    /// A mesh, glTF or OBJ source to a group file, with the Convert window when <paramref name="choice"/> is null. A
    /// glTF's buffers and an OBJ's material libraries are read beside the file, or from the same packfile.
    /// </summary>
    private async Task<string?> ConvertMeshAsync(AssetConversionRequest request, LvlConvertChoice? choice)
    {
        string name = request.FileName;
        string? archive = request.ArchivePath;
        string? folder = request.FilePath is { } file ? Path.GetDirectoryName(file) : archive is null ? null : Path.GetDirectoryName(archive);
        string? nextTo = IsGameFolder(folder) ? null : folder;
        string? packfile = request.AddToArchive is null ? null : archive is null ? "the packfile" : Path.GetFileName(archive);
        if (choice is null)
        {
            if (base.Shell.IsDiagnosticRun) return null;
            choice = AskChoice([name], packfile, nextTo, LvlConvertTarget.Rfg, NoNextToReason(folder), false);
            if (choice is null) return null;
        }
        choice = choice with { Options = choice.Options with { Target = LvlConvertTarget.Rfg } };
        var bytes = request.Bytes;
        var job = new LvlConvertSource(name, () => bytes)
        {
            FilePath = request.FilePath,
            Siblings = request.ReadSibling is { } read ? new MeshSiblings(packfile ?? name, () => request.ArchiveEntryNames, n => read(n) is not null, read, (_, _) => null) : null,
        };
        var add = request.AddToArchive is { } addToArchive ? (Func<string, IReadOnlyList<(string Name, byte[] Bytes)>, bool, IReadOnlyList<string>?>)addToArchive : null;
        var outcomes = await RunJobsAsync([job], choice, add, request.ArchiveEntryNames, packfile, nextTo, request.Interactive, null);
        var outcome = outcomes?.FirstOrDefault();
        if (outcome is not { Succeeded: true }) return null;
        // a group file written to a folder is a document this module opens: show it
        if (request.Interactive && !base.Shell.IsDiagnosticRun && choice.Place != LvlOutputPlace.IntoPackfile && File.Exists(outcome.Written[0]))
            base.Shell.OpenFile(outcome.Written[0]);
        return outcome.Written[0];
    }
}
