using System.Globalization;
using System.Text;
using Cairn.Lvl.Model;

namespace Cairn.Lvl.Reading;

/// <summary>
/// Read access to a Cube-engine install, by paths relative to its root with forward slashes (<c>packages/base/x.cfg</c>).
/// A path that is absolute, has a drive or climbs out with <c>..</c> is refused, so nothing outside the root is read.
/// </summary>
public sealed class CubeFiles
{
    private readonly Func<string, byte[]?> _read;
    private readonly Func<string, bool> _exists;

    /// <param name="read">The bytes of a file (a normalised relative path), or null when it is not there.</param>
    /// <param name="exists">True when a file is there.</param>
    public CubeFiles(Func<string, byte[]?> read, Func<string, bool> exists)
    {
        _read = read ?? throw new ArgumentNullException(nameof(read));
        _exists = exists ?? throw new ArgumentNullException(nameof(exists));
    }

    /// <summary>A file's bytes, or null when the path is refused or the file is not there.</summary>
    public byte[]? Read(string path) => Normalize(path) is { } p ? _read(p) : null;

    /// <summary>True when the path is allowed and the file is there.</summary>
    public bool Exists(string path) => Normalize(path) is { } p && _exists(p);

    /// <summary>
    /// The path with forward slashes and no empty or <c>.</c> parts, or null when it is empty, absolute, has a drive or a
    /// <c>..</c> part.
    /// </summary>
    public static string? Normalize(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        string p = path.Replace('\\', '/');
        if (p.StartsWith('/') || p.Contains(':') || p.Contains('\0')) return null;
        var parts = new List<string>();
        foreach (string part in p.Split('/'))
        {
            if (part.Length == 0 || part == ".") continue;
            if (part == "..") return null;
            parts.Add(part);
        }
        return parts.Count == 0 ? null : string.Join('/', parts);
    }

    /// <summary>
    /// A name with backslashes as forward slashes, its <c>&lt;command&gt;</c> prefixes and a leading <c>./</c> removed,
    /// as the games clean a slot's or model's file name. Null stays null.
    /// </summary>
    public static string? StripCommands(string? name)
    {
        if (name is null) return null;
        string n = name.Replace('\\', '/');
        if (n.Contains('<'))
        {
            var kept = new StringBuilder(n.Length);
            int at = 0, lt;
            while ((lt = n.IndexOf('<', at)) >= 0 && n.IndexOf('>', lt) is int gt and > 0)
            {
                kept.Append(n, at, lt - at);
                at = gt + 1;
            }
            n = kept.Append(n, at, n.Length - at).ToString();
        }
        if (n.StartsWith("./", StringComparison.Ordinal)) n = n[2..];
        return n;
    }

    /// <summary>
    /// A folder and a name as the games join them: <c>..</c> steps back out of the folder; null when the name is empty
    /// or the result would leave the install root (or is refused by <see cref="Normalize"/>).
    /// </summary>
    public static string? Join(string folder, string? name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        var parts = new List<string>();
        foreach (string part in (folder + "/" + name).Split('/'))
        {
            if (part is "" or ".") continue;
            if (part != "..") parts.Add(part);
            else if (parts.Count == 0) return null;
            else parts.RemoveAt(parts.Count - 1);
        }
        return Normalize(string.Join('/', parts));
    }

    /// <summary>
    /// Files in folders on disk, searched in order as one install (a later folder fills in what an earlier one lacks).
    /// Reads at most <paramref name="maxBytes"/> + 1 bytes of a file, so an oversized one is seen as such without
    /// being loaded whole.
    /// </summary>
    public static CubeFiles FromFolders(IReadOnlyList<string> roots, int maxBytes = CubeScript.MaxFileBytes)
    {
        // each root ends in one separator (a drive root such as X:\ already does)
        var full = roots.Select(r => Path.TrimEndingDirectorySeparator(Path.GetFullPath(r)))
            .Select(r => Path.EndsInDirectorySeparator(r) ? r : r + Path.DirectorySeparatorChar).ToArray();
        return new CubeFiles(p => Find(p) is { } file ? ReadCapped(file, maxBytes) : null, p => Find(p) is not null);

        string? Find(string relative)
        {
            foreach (string root in full)
            {
                string path = Path.GetFullPath(Path.Combine(root, relative));
                if (path.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(path)) return path;
            }
            return null;
        }
    }

