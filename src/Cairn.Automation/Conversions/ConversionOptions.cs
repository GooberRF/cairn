using System.Text.Json;
using Cairn.Formats.Text;

namespace Cairn.Automation.Conversions;

/// <summary>
/// The options of one conversion, declared from the Core option type they set: each gets its default from an instance with
/// the app's defaults, so the program cannot offer another. <see cref="Read"/> makes the option type from <c>--options</c>.
/// </summary>
/// <example>
/// <code>
/// static readonly ConversionOptions&lt;DdsEncodeOptions&gt; Dds = new ConversionOptions&lt;DdsEncodeOptions&gt;(new())
///     .Choice("format", "The pixel format.", o => o.Format, (o, v) => o with { Format = v })
///     .Integer("mipCount", "The most mip levels.", 1, 15, o => o.MipCount, (o, v) => o with { MipCount = v!.Value });
/// </code>
/// </example>
/// <param name="defaults">The Core option type with the app's defaults.</param>
public sealed class ConversionOptions<T>(T defaults) where T : notnull
{
    private readonly List<ConversionOption> _options = [];
    private readonly Dictionary<string, Func<T, JsonNode, T>> _setters = new(StringComparer.Ordinal);

    /// <summary>The options, for <see cref="ConversionSpec.Options"/>.</summary>
    public IReadOnlyList<ConversionOption> Specs => _options;

    /// <summary>One value of an enum, spelled in camel case ("whenNeeded"), those of <paramref name="except"/> left out.</summary>
    public ConversionOptions<T> Choice<TEnum>(string name, string summary, Func<T, TEnum> get, Func<T, TEnum, T> set, params TEnum[] except) where TEnum : struct, Enum
    {
        var values = Names<TEnum>(v => !except.Contains(v));
        return Add(new(name, ArgumentType.Choice, summary, Camel(get(defaults).ToString()), [.. values.Keys]), (o, v) => set(o, values[(string)v!]));
    }

    /// <summary>Like <see cref="Choice"/> for an option without a fixed default: null lets the conversion choose, and the summary says how.</summary>
    public ConversionOptions<T> OptionalChoice<TEnum>(string name, string summary, Func<T, TEnum?> get, Func<T, TEnum?, T> set) where TEnum : struct, Enum
    {
        var values = Names<TEnum>(_ => true);
        return Add(new(name, ArgumentType.Choice, summary, get(defaults) is { } d ? Camel(d.ToString()) : null, [.. values.Keys]), (o, v) => set(o, values[(string)v!]));
    }

    /// <summary>Any number of the single flags of a <see cref="FlagsAttribute"/> enum, as an array, those of <paramref name="except"/> left out.</summary>
    public ConversionOptions<T> Choices<TEnum>(string name, string summary, Func<T, TEnum> get, Func<T, TEnum, T> set, params TEnum[] except) where TEnum : struct, Enum
    {
        var values = Names<TEnum>(v => long.PopCount(Convert.ToInt64(v, System.Globalization.CultureInfo.InvariantCulture)) == 1 && !except.Contains(v));
        var current = get(defaults);
        return Add(new(name, ArgumentType.Choice, summary, JsonOutput.Array(values.Where(v => current.HasFlag(v.Value)).Select(v => v.Key)), [.. values.Keys]) { Many = true },
            (o, v) => set(o, (TEnum)Enum.ToObject(typeof(TEnum), v.AsArray().Aggregate(0L, (all, one) => all | Convert.ToInt64(values[(string)one!], System.Globalization.CultureInfo.InvariantCulture)))));
    }

    /// <summary>True or false.</summary>
    public ConversionOptions<T> Boolean(string name, string summary, Func<T, bool> get, Func<T, bool, T> set) =>
        Add(new(name, ArgumentType.Boolean, summary, get(defaults)), (o, v) => set(o, (bool)v));

    /// <summary>A whole number, without a limit of its own above when <paramref name="max"/> is null. The setter gets no null unless the option's own default is null.</summary>
    public ConversionOptions<T> Integer(string name, string summary, int min, int? max, Func<T, int?> get, Func<T, int?, T> set) =>
        Add(new(name, ArgumentType.Integer, summary, get(defaults)) { Min = min, Max = max }, (o, v) => set(o, (int)Number(v)));

    /// <summary>A number with a fraction; with <paramref name="aboveMin"/> it has to be greater than <paramref name="min"/>.</summary>
    public ConversionOptions<T> Number(string name, string summary, double min, double max, Func<T, double?> get, Func<T, double?, T> set, bool aboveMin = false) =>
        Add(new(name, ArgumentType.Number, summary, get(defaults)) { Min = min, Max = max, AboveMin = aboveMin }, (o, v) => set(o, Number(v)));

