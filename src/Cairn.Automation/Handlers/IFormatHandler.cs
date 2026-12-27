namespace Cairn.Automation.Handlers;

/// <summary>What a handler can do with its files.</summary>
[Flags]
public enum FormatCapabilities
{
    None = 0,
    Inspect = 1,
    Check = 2,
    Fix = 4,
    /// <summary>The content is text that <c>read</c> shows and <c>write</c> changes.</summary>
    Text = 8,
    Convert = 16,
    Save = 32,
    /// <summary>The file holds other files (<see cref="IContainerHandler"/>).</summary>
    Container = 64,
}

/// <summary>How much <c>inspect</c> shows.</summary>
public enum DetailLevel
{
    Brief,
    Normal,
    Full,
}

/// <summary>
/// How strongly a handler takes a file. The values are those of <c>ContentClaims</c> in Cairn.Ui, which this project
/// cannot reference, so that the program and the window choose alike.
/// </summary>
public static class Claims
{
    /// <summary>The file is not for this handler.</summary>
    public const int NotMine = 0;

    /// <summary>The extension matches; the content was not recognised (or not looked at).</summary>
    public const int ByName = 1;

    /// <summary>The content was recognised.</summary>
    public const int Recognised = 10;
}

/// <summary>
/// Adapts one format family's Core API to the commands. It holds no format logic: every reader, rule, default and name
/// comes from the module's Core project. A handler has no state of its own and may be called for any number of files.
/// <para>
/// Readers' exceptions pass through: <c>AssetFormatException</c> and <c>InvalidDataException</c> mean a damaged file,
/// <c>IOException</c> and <c>UnauthorizedAccessException</c> one that cannot be read. The commands turn them into a
/// finding or an exit code.
/// </para>
/// </summary>
public interface IFormatHandler
{
    /// <summary>The stable id ("tbl").</summary>
    string Id { get; }

    /// <summary>What the format is called ("Table").</summary>
    string Title { get; }

    /// <summary>The extensions it handles, lower case with the dot.</summary>
    IReadOnlyList<string> Extensions { get; }

    /// <summary>What it can do. A command that needs something it lacks says so; <see cref="FormatCapabilities.None"/> hides the handler.</summary>
    FormatCapabilities Capabilities { get; }

    /// <summary>What it can do with files of one of its <see cref="Extensions"/>: less than <see cref="Capabilities"/> for those that are only read.</summary>
    FormatCapabilities CapabilitiesOf(string extension) => Capabilities;

    /// <summary>One of <see cref="Claims"/> (or between): how strongly the file is this handler's. The highest claim wins.</summary>
    int Claim(FileInput file);

    /// <summary>The facts <c>inspect</c> shows. Names of files it refers to go in an array called "references".</summary>
    JsonObject Inspect(FileInput file, Session session, DetailLevel detail);

    /// <summary>One line for <c>list</c> ("256x256, 32-bit"), or "". Must not throw.</summary>
    string Describe(FileInput file, Session session) => FileFacts.OneLine(file);

    /// <summary>What the module's linter finds, in its order. <see cref="Finding.Attach"/> adds file and id afterwards.</summary>
    IReadOnlyList<Finding> Check(FileInput file, Session session) => [];

    /// <summary>
    /// What <see cref="Check"/> could not check and why (no game folder to look names up in), a sentence each. These are
    /// not findings: nothing is wrong with the file. The same sentence for several files is shown once.
    /// </summary>
    IReadOnlyList<string> CheckNotes(FileInput file, IReadOnlyList<Finding> findings, Session session) => [];

    /// <summary>Every rule <see cref="Check"/> can report, for <c>rules</c>.</summary>
    IReadOnlyList<RuleInfo> Rules => [];

    /// <summary>What this file converts to.</summary>
    IReadOnlyList<ConversionSpec> Conversions(FileInput file) => [];

    /// <summary>Converts in memory and writes nothing.</summary>
    /// <param name="file">The source.</param>
    /// <param name="target">A <see cref="ConversionSpec.Target"/> of <see cref="Conversions"/>.</param>
    /// <param name="options">The options given; those left out take their defaults.</param>
    /// <param name="session">Where assets are looked up.</param>
    ConversionPlan Convert(FileInput file, string target, JsonObject? options, Session session) =>
        throw AutomationException.Failed($"'{file.Name}' has no conversion to '{target}'.");

    /// <summary>
    /// Where the file comes in a batch: lower first, those of one rank in their own order. Of files that make the same
    /// output the first is kept, so this is the module's choice of which.
    /// </summary>
    int BatchRank(FileInput file) => 0;

    /// <summary>
    /// Converts a batch's files in one go, for a conversion whose files decide together what each of them makes. Null when
    /// each is converted by itself with <see cref="Convert"/>, as nearly all are.
    /// </summary>
    /// <returns>For each file its plan, or why it could not be read. A plan without files is one all of whose output another file makes.</returns>
    IReadOnlyList<(ConversionPlan? Plan, string? Error)>? ConvertTogether(IReadOnlyList<FileInput> files, string target, JsonObject? options, Session session) => null;

    /// <summary>
    /// Whether a file of this kind may be written at all. False for formats that are read and converted only, and the write
    /// guard then refuses the file whatever the flags. Asked about the file as it is and about its new content.
    /// </summary>
    bool CanChange(FileInput file) => false;

    /// <summary>
    /// Applies one repair in memory and writes nothing (<see cref="FormatCapabilities.Fix"/>). Several are applied one after
    /// another, each to what the one before made: see <see cref="Writing.Repairs"/>.
    /// </summary>
    /// <param name="file">The file to repair.</param>
    /// <param name="finding">The place of the finding in what <see cref="Check"/> returns for this file.</param>
    /// <param name="fix">The place of the repair in that finding's <see cref="Finding.Fixes"/>.</param>
    /// <param name="session">Where assets are looked up.</param>
    /// <returns>The file's new content.</returns>
    byte[] Fix(FileInput file, int finding, int fix, Session session) =>
        throw AutomationException.Failed($"cairn-cli has no repairs for '{file.Name}'.");

    /// <summary>
    /// What a repair changes in the file besides what it repairs, because the module writes the whole file anew: a sentence
    /// for the user, or null when the rest stays byte for byte.
    /// </summary>
    string? RewriteNote(FileInput file) => null;
}