    private static byte[]? ReadCapped(string path, int maxBytes)
    {
        try
        {
            using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var buffer = new byte[(int)Math.Min(s.Length, (long)maxBytes + 1)];
            s.ReadExactly(buffer);
            return buffer;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}

/// <summary>Where a Cube-engine install is for a map, and the configs the game runs when it loads the map.</summary>
/// <param name="Game">The game.</param>
/// <param name="Root">The install's root folder (holding <c>data</c> and <c>packages</c>, or <c>config</c> and <c>media</c>).</param>
/// <param name="HasDefaultSettings">True when the root holds the game's default map settings.</param>
public sealed record CubeInstall(CubeGame Game, string Root, bool HasDefaultSettings)
{
    /// <summary>The default map settings the game runs before a map's own config, relative to the root.</summary>
    public static string DefaultSettings(CubeGame game) =>
        game is CubeGame.Tesseract or CubeGame.AssaultCube ? "config/default_map_settings.cfg" : "data/default_map_settings.cfg";

    /// <summary>The folder maps and their files live under (<c>media</c> in Tesseract, <c>packages</c> in the others).</summary>
    private static string MediaFolder(CubeGame game) => game == CubeGame.Tesseract ? "media" : "packages";

    /// <summary>
    /// The install a map belongs to: walking up from its folder, the first folder holding the game's default map
    /// settings; else the folder above the nearest <c>packages</c> (<c>media</c> in Tesseract) folder; else the map's
    /// own folder.
    /// </summary>
    public static CubeInstall Find(string mapPath, CubeGame game)
    {
        string settings = DefaultSettings(game);
        string folder = Path.GetDirectoryName(Path.GetFullPath(mapPath)) ?? Path.GetFullPath(".");
        string? aboveMedia = null;
        for (var d = new DirectoryInfo(folder); d is not null; d = d.Parent)
        {
            if (File.Exists(Path.Combine(d.FullName, settings))) return new CubeInstall(game, d.FullName, true);
            if (aboveMedia is null && d.Parent is not null && string.Equals(d.Name, MediaFolder(game), StringComparison.OrdinalIgnoreCase))
                aboveMedia = d.Parent.FullName;
        }
        return new CubeInstall(game, aboveMedia ?? folder, false);
    }

    /// <summary>The map's own config (beside it, same name, <c>.cfg</c>) relative to the root, or null when outside the root.</summary>
    public string? MapConfig(string mapPath)
    {
        string relative = Path.GetRelativePath(Root, Path.ChangeExtension(Path.GetFullPath(mapPath), ".cfg"));
        return Path.IsPathRooted(relative) ? null : CubeFiles.Normalize(relative);
    }

    /// <summary>The configs the game runs for a map, in order: the default settings (when present) and the map's own.</summary>
    public IReadOnlyList<string> Configs(string mapPath) =>
        [.. new[] { HasDefaultSettings ? DefaultSettings(Game) : null, MapConfig(mapPath) }.OfType<string>()];
}

/// <summary>
/// One command of a script: its name and arguments. An argument is null when it is not a plain value (a <c>$variable</c>,
/// a <c>(computed)</c> value or a <c>[block]</c> with <c>@</c> substitutions), since the reader does not evaluate them.
/// </summary>
public sealed record CubeCommand(string Name, ImmutableArray<string?> Arguments, string File, int Line)
{
    /// <summary>Argument i: "" when missing (as the game passes it), null when not a plain value.</summary>
    public string? Arg(int i) => i < Arguments.Length ? Arguments[i] : "";

    /// <summary>Argument i as the game reads an int (0 when missing or not a plain value).</summary>
    public int Int(int i) => CubeScript.ParseInt(Arg(i));

    /// <summary>Argument i as the game reads a float (0 when missing or not a plain value).</summary>
    public float Float(int i) => CubeScript.ParseFloat(Arg(i));
}

/// <summary>What a sink did with a command.</summary>
public enum CubeCommandResult
{
    /// <summary>Run: it changed what the sink builds.</summary>
    Run,
    /// <summary>Known, and has no effect on what the sink builds (shaders, sounds...).</summary>
    Ignored,
    /// <summary>Not run: unknown, or its arguments could not be read. Counted as skipped.</summary>
    Skipped,
}

/// <summary>Receives the commands a <see cref="CubeScript"/> reads (everything but <c>exec</c>, which the script runs itself).</summary>
public interface ICubeCommandSink
{
    CubeCommandResult Run(CubeScript script, CubeCommand command);
}

/// <summary>
/// A small reader for the Cube engines' config scripts (CubeScript). It splits files into commands (newlines and
/// <c>;</c>; <c>//</c> comments; <c>"strings"</c> with <c>^</c> escapes; <c>[blocks]</c> and <c>(expressions)</c>,
/// nested, skipped whole), runs <c>exec</c> and <c>loop VAR N [body]</c> (the body as written, N times; maps pad their
/// texture lists this way) itself and hands every other command to a sink. It evaluates nothing else: conditions,
/// aliases, expressions and variables are counted as skipped (a <c>$variable</c> argument reaches the sink as null). Files are read only through <see cref="CubeFiles"/>
/// (inside the install root), with caps on nesting, file size, file count and commands, and one budget on the script
/// text parsed over the whole run (<see cref="MaxParsedBytes"/>): when it is spent the run stops with a problem noted
/// and what was read so far stands.
/// </summary>
public sealed class CubeScript
{
    /// <summary>The deepest <c>exec</c> nesting followed.</summary>
    public const int MaxDepth = 16;
    /// <summary>The largest script read.</summary>
    public const int MaxFileBytes = 4 << 20;
    /// <summary>The most script files run.</summary>
    public const int MaxFiles = 4096;
    /// <summary>The most commands read over all files.</summary>
    public const int MaxCommands = 1_000_000;
    /// <summary>The most times a <c>loop</c> body runs.</summary>
    public const int MaxLoop = 0x10000;
    /// <summary>
    /// The most script text parsed over a whole run, in bytes: every file run (each time it runs) and every run of a
    /// <c>loop</c> body counts, each run also costing <see cref="RunCost"/>, so nested loops and configs that exec
    /// themselves stay bounded.
    /// </summary>
    public const long MaxParsedBytes = 64 << 20;
    /// <summary>What each run of a file or loop body costs on top of its length (so empty bodies count too).</summary>
    public const int RunCost = 64;
    /// <summary>The most problems kept (the first ones).</summary>
    public const int MaxProblems = 1000;

    private readonly CubeFiles _files;
    private readonly ICubeCommandSink _sink;
    private readonly CancellationToken _cancel;
    private readonly Dictionary<string, int> _skipped = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _ignored = new(StringComparer.Ordinal);
    private readonly List<string> _filesRun = [];
    private readonly List<string> _missing = [];
    private readonly List<string> _problems = [];
    private int _depth;
    private bool _stopped;

    /// <param name="files">The install's files.</param>
    /// <param name="sink">Receives the commands.</param>
    /// <param name="cancellationToken">Stops the run (checked at each file and loop run).</param>
    public CubeScript(CubeFiles files, ICubeCommandSink sink, CancellationToken cancellationToken = default)
    {
        _files = files ?? throw new ArgumentNullException(nameof(files));
        _sink = sink ?? throw new ArgumentNullException(nameof(sink));
        _cancel = cancellationToken;
    }

    /// <summary>The install's files.</summary>
    public CubeFiles Files => _files;
    /// <summary>Commands run (by the sink or <c>exec</c>).</summary>
    public int Commands { get; private set; }
    /// <summary>Commands not run, by name (<c>(computed)</c> for a command whose name is not a plain word).</summary>
    public IReadOnlyDictionary<string, int> Skipped => _skipped;
    /// <summary>Commands known to have no effect, by name.</summary>
    public IReadOnlyDictionary<string, int> Ignored => _ignored;
    public int SkippedCount => _skipped.Values.Sum();
    public int IgnoredCount => _ignored.Values.Sum();
    /// <summary>The script files run, in order.</summary>
    public IReadOnlyList<string> FilesRun => _filesRun;
    /// <summary>Script files asked for and not found (or refused).</summary>
    public IReadOnlyList<string> Missing => _missing;
    /// <summary>What could not be read as the game would (unclosed blocks, caps reached...).</summary>
    public IReadOnlyList<string> Problems => _problems;
    /// <summary>The script text parsed so far, in bytes, as counted against <see cref="MaxParsedBytes"/>.</summary>
    public long Parsed { get; private set; }

    /// <summary>Runs a script file (a path relative to the install root); false when it is not there or cannot be run.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public bool Exec(string path)
    {
        if (_stopped) return false;
        if (CubeFiles.Normalize(path) is not { } normalized)
        {
            _missing.Add(path);
            return false;
        }
        if (_depth >= MaxDepth)
        {
            Problem($"{normalized}: not run, scripts nest deeper than {MaxDepth}");
            return false;
        }
        if (_filesRun.Count >= MaxFiles)
        {
            Problem($"{normalized}: not run, more than {MaxFiles} scripts");
            return false;
        }
        var bytes = _files.Read(normalized);
        if (bytes is null)
        {
            _missing.Add(normalized);
            return false;
        }
        if (bytes.Length > MaxFileBytes)
        {
            Problem($"{normalized}: not run, larger than {MaxFileBytes >> 20} MB");
            return false;
        }
        if (!Charge(bytes.Length, normalized, 0)) return false;
        _filesRun.Add(normalized);
        _depth++;
        try
        {
            Parse(Encoding.Latin1.GetString(bytes), normalized);
        }
        finally
        {
            _depth--;
        }
        return true;
    }

    /// <summary>Runs script text directly (for tests and inline settings).</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public void RunText(string text, string file = "(text)")
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!Charge(text.Length, file, 0)) return;
        _depth++;
        try
        {
            Parse(text, file);
        }
        finally
        {
            _depth--;
        }
    }

