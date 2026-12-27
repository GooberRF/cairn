using System.Security.Cryptography;
using Cairn.Automation.Commands;
using Cairn.Workspace;

namespace Cairn.Automation.Writing;

/// <summary>
/// The one way a command changes a file that exists: <c>WriteGuard.For(context).Open(path)</c> refuses what may not be
/// changed, and <see cref="GuardedFile.Save(byte[])"/> keeps a copy of the original and replaces it. Cairn has no undo, so:
/// <list type="bullet">
/// <item>a file is changed only by someone who names the SHA-256 it has now, or who says <c>--force</c>;</item>
/// <item>it is never one in the game's folder (but under <c>user_maps</c>), nor of a format that is only read;</item>
/// <item>a proven copy of the original is there before it is replaced;</item>
/// <item>it is replaced whole or not at all, and only if it is still the file that was read.</item>
/// </list>
/// </summary>
/// <param name="handlers">The formats, which say what may be written.</param>
/// <param name="gameFolder">The session's game folder, or null.</param>
/// <param name="backupFolder">Where the originals are kept.</param>
public sealed class WriteGuard(HandlerRegistry handlers, string? gameFolder, string backupFolder)
{
    /// <summary>The backup folder when none is given.</summary>
    public static string DefaultBackupFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "Cairn", "cli-backups");

    /// <summary>The SHA-256 the file must have, or null when it was not given.</summary>
    public string? IfHash { get; init; }

    /// <summary>True to change a file whatever its SHA-256.</summary>
    public bool Force { get; init; }

    /// <summary>True to check everything and write nothing, the backup included.</summary>
    public bool DryRun { get; init; }

    /// <summary>For tests: called at each step of a replacement, where another program could come between.</summary>
    internal Action<GuardStep>? OnStep { get; init; }

    internal HandlerRegistry Handlers => handlers;

    internal string BackupTo => backupFolder;

    /// <summary>The guard as a command's <c>--if-hash</c>, <c>--force</c>, <c>--backup-dir</c> and <c>--dry-run</c> set it.</summary>
    /// <exception cref="AutomationException"><c>--if-hash</c> is not a SHA-256 (exit code 2), or the backup folder is a file or in the game's folder (4).</exception>
    public static WriteGuard For(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var arguments = context.Arguments;
        string? hash = arguments.Text("if-hash")?.Trim();
        if (hash is not null && (hash.Length != 64 || !hash.All(char.IsAsciiHexDigit)))
            throw AutomationException.Usage($"--if-hash takes a whole SHA-256, 64 hexadecimal digits, as read, check and inspect give it; this has {hash.Length} characters. Nothing was written.");
        // the default in the catalog is written for people, with a variable in it
        string backups = arguments.Has("backup-dir") ? arguments.Path("backup-dir")! : context.BackupFolder;
        if (!Path.IsPathFullyQualified(backups)) throw AutomationException.File("There is no folder for this user's application data, so say where to keep the original with --backup-dir. Nothing was written.");
        // said at once, so that a dry run does not promise a change that would then be refused
        if (File.Exists(backups)) throw AutomationException.File($"The backup folder '{JsonOutput.Path(backups)}' is a file, not a folder. Nothing was written.");
        string? game = context.Session.Game.Path;
        InstallGuard.Require(backups, game, "Give --backup-dir a folder outside the game.");
        return new WriteGuard(context.Handlers, game, backups) { IfHash = hash, Force = arguments.Flag("force"), DryRun = arguments.Flag("dry-run") };
    }

    /// <summary>Makes sure that the file at <paramref name="path"/> may be changed, or made when there is none.</summary>
    /// <exception cref="AutomationException">
    /// It may not: exit code 4 for its place, its SHA-256 or a file that cannot be opened, 1 for a format that is not written.
    /// </exception>
    public GuardedFile Open(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        string full = Path.GetFullPath(path), shown = JsonOutput.Path(full);
        InstallGuard.Require(full, gameFolder);
        if (SafeNames.Problem(Path.GetFileName(full)) is { } problem) throw AutomationException.File($"'{shown}' is not a file that can be written: {problem}. Nothing was written.");
        if (Directory.Exists(full)) throw AutomationException.File($"'{shown}' is a folder, not a file.");
        if (!File.Exists(full))
        {
            if (IfHash is not null && !Force) throw AutomationException.File($"'{shown}' does not exist, so it cannot have the SHA-256 given with --if-hash. Nothing was written. Leave --if-hash out to create the file.");
            return new GuardedFile(this, full, full, null, null);
        }

        // a link is followed, so that the file it stands for is replaced and not the link
        string real = InstallGuard.RealPath(full);
        if (!Path.GetExtension(real).Equals(Path.GetExtension(full), StringComparison.OrdinalIgnoreCase))
            throw AutomationException.File($"'{shown}' is a link to a file of another type, '{JsonOutput.Path(real)}'. Nothing was written.");
        var original = FileInput.FromDisk(full);
        RequireWritable(original);
        if (File.GetAttributes(real).HasFlag(FileAttributes.ReadOnly)) throw AutomationException.File($"'{shown}' is marked read-only. Nothing was written.");
        // what is hashed is what the command then works with; a file too large for that is hashed from the disk
        if (original.Size <= AtomicFile.MaxDocumentBytes) original.ReadAll();
        string hash = original.Sha256();
        if (!Force)
        {
            if (IfHash is null)
                throw AutomationException.File($"'{shown}' exists, and changing it needs --if-hash with its SHA-256, so that no change of someone else's is lost. Nothing was written. Look at the file first: read, check and inspect give its SHA-256.");
            if (!hash.Equals(IfHash, StringComparison.OrdinalIgnoreCase))
                throw AutomationException.File($"'{shown}' has changed since its SHA-256 was taken: it is now {hash}, not {IfHash.ToLowerInvariant()}. Nothing was written. Look at the file again before changing it.");
        }
        return new GuardedFile(this, full, real, original, hash);
    }

    /// <summary>Refuses a file whose format is not written, judged by its content where the format says so.</summary>
    internal void RequireWritable(FileInput file)
    {
        var handler = handlers.For(file);
        if (handler?.CanChange(file) == true) return;
        throw AutomationException.Failed(handler is null
            ? $"'{file.Name}' is of no format that cairn-cli writes. Nothing was written."
            : $"'{file.Name}' ({handler.Title}) is of a format that cairn-cli reads and converts but does not write. Nothing was written.");
    }
}

