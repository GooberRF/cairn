using Cairn.Assets;

namespace Cairn.Automation.Writing;

/// <summary>Which names may be written as files. A name that may not is refused, never changed into another.</summary>
public static class SafeNames
{
    /// <summary>
    /// Why no file may be written under <paramref name="name"/>, or null when it is a plain file name. The names in a
    /// packfile can hold anything, a path out of the folder included.
    /// </summary>
    public static string? Problem(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "it is empty";
        if (name is "." or "..") return "it is a folder, not a file";
        if (name.AsSpan().ContainsAny('/', '\\')) return "it is a path, not a plain file name";
        if (name.Contains(':')) return "it holds a colon, which names a drive or a hidden stream";
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return "it holds a character Windows does not allow";
        if (name[^1] is '.' or ' ') return "it ends in a dot or a space, which Windows drops";
        if (VppExtraction.IsDeviceName(name)) return "Windows keeps it for a device";
        if (!VppExtraction.IsSafeEntryName(name)) return name.Length > 255 ? "it is too long" : "it is not a plain file name";
        return null;
    }
}