    private void Skip(string name) => _skipped[name] = _skipped.GetValueOrDefault(name) + 1;

    private void Problem(string text)
    {
        if (_problems.Count < MaxProblems) _problems.Add(text);
    }

    /// <summary>
    /// Counts a run of <paramref name="length"/> bytes of script (plus <see cref="RunCost"/>) against
    /// <see cref="MaxParsedBytes"/>; when it does not fit, notes the problem once, stops the whole run and returns false.
    /// </summary>
    private bool Charge(int length, string file, int line)
    {
        _cancel.ThrowIfCancellationRequested();
        long cost = (long)length + RunCost;
        if (!_stopped && Parsed + cost <= MaxParsedBytes)
        {
            Parsed += cost;
            return true;
        }
        if (!_stopped)
        {
            string where = line > 0 ? $"{file}:{line}" : file;
            // always kept, even past MaxProblems: it says why the rest was not read
            _problems.Add($"{where}: the configs are too complex (more than {MaxParsedBytes >> 20} MB of script to read, counting each exec and loop run); the rest is not read");
            _stopped = true;
        }
        return false;
    }

    private void Dispatch(List<string?> words, string file, int line)
    {
        if (Commands + SkippedCount + IgnoredCount >= MaxCommands)
        {
            if (Commands + SkippedCount + IgnoredCount == MaxCommands) Problem($"{file}:{line}: more than {MaxCommands.ToString("N0", CultureInfo.InvariantCulture)} commands; the rest are skipped");
            Skip("(over the limit)");
            return;
        }
        if (words[0] is not { } name)
        {
            Skip("(computed)");
            return;
        }
        if (words.Count >= 2 && words[1] == "=")
        {
            Skip("alias");
            return;
        }
        if (name == "exec")
        {
            if (words.Count >= 2 && words[1] is { } path)
            {
                Commands++;
                Exec(path);
            }
            else Skip(name);
            return;
        }
        if (name == "loop")
        {
            // loop VAR N [body]: maps pad their slot lists this way; the body runs N times as written (no variable is set)
            if (words.Count >= 4 && words[1] is { Length: > 0 } && words[2] is { } count && words[3] is { } body && _depth < MaxDepth)
            {
                int n = ParseInt(count);
                if (n > MaxLoop)
                {
                    Problem($"{file}:{line}: a loop of {n} runs, more than {MaxLoop}; it runs {MaxLoop} times");
                    n = MaxLoop;
                }
                Commands++;
                _depth++;
                try
                {
                    for (int i = 0; i < n && Charge(body.Length, file, line); i++) Parse(body, file, line);
                }
                finally
                {
                    _depth--;
                }
            }
            else Skip(name);
            return;
        }
        switch (_sink.Run(this, new CubeCommand(name, [.. words.Skip(1)], file, line)))
        {
            case CubeCommandResult.Run: Commands++; break;
            case CubeCommandResult.Ignored: _ignored[name] = _ignored.GetValueOrDefault(name) + 1; break;
            default: Skip(name); break;
        }
    }