/// <summary>The steps of a replacement, for tests.</summary>
internal enum GuardStep
{
    /// <summary>The new content is complete beside the file; the original has not been looked at again.</summary>
    Prepared,
    /// <summary>The original was still the file that was read, and its copy is in the backup folder.</summary>
    BackedUp,
}

/// <summary>A file that may be changed, as <see cref="WriteGuard.Open"/> found it.</summary>
public sealed class GuardedFile
{
    private readonly WriteGuard _guard;
    private readonly string _real;

    internal GuardedFile(WriteGuard guard, string path, string real, FileInput? original, string? sha256) =>
        (_guard, Path, _real, Original, Sha256) = (guard, path, real, original, sha256);

    /// <summary>Its full path.</summary>
    public string Path { get; }

    /// <summary>The file as it is, the content the SHA-256 stands for; null when there is none yet.</summary>
    public FileInput? Original { get; }

    /// <summary>Its SHA-256 in lower case, or null for a new file.</summary>
    public string? Sha256 { get; }

    /// <summary>Whether <see cref="Save(byte[])"/> only says what it would do.</summary>
    public bool DryRun => _guard.DryRun;

    /// <summary>Replaces the content. Content that is the same is not written.</summary>
    /// <exception cref="AutomationException">It was not written, and the file is as it was (exit code 4, or 1 for content of a format that is not written).</exception>
    public GuardedWrite Save(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var content = FileInput.FromMemory(Path, data);
        _guard.RequireWritable(content);
        string sha256 = content.Sha256();
        if (sha256 == Sha256) return new GuardedWrite(Path, sha256, data.LongLength, Changed: false, null);
        return DryRun ? new GuardedWrite(Path, sha256, data.LongLength, Changed: true, null) : Replace(temp => File.WriteAllBytes(temp, data));
    }

