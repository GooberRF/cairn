namespace Cairn.Automation.Handlers;

/// <summary>What the handlers of formats that are not text have in common when they repair: the file is read, changed and written anew.</summary>
internal static class BinaryRepair
{
    /// <summary>Makes the repaired content; an edit or writer that refuses the file is a repair that could not be done, as in the window.</summary>
    /// <exception cref="AutomationException">It was refused (exit code 1).</exception>
    public static byte[] Apply(FileInput file, Func<byte[]> repair)
    {
        try { return repair(); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or OverflowException)
        {
            throw AutomationException.Failed($"'{file.Name}' could not be repaired: {ex.Message.Split(" (Parameter")[0]} Nothing was written.", ex);
        }
    }

    /// <summary>
    /// What writing a file anew changes in it before any repair, or null when its bytes come back the same: then a repair
    /// changes only what it says.
    /// </summary>
    /// <param name="file">The file as it is.</param>
    /// <param name="write">Reads and writes it unchanged.</param>
    /// <param name="differs">A sentence for a file whose bytes do not come back.</param>
    public static string? Note(FileInput file, Func<byte[], byte[]> write, Func<byte[], string> differs)
    {
        byte[] bytes = file.ReadAll();
        try { return write(bytes).AsSpan().SequenceEqual(bytes) ? null : $"The whole file is written anew, so it also differs where nothing was repaired. {differs(bytes)}"; }
        // the repair itself says why it cannot be written
        catch (ArgumentException) { return null; }
    }
}