    // ---------------------------------------------------------------- parsing

    private void Parse(string s, string file, int firstLine = 1)
    {
        int p = 0, line = firstLine;
        var words = new List<string?>();
        int commandLine = 1;
        while (true)
        {
            // one word, or the end of a command
            while (p < s.Length && s[p] is ' ' or '\t' or '\r') p++;
            if (p + 1 < s.Length && s[p] == '/' && s[p + 1] == '/')
            {
                while (p < s.Length && s[p] != '\n') p++;
            }
            if (p >= s.Length || s[p] is '\n' or ';')
            {
                if (words.Count > 0) Dispatch(words, file, commandLine);
                words.Clear();
                if (p >= s.Length || _stopped) return;
                if (s[p] == '\n') line++;
                p++;
                continue;
            }
            if (words.Count == 0) commandLine = line;
            char c = s[p];
            if (c == '"')
            {
                words.Add(QuotedString(s, ref p));
            }
            else if (c is '[' or '(')
            {
                int start = p, startLine = line;
                SkipBlock(s, ref p, ref line);
                if (p > s.Length)
                {
                    Problem($"{file}:{startLine}: '{c}' is never closed; the rest of the file is skipped");
                    p = s.Length;
                    words.Clear();
                    Skip("(unclosed block)");
                    continue;
                }
                string inner = s[(start + 1)..(p - 1)];
                words.Add(c == '[' && !inner.Contains('@') ? inner : null);
            }
            else if (c is ']' or ')')
            {
                Problem($"{file}:{line}: a stray '{c}'");
                p++;
            }
            else
            {
                int start = p;
                while (p < s.Length && s[p] is not (' ' or '\t' or '\r' or '\n' or ';' or '"' or '[' or ']' or '(' or ')')
                       && !(s[p] == '/' && p + 1 < s.Length && s[p + 1] == '/'))
                    p++;
                string word = s[start..p];
                words.Add(word.StartsWith('$') ? null : word);
            }
        }
    }