    /// <summary>The same for content too large to hold in memory. In a dry run the content is not made, so nothing is known of it.</summary>
    /// <param name="write">Writes the whole content to the path it is given, a new file beside the real one.</param>
    public GuardedWrite? Save(Action<string> write)
    {
        ArgumentNullException.ThrowIfNull(write);
        return DryRun ? null : Replace(write);
    }

    private GuardedWrite Replace(Action<string> write)
    {
        string? backup = null;
        GuardedWrite? made = null;
        try
        {
            AtomicFile.Write(_real, write, temp =>
            {
                var content = FileInput.FromContentOf(Path, temp);
                _guard.RequireWritable(content);
                made = new GuardedWrite(Path, content.Sha256(), content.Size, Changed: true, null);
                if (made.Sha256 == Sha256) throw new SameContentException();
                _guard.OnStep?.Invoke(GuardStep.Prepared);
                if (Sha256 is null)
                {
                    if (File.Exists(_real)) throw new IOException("a file of that name has appeared meanwhile");
                    return null;
                }

                // held open until the original is replaced: no program can write into it from here on
                var held = new FileStream(_real, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                try
                {
                    RequireUnchanged(held);
                    try { backup = BackupFolder.Keep(_guard.BackupTo, System.IO.Path.GetFileName(Path), held, Sha256); }
                    catch (Exception ex) when (IsFileProblem(ex))
                    {
                        throw AutomationException.File($"The original could not be copied to the backup folder '{JsonOutput.Path(_guard.BackupTo)}': {Reason(ex)}. Nothing was written. Choose another folder with --backup-dir.", ex);
                    }
                    _guard.OnStep?.Invoke(GuardStep.BackedUp);
                    // another file can still have been put in its place
                    using var now = new FileStream(_real, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    RequireUnchanged(now);
                    return held;
                }
                catch
                {
                    held.Dispose();
                    throw;
                }
            });
        }
        catch (SameContentException)
        {
            return made! with { Changed = false };
        }
        catch (Exception ex) when (IsFileProblem(ex))
        {
            throw AutomationException.File($"'{JsonOutput.Path(Path)}' could not be written: {Reason(ex)}. {State(backup)}", ex);
        }
        return made! with { Backup = backup };
    }

    private void RequireUnchanged(Stream file)
    {
        file.Position = 0;
        if (Convert.ToHexStringLower(SHA256.HashData(file)) != Sha256)
            throw AutomationException.File($"'{JsonOutput.Path(Path)}' was changed by another program while this command ran. Nothing was written. Look at the file again before changing it.");
    }

    /// <summary>What is on the disk after a failure, looked at and not assumed.</summary>
    private string State(string? backup)
    {
        if (Sha256 is null) return "Nothing was written.";
        try
        {
            using var file = new FileStream(_real, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (Convert.ToHexStringLower(SHA256.HashData(file)) == Sha256) return "The file is as it was.";
        }
        catch (Exception ex) when (IsFileProblem(ex)) { }
        return backup is null ? "The file could not be read again: look at it before going on." : $"The file is not as it was: the original is in '{JsonOutput.Path(backup)}'.";
    }

    private static bool IsFileProblem(Exception ex) => ex is IOException or UnauthorizedAccessException or NotSupportedException or System.Security.SecurityException;

    private static string Reason(Exception ex) => ex.Message.TrimEnd('.');

    /// <summary>Ends a replacement that would change nothing.</summary>
    private sealed class SameContentException : Exception;
}

/// <summary>What was written, or would be.</summary>
/// <param name="Path">The file.</param>
/// <param name="Sha256">The SHA-256 of the content.</param>
/// <param name="Bytes">Its size.</param>
/// <param name="Changed">False when the file had this content already, and was left alone.</param>
/// <param name="Backup">Where the original is, or null when there was none, nothing changed or nothing was written.</param>
public sealed record GuardedWrite(string Path, string Sha256, long Bytes, bool Changed, string? Backup);
