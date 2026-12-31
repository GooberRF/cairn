namespace Cairn.Automation.Catalog;

/// <summary>
/// Every command of <c>cairn-cli</c>, as data. The argument parser, <c>help</c>, <c>help &lt;command&gt;</c> and
/// <c>help --json</c> are generated from it, and a snapshot test keeps it from changing by accident. What runs a
/// command is in <see cref="Commands.CommandRegistry"/>.
/// </summary>
public static class CommandCatalog
{
    public const string ProgramName = "cairn-cli";

    /// <summary>What the program is, for the top of the help.</summary>
    public const string ProgramSummary =
        "Inspects, checks, converts and packs Red Faction asset files. Files are judged by how Alpine Faction loads them.";

    private static readonly string[] Severities = ["info", "warning", "error"];

    /// <summary>Taken by every command.</summary>
    public static IReadOnlyList<ArgumentSpec> OutputArguments { get; } =
    [
        new("json", ArgumentType.Flag, "Print one JSON object on standard output and nothing else."),
        new("max-chars", ArgumentType.Integer, "The most characters of result to print; longer lists are cut and marked as truncated.")
            { Default = "24000", Min = 1000, Max = 10_000_000 },
        new("verbose", ArgumentType.Flag, "Print the technical details of a failure on standard error."),
    ];

    /// <summary>Taken by every command that looks assets up; without them the app's settings are read (never written).</summary>
    public static IReadOnlyList<ArgumentSpec> SessionArguments { get; } =
    [
        new("game-dir", ArgumentType.Path, "The Red Faction folder to use in place of the one in the settings.") { ValueName = "folder" },
        new("mod", ArgumentType.Text, "Look assets up as when the game is started with this mod: the packfiles in mods\\<name> of the game folder count too, loaded last. Without it they do not count.") { ValueName = "name" },
        new("search", ArgumentType.Path, "A search folder; those given replace the settings' search folders.") { ValueName = "folder", Repeatable = true },
        new("settings", ArgumentType.Path, "The settings file to read in place of the app's own. The game folder is then not looked for on this machine.") { ValueName = "file" },
        new("install", ArgumentType.Path, "An install folder of the source game, for Cube engine maps.") { ValueName = "folder", Repeatable = true },
    ];

    /// <summary>Every command, in the order the help lists them.</summary>
    public static IReadOnlyList<CommandSpec> All { get; } = Build();