    /// <summary>A <c>"string"</c> from the opening quote; it ends at the closing quote or the end of the line.</summary>
    private static string QuotedString(string s, ref int p)
    {
        var sb = new StringBuilder();
        p++;
        while (p < s.Length && s[p] is not ('"' or '\n' or '\r'))
        {
            if (s[p] == '^' && p + 1 < s.Length && s[p + 1] is not ('\n' or '\r'))
            {
                char e = s[p + 1];
                sb.Append(e switch { 'n' => '\n', 't' => '\t', 'f' => '\f', _ => e });
                p += 2;
                continue;
            }
            sb.Append(s[p++]);
        }
        if (p < s.Length && s[p] == '"') p++;
        return sb.ToString();
    }

    /// <summary>
    /// Moves past a <c>[block]</c> or <c>(expression)</c> from its opening character, nesting both kinds and passing over
    /// strings and comments inside; leaves <paramref name="p"/> past the end of the text when it is never closed.
    /// </summary>
    private static void SkipBlock(string s, ref int p, ref int line)
    {
        var closers = new Stack<char>();
        closers.Push(s[p] == '[' ? ']' : ')');
        p++;
        while (p < s.Length)
        {
            char c = s[p];
            if (c == '\n') line++;
            if (c == '"')
            {
                QuotedString(s, ref p);
                continue;
            }
            if (c == '/' && p + 1 < s.Length && s[p + 1] == '/')
            {
                while (p < s.Length && s[p] != '\n') p++;
                continue;
            }
            p++;
            if (c is '[' or '(') closers.Push(c == '[' ? ']' : ')');
            else if (c is ']' or ')' && c == closers.Peek())
            {
                closers.Pop();
                if (closers.Count == 0) return;
            }
        }
        p = s.Length + 1;
    }

