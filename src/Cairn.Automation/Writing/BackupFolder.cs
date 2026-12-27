using System.Globalization;
using System.Security.Cryptography;

namespace Cairn.Automation.Writing;

/// <summary>
/// Where the originals of changed files are kept, as "12-weapons.tbl". The number is one no other backup in the folder
/// has, also when several runs write at once. Nothing is ever replaced or tidied away here.
/// </summary>
internal static class BackupFolder
{
    private const int MaxAttempts = 500;

    // a number this large is a file of someone's own, not a backup
    private const long MaxNumber = 1_000_000_000_000;

    /// <summary>Copies <paramref name="original"/> into the folder and proves the copy equal to it.</summary>
    /// <param name="folder">The folder, made when it does not exist.</param>
    /// <param name="name">The file's name.</param>
    /// <param name="original">Its content; read from the start.</param>
    /// <param name="sha256">The hash the content is known to have.</param>
    /// <returns>The copy's full path.</returns>
    /// <exception cref="IOException">There is no copy, or not a good one.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder may not be written.</exception>
    public static string Keep(string folder, string name, Stream original, string sha256)
    {
        Directory.CreateDirectory(folder);
        using var copy = Reserve(folder, name);
        string path = copy.Name;
        try
        {
            original.Position = 0;
            original.CopyTo(copy);
            copy.Flush(flushToDisk: true);
            copy.Position = 0;
            if (Convert.ToHexStringLower(SHA256.HashData(copy)) != sha256) throw new IOException("the copy is not equal to the original");
            return path;
        }
        catch
        {
            copy.Dispose();
            Discard(path);
            throw;
        }
    }

    /// <summary>
    /// Creates the empty file of a new number. Two runs can take one number for files of different names, so each looks
    /// again after creating its own: whoever then sees another file with the number gives its own up and takes a new one.
    /// The later of the two always sees the earlier, so a number that is kept is kept by one.
    /// </summary>
    private static FileStream Reserve(string folder, string name)
    {
        for (int attempt = 0; attempt < MaxAttempts; attempt++)
        {
            long number = 1 + Directory.EnumerateFiles(folder).Select(NumberOf).DefaultIfEmpty(0).Max();
            string path = Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{number}-{name}"));
            FileStream file;
            try { file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read); }
            catch (IOException) when (File.Exists(path)) { continue; }
            if (Directory.EnumerateFiles(folder).Count(f => NumberOf(f) == number) == 1) return file;
            file.Dispose();
            Discard(path);
            Thread.Sleep(Random.Shared.Next(1, 20));
        }
        throw new IOException("no free number was found for the backup");
    }

    private static long NumberOf(string path)
    {
        string name = Path.GetFileName(path);
        int dash = name.IndexOf('-', StringComparison.Ordinal);
        return dash > 0 && long.TryParse(name.AsSpan(0, dash), NumberStyles.None, CultureInfo.InvariantCulture, out long number) && number < MaxNumber ? number : 0;
    }

    /// <summary>Removes a copy of this run's own that is of no use.</summary>
    private static void Discard(string path)
    {
        try { File.Delete(path); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
