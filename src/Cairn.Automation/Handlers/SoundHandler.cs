#if CAIRN_MODULE_SND
using Cairn.Formats;
using Cairn.Formats.Audio;
using Cairn.Snd;

namespace Cairn.Automation.Handlers;

/// <summary>Sounds and music (.wav, .ogg, and the formats that are only read).</summary>
public sealed class SoundHandler : IFormatHandler
{
    public string Id => "sound";

    public string Title => "Sound";

    public IReadOnlyList<string> Extensions => SoundDecoder.Extensions;

    public FormatCapabilities Capabilities => FormatCapabilities.Inspect | FormatCapabilities.Check | FormatCapabilities.Convert;

    public int Claim(FileInput file)
    {
        // the longest mark is that of a FastTracker 2 module, 17 bytes
        byte[] head = file.Head(17);
        return IsWave(head) || IsOgg(head) || IsAiff(head) || XmModule.IsXm(head) ? Claims.Recognised
            : SoundDecoder.CanDecode(file.Name) ? Claims.ByName : Claims.NotMine;
    }

    public JsonObject Inspect(FileInput file, Session session, DetailLevel detail)
    {
        byte[] bytes = file.ReadAll();
        if (XmModule.IsXm(bytes) && !XmModule.IsAvailable)
            return new JsonObject { ["container"] = "FastTracker 2 module", ["notRead"] = XmModule.MissingMessage };

        var info = Probe(bytes, file.Name);
        var json = new JsonObject { ["container"] = info.Container, ["codec"] = info.Codec };
        if (info.Channels is { } channels) json["channels"] = channels;
        if (info.SampleRate is { } rate) json["sampleRate"] = rate;
        if (info.BitsPerSample is { } bits) json["bitsPerSample"] = bits;
        if (info.BitrateKbps is { } kbps) json["bitrateKbps"] = kbps;
        if (info.Duration is { } duration) json["seconds"] = Math.Round(duration.TotalSeconds, 3);
        if (info.Note is { } note) json["note"] = note;
        if (detail == DetailLevel.Brief) return json;

        DecodedSound sound;
        try
        {
            sound = SoundDecoder.Decode(bytes, file.Name);
        }
        catch (AssetFormatException ex)
        {
            // the header is readable, and what it says is still worth having
            json["notDecoded"] = ex.Message;
            return json;
        }
        if (sound.Loop is { } loop) json["loop"] = new JsonObject { ["start"] = loop.Start, ["end"] = loop.End, ["enabled"] = loop.Enabled, ["from"] = loop.Source };
        json["facts"] = FileFacts.Rows(sound.Details);
        if (sound.Quirks.Count > 0) json["notes"] = JsonOutput.Array(sound.Quirks);
        if (detail == DetailLevel.Full)
        {
            json["decoded"] = new JsonObject
            {
                ["channels"] = sound.Channels,
                ["sampleRate"] = sound.SampleRate,
                ["samplesPerChannel"] = sound.FrameCount,
                ["seconds"] = Math.Round(sound.Duration.TotalSeconds, 3),
                ["peak"] = sound.Samples.Length == 0 ? 0 : sound.Samples.Max(s => Math.Abs((int)s)),
            };
        }
        return json;
    }

    public IReadOnlyList<Finding> Check(FileInput file, Session session)
    {
        byte[] bytes = file.ReadAll();
        var findings = new List<Finding>(MediaRules.ForFile(file));
        if (XmModule.IsXm(bytes) && !XmModule.IsAvailable) return [.. findings, MediaRules.Unchecked(XmModule.MissingMessage)];
        try
        {
            findings.AddRange(SoundDecoder.Decode(bytes, file.Name).Problems.Select(p => new Finding(p.Code, Severities.From(p.Severity), p.Message)));
        }
        catch (AssetFormatException ex)
        {
            // an MP3 stream in a WAVE is no damage: Windows plays it and Cairn only hands it on
            findings.Add(IsWave(bytes) && IsMp3(bytes, file.Name) ? MediaRules.Unchecked(ex.Message) : MediaRules.Unreadable(ex.Message));
        }
        return findings;
    }

    public IReadOnlyList<RuleInfo> Rules { get; } =
    [
        .. MediaRules.Documented("SND002", "SND003", "SND004", "SND005", "SND006", "SND007", "SND008", "SND009", "SND010", "SND011", "SND012",
            "SND013", "SND014", "SND015", "SND016", "SND020", "SND021", "SND030", "SND031"),
        .. MediaRules.All,
    ];

