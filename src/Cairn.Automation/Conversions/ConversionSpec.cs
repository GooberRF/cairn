using Cairn.Formats;

namespace Cairn.Automation.Conversions;

/// <summary>One option of a conversion. <see cref="ConversionOptions{T}"/> makes them from the Core option type they set.</summary>
/// <param name="Name">The key in <c>--options</c>.</param>
/// <param name="Type">What the value is.</param>
/// <param name="Summary">What it does.</param>
/// <param name="Default">The value used when it is left out: the same as in the app's dialog.</param>
/// <param name="Choices">The allowed values of a <see cref="ArgumentType.Choice"/>.</param>
public sealed record ConversionOption(string Name, ArgumentType Type, string Summary, JsonNode? Default = null, IReadOnlyList<string>? Choices = null)
{
    /// <summary>True when the value is an array of such values.</summary>
    public bool Many { get; init; }

    /// <summary>The least number allowed, or null.</summary>
    public double? Min { get; init; }

    /// <summary>True when the number has to be greater than <see cref="Min"/>, also once it is stored in single precision.</summary>
    public bool AboveMin { get; init; }

    /// <summary>The greatest number allowed, or null.</summary>
    public double? Max { get; init; }
}

/// <summary>One thing a file can be converted to.</summary>
/// <param name="Target">What <c>convert --to</c> takes ("dds").</param>
/// <param name="Title">What it makes ("DirectDraw Surface image").</param>
/// <param name="Lossy">True when the result holds less than the source.</param>
/// <param name="Options">Its options.</param>
public sealed record ConversionSpec(string Target, string Title, bool Lossy, IReadOnlyList<ConversionOption> Options)
{
    /// <summary>A target as the module's Core describes it, which is what the app's Convert to menu shows.</summary>
    public ConversionSpec(ConversionTargetInfo target, IReadOnlyList<ConversionOption> options)
        : this((target ?? throw new ArgumentNullException(nameof(target))).Extension.TrimStart('.'), target.Title, target.Lossy, options) { }

    /// <summary>Why it cannot be done on this machine (a library that does not load), or null when it can.</summary>
    public string? Unavailable { get; init; }

    public JsonObject ToJson()
    {
        var json = new JsonObject
        {
            ["target"] = Target,
            ["title"] = Title,
            ["lossy"] = Lossy,
        };
        if (Unavailable is not null) json["unavailable"] = Unavailable;
        json["options"] = new JsonArray([.. Options.Select(OptionJson)]);
        return json;
    }

    private static JsonObject OptionJson(ConversionOption o)
    {
        var json = new JsonObject
        {
            ["name"] = o.Name,
            ["type"] = o.Type.ToString().ToLowerInvariant(),
            ["summary"] = o.Summary,
        };
        if (o.Many) json["many"] = true;
        if (o.Default is not null) json["default"] = o.Default.DeepClone();
        if (o.Min is { } min) json["min"] = min;
        if (o.AboveMin) json["aboveMin"] = true;
        if (o.Max is { } max) json["max"] = max;
        if (o.Choices is { Count: > 0 } choices) json["choices"] = JsonOutput.Array(choices);
        return json;
    }
}

/// <summary>
/// A file a conversion makes. Its content can be made when it is asked for, so that a conversion too large to write is
/// refused by its sizes alone.
/// </summary>
public sealed class PlannedFile
{
    private readonly Func<byte[]> _make;

    /// <param name="name">Its bare file name, below the output folder.</param>
    /// <param name="data">Its content.</param>
    public PlannedFile(string name, byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        (Name, Size, _make) = (name, data.Length, () => data);
    }

    /// <param name="name">Its bare file name, below the output folder.</param>
    /// <param name="size">Its size in bytes when known beforehand, else null.</param>
    /// <param name="make">Makes its content. Called once at most, before anything is written.</param>
    public PlannedFile(string name, long? size, Func<byte[]> make) => (Name, Size, _make) = (name, size, make);

    public string Name { get; }

    public long? Size { get; }

    /// <summary>How it stands to what the output folder holds; only a plan of <see cref="ConversionPlan.ForFolder"/> says anything but the default.</summary>
    public PlannedPlace Place { get; init; }

    /// <summary>Makes the content.</summary>
    public byte[] Data() => _make();
}

/// <summary>How a file of a conversion that looked into its output folder stands to what is there.</summary>
public enum PlannedPlace
{
    /// <summary>It replaces a file of its name only with <c>--overwrite</c>.</summary>
    Ordinary,
    /// <summary>Its name was chosen because the folder has no such file: it never replaces one, not even with <c>--overwrite</c>.</summary>
    Free,
    /// <summary>The folder holds it already, byte for byte: it is left as it is.</summary>
    Held,
    /// <summary>It replaces an earlier one that Cairn wrote for the same source.</summary>
    Own,
}

/// <summary>What a conversion makes; nothing is written yet.</summary>
/// <param name="Files">The files, the main one first.</param>
/// <param name="Report">What was lost, changed or missing: findings of the module's own, or those of <see cref="ConversionNotes"/>.</param>
public sealed record ConversionPlan(IReadOnlyList<PlannedFile> Files, IReadOnlyList<Finding> Report)
{
    /// <summary>
    /// For a conversion whose file names depend on what the output folder holds: the files for that folder, used in place of
    /// <see cref="Files"/> once the folder is known. Null for every other conversion.
    /// </summary>
    public Func<string, IReadOnlyList<PlannedFile>>? ForFolder { get; init; }

    /// <summary>
    /// The files under other names, for a batch in which an earlier file has made one of the main file's name; it is told
    /// which names are taken. Null when the app's batch leaves the later file out instead.
    /// </summary>
    public Func<Func<string, bool>, IReadOnlyList<PlannedFile>>? Renamed { get; init; }
}

/// <summary>Makes findings of what a Core conversion says in plain sentences.</summary>
public static class ConversionNotes
{
    /// <summary>Something worth knowing; nothing is wrong.</summary>
    public static Finding Note(string message) => new(CommonRules.ConversionNote, Severity.Info, message);

    /// <summary>Something the result has differently from the source.</summary>
    public static Finding Changed(string message) => new(CommonRules.ConversionChanged, Severity.Warning, message);

    /// <summary>A part of the source that is not in the result.</summary>
    public static Finding LeftOut(string message) => new(CommonRules.ConversionLeftOut, Severity.Warning, message);

    /// <summary>Why the conversion makes nothing: for a plan without files.</summary>
    public static Finding Blocked(string message) => new(CommonRules.ConversionBlocked, Severity.Error, message);
}
