using System.Windows.Controls;
using System.Windows.Input;
using Cairn.Formats;
using Cairn.Lvl.Conversion;
using Cairn.Lvl.Model;
using Cairn.Lvl.Reading;
using Cairn.Lvl.Ui.Dialogs;
using Cairn.Workspace;

namespace Cairn.Lvl.Ui;

/// <summary>
/// Cube engine maps (Cube and AssaultCube <c>.cgz</c>, Cube 2: Sauerbraten and Tesseract <c>.ogz</c>) to editor group files
/// (.rfg): File › Import › Group file from Cube engine map… for a map on disk. Maps do not open in tabs and are not
/// offered in a packfile's Convert to; the group file opens in a tab when it is written to a folder.
/// </summary>
public sealed partial class LvlModule
{
    /// <summary>The largest Cube engine map read (the largest sample is about 20 MB as stored).</summary>
    private const long MaxCubeMapBytes = 256L << 20;

    /// <summary>The file filter of File › Import › Group file from Cube engine map….</summary>
    internal const string CubeMapFilter = "Cube engine maps (*.ogz;*.cgz)|*.ogz;*.cgz|All files (*.*)|*.*";

    /// <summary>
    /// True when <paramref name="name"/> is a Cube engine map (Sauerbraten and Tesseract <c>.ogz</c>, Cube and AssaultCube
    /// <c>.cgz</c>): imported to a group file from disk only.
    /// </summary>
    internal static bool IsCubeMap(string name) => Path.GetExtension(name).ToLowerInvariant() is ".ogz" or ".cgz";

    /// <summary>File › Import › Group file from Cube engine map….</summary>
    private MenuItem CubeImportMenuItem()
    {
        var item = new MenuItem
        {
            Header = "Group file from _Cube engine map…",
            ToolTip = "Convert a Cube engine map (Cube and AssaultCube .cgz, Cube 2: Sauerbraten and Tesseract .ogz) into an editor group file (.rfg) for Alpine Faction's level editor, with its textures, then open it",
            Command = new Cairn.Ui.Mvvm.RelayCommand(ImportCubeMap),
        };
        System.Windows.Automation.AutomationProperties.SetName(item, "Group file from Cube engine map");
        return item;
    }

    private void ImportCubeMap()
    {
        // the map's own folder is where the file dialog was last: maps sit in their game's install, not in the output folder
        var picked = base.Shell.Dialogs.OpenFiles(null, "Convert a Cube engine map to a group file", CubeMapFilter, multiselect: false);
        if (picked.Length == 1) _ = ConvertFileToRfgAsync(picked[0]);
    }

    /// <summary>
    /// A Cube engine map to a group file, with the Convert window when <paramref name="choice"/> is null (its game read
    /// first, for the default scale). Textures and configs come from <paramref name="install"/>, or from the install the
    /// map sits in when null.
    /// </summary>
    private async Task<string?> ConvertCubeMapAsync(string path, LvlConvertChoice? choice, IReadOnlyList<string>? install)
    {
        string name = Path.GetFileName(path);
        bool interactive = choice is null;
        byte[] bytes;
        try { bytes = await Task.Run(() => AtomicFile.ReadAllBytes(path, MaxCubeMapBytes)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or AssetFormatException or ArgumentException or NotSupportedException)
        {
            base.Shell.Dialogs.ShowError($"Could not read {name}", ex.Message);
            return null;
        }
        string? folder = Path.GetDirectoryName(path);
        string? nextTo = IsGameFolder(folder) ? null : folder;
        if (choice is null)
        {
            if (base.Shell.IsDiagnosticRun) return null;
            // the game sets the scale the window offers; a map that does not read is refused before the window
            CubeGame game;
            var cursor = Mouse.OverrideCursor;
            Mouse.OverrideCursor = Cursors.Wait;
            try { game = await Task.Run(() => CubeGameOf(bytes, name)); }
            catch (Exception ex) when (ex is AssetFormatException or InvalidDataException)
            {
                Mouse.OverrideCursor = cursor;
                base.Shell.Dialogs.ShowError($"Could not read {name}", ex.Message);
                return null;
            }
            Mouse.OverrideCursor = cursor;
            choice = AskChoice([name], null, nextTo, LvlConvertTarget.Rfg, NoNextToReason(folder), false, game);
            if (choice is null) return null;
        }
        choice = choice with { Options = choice.Options with { Target = LvlConvertTarget.Rfg } };
        var job = new LvlJob(name, _ => throw new InvalidOperationException("A Cube engine map is not read as a level."), _ => null)
        {
            Direct = (chosen, ct) => CubeMapToRfg(bytes, path, chosen.Options, install, ct),
        };
        var outcomes = await RunJobsAsync([job], choice, null, [], null, nextTo, interactive, null);
        var outcome = outcomes?.FirstOrDefault();
        if (outcome is not { Succeeded: true }) return null;
        // a group file written to a folder is a document this module opens: show it
        if (interactive && !base.Shell.IsDiagnosticRun && File.Exists(outcome.Written[0])) base.Shell.OpenFile(outcome.Written[0]);
        return outcome.Written[0];
    }

    /// <summary>The game a Cube engine map is for (read in full: Sauerbraten and Tesseract maps name their game after the variables).</summary>
    /// <exception cref="AssetFormatException">The map cannot be read.</exception>
    internal static CubeGame CubeGameOf(byte[] bytes, string name) =>
        OgzReader.HasExtension(name) ? OgzReader.Read(bytes, name).Game : CgzReader.Read(bytes, name).Game;

    /// <summary>
    /// Converts a Cube engine map to a group file with the Convert window's Cube engine options (the objects carried are
    /// its own). Any thread; cancelling <paramref name="ct"/> stops it with <see cref="OperationCanceledException"/>.
    /// </summary>
    internal static LvlConversion CubeMapToRfg(byte[] bytes, string mapPath, LvlConvertOptions options, IReadOnlyList<string>? install, CancellationToken ct)
    {
        var o = options with { Target = LvlConvertTarget.Rfg, Objects = options.Cube.Objects, TextureResolver = null };
        return OgzReader.HasExtension(mapPath)
            ? CubeLevelConversion.ConvertOgz(bytes, mapPath, o, install, ct)
            // a .cgz grid has no detail level: one remembered from an .ogz conversion is not passed on
            : CubeLevelConversion.ConvertCgz(bytes, mapPath, o with { Cube = o.Cube with { DetailLevel = new CubeConvertOptions().DetailLevel } }, install, ct);
    }
}