    /// <summary>The command with this name, or null.</summary>
    public static CommandSpec? Find(string name) => All.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));

    private static ArgumentSpec PathArgument(string summary) => new("path", ArgumentType.Path, summary) { Positional = true, Required = true };

    private static ArgumentSpec Entry(string summary = "Work on this entry of the packfile or archive at <path>.") =>
        new("entry", ArgumentType.Text, summary) { ValueName = "name" };

    private static ArgumentSpec CodePage() =>
        new(Handlers.TextCodePage.Argument, ArgumentType.Integer, "The code page of animated textures (.atx) that are not UTF-8, such as 1251. The one of this machine's regional settings when left out, as in Cairn's window.") { ValueName = "number", Min = 1, Max = 65535 };

    private static ArgumentSpec IfHash() =>
        new("if-hash", ArgumentType.Text, "The file's current SHA-256, as read, check and inspect give it. The command changes nothing when the file no longer has it.") { ValueName = "sha256" };

    private static ArgumentSpec BackupDir() =>
        new("backup-dir", ArgumentType.Path, "Where the copy of a file is kept before it is changed.") { ValueName = "folder", Default = @"%LOCALAPPDATA%\Cairn\cli-backups" };

    private static ArgumentSpec Force() =>
        new("force", ArgumentType.Flag, "Change an existing file without --if-hash.");

    private static ArgumentSpec DryRun() =>
        new("dry-run", ArgumentType.Flag, "Report what would be written, and write nothing.");

    private static ArgumentSpec DryRunOfChange() =>
        new("dry-run", ArgumentType.Flag, "Check everything and show the lines that would change, and write nothing.");

    private static ArgumentSpec NoEntry() =>
        new("entry", ArgumentType.Text, "Refused: a file inside a packfile is not changed in place. Copy it out with extract, change the copy, and put it back with pack.") { ValueName = "name" };

    private static ArgumentSpec Overwrite() =>
        new("overwrite", ArgumentType.Flag, "Replace files that exist. Without it, nothing is written when one does.");

    private static ArgumentSpec MaxOutputBytes(string fallback) =>
        new("max-output-bytes", ArgumentType.Integer, "The most bytes to write in all. A larger output is refused before anything is written.") { Default = fallback, Min = 0, Max = 1L << 40 };

    private static List<CommandSpec> Build() =>
    [
        new("info",
            "Shows the version, the game folder and how it was found, the search order for assets, the formats this build handles, and what is unavailable and why. Start here when a lookup does not find what you expect.",
            []) { ResolvesAssets = true },

        new("list",
            "Lists a folder, or the entries of a packfile or archive (.vpp, .toc_group, .cache, .cfl): name, format, size and a one-line description such as an image's size or a sound's length. Page through long lists with --limit and --offset.",
            [
                PathArgument("A folder, packfile or archive."),
                new("filter", ArgumentType.Text, "Only names that match: * and ? are wildcards; without them, any name containing the text. Case is ignored.") { ValueName = "pattern" },
                new("recursive", ArgumentType.Flag, "Also list sub-folders, and the entries of the packfiles and archives in the folder."),
                new("limit", ArgumentType.Integer, "The most entries to list.") { Default = "200", Min = 1, Max = 1_000_000 },
                new("offset", ArgumentType.Integer, "How many matching entries to skip first.") { Default = "0", Min = 0 },
            ]) { ResolvesAssets = true, NarrowHint = "Narrow with --filter, or page with --limit and --offset." },

        new("inspect",
            "Shows what one file is: format, version, dimensions, counts and the files it refers to, with its SHA-256. For an entry of a packfile or archive, name it with --entry.",
            [
                PathArgument("A file."),
                Entry(),
                new("detail", ArgumentType.Choice, "How much to show.") { Choices = ["brief", "normal", "full"], Default = "normal" },
                CodePage(),
            ]) { ResolvesAssets = true, NarrowHint = "Use --detail brief or normal, or raise --max-chars." },

        new("check",
            "Checks a file, every file of a folder, or a packfile or archive with the same rules as Cairn's Problems panel, and lists the findings, worst first. A packfile is checked as a whole; add --recursive to check its entries too, so one call checks a whole mod. Gives the SHA-256 of a single file. With --fail-on the exit code is 5 when a finding is that severe or worse.",
            [
                PathArgument("A file, folder, packfile or archive."),
                Entry(),
                new("recursive", ArgumentType.Flag, "Also check sub-folders, and the entries of packfiles and archives."),
                new("min-severity", ArgumentType.Choice, "List only findings at least this severe. The counts still cover all of them.") { Choices = Severities, Default = "info" },
                new("codes", ArgumentType.Text, "Look only at these rule codes, separated by commas.") { ValueName = "code,code", Repeatable = true, SplitCommas = true },
                new("fail-on", ArgumentType.Choice, "End with exit code 5 when a finding is at least this severe.") { Choices = Severities },
                CodePage(),
            ]) { ResolvesAssets = true, NarrowHint = "Narrow with --min-severity warning or error, --codes, or a smaller <path>." },

        new("resolve",
            "Shows where the game finds an asset by name, which other copies that one hides, and the order in which places are searched. For a level (.rfl) on the disk, shows whether the copy the game uses, the last one loaded, hides it. The exit code is 1 when nobody has the file, and 4 when that cannot be said because the game folder is not known (found is then unknown).",
            [
                new("name", ArgumentType.Text, "The asset's file name, such as rock02.tga, or a level's path.") { Positional = true, Required = true },
                new("from", ArgumentType.Path, "Search this folder first, as if a file in it asked for the asset.") { ValueName = "folder" },
            ]) { ResolvesAssets = true },

        new("read",
            "Prints the text of a table (.tbl) or animated texture (.atx) with line numbers, its encoding, its newline style and its SHA-256. Read before write: write needs the SHA-256.",
            [
                PathArgument("A .tbl or .atx file, or the packfile that holds it."),
                Entry(),
                new("start", ArgumentType.Integer, "The first line to print.") { Default = "1", Min = 1 },
                new("count", ArgumentType.Integer, "The most lines to print; all when left out.") { Min = 1 },
                CodePage(),
            ]) { NarrowHint = "Read a part with --start and --count, or raise --max-chars for a very long line." },

        new("conversions",
            "Lists what a file can be converted to, whether each conversion loses anything, and its options with their defaults. Use a target with convert --to and the options with convert --options.",
            [PathArgument("A file."), Entry()]) { ResolvesAssets = true },

        new("write",
            "Changes the text of a table (.tbl) or animated texture (.atx), or creates one, keeping its encoding and newline style. The new text is checked first and refused when it adds an error. Changing an existing file needs --if-hash, and the original is copied to the backup folder.",
            [
                PathArgument("The .tbl or .atx file to write."),
                new("text-file", ArgumentType.Path, "A UTF-8 file holding the whole new text. Give this or --edits.") { ValueName = "file" },
                new("edits", ArgumentType.Json, "The changes to make, as a JSON array of {\"start\": 12, \"count\": 2, \"lines\": [\"new line\"]}: the 2 lines from line 12 become the lines given, any number of them. With \"count\" 0 the lines go in before \"start\" (one past the last line adds at the end); without \"lines\" the old ones are deleted. Every number is a line as read shows it, before any of the changes, and changes may not overlap. Give this or --text-file."),
                IfHash(),
                new("allow-errors", ArgumentType.Flag, "Write even when the new text adds an error."),
                CodePage(),
                DryRunOfChange(),
                Force(),
                BackupDir(),
                NoEntry(),
            ]) { Writes = true, ResolvesAssets = true, NarrowHint = "Raise --max-chars to see everything; the file is not affected by the cut." },

        new("fix",
            "Applies the repairs that check offers and that need no person to choose anything, then checks the file again. Choose them by finding with --fix, or by rule with --codes. Changing the file needs --if-hash, and the original is copied to the backup folder.",
            [
                PathArgument("The file to repair."),
                IfHash(),
                new("fix", ArgumentType.Text, "The repair to apply, by the id check gives it, such as TBL103@ammo.tbl:4:1/0. The finding's id alone will do when it offers one repair. Give this or --codes.") { ValueName = "id", Repeatable = true },
                new("codes", ArgumentType.Text, "Apply the repair of every finding with these rule codes, separated by commas. Findings that offer several repairs, or none, are left and reported. Give this or --fix.") { ValueName = "code,code", Repeatable = true, SplitCommas = true },
                CodePage(),
                DryRunOfChange(),
                Force(),
                BackupDir(),
                NoEntry(),
            ]) { Writes = true, ResolvesAssets = true, NarrowHint = "Raise --max-chars to see everything; the file is not affected by the cut." },

        new("convert",
            "Converts a file, or an entry of a packfile or archive, to another format and lists the files written, with notes on anything lost. See conversions for the targets and options. The source is never changed. With --entries or --filter it converts many files of a folder, packfile or archive into one folder and reports on each; files without the target are skipped. If one fails nothing is written, unless --keep-going is given; the exit code is 1 either way, or 4 when only reading or writing files failed.",
            [
                PathArgument("The file to convert, the packfile or archive that holds it, or a folder."),
                Entry("Convert this entry of the packfile or archive at <path>."),
                new("entries", ArgumentType.Text, "A file or entry to convert; repeat it for more. Give this or --filter.") { ValueName = "name", Repeatable = true },
                new("filter", ArgumentType.Text, "Convert the files or entries that match, as in list; * takes all of them.") { ValueName = "pattern" },
                new("recursive", ArgumentType.Flag, "With --entries or --filter on a folder: also take sub-folders, and the entries of packfiles and archives."),
                new("to", ArgumentType.Text, "The target, as conversions names it.") { ValueName = "target", Required = true },
                new("out", ArgumentType.Path, "The folder to write to, made when it does not exist; for a conversion that makes one file, also the file. Inside the game's folder only under user_maps.") { ValueName = "folder", Required = true },
                new("options", ArgumentType.Json, "The conversion's options, as a JSON object. Those left out keep their defaults."),
                new("keep-going", ArgumentType.Flag, "With --entries or --filter: write the files that convert even when others fail."),
                Overwrite(),
                DryRun(),
                MaxOutputBytes("1073741824"),
            ]) { Writes = true, ResolvesAssets = true, NarrowHint = "Convert fewer files with --entries or --filter, or raise --max-chars." },

        new("extract",
            "Copies entries of a packfile or archive to a folder. Entries whose names are not plain file names are refused and reported, never renamed. The exit code is 1 when an entry asked for was not written.",
            [
                new("container", ArgumentType.Path, "The packfile or archive.") { Positional = true, Required = true },
                new("entries", ArgumentType.Text, "The entry to extract. Give this or --filter.") { ValueName = "name", Repeatable = true },
                new("filter", ArgumentType.Text, "Extract the entries that match, as in list; * takes all of them.") { ValueName = "pattern" },
                new("out", ArgumentType.Path, "The folder to write to, made when it does not exist. Inside the game's folder only under user_maps.") { ValueName = "folder", Required = true },
                Overwrite(),
                DryRun(),
                MaxOutputBytes("4294967296"),
            ]) { Writes = true, ResolvesAssets = true, NarrowHint = "Extract fewer entries with --entries or --filter." },

        new("pack",
            "Builds a packfile (.vpp) from files, or from another packfile with entries added, replaced and removed. The result is checked first and refused when it has an error. Give the same file to --base and --out to change it in place. Never writes in the game's folder except under user_maps. Changing an existing packfile needs --if-hash, and the original is copied to the backup folder.",
            [
                new("out", ArgumentType.Path, "The packfile to write.") { ValueName = "file", Required = true },
                new("base", ArgumentType.Path, "The packfile to start from; an empty one when left out. It is not changed, unless --out names it too.") { ValueName = "file" },
                new("add", ArgumentType.Path, "A file to add under its own name, or a folder whose files to add, sub-folders included. A packfile has no folders, so only the names of the files are kept.") { Repeatable = true },
                new("remove", ArgumentType.Text, "An entry of the base packfile to leave out, every copy of it. This is done before anything is added.") { ValueName = "name", Repeatable = true },
                new("clash", ArgumentType.Choice, "What to do when an added file has the name of an entry or of another added file: take the new one, keep the one that is there, or refuse. Case is ignored.") { Choices = ["replace", "keep", "fail"], Default = "fail" },
                IfHash(),
                new("dry-run", ArgumentType.Flag, "Check everything and show what would be added, replaced, removed and kept, and write nothing."),
                Force(),
                BackupDir(),
            ]) { Writes = true, ResolvesAssets = true, NarrowHint = "Raise --max-chars to see everything; the packfile is not affected by the cut." },

        new("rules",
            "Explains the rule codes that check reports: title, severity and what to do about each. Give a code, or the start of one (VPP) for a whole group; without one, all are listed.",
            [new("code", ArgumentType.Text, "A rule code, or the start of one.") { Positional = true }])
            { NarrowHint = "Give a code, or the start of one such as VPP." },

        new("schema",
            "Shows what a game table, or an animated texture (.atx), holds: its sections, and their fields with types and order. Use it before editing one instead of guessing a field. Without a table, lists what it knows.",
            [
                new("table", ArgumentType.Text, "The table's file name, such as weapons.tbl, or atx for animated textures; everything it knows is listed when left out.") { Positional = true },
                new("filter", ArgumentType.Text, "Only fields whose name or section matches, and the fields under them; without a table, only tables that match. Patterns are as in list.") { ValueName = "pattern" },
            ]) { NarrowHint = "Narrow with --filter, or raise --max-chars." },

        new("help",
            "Shows the commands, or one command's arguments. With --json, the whole catalog of commands and arguments as data. The help is never cut.",
            [new("command", ArgumentType.Text, "The command to explain.") { Positional = true }]) { Budgeted = false },
    ];
}
