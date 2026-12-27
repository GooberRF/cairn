using System.Globalization;
using System.Text;

namespace Cairn.Automation.Handlers;

/// <summary>
/// The code page of animated textures that are not UTF-8, for one run: the one <c>--codepage</c> names, else that of the
/// culture the program was started under, as in the window. The program itself runs under the invariant culture, which
/// would make it Windows-1252 everywhere.
/// </summary>
public static class TextCodePage
{
    /// <summary>The argument's name.</summary>
    internal const string Argument = "codepage";

    // of the run, not of the process: tests run several at a time
    private static readonly AsyncLocal<Encoding?> Chosen = new();

    /// <summary>The run's code page; null outside a run.</summary>
    internal static Encoding? Current => Chosen.Value;

    /// <summary>Chooses the run's code page.</summary>
    /// <param name="culture">The culture the program was started under.</param>
    /// <param name="arguments">The run's arguments.</param>
    /// <exception cref="AutomationException"><c>--codepage</c> names none that can be used (exit code 2).</exception>
    public static void Choose(CultureInfo culture, Commands.CommandArguments arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
#if CAIRN_MODULE_ATX
        Chosen.Value = !arguments.Knows(Argument) || arguments.Number(Argument) is not { } number ? Cairn.Atx.Workspace.AtxTextFiles.AnsiEncoding(culture)
            : Cairn.Atx.Workspace.AtxTextFiles.CodePage(number)
                ?? throw AutomationException.Usage(FormattableString.Invariant($"--codepage {number} is not a code page a text file without a byte-order mark can be in. Give a number such as 1252 (Western European), 1251 (Cyrillic) or 932 (Japanese). UTF-8 needs none: it is recognised."));
#endif
    }

    /// <summary>Forgets it.</summary>
    public static void Reset() => Chosen.Value = null;
}