    /// <summary>Several whole numbers, as an array.</summary>
    public ConversionOptions<T> Integers(string name, string summary, int min, int? max, Func<T, IReadOnlyList<int>?> get, Func<T, IReadOnlyList<int>, T> set) =>
        Add(new(name, ArgumentType.Integer, summary, get(defaults) is { } d ? new JsonArray([.. d.Select(v => JsonValue.Create(v))]) : null) { Many = true, Min = min, Max = max },
            (o, v) => set(o, [.. v.AsArray().Select(n => (int)Number(n!))]));

    /// <summary>Several numbers with a fraction, as an array.</summary>
    public ConversionOptions<T> Numbers(string name, string summary, double min, double max, Func<T, IReadOnlyList<double>?> get, Func<T, IReadOnlyList<double>, T> set) =>
        Add(new(name, ArgumentType.Number, summary, get(defaults) is { } d ? new JsonArray([.. d.Select(v => JsonValue.Create(v))]) : null) { Many = true, Min = min, Max = max },
            (o, v) => set(o, [.. v.AsArray().Select(n => Number(n!))]));

    /// <summary>A text.</summary>
    public ConversionOptions<T> Text(string name, string summary, Func<T, string?> get, Func<T, string?, T> set) =>
        Add(new(name, ArgumentType.Text, summary, get(defaults)), (o, v) => set(o, (string)v!));

    /// <summary>Several texts, as an array.</summary>
    public ConversionOptions<T> Texts(string name, string summary, Func<T, IReadOnlyList<string>?> get, Func<T, IReadOnlyList<string>, T> set) =>
        Add(new(name, ArgumentType.Text, summary, get(defaults) is { } d ? JsonOutput.Array(d) : null) { Many = true }, (o, v) => set(o, [.. v.AsArray().Select(t => (string)t!)]));

    /// <summary>A file or folder; the setter gets the full path, taken from the current folder.</summary>
    public ConversionOptions<T> Path(string name, string summary, Func<T, string?> get, Func<T, string?, T> set) =>
        Add(new(name, ArgumentType.Path, summary, get(defaults)), (o, v) => set(o, System.IO.Path.GetFullPath((string)v!)));

    /// <summary>The option type with the values given, and the defaults for those left out.</summary>
    /// <exception cref="AutomationException">An option is unknown or its value is wrong (exit code 2).</exception>
    public T Read(JsonObject? given)
    {
        var result = defaults;
        if (given is null) return result;
        foreach (var (option, value) in OptionValues.Check(_options, given)) result = _setters[option.Name](result, value);
        return result;
    }

    private ConversionOptions<T> Add(ConversionOption option, Func<T, JsonNode, T> set)
    {
        _options.Add(option);
        _setters.Add(option.Name, set);
        return this;
    }

    private static double Number(JsonNode value) => value.GetValue<double>();

    private static Dictionary<string, TEnum> Names<TEnum>(Func<TEnum, bool> offered) where TEnum : struct, Enum =>
        Enum.GetValues<TEnum>().Where(offered).Distinct().ToDictionary(v => Camel(v.ToString()), StringComparer.Ordinal);

    private static string Camel(string name) => JsonNamingPolicy.CamelCase.ConvertName(name);
}