    private static readonly ConversionOptions<SoundConvertOptions> WavOptions = new ConversionOptions<SoundConvertOptions>(new() { Format = SoundOutputFormat.Wav })
        .Boolean("writeLoop", "Keep the loop, in a 'smpl' chunk.", o => o.WriteLoop, (o, v) => o with { WriteLoop = v });

    private static readonly ConversionOptions<SoundConvertOptions> OggOptions = new ConversionOptions<SoundConvertOptions>(new() { Format = SoundOutputFormat.Ogg })
        .Number("quality", "The Ogg Vorbis quality, rounded to steps of 0.1 (0.5 is oggenc's -q 5).", -0.1, 1, o => o.Quality, (o, v) => o with { Quality = SoundConvertOptions.SnapQuality(v!.Value) })
        .Boolean("writeLoop", "Keep the loop, as LOOPSTART and LOOPLENGTH comments.", o => o.WriteLoop, (o, v) => o with { WriteLoop = v });

    /// <summary>Whether the Ogg Vorbis encoder loads. A test replaces it.</summary>
    internal Func<bool> CanWriteOgg { get; init; } = () => OggVorbisWriter.IsAvailable;

    private static ConversionOptions<SoundConvertOptions> OptionsFor(string extension) =>
        SoundConversion.FormatOf(extension) == SoundOutputFormat.Ogg ? OggOptions : WavOptions;

    public IReadOnlyList<ConversionSpec> Conversions(FileInput file)
    {
        string? noPlayer = XmModule.IsXm(file.Head(32)) && !XmModule.IsAvailable ? XmModule.MissingMessage : null;
        return [.. SoundConversion.TargetsFor(file.Name).Select(t => new ConversionSpec(t, OptionsFor(t.Extension).Specs)
        {
            Unavailable = SoundConversion.FormatOf(t.Extension) == SoundOutputFormat.Ogg && !CanWriteOgg()
                ? "The Ogg Vorbis encoder (cairn-vorbis.dll) does not load on this machine." : noPlayer,
        })];
    }

    public ConversionPlan Convert(FileInput file, string target, JsonObject? options, Session session)
    {
        var result = SoundConversion.Convert(file.Name, file.ReadAll(), OptionsFor("." + target).Read(options));
        // it holds the target format already, whatever its name says
        if (result.Skipped) return new ConversionPlan([], [ConversionNotes.Note($"'{file.Name}' was {result.Error}.")]);
        if (result.Bytes is not { } bytes) throw new AssetFormatException($"'{file.Name}' could not be converted: {result.Error}");
        return new ConversionPlan([new PlannedFile(result.OutputName, bytes)], [.. result.Notes.Select(ConversionNotes.Note)]);
    }

    public int BatchRank(FileInput file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return SoundConversion.BatchRank(file.Name);
    }

    /// <summary>What the header says, by the content first and the name second, as <see cref="SoundDecoder"/> chooses.</summary>
    private static AudioInfo Probe(byte[] bytes, string name)
    {
        if (IsWave(bytes)) return AudioProbe.ProbeWav(bytes, name);
        if (IsAiff(bytes)) return AudioProbe.ProbeAiff(bytes, name);
        if (IsOgg(bytes))
        {
            using var stream = new MemoryStream(bytes, writable: false);
            return AudioProbe.ProbeOgg(stream, name);
        }
        if (XmModule.IsXm(bytes))
        {
            var module = XmModule.ReadInfo(bytes, name);
            return new AudioInfo("FastTracker 2 module", "XM module", null, module.Channels, null, module.Duration);
        }
        if (Ps2Sound.IsPs2SoundName(name)) return Ps2Sound.Probe(bytes, name);
        // nothing it knows: the decoder has the words for it
        SoundDecoder.Decode(bytes, name);
        throw new AssetFormatException($"'{name}' is not a sound Cairn reads.");
    }

    private static bool IsMp3(byte[] bytes, string name)
    {
        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            return AudioDecoding.ForPlayback(name, stream).Extension == ".mp3";
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return false;
        }
    }

    private static bool IsWave(ReadOnlySpan<byte> b) => b.Length >= 12 && b[..4].SequenceEqual("RIFF"u8) && b.Slice(8, 4).SequenceEqual("WAVE"u8);

    private static bool IsOgg(ReadOnlySpan<byte> b) => b.Length >= 4 && b[..4].SequenceEqual("OggS"u8);

    private static bool IsAiff(ReadOnlySpan<byte> b) =>
        b.Length >= 12 && b[..4].SequenceEqual("FORM"u8) && (b.Slice(8, 4).SequenceEqual("AIFF"u8) || b.Slice(8, 4).SequenceEqual("AIFC"u8));
}
#endif
