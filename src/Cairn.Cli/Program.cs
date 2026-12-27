using System.Globalization;
using System.Text;

namespace Cairn.Cli;

internal static class Program
{
    private static int Main(string[] args)
    {
        // The same output on every machine, on every thread: some of Core formats with the current culture.
        var user = CultureInfo.CurrentCulture;
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
        // CliApp reads the user's code page from it, then runs under the invariant culture too
        CultureInfo.CurrentCulture = user;

        // UTF-8 without a byte-order mark, whatever the console's code page; the console is put back afterwards.
        var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        Encoding? before = null;
        try
        {
            if (!Console.IsOutputRedirected)
            {
                before = Console.OutputEncoding;
                Console.OutputEncoding = utf8;
            }
            using var output = new StreamWriter(Console.OpenStandardOutput(), utf8, 16384);
            using var error = new StreamWriter(Console.OpenStandardError(), utf8) { AutoFlush = true };
            // Standard output holds the result only: anything a library prints goes with the diagnostics.
            Console.SetOut(error);
            return CliApp.Run(args, output, error);
        }
        catch (IOException)
        {
            // the reader of a pipe went away
            return ExitCodes.FileError;
        }
        finally
        {
            if (before is not null) Console.OutputEncoding = before;
        }
    }
}
