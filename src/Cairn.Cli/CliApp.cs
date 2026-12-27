using System.Globalization;
using Cairn.Automation.Handlers;
using Cairn.Automation.Writing;
using Cairn.Formats;

namespace Cairn.Cli;

/// <summary>One run of the program: parses the command line, runs the command, prints the result, returns the exit code.</summary>
public static class CliApp
{
    /// <param name="args">The command line.</param>
    /// <param name="output">Standard output: the result, and nothing else.</param>
    /// <param name="error">Standard error: failures and diagnostics.</param>
    /// <param name="handlers">The format handlers; those of the build when null.</param>
    /// <param name="backupFolder">Where the originals of changed files go without <c>--backup-dir</c>; the user's own folder for them when null.</param>
    /// <returns>One of <see cref="ExitCodes"/>.</returns>
    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error, HandlerRegistry? handlers = null, string? backupFolder = null)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        var (culture, uiCulture, newLine) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture, output.NewLine);
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
        output.NewLine = "\n";
        // known before parsing, so that a wrong command line is answered in the form that was asked for
        bool json = args.Contains("--json"), verbose = args.Contains("--verbose");
        CommandCall? call = null;
        try
        {
            call = CommandLine.Parse(args);
            TextCodePage.Choose(culture, call.Arguments);
            var context = new CommandContext(call.Command, call.Arguments, handlers ?? HandlerRegistry.Default) { BackupFolder = backupFolder ?? WriteGuard.DefaultBackupFolder };
            var result = CommandRegistry.For(call.Command).Run(context);
            Print(call, result, output);
            return result.ExitCode;
        }
        catch (Exception ex)
        {
            int code = ExitCodeOf(ex);
            string message = ex is AutomationException or AssetFormatException or InvalidDataException or IOException or UnauthorizedAccessException
                ? ex.Message
                : $"Cairn failed unexpectedly ({ex.GetType().Name}: {ex.Message}). Add --verbose for the details.";
            if (json)
            {
                var answer = new JsonObject { ["error"] = new JsonObject { ["exitCode"] = code, ["message"] = message } };
                foreach (var (name, value) in (ex as AutomationException)?.Result ?? []) answer[name] = value?.DeepClone();
                if (call is { Command.Budgeted: true }) OutputBudget.Fit(answer, call.Arguments.Number("max-chars")!.Value, call.Command.NarrowHint);
                output.WriteLine(JsonOutput.Serialize(answer));
            }
            else error.WriteLine("Error: " + TextOutput.Clean(message));
            if (verbose) error.WriteLine(ex);
            return code;
        }
        finally
        {
            output.Flush();
            output.NewLine = newLine;
            TextCodePage.Reset();
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (culture, uiCulture);
        }
    }

    private static int ExitCodeOf(Exception ex) => ex switch
    {
        AutomationException a => a.ExitCode,
        EndOfStreamException => ExitCodes.Failed, // damaged content, though an IOException by type
        IOException or UnauthorizedAccessException => ExitCodes.FileError,
        _ => ExitCodes.Failed,
    };

    private static void Print(CommandCall call, CommandResult result, TextWriter output)
    {
        if (call.Command.Budgeted) OutputBudget.Fit(result.Json, call.Arguments.Number("max-chars")!.Value, call.Command.NarrowHint);
        if (call.Arguments.Flag("json"))
        {
            output.WriteLine(JsonOutput.Serialize(result.Json));
            return;
        }
        if (result.Text is { } write) write(result.Json, output);
        else TextOutput.WriteObject(result.Json, output);
        if (result.Text is not null && result.Json["truncated"] is not null)
            output.WriteLine($"Cut to fit --max-chars: {string.Join("; ", result.Json["cut"]!.AsArray())}. {result.Json["hint"]}");
    }
}