    // ---------------------------------------------------------------- numbers

    /// <summary>
    /// An int as the game reads one (<c>strtoul</c> with base 0: <c>0x</c> hex, a leading 0 octal, else decimal; the
    /// longest number at the start; 0 when there is none). Null reads as 0.
    /// </summary>
    public static int ParseInt(string? text) => ParseInteger(text, prefixes: true);

    /// <summary>
    /// An int as C's <c>atoi</c> reads one (decimal only: the longest number at the start, a leading 0 is not octal; 0
    /// when there is none). Null reads as 0. Independent of the current culture, as the game is.
    /// </summary>
    public static int Atoi(string? text) => ParseInteger(text, prefixes: false);

    private static int ParseInteger(string? text, bool prefixes)
    {
        if (text is null) return 0;
        int p = 0;
        while (p < text.Length && char.IsWhiteSpace(text[p])) p++;
        bool negative = false;
        if (p < text.Length && text[p] is '+' or '-') negative = text[p++] == '-';
        int radix = 10;
        if (prefixes && p + 1 < text.Length && text[p] == '0' && text[p + 1] is 'x' or 'X' && p + 2 < text.Length && Uri.IsHexDigit(text[p + 2]))
        {
            radix = 16;
            p += 2;
        }
        else if (prefixes && p < text.Length && text[p] == '0') radix = 8;
        ulong value = 0;
        for (; p < text.Length; p++)
        {
            int d = text[p] is >= '0' and <= '9' ? text[p] - '0' : text[p] is >= 'a' and <= 'f' ? text[p] - 'a' + 10 : text[p] is >= 'A' and <= 'F' ? text[p] - 'A' + 10 : 99;
            if (d >= radix) break;
            value = unchecked(value * (ulong)radix + (ulong)d);
            if (value > uint.MaxValue) value = uint.MaxValue + 1UL; // strtoul saturates; keep it out of range
        }
        uint u = value > uint.MaxValue ? uint.MaxValue : (uint)value;
        return unchecked(negative ? -(int)u : (int)u);
    }

    /// <summary>A float as the game reads one (the longest decimal number at the start; 0 when there is none). Null reads as 0.</summary>
    public static float ParseFloat(string? text)
    {
        if (text is null) return 0;
        int p = 0;
        while (p < text.Length && char.IsWhiteSpace(text[p])) p++;
        int start = p;
        if (p < text.Length && text[p] is '+' or '-') p++;
        int digits = 0;
        while (p < text.Length && char.IsAsciiDigit(text[p])) { p++; digits++; }
        if (p < text.Length && text[p] == '.')
        {
            p++;
            while (p < text.Length && char.IsAsciiDigit(text[p])) { p++; digits++; }
        }
        if (digits == 0) return 0;
        int end = p;
        if (p < text.Length && text[p] is 'e' or 'E')
        {
            int q = p + 1;
            if (q < text.Length && text[q] is '+' or '-') q++;
            if (q < text.Length && char.IsAsciiDigit(text[q]))
            {
                while (q < text.Length && char.IsAsciiDigit(text[q])) q++;
                end = q;
            }
        }
        return float.TryParse(text.AsSpan(start, end - start), NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : 0;
    }
}
