using System.Runtime.InteropServices;
using Cairn.Assets;
using Microsoft.Win32.SafeHandles;

namespace Cairn.Automation.Writing;

/// <summary>Keeps output out of the game's folder, where only <c>user_maps</c> is a place for a person's own files.</summary>
public static class InstallGuard
{
    /// <summary>The folder of the install that takes files.</summary>
    public const string UserMaps = "user_maps";

    /// <summary>
    /// The install that <paramref name="path"/> is in, or null when it is in none or under its <see cref="UserMaps"/>.
    /// An install is the game folder of the session, and any folder above the path that looks like one. Links and short
    /// names are followed first.
    /// </summary>
    /// <param name="path">A file or folder; it need not exist.</param>
    /// <param name="gameFolder">The session's game folder, or null.</param>
    public static string? InstallAround(string path, string? gameFolder)
    {
        string real = RealPath(path);
        // with an install inside another, being in either is enough
        var installs = Parents(real).Where(GameDirectoryLocator.LooksLikeGameDirectory);
        if (!string.IsNullOrWhiteSpace(gameFolder)) installs = installs.Prepend(RealPath(gameFolder));
        return installs.FirstOrDefault(install => GameDirectoryLocator.IsInGameDirectory(real, install)
            && !GameDirectoryLocator.IsInGameDirectory(real, Path.Combine(install, UserMaps)));
    }

    /// <summary>Refuses a path inside an install, and one that is a device: Windows takes "con.dds" for the console.</summary>
    /// <param name="path">A file or folder; it need not exist.</param>
    /// <param name="gameFolder">The session's game folder, or null.</param>
    /// <param name="instead">What to do instead; for a result to write when left out.</param>
    /// <exception cref="AutomationException">It is (exit code 4).</exception>
    public static void Require(string path, string? gameFolder, string? instead = null)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (path.StartsWith(@"\\.\", StringComparison.Ordinal) || path.StartsWith(@"\\?\", StringComparison.Ordinal))
            throw AutomationException.File($"'{JsonOutput.Path(path)}' is a device name to Windows, not a file or folder. Nothing was written. Choose another name.");
        if (InstallAround(path, gameFolder) is { } install)
            throw AutomationException.File($"'{JsonOutput.Path(path)}' is in the game's folder ({JsonOutput.Path(install)}), which holds the game's own files. Nothing was written. {instead ?? "Write to a folder outside the game, and copy the result to its place."} In the game's folder, cairn-cli writes only under {UserMaps}.");
    }

    private static IEnumerable<string> Parents(string path)
    {
        for (string? folder = path; folder is not null; folder = Path.GetDirectoryName(folder)) yield return folder;
    }

    /// <summary>The path with the links and short names of the part that exists replaced by what they stand for.</summary>
    /// <exception cref="AutomationException">Windows does not say what a part that exists stands for (exit code 4).</exception>
    internal static string RealPath(string path)
    {
        string full = Path.GetFullPath(path);
        foreach (string folder in Parents(full))
        {
            if (FinalPath(folder) is not { } final) continue;
            string rest = Path.GetRelativePath(folder, full);
            return rest == "." ? final : Path.Combine(final, rest);
        }
        return full;
    }

    /// <summary>What a file or folder is when links are followed, or null when there is none.</summary>
    private static string? FinalPath(string path)
    {
        // no access is asked for, so a file in use does not matter; the flag is what opens a folder
        using var handle = CreateFile(Verbatim(path), 0, FileShare.ReadWrite | FileShare.Delete, 0, FileMode.Open, 0x02000000, 0);
        if (handle.IsInvalid)
        {
            const int AccessDenied = 5;
            return Marshal.GetLastPInvokeError() == AccessDenied || Path.Exists(path) ? throw Unresolved(path) : null;
        }
        var buffer = new char[1024];
        int length = GetFinalPathNameByHandle(handle, buffer, buffer.Length, 0);
        if (length > buffer.Length) length = GetFinalPathNameByHandle(handle, buffer = new char[length], length, 0);
        if (length <= 0 || length > buffer.Length) throw Unresolved(path);
        string final = new(buffer, 0, length);
        return final.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase) ? @"\\" + final[8..]
            : final.StartsWith(@"\\?\", StringComparison.Ordinal) ? final[4..] : final;
    }

    /// <summary>A full path in the form that Windows takes at any length: the plain one ends at about 260 characters.</summary>
    private static string Verbatim(string path) =>
        path.StartsWith(@"\\?\", StringComparison.Ordinal) || path.StartsWith(@"\\.\", StringComparison.Ordinal) ? path
        : path.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\?\UNC\" + path[2..] : @"\\?\" + path;

    private static AutomationException Unresolved(string path) =>
        AutomationException.File($"Windows does not say where '{JsonOutput.Path(path)}' really is, so it could be in the game's folder. Nothing was written. Choose another folder.");

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    private static extern SafeFileHandle CreateFile(string name, uint access, FileShare share, nint security, FileMode mode, uint flags, nint template);

    [DllImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    private static extern int GetFinalPathNameByHandle(SafeFileHandle file, [Out] char[] path, int length, uint flags);
}