/// <summary>Checks the values of <c>--options</c>.</summary>
public static class OptionValues
{
    /// <summary>The options given with their values: numbers as <see cref="double"/>, choices in the option's own spelling.</summary>
    /// <exception cref="AutomationException">An option is unknown or its value is wrong (exit code 2).</exception>
    public static IReadOnlyList<(ConversionOption Option, JsonNode Value)> Check(IReadOnlyList<ConversionOption> options, JsonObject given)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(given);
        var result = new List<(ConversionOption, JsonNode)>();
        foreach (var (name, value) in Given(given))
        {
            var option = options.FirstOrDefault(o => o.Name == name) ?? throw Unknown(options, name);
            result.Add((option, option.Many ? List(option, value) : Single(option, value)));
        }
        return result;
    }

    /// <summary>
    /// The options given that <paramref name="options"/> has, for one file of a batch whose files take different ones, and
    /// the names of the rest.
    /// </summary>
    public static (JsonObject Taken, IReadOnlyList<string> Others) Split(IReadOnlyList<ConversionOption> options, JsonObject given)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(given);
        var taken = new JsonObject();
        var others = new List<string>();
        foreach (var (name, value) in Given(given))
        {
            if (options.Any(o => o.Name == name)) taken[name] = value?.DeepClone();
            else others.Add(name);
        }
        return (taken, others);
    }

    /// <summary>
    /// Checks the options given for a batch: each is taken by some file's conversion, and its value is right for at least
    /// one of those that take it.
    /// </summary>
    /// <exception cref="AutomationException">One is not (exit code 2).</exception>
    public static void CheckForSome(IReadOnlyList<IReadOnlyList<ConversionOption>> conversions, JsonObject given)
    {
        ArgumentNullException.ThrowIfNull(conversions);
        ArgumentNullException.ThrowIfNull(given);
        foreach (var (name, value) in Given(given))
        {
            var taking = conversions.Where(c => c.Any(o => o.Name == name)).ToList();
            if (taking.Count == 0) throw Unknown([.. conversions.SelectMany(c => c).DistinctBy(o => o.Name)], name);
            AutomationException? wrong = null;
            foreach (var options in taking)
            {
                try
                {
                    Check(options, new JsonObject { [name] = value?.DeepClone() });
                    wrong = null;
                    break;
                }
                catch (AutomationException ex) { wrong ??= ex; }
            }
            if (wrong is not null) throw wrong;
        }
    }

    // a name given twice, and half of a character that takes two \u codes, only show when they are first read
    private static List<KeyValuePair<string, JsonNode?>> Given(JsonObject given)
    {
        try
        {
            ReadTexts(given);
            return [.. given];
        }
        catch (ArgumentException) { throw AutomationException.Usage("--options gives a name twice."); }
        catch (InvalidOperationException) { throw AutomationException.Usage("--options has a text with half of a character written as two \\u codes."); }
    }

    private static void ReadTexts(JsonNode? node)
    {
        if (node is JsonObject members) foreach (var (_, value) in members) ReadTexts(value);
        else if (node is JsonArray items) foreach (var item in items) ReadTexts(item);
        else if (node?.GetValueKind() == JsonValueKind.String) _ = node.ToString();
    }

    private static AutomationException Unknown(IReadOnlyList<ConversionOption> options, string name)
    {
        if (options.Count == 0) return AutomationException.Usage($"The conversion has no option '{name}': it has none.");
        string? close = EditDistance.Closest(name, options.Select(o => o.Name));
        return AutomationException.Usage($"The conversion has no option '{name}'.{(close is null ? string.Empty : $" Did you mean {close}?")} Its options are {string.Join(", ", options.Select(o => o.Name))}.");
    }

    private static JsonArray List(ConversionOption option, JsonNode? value) =>
        value is JsonArray array ? new JsonArray([.. array.Select(v => Single(option, v))]) : throw Wrong(option, value);

    private static JsonNode Single(ConversionOption option, JsonNode? value)
    {
        var kind = value?.GetValueKind() ?? JsonValueKind.Null;
        switch (option.Type)
        {
            case ArgumentType.Boolean when kind is JsonValueKind.True or JsonValueKind.False:
                return value!.DeepClone();
            case ArgumentType.Integer or ArgumentType.Number when kind == JsonValueKind.Number:
                double number = value!.Deserialize<double>();
                if (!double.IsFinite(number) || number < option.Min || (option.AboveMin && (float)number <= option.Min) || number > option.Max || (option.Type == ArgumentType.Integer && (number != Math.Floor(number) || Math.Abs(number) > int.MaxValue))) break;
                return JsonValue.Create(number);
            case ArgumentType.Choice when kind == JsonValueKind.String && option.Choices!.FirstOrDefault(c => string.Equals(c, value!.ToString(), StringComparison.OrdinalIgnoreCase)) is { } choice:
                return JsonValue.Create(choice);
            case ArgumentType.Text when kind == JsonValueKind.String:
                return value!.DeepClone();
            case ArgumentType.Path when kind == JsonValueKind.String:
                string path = value!.ToString();
                try { Path.GetFullPath(path); }
                catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { break; }
                return JsonValue.Create(path);
        }
        throw Wrong(option, value);
    }

    private static AutomationException Wrong(ConversionOption option, JsonNode? value)
    {
        string range = (option.Min, option.Max) switch
        {
            ({ } min, { } max) when option.AboveMin => string.Create(System.Globalization.CultureInfo.InvariantCulture, $" greater than {min} and at most {max}"),
            ({ } min, { } max) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $" from {min} to {max}"),
            ({ } min, null) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $" of at least {min}"),
            _ => string.Empty,
        };
        string one = option.Type switch
        {
            ArgumentType.Boolean => "true or false",
            ArgumentType.Integer => "a whole number" + range,
            ArgumentType.Number => "a number" + range,
            ArgumentType.Choice => "one of " + string.Join(", ", option.Choices!),
            ArgumentType.Path => "a path as text",
            _ => "a text",
        };
        return AutomationException.Usage($"The option '{option.Name}' must be {(option.Many ? "an array, each value " : string.Empty)}{one}, not {value?.ToJsonString() ?? "null"}.");
    }
}
