using System.Collections.Concurrent;
using System.Security.Cryptography;
using Cairn.Automation.Writing;
using Cairn.Vpp.Writing;

namespace Cairn.Automation.Tests;

/// <summary>What keeps a file safe while it is changed, tried without a command.</summary>
public sealed class WriteGuardTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    private static readonly byte[] Old = "old content"u8.ToArray(), New = "new content"u8.ToArray();

    private string Work => Path.GetFullPath(_bench.Write("work/a.fake", Old));

    private static string Hash(byte[] data) => Convert.ToHexStringLower(SHA256.HashData(data));

    /// <summary>A guard that lets <c>.fake</c> files be written, and the real formats as they are.</summary>
    private WriteGuard Guard(string? hash = null, bool force = false, bool dryRun = false, Action<GuardStep>? onStep = null, string? backups = null, string? game = null) =>
        new(new HandlerRegistry([new FakeHandler { OnFix = (_, _, _) => [] }, .. HandlerRegistry.Default.All]), game, backups ?? _bench.Backups) { IfHash = hash, Force = force, DryRun = dryRun, OnStep = onStep };

    private void Refused(int exitCode, string says, Action change, string path, byte[] content)
    {
        int backups = _bench.BackupFiles.Length;
        string[] folder = Directory.GetFileSystemEntries(Path.GetDirectoryName(path)!);
        var refusal = Assert.Throws<AutomationException>(change);
        Assert.Equal((exitCode, true), (refusal.ExitCode, refusal.Message.Contains(says, StringComparison.Ordinal)));
        Assert.Equal(content, File.ReadAllBytes(path));
        Assert.Equal(backups, _bench.BackupFiles.Length);
        // no temporary file is left either
        Assert.Equal(folder, Directory.GetFileSystemEntries(Path.GetDirectoryName(path)!));
    }

    [Fact]
    public void A_change_keeps_the_original_and_reports_what_it_wrote()
    {
        string path = Work;
        foreach (string hash in (string[])[Hash(Old), Hash(Old).ToUpperInvariant()])
        {
            File.WriteAllBytes(path, Old);
            var written = Guard(hash).Open(path).Save(New);
            Assert.Equal((path, Hash(New), New.LongLength, true), (written.Path, written.Sha256, written.Bytes, written.Changed));
            Assert.Equal(New, File.ReadAllBytes(path));
            Assert.Equal(Old, File.ReadAllBytes(written.Backup!));
            Assert.EndsWith("-a.fake", written.Backup, StringComparison.Ordinal);
        }
        Assert.Equal(["1-a.fake", "2-a.fake"], _bench.BackupFiles.Select(Path.GetFileName));
        Assert.Equal([path], Directory.GetFiles(_bench.File("work")));
    }

    [Fact]
    public void A_file_is_changed_only_with_its_own_hash_or_by_force()
    {
        string path = Work;
        Refused(ExitCodes.FileError, "needs --if-hash", () => Guard().Open(path), path, Old);
        Refused(ExitCodes.FileError, "has changed since", () => Guard(Hash(New)).Open(path), path, Old);
        // force stands for the hash, a stale one included
        Assert.True(Guard(Hash(New), force: true).Open(path).Save(New).Changed);
        Assert.Single(_bench.BackupFiles);
    }

    [Fact]
    public void A_new_file_needs_neither_hash_nor_backup()
    {
        string path = _bench.File("a.fake");
        Assert.Contains("does not exist", Assert.Throws<AutomationException>(() => Guard(Hash(Old)).Open(path)).Message);
        var file = Guard().Open(path);
        Assert.Null(file.Original);
        Assert.Null(file.Sha256);
        Assert.Null(file.Save(New).Backup);
        Assert.Equal(New, File.ReadAllBytes(path));
        Assert.False(Directory.Exists(_bench.Backups));

        // one that appears meanwhile is not replaced
        string late = _bench.File("late.fake");
        var refusal = Assert.Throws<AutomationException>(() => Guard(onStep: _ => File.WriteAllBytes(late, Old)).Open(late).Save(New));
        Assert.Equal(ExitCodes.FileError, refusal.ExitCode);
        Assert.Equal(Old, File.ReadAllBytes(late));
    }

    [Fact]
    public void The_same_content_is_not_written()
    {
        string path = _bench.Write("a.fake", Old);
        var time = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(path, time);
        var file = Guard(Hash(Old)).Open(path);
        Assert.False(file.Save(Old).Changed);
        Assert.False(file.Save(temp => File.WriteAllBytes(temp, Old))!.Changed);
        Assert.Equal(time, File.GetLastWriteTimeUtc(path));
        Assert.Empty(_bench.BackupFiles);
        Assert.Empty(Directory.GetFiles(_bench.Folder, "*.tmp*"));
    }

    [Fact]
    public void A_dry_run_writes_nothing()
    {
        string path = Work;
        var file = Guard(Hash(Old), dryRun: true).Open(path);
        Assert.Equal((true, Hash(New), null), (file.Save(New) is { Changed: true }, file.Save(New).Sha256, file.Save(New).Backup));
        Assert.Null(file.Save(_ => Assert.Fail("The content was made in a dry run.")));
        Assert.Equal(Old, File.ReadAllBytes(path));
        Assert.Empty(_bench.BackupFiles);
        Assert.Contains("needs --if-hash", Assert.Throws<AutomationException>(() => Guard(dryRun: true).Open(path)).Message);
    }

    [Fact]
    public void A_file_changed_by_another_program_meanwhile_is_left_alone()
    {
        byte[] theirs = "theirs"u8.ToArray();
        string path = Work;
        // before the guard looks at it again: forced or not, their change is not lost
        foreach (bool force in (bool[])[false, true])
        {
            File.WriteAllBytes(path, Old);
            var file = Guard(force ? null : Hash(Old), force, onStep: s => { if (s == GuardStep.Prepared) File.WriteAllBytes(path, theirs); }).Open(path);
            var refusal = Assert.Throws<AutomationException>(() => file.Save(New));
            Assert.Equal(ExitCodes.FileError, refusal.ExitCode);
            Assert.Contains("changed by another program", refusal.Message);
            Assert.Equal(theirs, File.ReadAllBytes(path));
            Assert.Empty(_bench.BackupFiles);
        }

        // after that it cannot be written to, and one put in its place is seen
        File.WriteAllBytes(path, Old);
        Guard(Hash(Old), onStep: s => { if (s == GuardStep.BackedUp) Assert.Throws<IOException>(() => File.WriteAllBytes(path, theirs)); }).Open(path).Save(New);
        Assert.Equal(New, File.ReadAllBytes(path));
        File.WriteAllBytes(path, Old);
        var swapped = Guard(Hash(Old), onStep: s =>
        {
            if (s != GuardStep.BackedUp) return;
            File.Move(path, path + ".moved");
            File.WriteAllBytes(path, theirs);
        }).Open(path);
        Assert.Contains("changed by another program", Assert.Throws<AutomationException>(() => swapped.Save(New)).Message);
        Assert.Equal(theirs, File.ReadAllBytes(path));
    }

    [Fact]
    public void Without_a_backup_nothing_is_changed()
    {
        string path = Work;
        // a file where the folder should be
        string blocked = _bench.Write("blocked", [1]);
        Refused(ExitCodes.FileError, "could not be copied to the backup folder", () => Guard(Hash(Old), backups: blocked).Open(path).Save(New), path, Old);
        Refused(ExitCodes.FileError, "could not be copied to the backup folder", () => Guard(Hash(Old), backups: Path.Combine(blocked, "below")).Open(path).Save(New), path, Old);
    }

    [Fact]
    public void A_bad_copy_is_no_backup()
    {
        using var original = new MemoryStream(Old);
        // the hash stands for what was read; a copy that does not have it is not kept
        Assert.Throws<IOException>(() => BackupFolder.Keep(_bench.Backups, "a.fake", original, Hash(New)));
        Assert.Empty(_bench.BackupFiles);
    }

    [Fact]
    public void A_file_that_cannot_be_replaced_is_as_it_was()
    {
        string path = Work;
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var refusal = Assert.Throws<AutomationException>(() => Guard(Hash(Old)).Open(path).Save(New));
            Assert.Equal(ExitCodes.FileError, refusal.ExitCode);
            Assert.Contains("The file is as it was", refusal.Message);
        }
        Assert.Equal(Old, File.ReadAllBytes(path));
        Assert.Equal([path], Directory.GetFiles(_bench.File("work")));

        File.SetAttributes(path, FileAttributes.ReadOnly);
        try { Assert.Contains("marked read-only", Assert.Throws<AutomationException>(() => Guard(force: true).Open(path)).Message); }
        finally { File.SetAttributes(path, FileAttributes.Normal); }
        // what the content is made with fails
        Refused(ExitCodes.FileError, "The file is as it was", () => Guard(Hash(Old)).Open(path).Save(temp => { File.WriteAllBytes(temp, [1]); throw new IOException("disk full"); }), path, Old);
    }

    [Fact]
    public void Backups_never_share_a_number()
    {
        Directory.CreateDirectory(_bench.Backups);
        File.WriteAllBytes(Path.Combine(_bench.Backups, "7-b.fake"), [1]);
        File.WriteAllBytes(Path.Combine(_bench.Backups, "notes-1.txt"), [1]);
        File.WriteAllBytes(Path.Combine(_bench.Backups, "99999999999999999999-x"), [1]);
        const int Count = 60;
        var made = new ConcurrentBag<string>();
        Parallel.For(0, Count, new ParallelOptions { MaxDegreeOfParallelism = 12 }, i =>
        {
            byte[] data = BitConverter.GetBytes(i);
            string path = _bench.Write($"many/{i % 3}/{i}/{(i % 2 == 0 ? "same" : "n" + i)}.fake", data);
            string backup = Guard(Hash(data)).Open(path).Save(New).Backup!;
            Assert.Equal(data, File.ReadAllBytes(backup));
            made.Add(backup);
        });
        var numbers = made.Select(p => int.Parse(Path.GetFileName(p).Split('-')[0], System.Globalization.CultureInfo.InvariantCulture)).ToList();
        Assert.Equal(Count, numbers.Distinct().Count());
        Assert.All(numbers, n => Assert.True(n > 7));
        Assert.Equal(Count + 3, _bench.BackupFiles.Length);
        Assert.Equal([1], File.ReadAllBytes(Path.Combine(_bench.Backups, "7-b.fake")));
    }

    [Fact]
    public void The_games_files_are_not_changed()
    {
        string game = _bench.File("game");
        string stock = _bench.Packfile("game/tables.vpp", ("a.txt", Old)), loose = _bench.Write("game/data/a.fake", Old), own = _bench.Write("game/user_maps/multi/a.fake", Old);
        foreach (string path in (string[])[stock, loose])
            Refused(ExitCodes.FileError, "is in the game's folder", () => Guard(force: true, game: game).Open(path), path, File.ReadAllBytes(path));
        Assert.True(Guard(Hash(Old), game: game).Open(own).Save(New).Changed);
        // a new file there is no better
        Assert.Contains("is in the game's folder", Assert.Throws<AutomationException>(() => Guard(game: game).Open(Path.Combine(game, "new.fake"))).Message);

        // an install that is not the session's, known by what is in it
        string other = _bench.Write("other/a.fake", Old);
        Assert.NotNull(Guard(force: true).Open(other));
        _bench.Write("other/RF.exe", [1]);
        _bench.Packfile("other/tables.vpp", ("a.txt", Old));
        Refused(ExitCodes.FileError, "is in the game's folder", () => Guard(force: true).Open(other), other, Old);
    }

    [Fact]
    public void Formats_that_are_only_read_are_never_written()
    {
        // by name, by content and with every flag there is
        foreach (string name in (string[])["a.v3d", "a.vse", "a.vmu", "a.rfm", "a.rfc", "a.vcm", "a.peg", "a.toc_group", "a.ogz", "a.cgz", "a.xm", "a.txt", "a.exe"])
        {
            string path = _bench.Write("read/" + name, Old);
            Refused(ExitCodes.Failed, "", () => Guard(Hash(Old), force: true).Open(path), path, Old);
            Assert.Equal(ExitCodes.Failed, Assert.Throws<AutomationException>(() => Guard(force: true).Open(_bench.File("new/" + name)).Save(New)).ExitCode);
            Assert.False(File.Exists(_bench.File("new/" + name)));
        }
        foreach (var handler in HandlerRegistry.Default.All)
        {
            // whatever says it saves may be changed, and nothing else
            string path = _bench.Write("read/all" + handler.Extensions[0], Old);
            Assert.True(handler.Capabilities.HasFlag(FormatCapabilities.Save) || !handler.CanChange(FileInput.FromDisk(path)), handler.Id);
        }
    }

    [Fact]
    public void Names_that_are_no_files_are_refused()
    {
        Assert.Contains("is a folder", Assert.Throws<AutomationException>(() => Guard(force: true).Open(_bench.File("game"))).Message);
        foreach (string name in (string[])["con.fake", "a.fake:stream", "nul"])
            Assert.Equal(ExitCodes.FileError, Assert.Throws<AutomationException>(() => Guard(force: true).Open(_bench.File(name))).ExitCode);
    }

    [Fact]
    public void Large_content_is_written_by_whoever_makes_it()
    {
        string path = Work;
        var written = Guard(Hash(Old)).Open(path).Save(temp =>
        {
            Assert.Equal(Path.GetDirectoryName(path), Path.GetDirectoryName(temp));
            File.WriteAllBytes(temp, New);
        })!;
        Assert.Equal((Hash(New), New.LongLength), (written.Sha256, written.Bytes));
        Assert.Equal(Old, File.ReadAllBytes(written.Backup!));
        Assert.Equal(New, File.ReadAllBytes(path));
    }

    [Fact]
    public void The_users_backup_folder_is_not_touched()
    {
        Assert.EndsWith(Path.Combine("Cairn", "cli-backups"), WriteGuard.DefaultBackupFolder, StringComparison.Ordinal);
        Assert.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), WriteGuard.DefaultBackupFolder, StringComparison.Ordinal);
        RealBackups.RequireUntouched();
    }
}
