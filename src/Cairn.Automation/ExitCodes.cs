namespace Cairn.Automation;

/// <summary>What the program returns to the shell. 0, 1, 2 and 4 mean the same as in glacier-cli.</summary>
public static class ExitCodes
{
    /// <summary>The command did what it was asked.</summary>
    public const int Success = 0;

    /// <summary>The command ran and failed.</summary>
    public const int Failed = 1;

    /// <summary>The command line is wrong.</summary>
    public const int BadCommandLine = 2;

    /// <summary>A file could not be read or written, or a path is outside the allowed folders, or the game folder is needed and not known.</summary>
    public const int FileError = 4;

    /// <summary><c>check --fail-on</c> found a finding at or above that severity.</summary>
    public const int FindingsFound = 5;
}

/// <summary>
/// A failure with a message for the user and the exit code it ends the program with. Everything a command refuses is
/// one of these; any other exception is a defect or a file problem and is mapped by the program.
/// </summary>
/// <param name="exitCode">One of <see cref="ExitCodes"/>.</param>
/// <param name="message">What went wrong, in a sentence.</param>
/// <param name="inner">The cause, shown with <c>--verbose</c>.</param>
public sealed class AutomationException(int exitCode, string message, Exception? inner = null) : Exception(message, inner)
{
    public int ExitCode { get; } = exitCode;

    /// <summary>What is known of the work although it failed, such as its findings: the JSON output has it beside the error. Null when there is nothing.</summary>
    public JsonObject? Result { get; init; }

    /// <summary>A wrong command line (exit code 2).</summary>
    public static AutomationException Usage(string message) => new(ExitCodes.BadCommandLine, message);

    /// <summary>A file that cannot be read or written (exit code 4).</summary>
    public static AutomationException File(string message, Exception? inner = null) => new(ExitCodes.FileError, message, inner);

    /// <summary>Anything else the command cannot do (exit code 1).</summary>
    public static AutomationException Failed(string message, Exception? inner = null) => new(ExitCodes.Failed, message, inner);
}
